using System.Collections.Generic;
using DesertGecko.Collectibles;
using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Weapons;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Altın damarlı kaya: yalnız kazma (yakın dövüş) ve patlama işler. İlk kazma darbesinde çatlar, ikincisinde
    /// kırılır; dinamit tek seferde kırar. Mermi, saçma, diken, dil ve kuyruk kıvılcım saçıp seker. Kırılınca taş
    /// parçaları saçılır, içinden kristaller ve (varsa) ödül silahı fırlar, kaya yolu açar. Kırılan kaya oyuncu
    /// ölse de geri gelmez; ödül silahı alınana kadar yerde kalır.
    /// Default katmanında durur: Gila'yı ve düşmanları dövüş odası kapısı gibi durdurur.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public class BreakableRock : MonoBehaviour, IDamageable
    {
        [Tooltip("Kırılması için gereken kazma darbesi; patlama her zaman tek seferde kırar")]
        [SerializeField] int hits = 2;
        [SerializeField] Sprite intactSprite;
        [SerializeField] Sprite crackedSprite;
        [SerializeField] AudioClip breakSound;
        [Tooltip("Kırılınca içinden çıkan silah (dolu mermiyle). Boşsa yalnız kristal")]
        [SerializeField] WeaponData rewardWeapon;
        [SerializeField] Color rockColor = new Color32(0x94, 0x43, 0x2E, 0xFF);
        [SerializeField] Color dustColor = new Color32(0xCF, 0x8D, 0x50, 0xFF);
        [SerializeField] Color goldColor = new Color32(0xE8, 0xB8, 0x48, 0xFF);
        [Tooltip("Kırılma animasyonu (çatlak duvar): kırılınca sırayla oynar, son kare (moloz) yerde kalır. Boşsa kaya kaybolur")]
        [SerializeField] Sprite[] breakFrames;
        [SerializeField] float breakFps = 12f;
        [Tooltip("Altın pırıltısı saçılsın mı (altın damarlı kaya); düz kaya duvarında kapalı")]
        [SerializeField] bool goldSparkle = true;
        [Tooltip("Kırılınca her 1.2 birim boyda saçılan taş parçası (fizikli); 0: yok")]
        [SerializeField] int debrisChunks;
        [Tooltip("Yalnız oyuncunun patlaması kırar (yarasanın dinamiti işlemez)")]
        [SerializeField] bool onlyPlayerBlast;
        [Tooltip("Bunların hepsi ölmeden hiçbir şey işlemez (kayayı koruyan haydutlar)")]
        [SerializeField] DesertGecko.Enemies.EnemyBase[] guards;
        [Tooltip("Kırılırken ara sahne: ağır çekim, kamera yaklaşır, boyu boyunca art arda patlamalar")]
        [SerializeField] bool cinematic;
        [Header("Patlama (trendeki gibi)")]
        [Tooltip("Ateş topu kareleri (tren_patlama)")]
        [SerializeField] Sprite[] explosionFrames;
        [Tooltip("Toz bulutu kareleri (tren_toz)")]
        [SerializeField] Sprite[] dustFrames;
        [SerializeField] float fxFps = 14f;
        [Tooltip("Savrulan parçalar: iri kaya ve toprak topakları")]
        [SerializeField] Sprite[] chunkSprites;
        [Tooltip("Kırılınca yerde kalan kütüğün boyu (0: kaya tamamen gider)")]
        [SerializeField] float stumpHeight;

        public bool OnlyPlayerBlast => onlyPlayerBlast;

        bool Guarded()
        {
            if (guards == null)
                return false;
            foreach (var guard in guards)
                if (guard != null && guard.IsAlive)
                    return true;
            return false;
        }

        public bool IsAlive => hitsLeft > 0;

        static readonly List<BreakableRock> all = new List<BreakableRock>();

        /// <summary>Sahnedeki kırılabilir kayalar (patlama, çevresi enkazla dolu olsa da onları ayrıca yoklar).</summary>
        public static IReadOnlyList<BreakableRock> All => all;

        /// <summary>Kayanın çarpıştırıcısı: patlamanın en yakın noktaya uzaklığı bununla ölçülür.</summary>
        public Collider2D Body => box;

        /// <summary>Yakında kırılmamış kaya var mı: kazma/dinamit taşıyan düşman silahını bırakmalı mı diye bakılır.</summary>
        public static bool AnyIntactNear(Vector2 position, float radius)
        {
            float r2 = radius * radius;
            foreach (BreakableRock rock in all)
                if (rock.IsAlive && ((Vector2)rock.transform.position - position).sqrMagnitude <= r2)
                    return true;
            return false;
        }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        SpriteRenderer sr;
        BoxCollider2D box;
        int hitsLeft;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            box = GetComponent<BoxCollider2D>();
            hitsLeft = Mathf.Max(1, hits);
            if (intactSprite != null)
                sr.sprite = intactSprite;
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (!IsAlive)
                return false;
            Vector2 center = box.bounds.center;
            if (Guarded())
            {
                // Haydutlar yaşarken kaya sarsılmaz: kısa kırmızı parlar, hâlâ yaşayan her muhafızın tepesinde kırmızı
                // kıvılcım: oyuncu kimin kaldığını görür.
                PixelBurst.Spawn(center, dustColor, 6, 2f, 0.4f);
                StartCoroutine(Deny());
                return false;
            }
            if (info.Kind != DamageKind.Melee && info.Kind != DamageKind.Explosion)
            {
                // Taş: kıvılcım saçar, darbe işlemez.
                PixelBurst.Spawn(center + (Vector2)(-info.Direction.normalized * box.bounds.extents.x * 0.8f), Color.white, 3, 2.5f, 0.15f);
                return false;
            }

            hitsLeft = info.Kind == DamageKind.Explosion ? 0 : hitsLeft - 1;
            if (hitsLeft > 0)
            {
                if (crackedSprite != null)
                    sr.sprite = crackedSprite;
                PixelBurst.Spawn(center, dustColor, 8, 2.5f, 0.4f);
                PixelBurst.Spawn(center, rockColor, 5, 3f, 0.35f);
                CameraShake.AddAt(center, 0.15f);
                return true;
            }
            Break(center);
            return true;
        }

        void Break(Vector2 center)
        {
            PixelBurst.Spawn(center, rockColor, 18, 5f, 0.6f);
            PixelBurst.Spawn(center, dustColor, 16, 3.5f, 0.7f);
            if (goldSparkle)
                PixelBurst.Spawn(center, goldColor, 8, 4f, 0.5f);
            CameraShake.AddAt(center, 0.3f);
            if (breakSound != null)
                OneShotSound.Play(breakSound, 0.8f);
            var drop = GetComponent<CrystalDrop>();
            if (drop != null)
                drop.Drop();
            if (rewardWeapon != null)
            {
                // Kayanın içinden yukarı fırlar; alınana kadar kaybolmaz, oyuncu ölse de yerinde bekler.
                WeaponPickup reward = WeaponPickup.Spawn(rewardWeapon, rewardWeapon.Ammo, center + Vector2.up * 0.3f,
                    new Vector2(0f, 6f), 0.15f, 0.4f);
                if (reward != null)
                    reward.MakePermanent();
                PixelBurst.Spawn(center + Vector2.up * 0.4f, Color.white, 10, 3.5f, 0.4f);
            }
            box.enabled = false;
            if (cinematic)
                StartCoroutine(Cinematic());
            if (debrisChunks > 0)
            {
                // Uzun kaya blok (göçük tıkacı): boyu boyunca fizikle saçılan taş parçaları ve toz
                Bounds b = box.bounds;
                for (float y = b.min.y + 0.4f; y < b.max.y - 1.5f; y += 1.2f)
                {
                    var at = new Vector2(b.center.x, y);
                    Shatter.Chunks(at, rockColor, debrisChunks, new Vector2(Random.Range(-1f, 1f), 0f), 0.8f);
                    PixelBurst.Spawn(at, dustColor, 10, 2f, 0.9f);
                }
                CameraShake.AddAt(center, 0.4f);
            }
            ThrowChunks();
            if (breakFrames != null && breakFrames.Length > 0)
                StartCoroutine(PlayBreak());
            else
            {
                foreach (SpriteRenderer part in GetComponentsInChildren<SpriteRenderer>())
                    if (part != sr)
                        part.enabled = false; // üstündeki çatlak ve kaya görselleri
                if (stumpHeight > 0f && sr.drawMode == SpriteDrawMode.Tiled)
                {
                    // Yerde alçak, kırık bir kütük kalır (görsel üst kenarından pivotlu)
                    Bounds b = box.bounds;
                    sr.size = new Vector2(sr.size.x * 0.9f, stumpHeight);
                    transform.position = new Vector3(transform.position.x, b.min.y + stumpHeight, transform.position.z);
                }
                else
                    sr.enabled = false;
            }
        }

        System.Collections.IEnumerator Deny()
        {
            foreach (var guard in guards)
                if (guard != null && guard.IsAlive)
                    PixelBurst.Spawn((Vector2)guard.transform.position + Vector2.up * 1.4f, new Color(1f, 0.25f, 0.2f), 10, 1.8f, 0.7f);
            Color old = sr.color;
            sr.color = new Color(1f, 0.55f, 0.5f);
            yield return new WaitForSeconds(0.15f);
            sr.color = old;
        }

        // İri kaya ve toprak parçaları her yöne fizikle savrulur, döner, seker (trendeki lokomotif gibi).
        void ThrowChunks()
        {
            if (chunkSprites == null || chunkSprites.Length == 0)
                return;
            Bounds b = box.bounds;
            for (int i = 0; i < 26; i++)
            {
                Sprite piece = chunkSprites[Random.Range(0, chunkSprites.Length)];
                var at = new Vector2(b.center.x + Random.Range(-b.extents.x, b.extents.x) * 0.8f, Random.Range(b.min.y + 0.3f, b.max.y - 1.8f));
                float side = at.x >= b.center.x ? 1f : -1f;
                if (Random.value < 0.5f)
                    side = -side;
                var velocity = new Vector2(side * Random.Range(3f, 9f), Random.Range(1f, 5f)); // yana savrulur, tavana çarpmaz
                Shatter.Spawn(piece, at, velocity, Color.white, Random.Range(1.1f, 2.2f), null, 6);
            }
        }

        // Ara sahne: kısa ağır çekim, kamera kayaya bakıp yaklaşır, kayanın boyu boyunca aşağıdan yukarı art arda
        // patlamalar ve büyük sarsıntı; sonra her şey oyuncuya döner. Zaman gerçek zamanla ölçülür.
        System.Collections.IEnumerator Cinematic()
        {
            const float Slow = 0.3f;
            Bounds b = box.bounds;
            Camera cam = Camera.main;
            var follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
            float size = cam != null ? cam.orthographicSize : 0f;
            if (Mathf.Approximately(Time.timeScale, 1f))
                Time.timeScale = Slow;
            if (follow != null)
            {
                follow.SetFocus(b.center, 0.25f);
                follow.ZoomTo(size * 0.82f, 0.25f);
            }
            CinematicOverlay.Flash(0.2f);
            bool flip = false;
            // Ateş topu görselleri büyük: tavana (iskelenin altına) yakın patlarsa üstündeki toprağa taşıyordu. Hepsi
            // koridorun içinde kalsın: tepeden pay bırakılır, yukarı çıktıkça küçülür.
            float ceiling = b.max.y - 2.4f;
            for (float y = b.min.y + 0.3f; y <= ceiling; y += 1.1f)
            {
                var at = new Vector2(b.center.x + Random.Range(-0.4f, 0.4f), y);
                float k = Mathf.InverseLerp(b.min.y, ceiling, y);
                if (explosionFrames != null && explosionFrames.Length > 0)
                    FrameFx.Spawn(explosionFrames, fxFps, at + Vector2.down * 0.6f, 30, flip, Mathf.Lerp(0.85f, 0.6f, k));
                else
                    ExplosionFx.Spawn(at, 1.6f);
                flip = !flip;
                Shatter.Chunks(at, rockColor, debrisChunks + 4, new Vector2(Random.Range(-1.5f, 1.5f), 0.2f), 0.9f);
                CameraShake.Add(0.35f);
                yield return new WaitForSecondsRealtime(0.08f);
            }
            // Dipte iki yana yayılan toz bulutu
            if (dustFrames != null && dustFrames.Length > 0)
            {
                FrameFx.Spawn(dustFrames, fxFps, new Vector2(b.center.x - 0.6f, b.min.y), 29, true, 1f);
                FrameFx.Spawn(dustFrames, fxFps, new Vector2(b.center.x + 0.6f, b.min.y), 29, false, 1f);
            }
            CameraShake.Add(0.9f);
            yield return new WaitForSecondsRealtime(0.45f);
            if (Mathf.Approximately(Time.timeScale, Slow))
                Time.timeScale = 1f;
            if (follow != null)
            {
                follow.ClearFocus();
                follow.ZoomTo(size, 0.5f);
            }
        }

        // Kareler sırayla: çatlaklar parlar, patlar, dağılır; moloz (son kare) yerde kalır, üstünden yürünür (çarpışma yok).
        System.Collections.IEnumerator PlayBreak()
        {
            var wait = new WaitForSeconds(1f / Mathf.Max(1f, breakFps));
            foreach (Sprite frame in breakFrames)
            {
                sr.sprite = frame;
                yield return wait;
            }
        }
    }
}
