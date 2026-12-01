using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Player;
using DesertGecko.Weapons;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Dinamit sandığı: dille çekilince içinden bir deste dinamit fırlar ve Gila'ya doğru uçar (üstünden geçince
    /// alınır, havadayken dille de çekilir). Sandıkta birkaç deste var; sonuncusu da alınınca boş sandık görünür.
    /// Fırlayan deste yerde dururken yenisi çıkmaz (sahne dinamitle dolmasın).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public class DynamiteCrate : MonoBehaviour, IDamageable, ITongueLatch
    {
        [SerializeField] WeaponData dynamite;
        [SerializeField] int bundles = 3;
        [SerializeField] Sprite fullSprite, emptySprite;
        [SerializeField] SpriteRenderer hint;
        [SerializeField] float hintRange = 3.5f;
        [SerializeField] AudioClip pullSound;
        [SerializeField] Color sparkColor = new Color32(0xE0, 0x4A, 0x3A, 0xFF);

        const float Pixel = 1f / 32f;

        SpriteRenderer sr;
        WeaponPickup last;
        PlayerHealth player;
        Vector3 home, hintHome;
        float shakeUntil, hintAlpha;

        public bool IsAlive => bundles > 0 && (last == null || !last.isActiveAndEnabled);
        public float TeaseDuration => 0.25f;
        public Vector2 LockPoint => (Vector2)transform.position + new Vector2(0f, sr.sprite.bounds.size.y * 0.75f);

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            GetComponent<BoxCollider2D>().isTrigger = true;
            home = transform.position;
            if (hint != null)
            {
                hintHome = hint.transform.localPosition;
                SetHint(0f);
            }
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (!IsAlive || info.Kind != DamageKind.Tongue || dynamite == null)
                return false;
            if (player == null)
                player = FindAnyObjectByType<PlayerHealth>();
            bundles--;
            float side = player != null ? Mathf.Sign(player.transform.position.x - transform.position.x) : 1f;
            float distance = player != null ? Mathf.Abs(player.transform.position.x - transform.position.x) : 2f;
            // Gila'ya doğru kavisli atış: uzaklık arttıkça daha hızlı
            last = WeaponPickup.Spawn(dynamite, dynamite.Ammo, LockPoint, new Vector2(side * Mathf.Clamp(distance * 2.2f, 2f, 7f), 4.5f), 0f, 0.1f);
            OneShotSound.Play(pullSound, 0.8f);
            PixelBurst.Spawn(LockPoint, sparkColor, 6, 2.5f, 0.35f);
            shakeUntil = Time.time + 0.25f;
            if (bundles <= 0 && emptySprite != null)
                sr.sprite = emptySprite;
            return true;
        }

        void Update()
        {
            transform.position = Time.time < shakeUntil
                ? home + new Vector3(Mathf.Round(Mathf.Sin(Time.time * 80f) * 1.5f) * Pixel, 0f, 0f)
                : home;
            if (hint == null)
                return;
            if (player == null)
                player = FindAnyObjectByType<PlayerHealth>();
            bool near = IsAlive && player != null && player.IsAlive && Vector2.Distance(player.transform.position, home) <= hintRange;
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
