using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Dille çekilen kol. İki iş görür: duvardaki şalter asansöre güç verir (<see cref="PoweredLift.Power"/>),
    /// kafesin içindeki kol asansörü kaldırır (<see cref="PoweredLift.TryStart"/>). Sandık gibi yalnız dil işler;
    /// mermi, kazma, dinamit kıvılcım çıkarır. Gila yaklaşınca üstünde "J + dil" ipucu belirir.
    /// Sandık gibi dil kolun ucuna yapışır (<see cref="ITongueLatch"/>): kol gerilir, giderek sert titrer ve biraz
    /// aşağı esner, kıvılcım sızar; sonra "küt" diye iner, dil de onunla aşağı çekilir; kol ezilip toparlanır, toz ve
    /// kıvılcım saçar; dil bırakınca güç bir an sonra gelir. Collider tetikleyici: önünden geçilir.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class PowerLever : MonoBehaviour, IDamageable, ITongueLatch
    {
        public enum Role { PowerSwitch, LiftControl }

        [SerializeField] Role role = Role.PowerSwitch;
        [SerializeField] PoweredLift lift;
        [SerializeField] SpriteRenderer sprite;
        [SerializeField] Sprite upSprite, downSprite;
        [Tooltip("Dil yapışınca: kolun tıkırtısı")]
        [SerializeField] AudioClip pullSound;
        [Tooltip("Kol yerine oturunca")]
        [SerializeField] AudioClip slamSound;
        [SerializeField] SpriteRenderer hint;
        [SerializeField] float hintRange = 3.5f;
        [SerializeField] Color sparkColor = new Color32(0xFF, 0xD8, 0x5A, 0xFF);
        [SerializeField] Color dustColor = new Color32(0x8A, 0x6E, 0x4E, 0xFF);

        [Header("Animasyon (sn)")]
        [Tooltip("Gerilme: kol titrer, kıvılcım sızar")]
        [SerializeField] float strainTime = 0.55f;
        [Tooltip("İnip oturma: ezilip toparlanma")]
        [SerializeField] float settleTime = 0.18f;
        [Tooltip("Oturduktan sonra gücün gelmesi")]
        [SerializeField] float powerDelay = 0.35f;
        [Tooltip("Dilin kola uzanıp yapışması (TongueAttack'ın uzanma süresi kadar)")]
        [SerializeField] float reachTime = 0.1f;

        [Header("Kolun ucu (görselin alt ortasından piksel)")]
        [Tooltip("Dilin yapıştığı uç: kol yukarıdayken")]
        [SerializeField] Vector2 tipUp = new Vector2(6f, 24f);
        [Tooltip("Kol indikten sonra")]
        [SerializeField] Vector2 tipDown = new Vector2(6f, 3f);

        const float Pixel = 1f / 32f;

        bool pulled, animating;
        float animTime, nextSparkAt, hintAlpha, springBackAt = -1f;
        bool slammed, delivered;
        Vector3 hintHome, home, scaleHome;
        PlayerHealth player;

        float Strain => role == Role.LiftControl ? strainTime * 0.5f : strainTime; // kafes kolu daha hafif

        /// <summary>Dil kol inip oturana kadar yapışık kalır; güç dil bırakınca gelir.</summary>
        public float TeaseDuration => reachTime + Strain + settleTime;

        /// <summary>Kolun ucu: gerilirken biraz aşağı esner, inince aşağıda. Dil bu noktayı izler.</summary>
        public Vector2 LockPoint
        {
            get
            {
                float t = animating ? Mathf.Clamp01((animTime - reachTime) / Strain) : pulled ? 1f : 0f;
                Vector2 tip = slammed || (!animating && pulled) ? tipDown : Vector2.Lerp(tipUp, Vector2.Lerp(tipUp, tipDown, 0.3f), t * t);
                Transform root = sprite != null ? sprite.transform : transform;
                return (Vector2)root.position + tip / 32f;
            }
        }

        /// <summary>Çekilmiş şalter artık hedef değildir; kafes kolu asansör kalkana kadar hep çekilebilir.</summary>
        public bool IsAlive => !animating && (role == Role.PowerSwitch ? !pulled : lift != null && !lift.Running);

        void Awake()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
            Transform t = sprite != null ? sprite.transform : transform;
            home = t.localPosition;
            scaleHome = t.localScale;
            if (hint != null)
            {
                hintHome = hint.transform.localPosition;
                SetHint(0f);
            }
            Show(false);
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (!IsAlive)
                return false;
            if (info.Kind != DamageKind.Tongue)
            {
                PixelBurst.Spawn(transform.position + Vector3.up * 0.4f, sparkColor, 3, 2f, 0.25f);
                return false;
            }
            OneShotSound.Play(pullSound);
            animating = true;
            slammed = delivered = false;
            animTime = 0f;
            nextSparkAt = reachTime + 0.1f;
            if (role == Role.PowerSwitch)
                pulled = true;
            return true;
        }

        void Show(bool down)
        {
            if (sprite != null && upSprite != null && downSprite != null)
                sprite.sprite = down ? downSprite : upSprite;
        }

        void Update()
        {
            if (animating)
                Animate();
            if (springBackAt > 0f && Time.time >= springBackAt)
            {
                springBackAt = -1f;
                Show(false);
            }
            UpdateHint();
        }

        void Animate()
        {
            animTime += Time.deltaTime;
            Transform t = sprite != null ? sprite.transform : transform;
            if (animTime < reachTime)
                return; // dil daha uzanıyor
            float strain = reachTime + Strain;
            if (animTime < strain)
            {
                // Gerilme: dil asıldıkça giderek sertleşen titreme, aralıklı kıvılcım
                float k = (animTime - reachTime) / Strain;
                float amp = Mathf.Lerp(0.5f, 2f, k);
                t.localPosition = home + new Vector3(Mathf.Round(Mathf.Sin(animTime * 70f) * amp) * Pixel,
                    Mathf.Round(Mathf.Cos(animTime * 53f) * amp * 0.5f) * Pixel, 0f);
                if (animTime >= nextSparkAt)
                {
                    nextSparkAt += Mathf.Lerp(0.16f, 0.07f, k);
                    PixelBurst.Spawn(transform.position + Vector3.up * 0.55f, sparkColor, 2, 1.6f, 0.25f);
                }
                return;
            }
            if (!slammed)
            {
                // Küt: kol iner, toz ve kıvılcım
                slammed = true;
                Show(true);
                OneShotSound.Play(slamSound, 0.8f);
                PixelBurst.Spawn(transform.position + Vector3.up * 0.3f, sparkColor, 8, 3.5f, 0.4f);
                PixelBurst.Spawn(transform.position, dustColor, 6, 1.8f, 0.5f);
            }
            float s = Mathf.Clamp01((animTime - strain) / settleTime);
            // Ezilip toparlanma: önce yassılır, sonra hafifçe uzayıp yerine oturur
            float squash = Mathf.Sin(s * Mathf.PI) * (1f - s * 0.5f);
            t.localScale = Vector3.Scale(scaleHome, new Vector3(1f + 0.12f * squash, 1f - 0.16f * squash, 1f));
            t.localPosition = home;
            if (animTime < strain + settleTime + powerDelay || delivered)
                return;
            delivered = true;
            t.localScale = scaleHome;
            animating = false;
            if (role == Role.PowerSwitch)
            {
                if (lift != null)
                    lift.Power();
            }
            else
            {
                // Kafes kolu: güç yoksa kol geri yaylanır; varsa asansör kalkar ve kol aşağıda kalır.
                bool started = lift != null && lift.TryStart();
                if (!started)
                    springBackAt = Time.time + 0.2f;
            }
        }

        void UpdateHint()
        {
            if (hint == null)
                return;
            if (player == null)
                player = FindAnyObjectByType<PlayerHealth>();
            bool near = IsAlive && player != null && player.IsAlive
                && Vector2.Distance(player.transform.position, transform.position) <= hintRange;
            hintAlpha = Mathf.MoveTowards(hintAlpha, near ? 1f : 0f, Time.deltaTime * 4f);
            SetHint(hintAlpha);
            hint.transform.localPosition = hintHome + Vector3.up * (Mathf.Round(Mathf.Sin(Time.time * 4f) * 1.5f) * Pixel);
        }

        void SetHint(float alpha)
        {
            Color c = hint.color;
            c.a = alpha;
            hint.color = c;
            hint.enabled = alpha > 0.01f;
        }
    }
}
