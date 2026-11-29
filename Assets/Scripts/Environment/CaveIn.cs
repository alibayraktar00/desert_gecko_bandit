using System.Collections;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Göçük kaçışı (Maden Şaftı'nın kirişli galerisi). Oyuncu tetik çizgisini galerinin tabanında geçince:
    ///  1) Ara sahne: kısa ağır çekim, kamera göçüğün başladığı yere bakar ve hafifçe yaklaşır, büyük gümbürtü.
    ///  2) Kaçış: çöküşün cephesi sabit hızla sağa ilerler. Cephede tavandan toprak topakları yağar (fizikle düşer, döner,
    ///     seker); ardında galeriyi dolduran toprak kütlesi kalır. Önüne gelen destek kirişi çatırdayıp kare kare kırılır,
    ///     tavandaki kayalar sırayla düşer, önde tavandan toz dökülür (uyarı), kamera sürekli hafif sarsılır. Koşan oyuncu
    ///     cepheden biraz hızlıdır: duran ya da geri dönen kütlenin altında kalır.
    ///  3) Mühür: oyuncu çıkışı geçince (ya da cephe oraya varınca) tavan çıkışın üstüne çöker, moloz tüneli kare kare
    ///     doldurup kapatır; büyük sarsıntı ve donma. Mühür kapanınca da kütle mühre kadar dolmaya devam eder.
    /// Oyuncu yeniden doğunca hepsi eski haline döner.
    /// </summary>
    public class CaveIn : MonoBehaviour
    {
        [Header("Tetik ve cephe")]
        [SerializeField] float triggerX;
        [SerializeField] float triggerMinY;
        [Tooltip("Çöküşün başladığı x (tetikten geride: oyuncuya avans)")]
        [SerializeField] float startX;
        [Tooltip("Cephenin hızı (birim/sn); koşu hızından (5.5) yavaş olmalı, engeller oyuncuyu yavaşlatır")]
        [SerializeField] float speed = 4.4f;
        [SerializeField] float floorY;
        [SerializeField] float roofY;

        [Header("Kayalar ve kirişler")]
        [SerializeField] FallingRock[] rocks;
        [SerializeField] SpriteRenderer[] beams;
        [SerializeField] Sprite[] beamFrames;
        [SerializeField] float beamFps = 10f;
        [Tooltip("Kiriş, cephe gelmeden bu kadar önce çatırdamaya başlar")]
        [SerializeField] float creakLead = 1.4f;

        [Header("Göçük kütlesi")]
        [Tooltip("Göçen toprağın dokusu: tavanın kendi toprağı (FullRect, üst kenardan pivotlu, yan yana tekrar eder)")]
        [SerializeField] Sprite rubble;
        [Tooltip("Cepheden geriye eğimin uzunluğu: tavan önde kopar, toprak bu mesafede yere iner")]
        [SerializeField] float slopeLength = 6f;
        [Tooltip("Sol uçta kütlenin iskeleye indiği eğimin uzunluğu")]
        [SerializeField] float leftSlope = 3f;
        [SerializeField] float stripWidth = 0.0625f; // 2 piksel: eğim basamaklanmaz
        [SerializeField] int rubbleOrder = 3;
        // Kütle tavanın alt bandının (toprak katmanı, ~1.8 birim) içine bu kadar uzanır ve önünde çizilir: çöken yerde
        // tavanla toprak tek parça görünür, aralarında bant kalmaz.
        [Tooltip("Kütlenin tavanın alt bandına uzandığı pay (birim)")]
        [SerializeField] float rimCover = 1.9f;
        [Tooltip("Cephede tavandan yağan toprak topakları (enkaz_toprak_*)")]
        [SerializeField] Sprite[] clods;

        [Header("Mühür")]
        [SerializeField] float sealX;
        [SerializeField] SpriteRenderer seal;
        [SerializeField] BoxCollider2D sealCollider;
        [SerializeField] Sprite[] sealFrames;
        [SerializeField] float sealFps = 9f;

        [Header("Ara sahne")]
        [SerializeField] float slowScale = 0.35f;
        [SerializeField] float introTime = 0.6f; // gerçek zaman
        [SerializeField] float introZoom = 0.88f;

        [SerializeField] Color dustColor = new Color32(0xB8, 0x92, 0x6A, 0xFF);
        [SerializeField] Color woodColor = new Color32(0x6B, 0x47, 0x2E, 0xFF);
        [SerializeField] Color rockColor = new Color32(0x7A, 0x4A, 0x32, 0xFF);

        PlayerHealth player;
        CameraFollow follow;
        float baseZoom;
        bool running, sealed_;
        float startedAt, nextRumble, nextTrickle, nextDebris;
        SpriteRenderer massRenderer;
        SpriteMask[] strips, leftStrips;
        SpriteMask fill;
        float phaseA, phaseB;
        bool[] dropped;
        float[] beamStarted;
        Coroutine intro, sealing;

        /// <summary>Kurulum (LevelBuilder). Dünya koordinatı.</summary>
        public void Configure(float trigger, float minY, float start, float floor, float roof, float sealAt,
            FallingRock[] fallingRocks, SpriteRenderer[] beamRenderers, Sprite[] beamSprites,
            Sprite rubbleSprite, Sprite[] clodSprites, SpriteRenderer sealRenderer, BoxCollider2D sealBox, Sprite[] sealSprites)
        {
            triggerX = trigger;
            triggerMinY = minY;
            startX = start;
            floorY = floor;
            roofY = roof;
            sealX = sealAt;
            rocks = fallingRocks;
            beams = beamRenderers;
            beamFrames = beamSprites;
            rubble = rubbleSprite;
            clods = clodSprites;
            seal = sealRenderer;
            sealCollider = sealBox;
            sealFrames = sealSprites;
        }

        void Awake()
        {
            dropped = new bool[rocks != null ? rocks.Length : 0];
            beamStarted = new float[beams != null ? beams.Length : 0];
            BuildRubble();
            PlayerHealth.PlayerRespawned += ResetAll;
            ResetAll();
        }

        void OnDestroy()
        {
            PlayerHealth.PlayerRespawned -= ResetAll;
            RestoreTime();
        }

        void Start()
        {
            player = FindAnyObjectByType<PlayerHealth>();
            Camera cam = Camera.main;
            if (cam != null)
            {
                follow = cam.GetComponent<CameraFollow>();
                baseZoom = cam.orthographicSize;
            }
        }

        void ResetAll()
        {
            if (intro != null)
                StopCoroutine(intro);
            if (sealing != null)
                StopCoroutine(sealing);
            intro = sealing = null;
            RestoreTime();
            if (follow != null)
            {
                follow.ClearFocus();
                follow.ResetZoom();
            }
            running = sealed_ = false;
            for (int i = 0; i < dropped.Length; i++)
                dropped[i] = false;
            for (int i = 0; i < beamStarted.Length; i++)
            {
                beamStarted[i] = -1f;
                if (beams[i] != null && beamFrames != null && beamFrames.Length > 0)
                    beams[i].sprite = beamFrames[0];
            }
            ShowRubble(false);
            if (seal != null)
                seal.enabled = false;
            if (sealCollider != null)
                sealCollider.enabled = false;
        }

        void Update()
        {
            if (!running)
            {
                if (player == null || !player.IsAlive)
                    return;
                Vector2 p = player.transform.position;
                if (p.x < triggerX || p.y < triggerMinY)
                    return;
                Begin(p);
            }

            // Mühürden sonra da kütle mühre kadar dolmaya devam eder: içeride kalan görür ve ezilir.
            float front = Mathf.Min(sealX, startX + (Time.time - startedAt) * speed);
            DropRocks(front);
            BreakBeams(front);
            ShapeRubble(front, front < sealX - 0.5f);
            CrushInside(front);
            if (sealed_)
                return;
            Rumble(front);

            bool playerOut = player != null && player.transform.position.x > sealX + 0.6f;
            if (front >= sealX || playerOut)
                sealing = StartCoroutine(Seal());
        }

        void Begin(Vector2 p)
        {
            running = true;
            startedAt = Time.time;
            CameraShake.Add(0.75f);
            for (float x = startX; x < startX + 10f; x += 2f)
                PixelBurst.Spawn(new Vector2(x, roofY - 0.2f), dustColor, 8, 2f, 0.9f);
            intro = StartCoroutine(Intro(p));
        }

        // Ara sahne: zaman yavaşlar, kamera çöküşün başladığı yere döner ve yaklaşır, sonra oyuncuya geri gelir.
        IEnumerator Intro(Vector2 p)
        {
            if (Mathf.Approximately(Time.timeScale, 1f))
                Time.timeScale = slowScale;
            if (follow != null)
            {
                follow.SetFocus(new Vector2((startX + p.x) / 2f, p.y + 1f), introTime * 0.4f);
                follow.ZoomTo(baseZoom * introZoom, introTime * 0.4f);
            }
            yield return new WaitForSecondsRealtime(introTime);
            RestoreTime();
            if (follow != null)
            {
                follow.ClearFocus();
                follow.ZoomTo(baseZoom, 0.5f);
            }
            intro = null;
        }

        void RestoreTime()
        {
            if (Mathf.Approximately(Time.timeScale, slowScale))
                Time.timeScale = 1f; // bu arada menü açıldıysa onun zamanına dokunma
        }

        void DropRocks(float front)
        {
            for (int i = 0; i < dropped.Length; i++)
                if (!dropped[i] && rocks[i] != null && rocks[i].transform.position.x <= front)
                {
                    dropped[i] = true;
                    rocks[i].Drop();
                }
        }

        void BreakBeams(float front)
        {
            for (int i = 0; i < beamStarted.Length; i++)
            {
                SpriteRenderer beam = beams[i];
                if (beam == null || beamFrames == null || beamFrames.Length == 0)
                    continue;
                if (beamStarted[i] < 0f)
                {
                    if (beam.transform.position.x > front + creakLead)
                        continue;
                    beamStarted[i] = Time.time;
                    PixelBurst.Spawn((Vector2)beam.transform.position + Vector2.up * (roofY - floorY), dustColor, 10, 2f, 0.7f);
                }
                int frame = Mathf.Min(beamFrames.Length - 1, Mathf.FloorToInt((Time.time - beamStarted[i]) * beamFps));
                if (beam.sprite == beamFrames[frame])
                    continue;
                beam.sprite = beamFrames[frame];
                if (frame == beamFrames.Length - 2) // kırıldığı an: kıymık, toz, orta sarsıntı
                {
                    Vector2 at = (Vector2)beam.transform.position + Vector2.up * 1.5f;
                    PixelBurst.Spawn(at, woodColor, 12, 4.5f, 0.5f);
                    PixelBurst.Spawn(at, dustColor, 16, 3f, 0.9f);
                    CameraShake.AddAt(at, 0.35f);
                }
            }
        }

        // --- Göçük kütlesi ---
        // Galeriyi baştan mühre kadar kaplayan tek, sabit bir toprak yüzeyi (doku dünyaya sabit, dikiş yok) yalnızca
        // maskelerin içinde görünür. Maskeler kütlenin üstünden (tavanın alt bandının tepesi) sarkan dar şeritlerdir;
        // alt uçları kütlenin kenarını çizer:
        //  - Cephe: bandın tepesinden başlayıp geriye doğru yumuşakça (S) yere inen tek eğri. Yüzü dökülen toprak gibi
        //    aşağı akar (zamanla kayan dalga).
        //  - Sol uç: kütle galerinin başında da dik kesilmez, iskeleye eğimle iner.
        // Eğrinin ardını tek geniş maske kaplar. Cephede tavandan gerçek toprak topakları yağar: fizikle düşer, döner,
        // seker, yamaca yığılır; kütle onları yutarak ilerler.

        float MassTopY => roofY + rimCover; // kütlenin üstü: tavanın alt bandının tepesi
        float MassLeft => startX - 1f;

        void BuildRubble()
        {
            if (rubble == null)
                return;
            var mass = new GameObject("GocukKutlesi").AddComponent<SpriteRenderer>();
            mass.transform.SetParent(transform, false);
            mass.sprite = rubble;
            mass.drawMode = SpriteDrawMode.Tiled;
            float right = sealX + 1f;
            mass.size = new Vector2(right - MassLeft, MassTopY - floorY + 0.3f);
            mass.transform.position = new Vector3((MassLeft + right) / 2f, MassTopY + 0.05f, 0f);
            mass.sortingOrder = rubbleOrder;
            mass.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            massRenderer = mass;

            var random = new System.Random(Mathf.RoundToInt(startX * 13f));
            phaseA = (float)random.NextDouble() * 6.28f;
            phaseB = (float)random.NextDouble() * 6.28f;
            strips = new SpriteMask[Mathf.Max(1, Mathf.CeilToInt(slopeLength / stripWidth))];
            for (int i = 0; i < strips.Length; i++)
                strips[i] = MaskPiece("GocukSeridi");
            leftStrips = new SpriteMask[Mathf.Max(1, Mathf.CeilToInt(leftSlope / stripWidth))];
            for (int i = 0; i < leftStrips.Length; i++)
            {
                leftStrips[i] = MaskPiece("GocukSolSeridi");
                leftStrips[i].transform.position = new Vector3(LeftStripX(i), MassTopY + 0.05f, 0f);
            }
            fill = MaskPiece("GocukDolgusu");
            ShowRubble(false);
        }

        float LeftStripX(int i) => MassLeft + (i + 0.5f) * stripWidth;

        static Sprite square;

        SpriteMask MaskPiece(string name)
        {
            if (square == null)
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                var white = new Color32[16];
                for (int i = 0; i < white.Length; i++)
                    white[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(white);
                tex.Apply();
                square = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 1f), 4f); // 1 birim, üst kenardan
            }
            var mask = new GameObject(name).AddComponent<SpriteMask>();
            mask.transform.SetParent(transform, false);
            mask.sprite = square;
            return mask;
        }

        void ShowRubble(bool on)
        {
            if (massRenderer != null)
                massRenderer.enabled = on;
            if (strips != null)
                foreach (SpriteMask m in strips)
                    m.enabled = on;
            if (leftStrips != null)
                foreach (SpriteMask m in leftStrips)
                    m.enabled = on;
            if (fill != null)
                fill.enabled = on;
        }

        // Kenarın küçük sapması: dünyaya bağlı yumuşak dalga; akarken zamanla aşağı doğru kayar (dökülen toprak).
        float Ripple(float worldX, bool flowing)
        {
            float t = flowing ? Time.time : 0f;
            return (Mathf.Sin(worldX * 2.3f + phaseA - t * 2.5f) * 0.6f
                + Mathf.Sin(worldX * 5.9f + phaseB - t * 4.2f) * 0.3f
                + Mathf.Sin(worldX * 13.7f + phaseA * 2f) * 0.08f) * 0.35f;
        }

        // Cephenin d gerisindeki kenarın y'si: cephede bandın tepesi, geriye doğru yer.
        float FrontEdgeY(float d, float worldX, bool flowing)
        {
            if (d <= 0f)
                return MassTopY;
            float t = Mathf.Clamp01(d / slopeLength);
            float drop = (MassTopY - floorY) * t * t * (3f - 2f * t) + Ripple(worldX, flowing) * Mathf.Sin(t * Mathf.PI);
            return Mathf.Clamp(MassTopY - drop, floorY, MassTopY);
        }

        // Sol uç: galerinin başında kütle iskeleye eğimle iner.
        float LeftEdgeY(float worldX)
        {
            float u = Mathf.Clamp01((worldX - MassLeft) / leftSlope);
            float drop = (MassTopY - floorY) * u * u * (3f - 2f * u) + Ripple(worldX, false) * Mathf.Sin(u * Mathf.PI);
            return Mathf.Clamp(MassTopY - drop, floorY, MassTopY);
        }

        // Kütlenin bu x'teki alt kenarı (cephe ve sol uç birlikte); MassTopY: o x'te kütle yok.
        float EdgeAt(float worldX, float front, bool flowing = false)
        {
            if (worldX < MassLeft || worldX > front)
                return MassTopY;
            return Mathf.Max(FrontEdgeY(front - worldX, worldX, flowing), LeftEdgeY(worldX));
        }

        static void SetStrip(SpriteMask mask, float width, float top, float edge, float x)
        {
            mask.transform.position = new Vector3(x, top, 0f);
            mask.transform.localScale = new Vector3(width, Mathf.Max(0f, top - edge), 1f);
        }

        /// <summary>Editör önizlemesi: kütleyi cephe bu x'teyken çizer (parça saçmaz).</summary>
        public void PreviewAt(float front)
        {
            if (strips == null)
                BuildRubble();
            ShapeRubble(front, false);
        }

        void ShapeRubble(float front, bool debris)
        {
            if (strips == null)
                return;
            ShowRubble(true);
            float top = MassTopY + 0.05f, w = stripWidth + 0.01f, fillLeft = MassLeft + leftSlope;

            // Cephe şeritleri (sol ucun eğimini de hesaba katar)
            for (int i = 0; i < strips.Length; i++)
            {
                float x = front - (i + 0.5f) * stripWidth;
                bool visible = x > fillLeft;
                strips[i].enabled = visible;
                if (visible)
                    SetStrip(strips[i], w, top, EdgeAt(x, front, true), x);
            }
            // Sol uç şeritleri: sabit yerlerinde, kenarları cepheyle birlikte hesaplanır
            for (int i = 0; i < leftStrips.Length; i++)
            {
                float x = LeftStripX(i);
                bool visible = x < front;
                leftStrips[i].enabled = visible;
                if (visible)
                    SetStrip(leftStrips[i], w, top, EdgeAt(x, front, front - x < slopeLength), x);
            }
            // Ardı: tek geniş maske
            float fillRight = Mathf.Min(front - slopeLength, front);
            fill.enabled = fillRight - fillLeft > 0.05f;
            if (fill.enabled)
            {
                fill.transform.position = new Vector3((fillLeft + fillRight) / 2f, top, 0f);
                fill.transform.localScale = new Vector3(fillRight - fillLeft + 0.02f, top - floorY + 0.2f, 1f);
            }

            if (debris && Time.time >= nextDebris)
                SpawnDebris(front);
        }

        // Tavandan kopan toprak topakları cephenin hemen gerisinde ve önünde yağar; döner, seker, yamaca ve tabana düşer.
        void SpawnDebris(float front)
        {
            nextDebris = Time.time + 0.045f;
            if (clods != null && clods.Length > 0)
            {
                Sprite clod = clods[Random.Range(0, clods.Length)];
                var from = new Vector2(front - Random.Range(-0.3f, slopeLength * 0.55f), roofY - 0.2f);
                var velocity = new Vector2(Random.Range(-0.6f, 1.8f), Random.Range(-2f, 0f));
                Shatter.Spawn(clod, from, velocity, Color.white, 1f, null, rubbleOrder + 1);
            }
            if (Random.value < 0.4f)
                Shatter.Chunks(new Vector2(front - Random.Range(0f, 1.5f), roofY - 0.1f), dustColor * 0.8f, 2,
                    new Vector2(Random.Range(0f, 0.5f), -0.5f), 0.5f);
            if (Random.value < 0.3f)
                PixelBurst.Spawn(new Vector2(front - slopeLength * Random.Range(0.6f, 1f), floorY + 0.25f), dustColor, 6, 2.2f, 0.8f);
        }

        // Kütlenin içinde kalan (cephe yetişen ya da mührün gerisinde kalan) oyuncu göçüğün altında kalır.
        // Kill dokunulmazlıkta da işler (az önce kayadan yemiş olsa bile).
        void CrushInside(float front)
        {
            if (player == null || !player.IsAlive)
                return;
            Vector2 p = player.transform.position;
            if (p.y < triggerMinY || p.y > roofY + 1f || p.x > front - 0.2f || p.x < MassLeft)
                return;
            if (p.y + 0.9f > EdgeAt(p.x, front))
                player.Kill();
        }

        // Sürekli gümbürtü ve cephenin önünde tavandan dökülen toz: oyuncu nereye koşacağını görür.
        void Rumble(float front)
        {
            if (Time.time >= nextRumble)
            {
                nextRumble = Time.time + 0.25f;
                CameraShake.Add(0.11f);
            }
            if (Time.time >= nextTrickle)
            {
                nextTrickle = Time.time + 0.18f;
                float x = front + Random.Range(1.5f, 7f);
                if (x < sealX)
                    PixelBurst.Spawn(new Vector2(x, roofY - 0.15f), Random.value < 0.3f ? rockColor : dustColor, 4, 1.2f, 0.8f);
            }
        }

        IEnumerator Seal()
        {
            sealed_ = true;
            if (seal != null && sealFrames != null && sealFrames.Length > 0)
            {
                seal.enabled = true;
                var wait = new WaitForSeconds(1f / Mathf.Max(1f, sealFps));
                for (int i = 0; i < sealFrames.Length; i++)
                {
                    seal.sprite = sealFrames[i];
                    if (i == sealFrames.Length / 2 && sealCollider != null)
                        sealCollider.enabled = true;
                    yield return wait;
                }
            }
            else if (sealCollider != null)
                sealCollider.enabled = true;
            Vector2 at = new Vector2(sealX, (floorY + roofY) / 2f);
            PixelBurst.Spawn(at, dustColor, 30, 4f, 1.2f);
            PixelBurst.Spawn(at, rockColor, 18, 5f, 0.7f);
            CameraShake.Add(0.85f);
            HitStop.Request(0.1f);
            sealing = null;
        }
    }
}
