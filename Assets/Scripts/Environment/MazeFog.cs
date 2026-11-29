using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Labirentin örtüsü ve karanlığı (oyunlardaki "ışık yarıçapı" yöntemi: tek katman karanlık, oyuncunun etrafında
    /// yumuşak bir delik).
    ///   Dışarıdan: her bölge tek parça, yanındaki kayayla aynı toprak dokusuyla örtülü; labirentin planı görünmez.
    ///   İçeride: toprak örtü kalkar, yerine bölgeyi kaplayan koyu karanlık gelir. Gila'nın etrafında küçük, kenarı
    ///   yumuşak bir ışık deliği açılır (sert disk maskesi karanlığı deler, üstündeki yumuşak halka disk kenarını
    ///   karanlığa eritir); Gila'nın etrafında sıcak parıltı. Uzak koridorlar karanlıkta kalır.
    /// Maske ve halka görselleri çalışırken kodda üretilir.
    /// </summary>
    public class MazeFog : MonoBehaviour
    {
        [Tooltip("Örtülen bölgeler (dünya)")]
        [SerializeField] Rect[] zones;
        [Tooltip("Dışarıdan görünen toprak örtüler (bölge başına bir)")]
        [SerializeField] SpriteRenderer[] soilCovers;
        [Tooltip("İçerideyken bölgeyi kaplayan karanlık (ışık deliğinin dışında görünür)")]
        [SerializeField] SpriteRenderer[] darkness;
        [SerializeField] SpriteMask lightMask;
        [SerializeField] SpriteRenderer softEdge;
        [SerializeField] SpriteRenderer glow;
        [SerializeField] float radius = 1.8f;
        [Tooltip("Işığın merkezi: Gila'nın ayağından yukarı (başının hizası)")]
        [SerializeField] float lightHeight = 1.05f;
        [Tooltip("Bölgenin içinde sayılmak için pay")]
        [SerializeField] float margin = 0.3f;
        [SerializeField] float fadeSpeed = 3.5f;

        PlayerController player;
        float inside, glowAlpha;
        Color darkColor;

        public void Configure(Rect[] areas, SpriteRenderer[] soil, SpriteRenderer[] dark, SpriteMask mask,
            SpriteRenderer edge, SpriteRenderer warm, float lightRadius)
        {
            zones = areas;
            soilCovers = soil;
            darkness = dark;
            lightMask = mask;
            softEdge = edge;
            glow = warm;
            radius = lightRadius;
        }

        void Awake()
        {
            const int size = 128;
            // Sert disk: karanlığı delen maske. Yumuşak halka: ortası saydam, diskin kenarına doğru karanlığın rengine
            // koyulaşır, diskin dışında saydam (karanlık zaten orada).
            lightMask.sprite = Generate(size, d => d <= 1f ? 1f : 0f);
            softEdge.sprite = Generate(size, d =>
            {
                if (d > 1f)
                    return 0f;
                float k = Mathf.Clamp01(Mathf.InverseLerp(0.3f, 1f, d));
                return k * k * (3f - 2f * k);
            });
            darkColor = darkness.Length > 0 && darkness[0] != null ? darkness[0].color : Color.black;
            softEdge.color = darkColor;
            glowAlpha = glow != null ? glow.color.a : 0f;
            Apply(0f, 0f);
        }

        static Sprite Generate(int size, System.Func<float, float> alphaAt)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alphaAt(d)) * 255f));
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size / 2f); // çap 2 birim
        }

        void LateUpdate()
        {
            if (player == null)
                player = FindAnyObjectByType<PlayerController>();
            if (player == null)
                return;
            Vector2 body = (Vector2)player.transform.position + Vector2.up * 0.6f; // bölgede mi: gövdenin ortası
            Vector2 at = (Vector2)player.transform.position + Vector2.up * lightHeight; // ışık başın hizasında: tavan da görünsün
            bool isIn = false;
            foreach (Rect r in zones)
                if (body.x >= r.xMin - margin && body.x <= r.xMax + margin && body.y >= r.yMin - margin && body.y <= r.yMax + margin)
                {
                    isIn = true;
                    break;
                }
            inside = Mathf.MoveTowards(inside, isIn ? 1f : 0f, fadeSpeed * Time.deltaTime);
            lightMask.transform.position = at;
            softEdge.transform.position = at;
            if (glow != null)
                glow.transform.position = at;
            Apply(inside, Mathf.Sin(Time.time * 3f) * 0.02f);
        }

        void Apply(float k, float breathe)
        {
            // Toprak örtü içeri girince solar, karanlık belirir; ışık deliği büyüyerek açılır, fener gibi hafif nefes alır
            foreach (SpriteRenderer s in soilCovers)
                if (s != null)
                {
                    Color c = s.color;
                    c.a = 1f - k;
                    s.color = c;
                    s.enabled = c.a > 0.01f;
                }
            foreach (SpriteRenderer d in darkness)
                if (d != null)
                {
                    Color c = darkColor;
                    c.a = darkColor.a * k;
                    d.color = c;
                    d.enabled = c.a > 0.01f;
                }
            float r = radius * Mathf.SmoothStep(0f, 1f, k) * (1f + breathe);
            lightMask.enabled = k > 0.01f;
            softEdge.enabled = k > 0.01f;
            lightMask.transform.localScale = Vector3.one * Mathf.Max(0.001f, r);
            softEdge.transform.localScale = Vector3.one * Mathf.Max(0.001f, r);
            if (glow != null)
            {
                Color c = glow.color;
                c.a = glowAlpha * k;
                glow.color = c;
                glow.enabled = k > 0.01f;
            }
        }
    }
}
