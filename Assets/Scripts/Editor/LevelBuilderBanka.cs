using DesertGecko.Environment;
using DesertGecko.Levels;
using UnityEditor;
using UnityEngine;

namespace DesertGecko.EditorTools
{
    public static partial class LevelBuilder
    {
        // =====================================================================
        // Harabe Banka (Level 1, Kanyon Duvarları'nın ortası). Soyulmuş, yıkık, üç katlı taş banka + çatı katı.
        // Gila kapıdan girince kapı çöker: çıkış yalnızca çatı katındaki kaçış kapısı, o da kilitli.
        //   1. kat (lobi)    : gişe, düşmanlar; tavandaki delikten çift zıplayıp çıkılır
        //   2. kat           : solda patronun odası (tablolar, masa, KASA: şifre lazım), sağda koridor, kırık merdiven
        //   3. kat (arşiv)   : solda kasanın şifresini yazan not, sağda düşmanlar ve çatı katına tırmanılan taş sütun
        //   Çatı katı        : kilitli kaçış kapısı (zorlanır, açılmaz)
        // Dönüş: deliklerden aşağı inilir, not okunduysa kasa açılır, anahtar alınır, yukarı çıkılıp kapı açılır.
        // Kat arası 3.75 birim: tek zıplama (2.8) yetmez, çift zıplama (5) deliği rahat geçer.
        // =====================================================================
        const float BankF1 = 1f, BankF2 = 4.75f, BankF3 = 8.5f, BankF4 = 12.25f, BankRoof = 16.7f;
        const float BankLeft = 49f, BankRight = 92f;
        const float BankSlab = 25f / 32f;  // döşeme kalınlığı (banka_doseme görselinin boyu)
        const float BankDoorTop = 3.1f;    // kapı boşluklarının yüksekliği
        const float BankWallThick = 1f;    // dış duvarların kalınlığı
        const float BankCapWidth = 27f / 32f; // korniş başlığının genişliği (kornişin boyuna küçültülmüş kare görsel)

        /// <summary>Açık sahneleri kaydeder, sonra Level 1'i kurar (kullanıcı onaylayınca köprüden çağrılır).</summary>
        public static string SaveAndBuildLevel1()
        {
            if (EditorApplication.isPlaying)
                return "Play modunda kurulamaz.";
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
            return BuildLevel1();
        }

        /// <summary>Harabe bankayı görüntüler (sahneyi kaydetmez): tamamı geniş açıyla, sonra her kat. Temp/Screenshots/banka_*.png</summary>
        public static string PreviewBank()
        {
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    return "Açık sahnede kaydedilmemiş değişiklik var, önce kaydedin."; // sahneyi yeniden açıp değişiklikleri silmesin
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene($"{SceneFolder}/Level_1.unity");
            Camera cam = Camera.main;
            float size = cam.orthographicSize;
            cam.orthographicSize = 13f;
            SceneCapture.Capture("Temp/Screenshots/banka_tamami.png", new Vector3(KanyonX + 70f, 10f, -10f));
            cam.orthographicSize = size;
            foreach (var (x, y) in new[] { (KanyonX + 44f, 3f), (KanyonX + 70f, 3f), (KanyonX + 58f, 7f), (KanyonX + 80f, 7f),
                         (KanyonX + 58f, 11.5f), (KanyonX + 84f, 11.5f), (KanyonX + 70f, 16f), (KanyonX + 92f, 15.5f) })
                SceneCapture.Capture($"Temp/Screenshots/banka_{x - KanyonX:0}_{y:0}.png", new Vector3(x, y, -10f));
            return "tamam";
        }

