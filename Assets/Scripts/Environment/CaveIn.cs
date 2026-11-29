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
    ///  3) Mühür: oyuncu çıkışı geçince (ya da cephe oraya varınca) kütle hızla çıkışa yetişir, galeriyi baştan sona
    ///     doldurur ve çıkışın önünde kısa, dik bir toprak yamacıyla durur; büyük sarsıntı ve donma. Sonra her şey durur.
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
        [SerializeField] float leftSlope = 5f;
        [SerializeField] float stripWidth = 0.0625f; // 2 piksel: eğim basamaklanmaz
        [SerializeField] int rubbleOrder = 3;
        // Kütle tavanın alt bandının (toprak katmanı, ~1.8 birim) içine bu kadar uzanır ve önünde çizilir: çöken yerde
        // tavanla toprak tek parça görünür, aralarında bant kalmaz.
        [Tooltip("Kütlenin tavanın alt bandına uzandığı pay (birim)")]
        [SerializeField] float rimCover = 1.9f;
        [Tooltip("Cephede tavandan yağan toprak topakları (enkaz_toprak_*)")]
        [SerializeField] Sprite[] clods;

        [Header("Alt tünele dökülen toprak")]
        [Tooltip("Üst kattaki yarıkların ortası: cephe buradan geçince toprak alt tünele dökülür")]
        [SerializeField] float[] pourXs;
        [SerializeField] float lowerFloorY;
        [SerializeField] float lowerCeilingY;
        [Tooltip("Alttaki yığının yükselme hızı (birim/sn)")]
        [SerializeField] float pourRise = 0.45f;
        [Tooltip("Tavana değince yığının yana yayılma hızı (birim/sn)")]
        [SerializeField] float pourSpread = 0.35f;
        [Tooltip("Yığının en geniş yarısı")]
        [SerializeField] float pourMaxHalf = 5.5f;
        [Tooltip("Yığın tavana bu kadar yaklaşmaz: üstünden geçilecek yer kalır (yığın zemindir, üstünde yürünür)")]
        [SerializeField] float pileHeadroom = 3.2f;
        [Tooltip("Yığının eğimi: yarı genişlik / yükseklik (büyük: yayvan, yürüyerek çıkılır)")]
        [SerializeField] float pileSpreadRatio = 1.6f;
        [Tooltip("Her yarığın yarı genişliği (pourXs ile aynı sırada): toprak delikten bu genişlikte sarkar")]
        [SerializeField] float[] pourGapHalves;
        [Tooltip("Delikten aşağı sarkan toprağın en derin yeri")]
        [SerializeField] float sagDepth = 1.1f;
        [SerializeField] float pileStrip = 0.125f;

        [Header("Mühür")]
        [Tooltip("Kütlenin durduğu yer: burada toprak yere iner, geçit kapanır")]
        [SerializeField] float sealX;
        [SerializeField] BoxCollider2D sealCollider;
        [Tooltip("Mühürde cephenin yamacı bu kadar kısalır (dik toprak yığını)")]
        [SerializeField] float sealSlope = 5f;
        [Tooltip("Mühür anında kütlenin çıkışa koşma hızı (birim/sn)")]
        [SerializeField] float rushSpeed = 24f;
        [Tooltip("Durunca sarkan cephe çöküp yığına döner: tepesi mührün hemen gerisinde, eteği bu kadar öne yayılır")]
        [SerializeField] float pileToe = 4f;
        [Tooltip("Sarkan cephenin yığına çökme süresi (sn)")]
        [SerializeField] float slumpTime = 0.5f;

        [Header("Ara sahne")]
        [SerializeField] float slowScale = 0.35f;
        [SerializeField] float introTime = 0.6f; // gerçek zaman
        [SerializeField] float introZoom = 0.88f;

        [SerializeField] Color dustColor = new Color32(0xB8, 0x92, 0x6A, 0xFF);
        [SerializeField] Color woodColor = new Color32(0x6B, 0x47, 0x2E, 0xFF);
        [SerializeField] Color rockColor = new Color32(0x7A, 0x4A, 0x32, 0xFF);

        PlayerHealth player;
        DesertGecko.Enemies.EnemyBase[] enemies;
        // Yığının gömebileceği ödüller (sandık, altın): gömülünce gizlenir, oyuncu doğunca geri gelir
        readonly System.Collections.Generic.List<GameObject> buriable = new System.Collections.Generic.List<GameObject>();
        readonly System.Collections.Generic.List<GameObject> buried = new System.Collections.Generic.List<GameObject>();
        CameraFollow follow;
        float baseZoom;
        bool running, sealed_, settled, slumping;
        float slumpStarted, slump; // 0: sarkan cephe, 1: oturmuş yığın
        float frontX, slopeNow, nextRumble, nextTrickle, nextDebris;
        SpriteRenderer massRenderer;
        SpriteMask[] strips, leftStrips;
        SpriteMask fill;
        float phaseA, phaseB;
        bool[] dropped;
        SpriteRenderer lowerMass;
        PourState[] pours;

        // Bir yarıktan alt tünele dökülen toprak: yarıktan inen akış ve tabanda büyüyen yığın.
        class PourState
        {
            public float x, started, height, half;
            public bool begun;
            public SpriteMask[] strips, sag;
            public float gapHalf;
            public EdgeCollider2D ground;
            public float nextClod;
        }
        float[] beamStarted;
        Coroutine intro;

        /// <summary>Kurulum (LevelBuilder). Dünya koordinatı.</summary>
        public void Configure(float trigger, float minY, float start, float floor, float roof, float sealAt,
            FallingRock[] fallingRocks, SpriteRenderer[] beamRenderers, Sprite[] beamSprites,
            Sprite rubbleSprite, Sprite[] clodSprites, BoxCollider2D sealBox)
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
            sealCollider = sealBox;
        }

        /// <summary>Kurulum (LevelBuilder): göçüğün üst kattaki yarıklardan alt tünele döküldüğü yerler. Dünya koordinatı.</summary>
        public void ConfigurePours(float[] xs, float[] gapHalves, float lowerFloor, float lowerCeiling)
        {
            pourXs = xs;
            pourGapHalves = gapHalves;
            lowerFloorY = lowerFloor;
            lowerCeilingY = lowerCeiling;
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
            enemies = FindObjectsByType<DesertGecko.Enemies.EnemyBase>(FindObjectsSortMode.None);
            foreach (TreasureChest chest in FindObjectsByType<TreasureChest>(FindObjectsSortMode.None))
                buriable.Add(chest.gameObject);
            foreach (DesertGecko.Collectibles.Crystal crystal in FindObjectsByType<DesertGecko.Collectibles.Crystal>(FindObjectsSortMode.None))
                buriable.Add(crystal.gameObject);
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
            intro = null;
            RestoreTime();
            if (follow != null)
            {
                follow.ClearFocus();
                follow.ResetZoom();
            }
            running = sealed_ = settled = slumping = false;
            slump = 0f;
            frontX = startX;
            slopeNow = slopeLength;
            for (int i = 0; i < dropped.Length; i++)
                dropped[i] = false;
            for (int i = 0; i < beamStarted.Length; i++)
            {
                beamStarted[i] = -1f;
                if (beams[i] != null && beamFrames != null && beamFrames.Length > 0)
                    beams[i].sprite = beamFrames[0];
            }
            ShowRubble(false);
            ResetPours();
            if (sealCollider != null)
                sealCollider.enabled = false;
        }

        void Update()
        {
            if (!running)
            {
                if (player == null || !player.IsAlive)
                    return;
                // Yalnız galeri koridorunun içinde başlar: tetikle mühür arasında, iskele ile tavan arasında. Ölüp
                // galeriden ileride (asansör katında) ya da alt tünelde doğan oyuncu göçüğü yeniden başlatmasın.
                Vector2 p = player.transform.position;
                if (p.x < triggerX || p.x > sealX || p.y < triggerMinY || p.y > roofY)
                    return;
                Begin(p);
            }

            UpdatePours(frontX);
            if (settled)
                return;

            // Cephe birikerek ilerler; mühür anında hızla çıkışa koşar ve yamacı kısalır (dik yığın)
            if (sealed_)
            {
                slopeNow = Mathf.MoveTowards(slopeNow, sealSlope, rushSpeed * 0.5f * Time.deltaTime);
                frontX = Mathf.MoveTowards(frontX, sealX + slopeNow, rushSpeed * Time.deltaTime);
            }
            else
                frontX = Mathf.Min(sealX, frontX + speed * Time.deltaTime);
            float front = frontX;
            DropRocks(front);
            BreakBeams(front);
            ShapeRubble(front, true);
            CrushInside(front);

            if (sealed_)
            {
                if (!slumping && Mathf.Approximately(slopeNow, sealSlope) && Mathf.Approximately(frontX, sealX + slopeNow))
                    BeginSlump();
                if (slumping)
                {
                    slump = Mathf.Clamp01((Time.time - slumpStarted) / slumpTime);
                    if (slump >= 1f)
                    {
                        ShapeRubble(front, false);
                        settled = true; // her şey durur
                    }
                }
                return;
            }
            Rumble(front);
            bool playerOut = player != null && player.transform.position.x > sealX + 0.6f;
            if (front >= sealX || playerOut)
                StartSeal();
        }

        // Mühür başlar: geçit hemen kapanır (çarpışma), kütle çıkışa koşar.
        void StartSeal()
        {
            sealed_ = true;
            if (sealCollider != null)
                sealCollider.enabled = true;
            CameraShake.Add(0.5f);
        }

        // Kütle yerine oturdu: son gümbürtü, toz, kısa donma; parça yağmuru ve titreşim biter.
        void BeginSlump()
        {
            slumping = true;
            slumpStarted = Time.time;
            Vector2 at = new Vector2(sealX, floorY + 1f);
            PixelBurst.Spawn(at, dustColor, 30, 4f, 1.2f);
            PixelBurst.Spawn(at, rockColor, 18, 5f, 0.7f);
            CameraShake.Add(0.85f);
            HitStop.Request(0.1f);
            // Eteğe yayılan toprak: öne doğru seken topaklar
            if (clods != null && clods.Length > 0)
                for (int i = 0; i < 6; i++)
                    Shatter.Spawn(clods[Random.Range(0, clods.Length)], new Vector2(PileTopX + Random.Range(0f, 1.5f), floorY + Random.Range(1f, 3f)),
                        new Vector2(Random.Range(1.5f, 4f), Random.Range(0f, 2f)), Color.white, 1f, null, rubbleOrder + 1);
        }

        void Begin(Vector2 p)
        {
            running = true;
            frontX = startX;
            slopeNow = slopeLength;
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
            float right = sealX + sealSlope + 1f; // mühürdeki yamacın sonuna kadar: yamaç dikey kesilmesin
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
            BuildPours();
            ShowRubble(false);
        }

        // --- Alt tünele dökülme ---
        // Alt tünel için ikinci sabit toprak yüzeyi (maskelerle görünür). Her yarığın altında dar şeritlerden bir yığın:
        // önce yükselir (yarıktan inen akış, yağan topaklar), tavana değince yana yayılır ve tüneli doldurur.
        void BuildPours()
        {
            if (pourXs == null || pourXs.Length == 0 || rubble == null)
                return;
            float left = MassLeft, right = sealX + sealSlope + 1f;
            lowerMass = new GameObject("GocukAltKutle").AddComponent<SpriteRenderer>();
            lowerMass.transform.SetParent(transform, false);
            lowerMass.sprite = rubble;
            lowerMass.drawMode = SpriteDrawMode.Tiled;
            lowerMass.size = new Vector2(right - left, floorY - lowerFloorY + 0.3f);
            lowerMass.transform.position = new Vector3((left + right) / 2f, floorY + 0.2f, 0f);
            lowerMass.sortingOrder = rubbleOrder;
            lowerMass.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

            pours = new PourState[pourXs.Length];
            int count = Mathf.CeilToInt(pourMaxHalf * 2f / pileStrip);
            for (int k = 0; k < pours.Length; k++)
            {
                var pour = new PourState { x = pourXs[k], strips = new SpriteMask[count] };
                pour.gapHalf = pourGapHalves != null && k < pourGapHalves.Length ? pourGapHalves[k] : 1.4f;
                for (int i = 0; i < count; i++)
                {
                    pour.strips[i] = MaskPiece("DokulenYigin");
                    pour.strips[i].transform.position = new Vector3(PileStripX(pour, i), lowerFloorY, 0f);
                }
                pour.sag = new SpriteMask[Mathf.CeilToInt(pour.gapHalf * 2f / pileStrip)];
                for (int i = 0; i < pour.sag.Length; i++)
                    pour.sag[i] = MaskPiece("DelikSarkmasi");
                var surface = new GameObject("DokulenYiginZemini");
                surface.transform.SetParent(transform, false);
                surface.transform.position = new Vector3(pour.x, lowerFloorY, 0f);
                int ground = LayerMask.NameToLayer(Core.GameLayers.Ground);
                if (ground >= 0)
                    surface.layer = ground;
                pour.ground = surface.AddComponent<EdgeCollider2D>();
                surface.AddComponent<NoClimbSurface>(); // yamaca yapışıp havada asılı kalınmasın: üstünde yürünür
                pour.ground.enabled = false;
                pours[k] = pour;
            }
        }

        float PileStripX(PourState pour, int i) => pour.x - pourMaxHalf + (i + 0.5f) * pileStrip;

        // Yığının bu x'teki yüksekliği: tepede yuvarlak, eteğe doğru yayvan; tavanda düzleşir.
        float PileHeight(PourState pour, float x, bool visual = true)
        {
            if (!pour.begun || pour.half <= 0f)
                return 0f;
            float u = Mathf.Abs(x - pour.x) / pour.half;
            if (u >= 1f)
                return 0f;
            // Eteğe doğru düzleşen, tepesi yuvarlak tepe: yürüyerek çıkılır (en dik yer ~ height/half * 1.3)
            float shape = u < 0.18f ? 1f - u * u * 1.6f : Mathf.Pow((1f - u) / 0.82f, 1.25f) * (1f - 0.18f * 0.18f * 1.6f);
            float h = pour.height * shape;
            if (visual)
                h += Ripple(x, false) * 0.35f * Mathf.Sin(u * Mathf.PI);
            return Mathf.Clamp(h, 0f, PileCap);
        }

        float PileCap => lowerCeilingY - lowerFloorY - pileHeadroom;

        void ResetPours()
        {
            foreach (GameObject reward in buried)
                if (reward != null)
                    reward.SetActive(true);
            buried.Clear();
            if (pours == null)
                return;
            if (lowerMass != null)
                lowerMass.enabled = false;
            foreach (PourState pour in pours)
            {
                pour.begun = false;
                pour.height = pour.half = 0f;
                foreach (SpriteMask m in pour.strips)
                    m.enabled = false;
                foreach (SpriteMask m in pour.sag)
                    m.enabled = false;
                pour.ground.enabled = false;
            }
        }

        void UpdatePours(float front)
        {
            if (pours == null)
                return;
            foreach (PourState pour in pours)
            {
                if (!pour.begun)
                {
                    if (front < pour.x)
                        continue;
                    pour.begun = true;
                    pour.started = Time.time;
                    CollapsePlanks(pour);
                    lowerMass.enabled = true;
                    PixelBurst.Spawn(new Vector2(pour.x, lowerCeilingY - 0.2f), dustColor, 16, 3f, 0.9f);
                }
                lowerMass.enabled = true;
                float t = Time.time - pour.started;
                float rise = PileCap / pourRise;
                pour.height = Mathf.Min(PileCap, t * pourRise);
                float spread = Mathf.Max(0f, t - rise) * pourSpread;
                pour.half = Mathf.Min(pourMaxHalf, Mathf.Max(1.2f, pour.height * pileSpreadRatio) + spread);
                bool full = pour.half >= pourMaxHalf;

                for (int i = 0; i < pour.strips.Length; i++)
                {
                    float x = PileStripX(pour, i);
                    float h = PileHeight(pour, x);
                    SpriteMask m = pour.strips[i];
                    m.enabled = h > 0.02f;
                    if (m.enabled)
                    {
                        m.transform.position = new Vector3(x, lowerFloorY + h, 0f);
                        m.transform.localScale = new Vector3(pileStrip + 0.01f, h + 0.05f, 1f);
                    }
                }

                UpdatePileGround(pour);
                ShapeSag(pour, t);
                BuryEnemies(pour);
                BuryRewards(pour);

                // Yarıktan dökülen toprak: yoğun topak yağmuru ve toz (yığın en geniş haline varınca kesilir)
                if (!full && Time.time >= pour.nextClod && clods != null && clods.Length > 0)
                {
                    pour.nextClod = Time.time + 0.035f;
                    Shatter.Spawn(clods[Random.Range(0, clods.Length)], new Vector2(pour.x + Random.Range(-0.6f, 0.6f), lowerCeilingY - 0.15f),
                        new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(-3f, -0.5f)), Color.white, 1f, null, rubbleOrder + 1);
                    if (Random.value < 0.5f)
                        Shatter.Chunks(new Vector2(pour.x + Random.Range(-0.5f, 0.5f), lowerCeilingY - 0.1f), dustColor * 0.8f, 2,
                            new Vector2(Random.Range(-0.3f, 0.3f), -0.8f), 0.6f);
                    if (Random.value < 0.25f)
                        PixelBurst.Spawn(new Vector2(pour.x + Random.Range(-pour.half, pour.half) * 0.7f, lowerFloorY + PileHeight(pour, pour.x) * 0.3f + 0.3f),
                            dustColor, 5, 2f, 0.7f);
                }
            }
        }

        // Delikten sarkan toprak: üst kattaki yarığın içinde, iskelenin kalınlığı boyunca aşağı doğru şişen düzensiz göbek.
        // Yarığın tavanı düz bir çizgi gibi görünmesin; toprak delikten taşıyor gibi okunsun.
        void ShapeSag(PourState pour, float t)
        {
            float grow = Mathf.Clamp01(t / 0.8f);
            float top = floorY + 0.15f;
            for (int i = 0; i < pour.sag.Length; i++)
            {
                float x = pour.x - pour.gapHalf + (i + 0.5f) * pileStrip;
                float u = Mathf.Abs(x - pour.x) / pour.gapHalf;
                float bottom = lowerCeilingY - grow * (sagDepth * (1f - u * u) + Ripple(x, true) * 0.6f);
                SpriteMask m = pour.sag[i];
                m.enabled = true;
                m.transform.position = new Vector3(x, top, 0f);
                m.transform.localScale = new Vector3(pileStrip + 0.01f, Mathf.Max(0.05f, top - bottom), 1f);
            }
        }

        // Dökülen toprak değdiği düşmanı gömer: yığının içinde ya da yüzeyinde kalan ölür. Yoksa göçük tıkacının
        // muhafızı toprağın altında ölümsüz kalır (tıkaç hiç açılmaz) ya da yığının eğimine sıkışıp takılırdı.
        void BuryEnemies(PourState pour)
        {
            if (enemies == null || pour.half <= 0.3f)
                return;
            foreach (var enemy in enemies)
            {
                if (enemy == null || !enemy.IsAlive)
                    continue;
                Vector2 e = enemy.transform.position;
                if (Mathf.Abs(e.x - pour.x) >= pour.half || e.y < lowerFloorY - 0.5f || e.y > lowerCeilingY)
                    continue;
                if (e.y > lowerFloorY + PileHeight(pour, e.x, false) + 0.35f)
                    continue;
                PixelBurst.Spawn(e + Vector2.up * 0.5f, dustColor, 18, 3f, 0.9f);
                enemy.TakeDamage(new Core.DamageInfo(999, Vector2.up, Core.DamageKind.Explosion));
            }
        }

        // Yığın tamamen örttüğü sandığı ve altını gömer: görünmez, alınamaz (oyuncu yeniden doğunca geri gelir).
        void BuryRewards(PourState pour)
        {
            for (int i = buriable.Count - 1; i >= 0; i--)
            {
                GameObject reward = buriable[i];
                if (reward == null || !reward.activeSelf)
                    continue;
                Vector2 r = reward.transform.position;
                if (Mathf.Abs(r.x - pour.x) >= pour.half || r.y < lowerFloorY - 0.5f || r.y > lowerCeilingY)
                    continue;
                float top = r.y + (reward.GetComponent<TreasureChest>() != null ? 1.1f : 0.3f);
                if (lowerFloorY + PileHeight(pour, r.x, false) < top)
                    continue;
                PixelBurst.Spawn(r + Vector2.up * 0.3f, dustColor, 8, 1.5f, 0.6f);
                reward.SetActive(false);
                buried.Add(reward);
            }
        }

        // Yarığın üstündeki çürük tahtalar toprağın ağırlığıyla çöker.
        void CollapsePlanks(PourState pour)
        {
            foreach (Collider2D c in Physics2D.OverlapBoxAll(new Vector2(pour.x, floorY - 0.2f), new Vector2(pour.gapHalf * 2f + 0.5f, 1f), 0f))
                if (c.GetComponent<CrumblingPlatform>() is CrumblingPlatform plank)
                    plank.Collapse();
        }

        // Yığın zemindir: yüzeyi boyunca kenar çarpıştırıcı (Ground). Üstünde yürünür, tırmanılır; büyürken üstündekini
        // yukarı iter. Öldürmez: tavana kadar dolmaz, üstünden geçecek yer kalır.
        void UpdatePileGround(PourState pour)
        {
            if (pour.half <= 0.2f)
            {
                pour.ground.enabled = false;
                return;
            }
            const int Samples = 24;
            var points = new Vector2[Samples + 1];
            for (int i = 0; i <= Samples; i++)
            {
                float dx = Mathf.Lerp(-pour.half, pour.half, i / (float)Samples);
                points[i] = new Vector2(dx, PileHeight(pour, pour.x + dx, false)); // çarpışma pürüzsüz: takılmadan yürünür
            }
            pour.ground.points = points;
            pour.ground.enabled = true;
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
            float t = Mathf.Clamp01(d / slopeNow);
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

        float PileTopX => sealX - 0.5f;

        // Bir şeridin kapladığı aralık (alt, üst). Koşarken kütle üstten sarkar (kenar EdgeAt). Durunca sarkan kısım
        // çöker: alt kenar yere iner, üst kenar yığının profiline düşer. Yığın tepede dik, eteğe doğru yayvan
        // ((1-u)^1.8), eteği mührün önüne uzanır: oturmuş toprak gibi sola yatık.
        void Coverage(float x, float front, float top, out float lo, out float hi)
        {
            lo = EdgeAt(x, front, !slumping);
            hi = top;
            if (slump <= 0f)
                return;
            float pileHi = top;
            if (x > PileTopX)
            {
                float u = Mathf.Clamp01((x - PileTopX) / pileToe);
                float h = (top - floorY) * Mathf.Pow(1f - u, 1.8f) + Ripple(x, false) * 0.6f * Mathf.Sin(u * Mathf.PI);
                pileHi = floorY + Mathf.Max(0f, h);
            }
            float k = slump * slump * (3f - 2f * slump);
            lo = Mathf.Lerp(lo, floorY, k);
            hi = Mathf.Lerp(hi, pileHi, k);
        }

        static void SetStrip(SpriteMask mask, float width, float top, float edge, float x)
        {
            mask.transform.position = new Vector3(x, top, 0f);
            mask.transform.localScale = new Vector3(width, Mathf.Max(0f, top - edge), 1f);
        }

        /// <summary>Editör önizlemesi: dökülme başlayalı t saniye olmuş alt tünel yığınları.</summary>
        public void PreviewPours(float t)
        {
            if (strips == null)
                BuildRubble();
            if (pours == null)
                return;
            foreach (PourState pour in pours)
            {
                pour.begun = true;
                pour.started = Time.time - t;
            }
            UpdatePours(sealX);
        }

        /// <summary>Editör önizlemesi: mühür oturmuş son hali.</summary>
        public void PreviewSettled()
        {
            if (strips == null)
                BuildRubble();
            slopeNow = sealSlope;
            slump = 1f;
            ShapeRubble(sealX + sealSlope, false);
        }

        /// <summary>Editör önizlemesi: kütleyi cephe bu x'teyken çizer (parça saçmaz).</summary>
        public void PreviewAt(float front)
        {
            if (strips == null)
                BuildRubble();
            if (slopeNow <= 0f)
                slopeNow = slopeLength;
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
                if (visible)
                {
                    Coverage(x, front, top, out float lo, out float hi);
                    visible = hi - lo > 0.01f;
                    if (visible)
                        SetStrip(strips[i], w, hi, lo, x);
                }
                strips[i].enabled = visible;
            }
            // Sol uç şeritleri: sabit yerlerinde, kenarları cepheyle birlikte hesaplanır
            for (int i = 0; i < leftStrips.Length; i++)
            {
                float x = LeftStripX(i);
                bool visible = x < front;
                leftStrips[i].enabled = visible;
                if (visible)
                    SetStrip(leftStrips[i], w, top, EdgeAt(x, front, front - x < slopeNow), x);
            }
            // Ardı: tek geniş maske
            float fillRight = front - slopeNow;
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
                var from = new Vector2(front - Random.Range(-0.3f, slopeNow * 0.55f), roofY - 0.2f);
                var velocity = new Vector2(Random.Range(-0.6f, 1.8f), Random.Range(-2f, 0f));
                Shatter.Spawn(clod, from, velocity, Color.white, 1f, null, rubbleOrder + 1);
            }
            if (Random.value < 0.4f)
                Shatter.Chunks(new Vector2(front - Random.Range(0f, 1.5f), roofY - 0.1f), dustColor * 0.8f, 2,
                    new Vector2(Random.Range(0f, 0.5f), -0.5f), 0.5f);
            if (Random.value < 0.3f)
                PixelBurst.Spawn(new Vector2(front - slopeNow * Random.Range(0.6f, 1f), floorY + 0.25f), dustColor, 6, 2.2f, 0.8f);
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
    }
}
