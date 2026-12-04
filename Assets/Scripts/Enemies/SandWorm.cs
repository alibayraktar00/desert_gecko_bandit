using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Enemies
{
    /// <summary>
    /// Kum solucanı. Kumun altında yaşar, gözü yok: titreşimi dinler. Gila kumun üstünde koştukça gürültü birikir
    /// (kayada, tahtada ya da havadayken söner). Gürültü dolunca solucan kumun altından ona doğru yüzer (kabaran kum
    /// izi), varınca bir an kum titrer, sonra Gila'nın o anki yerinden ağzını açarak fırlar. Durup bekleyen yakalanır,
    /// kayaya kaçan ya da yerini değiştiren kurtulur.
    /// Fırladığı yerde ne varsa vurur: düşmanlar, kırılabilir kayalar, çatlak duvarlar. Solucanı bir şeyin altına
    /// çekmek onu silah gibi kullanmaktır.
    /// </summary>
    public class SandWorm : MonoBehaviour
    {
        enum Phase { Sleeping, Hunting, Warning, Rising, Up, Sinking, Resting }

        [SerializeField] Vector2 rangeX;
        [SerializeField] float sandY;

        [Header("Duyma")]
        [Tooltip("Kumda koşarken saniyede biriken gürültü (1'de av başlar)")]
        [SerializeField] float noiseRise = 0.55f;
        [Tooltip("Yürürken (yavaş) biriken gürültü")]
        [SerializeField] float noiseWalk = 0.18f;
        [SerializeField] float noiseDecay = 0.45f;

        [Header("Av")]
        [SerializeField] float swimSpeed = 8f;
        [SerializeField] float warningTime = 0.6f;
        [SerializeField] float riseTime = 0.22f;
        [SerializeField] float upTime = 0.55f;
        [SerializeField] float sinkTime = 0.45f;
        [SerializeField] float restTime = 1.4f;
        [Tooltip("Ağzın kumun üstüne çıktığı en yüksek yer")]
        [SerializeField] float reach = 3.2f;
        [SerializeField] float biteHalfWidth = 0.9f;
        [SerializeField] int damage = 2;

        [Header("Görünüş")]
        [SerializeField] Transform body;
        [SerializeField] SpriteRenderer mound;
        [SerializeField] AudioClip rumble, burst;
        [SerializeField] Color sandColor = new Color32(0xD9, 0xB3, 0x6C, 0xFF);

        PlayerController player;
        PlayerHealth health;
        Phase phase = Phase.Sleeping;
        float noise, timer, x, targetX, nextDust;
        bool bitThisRise;
        readonly Collider2D[] hits = new Collider2D[16];

        public void Configure(Vector2 xRange, float sandTop)
        {
            rangeX = xRange;
            sandY = sandTop;
        }

        void Start()
        {
            player = FindAnyObjectByType<PlayerController>();
            health = player != null ? player.GetComponent<PlayerHealth>() : null;
            if (health != null)
                health.ReturnedToCheckpoint += ResetWorm;
            x = (rangeX.x + rangeX.y) / 2f;
            Hide();
        }

        void OnDestroy()
        {
            if (health != null)
                health.ReturnedToCheckpoint -= ResetWorm;
        }

        void ResetWorm()
        {
            noise = 0f;
            phase = Phase.Sleeping;
            Hide();
        }

        void Hide()
        {
            if (body != null)
                body.position = new Vector3(x, sandY - reach - 1f, 0f);
            if (mound != null)
                mound.enabled = false;
        }

        bool PlayerOnSand(out float speed)
        {
            speed = 0f;
            if (player == null || !player.IsGrounded)
                return false;
            Vector2 p = player.transform.position;
            if (p.x < rangeX.x || p.x > rangeX.y || Mathf.Abs(p.y - sandY) > 0.3f)
                return false;
            speed = Mathf.Abs(player.LocalVelocity.x);
            return true;
        }

        void Update()
        {
            if (player == null || (health != null && !health.IsAlive))
                return;

            bool onSand = PlayerOnSand(out float speed);
            if (onSand && speed > 3f)
                noise += noiseRise * Time.deltaTime;
            else if (onSand && speed > 0.3f)
                noise += noiseWalk * Time.deltaTime;
            else
                noise = Mathf.Max(0f, noise - noiseDecay * Time.deltaTime);

            // Gürültü biriktikçe ayakların dibinden kum tozu kalkar: oyuncu dinlendiğini bilsin.
            if (onSand && noise > 0.35f && Time.time >= nextDust && phase == Phase.Sleeping)
            {
                nextDust = Time.time + Mathf.Lerp(0.5f, 0.12f, noise);
                PixelBurst.Spawn(new Vector2(player.transform.position.x, sandY + 0.05f), sandColor, 2, 1.2f + noise, 0.3f);
                if (noise > 0.7f)
                    CameraShake.AddAt(player.transform.position, 0.04f);
            }

            timer += Time.deltaTime;
            switch (phase)
            {
                case Phase.Sleeping:
                    if (noise >= 1f)
                    {
                        x = Mathf.Clamp(player.transform.position.x + (Random.value < 0.5f ? -9f : 9f), rangeX.x, rangeX.y);
                        Enter(Phase.Hunting);
                        OneShotSound.Play(rumble, 0.8f);
                    }
                    break;

                case Phase.Hunting:
                    // Gila kumdaysa onun yerine, değilse kumun en yakın ucuna yüzer.
                    targetX = Mathf.Clamp(player.transform.position.x, rangeX.x + biteHalfWidth, rangeX.y - biteHalfWidth);
                    x = Mathf.MoveTowards(x, targetX, swimSpeed * Time.deltaTime);
                    ShowMound(0.6f);
                    if (Mathf.Abs(x - targetX) < 0.2f)
                    {
                        if (onSand)
                            Enter(Phase.Warning);
                        else if (timer > 2.5f)
                        {
                            noise = 0.3f; // av kaçtı: uykuya döner
                            Enter(Phase.Sleeping);
                            Hide();
                        }
                    }
                    break;

                case Phase.Warning:
                    ShowMound(Mathf.Lerp(0.6f, 1.2f, timer / warningTime));
                    if (Time.time >= nextDust)
                    {
                        nextDust = Time.time + 0.06f;
                        PixelBurst.Spawn(new Vector2(x + Random.Range(-0.8f, 0.8f), sandY + 0.1f), sandColor, 2, 3f, 0.35f);
                    }
                    CameraShake.AddAt(new Vector2(x, sandY), 0.05f);
                    if (timer >= warningTime)
                    {
                        Enter(Phase.Rising);
                        bitThisRise = false;
                        OneShotSound.Play(burst);
                        CameraShake.AddAt(new Vector2(x, sandY), 0.35f);
                        PixelBurst.Spawn(new Vector2(x, sandY + 0.2f), sandColor, 18, 6f, 0.6f);
                        if (mound != null)
                            mound.enabled = false;
                    }
                    break;

                case Phase.Rising:
                    SetHeight(Mathf.Lerp(-reach - 1f, 0f, timer / riseTime));
                    Bite();
                    if (timer >= riseTime)
                        Enter(Phase.Up);
                    break;

                case Phase.Up:
                    Bite();
                    if (timer >= upTime)
                        Enter(Phase.Sinking);
                    break;

                case Phase.Sinking:
                    SetHeight(Mathf.Lerp(0f, -reach - 1f, timer / sinkTime));
                    if (timer >= sinkTime)
                    {
                        Enter(Phase.Resting);
                        noise = 0f;
                    }
                    break;

                case Phase.Resting:
                    if (timer >= restTime)
                        Enter(Phase.Sleeping);
                    break;
            }
        }

        void Enter(Phase next)
        {
            phase = next;
            timer = 0f;
        }

        void ShowMound(float scale)
        {
            if (mound == null)
                return;
            mound.enabled = true;
            mound.transform.position = new Vector3(x, sandY, 0f);
            mound.transform.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>Ağzın kumun üstündeki yeri: 0'da tamamen dışarıda (tepesi sandY + reach).</summary>
        void SetHeight(float offset)
        {
            if (body != null)
                body.position = new Vector3(x, sandY + offset, 0f);
        }

        void Bite()
        {
            if (bitThisRise)
                return;
            float top = body != null ? body.position.y + reach : sandY + reach;
            var center = new Vector2(x, (sandY + top) / 2f);
            var size = new Vector2(biteHalfWidth * 2f, Mathf.Max(0.5f, top - sandY + 0.3f));
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = false };
            int count = Physics2D.OverlapBox(center, size, 0f, filter, hits);
            for (int i = 0; i < count; i++)
            {
                Collider2D c = hits[i];
                if (c.transform.IsChildOf(transform))
                    continue;
                if (c.attachedRigidbody != null && c.attachedRigidbody.TryGetComponent(out PlayerHealth hurt))
                {
                    if (hurt.TakeDamage(new DamageInfo(damage, Vector2.up, DamageKind.Hazard)))
                        bitThisRise = true;
                    continue;
                }
                // Düşmanı yer, kayayı ve çatlak duvarı patlama gibi kırar.
                var target = c.GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive && !(target is PlayerHealth))
                    target.TakeDamage(new DamageInfo(20, Vector2.up, DamageKind.Explosion));
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.7f, 0.3f);
            Gizmos.DrawLine(new Vector3(rangeX.x, sandY), new Vector3(rangeX.y, sandY));
        }
    }
}
