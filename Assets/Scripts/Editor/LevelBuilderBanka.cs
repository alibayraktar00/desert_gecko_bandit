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
        // Kat arası 4.25 birim: tek zıplama (2.8) yetmez, çift zıplama (5) deliği geçer.
        // =====================================================================
        const float BankF1 = 1f, BankF2 = 5.25f, BankF3 = 9.5f, BankF4 = 13.75f, BankRoof = 18.2f;
        const float BankLeft = 49f, BankRight = 92f;

        /// <summary>Harabe bankayı görüntüler (sahneyi kaydetmez): tamamı geniş açıyla, sonra her kat. Temp/Screenshots/banka_*.png</summary>
        public static string PreviewBank()
        {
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
            const float storey = BankF2 - BankF1;

            // --- Dışarısı: soyulmuş bankanın önü. Yanmış posta arabası, iskeletler. ---
            p.PlaceSign(37.2f, BankF1, "Harabe Banka");
            p.BankProp("kafatasi_yigin", 39.8f, BankF1 - 0.05f);
            p.BankProp("posta_arabasi", 42.3f, BankF1 - 0.05f);
            p.BankFlame(41f, BankF1 + 1.4f, 1.2f);
            p.BankFlame(43.4f, BankF1 + 0.1f, 0.9f);
            p.BankProp("iskelet_yatan", 44.4f, BankF1 - 0.05f, -9);
            p.BankProp("inek_kafatasi", 36.2f, BankF1 - 0.05f);
            p.Bug(38.2f, BankF1 + 1.4f);

            // --- Kabuk: duvarlar, çatı, kat döşemeleri ---
            p.BankEntrance(47.5f, BankF1, 53f, 47.6f, 49.2f, BankF2);
            p.BankWall(46f, 49f, 5.65f, BankRoof);
            p.BankWall(92f, 95f, BankF1, BankF4);
            p.BankWall(92f, 95f, 16.6f, BankRoof);
            p.BankFloor(45.6f, 95.4f, BankRoof); // çatının tabanı: çatı katının tavanı
            p.BankCornice(45.2f, 95.8f, BankRoof - 0.5f);
            float cornice = BankRoof - 0.5f + 27f / 32f;
            p.BankProp("cati", 70.5f, cornice - 0.1f, LevelPainter.BankWallOrder);

            p.BankFloor(BankLeft, 83f, BankF2, brokenRight: true);        // lobiden çıkış deliği: 83-87
            p.BankFloor(87f, BankRight, BankF2, brokenLeft: true);
            p.BankFloor(BankLeft, 64f, BankF3, brokenRight: true);        // merdiven boşluğu: 64-72
            p.BankFloor(72f, 89.5f, BankF3, brokenLeft: true);
            p.BankFloor(BankLeft, 86f, BankF4, brokenRight: true);        // çatı katına çıkış: 86-89.5
            p.BankClimbPillar(89.5f, BankRight, BankF3, BankF4);

            // --- Arka duvarlar ---
            p.BankPanels(BankLeft, BankRight, BankF1, storey, "duvar_pencere", "duvar_kirik_pencere", "duvar_pencere", "duvar_delik",
                "duvar_pencere", "duvar_kirik_pencere", "duvar_pencere", "duvar_kirik_pencere");
            p.BankPanels(BankLeft, 62f, BankF2, storey, "duvar_patron", "duvar_patron_yirtik");
            p.BankPillar(62f, BankF2, storey, true);
            p.BankPanels(62f, BankRight, BankF2, storey, "duvar_kirik_pencere", "duvar_pencere", "duvar_delik", "duvar_pencere", "duvar_kirik_pencere");
            p.BankPanels(BankLeft, BankRight, BankF3, storey, "duvar_pencere", "duvar_pencere", "duvar_kirik_pencere", "duvar_pencere",
                "duvar_delik", "duvar_pencere", "duvar_kirik_pencere", "duvar_pencere");
            p.BankPanels(BankLeft, BankRight, BankF4, BankRoof - 0.94f - BankF4, "duvar_cati", "duvar_cati", "duvar_cati", "duvar_cati",
                "duvar_cati", "duvar_cati", "duvar_cati");

            // --- 1. kat: lobi. İçeri girilince kapı çöker; checkpoint kapının hemen içinde. ---
            p.Checkpoint(50.6f, BankF1);
            p.BankProp("bank", 56f, BankF1 - 0.05f);
            p.BankProp("gise", 64.5f, BankF1 - 0.05f);
            p.BankProp("para_dagilmis", 68.3f, BankF1 - 0.05f, -9);
            p.BankProp("devrik_masa", 75.5f, BankF1 - 0.05f);
            p.BankProp("tukuruk", 77.5f, BankF1 - 0.05f);
            p.BankProp("moloz_orta", 84.2f, BankF1 - 0.05f, -9);
            p.BankProp("moloz_kucuk", 86.4f, BankF1 - 0.05f, -9);
            p.BankProp("kagit_yigini", 89.6f, BankF1 - 0.05f);
            p.BankLamp(60f, BankF2 - 0.94f);
            p.BankLamp(76f, BankF2 - 0.94f);
            p.BankHang("sarkan_tahta", 82f, BankF2 - 0.94f, LevelPainter.BankSlabOrder - 1);
            p.Sign(58.5f, BankF1, "Yılan ölünce silahı düşer: üstünden geç\nK: ateş et, W + K: yukarı nişan");
            p.Scorpion(61.5f, BankF1);
            p.Snake(71f, BankF1);
            p.Scorpion(80f, BankF1);
            p.CrystalLine(66f, BankF1 + 0.7f, 3, 1f);
            p.Sign(81.5f, BankF1, "Tavandaki delikten\nçift zıplayarak yukarı çık");
            p.CrystalLine(85f, 2.6f, 3, 1.1f, vertical: true);

            // --- 2. kat: patronun odası (solda) ve koridor ---
            p.Checkpoint(89.5f, BankF2);
            p.BankProp("saat", 50.4f, BankF2 - 0.05f);
            p.BankProp("tablo_mesa", 54f, BankF2 + 2.2f, LevelPainter.BankPropOrder - 1);
            p.BankProp("tablo_banker", 57.8f, BankF2 + 2f, LevelPainter.BankPropOrder - 1);
            p.BankProp("tablo_egri", 61f, BankF2 + 1.9f, LevelPainter.BankPropOrder - 1);
            p.BankProp("koltuk", 58.9f, BankF2 - 0.05f, LevelPainter.BankPropOrder - 1);
            p.BankProp("masa", 57.6f, BankF2 - 0.05f);
            p.BankProp("avize", 54.6f, BankF2 - 0.05f, -9);
            p.BankProp("kagitlar_yerde", 60.8f, BankF2 - 0.05f, -9);
            p.Scorpion(56f, BankF2);
            p.BankProp("dolap", 64f, BankF2 - 0.05f);
            p.BankProp("devrik_sandalye", 75.5f, BankF2 - 0.05f);
            p.BankProp("avize_2", 79.5f, BankF2 - 0.05f, -9);
            p.BankStairs(71.5f, BankF2, 66.5f, 8.5f);
            p.BankHang("sarkan_tahta", 64.6f, BankF3 - 0.94f, LevelPainter.BankSlabOrder - 1);
            p.BankLamp(82f, BankF3 - 0.94f);
            p.Jackal(78f, BankF2);
            p.Bug(73.5f, BankF2 + 1.3f);
            p.Sign(85.5f, BankF2, "J: uzaktaki silahı dille çek\nS + K: elindeki silahı bırak");
            p.CrystalLine(76f, BankF2 + 1.7f, 3, 1f);

            // --- 3. kat: arşiv. Solda şifre notu, sağda çatı katına tırmanılan taş sütun ---
            NotePickup note = p.Note(55.7f, BankF3,
                "Patron Bey,\n\nKasanın şifresini yine\nunutmayın diye yazıyorum:\n\n7 - 3 - 9\n\n" +
                "Çatıdaki kaçış kapısının\nanahtarı kasada duruyor.\n\n- Veznedar");
            p.BankProp("not_masa", 54f, BankF3 - 0.05f);
            p.BankProp("arsiv", 50.6f, BankF3 - 0.05f);
            p.BankProp("kagit_yigini", 59.5f, BankF3 - 0.05f, -9);
            p.BankProp("arsiv", 62.3f, BankF3 - 0.05f);
            p.BankLamp(57f, BankF4 - 0.94f);
            p.Snake(60.5f, BankF3);
            p.Checkpoint(74f, BankF3);
            p.BankProp("kitaplik", 76.5f, BankF3 - 0.05f);
            p.BankProp("para_cuvali", 80.5f, BankF3 - 0.05f);
            p.BankProp("para_torba", 84f, BankF3 - 0.05f, -9);
            p.Scorpion(79f, BankF3);
            p.Jackal(85f, BankF3);
            p.CrystalLine(80f, BankF3 + 1.7f, 3, 1f);
            p.Sign(87.6f, BankF3, "Sütuna yapış, tırman");

            // --- Çatı katı: kilitli kaçış kapısı ---
            p.BankProp("dinamit_sandik", 52f, BankF4 - 0.05f);
            p.BankProp("sandik_yigini", 59f, BankF4 - 0.05f);
            p.BankProp("varil", 64f, BankF4 - 0.05f);
            p.BankProp("dusen_kiris", 76f, BankF4 - 0.05f, -9);
            p.BankProp("moloz_buyuk", 82f, BankF4 - 0.05f, -9);
            p.Snake(70f, BankF4);
            p.Bug(56f, BankF4 + 1.3f);
            p.CrystalLine(66.5f, BankF4 + 1.6f, 4, 1f);

            BankKey key = p.Vault(51.6f, BankF2, note, "7 - 3 - 9");
            p.EscapeDoor(93.5f, BankF4, key);

            // --- Dışarı: kapının önündeki kırık saçak, karşı tepeye atlanır ---
            p.BankFloor(95f, 97.6f, BankF4, brokenRight: true);
            p.BankProp("iskelet_oturan", 96.6f, BankF1 - 0.05f);
            p.BankProp("teker", 98.2f, BankF1 - 0.05f, -9);
            p.ArrowSign(96.2f, BankF4, "sag");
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
                for (int i = 0; i < sprites.Length; i++)
                {
                    Sprite s = BankArt(sprites[i]);
                    var sr = BankProp(sprites[i], x0 + w * (i + 0.5f), floor, BankPanelOrder);
                    sr.transform.localScale = new Vector3(w / s.bounds.size.x, height / s.bounds.size.y, 1f);
                    if (i > 0)
                        BankPillar(x0 + w * i, floor, height, i % 3 == 2);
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
                SpriteRenderer sr = TiledArt(geometry, Name("BankaDoseme"), s, new Vector2((wx0 + wx1) / 2f, top - h),
                    new Vector2(wx1 - wx0, h), BankSlabOrder);
                sr.gameObject.layer = ctx.GroundLayer;
                var col = sr.gameObject.AddComponent<BoxCollider2D>();
                col.size = new Vector2(wx1 - wx0, h);
                col.offset = new Vector2(0f, h / 2f);
                sr.gameObject.AddComponent<NoClimbSurface>(); // döşemenin ucuna yapışıp kat atlanmasın
                platforms.Add((wx0, wx1, top));
                if (brokenRight)
                    BrokenEnd("doseme_kirik_sag", x1, top, -1);
                if (brokenLeft)
                    BrokenEnd("doseme_kirik_sol", x0, top, 1);
            }

            void BrokenEnd(string name, float edgeX, float top, int inward)
            {
                Sprite s = BankArt(name);
                float w = s.bounds.size.x;
                // Kırık parça döşemenin ucunu örter; kıymıklar deliğe 0.3 birim taşar
                BankProp(name, edgeX + inward * (w / 2f - 0.3f), top - s.bounds.size.y + 2f / 32f, BankSlabOrder + 1);
            }

            /// <summary>Dış duvar: tırmanılmaz katı blok (Default katmanı), görüntüsü taş duvar dokusu.</summary>
            public void BankWall(float x0, float x1, float y0, float y1, bool visual = true)
            {
                float wx0 = x0 + OriginX, wx1 = x1 + OriginX;
                var go = new GameObject(Name("BankaDuvar")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(geometry);
                go.transform.position = new Vector2((wx0 + wx1) / 2f, (y0 + y1) / 2f);
                go.AddComponent<BoxCollider2D>().size = new Vector2(wx1 - wx0, y1 - y0);
                if (visual)
                    TiledArt(geometry, Name("BankaDuvarGorsel"), BankArt("dis_duvar"), new Vector2((wx0 + wx1) / 2f, y0),
                        new Vector2(wx1 - wx0, y1 - y0), BankWallOrder);
            }

            /// <summary>Panellerin arasındaki taş sütun (çarpışmasız), kat yüksekliğine gerilir.</summary>
            public void BankPillar(float x, float floor, float height, bool cracked = false)
            {
                string name = cracked ? "sutun_catlak" : "sutun";
                var p = BankProp(name, x, floor, BankPillarOrder);
                p.transform.localScale = new Vector3(0.8f, height / p.sprite.bounds.size.y, 1f);
            }

            /// <summary>
            /// Tırmanılan taş sütun (x0..x1, alttan üste): sol yüzüne yapışılıp çıkılır, tepesi üst katın döşemesiyle
            /// aynı hizada. Önüne eski bir ip merdiven çizilir.
            /// </summary>
            public void BankClimbPillar(float x0, float x1, float bottom, float top)
            {
                float wx0 = x0 + OriginX, wx1 = x1 + OriginX;
                SpriteRenderer sr = TiledArt(geometry, Name("TirmanmaSutunu"), BankArt("dis_duvar"), new Vector2((wx0 + wx1) / 2f, bottom),
                    new Vector2(wx1 - wx0, top - bottom), BankSlabOrder);
                sr.gameObject.layer = ctx.GroundLayer;
                var col = sr.gameObject.AddComponent<BoxCollider2D>();
                col.size = new Vector2(wx1 - wx0, top - bottom);
                col.offset = new Vector2(0f, (top - bottom) / 2f);
                platforms.Add((wx0, wx1, top));
                Ladder(x0 - 0.1f, bottom, top);
            }

            /// <summary>Çatının kornişi: binanın tepesinde boydan boya.</summary>
            public void BankCornice(float x0, float x1, float y)
            {
                float wx0 = x0 + OriginX, wx1 = x1 + OriginX;
                Sprite s = BankArt("korniz");
                TiledArt(decor, Name("BankaKorniz"), s, new Vector2((wx0 + wx1) / 2f, y), new Vector2(wx1 - wx0, s.bounds.size.y), BankWallOrder + 1);
            }

            /// <summary>
            /// Giriş kapısı: Gila triggerX'i geçince çöker (EntranceCollapse), mühür dışarı çıkışı kapatır.
            /// Checkpoint triggerX'ten önce, binanın içinde olmalı: ölen Gila dışarıda doğmasın.
            /// </summary>
            public void BankEntrance(float x, float floor, float triggerX, float sealX0, float sealX1, float sealTop)
            {
                SpriteRenderer door = BankProp("giris_acik", x, floor - 1f / 32f, BankWallOrder);
                var seal = new GameObject(Name("GirisMuhur")) { layer = LayerMask.NameToLayer("Default") };
                seal.transform.SetParent(actors);
                seal.transform.position = new Vector2((sealX0 + sealX1) / 2f + OriginX, (floor + sealTop) / 2f);
                var box = seal.AddComponent<BoxCollider2D>();
                box.size = new Vector2(sealX1 - sealX0, sealTop - floor);
                var go = new GameObject(Name("GirisCokusu"));
                go.transform.SetParent(actors);
                var collapse = go.AddComponent<EntranceCollapse>();
                var so = new SerializedObject(collapse);
                so.FindProperty("door").objectReferenceValue = door;
                so.FindProperty("collapsedSprite").objectReferenceValue = BankArt("giris_cokmus");
                so.FindProperty("seal").objectReferenceValue = box;
                so.FindProperty("triggerX").floatValue = triggerX + OriginX;
                so.FindProperty("crashSound").objectReferenceValue = Audio("patlama");
                so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BankFont);
                so.ApplyModifiedPropertiesWithoutUndo();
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
            /// Çatı katının kilitli kaçış kapısı: duvarın içinde, açılana kadar geçişi kapatır (tırmanılmaz).
            /// x kapının ortası (duvarın ortası), floor çatı katının döşemesi.
            /// </summary>
            public void EscapeDoor(float x, float floor, BankKey key)
            {
                var go = new GameObject(Name("KacisKapisi")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x + OriginX, floor - 1f / 32f, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = BankArt("kacis_kapali");
                sr.sortingOrder = BankWallOrder + 1;
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(3f, 2.8f);
                box.offset = new Vector2(0f, 1.4f);

                var blockGo = new GameObject(Name("KapiEngeli")) { layer = LayerMask.NameToLayer("Default") };
                blockGo.transform.SetParent(actors);
                blockGo.transform.position = new Vector2(x + OriginX, floor + 1.5f);
                var blocker = blockGo.AddComponent<BoxCollider2D>();
                blocker.size = new Vector2(1.4f, 3f);

                var door = go.AddComponent<LockedDoor>();
                var so = new SerializedObject(door);
                so.FindProperty("key").objectReferenceValue = key;
                so.FindProperty("closedSprite").objectReferenceValue = sr.sprite;
                so.FindProperty("openSprite").objectReferenceValue = BankArt("kacis_acik");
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
            public void BankFlame(float x, float y, float scale = 1f)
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
                sr.sortingOrder = BankPropOrder + 3;
                sr.sharedMaterial = Unlit;
                var loop = sr.gameObject.AddComponent<DesertGecko.Effects.SpriteLoop>();
                var so = new SerializedObject(loop);
                SerializedProperty prop = so.FindProperty("frames");
                prop.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                so.FindProperty("fps").floatValue = 9f + (x * 7f % 3f);
                so.ApplyModifiedPropertiesWithoutUndo();
                Glow(x, y + 0.5f * scale, new Color(1f, 0.62f, 0.25f, 0.3f), 1.8f * scale, 0.5f);
                PointLight(decor, new Vector2(wx, y + 0.6f * scale), FireLight, 4.5f * scale, 1.2f, 0.14f);
            }

            /// <summary>Asılı gaz lambası ve sıcak ışığı.</summary>
            public void BankLamp(float x, float ceilingY)
            {
                SpriteRenderer sr = BankHang("lamba_asili", x, ceilingY);
                Lamp(x, ceilingY - sr.sprite.bounds.size.y + 0.35f, 2.4f);
            }
        }
    }
}
