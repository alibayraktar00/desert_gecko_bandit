using System;
using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Buhar hattındaki dümen çarklı vana. Şalter gibi yalnız dille çevrilir (J): dil çarkın tutamağına yapışır, çark
    /// gemi dümeni gibi bir buçuk tur döner, vana açılır ve buhar bacaya gider. Bir kez açılınca açık kalır.
    /// Açılmadan önce yanındaki lamba kırmızı yanıp söner ve flanşından buhar sızar; açılınca lamba yeşil, sızıntı biter.
    /// Mermi, kazma ve dinamit çarkı döndürmez, kıvılcım çıkarır. Collider tetikleyici: önünden geçilir.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class SteamValve : MonoBehaviour, IDamageable, ITongueLatch
    {
        [SerializeField] SpriteRenderer wheel;
        [SerializeField] SpriteRenderer lamp;
        [SerializeField] Sprite lampRed, lampGreen, lampOff;
        [SerializeField] SpriteRenderer hint;
        [SerializeField] float hintRange = 3.2f;
        [SerializeField] AudioClip turnSound, openSound;
        [Tooltip("Kapalı vananın sızıntısı (vanaya göre)")]
        [SerializeField] Vector2 hissOffset = new Vector2(0f, -0.45f);
        [SerializeField] Color steamColor = new Color(0.92f, 0.94f, 0.96f, 0.9f);
        [SerializeField] Color sparkColor = new Color32(0xFF, 0xD8, 0x5A, 0xFF);

        [Header("Animasyon (sn)")]
        [SerializeField] float reachTime = 0.1f;
        [SerializeField] float turnTime = 1.1f;
        [Tooltip("Dümenin dönüşü (derece)")]
        [SerializeField] float turnAngle = 540f;
        [Tooltip("Dilin yapıştığı tutamak: çarkın merkezinden uzaklık")]
        [SerializeField] float rimRadius = 0.42f;

        public event Action<SteamValve> Opened;
        public bool IsOpen { get; private set; }

        bool turning;
        float clock, nextHissAt, hintAlpha, angle;
        Vector3 hintHome;
        PlayerHealth player;

        public bool IsAlive => !turning && !IsOpen;
        public float TeaseDuration => reachTime + turnTime;

        /// <summary>Çarkın tepesindeki tutamak: çark dönerken dil onunla birlikte döner.</summary>
        public Vector2 LockPoint
        {
            get
            {
                Transform t = wheel != null ? wheel.transform : transform;
                float a = (angle + 90f) * Mathf.Deg2Rad;
                return (Vector2)t.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rimRadius;
            }
        }

        void Awake()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
            if (hint != null)
            {
                hintHome = hint.transform.localPosition;
                SetHint(0f);
            }
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (!IsAlive)
                return false;
            if (info.Kind != DamageKind.Tongue)
            {
                PixelBurst.Spawn(transform.position, sparkColor, 3, 2f, 0.25f);
                return false;
            }
            turning = true;
            clock = 0f;
            OneShotSound.Play(turnSound, 0.8f);
            return true;
        }

        void Update()
        {
            if (turning)
                Turn();
            else if (!IsOpen && Time.time >= nextHissAt)
            {
                nextHissAt = Time.time + UnityEngine.Random.Range(0.3f, 0.65f);
                PixelBurst.Spawn((Vector2)transform.position + hissOffset, steamColor, 3, 1.6f, 0.45f);
            }
            UpdateLamp();
            UpdateHint();
        }

        void Turn()
        {
            clock += Time.deltaTime;
            if (clock < reachTime)
                return; // dil daha uzanıyor
            float k = Mathf.Clamp01((clock - reachTime) / turnTime);
            // Dümen ağır başlar, hızlanır, sonda yavaşlayıp oturur: saat yönünde döner.
            float eased = k * k * (3f - 2f * k);
            angle = -turnAngle * eased;
            if (wheel != null)
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (Mathf.Repeat(clock, 0.18f) < Time.deltaTime)
                PixelBurst.Spawn(LockPoint, sparkColor, 1, 1.4f, 0.2f); // çarkın gıcırtısı
            if (k < 1f)
                return;
            turning = false;
            IsOpen = true;
            OneShotSound.Play(openSound, 0.85f);
            PixelBurst.Spawn(transform.position, steamColor, 10, 3f, 0.5f);
            Opened?.Invoke(this);
        }

        void UpdateLamp()
        {
            if (lamp == null)
                return;
            // Kapalıyken kırmızı yanıp söner (burada iş var), açılınca sabit yeşil.
            bool lit = IsOpen || Mathf.Repeat(Time.time * 1.4f, 1f) < 0.6f;
            lamp.sprite = IsOpen ? lampGreen : lit ? lampRed : (lampOff != null ? lampOff : lampRed);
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
            hint.transform.localPosition = hintHome + Vector3.up * (Mathf.Round(Mathf.Sin(Time.time * 4f) * 1.5f) / 32f);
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