        static void HarabeBanka(LevelPainter p)
        {
            const float storey = BankF2 - BankF1 - BankSlab; // panel yerden tavanın altına: pencere kirişe girmesin

            // --- Dışarısı: soyulmuş bankanın önü. Yanmış posta arabası, iskeletler. ---
            p.PlaceSign(37.2f, BankF1, "Harabe Banka");
            p.BankProp("kafatasi_yigin", 39.8f, BankF1 - 0.05f);
            p.BurningWagon(41.6f, BankF1);
            p.BankProp("iskelet_yatan", 36.4f, BankF1 - 0.05f, -9);
            p.BankProp("inek_kafatasi", 34.4f, BankF1 - 0.05f, -9);
            p.Bug(38.2f, BankF1 + 1.4f);

            // --- Kabuk: duvarlar, çatı, kat döşemeleri ---
            // Yan duvarlar kesit: kapılar duvarın içindeki boşluklar (yandan görünüş)
            // Duvarlar 1 birim kalın: 2D kesitte ince bir duvar olarak görünsün
            p.BankWall(BankLeft - BankWallThick, BankLeft, BankF1 + BankDoorTop, BankRoof - 27f / 32f); // kornişin altında biter
            p.BankEntrance(BankLeft - BankWallThick, BankLeft, BankF1, BankF1 + BankDoorTop, 53f);
            p.BankWall(BankRight, BankRight + BankWallThick, BankF1, BankF4, 1);
            p.BankWall(BankRight, BankRight + BankWallThick, BankF4 + BankDoorTop, BankRoof - 27f / 32f, 1);
            p.BankProp("kaide", BankRight + BankWallThick / 2f, BankF1 - 0.05f, LevelPainter.BankWallOrder + 2); // duvarın taş kaidesi
            p.BankFloor(BankLeft - BankWallThick, BankRight + BankWallThick, BankRoof); // çatı katının tavanı
            p.BankCornice(BankLeft - BankWallThick, BankRight + BankWallThick, BankRoof - 27f / 32f); // üstü çatıyla aynı hizada
            p.CorniceEnds(BankLeft - BankWallThick, BankRight + BankWallThick, BankRoof - 27f / 32f); // korniş duvarın dış yüzünde biter, başlık oradan bağlanır
            p.BankRoofTop(BankLeft - BankWallThick - BankCapWidth, BankRight + BankWallThick + BankCapWidth, BankRoof); // eğim korniş başlığının dış ucundan başlar
            p.BankGroundFloor(BankLeft - BankWallThick, BankRight + BankWallThick, BankF1);

            p.BankFloor(BankLeft, 83f, BankF2, brokenRight: true);        // lobiden çıkış deliği: 83-87
            p.BankFloor(87f, BankRight, BankF2, brokenLeft: true);
            p.BankFloor(BankLeft, 64f, BankF3, brokenRight: true);        // merdiven boşluğu: 64-72
            p.BankFloor(72f, BankRight, BankF3, brokenLeft: true);
            p.BankFloor(BankLeft, 86f, BankF4, brokenRight: true);        // çatı katına çıkış: 86-89.5
            p.BankClimbPillar(89.5f, BankRight, BankF3, BankF4);
            p.BankFloor(89.5f, BankRight, BankF4); // sütunun tepesi çatı katının döşemesi: kapının önü

            // --- Arka duvarlar ---
            p.BankPanels(BankLeft, BankRight, BankF1, storey, "duvar_pencere", "duvar_kirik_pencere", "duvar_pencere", "duvar_delik",
                "duvar_pencere", "duvar_kirik_pencere", "duvar_pencere", "duvar_kirik_pencere");
            p.BankPanels(BankLeft, 62f, BankF2, storey, "duvar_patron", "duvar_patron_yirtik");
            p.BankPanels(62f, BankRight, BankF2, storey, "duvar_kirik_pencere", "duvar_pencere", "duvar_delik", "duvar_pencere", "duvar_kirik_pencere");
            p.BankPanels(BankLeft, BankRight, BankF3, storey, "duvar_pencere", "duvar_pencere", "duvar_kirik_pencere", "duvar_pencere",
                "duvar_delik", "duvar_pencere", "duvar_kirik_pencere", "duvar_pencere");
            p.BankPanels(BankLeft, BankRight, BankF4, BankRoof - BankSlab - BankF4, "duvar_cati", "duvar_cati", "duvar_cati", "duvar_cati",
                "duvar_cati", "duvar_cati", "duvar_cati");

            // --- 1. kat: lobi. İçeri girilince kapı çöker; checkpoint kapının hemen içinde. ---
            // Bütün bina tek checkpoint: içeri girince Gila ölürse kapının hemen içinde doğar (görselsiz)
            p.SilentCheckpoint(50.6f, BankF1);
            p.BankProp("bank", 56f, BankF1 - 0.05f);
            p.BankProp("gise", 64.5f, BankF1 - 0.05f, LevelPainter.BankPropOrder, 0.9f);
            p.BankProp("para_dagilmis", 68.3f, BankF1 - 0.05f, -9);
            p.BankProp("devrik_masa", 75.5f, BankF1 - 0.05f);
            p.BankProp("tukuruk", 77.5f, BankF1 - 0.05f);
            p.BankProp("moloz_orta", 84.2f, BankF1 - 0.05f, -9);
            p.BankProp("moloz_kucuk", 86.4f, BankF1 - 0.05f, -9);
            p.BankProp("kagit_yigini", 89.6f, BankF1 - 0.05f, LevelPainter.BankPropOrder, 0.5f);
            p.BankLamp(60f, BankF2 - BankSlab);
            p.BankLamp(76f, BankF2 - BankSlab);
            p.BankHang("sarkan_tahta", 79.4f, BankF2 - BankSlab, LevelPainter.BankSlabOrder - 1);
            p.Sign(58.5f, BankF1, "Yılan ölünce silahı düşer: üstünden geç\nK: ateş et, W + K: yukarı nişan");
            p.Scorpion(61.5f, BankF1);
            p.Snake(71f, BankF1);
            p.Scorpion(80f, BankF1);
            p.CrystalLine(66f, BankF1 + 0.7f, 3, 1f);
            p.Sign(81.5f, BankF1, "Tavandaki delikten\nçift zıplayarak yukarı çık");
            p.CrystalLine(85f, 2.6f, 3, 1.1f, vertical: true);

            // --- 2. kat: patronun odası (solda) ve koridor ---
            p.BankProp("saat", 50.4f, BankF2 - 0.05f);
            p.BankProp("tablo_mesa", 54f, BankF2 + 1.5f, LevelPainter.BankPropOrder - 1);
            p.BankProp("tablo_banker", 57.8f, BankF2 + 1.35f, LevelPainter.BankPropOrder - 1);
            
            p.BankProp("koltuk", 58.9f, BankF2 - 0.05f, LevelPainter.BankPropOrder - 1);
            p.BankProp("masa", 57.6f, BankF2 - 0.05f);
            p.BankProp("avize", 54.6f, BankF2 - 0.05f, -9);
            p.BankProp("kagitlar_yerde", 60.8f, BankF2 - 0.05f, -9);
            p.Scorpion(56f, BankF2);
            p.BankProp("dolap", 64f, BankF2 - 0.05f);
            p.BankProp("devrik_sandalye", 75.5f, BankF2 - 0.05f);
            p.BankProp("avize_2", 79.5f, BankF2 - 0.05f, -9);
            p.BankStairs(71.5f, BankF2, 66.5f, BankF3 - 1f);
            p.BankHang("sarkan_tahta", 85f, BankF3 - BankSlab, LevelPainter.BankSlabOrder - 1);
            p.BankLamp(82f, BankF3 - BankSlab);
            p.Jackal(78f, BankF2);
            p.Bug(73.5f, BankF2 + 1.3f);
            p.Sign(85.5f, BankF2, "J: uzaktaki silahı dille çek\nS + K: elindeki silahı bırak");
            p.CrystalLine(76f, BankF2 + 1.7f, 3, 1f);

            // --- 3. kat: arşiv. Solda şifre notu, sağda çatı katına tırmanılan taş sütun ---
            NotePickup note = p.Note(55.7f, BankF3,
                "Patron Bey,\n\nKasanın şifresini yine\nunutmayın diye yazıyorum:\n\n7 - 3 - 9\n\n" +
                "Çatıdaki kaçış kapısının\nanahtarı kasada duruyor.\n\n- Veznedar");
            p.BankProp("not_masa", 54f, BankF3 - 0.05f);
            p.BankProp("arsiv", 50.6f, BankF3 - 0.05f, LevelPainter.BankPropOrder, 0.88f);
            p.BankProp("kagit_yigini", 59.5f, BankF3 - 0.05f, -9, 0.5f);
            p.BankProp("arsiv", 62.3f, BankF3 - 0.05f, LevelPainter.BankPropOrder, 0.88f);
            p.BankLamp(57f, BankF4 - BankSlab);
            p.Snake(60.5f, BankF3);
            p.BankProp("kitaplik", 76.5f, BankF3 - 0.05f, LevelPainter.BankPropOrder, 0.88f);
            p.BankProp("para_cuvali", 80.5f, BankF3 - 0.05f);
            p.BankProp("para_torba", 84f, BankF3 - 0.05f, -9);
            p.Scorpion(79f, BankF3);
            p.Jackal(85f, BankF3);
            p.CrystalLine(80f, BankF3 + 1.7f, 3, 1f);
            p.Sign(87.6f, BankF3, "Sütuna yapış, tırman");
            p.BankProp("tablo_egri", 86.6f, BankF3 + 0.9f, LevelPainter.BankPropOrder - 1, 0.85f); // merdivenin solunda eğri tablo

            // --- Çatı katı: kilitli kaçış kapısı ---
            p.DynamiteCrate(52f, BankF4);
            p.BankProp("sandik_yigini", 59f, BankF4 - 0.05f);
            p.BankProp("varil", 64f, BankF4 - 0.05f);
            p.BankProp("dusen_kiris", 76f, BankF4 - 0.05f, -9);
            p.BankProp("moloz_buyuk", 82f, BankF4 - 0.05f, -9);
            p.Snake(70f, BankF4);
            p.Bug(56f, BankF4 + 1.3f);
            p.CrystalLine(66.5f, BankF4 + 1.6f, 4, 1f);

            BankKey key = p.Vault(51.6f, BankF2, note, "7 - 3 - 9");
            p.EscapeDoor(BankRight, BankRight + BankWallThick, BankF4, BankF4 + BankDoorTop, key);

            // --- Dışarı: kapının önündeki kırık saçak, karşı tepeye atlanır ---
            p.BankFloor(BankRight + BankWallThick, 96.2f, BankF4, brokenRight: true);
            p.BankProp("iskelet_oturan", 96.6f, BankF1 - 0.05f);
            p.BankProp("teker", 98.2f, BankF1 - 0.05f, -9);
            p.ArrowSign(95.2f, BankF4, "sag");
        }

