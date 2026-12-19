using System.Collections.Generic;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Zamanla dökülen uçan toprak sütun (Akbaba Gölgesi): Gila üstüne basınca ya da yüzüne yapışınca titrer, sonra
    /// alttan yukarı blok blok dökülür (24 kare, tools/ucan_sutun_dokulme_yap.py). Döküldükçe çarpışma kutusunun
    /// altı yükselir; en sonda kalan otlu başlık da düşer. Oyuncuyu sütunda oyalanmadan ilerlemeye iter.
    /// Bir süre sonra (ya da Gila yeniden doğunca) yerine gelir.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public class CrumblingColumn : MonoBehaviour
    {
        // tools/ucan_sutun_dokulme_yap.py ile aynı
        const int Frames = 24;
        const int Pad = 9;          // kare kenarı ile sütun arasındaki boşluk (px)
        const int FallRoom = 64;    // sütunun altındaki düşme payı (px)
        const int CapHeight = 24;   // hiç dökülmeyen otlu başlık (px)
        const int LastBreakFrame = 20; // en üst blokların koptuğu kare (yaklaşık)

        [Tooltip("Dokunulduktan sonra dökülmeye başlamadan önceki titreme (sn)")]
        [SerializeField] float shakeTime = 0.5f;
        [Tooltip("24 karenin toplam süresi (sn)")]
        [SerializeField] float crumbleTime = 2.6f;
        [Tooltip("Başlık tek başına ne kadar asılı kalır (sn)")]
        [SerializeField] float capHold = 0.35f;
        [Tooltip("Düştükten ne kadar sonra yerine gelir (sn)")]
        [SerializeField] float returnTime = 4f;
        [SerializeField] float shakeAmount = 0.04f;
        [SerializeField] float fallSpeed = 9f;
        [SerializeField] Color dustColor = new Color32(0xB0, 0x80, 0x60, 0xFF);

        enum Phase { Idle, Shaking, Crumbling, CapHold, Fallen }

        static readonly Dictionary<Sprite, Sprite[]> frameCache = new Dictionary<Sprite, Sprite[]>();

        SpriteRenderer sr;
        BoxCollider2D col;
        PlayerController player;
        Collider2D playerCollider;
        Sprite restSprite;
        Sprite[] frames;
        Vector3 home;
        Vector2 restSize, restOffset;
        Phase phase;
        float phaseTime;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<BoxCollider2D>();
            home = transform.position;
            restSprite = sr.sprite;
            restSize = col.size;
            restOffset = col.offset;
            frames = LoadFrames(restSprite);
            PlayerHealth.PlayerRespawned += Restore;
        }

        void OnDestroy()
        {
            PlayerHealth.PlayerRespawned -= Restore;
        }

        void Start()
        {
            player = FindAnyObjectByType<PlayerController>();
            if (player != null)
                playerCollider = player.GetComponent<Collider2D>();
        }

        /// <summary>Resources/(görsel adı)_dokulme şeridini karelere böler; sütun her karede duran görselle aynı yerde.</summary>
        static Sprite[] LoadFrames(Sprite rest)
        {
            if (rest == null)
                return null;
            if (frameCache.TryGetValue(rest, out Sprite[] cached) && cached != null && cached[0] != null)
                return cached;
            var strip = Resources.Load<Texture2D>(rest.texture.name + "_dokulme");
            if (strip == null)
                return null;
            float width = strip.width / (float)Frames;
            // Duran görselin pivotu (alt orta) karede düşme payının üstünde
            var pivot = new Vector2((Pad + rest.pivot.x) / width, (FallRoom + rest.pivot.y) / strip.height);
            var result = new Sprite[Frames];
            for (int i = 0; i < Frames; i++)
                result[i] = Sprite.Create(strip, new Rect(i * width, 0f, width, strip.height), pivot,
                    rest.pixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.zero, false);
            frameCache[rest] = result;
            return result;
        }

        void Update()
        {
            phaseTime += Time.deltaTime;
            switch (phase)
            {
                case Phase.Idle:
                    if (Touched())
                        SetPhase(Phase.Shaking);
                    break;
                case Phase.Shaking:
                    transform.position = home + Vector3.right * (Mathf.Sin(Time.time * 70f) * shakeAmount);
                    if (phaseTime >= shakeTime)
                    {
                        transform.position = home;
                        SetPhase(frames != null ? Phase.Crumbling : Phase.CapHold);
                        if (frames == null)
                            PixelBurst.Spawn(col.bounds.center, dustColor, 10, 3f, 0.5f);
                    }
                    break;
                case Phase.Crumbling:
                    int frame = Mathf.Min(Frames - 1, Mathf.FloorToInt(phaseTime / crumbleTime * Frames));
                    sr.sprite = frames[frame];
                    ShrinkTo(frame);
                    if (phaseTime >= crumbleTime)
                        SetPhase(Phase.CapHold);
                    break;
                case Phase.CapHold:
                    if (phaseTime >= capHold)
                    {
                        SetPhase(Phase.Fallen);
                        col.enabled = false;
                        PixelBurst.Spawn(col.bounds.center, dustColor, 8, 2.5f, 0.4f);
                    }
                    break;
                case Phase.Fallen:
                    transform.position += Vector3.down * (fallSpeed * Time.deltaTime);
                    Color c = sr.color;
                    c.a = Mathf.MoveTowards(c.a, 0f, Time.deltaTime * 2.5f);
                    sr.color = c;
                    if (phaseTime >= returnTime && !PlayerInside())
                        Restore();
                    break;
            }
        }

        void SetPhase(Phase next)
        {
            phase = next;
            phaseTime = 0f;
        }

        /// <summary>Gila üstünde duruyor ya da yüzüne yapışmış.</summary>
        bool Touched()
        {
            if (player == null || playerCollider == null)
                return false;
            Bounds p = playerCollider.bounds, b = col.bounds;
            if (player.IsGrounded && Mathf.Abs(p.min.y - b.max.y) < 0.15f && p.max.x > b.min.x && p.min.x < b.max.x)
                return true;
            if (!player.IsClinging)
                return false;
            p.Expand(new Vector3(0.2f, 0f, 0f));
            int side = b.center.x > p.center.x ? 1 : -1;
            return player.WallSide == side && p.Intersects(b);
        }

        bool PlayerInside()
        {
            if (playerCollider == null)
                return false;
            var b = new Bounds(home + (Vector3)restOffset, restSize);
            return playerCollider.bounds.Intersects(b);
        }

        /// <summary>Dökülen alt kısım çarpışmadan çıkar: kutunun tepesi aynı, altı kalan gövdenin altına çekilir.</summary>
        void ShrinkTo(int frame)
        {
            float ppu = restSprite.pixelsPerUnit, h = restSprite.rect.height;
            float gone = Mathf.Clamp01((frame - 1f) / (LastBreakFrame - 1f));
            float remainingPx = CapHeight + (h - CapHeight) * (1f - gone); // tepeden
            float bottom = (h - remainingPx) / ppu;                        // yerel y, pivot sprite'ın altında
            float top = restOffset.y + restSize.y / 2f;
            bottom = Mathf.Clamp(bottom, restOffset.y - restSize.y / 2f, top - 0.2f);
            col.size = new Vector2(restSize.x, top - bottom);
            col.offset = new Vector2(restOffset.x, (top + bottom) / 2f);
        }

        void Restore()
        {
            SetPhase(Phase.Idle);
            transform.position = home;
            sr.sprite = restSprite;
            Color c = sr.color;
            c.a = 1f;
            sr.color = c;
            col.size = restSize;
            col.offset = restOffset;
            col.enabled = true;
        }
    }
}
