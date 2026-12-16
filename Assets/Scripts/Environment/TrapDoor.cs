using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Yerdeki ağır tahta kapak (labirentin girişi). Kapalıyken üstünde yürünür. Gila yanında durup dille (J) halkaya
    /// yapışır: dil gerilir, kapak zorlanıp titrer, toz sızar; sonra Gila asılır ve kapak menteşesinin etrafında dönerek
    /// dik durana kadar kalkar, dil halkayla birlikte yukarı çekilir. Kalkınca altındaki delik açılır (çarpışma kapanır),
    /// içinden S + Space ile değil, doğrudan düşülür. Mermi, kazma ve dinamit kapağı açmaz.
    /// Menteşe kapağın uzak ucunda (hinge nesnesi): yaklaşan Gila yakın ucu (halka) kaldırır.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class TrapDoor : MonoBehaviour, IDamageable, ITongueLatch
    {
        [Tooltip("Kapağın döndüğü menteşe; kapak görseli bunun çocuğu")]
        [SerializeField] Transform hinge;
        [Tooltip("Kapağın oturduğu yol zemini (tek parça: kapağın ayrı çarpışması yok, birleşim yerinde takılınmasın)")]
        [SerializeField] Collider2D floor;
        [Tooltip("Deliğin x aralığı (dünya): kapak açıkken Gila bu aralıktayken zemin onu tutmaz, delikten düşer/çıkar")]
        [SerializeField] Vector2 holeRange;
        [Tooltip("Halkanın yeri, menteşeye göre (kapak kapalıyken)")]
        [SerializeField] Vector2 handleOffset = new Vector2(-1.7f, 0.08f);
        [Tooltip("Kapak açılınca menteşenin dönüşü (derece). Menteşe sağdaysa negatif değil pozitif: yakın uç yukarı kalkar")]
        [SerializeField] float openAngle = -100f;
        [SerializeField] SpriteRenderer hint;
        [SerializeField] float hintRange = 3.5f;
        [SerializeField] AudioClip pullSound, creakSound, slamSound;
        [SerializeField] Color dustColor = new Color32(0x8A, 0x6E, 0x4E, 0xFF);

        [Header("Gizli kapak")]
        [Tooltip("Bu not okunana kadar kapak görünmez, açılmaz: yerde düz zemin gibi durur")]
        [SerializeField] Levels.NotePickup requiredNote;
        [Tooltip("Gizliyken kapağın yerini örten zemin parçası")]
        [SerializeField] GameObject disguise;
        [Tooltip("Kapak kalkınca görünen deliğin karanlığı (yol zemininin görselinin önünde)")]
        [SerializeField] GameObject holeOpen;
        [SerializeField] AudioClip revealSound;

        [Header("Animasyon (sn)")]
        [SerializeField] float reachTime = 0.1f;
        [SerializeField] float strainTime = 0.45f;
        [SerializeField] float liftTime = 0.5f;

        const float Pixel = 1f / 32f;

        bool opening, opened, revealed, holeIsOpen, ignoring;
        Collider2D playerBody;
        PlayerController mover;
        float clock, angle, nextDustAt, hintAlpha;
        Vector3 hintHome;
        PlayerHealth player;

        /// <summary>Kapak aralandı, altındaki delik açık.</summary>
        public bool IsHoleOpen => holeIsOpen;
        public bool IsAlive => revealed && !opening && !opened;
        public float TeaseDuration => reachTime + strainTime + liftTime;

        /// <summary>Halka: kapak kalkarken onunla döner, dil onu izler.</summary>
        public Vector2 LockPoint => hinge != null
            ? (Vector2)hinge.TransformPoint(handleOffset)
            : (Vector2)transform.position;

        void Awake()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
            if (hint != null)
            {
                hintHome = hint.transform.localPosition;
                SetHint(0f);
            }
            SetRevealed(requiredNote == null || requiredNote.HasBeenRead, false);
            if (holeOpen != null)
                holeOpen.SetActive(false);
        }

        /// <summary>
        /// Delik: yol zemini tek parça olduğu için kapak açıkken Gila deliğin üstündeyken zeminle çarpışması kapatılır
        /// (aşağı düşer, aşağıdan zıplayıp çıkar). Aralıktan çıkınca, zeminin içinden tamamen çıkmışsa yeniden açılır.
        /// </summary>
        void FixedUpdate()
        {
            if (!holeIsOpen || floor == null)
                return;
            if (playerBody == null)
            {
                mover = FindAnyObjectByType<PlayerController>();
                playerBody = mover != null ? mover.GetComponent<BoxCollider2D>() : null;
                if (playerBody == null)
                    return;
            }
            float x = playerBody.bounds.center.x;
            bool over = x > holeRange.x + 0.15f && x < holeRange.y - 0.15f;
            if (over && !ignoring)
            {
                Physics2D.IgnoreCollision(playerBody, floor, true);
                mover.IgnoredGround = floor;
                ignoring = true;
            }
            else if (!over && ignoring && !Overlaps())
            {
                Physics2D.IgnoreCollision(playerBody, floor, false);
                if (mover.IgnoredGround == floor)
                    mover.IgnoredGround = null;
                ignoring = false;
            }
        }

        // Gila'nın gövdesi yol zemininin içinde mi (deliğin kenarından çıkarken zeminin içinde kalmışsa çarpışma açılmaz)
        bool Overlaps()
        {
            Bounds a = playerBody.bounds, b = floor.bounds;
            return a.max.y > b.min.y + 0.02f && a.min.y < b.max.y - 0.02f && a.max.x > b.min.x && a.min.x < b.max.x;
        }

        void OnEnable()
        {
            if (requiredNote != null)
                requiredNote.Read += OnNoteRead;
        }

        void OnDisable()
        {
            if (requiredNote != null)
                requiredNote.Read -= OnNoteRead;
        }

        void OnNoteRead() => SetRevealed(true, true);

        /// <summary>Gizliyken kapağın yeri düz zemin; not okununca toz kalkar, zemin parçası gider, kapak belirir.</summary>
        void SetRevealed(bool value, bool announce)
        {
            revealed = value;
            if (disguise != null)
                disguise.SetActive(!value);
            if (hinge != null)
                hinge.gameObject.SetActive(value);
            if (!announce || !value)
                return;
            OneShotSound.Play(revealSound, 0.8f);
            Vector2 center = hinge != null ? (Vector2)hinge.position + handleOffset * 0.5f : (Vector2)transform.position;
            PixelBurst.Spawn(center, dustColor, 14, 3f, 0.6f);
            PixelBurst.Spawn(LockPoint, new Color32(0xFF, 0xE2, 0x8A, 0xFF), 6, 2f, 0.5f); // halka parlar
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (!revealed)
                return false; // gizliyken dil yerden geçer, bir şey olmaz
            if (!IsAlive)
                return false;
            if (info.Kind != DamageKind.Tongue)
            {
                PixelBurst.Spawn(LockPoint, dustColor, 3, 1.8f, 0.3f); // tahta tok ses verir, kıpırdamaz
                return false;
            }
            opening = true;
            clock = 0f;
            OneShotSound.Play(pullSound, 0.8f);
            return true;
        }

        void Update()
        {
            if (opening)
                Animate();
            UpdateHint();
        }

        void Animate()
        {
            clock += Time.deltaTime;
            if (clock < reachTime)
                return; // dil daha uzanıyor
            float strainEnd = reachTime + strainTime;
            if (clock < strainEnd)
            {
                // Zorlanma: kapak yerinde sarsılır, biraz aralanıp geri oturur, kenarından toz sızar
                float k = (clock - reachTime) / strainTime;
                angle = openAngle * 0.04f * Mathf.Abs(Mathf.Sin(clock * 38f)) * k;
                SetAngle(angle);
                if (clock >= nextDustAt)
                {
                    nextDustAt = clock + 0.08f;
                    PixelBurst.Spawn(LockPoint, dustColor, 2, 1.5f, 0.3f);
                }
                return;
            }
            if (clock - Time.deltaTime < strainEnd)
            {
                OneShotSound.Play(creakSound, 0.8f);
                PixelBurst.Spawn(LockPoint, dustColor, 10, 3f, 0.5f);
                holeIsOpen = true; // aralandı: delik açık
                if (holeOpen != null)
                    holeOpen.SetActive(true);
            }
            float t = Mathf.Clamp01((clock - strainEnd) / liftTime);
            // Ağır kalkar, sonda dik durup hafif geri sekerek oturur
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float settle = t >= 1f ? 0f : Mathf.Sin(t * Mathf.PI) * 0.06f;
            SetAngle(openAngle * (eased + settle));
            if (t < 1f)
                return;
            opening = false;
            opened = true;
            SetAngle(openAngle);
            OneShotSound.Play(slamSound, 0.7f);
            PixelBurst.Spawn(hinge != null ? (Vector2)hinge.position : (Vector2)transform.position, dustColor, 8, 2.5f, 0.4f);
        }

        void SetAngle(float a)
        {
            angle = a;
            if (hinge != null)
                hinge.localRotation = Quaternion.Euler(0f, 0f, a);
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