        // Level 1 Harabe Banka parçaları. Görseller tools/gemini_banka_isle.py çıktısı (Props/banka_*).
        internal partial class LevelPainter
        {
            internal const int BankPanelOrder = -16, BankPillarOrder = -15, BankPropOrder = -12, BankSlabOrder = 2, BankWallOrder = 3;
            const string BankFont = "Assets/Fonts/Merriweather-Bold.ttf";

            static Sprite BankArt(string name) => TestSceneBuilder.Prop("banka_" + name);

            /// <summary>Çarpışmasız banka görseli (alt orta pivot): x yerel, y dünya.</summary>
            public SpriteRenderer BankProp(string name, float x, float y, int order = BankPropOrder, float scale = 1f, bool flip = false)
            {
                Sprite s = BankArt(name);
                var sr = new GameObject("banka_" + name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(x + OriginX, y, 0f);
                sr.transform.localScale = Vector3.one * scale;
                sr.sprite = s;
                sr.flipX = flip;
                sr.sortingOrder = order;
                if (s != null)
                {
                    float half = s.bounds.size.x * scale / 2f;
                    occupied.Add((x + OriginX, half));
                }
                return sr;
            }

            /// <summary>Tavandan sarkan eşya (lamba, kırık tahtalar): üst kenarı ceilingY'de.</summary>
            public SpriteRenderer BankHang(string name, float x, float ceilingY, int order = BankPropOrder)
            {
                Sprite s = BankArt(name);
                return BankProp(name, x, ceilingY - (s != null ? s.bounds.size.y : 0f), order);
            }

            /// <summary>
            /// Bir katın arka duvarı: x0..x1 arası sprites sayısınca eşit panele bölünür, her panel kat yüksekliğine
            /// gerilir; panellerin birleşim yerlerine taş sütun gelir (dikişler görünmesin).
            /// </summary>
            public void BankPanels(float x0, float x1, float floor, float height, params string[] sprites)
            {
                float w = (x1 - x0) / sprites.Length;
                // Arkada kat boyunda düz taş dolgu: üstteki döşemede delik olan yerde panelin üstü boş kalmasın
                SpriteRenderer back = TiledArt(decor, Name("PanelArkasi"), BankArt("duvar_dolgu"), new Vector2((x0 + x1) / 2f + OriginX, floor),
                    new Vector2(x1 - x0, height + BankSlab), BankPanelOrder - 1);
                back.color = new Color(0.9f, 0.88f, 0.86f);
                for (int i = 0; i < sprites.Length; i++)
                {
                    Sprite s = BankArt(sprites[i]);
                    var sr = BankProp(sprites[i], x0 + w * (i + 0.5f), floor, BankPanelOrder);
                    // Komşu panelle 2 piksel üst üste biner: birleşimde çizgi kalmasın
                    sr.transform.localScale = new Vector3((w + 2f / 32f) / s.bounds.size.x, height / s.bounds.size.y, 1f);
                }
                bareGround.Add((x0 + OriginX, x1 + OriginX)); // binanın içine çalı serpilmez
                indoors.Add((x0 + OriginX - 3f, x1 + OriginX + 3f)); // duvarların dibine de
            }

            /// <summary>
            /// Kat döşemesi: tahta ve taş kiriş, üstünde yürünür, altından geçilmez (deliklerden zıplanıp çıkılır).
            /// Deliğe bakan uç kırık çizilir: kırık tahtalar sarkar.
            /// </summary>
            public void BankFloor(float x0, float x1, float top, bool brokenLeft = false, bool brokenRight = false)
            {
                float wx0 = x0 + OriginX, wx1 = x1 + OriginX;
                Sprite s = BankArt("doseme");
                float h = s.bounds.size.y;
                // Kırık uç döşemenin devamı (aynı doku, aynı boy): döşemenin görseli kırık parçanın başladığı yerde biter
                float endW = BankArt("doseme_kirik_sag").bounds.size.x;
                float vx0 = wx0 + (brokenLeft ? endW : 0f), vx1 = wx1 - (brokenRight ? endW : 0f);
                SpriteRenderer sr = TiledArt(geometry, Name("BankaDoseme"), s, new Vector2((vx0 + vx1) / 2f, top - h),
                    new Vector2(vx1 - vx0, h), BankSlabOrder);
                sr.gameObject.layer = ctx.GroundLayer;
                var col = sr.gameObject.AddComponent<BoxCollider2D>();
                col.size = new Vector2(wx1 - wx0, h);
                col.offset = new Vector2((wx0 + wx1) / 2f - (vx0 + vx1) / 2f, h / 2f);
                sr.gameObject.AddComponent<NoClimbSurface>(); // döşemenin ucuna yapışıp kat atlanmasın
                platforms.Add((wx0, wx1, top));
                bankFloors.Add((x0, x1, top));
                // Kırık parçanın üstü döşemenin üstüyle aynı hizada; altından kıymıklar sarkar
                float endH = BankArt("doseme_kirik_sag").bounds.size.y;
                if (brokenRight)
                    BankProp("doseme_kirik_sag", vx1 - OriginX + endW / 2f, top - endH, BankSlabOrder);
                if (brokenLeft)
                    BankProp("doseme_kirik_sol", vx0 - OriginX - endW / 2f, top - endH, BankSlabOrder);
            }

            /// <summary>
            /// Dış duvar: tırmanılmaz katı blok (Default katmanı). Görüntüsü binanın köşesi: iç duvarlarla aynı taştan
            /// dolgu, önünde dış kenarı girintili-çıkıntılı köşe taşları (dikey tekrar eder). outerSide: -1 sol duvar.
            /// </summary>
            public void BankWall(float x0, float x1, float y0, float y1, int outerSide = -1)
            {
                float wx0 = x0 + OriginX, wx1 = x1 + OriginX;
                var go = new GameObject(Name("BankaDuvar")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(geometry);
                go.transform.position = new Vector2((wx0 + wx1) / 2f, (y0 + y1) / 2f);
                go.AddComponent<BoxCollider2D>().size = new Vector2(wx1 - wx0, y1 - y0);
                // Düz cephe: iç duvarla aynı taş, biraz koyu (dış yüz gölgede), iki kenarında düz koyu çizgi
                var size = new Vector2(wx1 - wx0, y1 - y0);
                SpriteRenderer fill = TiledArt(geometry, Name("BankaDuvarDolgu"), BankArt("duvar_dolgu"), new Vector2((wx0 + wx1) / 2f, y0), size, BankWallOrder);
                fill.color = new Color(0.86f, 0.84f, 0.82f);
                var edge = new Color32(0x2A, 0x22, 0x1C, 0xFF);
                SolidRect(geometry, Name("DuvarKenari"), wx0, wx0 + 2f / 32f, y0, y1, edge, BankWallOrder + 1);
                SolidRect(geometry, Name("DuvarKenari"), wx1 - 2f / 32f, wx1, y0, y1, edge, BankWallOrder + 1);
            }

            /// <summary>Panellerin arasındaki taş sütun (çarpışmasız), kat yüksekliğine gerilir.</summary>
            /// <summary>Görselsiz checkpoint (bina içi): totem, ışık ve ses kapalı, yalnız doğma noktası.</summary>
            public void SilentCheckpoint(float x, float floor)
            {
                Checkpoint(x, floor, 4f);
                Transform cp = actors.GetChild(actors.childCount - 1);
                foreach (var r in cp.GetComponentsInChildren<Renderer>(true))
                    r.enabled = false;
                foreach (var l in cp.GetComponentsInChildren<UnityEngine.Rendering.Universal.Light2D>(true))
                    l.enabled = false;
                foreach (var a in cp.GetComponentsInChildren<AudioSource>(true))
                    a.mute = true;
                var so = new SerializedObject(cp.GetComponent<DesertGecko.Environment.Checkpoint>());
                so.FindProperty("silent").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                occupied.RemoveAt(occupied.Count - 1);
            }

            /// <summary>Kurulan banka döşemeleri (yerel x): sütunlar üstlerinde döşeme olan yerlere konur.</summary>
            readonly System.Collections.Generic.List<(float x0, float x1, float top)> bankFloors =
                new System.Collections.Generic.List<(float, float, float)>();

            public void BankPillar(float x, float floor, float height, bool cracked = false)
            {
                // Sütun tavanı taşır: üstünde döşeme yoksa (delik, merdiven boşluğu) konmaz; varsa tam döşemenin
                // altına kadar uzanır, başlığı tavana değer
                float ceiling = float.MaxValue;
                foreach (var f in bankFloors)
                    if (f.top > floor + 0.5f && f.top <= floor + height + BankSlab + 0.1f && x > f.x0 + 2.7f && x < f.x1 - 2.7f)
                        ceiling = Mathf.Min(ceiling, f.top - BankSlab);
                if (ceiling == float.MaxValue)
                    return;
                // Altı ve üstü döşemenin arkasına biraz gömülür: tabanı yere, başlığı tavana oturur
                height = ceiling - floor + 0.35f;
                string name = cracked ? "sutun_catlak" : "sutun";
                var p = BankProp(name, x, floor - 0.2f, BankPillarOrder);
                p.transform.localScale = new Vector3(0.8f, height / p.sprite.bounds.size.y, 1f);
            }

            /// <summary>
            /// Tırmanılan taş sütun (x0..x1, alttan üste): sol yüzüne yapışılıp çıkılır, tepesi üst katın döşemesiyle
            /// aynı hizada. Önüne eski bir ip merdiven çizilir.
            /// </summary>
            public void BankClimbPillar(float x0, float x1, float bottom, float top)
            {
                float wx0 = x0 + OriginX, wx1 = x1 + OriginX;
                SpriteRenderer sr = TiledArt(geometry, Name("TirmanmaSutunu"), BankArt("duvar_dolgu"), new Vector2((wx0 + wx1) / 2f, bottom),
                    new Vector2(wx1 - wx0, top - bottom), BankSlabOrder);
                sr.gameObject.layer = ctx.GroundLayer;
                var col = sr.gameObject.AddComponent<BoxCollider2D>();
                col.size = new Vector2(wx1 - wx0, top - bottom);
                col.offset = new Vector2(0f, (top - bottom) / 2f);
                platforms.Add((wx0, wx1, top));
                Ladder(x0 - 0.1f, bottom, top);
            }

            /// <summary>
            /// Yayvan çatı: korniş hizasından ortaya düz eğimle yükselen alçak beşik çatı. Saçağın iki ucunda oymalı
            /// tahta, eğimin üstünde baca ve çatı pencereleri. Üstünde yürünür: iki eğim (RoofSlope).
            /// </summary>
            public void BankRoofTop(float x0, float x1, float baseY)
            {
                // Eğimli, alçak beşik çatı: düz kenarlı tek görsel (tools/gemini_banka_isle.py: banka_cati_ucgen,
                // ROOF_W x ROOF_H birim), binanın genişliğine oturtulur
                const float rise = 3.4f;
                Sprite roof = BankArt("cati_ucgen");
                float cx = (x0 + x1) / 2f;
                var sr = BankProp("cati_ucgen", cx, baseY - 0.05f, BankWallOrder + 2);
                sr.transform.localScale = new Vector3((x1 - x0) / roof.bounds.size.x, 1f, 1f);
                float top = baseY + rise;
                // Saçak uçları, baca, çatı pencereleri (eğimin üstüne oturur)
                float half = (x1 - x0) / 2f;
                float SlopeY(float x) => baseY + rise * (1f - Mathf.Abs(x - cx) / half);
                BankProp("baca", cx + 7f, SlopeY(cx + 7f) - 0.6f, BankWallOrder + 1);
                foreach (float dx in new[] { -14f, -5f, 9f })
                    BankProp("cati_penceresi", cx + dx, SlopeY(cx + dx) - 1.7f, BankWallOrder + 4);
                // Üstünde yürünür: saçaktan mahyaya iki eğim
                SlopeLine(x0 + OriginX, baseY, cx + OriginX, top);
                SlopeLine(cx + OriginX, top, x1 + OriginX, baseY);
            }

            /// <summary>Binanın altında 2 birimlik taş temel, üstü tahta döşeme (yalnız görüntü); temelin altı toprak.</summary>
            public void BankGroundFloor(float x0, float x1, float y)
            {
                float wx0 = x0 + OriginX, wx1 = x1 + OriginX;
                // Taş temel zeminin 2 birim altına kadar iner, altı yine toprak
                const float depth = 2f;
                SpriteRenderer found = TiledArt(decor, Name("BankaTemel"), BankArt("duvar_dolgu"), new Vector2((wx0 + wx1) / 2f, y - depth),
                    new Vector2(wx1 - wx0, depth), BankSlabOrder);
                found.color = new Color(0.62f, 0.58f, 0.55f);
                Sprite s = BankArt("doseme");
                TiledArt(decor, Name("BankaZemin"), s, new Vector2((wx0 + wx1) / 2f, y - s.bounds.size.y), new Vector2(wx1 - wx0, s.bounds.size.y), BankSlabOrder + 1);
            }

            /// <summary>Kornişin iki ucuna kemer ayaklı taş başlık: düz kesik görünmesin.</summary>
            public void CorniceEnds(float x0, float x1, float y)
            {
                // Başlık kornişin ucuna eklenir: düz yüzü kornişin uç yüzüne yaslanır, kemeri dışarı taşar; üstü
                // kornişin üstüyle aynı hizada. Görselde düz yüz solda, kemer sağa uzanır: sağ uçta olduğu gibi, sol
                // uçta aynası.
                // Başlık kornişin boyunda (küçültülür): üstü ve altı kornişle hizalı
                Sprite k = BankArt("korniz_ucu");
                float scale = (27f / 32f) / k.bounds.size.y;
                float kw = k.bounds.size.x * scale;
                // Kornişin ucuna dışarıdan eklenir: düz yüzü kornişin uç yüzüne yaslanır, kemeri dışarı taşar
                BankProp("korniz_ucu", x0 - kw / 2f, y, BankWallOrder + 3, scale, flip: true);
                BankProp("korniz_ucu", x1 + kw / 2f, y, BankWallOrder + 3, scale);
            }

            /// <summary>Çatının kornişi: binanın tepesinde boydan boya.</summary>
            public void BankCornice(float x0, float x1, float y)
            {
                float wx0 = x0 + OriginX, wx1 = x1 + OriginX;
                Sprite s = BankArt("korniz");
                TiledArt(decor, Name("BankaKorniz"), s, new Vector2((wx0 + wx1) / 2f, y), new Vector2(wx1 - wx0, s.bounds.size.y), BankWallOrder + 1);
            }

            /// <summary>
            /// Giriş kapısı, yandan görünüş: duvar kesitinin (x0..x1) altındaki boşlukta ahşap kapı çerçevesi. Kırık dökük
            /// kanat baştan açık, içeri açılmış: menteşesi duvarın iç yüzünde, kanat binanın içinde arkada kalır
            /// (küçülmüş, gölgede); önünde kırık tahta ve taş enkazı. Gila triggerX'i geçince boşluk çöker
            /// (EntranceCollapse), mühür dışarı çıkışı kapatır. Checkpoint triggerX'ten önce, binanın içinde olmalı.
            /// </summary>
            public void BankEntrance(float x0, float x1, float floor, float top, float triggerX)
            {
                float cx = (x0 + x1) / 2f, wcx = cx + OriginX;
                DoorCase(x0, x1, floor, top);
                // Tabela ince duvara sığmaz: duvarın dış yüzünden dışarı uzanan bir kola asılır
                Sprite sign = BankArt("tabela_bank");
                BankProp("tabela_bank", x0 - sign.bounds.size.x / 2f - 0.1f, top + 0.35f, BankWallOrder + 2);
                SolidRect(decor, Name("TabelaKolu"), x0 + OriginX - sign.bounds.size.x - 0.2f, x0 + OriginX + 0.1f,
                    top + 0.35f + sign.bounds.size.y, top + 0.35f + sign.bounds.size.y + 2f / 32f,
                    new Color32(0x2A, 0x1C, 0x14, 0xFF), BankWallOrder + 1);

                var root = new GameObject(Name("GirisKapisi"));
                root.transform.SetParent(actors);
                root.transform.position = new Vector3(wcx, floor, 0f);
                // Kırık kanat içeri açılmış: menteşe duvarın iç yüzünde (x1), kanat içeride arkada, önünde enkaz
                // Kanat kaçış kapısıyla aynı sistem (DoorSwing): menteşe kasanın sol dikmesinde, baştan açık, içeri
                // (arkaya) açılmış: serbest ucu küçülür, gölgede kalır
                var leaf = new GameObject("AcikKanat").AddComponent<SpriteRenderer>();
                leaf.transform.SetParent(root.transform, false);
                float hinge = x0 - 0.1f + OriginX;
                leaf.transform.position = new Vector3(hinge, floor - 1f / 32f, 0f);
                var leafFrames = new Sprite[6];
                for (int i = 0; i < leafFrames.Length; i++)
                    leafFrames[i] = BankArt("giris_ac_" + i);
                leaf.sprite = leafFrames[leafFrames.Length - 1];
                leaf.transform.position += Vector3.right * leaf.sprite.bounds.size.x / 2f; // sahnede de açık görünsün
                leaf.sortingOrder = BankPanelOrder + 2; // duvar panelinin önünde, eşyaların ve enkazın arkasında
                var leafSwing = leaf.gameObject.AddComponent<DoorSwing>();
                var lso = new SerializedObject(leafSwing);
                SerializedProperty lfp = lso.FindProperty("frames");
                lfp.arraySize = leafFrames.Length;
                for (int i = 0; i < leafFrames.Length; i++)
                    lfp.GetArrayElementAtIndex(i).objectReferenceValue = leafFrames[i];
                lso.FindProperty("hingeX").floatValue = hinge;
                lso.FindProperty("extendDirection").intValue = 1;
                lso.FindProperty("startOpen").boolValue = true;
                lso.ApplyModifiedPropertiesWithoutUndo();
                var debris = new GameObject("KapiEnkazi").AddComponent<SpriteRenderer>();
                debris.transform.SetParent(leaf.transform, false);
                debris.transform.position = new Vector3(x1 + OriginX + 0.5f, floor - 0.08f, 0f);
                debris.sprite = BankArt("enkaz_tahta");
                debris.sortingOrder = BankPropOrder + 3;
                // Çökmüş boşluk: moloz ve kırık kiriş (çöküşte belirir)
                var rubble = new GameObject("Moloz");
                rubble.transform.SetParent(root.transform, false);
                Sprite pile = BankArt("moloz_buyuk"), beam = BankArt("dusen_kiris");
                foreach (var (sprite, dx, dy, scale, order) in new[] { (beam, 0.1f, 0.1f, 1f, BankWallOrder + 1),
                             (pile, -0.2f, 0f, 1.5f, BankWallOrder + 2), (pile, 0.5f, 0.75f, 1.1f, BankWallOrder + 2) })
                {
                    var r = new GameObject("Parca").AddComponent<SpriteRenderer>();
                    r.transform.SetParent(rubble.transform, false);
                    r.transform.localPosition = new Vector3(dx, dy - 0.05f, 0f);
                    r.transform.localScale = Vector3.one * scale;
                    r.sprite = sprite;
                    r.sortingOrder = order;
                }
                var seal = new GameObject("Muhur") { layer = LayerMask.NameToLayer("Default") }.AddComponent<BoxCollider2D>();
                seal.transform.SetParent(root.transform, false);
                seal.size = new Vector2(x1 - x0, top - floor);
                seal.offset = new Vector2(0f, (top - floor) / 2f);

                var collapse = root.AddComponent<EntranceCollapse>();
                var so = new SerializedObject(collapse);
                so.FindProperty("openLeaf").objectReferenceValue = leaf.gameObject;
                so.FindProperty("rubble").objectReferenceValue = rubble;
                so.FindProperty("seal").objectReferenceValue = seal;
                so.FindProperty("triggerX").floatValue = triggerX + OriginX;
                so.FindProperty("openSound").objectReferenceValue = Audio("kapi_kalkma");
                so.FindProperty("crashSound").objectReferenceValue = Audio("patlama");
                so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BankFont);
                so.ApplyModifiedPropertiesWithoutUndo();
                // Başlangıç hali sahnede de görünsün: kanat ve moloz gizli, mühür kapalı
                rubble.SetActive(false);
                seal.enabled = false;
                occupied.Add((wcx, (x1 - x0) / 2f + 1.6f));
            }

            /// <summary>
            /// Kapı boşluğunun ahşap kasası: iki dikme ve üst kiriş boşluğun kenarlarına oturur (duvarın önünde), üstünde
            /// taş lento. Kasa kapının hep önünde: kanadın duvarın içinde, kasanın ardında durduğu belli olsun.
            /// </summary>
            void DoorCase(float x0, float x1, float floor, float top)
            {
                Sprite frame = BankArt("kapi_cercevesi");
                var fr = BankProp("kapi_cercevesi", (x0 + x1) / 2f, floor - 1f / 32f, BankWallOrder + 2);
                fr.transform.localScale = new Vector3((x1 - x0 + 0.35f) / frame.bounds.size.x, (top - floor + 0.2f) / frame.bounds.size.y, 1f);
                DoorFrame(x0, x1, top + 0.2f);
            }

            /// <summary>Kapı boşluğunun üstündeki taş lento: duvar kesitinin genişliğinde.</summary>
            void DoorFrame(float x0, float x1, float top)
            {
                Sprite s = BankArt("pervaz");
                var sr = BankProp("pervaz", (x0 + x1) / 2f, top - s.bounds.size.y * 0.25f, BankWallOrder + 1);
                sr.transform.localScale = new Vector3((x1 - x0 + 0.3f) / s.bounds.size.x, 0.5f, 1f);
            }

            /// <summary>Dinamit sandığı: dille çekilince bir deste dinamit Gila'ya fırlar (üç deste).</summary>
            public void DynamiteCrate(float x, float floor)
            {
                var go = new GameObject(Name("DinamitSandigi")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x + OriginX, floor - 0.05f, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = BankArt("dinamit_sandik");
                sr.sortingOrder = BankPropOrder + 2;
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(1.4f, 1.4f);
                box.offset = new Vector2(0f, 0.7f);
                var crate = go.AddComponent<DesertGecko.Environment.DynamiteCrate>();
                var so = new SerializedObject(crate);
                so.FindProperty("dynamite").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<DesertGecko.Weapons.WeaponData>("Assets/Data/Weapons/Dinamit.asset");
                so.FindProperty("fullSprite").objectReferenceValue = sr.sprite;
                so.FindProperty("emptySprite").objectReferenceValue = BankArt("dinamit_bos");
                so.FindProperty("hint").objectReferenceValue = LeverHint(go.transform, 2f);
                so.FindProperty("pullSound").objectReferenceValue = Audio("fitil");
                so.ApplyModifiedPropertiesWithoutUndo();
                occupied.Add((x + OriginX, 0.8f));
            }

            /// <summary>
            /// Yanan posta arabası: içi yanıyor (alevler arabanın arkasında; kırık pencerelerden ve tavanın üstünden
            /// görünür), pencerelerin ardı kömür karası; çatıda ve kopmuş brandada küçük alevler. x arabanın ortası.
            /// Pencere yerleri tools/gemini_banka_isle.py çıktısından (şeffaf bırakılan camlar).
            /// </summary>
            public void BurningWagon(float x, float floor)
            {
                SpriteRenderer wagon = BankProp("posta_arabasi", x, floor - 0.05f);
                float left = x - wagon.sprite.bounds.size.x / 2f;
                SolidRect(decor, Name("ArabaIci"), left + 1.35f + OriginX, left + 3.7f + OriginX, floor + 1.35f, floor + 2.55f,
                    new Color32(0x24, 0x14, 0x0E, 0xFF), BankPropOrder - 2);
                BankFlame(left + 1.75f, floor + 1.2f, 1.25f, BankPropOrder - 1);
                BankFlame(left + 2.55f, floor + 1.1f, 1.45f, BankPropOrder - 1);
                BankFlame(left + 3.3f, floor + 1.15f, 1.3f, BankPropOrder - 1);
                // Çatıdan taşan alevler: dipleri çatının arkasında kalır
                BankFlame(left + 2.1f, floor + 2.35f, 0.9f, BankPropOrder - 1, false);
                BankFlame(left + 3.0f, floor + 2.25f, 0.8f, BankPropOrder - 1, false);
            }

            /// <summary>Patronun kasası: şifre note'ta. Açılınca anahtar fırlar.</summary>
            public BankKey Vault(float x, float floor, NotePickup note, string code)
            {
                var go = new GameObject(Name("Kasa")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x + OriginX, floor - 1f / 32f, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = BankArt("kasa_kapali");
                sr.sortingOrder = BankPropOrder + 1;
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(2f, 2f);
                box.offset = new Vector2(0f, 1f);

                var keyGo = new GameObject(Name("KasaAnahtari")) { layer = LayerMask.NameToLayer("Default") };
                keyGo.transform.SetParent(actors);
                keyGo.transform.position = go.transform.position + Vector3.up;
                var ksr = keyGo.AddComponent<SpriteRenderer>();
                ksr.sprite = BankArt("anahtar");
                ksr.sortingOrder = 6;
                var kbox = keyGo.AddComponent<BoxCollider2D>();
                kbox.isTrigger = true;
                kbox.size = new Vector2(1.2f, 0.8f);
                var key = keyGo.AddComponent<BankKey>();
                var kso = new SerializedObject(key);
                kso.FindProperty("pickupSound").objectReferenceValue = Audio("silah_al");
                kso.ApplyModifiedPropertiesWithoutUndo();

                var vault = go.AddComponent<BankVault>();
                var so = new SerializedObject(vault);
                so.FindProperty("codeNote").objectReferenceValue = note;
                so.FindProperty("key").objectReferenceValue = key;
                so.FindProperty("closedSprite").objectReferenceValue = sr.sprite;
                so.FindProperty("openSprite").objectReferenceValue = BankArt("kasa_acik");
                so.FindProperty("code").stringValue = code;
                so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BankFont);
                so.FindProperty("hint").objectReferenceValue = LeverHint(go.transform, 2.6f);
                so.FindProperty("clickSound").objectReferenceValue = Audio("tambur_tik");
                so.FindProperty("strainSound").objectReferenceValue = Audio("sandik_gerilim");
                so.FindProperty("openSound").objectReferenceValue = Audio("sandik_acilma");
                so.ApplyModifiedPropertiesWithoutUndo();
                keyGo.SetActive(false);
                occupied.Add((x + OriginX, 1.2f));
                return key;
            }

            /// <summary>
            /// Çatı katının kilitli kaçış kapısı, yandan görünüş (DoorSwing): duvar kesitinin (x0..x1) boşluğunda ahşap
            /// kasa, içinde kenarından görünen ince kanat. Zincir ve asma kilit kanadın iç yüzünde, odanın içinde.
            /// Anahtarla kilit düşer, kanat menteşesinden (dış yüz) dönerek dışarı, bize doğru açılır. Açılana kadar
            /// görünmez engel geçişi kapatır (tırmanılmaz).
            /// </summary>
            public void EscapeDoor(float x0, float x1, float floor, float top, BankKey key)
            {
                float cx = (x0 + x1) / 2f;
                DoorCase(x0, x1, floor, top);

                // Kanat: menteşe duvarın dış yüzüne yakın; kapalıyken boşluğun içinde ince tahta, açılınca dışarıda
                float hinge = x1 - 0.22f;
                var leafGo = new GameObject(Name("KacisKanadi"));
                leafGo.transform.SetParent(actors);
                leafGo.transform.position = new Vector3(hinge + OriginX, floor - 1f / 32f, 0f);
                var leafSr = leafGo.AddComponent<SpriteRenderer>();
                leafSr.sortingOrder = BankPropOrder + 1; // açılınca oyuncunun arkasında kalır
                var frames = new Sprite[6];
                for (int i = 0; i < frames.Length; i++)
                    frames[i] = BankArt("kacis_ac_" + i);
                leafSr.sprite = frames[0];
                var swing = leafGo.AddComponent<DoorSwing>();
                var sso = new SerializedObject(swing);
                SerializedProperty fp = sso.FindProperty("frames");
                fp.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                    fp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                sso.FindProperty("hingeX").floatValue = hinge + OriginX;
                sso.FindProperty("extendDirection").intValue = 1;
                sso.FindProperty("creakSound").objectReferenceValue = Audio("kapi_kalkma");
                sso.FindProperty("bumpSound").objectReferenceValue = Audio("kapi_carpma");
                sso.ApplyModifiedPropertiesWithoutUndo();

                // Zincir ve asma kilit: kanadın iç yüzünde (odanın içinde), kapının ortası hizasında
                var go = new GameObject(Name("KacisKapisi")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(hinge - 0.42f + OriginX, floor + 1.05f, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = BankArt("asma_kilit_zincir");
                sr.sortingOrder = BankWallOrder + 3;
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(x1 - x0 + 1f, top - floor);
                box.offset = new Vector2(0.4f, (top - floor) / 2f - 1.05f);

                var blockGo = new GameObject(Name("KapiEngeli")) { layer = LayerMask.NameToLayer("Default") };
                blockGo.transform.SetParent(actors);
                blockGo.transform.position = new Vector2(cx + OriginX, (floor + top) / 2f);
                var blocker = blockGo.AddComponent<BoxCollider2D>();
                blocker.size = new Vector2(x1 - x0, top - floor);

                var door = go.AddComponent<LockedDoor>();
                var so = new SerializedObject(door);
                so.FindProperty("key").objectReferenceValue = key;
                so.FindProperty("closedSprite").objectReferenceValue = sr.sprite;
                so.FindProperty("swing").objectReferenceValue = swing;
                so.FindProperty("lockOffset").vector2Value = new Vector2(0f, 0.4f);
                so.FindProperty("blocker").objectReferenceValue = blocker;
                so.FindProperty("padlockSprite").objectReferenceValue = BankArt("asma_kilit");
                so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BankFont);
                so.FindProperty("rattleSound").objectReferenceValue = Audio("kapi_zincir");
                so.FindProperty("openSound").objectReferenceValue = Audio("kapi_carpma");
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            /// <summary>Kırık merdiven: üstünde çapraz yürünür. (x0, y0) alt uç, (x1, y1) üst uç.</summary>
            public void BankStairs(float x0, float y0, float x1, float y1)
            {
                SlopeLine(x0 + OriginX, y0, x1 + OriginX, y1);
                Sprite s = BankArt("merdiven_kirik");
                float sx = Mathf.Abs(x1 - x0) / s.bounds.size.x, sy = (y1 - y0) / s.bounds.size.y;
                var sr = BankProp("merdiven_kirik", (x0 + x1) / 2f, y0 - 0.1f, BankPropOrder + 2, 1f, x1 < x0);
                sr.transform.localScale = new Vector3(sx, sy, 1f);
            }

            /// <summary>Yanan enkaz: alev (dokunulmaz, süs), ışık ve duman parıltısı.</summary>
            public void BankFlame(float x, float y, float scale = 1f, int order = BankPropOrder + 3, bool light = true)
            {
                float wx = x + OriginX;
                var sr = new GameObject(Name("YananEnkaz")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(wx, y, 0f);
                sr.transform.localScale = Vector3.one * scale;
                var frames = new Sprite[CampfireFrames];
                for (int i = 0; i < CampfireFrames; i++)
                    frames[i] = TestSceneBuilder.Prop("yuz_ates_" + i);
                sr.sprite = frames[0];
                sr.sortingOrder = order;
                sr.sharedMaterial = Unlit;
                var loop = sr.gameObject.AddComponent<DesertGecko.Effects.SpriteLoop>();
                var so = new SerializedObject(loop);
                SerializedProperty prop = so.FindProperty("frames");
                prop.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                so.FindProperty("fps").floatValue = 9f + (x * 7f % 3f);
                so.ApplyModifiedPropertiesWithoutUndo();
                if (!light)
                    return;
                Glow(x, y + 0.5f * scale, new Color(1f, 0.62f, 0.25f, 0.3f), 1.8f * scale, 0.5f);
                PointLight(decor, new Vector2(wx, y + 0.6f * scale), FireLight, 4.5f * scale, 1.2f, 0.14f);
            }

            /// <summary>
            /// Asılı gaz lambası ve sıcak ışığı: asılma noktasında dönen LampSway'in çocukları. Gila yanından geçince
            /// lamba, ışığı ve parıltısıyla birlikte sallanır.
            /// </summary>
            public void BankLamp(float x, float ceilingY)
            {
                var pivot = new GameObject(Name("AsiliLamba")).transform;
                pivot.SetParent(decor);
                pivot.position = new Vector3(x + OriginX, ceilingY, 0f);
                int before = decor.childCount;
                SpriteRenderer sr = BankHang("lamba_asili", x, ceilingY);
                float length = sr.sprite.bounds.size.y;
                Lamp(x, ceilingY - length + 0.35f, 2.4f);
                // Lamba ile Lamp'ın eklediği ışık ve parıltı asılma noktasına bağlanır, birlikte sallanır
                var added = new System.Collections.Generic.List<Transform>();
                for (int i = before; i < decor.childCount; i++)
                    added.Add(decor.GetChild(i));
                foreach (Transform t in added)
                    t.SetParent(pivot, true);
                var sway = pivot.gameObject.AddComponent<LampSway>();
                var so = new SerializedObject(sway);
                so.FindProperty("length").floatValue = length;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
