using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Environment;
using DesertGecko.Levels;
using DesertGecko.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DesertGecko.Enemies
{
    /// <summary>
    /// Fenerli bekçi (gizlilik). İki nokta arasında devriye gezer, uçlarda durup etrafına bakar; nöbetçi türü yerinde
    /// durup belli aralıkla döner. Önündeki ışık konisinde (menzil, açı, arada duvar yok) Gila'yı görürse başının
    /// üstünde "?" dolar: yakındaysa hızlı, uzaktaysa yavaş. Dolunca "!": bağırır, ateş eder ve Gila son checkpoint'e
    /// döner. Saklanma yerinde (<see cref="HidingSpot"/>) kıpırtısız duran Gila görünmez.
    /// Vurulamaz, yalnızca arkadan alt edilir: arkasından dil, kuyruk ya da yakın dövüş silahı değerse bayılır (fener
    /// söner, Gila checkpoint'e dönene kadar yerde yatar). Önünden saldırmak onu hemen uyarır.
    /// Ayna huzmesi (<see cref="LightBeam"/>) yüzüne gelirse gözü kamaşır: birkaç saniye göremez, fener yere döner.
    /// </summary>
    public class LanternGuard : MonoBehaviour, IDamageable, IBeamTarget
    {
        enum Phase { Patrol, Look, Dazzled, Caught, Down }

        [Header("Devriye")]
        [SerializeField] float leftX, rightX;
        [SerializeField] float walkSpeed = 1.4f;
        [SerializeField] float lookTime = 1.6f;
        [Tooltip("Nöbetçi: yürümez, lookTime'da bir döner")]
        [SerializeField] bool sentry;
        [SerializeField] int startFacing = 1;

        [Header("Görüş")]
        [SerializeField] float viewRange = 6.5f;
        [SerializeField] float viewHalfAngle = 24f;
        [SerializeField] Vector2 eye = new Vector2(0.3f, 1.15f);
        [Tooltip("Yakında şüphe dolma süresi (sn); uzakta iki katı")]
        [SerializeField] float noticeTime = 0.55f;
        [SerializeField] float forgetRate = 0.7f;
        [SerializeField] float dazzleTime = 3.5f;

        [Header("Görünüş")]
        [SerializeField] SpriteRenderer art;
        [SerializeField] Sprite idleFrame, aimFrame, fireFrame;
        [SerializeField] Sprite[] walkFrames, downFrames;
        [SerializeField] bool spriteFacesLeft;
        [SerializeField] Transform cone;
        [SerializeField] Light2D lantern;
        [SerializeField] SpriteRenderer alert;
        [SerializeField] Sprite questionSprite, exclaimSprite, starsSprite;
        [SerializeField] AudioClip shoutSound, shotSound, thudSound;

        PlayerController player;
        PlayerHealth health;
        Phase phase = Phase.Patrol;
        int facing;
        float suspicion, timer, animTime;
        Vector3 home;
        Collider2D body;
        readonly RaycastHit2D[] lineHits = new RaycastHit2D[8];

        public bool IsAlive => phase != Phase.Down;
        public bool IsDown => phase == Phase.Down;

        public void Configure(float patrolLeft, float patrolRight, bool isSentry, int faceAtStart)
        {
            leftX = patrolLeft;
            rightX = patrolRight;
            sentry = isSentry;
            startFacing = faceAtStart;
        }

        void Awake()
        {
            home = transform.position;
            facing = startFacing >= 0 ? 1 : -1;
            body = GetComponent<Collider2D>();
        }

        void Start()
        {
            player = FindAnyObjectByType<PlayerController>();
            health = player != null ? player.GetComponent<PlayerHealth>() : null;
            if (health != null)
                health.ReturnedToCheckpoint += ResetGuard;
            ResetGuard();
        }

        void OnDestroy()
        {
            if (health != null)
                health.ReturnedToCheckpoint -= ResetGuard;
        }

        void ResetGuard()
        {
            transform.position = home;
            facing = startFacing >= 0 ? 1 : -1;
            suspicion = 0f;
            Enter(sentry ? Phase.Look : Phase.Patrol);
            SetLantern(true);
            if (body != null)
                body.enabled = true;
        }

        void Enter(Phase next)
        {
            phase = next;
            timer = 0f;
        }

        void Update()
        {
            timer += Time.deltaTime;
            animTime += Time.deltaTime;
            switch (phase)
            {
                case Phase.Patrol:
                    Walk();
                    Watch();
                    break;
                case Phase.Look:
                    Pose(idleFrame);
                    if (timer >= lookTime)
                    {
                        facing = -facing;
                        Enter(sentry ? Phase.Look : Phase.Patrol);
                    }
                    Watch();
                    break;
                case Phase.Dazzled:
                    Pose(idleFrame);
                    ShowAlert(starsSprite, 1f, new Color(1f, 1f, 0.7f));
                    if (timer >= dazzleTime)
                    {
                        SetLantern(true);
                        Enter(sentry ? Phase.Look : Phase.Patrol);
                    }
                    break;
                case Phase.Caught:
                    Pose(timer < 0.35f ? aimFrame : fireFrame);
                    ShowAlert(exclaimSprite, 1f, new Color(1f, 0.3f, 0.25f));
                    if (timer >= 0.7f)
                    {
                        suspicion = 0f;
                        if (LevelManager.Current != null)
                            LevelManager.Current.PlayerFell(); // yakalanan son checkpoint'e döner (ResetGuard herkesi başa alır)
                        else
                            ResetGuard();
                    }
                    break;
                case Phase.Down:
                    if (downFrames != null && downFrames.Length > 0)
                        Pose(downFrames[Mathf.Min(downFrames.Length - 1, (int)(timer * 8f))]);
                    ShowAlert(null, 0f, Color.white);
                    break;
            }
            Face();
        }

        void Walk()
        {
            float target = facing > 0 ? rightX : leftX;
            Vector3 p = transform.position;
            p.x = Mathf.MoveTowards(p.x, target, walkSpeed * Time.deltaTime);
            transform.position = p;
            if (walkFrames != null && walkFrames.Length > 0)
                Pose(walkFrames[(int)(animTime * 8f) % walkFrames.Length]);
            if (Mathf.Approximately(p.x, target))
                Enter(Phase.Look);
        }

        void Watch()
        {
            bool seen = Sees(out float distance);
            if (seen)
                suspicion += Time.deltaTime / (noticeTime * Mathf.Lerp(1f, 2.2f, distance / viewRange));
            else
                suspicion = Mathf.Max(0f, suspicion - forgetRate * Time.deltaTime);

            if (suspicion >= 1f)
            {
                Enter(Phase.Caught);
                OneShotSound.Play(shoutSound);
                OneShotSound.Play(shotSound, 0.8f);
                CameraShake.Add(0.2f);
                if (player != null)
                    player.MovementLocked = true;
                Invoke(nameof(Unlock), 0.7f);
                return;
            }
            ShowAlert(suspicion > 0.02f ? questionSprite : null, suspicion, Color.Lerp(new Color(1f, 0.95f, 0.5f), new Color(1f, 0.5f, 0.2f), suspicion));
        }

        void Unlock()
        {
            if (player != null)
                player.MovementLocked = false;
        }

        bool Sees(out float distance)
        {
            distance = 0f;
            if (player == null || (health != null && !health.IsAlive) || HidingSpot.IsHidden(player))
                return false;
            Vector2 from = EyePosition;
            Vector2 to = (Vector2)player.transform.position + Vector2.up * 0.5f;
            Vector2 delta = to - from;
            distance = delta.magnitude;
            if (distance > viewRange)
                return false;
            if (Vector2.Angle(new Vector2(facing, 0f), delta) > viewHalfAngle)
                return false;
            // Arada katı bir şey (duvar, kaya, kapı) varsa görmez. Tek yönlü tahtalar görüşü kesmez.
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = LayerMask.GetMask("Ground", "Default"), useTriggers = false };
            int count = Physics2D.Linecast(from, to, filter, lineHits);
            for (int i = 0; i < count; i++)
                if (!lineHits[i].collider.usedByEffector && !lineHits[i].collider.transform.IsChildOf(transform))
                    return false;
            return true;
        }

        Vector2 EyePosition => (Vector2)transform.position + new Vector2(eye.x * facing, eye.y);

        public bool TakeDamage(DamageInfo info)
        {
            if (phase == Phase.Down || phase == Phase.Caught)
                return false;
            bool sneaky = info.Kind == DamageKind.Tongue || info.Kind == DamageKind.Tail || info.Kind == DamageKind.Melee;
            bool fromBehind = player != null && (player.transform.position.x - transform.position.x) * facing < 0f;
            if (sneaky && (fromBehind || phase == Phase.Dazzled))
            {
                Enter(Phase.Down);
                SetLantern(false);
                if (body != null)
                    body.enabled = false; // yerde yatan huzmeyi kesmez, dil de değmez
                OneShotSound.Play(thudSound);
                PixelBurst.Spawn(transform.position + Vector3.up * 0.8f, new Color(1f, 0.95f, 0.6f), 8, 3f, 0.4f);
                return true;
            }
            // Önden saldırı (ya da kurşun): bekçi uyanır, döner ve hemen yakalar.
            if (player != null)
                facing = player.transform.position.x > transform.position.x ? 1 : -1;
            suspicion = 1f;
            Watch();
            return false;
        }

        public void Illuminate(Vector2 dir)
        {
            // Huzme yüzüne gelmeli: bekçinin baktığı yönden (huzme ona doğru, yüzüne karşı) gelirse kamaşır.
            if (phase == Phase.Down || phase == Phase.Caught || dir.x * facing > 0.2f)
                return;
            if (phase != Phase.Dazzled)
            {
                SetLantern(false);
                PixelBurst.Spawn(EyePosition, Color.white, 6, 2f, 0.3f);
            }
            suspicion = 0f;
            Enter(Phase.Dazzled);
        }

        void SetLantern(bool on)
        {
            if (cone != null)
                cone.gameObject.SetActive(on);
            if (lantern != null)
                lantern.intensity = on ? 1.1f : 0.25f;
        }

        void Pose(Sprite s)
        {
            if (art != null && s != null)
                art.sprite = s;
        }

        void Face()
        {
            if (art != null)
                art.flipX = spriteFacesLeft ? facing > 0 : facing < 0;
            if (cone != null)
                cone.localScale = new Vector3(facing, 1f, 1f);
            if (lantern != null)
                lantern.transform.localPosition = new Vector3(0.45f * facing, 0.9f, 0f);
        }

        void ShowAlert(Sprite s, float fill, Color color)
        {
            if (alert == null)
                return;
            alert.enabled = s != null;
            if (s == null)
                return;
            alert.sprite = s;
            alert.color = color;
            float k = 0.6f + 0.4f * Mathf.Clamp01(fill);
            alert.transform.localScale = new Vector3(k, k, 1f);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Vector2 e = Application.isPlaying ? EyePosition : (Vector2)transform.position + eye;
            Vector2 a = Quaternion.Euler(0f, 0f, viewHalfAngle) * Vector2.right * viewRange;
            Vector2 b = Quaternion.Euler(0f, 0f, -viewHalfAngle) * Vector2.right * viewRange;
            Gizmos.DrawLine(e, e + a);
            Gizmos.DrawLine(e, e + b);
        }
    }
}
