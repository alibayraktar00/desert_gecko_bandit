using System.Collections.Generic;
using System.IO;
using System.Linq;
using DesertGecko.Core;
using DesertGecko.Enemies;
using DesertGecko.Environment;
using DesertGecko.Levels;
using DesertGecko.Player;
using DesertGecko.UI;
using DesertGecko.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DesertGecko.EditorTools
{
    /// <summary>
    /// Kızgın Kum Vadisi'nin levellerini koddan kurar: zemin, duvarlar, platformlar, düşmanlar,
    /// toplanabilirler, tabelalar, bitiş, HUD, duraklatma ve level sonu menüleri.
    /// Menü: Desert Gecko → Levelleri Kur → Hepsi ya da tek bir level.
    ///
    /// DİKKAT: Kurulum sahneyi baştan yazar. Bir level sahnede elle düzenlendiyse
    /// yeniden kurmadan önce o düzenlemeleri buradaki level tanımına taşıyın.
    /// </summary>
    public static partial class LevelBuilder
    {
        const string SceneFolder = "Assets/Scenes";

        // Gila'nın hareket menzilleri (PlayerController varsayılanlarından, biraz pay bırakılarak).
        // Koşu 5.5, zıplama 2.8 + çift zıplama 2.2. Hareket değerleri değişirse bunları da güncelleyin.
        const float SingleJumpRise = 2.3f, SingleJumpGap = 3.3f;
        const float DoubleJumpRise = 4.3f, DoubleJumpGap = 5.5f;
        // Süzülüş: yatay 4.5, düşüş ~2.14 birim/sn (1.8 sınırı + o fizik adımındaki yerçekimi). Bot ölçümü.
        const float GlideRatio = 4.5f / 2.14f;
        const float GlideRunPerDrop = GlideRatio * 0.85f;    // menzil kontrolünde payla
        const float MaxApexRun = 4f, MaxApexRise = 5f;       // çift zıplamada tepe noktası (süzülüş buradan başlar)
        const float ClingGap = 5f;                          // atlayıp karşı duvara yapışabileceği boşluk

        // Zeminlerin alt sınırı. Oyuncu killY'ye (-14) düşerken kamera ~-20'ye kadar görür;
        // zemin daha yukarıda bitseydi uçurum kenarlarının altında gökyüzü görünürdü.
        const float GroundBottom = -24f;

        [MenuItem("Desert Gecko/Levelleri Kur/Hepsi")]
        public static void BuildAllMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[DesertGecko] Play modunda level kurulamaz.");
                return;
            }
            // Açık sahnedeki kaydedilmemiş değişiklikler sessizce kaybolmasın.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            BuildAll(null);
        }

        /// <summary>Sadece ana menü sahnesini kurar ve görüntüsünü Temp/Screenshots/MainMenu.png'ye alır.</summary>
        [MenuItem("Desert Gecko/Levelleri Kur/Ana Menü")]
        public static string BuildMainMenu()
        {
            string blocked = EditorApplication.isPlaying ? "Play modunda kurulamaz."
                : EditorSceneManager.GetActiveScene().isDirty ? "Açık sahnede kaydedilmemiş değişiklik var, önce kaydedin." : null;
            if (blocked != null)
            {
                Debug.LogWarning("[DesertGecko] " + blocked);
                return blocked;
            }
            string previous = EditorSceneManager.GetActiveScene().path;
            MainMenuBuilder.Build(TestSceneBuilder.Prepare());
            SceneCapture.Capture("Temp/Screenshots/MainMenu.png", new Vector3(0f, 1.5f, -10f));
            // Level sayfası da görünsün (direğin solundaki tahta dahil). Sahne kaydedildi; bu yazılar kaydedilmez.
            var signpost = Object.FindAnyObjectByType<SignpostMenu>();
            if (signpost != null)
            {
                string[] page = LevelCatalog.Levels.Select((_, i) => $"Level {i + 1}").Append("Geri").ToArray(); // fazlası (Geri) tahtaya sığmazsa düşer
                for (int i = 0; i < signpost.PlankCount; i++)
                    signpost.SetText(i, i < page.Length ? page[i] : null);
                SceneCapture.Capture("Temp/Screenshots/MainMenu_Leveller.png", new Vector3(0f, 1.5f, -10f));
            }
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(previous) && File.Exists(previous))
                EditorSceneManager.OpenScene(previous);
            return "ana menü kuruldu";
        }

        /// <summary>EditorBridge için: açık sahneyi olduğu gibi kaydeder, sonra ana menüyü kurar.</summary>
        public static string SaveAndBuildMainMenu()
        {
            if (EditorApplication.isPlaying)
                return "Play modunda kurulamaz.";
            EditorSceneManager.SaveOpenScenes();
            return BuildMainMenu();
        }

        [MenuItem("Desert Gecko/Levelleri Kur/Level 1")]
        public static string BuildLevel1() => BuildSingleLevel(0, Level_1);

        [MenuItem("Desert Gecko/Levelleri Kur/Level 2")]
        public static string BuildLevel2() => BuildSingleLevel(1, Level_2);

        [MenuItem("Desert Gecko/Levelleri Kur/Level 3")]
        public static string BuildLevel3() => BuildSingleLevel(2, Level_3);

        [MenuItem("Desert Gecko/Levelleri Kur/Level 4")]
        public static string BuildLevel4() => BuildSingleLevel(3, Level_4);

        [MenuItem("Desert Gecko/Levelleri Kur/Level 5")]
        public static string BuildLevel5()
        {
            string result = BuildSingleLevel(4, Level_5);
            SetBuildScenes(); // yeni sahne oyunun sahne listesine girsin ("Sonraki" düğmesi onu yükler)
            return result;
        }

        /// <summary>EditorBridge için: menü, level ve sahne listesi; bağlantı noktalarının görüntüsüyle.</summary>
        public static string BuildAllWithShots() => BuildAll("Temp/Screenshots") + " tasarım uyarısı";

        /// <summary>Level 3'te kaplıca bacasından Soğuk Cephe'ye çıkışı görüntüler; sahneyi kaydetmez.</summary>
        public static string CaptureKaplicaExit()
        {
            string previous = EditorSceneManager.GetActiveScene().path;
            EditorSceneManager.OpenScene($"{SceneFolder}/Level_3.unity");
            foreach (float x in new[] { KaplicaX + BardRoom + 110f, KaplicaX + BardRoom + 118f, CepheX, CepheX + 6f })
                SceneCapture.Capture($"Temp/Screenshots/L3cikis_{x:0}.png", new Vector3(x, 26f, -10f));
            // Level 2: derin galerinin sonundaki sıcak hava bacası
            EditorSceneManager.OpenScene($"{SceneFolder}/Level_2.unity");
            SceneCapture.Capture("Temp/Screenshots/L2baca.png", new Vector3(DerinGaleriX + 160f, -8f, -10f));
            EditorSceneManager.OpenScene(string.IsNullOrEmpty(previous) ? $"{SceneFolder}/Level_3.unity" : previous);
            return "tamam";
        }

        /// <summary>Level 2 Maden Şaftı'nın göçük galerisini görüntüler; sahneyi kaydetmez.</summary>
        public static string CaptureMadenGaleri()
        {
            string previous = EditorSceneManager.GetActiveScene().path;
            EditorSceneManager.OpenScene($"{SceneFolder}/Level_2.unity");
            foreach (float x in new[] { 50f, 66f, 82f, 98f, 112f })
                SceneCapture.Capture($"Temp/Screenshots/L2galeri_{x:0}.png", new Vector3(MadenSaftiX + x, 6.5f, -10f));
            EditorSceneManager.OpenScene(string.IsNullOrEmpty(previous) ? $"{SceneFolder}/Level_3.unity" : previous);
            return "tamam";
        }

        /// <summary>Göçük galerisinde cephe ortadayken kütlenin şeklini görüntüler; sahneyi kaydetmez.</summary>
        public static string PreviewGocuk()
        {
            string previous = EditorSceneManager.GetActiveScene().path;
            EditorSceneManager.OpenScene($"{SceneFolder}/Level_2.unity");
            var caveIn = Object.FindAnyObjectByType<CaveIn>();
            caveIn.PreviewAt(MadenSaftiX + 80f);
            SceneCapture.Capture("Temp/Screenshots/L2gocuk_cephe.png", new Vector3(MadenSaftiX + 78f, 10.5f, -10f));
            SceneCapture.Capture("Temp/Screenshots/L2gocuk_sol.png", new Vector3(MadenSaftiX + 56f, 9f, -10f));
            caveIn.PreviewPours(20f);
            SceneCapture.Capture("Temp/Screenshots/L2gocuk_dokulme1.png", new Vector3(MadenSaftiX + 77f, 5f, -10f));
            SceneCapture.Capture("Temp/Screenshots/L2gocuk_dokulme.png", new Vector3(MadenSaftiX + 96f, 6f, -10f));
            caveIn.PreviewSettled();
            SceneCapture.Capture("Temp/Screenshots/L2gocuk_muhur.png", new Vector3(MadenSaftiX + 108f, 9f, -10f));
            EditorSceneManager.OpenScene(string.IsNullOrEmpty(previous) ? $"{SceneFolder}/Level_3.unity" : previous); // değişiklikler atılır
            return "tamam";
        }

        /// <summary>Level 3 kaplıca girişindeki lav gölünü alçaktan görüntüler; sahneyi kaydetmez.</summary>
        public static string CaptureLavaGolu()
        {
            string previous = EditorSceneManager.GetActiveScene().path;
            EditorSceneManager.OpenScene($"{SceneFolder}/Level_3.unity");
            foreach (float x in new[] { 34f, 46f, 60f, 68f })
                SceneCapture.Capture($"Temp/Screenshots/L3lav_{x:0}.png", new Vector3(KaplicaX + x, 3.5f, -10f));
            foreach (float y in new[] { 12f, 20f }) // baca: yükselen lavın raflari
                SceneCapture.Capture($"Temp/Screenshots/L3baca_{y:0}.png", new Vector3(KaplicaX + BardRoom + 109f, y, -10f));
            EditorSceneManager.OpenScene(string.IsNullOrEmpty(previous) ? $"{SceneFolder}/Level_3.unity" : previous);
            return "tamam";
        }

        /// <summary>Level 2 gizli odasındaki sandığın altı açılma karesini görüntüler (sahte kaya gizlenir); sahneyi kaydetmez.</summary>
        public static string PreviewChest()
        {
            string previous = EditorSceneManager.GetActiveScene().path;
            EditorSceneManager.OpenScene($"{SceneFolder}/Level_2.unity");
            foreach (SecretWall wall in Object.FindObjectsByType<SecretWall>())
                wall.GetComponent<SpriteRenderer>().enabled = false;
            var chest = Object.FindAnyObjectByType<TreasureChest>();
            var sr = chest.GetComponent<SpriteRenderer>();
            var frames = (Sprite[])typeof(TreasureChest).GetField("frames", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(chest);
            Vector3 p = chest.transform.position;
            for (int i = 0; i < frames.Length; i++)
            {
                sr.sprite = frames[i];
                SceneCapture.Capture($"Temp/Screenshots/sandik_{i}.png", new Vector3(p.x - 3f, p.y + 1.5f, -10f));
            }
            EditorSceneManager.OpenScene(string.IsNullOrEmpty(previous) ? $"{SceneFolder}/Level_3.unity" : previous); // değişiklikler atılır
            return "tamam";
        }

        /// <summary>Level 4: istasyon ve tren, kaza yeri, Gümüş Vadi; kurmadan, olduğu gibi görüntüler.</summary>
        public static string CaptureLevel4Train()
        {
            string previous = EditorSceneManager.GetActiveScene().path;
            EditorSceneManager.OpenScene($"{SceneFolder}/Level_4.unity");
            var points = new System.Collections.Generic.List<Vector2>();
            for (float x = IstasyonX + 10f; x < KazaX + 50f; x += 20f)
                points.Add(new Vector2(x, 3f));
            for (float x = GumusVadiX + 5f; x < GumusVadiX + 82f; x += 18f)
                points.Add(new Vector2(x, 3.5f));
            foreach (Vector2 c in points)
                SceneCapture.Capture($"Temp/Screenshots/L4tren_{c.x:0}.png", new Vector3(c.x, c.y, -10f));
            if (!string.IsNullOrEmpty(previous) && File.Exists(previous))
                EditorSceneManager.OpenScene(previous);
            return "tamam " + points.Count;
        }

        /// <summary>Level 3'ün çalışma anında değişen hallerini (şafak, fırtına) görüntüler; sahneyi kaydetmez.</summary>
        public static string PreviewLevel3()
        {
            string previous = EditorSceneManager.GetActiveScene().path;
            EditorSceneManager.OpenScene($"{SceneFolder}/Level_3.unity");
            var sky = Object.FindAnyObjectByType<NightSky>();
            foreach (float t in new[] { 0f, 0.35f, 0.65f, 1f })
            {
                sky.Preview(t);
                SceneCapture.Capture($"Temp/Screenshots/L3onizleme_safak_{t * 100f:0}.png", new Vector3(SafakX + 30f, 21f, -10f));
            }
            sky.Preview(0f);
            var storm = GameObject.Find("AyazFirtinasi").transform;
            storm.position = new Vector3(CepheX + 30f, 0f, 0f);
            foreach (SpriteRenderer sr in storm.GetComponentsInChildren<SpriteRenderer>())
                sr.enabled = true;
            var cam = Camera.main;
            cam.transform.position = new Vector3(CepheX + 34f, 25f, -10f);
            typeof(ColdFront).GetMethod("Animate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(storm.GetComponent<ColdFront>(), null); // bulutları kameraya göre diz
            SceneCapture.Capture("Temp/Screenshots/L3onizleme_firtina.png", new Vector3(CepheX + 34f, 25f, -10f));
            EditorSceneManager.OpenScene(string.IsNullOrEmpty(previous) ? $"{SceneFolder}/Level_3.unity" : previous); // değişiklikler kaydedilmeden atılır
            return "tamam";
        }

        /// <summary>
        /// Tek bir leveli yeniden kurar, diğer sahnelere dokunmaz. Açık sahnede kaydedilmemiş değişiklik
        /// varsa durur. Kurduktan sonra görüntü alır ve önceki sahneye döner.
        /// </summary>
        static string BuildSingleLevel(int index, System.Action<LevelPainter> define)
        {
            string blocked = EditorApplication.isPlaying ? "Play modunda level kurulamaz."
                : EditorSceneManager.GetActiveScene().isDirty ? "Açık sahnede kaydedilmemiş değişiklik var, önce kaydedin." : null;
            if (blocked != null)
            {
                Debug.LogWarning("[DesertGecko] " + blocked);
                return blocked;
            }
            var active = EditorSceneManager.GetActiveScene();
            string previous = active.path;

            TestSceneBuilder.SceneContext ctx = TestSceneBuilder.Prepare();
            LevelCatalog.LevelInfo info = LevelCatalog.Levels[index];
            var painter = BuildLevel(ctx, info, define);
            int warnings = painter.Validate(info.Title);
            foreach (Vector2 cam in painter.ShotPoints)
                SceneCapture.Capture(Path.Combine("Temp/Screenshots", $"{info.Scene}_{cam.x:0}_{cam.y:0}.png"), new Vector3(cam.x, cam.y, -10f));
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(previous) && File.Exists(previous))
                EditorSceneManager.OpenScene(previous);
            return warnings + " tasarım uyarısı";
        }

        /// <summary>
        /// Komut satırı: ana menüyü ve levelleri kurar, her birinden ekran görüntüsü alır.
        /// -executeMethod DesertGecko.EditorTools.LevelBuilder.BuildAllAndCaptureBatch -shotDir klasör
        /// </summary>
        public static void BuildAllAndCaptureBatch()
        {
            string shotDir = SceneCapture.ArgumentValue("-shotDir") ?? "Temp/Screenshots";
            int warnings = BuildAll(shotDir);
            EditorApplication.Exit(warnings == 0 ? 0 : 2);
        }

        /// <returns>Level tasarım uyarısı sayısı.</returns>
        static int BuildAll(string shotDir)
        {
            TestSceneBuilder.SceneContext ctx = TestSceneBuilder.Prepare();
            int warnings = 0;

            MainMenuBuilder.Build(ctx);
            if (shotDir != null)
                SceneCapture.Capture(Path.Combine(shotDir, "menu.png"), new Vector3(0f, 1.5f, -10f));

            var definitions = new System.Action<LevelPainter>[] { Level_1, Level_2, Level_3, Level_4, Level_5 };
            for (int i = 0; i < definitions.Length; i++)
            {
                LevelCatalog.LevelInfo info = LevelCatalog.Levels[i];
                var painter = BuildLevel(ctx, info, definitions[i]);
                warnings += painter.Validate(info.Title);

                if (shotDir != null)
                    foreach (Vector2 cam in painter.ShotPoints)
                        SceneCapture.Capture(Path.Combine(shotDir, $"{info.Scene}_{cam.x:0}.png"), new Vector3(cam.x, cam.y, -10f));
            }

            SetBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[DesertGecko] Menü ve {definitions.Length} level kuruldu, {warnings} tasarım uyarısı.");
            return warnings;
        }

        static LevelPainter BuildLevel(TestSceneBuilder.SceneContext ctx, LevelCatalog.LevelInfo info, System.Action<LevelPainter> define)
        {
            var scene = TestSceneBuilder.NewSceneWithLight();
            var painter = new LevelPainter(ctx);
            define(painter);
            painter.BlockClimbNearPlatforms();
            painter.FillPits();
            painter.DressCliffs();
            painter.DressCaveFloors();
            painter.DressCaveWalls();
            painter.DressCeilings();
            painter.DressExposedSides();
            painter.ScatterVeins();
            painter.ScatterGroundCover();
            painter.DressBoundaries();

            GameObject player = TestSceneBuilder.SpawnPlayer(ctx, painter.Spawn);
            Camera cam = TestSceneBuilder.CreateCamera(painter.Spawn + new Vector2(0f, 1.5f), player.transform, out CameraFollow follow);
            CombatSetupBuilder.BuildHud(cam, player, ctx.Combat);
            BackgroundBuilder.Build();
            if (painter.Night)
                painter.FinishNight(player);

            Canvas menus = UiKit.CreateCanvas("Menuler", cam, 200);
            LevelCompleteUI complete = BuildCompletePanel(menus.transform);
            BuildPauseMenu(menus.transform, player.GetComponent<PlayerInputReader>());
            UiKit.CreateEventSystem();

            var manager = new GameObject("LevelManager").AddComponent<LevelManager>();
            TestSceneBuilder.SetField(manager, "player", player.GetComponent<PlayerController>());
            TestSceneBuilder.SetField(manager, "cameraFollow", follow);
            TestSceneBuilder.SetField(manager, "completeUI", complete);
            var mso = new SerializedObject(manager);
            mso.FindProperty("killY").floatValue = painter.KillY;
            mso.ApplyModifiedPropertiesWithoutUndo();

            string path = $"{SceneFolder}/{info.Scene}.unity";
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log("[DesertGecko] Level kuruldu: " + path);
            return painter;
        }

        static void SetBuildScenes()
        {
            var paths = new List<string> { $"{SceneFolder}/{LevelCatalog.MainMenuScene}.unity" };
            paths.AddRange(LevelCatalog.Levels.Select(l => $"{SceneFolder}/{l.Scene}.unity"));
            // Test sahnesi listede kalsın ama oyunun sürümüne girmesin.
            string testScene = $"{SceneFolder}/TestLevel_Movement.unity";
            paths.Add(testScene);
            EditorBuildSettings.scenes = paths
                .Where(p => File.Exists(p))
                .Select(p => new EditorBuildSettingsScene(p, p != testScene))
                .ToArray();
        }

        // =====================================================================
        // Level tanımları. Birim = 1 tile = 32 piksel; y = zeminin üst yüzeyi.
        // Gila: tek zıplama ~3 birim yükseğe / ~6 birim öteye, çift zıplama ~5 birim yükseğe,
        // süzülürken her 1 birim düşüşte ~3 birim ilerler; her duvara tırmanabilir.
        // =====================================================================

        // Level 1: Kızgın Kum Vadisi, tek ve uzun bir yol. Üç bölüm ve aralarındaki iki iniş.
        // Bölümler kendi yerel x'iyle yazılır (OriginX), böylece biri uzayınca sadece sonrakilerin başlangıcı değişir.
        // Her bölüm alçaktan başlayıp tırmandığı için yükseklik birikmez: arka plan ve killY her yerde aynı çalışır.
        const float KanyonX = 160f, AkbabaX = VahaX + 63f; // Akbaba Gölgesi'nin girişi Kuru Vaha'nın kapısından sonraki koridorun sonunda

        static void Level_1(LevelPainter p)
        {
            p.Spawn = new Vector2(0f, 0f);
            p.Boundary(-9f);
            // Çöl toprağı: fosiller, kemikler, kökler, gömülü mezar.
            p.Veins = new[] { "fosil", "kemik", "kok", "kok_ag", "kaya", "kaya_iri", "yarik", "mezar" };

            Bolum_IlkAdimlar(p);
            Dekor_IlkAdimlar(p);
            Baglanti_VadiyeInis(p);

            p.OriginX = KanyonX;
            Bolum_KanyonDuvarlari(p);
            Dekor_KanyonDuvarlari(p);

            p.OriginX = VahaX;
            Bolum_KuruVaha(p);
            Dekor_KuruVaha(p);

            p.OriginX = AkbabaX;
            Bolum_AkbabaGolgesi(p);
            Dekor_AkbabaGolgesi(p);

            p.ShotPoints.AddRange(new[] { new Vector2(138f, 8f), new Vector2(156f, 3f), new Vector2(VahaX + 10f, 11f), new Vector2(VahaX + 64f, 10f), new Vector2(VahaX + 66f, 23f), new Vector2(VahaX + 78f, 32f), new Vector2(VahaX + 92f, 34f), new Vector2(VahaX + 111f, 31f), new Vector2(VahaX + 64f, 29f), new Vector2(VahaX + 90f, 40f), new Vector2(VahaX + 80f, 23f), new Vector2(VahaX + 67f, 19f), new Vector2(VahaX + 96f, 26f), new Vector2(VahaX + 111f, 37f), new Vector2(VahaX + 75f, 36f), new Vector2(VahaX + 30f, 9f), new Vector2(VahaX + 40f, 1f), new Vector2(VahaX + 13f, 3.5f),
                new Vector2(VahaX + 76f, 17f), new Vector2(VahaX + 75f, 31f), new Vector2(VahaX + 62f, 16f), new Vector2(403f, 11f), new Vector2(370f, 8f), new Vector2(491f, 28f),
                new Vector2(22f, 3f), new Vector2(34f, 4f), new Vector2(62f, 9f), new Vector2(82f, 14f), new Vector2(205f, 4f), new Vector2(503f, 28f), new Vector2(AkbabaX + 90f, 24f), new Vector2(AkbabaX + 124f, 28f) });
        }

        // İlk Adımlar: her mekaniği tabelayla tek tek öğreten eğitim bölümü.
        static void Bolum_IlkAdimlar(LevelPainter p)
        {
            // Koşma
            p.Ground(-8f, 16f, 0f);
            p.Sign(6f, 0f, "A / D: koş"); // doğar doğmaz açılmasın (SignPost.showDistance 3.5)
            p.Plant("kaktus_00", -4f, 0f);
            p.Plant("kaktus_21", 9.5f, 0f);
            p.CrystalLine(6f, 0.7f, 3, 1f);

            // Zıplama
            p.Sign(13f, 0f, "Space: zıpla\nBoşluğun üstünden atla");
            p.Ground(18.5f, 32.5f, 0f);
            p.Steps(32.5f, 34f, 0f, 2f);
            p.Crystal(17.2f, 2.4f);
            p.Plant("kaktus_12", 24f, 0f);

            // Basamak
            p.Ground(34f, 46f, 2f);
            p.Plant("kaktus_22", 40f, 2f);

            // Çift zıplama
            p.Sign(42.5f, 2f, "Havadayken tekrar Space:\nçift zıplama (kuyruk itişi)");
            p.Ground(46f, 76f, 6f); // aynı yükseklikte tek parça: iki parçanın birleşim yerinde karakter takılır
            p.Crystal(45f, 5.4f);
            p.Checkpoint(49f, 6f);

            // Dil: böcek ve ilk akrep
            p.Sign(53f, 6f, "J: dil saldırısı\nBöcek yakala can yenile, akrebe 3 kez vur");
            p.Bug(57f, 7.3f);
            p.Scorpion(71f, 6f);
            p.Plant("kaktus_16", 68f, 6f);

            // Duvar tırmanma
            p.Sign(70.5f, 6f, "Duvara doğru bas: yapış\nW / S: tırman"); // duvardan uzakta: parşömen merdivene taşmasın
            p.Ground(76f, 92f, 12f);
            p.Ladder(75.5f, 6f, 12.6f);
            p.CrystalLine(75.4f, 8f, 3, 1.3f, vertical: true);
            p.Plant("kaktus_03", 84f, 12f);

            // Süzülme
            // Karşı taraf sadece 2 birim alçakta: süzülüşle levelin geri kalanı atlanamaz.
            p.Sign(88f, 12f, "Uçurumdan atla, düşerken\nSpace basılı tut: süzül");
            p.CrystalArc(94f, 15.5f, 100f, 12.5f, 5); // zıplayıp süzülenin yolu
            p.Ground(101f, 133f, 10f);
            p.Checkpoint(105f, 10f);

            // Kuyruk
            p.Sign(111f, 10f, "N: kuyruk fırlat. Kuyruk\nçıkana kadar süzülemezsin!");
            p.Bug(115f, 11.3f);
            p.Scorpion(121f, 10f);
            p.Scorpion(126f, 10f);
            p.Plant("kaktus_01", 118f, 10f);
            p.ArrowSign(131.8f, 10f, "sag_asagi"); // vadiye iniş: kayalardan aşağı
        }

        // Bağlantı 1: eğitimin tepesinden kayalık basamaklarla vadi tabanına. Düşmansız nefes alma yeri;
        // sondaki böcek canı doldurur, kanyonun başındaki checkpoint de burayı kapatır.
        static void Baglanti_VadiyeInis(LevelPainter p)
        {
            p.CrystalArc(134f, 10.5f, 138f, 8.6f, 3);
            p.Ground(133f, 139f, 7.5f);
            p.Plant("kaktus_12", 136.5f, 7.5f);
            p.Ground(139f, 146f, 5f);
            p.Bug(142.5f, 6.3f);
            p.Plant("kaktus_22", 145f, 5f);
            p.Platform(149f, 3f, "platform_03");
            p.Crystal(149f, 3.8f);
        }

        // Kanyon Duvarları: platformlar, tırmanma, yüksek kanyon ve uzun süzülüş.
        static void Bolum_KanyonDuvarlari(LevelPainter p)
        {
            p.Ground(-8f, 18f, 0f);
            p.Checkpoint(-5f, 0f);
            p.PlaceSign(-0.5f, 0f, "Kanyon Duvarları");
            p.Scorpion(10f, 0f);
            p.CrystalLine(4f, 0.7f, 3, 1f);
            p.Plant("kaktus_02", -3f, 0f);
            p.Plant("kaktus_19", 8f, 0f);

            // Halatlı platformlarla uçurum geçişi
            // Platformlar arası boşluklar yeni hıza göre daraltıldı
            p.Platform(21f, 2f, "platform_03");
            p.Platform(25.5f, 3.5f, "platform_00");
            p.Platform(30f, 2.5f, "platform_02");
            p.Crystal(21f, 2.8f);
            p.Crystal(25.5f, 4.3f);
            p.Crystal(30f, 3.3f);

            p.Ground(34f, 99f, 1f);
            p.Checkpoint(34.8f, 1f);
            HarabeBanka(p);

            // Bankanın kaçış kapısından çıkılan kayalık tepe
            p.Ground(99f, VahaX - KanyonX, 13f); // devamı Kuru Vaha'nın tepesi (Bolum_KuruVaha, oyulmuş kaya)
            p.Checkpoint(101f, 13f);
            p.BankProp("el_arabasi", 104f, 13f - 0.05f);
            // Arabanın kasası yanıyor: alevlerin dibi kasanın ön tahtasının arkasında kalır
            p.BankFlame(104.2f, 13.55f, 1.05f, LevelPainter.BankPropOrder - 1, false);
            p.BankFlame(104.9f, 13.5f, 1.35f, LevelPainter.BankPropOrder - 1);
            p.BankFlame(105.4f, 13.55f, 0.95f, LevelPainter.BankPropOrder - 1, false);
            p.BankProp("varil", 107f, 13f - 2f / 32f); // dik varil, dibi toprağa hafif gömülü
            p.Checkpoint(112f, 13f);
            p.Scorpion(119f, 13f);
            p.Bug(116f, 14.3f);
        }

        // Akbaba Gölgesi: önce üstü kapalı, katman katman bir mesa (tek yönlü platformlarla zikzak),
        // sonra havada dönen sütunlar (yapış, öbür yüze taşın), dikenli kule üstünden süzülüş ve uçan sütunlar.
        static void Bolum_AkbabaGolgesi(LevelPainter p)
        {
            // Önü Kuru Vaha (Bolum_KuruVaha): mühürlü kapıdan sonra kaya tavanın altındaki koridordan buraya inilir.
            p.Ground(21f, 64f, 3f); // Kuru Vaha'nın koridorunun ucundan buraya atlanır; mesanın alt katıyla tek parça
            p.PlaceSign(22.8f, 3f, "Akbaba Gölgesi");
            p.Checkpoint(25.6f, 3f);
            p.Sign(32f, 3f, "Kapalı mesa: platformlarla çık\nS + Space: platformdan in");

            // --- Birinci mesa: 3 kat. Duvar tırmanılamaz, katlar arası tek yol platformlar. ---
            const float floor1 = 3f, floor2 = 8f, floor3 = 13f, roof = 17f;
            p.BackWall(31f, 63f, floor1, roof);
            p.BackWall(27f, 31f, floor1, floor1 + 3f); // giriş tünelinin arkası: mağaraya girerken gökyüzü görünmesin
            p.RockMass(27f, 31f, floor1 + 3f, roof);  // giriş tünelinin üstü
            // Yamacın yüzü: Kuru Vaha'nın kaya çıkıntıları (9-14, 18-24) mesaya yaslanır, aralarında yüz görünür
            p.RockEdge(27f, 20f, floor1 + 3f, -1); // koridor (vahanın kaya tavanının altı)
            p.DoorFade(27f, -1, 4.5f, floor1, floor1 + 3f);
            // Tavan: Kuru Vaha'daki yıkıntı (y 26..41.9) mesanın içine x 57.3'e kadar uzanır (yıkıntının devamı, Vaha'da çizilir)
            // Yıkıntının kestirme tüneli (Vaha'da çizilir) bu kayanın içinden geçer: y 21.8..25.65 (tavanı yıkıntının taş döşemesinin altı), x 27..34.5; kuyusu 32..34.5
            p.RockMass(27f, 66f, roof, 21.8f);
            p.RockMass(34.5f, 66f, 21.8f, 26f);
            p.RockMass(27f, 32f, 25.65f, 26f);
            p.RockMass(57.3f, 66f, 26f, 41.9f); // yıkıntının son odasının sağ duvarı (Vaha x 120.3)
            p.RockMass(27f, 66f, 41.9f, 60f);
            p.RockMass(63f, 66f, GroundBottom, floor3 - 1f); // kalın sağ duvar, kapı en üst katta bir tünel
            p.RockEdge(66f, floor3, GroundBottom, 1);
            p.RockMass(63f, 66f, floor3 + 3f, roof);
            p.RockEdge(66f, 40f, floor3 + 3f, 1);
            p.DoorFade(66f, 1, 4.5f, floor3 - 1f, floor3 + 3f);

            // 1. kat: sağa koş, sağ uçtaki platformlardan yukarı çık
            p.Scorpion(38f, floor1);
            p.Ledge(43f, 48f, floor1 + 2.3f);
            p.CrystalLine(44f, floor1 + 3.1f, 3, 1.5f);
            p.Bug(50f, floor1 + 1.3f);
            p.Ledge(54f, 62f, floor1 + 2.5f);
            p.Ledge(52f, 56f, floor2); // 2. kat döşemesinin devamı, alttan geçilir

            // 2. kat: sola koş
            p.Slab(31f, 52f, floor2);
            p.Checkpoint(50f, floor2);
            p.Snake(40f, floor2);
            p.Ledge(45f, 48.5f, floor2 + 2.2f);
            p.Crystal(46.75f, floor2 + 3f);
            p.Bug(32.5f, floor2 + 1.3f); // koridorun sonundaki küçük ödül
            p.Ledge(36f, 42f, floor2 + 2.5f);
            p.Ledge(40f, 44f, floor3); // 3. kat döşemesinin devamı, alttan geçilir

            // 3. kat: sağa koş, kapıdan çık
            p.Slab(44f, 66f, floor3, register: true);
            p.Scorpion(52f, floor3);
            p.Ledge(49f, 53f, floor3 + 2f);
            p.CrystalLine(50f, floor3 + 2.8f, 2, 2f);
            p.Jackal(59f, floor3);

            // Mesanın kapısından aşağıdaki düzlüğe inilir: nefes alma, checkpoint, dönen sütunların tanıtımı.
            p.Ground(66f, 83f, 9f, climbable: false);
            p.Checkpoint(69f, 9f);
            p.Sign(76f, 9f, "Bronz göbekli sütuna yapış: döner,\nseni öbür yüze taşır. Üstünde durma!");
            p.Plant("kaktus_06", 72.5f, 9f);
            p.Bug(80.5f, 10.3f);

            // --- Dönen Sütunlar (kullanıcının çizimi, sayfa 5; sayfa sola çevrilir): iki sıra dönen sütun arasında
            // baca gibi yukarı. Yüzüne yapışınca sütun yarım tur döner, Gila'yı öbür yüzüne taşır; karşı sıraya
            // duvar zıplamasıyla geçilir. Sıralar arası 4-4.5 birim. Aşağısı uçurum: düşen ölür.
            p.MechanicPassage(83f, 110f); // sütunlar menzil kontrolünün bilmediği bir geçiş
            // Biri dışında hepsi uzun davul (3.8 birim): üst üste gelenlerin arasında ~0.8 birim boşluk kalır.
            p.SpinColumn(87.5f, 14f);       // ilk sütun: düzlükten zıplanır
            p.SpinColumn(92.7f, 18.5f);     // karşı sıra
            p.SpinColumn(87.5f, 23f);
            p.SpinColumn(84f, 26.8f);       // sol yandaki
            p.SpinColumn(88f, 30.8f, "akb_donen_sutun_kisa"); // tek kısa olan
            p.SpinColumn(92.7f, 32f);
            p.SpinColumn(98f, 32.5f);       // son sütun: buradan süzülünür
            p.CrystalArc(83.5f, 11f, 86.3f, 13.8f, 3);
            p.Crystal(90.1f, 17.5f);
            p.Crystal(90.1f, 21.5f);
            p.Crystal(85.7f, 25.4f);
            p.Crystal(90.3f, 31.8f);
            p.Crystal(95.4f, 33.4f);

            // Tepesi dikenli kaya kulesi: son sütunun altında, üstünden süzülerek geçilir.
            p.Ground(96.5f, 102.5f, 27f, climbable: false);
            p.ThornTop(96.5f, 102.5f, 27f);
            p.CrystalArc(100.5f, 35f, 109.5f, 26.5f, 6);

            // Çimenli iniş yeri: nefes alma, checkpoint.
            p.Ground(110f, 116.5f, 25f, climbable: false);
            p.Checkpoint(111.5f, 25f);
            p.Sign(113.5f, 25f, "Kemikli kuleye tutunulmaz:\nüstüne in");
            p.Bug(115.8f, 26.3f);

            // --- Uçan sütunlar (sayfa 6): yüzlerine yapışılır; aradaki kemikli kuleye tutunulmaz, üstüne inilir.
            p.MechanicPassage(116.5f, 126f); // uçan sütuna yapışarak çıkılır
            p.FloatingColumn(120.5f, 30.5f, "akb_ucan_sutun_uzun", crumbles: true); // dokununca dökülür: oyalanma
            p.Crystal(120.5f, 31.5f);
            p.Ground(126f, 128.5f, 24.8f, climbable: false);       // tutunmak yok
            p.Deco("akb_heykel_kucuk", 127.2f, 24.8f);
            p.FloatingColumn(133f, 28.7f, "akb_ucan_sutun_uzun", crumbles: true);
            p.Crystal(133f, 29.7f);

            // Son düzlük ve akrep sürüsü: yüzüne tutunulmaz.
            const float finalY = 26f;
            p.Ground(138f, 170f, finalY, climbable: false);
            p.Checkpoint(141f, finalY);
            p.Plant("kaktus_17", 144f, finalY);
            p.Scorpion(148f, finalY);
            p.Bug(151f, finalY + 1.3f);
            p.Jackal(154f, finalY);
            p.Table(157f, finalY, "platform_13");
            p.Snake(160f, finalY);
            p.Goal(166f, finalY);
            p.Boundary(170f);

            // Botun izlediği yol; test bu noktaları sırayla gezer.
            p.Route(58f, floor1 + 2.5f, 54.5f, floor2, 38.5f, floor2 + 2.5f, 41.5f, floor3, 66f, floor3, 75f, 9f,
                111.5f, 25f, 120.5f, 30.5f, 127.2f, 24.8f, 133f, 28.7f, 166f, finalY);
        }

        // Level 2: Terk Edilmiş Maden. Orta zorluk. Her bölümün kendine ait bir fikri var, tekrar eden geçiş yok:
        // fikir önce güvenli yerde tanıtılır, sonra sertleşir, sonra beklenmedik biçimde kullanılır.
        //   Kanyon Ağzı  : hareketli platform        Maden Şaftı : çürük tahta, zikzak baca, sarmaşıklı gizli oda, düşen kaya, asansör
        //   Rüzgâr Geçidi: sıcak hava sütunu         Derin Galeri: zikzak kuyu, dövüş odası, kaya altında köprü
        //   Son Tırmanış : hepsi bir arada
        // İki madenin girişi de çıkışı da farklı: tahtası yıkılan kuyu / zikzak kuyu, asansörlü kapı / sıcak hava bacası.
        // Maden Şaftı'nın göçük galerisi eski koridordan bu kadar uzun: sonraki bölümler o kadar sağda.
        const float GaleriUzama = 40f;
        // Son Tırmanış bacanın hemen sağında başlar: ilk zemini Derin Galeri'nin labirentinin üstünü örter.
        const float MadenSaftiX = 100f, RuzgarGecidiX = 223f + GaleriUzama, DerinGaleriX = 311f + GaleriUzama,
            SonTirmanisX = DerinGaleriX + BacaR;

        static void Level_2(LevelPainter p)
        {
            p.Spawn = new Vector2(0f, 0f);
            p.Boundary(-9f);
            // Terk edilmiş maden: kalıntılar, cevher damarları, kristaller, gömülü sandıklar.
            p.Veins = new[] { "maden", "maden_eski", "cevher", "kristal", "hazine", "harabe", "kok_sik", "kaya", "kirik", "oyuk", "sizinti", "fosil" };
            p.LedgeStyles = new[] { "plat_tahta", "plat_izgara", "plat_kok", "plat_tas" }; // maden iskelesi ve ızgarası

            Maden_KanyonAgzi(p);
            Dekor_KanyonAgzi(p);
            p.OriginX = MadenSaftiX;
            Maden_Safti(p);
            Dekor_MadenSafti(p);
            p.OriginX = RuzgarGecidiX;
            Maden_RuzgarGecidi(p);
            Dekor_RuzgarGecidi(p);
            p.OriginX = DerinGaleriX;
            Maden_DerinGaleri(p);
            Dekor_DerinGaleri(p);
            p.OriginX = SonTirmanisX;
            Maden_SonTirmanis(p);
            Dekor_SonTirmanis(p);

            // Botun geri dönmesi ya da durup beklemesi gereken yerler; dünya koordinatı.
            p.OriginX = 0f;
            // Düşüş sınırı (KillY) labirent için -30'a indi; labirentin dışında uçurumlar eskisi gibi -14'te öldürür.
            p.FallZone(-20f, DerinGaleriX + 92f, -14f);
            p.FallZone(DerinGaleriX + LabirentR + SagKaya, SonTirmanisX + 150f, -14f);
            // Maden Şaftı'nın girişinde zikzak baca; üst koridor sağa, bir kat aşağı, sola, bacadan dibe.
            p.Route(115f, 3.5f, 113f, 6f, 115f, 8.5f, 113f, 11f, 115f, 13.5f, 113f, 16.5f, 118f, 19f, 129.5f, 14f, 123f, 1f, 140f, 1f, 151f, 3.8f, 153f, 6.4f, 156f, 8.8f, 214f, 8.8f, 250f, 4f, 250f, 16f, 257f, 16f, 266f, 15f, 350f, 22f, 363f, 20f, 359f, 15f, 355f, 10f, 393f, 1f);

            p.ShotPoints.AddRange(new[]
            {
                new Vector2(20f, 3f), new Vector2(45f, 7f), new Vector2(72f, 12f), new Vector2(103f, 9f), new Vector2(151f, 4f),
                new Vector2(168f, 4f), new Vector2(228f, 9f), new Vector2(248f, 11f), new Vector2(284f, 17f), new Vector2(306f, 19f),
                new Vector2(338f, 20f), new Vector2(255f, 17f), new Vector2(358f, 16f), new Vector2(359f, 10f), new Vector2(361f, 5f), new Vector2(378f, 4.5f), new Vector2(390f, 5f),
                new Vector2(422f, 5f), new Vector2(452f, 6f), new Vector2(490f, 12f),
                new Vector2(SonTirmanisX + 37f, 22f), new Vector2(8f, 3f), new Vector2(116f, 10f), new Vector2(124f, 15f), new Vector2(124f, 5f), new Vector2(88f, 14f), new Vector2(270f, 17f), new Vector2(SonTirmanisX + 11f, 22f), new Vector2(SonTirmanisX + 72f, 26f),
            });
        }

        // Kanyon Ağzı (yüzey). Fikir: hareketli platform.
        static void Maden_KanyonAgzi(LevelPainter p)
        {
            p.Ground(-8f, 12f, 0f);
            p.Plant("kaktus_07", -4f, 0f);
            p.PlaceSign(1.5f, 0f, "Terk Edilmiş Maden"); // altınların (4-5) gerisinde
            p.CrystalLine(4f, 0.7f, 2, 1f);
            p.Scorpion(8f, 0f);

            // Tanıtım: tek platform, kısa boşluk
            p.Mover(15f, 1f, "tahta_zincir", new Vector2(6f, 0f), 2.2f);
            p.CrystalArc(16f, 2.5f, 21f, 2.5f, 3);

            // Düşman ikilisi: yılan mermisi oyuncuyu akrebin üstüne sıçratır
            p.Ground(24f, 40f, 2f);
            p.Scorpion(28f, 2f);
            p.Plant("kaktus_19", 31f, 2f);
            p.Snake(35f, 2f);

            // Sertleşme: yüksek kayaya asansörle çık. Kayanın yüzüne yapışılmaz: asansör kaçarsa tırmanarak kestirilmez.
            p.Mover(43f, 3f, "tahta_tekerlek", new Vector2(0f, 7.5f), 2f);
            p.Crystal(43f, 7f);
            p.Crystal(43f, 9f);
            p.Ground(46f, 62f, 10f, climbable: false);
            p.Checkpoint(48f, 10f);
            p.Plant("kaktus_05", 52f, 10f);
            p.SahteCali(50f, 10f);
            p.Jackal(57f, 10f);

            // Bükülme: yatay ve dikey platform sırayla; biri kaçarsa diğeri uzaklaşmış olur
            p.Mover(65f, 10f, "tahta_zincir", new Vector2(6f, 0f), 2.5f);
            p.Crystal(68f, 11.5f);
            p.Mover(76f, 8f, "tahta_tekerlek", new Vector2(0f, 5f), 2f, 0.5f);
            p.Crystal(76f, 14.3f);
            p.Platform(71.5f, 15.8f, "ada_2"); // asansörün tepesinden çift zıplamayla çıkılan ödül adası
            p.CrystalLine(70.5f, 16.8f, 3, 1f);

            p.Ground(79f, 100f, 12f, climbable: false); // platformlar kaçarsa yüzüne tutunup çıkılmasın
            p.Scorpion(83f, 12f);
            p.Table(87f, 12f, "iskele_kirmizi");
            p.Crystal(87f, 14.2f);
            p.Snake(91f, 12f);
            p.SahteCali(84f, 12f);
            p.Fare(93f, 12f);
            p.ArrowSign(99.2f, 12f, "asagi"); // kuyu ağzı: yol çürük tahtalardan aşağı
            p.PlaceSign(95.8f, 12f, "Maden Kuyusu\nDikkat: çürük tahta!");
        }

        // Maden Şaftı (yer altı). Giriş: üstünden geçilen tahtalar yıkılır, oyuncu kuyuya düşer.
        // Düştüğü yerde yol kapalı: dar bir bacada sağlı sollu raflarla zikzak tırmanılır. Üst koridor sağa gider,
        // sağ uçta bir kat aşağı inilir, köprünün altından sola dönülür ve bacadan dibe düşülür. Bacanın dibinde
        // sarmaşıkla örtülü sahte kaya: önündeki çentikten gizli odaya girilir; odanın altındaki alçak tünelden çıkılır.
        // Fikir: düşen kaya (önce boş yerde, sonra sıra sıra). Çıkış: düşman ateşi altında asansör. Tavanda ikinci gizli oda.
        static void Maden_Safti(LevelPainter p)
        {
            const float floorA = 1f, roofA = 9.5f, floorB = 4f, roofB = 11f, roofC = 22f, exitY = 16f;
            // Kalın sol duvar (8-12), zikzak baca (12-16), kör kaya (16-21), iniş bacası (21-25), gizli oda (25-31,
            // taban 4.5), sağ duvar (31-33). Üst koridor taban 19 / tavan 23 (12-31), sağ uçta (28-31) alt koridora
            // inilir: taban 14, tavanı köprünün altı (25-31). Sonrası eski düzenin 16 birim sağı.
            const float climbL = 12f, climbR = 16f, blockR = 21f, dropR = 25f, bridgeR = 28f, roomR = 31f, wallR = 33f;
            const float upperFloor = 19f, upperRoof = 23f, lowerFloor = 14f, roomFloor = 4.5f, roomRoof = 8f, wallBottom = 4.5f;
            const float s = 16f; // eski düzenden kayma
            // Göçük galerisi (galleryL .. 62+t): eski koridordan GaleriUzama kadar uzun. Sonrası (asansör katı) t kadar sağda.
            const float t = s + GaleriUzama;
            // Galeri tavanı destek kirişlerinin (görünen boyu 4 birim) tepesine oturur: tünel hissi, kirişler tavanı tutar.
            const float galleryL = 44f, galleryRoof = 11.8f, deckY = 8.8f, deckBottom = 8f;

            p.CaveMouth(0f, 8f, 12f, 5f);
            p.CaveWall(8f, wallR, upperRoof + 1f); // koridorlar mağaranın tavanından yüksekte: arka duvar da yükselir
            p.CaveWall(wallR, 101f + t, roofC);
            // Düşülen yerin sağı: bacanın kalın sol duvarı tavandan iner, altından eğilip girilir
            p.RockMass(8f, climbL, wallBottom, 60f);
            p.RockEdge(8f, 40f, wallBottom, -1);
            p.RockMass(climbL, wallR, upperRoof, 60f); // zikzak bacanın ve üst koridorun tavanı; sağ duvarın üstünü de örter (köşe kesilmesin)
            // Kör kaya: tabandan koridora kadar, yüzüne yapışılmaz (Default). Üstü ve iniş bacasının üstü yürünen döşeme.
            p.RockMass(climbR, blockR, floorA, upperFloor - 1f);
            p.Slab(climbR, bridgeR, upperFloor, 1f); // üst koridor: iniş bacasının üstünden köprü
            // Alt koridor: köprünün altında sola döner; altı gizli odanın tavanı
            p.Slab(dropR, roomR, lowerFloor, 1f);
            p.RockMass(dropR, roomR, roomRoof, lowerFloor - 1f);
            p.RockMass(roomR, wallR, roomFloor - 1f, upperRoof); // sağ duvar: odanın ve koridorların sağı, tavanda biter
            // Göçük galerisi: alçak koridordan sonra tavan yükselir, iki kat; sağ ucunda asansör katının tavanına iner.
            p.RockMass(wallR, galleryL, roofA, 60f);
            p.RockMass(galleryL, 62f + t, galleryRoof, 60f);
            p.RockEdge(galleryL, galleryRoof, roofA, 1);
            p.RockEdge(62f + t, galleryRoof, roofB, -1);
            p.RockMass(62f + t, 66f + t, roofB, 60f);
            p.RockMass(66f + t, 76f + t, 15f, 60f);
            p.RockMass(76f + t, 80f + t, roofB, 60f);
            p.RockMass(80f + t, 104f + t, roofC, 60f);
            p.RockEdge(80f + t, roofC, roofB, 1);
            p.RockMass(100f + t, 104f + t, GroundBottom, exitY - 0.5f); // kalın sağ duvar, kapı en üstte bir tünel
            p.RockMass(100f + t, 104f + t, exitY + 3.5f, roofC);
            // Sütunun iki yüzü de göz önünde: çerçeveli düz kenar yerine pürüzlü yamaç. İçeride alt yüzün üstünü
            // kaya rafı örter; tünelin altı omuzla, üstü yuvarlak köşeyle biter.
            p.RoughFace(100f + t, exitY - 0.8f, floorB, -1, LevelPainter.FaceCap.None);
            p.RoughFace(100f + t, roofC + 0.4f, exitY + 3.5f, -1, LevelPainter.FaceCap.Bottom);
            p.RoughFace(104f + t, exitY, GroundBottom, 1, LevelPainter.FaceCap.Top);
            p.RoughFace(104f + t, 40f, exitY + 3.5f, 1, LevelPainter.FaceCap.Bottom);
            p.DoorFade(104f + t, 1, 4.5f, exitY - 0.5f, exitY + 3.5f);

            // Kuyu ağzı: üç çürük tahta, altında iki tane daha
            p.Crumble(1.33f, 12f, "tahta_ray");
            p.Crumble(4f, 12f, "tahta_ray");
            p.Crumble(6.67f, 12f, "tahta_ray");
            p.Crumble(1.5f, 7f, "tahta_ray");
            p.Crumble(6f, 7f, "tahta_ray");
            p.Crystal(4f, 8.5f);
            p.Crystal(4f, 3.5f);
            p.CaveFloor(0f, 60f, floorA); // yol ayrımının tabanı da (alt tünelin köprüsüne kadar)
            p.WallArrow(8f, 15.2f, -1); // kalın duvarın dış yüzüne asılı ok: tahtaların üstünde duran aşağı insin

            // Zikzak baca: raflar sırayla sağdan, soldan; her biri bir zıplama (2.5) yukarıda. Raflar kayadan çıkar,
            // altından geçilmez: bacanın boş yarısından dolanılır. Duvarlar kaya, yapışıp kestirilmez.
            float[] shelves = { 3.5f, 6f, 8.5f, 11f, 13.5f, 16.5f };
            for (int i = 0; i < shelves.Length; i++)
            {
                bool right = i % 2 == 0;
                float x0 = right ? climbL + 2f : climbL, x1 = right ? climbR : climbL + 2f;
                // Düz ince raf (kademeli kaya karnı geçişi daraltıyordu); ucuna tutunulmaz, zıplayarak çıkılır
                p.Slab(x0, x1, shelves[i], 0.6f, climbable: false);
                p.Crystal((x0 + x1) / 2f, shelves[i] + 0.8f);
            }

            // Üst koridor sağa, sağ uçta bir kat aşağı, alt koridor sola: altınlar yolu çizer, böcek köprüde nöbette
            p.CrystalLine(17f, upperFloor + 0.8f, 6, 1.9f);
            p.Bug(24f, upperFloor + 1.3f);
            p.Snake(20.5f, upperFloor); // köprünün nöbetçisi: bacadan çıkana ateş eder, böcek ödül
            p.CrystalLine(29.5f, lowerFloor + 2.4f, 2, 1.6f, vertical: true);
            p.CrystalLine(27f, lowerFloor + 0.8f, 2, -1.5f);

            // İniş bacası: altınlar çentiğe kadar iner. Çentik (oda tabanının bacaya taşan ucu) ve sarmaşık perdesi
            // odanın kapısını belli eder; sahte kaya içine girilince saydamlaşır. İki yanı sarmaşık.
            p.CrystalLine(23f, 6.5f, 4, 2.3f, vertical: true);
            p.Slab(dropR - 1f, roomR, roomFloor, 1f);
            p.SecretRock(dropR, roomR, roomFloor, roomRoof);
            p.SecretVines(dropR, roomFloor, roomRoof, -1);
            p.WallIvy(blockR, floorA, upperFloor - 1.2f, 1, variant: 1);
            p.WallIvy(dropR, roomRoof, lowerFloor - 0.2f, -1);
            p.Chest(29.5f, roomFloor, 10); // bacadan inen kaşifin sandığı
            p.CrystalLine(25.8f, roomFloor + 0.8f, 3, 1.1f);

            // Tanıtım: düşen kayayı boş yerde göster (alçak tünelden çıkınca)
            p.FallingRock(17f + s + 4f, roofA);
            p.Crystal(17f + s + 4f, 2f);
            Maden_GocukGalerisi(p, floorA, galleryL, 62f + t, deckY, deckBottom, galleryRoof);

            // Gizli oda: kristaller tavanın içini işaret eder, kaya sahtedir
            p.CaveFloor(62f + t, 100f + t, floorB);
            p.Checkpoint(64f + t, floorB);
            p.Ledge(68f + t, 74f + t, 7.5f);
            p.Crystal(71f + t, 8.3f);
            p.Crystal(71f + t, 10.2f);
            p.SecretRock(66f + t, 76f + t, roofB, 15f);
            p.Ledge(66.5f + t, 75.5f + t, 11.5f);
            p.CrystalLine(67.5f + t, 12.4f, 4, 1.5f);
            p.Chest(74.2f + t, 11.5f); // kayıp madencinin sandığı: dille açılır
            p.Bug(71f + t, 13.8f);

            // Çıkış: asansör, üstünden yılan ateş eder
            p.Jackal(84f + t, floorB);
            p.Ledge(82f + t, 90f + t, 10f);
            p.Snake(86f + t, 10f);
            p.Crystal(83f + t, 10.8f);
            p.Armadillo(93f + t, floorB);
            // Armadillonun kazmasıyla ilk kaya: asansörün yanında, yolu kapatmaz. Sağ duvara dayalı (çarpışması ~1.06 geniş):
            // arada boşluk kalırsa oyuncu kayayla duvarın arasına saklanıyor, düşmanlar ulaşamıyordu.
            p.TreasureRock(99.45f + t, floorB);
            // Elektriği kesik asansör: lamba kırmızı yanıp söner. Yanındaki not şalterin yerini bilmeceyle anlatır;
            // şalter tavandaki gizli odada. Şalter indirilince lamba yeşil, kafesin kolu çekilince asansör kalkar.
            PoweredLift mineLift = p.PowerLift(94f + t, 5f, new Vector2(0f, 11f), 2.4f);
            p.Lever(68.4f + t, 12.4f, mineLift);
            p.Note(91.2f + t, floorB,
                "Gücü kestim, şalteri sakladım,\n" +
                "kafesi kuyunun dibinde bıraktım.\n" +
                "Işıldayan taşlar yol gösterir,\n" +
                "tavana bakan sırrı bilir.\n" +
                "Her duvar, duvar sayılmaz;\n" +
                "içinden geçen yolda kalmaz.\n" +
                "Şalteri bul, indir aşağı,\n" +
                "yeşile döner kafesin ışığı.\n\n" +
                "- Ustabaşı");
            // Tünelin tabanı sağ duvarın tepesi; içeride asansörün yanına duvardan kaya rafı çıkar (havada dal durmasın)
            p.Slab(100f + t, 104f + t, exitY, 0.5f, register: true);
            p.Shelf(96.5f + t, 100f + t, exitY, 1.2f, 1, register: true);
            p.Crystal(98f + t, exitY + 0.8f);
        }

        // Rüzgâr Geçidi (yüzey). Fikir: sıcak hava sütunu, Gila'nın süzülüşünü yukarı taşır.
        // GÖÇÜK GALERİSİ (Maden Şaftı'nın ortası, x 44 .. 118). Alçak koridordan geniş bir yol ayrımına çıkılır; maden
        // iki kata ayrılır, asansör katında yeniden birleşir. İki yol da uzun, ikisinin de kendi fikri ve ödülü var:
        //
        //   ÜST KAT, "Kirişli Galeri" (sinematik kaçış): tavanı çürük ahşap kirişlerle tutulan galeri. Sakin girilir,
        //     kirişler çatırdar, tavandan toz iner. Ortasında tavan çöker: ağır çekim, kamera göçüğün başladığı yere
        //     bakar, sonra cephe soldan sağa kovalar (toz-taş perdesi, kare kare kırılan kirişler, sırayla düşen kayalar).
        //     Kaçarken: çürük tahtalar, devrilmiş kiriş yığını (üstünden atla), açık bir yarık. Çıkışı geçince tavan
        //     arkandan iner ve galeriyi molozla mühürler; mühür kapanırken içeride kalan göçüğün altında kalır.
        //     Altınların çoğu burada.
        //   ALT KAT, "Dinamit Tüneli" (bilmece ve dövüş): çürük köprü, akrep ve yılan, sonra tüneli kesen iki çatlak
        //     duvar. Kuyruk, mermi seker; tek çare yarasanın dinamiti. Birincide yarasa senin tarafında: duvarın dibinde
        //     onu kışkırt. Aradaki dinamit deposunda checkpoint, çakal ve sandık. İkincide yarasa duvarın ÖBÜR yanında:
        //     sesini duyurunca sana attığı dinamit aradaki duvara çarpar ve yolu kendisi açar.
        //
        // Girişler kolay: yol ayrımında iki yön oku; üst kata ahşap basamaklar (birer zıplama), alt tünel düz devam eder.
        // Galeri katı galeriFloor, alt tünelin tavanı (galeri katının altı) deckBottom.
        static void Maden_GocukGalerisi(LevelPainter p, float floorA, float galleryL, float galleryR, float deckY,
            float deckBottom, float roof)
        {
            // --- Yol ayrımı (44..54): checkpoint, tabela, iki ok, basamaklar ---
            p.Checkpoint(45.5f, floorA);
            p.Sign(42.6f, floorA, "Üst galeri: kirişler çürük, koşmaya hazır ol.\nAlt tünel: göçükleri dinamit açar."); // basamakların solunda: yazısı onları örtmesin
            p.ArrowSign(47.2f, floorA, "sag_yukari");
            p.ArrowSign(55.8f, floorA, "sag");
            p.Ledge(49.5f, 52.5f, 3.8f, register: true, style: "plat_tahta");
            p.Ledge(51.5f, 54.5f, 6.4f, register: true, style: "plat_tahta");
            p.CrystalArc(50.5f, 5f, 55f, 10f, 3);

            // --- ÜST KAT: Kirişli Galeri ---
            p.Slab(54f, 74f, deckY, deckY - deckBottom, register: true);          // A: sakin bölüm, tetik ortasında
            p.Crumble(75.4f, deckY, "tahta_ray", staysFallen: true);               // çürük tahtalar: çöken geri gelmez
            p.Crumble(78.1f, deckY, "tahta_ray", staysFallen: true);
            p.Slab(79.5f, 96f, deckY, deckY - deckBottom, register: true);         // B: devrilmiş kiriş yığını
            p.Slab(92.3f, 93.7f, deckY + 1f, 1f, climbable: false);                // yığının çarpışması: üstünden atlanır
            p.Deco("mgr_destek_4", 93f, deckY, -4);
            p.Slab(99f, galleryR - 2f, deckY, deckY - deckBottom, register: true); // C: açık yarıktan (96-99) sonra, çıkış
            p.Sign(58.6f, deckY, "Kirişler çatırdıyor...\nDurma, koş!");
            p.CrystalLine(57f, deckY + 0.8f, 5, 1.8f);
            p.CrystalArc(73.6f, deckY + 1.8f, 80f, deckY + 1.8f, 3);
            p.CrystalArc(91.5f, deckY + 2.4f, 94.5f, deckY + 2.4f, 2);
            p.CrystalArc(95.6f, deckY + 1.9f, 99.4f, deckY + 1.9f, 2);
            p.CrystalLine(101f, deckY + 0.8f, 4, 1.6f);
            // Göçük üst katın yarıklarından (çürük tahtalar, açık yarık) alt tünele de dökülür: aşağı düşen kurtulamaz, acele eder.
            p.CaveInPours(floorA, deckBottom, new[] { 76.75f, 97.5f }, new[] { 2.6f, 1.4f });
            p.CaveIn(trigger: 64f, start: 55f, deckY, roof, sealX: 110.5f,
                rockXs: new[] { 58.5f, 61f, 66f, 71.5f, 75f, 77.5f, 80.5f, 84f, 88f, 92f, 94.5f, 97.5f, 100.5f, 104f, 108f },
                beamXs: new[] { 57f, 63f, 69f, 82f, 90f, 102f, 107f });
            p.Firefly(113.5f, deckY + 1.4f); // mührün ardında soluklan

            // --- ALT KAT: Dinamit Tüneli ---
            p.Chasm(60f, 68f, floorA);
            p.Crumble(61.33f, floorA, "tahta_ray");
            p.Crumble(64f, floorA, "tahta_ray");
            p.Crumble(66.67f, floorA, "tahta_ray");
            p.Crystal(64f, 2.5f);
            p.CaveFloor(68f, galleryR, floorA);
            // Birinci göçük tıkacı: akrep, yılan ve dinamitçi yarasa korur. Hepsi ölmeden işlemez; yarasa düşünce
            // dinamit demeti yerde kalır, onu tıkaca at (yarasanın kendi attığı dinamit tıkacı açmaz).
            GameObject scorpion = p.Scorpion(72f, floorA);
            GameObject snake = p.Snake(77.5f, floorA);
            p.Sign(79.2f, floorA, "Göçük yolu tıkamış. Haydutları temizle,\ndinamitçinin dinamitiyle patlat!");
            GameObject tunnelBat = p.Yarasa(81.5f, deckBottom);
            p.Deco("mgr_tnt", 83f, floorA);
            CaveInBlock(p, 85.2f, floorA, deckBottom, new[] { scorpion, snake, tunnelBat }, onlyPlayerBlast: true);
            // Dinamit deposu: çıkışı kalın bir göçük tıkar. Onu ancak Gila'nın kendi attığı dinamit açar, o da depoyu
            // tutan haydutlar (çakal ve dinamitçi yarasa) ölmeden işlemez. Yarasa düşünce dinamit demeti yerde kalır:
            // al, tıkaca at. Üst kattan bu depoya düşen için göçük yarıktan buraya da dökülür: acele et.
            p.Checkpoint(88.5f, floorA, reach: deckBottom - floorA - 0.5f); // üstteki galeriden geçen bunu yakmasın
            GameObject jackal = p.Jackal(93f, floorA);
            GameObject depotBat = p.Yarasa(100f, deckBottom, wakeHalfWidth: 7f);
            p.Chest(96.5f, floorA, 8);
            p.Bug(90.5f, floorA + 1.3f);
            p.Sign(101.2f, floorA, "Göçük kalın. Haydutları temizle,\ndinamitçinin dinamitiyle patlat!");
            CaveInBlock(p, 104.6f, floorA, deckBottom, new[] { jackal, depotBat }, onlyPlayerBlast: true);
            p.CrystalLine(110f, floorA + 0.8f, 4, 1.5f);
        }


        // Göçük tıkacı: tüneli tabandan tavana kapatan, dinamitle kırılan kaya blok.
        static void CaveInBlock(LevelPainter p, float x, float floorY, float ceilingY, GameObject[] guards = null, bool onlyPlayerBlast = false) =>
            p.CrackedWall(x, floorY, ceilingY, guards, onlyPlayerBlast);

        static void Maden_RuzgarGecidi(LevelPainter p)
        {
            p.Ground(0f, 18f, 15f);
            p.Checkpoint(3f, 15f);
            p.Plant("kaktus_21", 6f, 15f);
            p.Snake(10f, 15f);
            p.Sign(15.5f, 15f, "Sıcak hava seni taşır:\natla, Space basılı tut");
            p.Fare(6.5f, 15f);

            // Tanıtım: tek sütun, kısa boşluk
            p.Thermal(19f, 24f, 8f, 21f, 17f);
            p.CrystalLine(21.5f, 15f, 3, 2f, vertical: true);
            p.Ground(26f, 36f, 18f);
            p.Plant("kaktus_12", 28f, 18f);
            p.Scorpion(32f, 18f);

            // Sertleşme: iki sütunla geniş kanyon; yere inecek yer yok
            p.Thermal(38f, 43f, 6f, 24f, 19f);
            p.Thermal(50f, 55f, 6f, 24f, 19f);
            p.CrystalArc(43.5f, 23f, 49.5f, 22f, 3);
            p.Platform(46.5f, 15f, "ada_3"); // sütundan düşene son şans
            p.Ground(60f, 72f, 19f);
            p.Checkpoint(62f, 19f);
            p.SahteCali(64f, 19f);
            p.Jackal(66f, 19f);
            p.Snake(70f, 19f);

            // Bükülme: sütun sadece yukarı çıkar, kuyunun ağzı karşı tepede
            p.Thermal(73f, 78f, 10f, 25f, 20f);
            p.Crystal(75.5f, 24f);
            p.Ground(80f, 88f, 22f);
            p.SahteCali(83f, 22f);
            p.Plant("kaktus_17", 82f, 22f);
        }

        // Derin Galeri (yer altı). Giriş: her yanı dikenli sarmaşık kuyu, rafların arasından süzülerek inilir; dibinde sarı lav,
        // tavandaki halkalı sarmaşıklara dille tutunup sallanarak mağaraya geçilir, arada tavandan diken kozaları düşer.
        // Sonra dövüş odası, ardından öğrenilen her şey birleşir: çürük köprü + düşen kaya + hareketli platform.
        // Çıkış: sıcak hava bacası.
        static void Maden_DerinGaleri(LevelPainter p)
        {
            const float floorA = 1f, roofA = 9f, floorB = 4f, roofB = 13f, shaftTop = 22f;
            const float lavaY = 2.6f, swingRoof = 10.6f, shelfA = 18.5f, shelfB = 12.5f, shelfC = 6.5f, shelfThick = 1.2f;

            p.CaveMouth(0f, 16f, shaftTop, 7f);
            p.CaveWall(16f, BacaL, roofB);
            p.CaveMouth(BacaL, BacaR, 20f, 6f);
            p.CaveWall(BacaR, LabirentR, SonZeminAlt); // labirentin bacaya açılan geçidinin arka duvarı
            p.RockMass(16f, 42f, swingRoof, 60f); // kuyunun sağ duvarı, altı halkaların asıldığı tavan
            p.RockEdge(16f, 40f, swingRoof, -1);
            p.RockMass(42f, 88f, roofA, 60f);
            p.RockMass(88f, BacaL, roofB, 60f);
            p.RockEdge(88f, roofB, roofA, 1);
            p.RockEdge(BacaL, 40f, roofB, 1); // kütlenin kenarı tavanda biter: galeride içinden geçilen sahte duvar olmasın

            // Dikenli kuyu: raflar sırayla soldan, sağdan, soldan ve her yanları kabarık dikenli sarmaşık. Hiçbir yere
            // basılmaz: kuyunun ağzından zıplayıp süzülerek rafların arasından kıvrılarak inilir, en altta halkaya yapışılır.
            // Raflar üst üste biner: dümdüz düşülerek geçilmez.
            p.Sign(-7.2f, shaftTop, "Dikenli sarmaşık öldürür: hiçbir yere basma!\nSüzülerek in, halkaya dille yapış (J basılı)");
            p.Checkpoint(-1.2f, shaftTop); // kuyunun ağzı: ölen buradan tekrar dener
            p.ArrowSign(-0.5f, shaftTop, "asagi"); // yol kuyunun içinden aşağı
            p.ThornWall(0f, lavaY - 1f, shaftTop - 0.4f, 1);
            p.ThornWall(16f, shelfB, shaftTop + 2f, -1);
            p.ThornShelf(0f, 9.5f, shelfA, shelfThick, -1);
            p.ThornShelf(8f, 16f, shelfB, shelfThick, 1);
            p.ThornShelf(0f, 5.5f, shelfC, shelfThick, -1);
            p.Crystal(12.5f, 21f);
            p.Crystal(8.5f, 15f);
            p.Crystal(4f, 9.6f);

            // Sarı lav ve halkalar: J basılı sallan, bırakıp bir sonrakine yapış. Kozalar düzenli aralıkla düşer,
            // biri hep düşmek üzere: ritmi görüp geç.
            p.YellowLava(0f, 40f, lavaY);
            p.VineRing(10f, shelfB - shelfThick); // sağ rafın ucunun altından sarkar
            p.VineRing(18f, swingRoof);
            p.VineRing(26f, swingRoof);
            p.VineRing(34f, swingRoof);
            p.ThornPod(22f, swingRoof, 3f, 0f, lavaY);
            p.ThornPod(30f, swingRoof, 3f, 1f, lavaY);
            p.ThornPod(37.5f, swingRoof, 3f, 2f, lavaY);
            p.CrystalArc(12f, 6.5f, 16f, 6.5f, 3);
            p.CrystalArc(28f, 6.5f, 32f, 6.5f, 3);

            // Mağara: lavdan çıkılan taban
            p.CaveFloor(40f, 44.5f, lavaY + 0.8f); // lavın kıyısı: halkadan inilen basamak
            p.CaveFloor(44.5f, 88f, floorA);
            p.Sign(46f, floorA, "Altın damarlı kaya:\nkazmayla (K) iki kez vur ya da dinamitle patlat");
            p.TreasureRock(48f, floorA);

            // Dövüş odası: kapılar iner, dördü de ölmeden açılmaz. Çıkıntılar kaçış yeri.
            p.Checkpoint(52f, floorA);
            p.Arena(56f, 86f, 62f, floorA, roofA);
            p.Ledge(64f, 70f, 4.2f);
            p.Ledge(73f, 79f, 4.2f);
            p.Crystal(67f, 5f);
            p.Crystal(76f, 5f);
            p.Scorpion(68f, floorA);
            p.Jackal(73f, floorA);
            p.Snake(79f, floorA);
            p.Armadillo(83f, floorA);
            p.Yarasa(71f, roofA, wakeHalfWidth: 15f); // kapılar inince odanın tavanından uyanır

            Maden_HalatVeLabirent(p, floorA, roofB);
        }

        // Derin Galeri'nin sonu (yerel x 86 .. ~205). Bölüm buradan AŞAĞI iner, tırmanış yok:
        //   HALAT HATTI: dövüş odasından birkaç adım sonra kuyunun ağzı; kenardan atlayan Gila'nın kuyruğu halata
        //     takılır. Dört uzun (~10 birim), hafif inen (~15°) halat; aralar geniş: halatın sonunda zıplayıp öbürüne
        //     yetişilir. 1) öne uzun atlayış, 2) biraz yukarıdaki halata (çift zıplama), 3) en uzun boşluk (zıpla + süzül).
        //     Halatlar havada asılı değil. Düşen kuyunun dibinde ölür, kuyunun ağzındaki checkpoint'ten tekrar dener.
        //   YÜRÜYÜŞ YOLU: son halat uzun bir yola bırakır; yolun sonunda ölü baca (içine girilir, sıcak hava yok).
        //     Bacada Ustabaşı'nın notu: okununca yolun ortasındaki gizli kapak toprağın altından belirir.
        //   KAPAK: dille halkasından çekilip kaldırılır; deliği de kapak kalkınca görünür. Altı labirent (yer altında,
        //     yatay, 3 kat): dışarıdan düz toprak, içinde yalnız Gila'nın etrafı aydınlık. Yol: kapaktan sola, A'nın
        //     sol ucundan B'ye, B'den C'ye düş; C'de sağa (solu çıkmaz), B'ye çık; B'de sağa (solu A'ya çıkan çıkmaz),
        //     C'ye düş, sağa, B'nin vana bölümüne çık: iki çarklı vana. Vana bölümünün solundan A'ya çık, sağa (solu
        //     çıkmaz), sağ uçtaki sütundan gizli geçide, geçitten sola bacaya. Kapaktan sağa giden yol çıkmaz.
        //     Vanalar açılınca baca gürler, geçidin bacaya açılan tıkacı buharla yıkılır. Çıkmazlarda yeşil lambalı boru.
        const float RopeX0 = 92.3f, RopeDx = 9.66f, RopeDy = 2.59f, Gap1 = 6.5f, Gap2 = 6f, Gap3 = 8f;
        const float YolL = RopeX0 + 4 * RopeDx + Gap1 + Gap2 + Gap3 + 0.4f; // son halatın bıraktığı yerden başlar
        const float BacaL = YolL + 25.5f, BacaR = YolL + 33.5f, Yol = -10.3f, SonZeminAlt = -7.8f, LabirentR = BacaR + 20f;
        // Labirentin altına ve sağına kaya (en alt koridordayken dünyanın altı/yanı boş görünmesin)
        const float DipKaya = GroundBottom - 12f, SagKaya = 12f;

        static void Maden_HalatVeLabirent(LevelPainter p, float floorA, float roof)
        {
            p.KillY = -30f; // labirent yer altında (en alt kat -21): düşüş sınırı aşağıda, kuyu kendi bölgesiyle öldürür
            p.InCave = true;

            // --- Kuyunun ağzı: dövüş odasından birkaç adım ---
            p.CaveFloor(86f, 92f, floorA);
            p.Checkpoint(89.2f, floorA);
            p.Sign(87.4f, floorA, "Kenardan atla: kuyruğun halata takılır.\nSpace zıplar, S bırakır.");
            p.Fener(87f, floorA);

            // --- Halatlar (kanca noktaları: halatın Gila'nın kuyruğundan geçtiği yer) ---
            float h = floorA + Zipline.HookHeight;
            var starts = new[]
            {
                new Vector2(RopeX0, h),
                new Vector2(RopeX0 + RopeDx + Gap1, h - RopeDy - 1f),                   // öne uzun atlayış, 1 aşağıda
                new Vector2(RopeX0 + 2 * RopeDx + Gap1 + Gap2, h - 2 * RopeDy - 0.5f),  // 0.5 YUKARIDA: çift zıplama
                new Vector2(RopeX0 + 3 * RopeDx + Gap1 + Gap2 + Gap3, h - 3 * RopeDy - 0.5f), // en uzun: zıpla + süzül
            };
            for (int i = 0; i < starts.Length; i++)
            {
                Vector2 s = starts[i];
                p.Zipline(s.x, s.y, s.x + RopeDx, s.y - RopeDy, anchorStart: i == 0, anchorEnd: i == starts.Length - 1);
                if (i + 1 < starts.Length)
                {
                    // Boşlukta zıplama yayını gösteren altınlar (gövde hizasında, yayın tepesi yukarıda)
                    Vector2 n = starts[i + 1];
                    Vector2 a = new Vector2(s.x + RopeDx + 1f, s.y - RopeDy + 0.4f), b = new Vector2(n.x - 0.8f, n.y - 0.2f);
                    for (int k = 0; k < 3; k++)
                    {
                        float t = (k + 1) / 4f;
                        p.Crystal(Mathf.Lerp(a.x, b.x, t), Mathf.Lerp(a.y, b.y, t) + Mathf.Sin(t * Mathf.PI) * 1.6f);
                    }
                }
            }
            // Kuyunun dibi sarı lav gölü: en alçak halatın da (sonu ~-9.9) ve yolun (Yol) altında, halatta kayan değmez;
            // düşen lava düşer. Lavın altındaki boşluk (öldürme bölgesi yedek) kuyunun karanlığıyla dolu.
            p.YellowLava(92f, YolL, -11.6f);
            p.FallZone(92f, YolL, -13f);
            p.Slab(86f, 92f, GroundBottom, GroundBottom - DipKaya, fringe: false, climbable: false);
            p.CaveFill(92f, YolL, -14f, floorA);      // kuyunun arka duvarı boş kalmasın
            foreach (float x in new[] { 104f, 121f, 138f })
            {
                p.Deco("halat_fener", x, roof - 0.75f, 6); // tavandan kısa zincirle sarkan fenerler
                p.Glow(x, roof - 0.5f, LampLight, 2.6f, 0.3f);
            }
            p.Hang("tavan_kristal", 96f, roof);
            p.Glow(96f, roof - 0.8f, VioletLight, 2f);
            p.Hang("tavan_kok", 113f, roof);
            p.Hang("tavan_sarmasik", 130f, roof);
            p.Hang("tavan_kok", 146f, roof);

            // --- Yürüyüş yolu ve ölü baca (u: yolun başından uzaklık) ---
            float U(float u) => YolL + u;
            p.Checkpoint(U(2f), Yol);
            p.Plant("kaktus_12", U(4.5f), Yol);
            p.Bug(U(5.5f), Yol + 1.3f);
            p.Fener(U(14f), Yol);
            p.Armadillo(U(19f), Yol);
            p.Deco("mgr_dikit_1", U(22.5f), Yol);
            p.RockMass(BacaL - 1f, BacaL, Yol + 3f, roof); // bacanın sol duvarı; dibinden yürüyerek girilir
            NotePickup note = p.Note(BacaL + 2.2f, Yol,
                "Baca soğudu, buhar kesildi;\n" +
                "vanalar yerin altında kaldı.\n" +
                "Geldiğin yolun ortasında\n" +
                "toprağa gömdüm kapağı.\n" +
                "Halkasından tut, yukarı çek.\n" +
                "Karanlıkta yolunu şaşırma:\n" +
                "yeşil yanan boru sağlamdır,\n" +
                "orada vakit kaybetme.\n" +
                "Kırmızı yanan çarkları çevir;\n" +
                "baca gürler, seni göğe taşır.\n\n" +
                "- Ustabaşı");
            GameObject thermal = p.Thermal(BacaL + 0.3f, BacaR - 0.3f, Yol, 24f, 16f);

            // Bacanın dibi: yukarı bakan boru ağızları (baca çalışınca buhar üfler), duvarda gösterge
            const float manifold = Yol + 0.9f;
            p.PipeAcross(BacaL + 0.6f, BacaR - 0.6f, manifold);
            var nozzles = new List<Transform>();
            float[] nx = { 1.2f, 2.6f, 4f, 5.4f, 6.8f }, nh = { 1.6f, 2.8f, 2f, 3.2f, 1.4f };
            for (int i = 0; i < nx.Length; i++)
            {
                p.PipeUp(BacaL + nx[i], manifold, manifold + nh[i]);
                var mouth = new GameObject($"BacaAgzi{i}").transform;
                mouth.position = new Vector3(p.OriginX + BacaL + nx[i], manifold + nh[i], 0f);
                nozzles.Add(mouth);
            }
            p.Deco("vana_gosterge", BacaL + 4f, Yol + 4.6f, 4);

            // --- Labirent: yolun altında oyulmuş kaya (yerel x = U(u), dünya y). Katlar: A üst, B orta, C alt ---
            const float aB = -13.8f, aT = -11.3f, bB = -17.3f, bT = -14.8f, cB = -21f, cT = -18.5f;
            Rect R(float u0, float u1, float y0, float y1) => new Rect(U(u0), y0, u1 - u0, y1 - y0);
            const float hatch0 = 8.5f, hatch1 = 10.5f;
            Rect[] maze =
            {
                R(1f, 19f, aB, aT),      // A1: kapaktan inilen kat (sol doğru, sağ çıkmaz)
                R(1f, 3f, bT, aB),       // A1 → B1 düşüş
                R(1f, 8f, bB, bT),       // B1
                R(6f, 8f, cT, bB),       // B1 → C1 düşüş
                R(1f, 30f, cB, cT),      // C1 (sol ucu çıkmaz)
                R(28f, 30f, cT, bB),     // C1 → B3 çıkış (çift zıplama)
                R(22f, 36f, bB, bT),     // B3
                R(22f, 24f, bT, aB),     // B3 → A2 çıkış (çıkmaz kol)
                R(22f, 31f, aB, aT),     // A2: çıkmaz, bacanın altında
                R(34f, 36f, cT, bB),     // B3 → C2 düşüş
                R(33f, 51f, cB, cT),     // C2
                R(49f, 51f, cT, bB),     // C2 → B4 çıkış
                R(39f, 51f, bB, bT),     // B4: vana bölümü
                R(39f, 41f, bT, aB),     // B4 → A3 çıkış
                R(34f, 51f, aB, aT),     // A3 (sol ucu çıkmaz)
                R(49f, 51f, aT, SonZeminAlt), // A3 → gizli geçit sütunu
                R(17f, 19f, bT, aB),     // A1 → B2 düşüş (çıkmaz)
                R(11f, 20f, bB, bT),     // B2: çıkmaz
            };
            Rect[] air =
            {
                R(0f, BacaR - YolL, Yol, SonZeminAlt),  // yürüyüş yolunun ve bacanın havası
                R(BacaR - YolL, 51f, Yol, SonZeminAlt), // bacaya açılan gizli geçit
                // Kapağın deliği oyulmaz: yol zemini tek parça kalır (TrapDoor delikte zemini yok sayar)
            };
            p.CarvedRock(new Rect(YolL, DipKaya, LabirentR + SagKaya - YolL, SonZeminAlt - DipKaya),
                maze.Concat(air).ToArray(), noClimbBelowX: YolL + 0.5f);
            // Labirentin sağındaki kaya Son Tırmanış'ın çürük tahtalarının altında: oradan düşen kayaya inmeden ölsün
            p.FallZone(LabirentR, LabirentR + SagKaya, 12f);
            p.TrapDoor(U(hatch0), U(hatch1), Yol, Yol - aT, note);
            // Geçidin bacaya açılan ağzı: düz kaya; vanalar açılınca buharla yıkılır (bacadan labirente kestirme yok)
            GameObject crack = p.Plug(BacaR, BacaR + 1f, Yol, SonZeminAlt);
            // Örtü: labirent, sütunun yol katmanından geçen kısmı ve geçit dışarıdan toprak görünür. Geçidin örtüsü
            // zemininin kenarını da örter (yarım kesilip boşluk gibi görünmesin). Koridorlar: Gila'nın içinde olmadığı
            // koridor, aydınlığın içine girse bile kaya görünür (ince duvarın öbür yanı sızmaz).
            // Bölgeler: kuyunun dibinden labirentin sağındaki kayaya kadar bütün yer altı (tek parça: içeride karanlık
            // kesintisiz, dışarıdan tek doku), sütunun yol katmanından geçen kısmı ve gizli geçit.
            p.MazeFog(new[]
            {
                new Rect(YolL, DipKaya, LabirentR + SagKaya - YolL, aT - DipKaya),
                R(49f, 51f, aT, Yol),
                // Geçit: yol zemininin altına kadar (zeminin alt yarısı aydınlık şerit gibi kalmasın)
                R(BacaR - YolL + 1f, LabirentR + SagKaya - YolL, aT, SonZeminAlt),
            }, 1.8f);

            // Çıkış okları: vanalar açılınca yanar (yeşil ışık), vana bölümünden gizli geçide ve bacaya
            var exitArrows = new List<GameObject>
            {
                p.ExitArrow(U(42f), bB, "sol_yukari"),  // vana bölümünün solundaki çıkışa
                p.ExitArrow(U(42.5f), aB, "sag"),       // üst katta sağa
                p.ExitArrow(U(47.6f), aB, "yukari"),    // sütundan yukarı
                p.ExitArrow(U(47f), Yol, "sol"),        // geçitte bacaya
            };

            // Çıkmazlar: tavandan inen sağlam boru, üstünde yeşil lamba; içlerinde biraz altın
            p.DeadEndPipe(U(11.6f), bB, bT);
            p.DeadEndPipe(U(30.4f), aB, aT);
            p.DeadEndPipe(U(1.6f), cB, cT);
            p.DeadEndPipe(U(34.6f), aB, aT);
            p.CrystalLine(U(13f), bB + 0.8f, 3, 1.5f);
            p.CrystalLine(U(26f), aB + 0.8f, 3, 1.5f);
            p.CrystalLine(U(3f), cB + 0.8f, 2, 1.5f);

            // Vana bölümü: iki çarklı vana dikey borularda, tavana bağlanır
            SteamValve v1 = p.HelmValve(U(43f), bB + 0.8f, 1);
            SteamValve v2 = p.HelmValve(U(46.5f), bB + 0.8f, 1);
            p.PipeUp(U(43f), bB + 1.58f, bT);
            p.PipeUp(U(46.5f), bB + 1.58f, bT);
            p.PipeAcross(U(43f), U(50f), bT - 0.5f);
            p.CrystalLine(U(44.2f), bB + 2f, 2, 1.2f);

            // Buhar hattı: iki vana açılınca baca çalışır, ağızlar üfler, tıkaç yıkılır
            var line = new GameObject("BuharHatti").transform;
            line.position = new Vector3(p.OriginX + (BacaL + BacaR) / 2f, Yol + 0.4f, 0f);
            var steam = line.gameObject.AddComponent<SteamLine>();
            steam.Configure(new[] { v1, v2 }, new[] { thermal }.Concat(exitArrows.Where(a => a != null)).ToArray(), new[] { crack }, line,
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/kapi_zincir.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/tambur_tik.wav"));
            steam.SetNozzles(nozzles.ToArray());
            foreach (Transform m in nozzles)
                m.SetParent(line, true);
            p.InCave = false;
        }

        // Son Tırmanış (yüzey). Yeni fikir yok: tahta, platform, rüzgâr art arda, sonunda en kalabalık grup.
        static void Maden_SonTirmanis(LevelPainter p)
        {
            // Altında Derin Galeri'nin labirenti oyulu. Sol yüzü ölü bacanın sağ duvarı: tırmanılmaz (bacadan
            // vanalar açılmadan yüzeye çıkılmasın).
            p.Ground(0f, 20f, 20f, climbable: false, bottom: SonZeminAlt);
            p.Checkpoint(2.5f, 20f);
            p.Plant("kaktus_25", 6f, 20f);
            p.Snake(10f, 20f);
            p.SahteCali(13f, 20f);
            p.Jackal(16f, 20f);
            p.Fare(18.5f, 20f);

            p.Crumble(21.33f, 20f, "tahta_ray");
            p.Crumble(24f, 20f, "tahta_ray");
            p.Crumble(26.67f, 20f, "tahta_ray");
            p.Mover(31f, 20f, "tahta_zincir", new Vector2(8f, 0f), 2.5f);
            p.Crystal(35f, 21.5f);
            p.Thermal(42f, 47f, 12f, 27f, 22f);
            p.Crystal(44.5f, 25f);

            p.Ground(49f, 58f, 22f);
            p.Bug(51f, 23.3f);
            p.Scorpion(55f, 22f);
            p.Platform(60.5f, 23f, "ada_1");
            p.Crystal(60.5f, 23.8f);

            p.Ground(63f, 82f, 24f);
            p.SahteCali(65f, 24f);
            p.Snake(67f, 24f);
            p.Fare(75.5f, 24f);
            p.Table(70f, 24f, "tahta_korkuluk");
            p.Crystal(70f, 26.2f);
            p.Jackal(73f, 24f);
            p.Plant("kaktus_28", 75.5f, 24f);
            p.Jackal(77f, 24f);
            p.Goal(80f, 24f);
            p.Boundary(82f);
        }

        // Level 3: Ayaz Gecesi. Gila soğukkanlı: gece üşür, yavaşlar; ateşten ateşe ilerler.
        // Her bölümün kendi fikri var: ısı, dille sallanma, gayzer ve yükselen çamur, fırtınadan kaçış, şafak.
        // Bard'ın üç dövüş alanı BardRoom kadar genişletildi: sonraki bölümler o kadar sağa kaydı.
        const float BardRoom = 8f;
        const float TelgrafX = 100f, KaplicaX = 205f + 2f * BardRoom, CepheX = 330f + 3f * BardRoom, SafakX = 455f + 3f * BardRoom;

        static void Level_3(LevelPainter p)
        {
            p.Spawn = new Vector2(0f, 0f);
            p.Night = true;
            p.DawnStartX = SafakX + 2f;
            p.DawnEndX = SafakX + 40f;
            p.Boundary(-9f);
            // Sıcak su kaynakları: lav ve su cepleri, balçık, sızıntılar.
            p.Veins = new[] { "lav", "su_cebi", "balcik", "sizinti", "kristal", "kok_ag", "kaya_iri", "kirik", "fosil" };
            p.LedgeStyles = new[] { "plat_tas", "plat_cakil", "plat_kok" }; // mağarada taş ve kök: sarmaşıklı platform yok

            Ayaz_Kamp(p);
            p.OriginX = TelgrafX;
            Ayaz_TelgrafKanyonu(p);
            p.OriginX = KaplicaX;
            Ayaz_Kaplica(p);
            p.OriginX = CepheX;
            Ayaz_SogukCephe(p);
            p.OriginX = SafakX;
            Ayaz_Safak(p);

            // Botun durup bekleyeceği ya da sırayla tırmanacağı yerler; dünya koordinatı.
            p.OriginX = 0f;
            p.Route(288f, 3f, 296f, 8.5f, 302f, 8.5f, 311f, 13.5f, 314f, 13.5f, 321f, 8f, 332f, 6f, 333f, 9.5f, 343f, 13f, 333f, 16.5f, 343f, 20f, 351f, 24f);
            p.ShotPoints.AddRange(new[]
            {
                new Vector2(5f, 3f), new Vector2(40f, 5f), new Vector2(56f, 5f), new Vector2(112f, 7f), new Vector2(135f, 8f),
                new Vector2(160f, 8f), new Vector2(198f, 12f), new Vector2(220f, 11f), new Vector2(236f, 12f), new Vector2(254f, 8f), new Vector2(270f, 7f), new Vector2(285f, 8f), new Vector2(291f, 15f), new Vector2(358f, 26f), new Vector2(280f, 8f), new Vector2(309f, 12f),
                new Vector2(339f, 13f), new Vector2(369f, 26f), new Vector2(419f, 22f), new Vector2(474f, 18f), new Vector2(504f, 18f), new Vector2(524f, 21f),
            });
        }

        // Ayaz Kampı (yüzey). Fikir: vücut ısısı. Ateşler arası mesafe giderek açılır, sonda kor arabası.
        static void Ayaz_Kamp(LevelPainter p)
        {
            // Tanıtım: ateşin başında başla, soğuğu tabela anlatır
            p.Ground(-8f, 16f, 0f);
            p.Camp(-2f, 0f); // çadır ve önündeki ateş: başlangıçta ısınılan yer
            p.Sign(7f, 0f, "Güneş battı, çöl buz kesti.\nÜşüdükçe yavaşlarsın, ateşte ısın"); // doğar doğmaz açılmasın
            p.CrystalLine(7f, 0.8f, 3, 1.2f);
            p.Plant("kaktus_07", 12f, 0f);

            p.Ground(16f, 30f, 1f);
            p.Scorpion(22f, 1f);
            p.Sign(26f, 1f, "Zümrüt böceği dille yakala (J):\nısıtır ve can verir");
            p.Firefly(28.5f, 2.4f);

            p.Ground(30f, 48f, 2f);
            p.Checkpoint(32f, 2f);
            p.Altar(35f, 2f, 3.6f); // checkpoint'in yanında uzaktan görünen sunak
            p.Deco("yuz_kazma", 39f, 2f);
            p.WeaponCache(40.5f, 2f, "Kazma"); // madencinin bıraktığı kazma: ileride diken mutantının dikenlerini kırar
            p.Snake(44f, 2f);
            p.Crystal(41f, 3f);

            // Sertleşme: uzun boşluk, tek ısı kaynağı üstünde binilen araba
            p.BrazierCart(51f, 2f, new Vector2(8f, 0f), 2.2f);
            p.CrystalArc(52f, 4f, 59f, 4f, 3);

            p.Ground(62f, 80f, 4f);
            p.Deco("yuz_araba", 66f, 4f);
            p.SahteCali(69f, 4f);
            p.Diken(75f, 4f); // arabadan inen Gila'ya yaylım: salvoların arasında zıpla, kelleşince vur
            p.Firefly(76f, 5.6f);

            // Bükülme: üstte ısınıp alta dalan iki yol; ateş sadece üst yolda
            p.Ground(84f, 100f, 3f);
            p.Checkpoint(86f, 3f);
            p.Altar(89f, 3f);
            p.Fare(93f, 3f);
            p.Pole(97f, 3f, 7.2f);
            p.Sign(94.5f, 3f, "Eski telgraf hattı. Fenere dille yapış:\nJ basılı sallan, bırakınca uç");
        }

        // Telgraf Kanyonu (yüzey). Fikir: dille sallanma. Tek fener, zincir, hareketli, sonra yukarı doğru.
        static void Ayaz_TelgrafKanyonu(LevelPainter p)
        {
            const float wireTop = 10f;

            // Tanıtım: tek fener, kısa boşluk; süzülerek de geçilir, korkmadan denensin
            p.Wire(-3f, wireTop, 19f, wireTop);
            p.Hook(8f, 7.5f);
            p.CrystalArc(4f, 6f, 12f, 6f, 3);
            p.Ground(16f, 26f, 3f);
            p.Pole(19f, 3f, 7f);
            p.Scorpion(23f, 3f);

            // Zincir: artık süzülüş yetmez, iki fener arka arkaya
            p.Pole(25f, 3f, 7f);
            p.Wire(25f, wireTop, 56f, wireTop);
            // Sallanırken böcek yakalanmaz (dil fenerde): ödül, sallanma yaylarındaki ve aradaki uçuştaki altınlar.
            p.Hook(33f, 7.5f);
            p.Hook(42f, 7.5f);
            SwingCoins(p, 33f, 7.5f);
            p.Crystal(37.5f, 6.2f);
            SwingCoins(p, 42f, 7.5f);
            // Bard'ın alanı: geniş zemin ve üstünde raf. Dalışlardan ve dinamitten kaçacak yer, iki kat.
            p.Ground(50f, 62f + BardRoom, 3f);
            p.Checkpoint(52f, 3f);
            p.Pole(56f, 3f, 7f);
            p.Snake(56.5f, 3f); // önde yılan ateş eder, arkasında Bard yarasalarını salar
            p.Ledge(58f, 64f, 6f);
            p.Bard(66f, 3f); // zincirden inen Gila'yı karşılar; köşeye sıkışınca gitarı savurur

            // Hareketli: hat üstünde makaralı fener
            p.OriginX += BardRoom; // alan genişledi: bölümün kalanı o kadar sağda
            p.Pole(61f, 3f, 8f);
            p.Wire(61f, 11f, 86f, 11f);
            p.MovingHook(66f, 8f, 10f, 11f, 3f);
            p.CrystalArc(67f, 6f, 76f, 6f, 3);
            p.Ground(83f, 90f, 5f);
            p.Pole(86f, 5f, 6f);
            p.Plant("kaktus_12", 88f, 5f);

            // Bükülme: yukarı doğru iki fener, karşı kayada yılan
            p.Pole(89f, 5f, 9f);
            p.Wire(89f, 14f, 118f, 15f);
            p.Hook(95f, 11f);
            p.Hook(104f, 12.5f);
            SwingCoins(p, 95f, 11f);
            p.Crystal(99.5f, 10f);
            SwingCoins(p, 104f, 12.5f);
            p.Ground(112f, 129f + BardRoom, 9f); // Bard'ın alanı: geniş, üstünde raf
            p.Checkpoint(113.5f, 9f);
            p.Altar(116f, 9f);
            p.Pole(118f, 9f, 6f);
            p.Armadillo(121f, 9f);
            p.Ledge(123f, 129f, 12f);
            p.Bard(133f, 9f); // zırhlının arkasında çalar: top yuvarlanırken tepeden yarasalar iner
        }

        // Fenerin altındaki sallanma yayına üç altın: dibinde ve iki yanında. Dil ipi 3.6 birim (TongueAttack.hookRopeLength),
        // Gila'nın gövdesi yayın biraz içinden geçer.
        static void SwingCoins(LevelPainter p, float hookX, float hookY)
        {
            const float radius = 3.4f;
            foreach (float degrees in new[] { -35f, 0f, 35f })
            {
                float a = degrees * Mathf.Deg2Rad;
                p.Crystal(hookX + Mathf.Sin(a) * radius, hookY - Mathf.Cos(a) * radius);
            }
        }

        // Kaplıca (yer altı). Giriş: sıcak yamaçtan yürüyerek. Fikir: gayzer; çıkış: yükselen çamurda baca tırmanışı.
        // Sıcakta Gila hızlanır: soğuk yüzeyin tam tersi.
        static void Ayaz_Kaplica(LevelPainter p)
        {
            const float roofA = 15f, roofB = 23f, roofShaft = 30f, doorY = 24f;

            // Kaya kütlesi: tünel, sonra yükselen tavan
            p.CaveWall(27.5f, 121f + BardRoom, 40f); // iki ağızda da içeriden başlar: karanlık ağza doğru yumuşakça açılır (DoorFade)
            p.RockMass(24f, 44f, 15f, 60f);
            p.MountainFace(24f, 60f, 15f, -1); // dağın pürüzlü yüzü tünelin üstünde biter: kapının önüne şerit inmesin
            p.DoorFade(24f, -1, 4f, 9f, 15f);
            // Giriş odası (Bard'ın alanı) BardRoom kadar uzun: sonrası o kadar sağda.
            p.RockMass(44f, 62f + BardRoom, roofA, 60f);
            p.RockMass(62f + BardRoom, 100f + BardRoom, roofB, 60f);
            p.RockEdge(62f + BardRoom, roofB, roofA, 1); // alçak tavanın ucu odaya bakar: odaya sarkan ince sütun gibi durmasın
            p.RockMass(100f + BardRoom, 125f + BardRoom, roofShaft, 60f);
            p.RockEdge(100f + BardRoom, roofShaft, roofB, 1);

            p.HotZone(26f, 125f + BardRoom, -5f, 40f);
            Dekor_Kaplica(p);

            KaplicaLavGolu(p, lavaY: 1.5f, roofA);

            // Tanıtım: taş üstünde gayzer. Bekle, fışkırınca havalan.
            p.OriginX += BardRoom; // giriş odası uzadı: bölümün kalanı o kadar sağda
            p.Sign(59.6f, 3f, "Gayzer kabarınca üstüne gel,\nseni yukarı fırlatır");
            p.Geyser(62.5f, 3f, 8f, 3.6f, 0f); // taş sağa alındı: kancadan sallanıp atlamaya yer kalsın
            p.BoilingPool(64f, 100f, 1.5f);
            p.Ledge(64f, 72f, 8.5f, register: true);
            p.CrystalLine(66f, 9.4f, 3, 2f);
            p.Scorpion(70f, 8.5f);

            // Sertleşme: kaya kaya gayzerler, tek sıra
            p.Slab(72f, 76f, 8.5f, 1.2f);
            p.Geyser(75f, 8.5f, 8.5f, 3.6f, 0.35f);
            p.Ledge(78f, 86f, 13.5f, register: true);
            p.Snake(84f, 13.5f);
            p.ArrowSign(85.4f, 13.5f, "sag_yukari"); // gayzer yukarı fırlatır
            p.Crystal(80f, 14.3f);

            // Bükülme: iki gayzer sırayla; ilki ikinciye atar
            p.Slab(86f, 89f, 13.5f, 1.2f);
            p.Geyser(87.5f, 13.5f, 6f, 3.2f, 0.6f);
            p.Ledge(92f, 100f, 8f, register: true); // alçakta: baca dibinden girilir, üstten atlanamaz
            p.Checkpoint(94f, 8f);
            p.Bug(97f, 9.4f);
            // Bacaya girmeden önce oku: içeride çamur hemen yükselir, okumaya vakit kalmıyordu
            p.Sign(95.5f, 8f, "Bu çatlak kaynıyor.\nHızlı tırman!");
            p.ArrowSign(98.7f, 8f, "sag"); // duvarın altından bacaya
            // Gayzerden fırlayan oyuncuya: sütunun yüzünde aşağı ok, alçaktaki rafa in (baca alttan girilir)
            p.WallArrow(99f, 17f, -1);

            // Baca: dibi kapalı oda, çamur yükselir. Raflar sağa sola, ortadaki sütuna da tırmanılır.
            p.CaveFloor(100f, 118f, 6f);
            p.Slab(99f, 100f, 26f, 15f, fringe: false); // yan duvarlar tırmanılır: çamurdan kaçışın ikinci yolu
            p.RockEdge(100f, 26f, 11f, 1);
            p.Slab(117.5f, 118f, doorY, doorY - 6.5f, fringe: false);
            // Raflar lav gölünün bazalt kayaları: iç kenarları eski raflarla aynı yerde, aradaki atlayış değişmedi
            p.Basalt(105.25f, 9.5f, "lav_bazalt_uzun");
            p.Basalt(112.75f, 13f, "lav_bazalt_uzun");
            p.Basalt(105.25f, 16.5f, "lav_bazalt_uzun");
            p.Basalt(112.75f, 20f, "lav_bazalt_uzun");
            p.Crystal(105.25f, 10.3f);
            p.Crystal(112.75f, 13.8f);
            p.Crystal(105.25f, 17.3f);
            p.Crystal(112.75f, 20.8f);
            p.Mud(100f, 118f, 3f, doorY - 1f, 7.5f, 2.4f); // tabanın 3 birim altından, hızlı: arkana bakmadan tırman

            // Kapının altındaki kaya tam kapı zemininde biter: tek yönlü rafla arasında basamak kalmasın.
            // Yarım birim aşağıda bitince köşeden zıplayan Gila rafla kayanın arasına sıkışıp kayanın içine itiliyordu.
            p.RockMass(118f, 125f, GroundBottom, doorY);
            p.RockMass(118f, 125f, doorY + 4f, roofShaft);
            p.RockEdge(118f, doorY, 6f, -1);
            // Kapının altı dışarıdaki zeminle aynı hizada sürer: arada dikey kaya yüzü olmaz. Üstündeki dağın yüzü pürüzlü.
            p.MountainFace(125f, 60f, doorY + 4f, 1);
            p.DoorFade(125f, 1, 4.5f, doorY - 0.5f, doorY + 4f);
            // Bacanın tepesi iki bazalt kaya; kapı zemini (rafın kayaya değen kısmı) eskisi gibi tek parça, kayayla bitişik.
            p.Basalt(108.75f, doorY, "lav_bazalt_uzun");
            p.Basalt(115.25f, doorY, "lav_bazalt_uzun");
            p.Ledge(117f, 126f, doorY, register: true);
        }

        // Kaplıcanın giriş odası: Lav Gölü. Fikir: "durursan yanarsın". Zemin yok; tünelden çıkan Gila kaynayan gölün
        // üstünden üç perdede geçer, her perde bir öncekinin öğrettiğini sıkıştırır:
        //   1) Çürük köprü (üst kat, y=9): basınca çöken taşlar, tepede dinamitli yarasa. Durmak yok.
        //   2) Kor taşları (alçak tavanın altı): tavandaki sarkıtlar altına gelince düşer, ucu lava saplanıp birkaç saniye
        //      basılacak taş olur. Isındıkça kızarır, sonra erir. Yol sarkıtları düşürerek kurulur; altında beklenirse başa düşer.
        //   3) Fener kancası: son taştan dille sallanıp gayzerin taşına. Gayzer tepeye, saklı rafa da fırlatır.
        // Odanın sınırları eski Bard odasıyla aynı (x 24..62+BardRoom): sonrasındaki gayzer bölümü yerinden kıpırdamaz.
        static void KaplicaLavGolu(LevelPainter p, float lavaY, float roof)
        {
            const float bridgeY = 9f, lowRoof = 10.5f, floaterTime = 3.6f, floaterReach = 2.9f;
            float blockStart = 66f, blockEnd = 64f + BardRoom; // kancanın önünde sallanıp atlamaya genişlik: taş odanın sağ ucunda

            // Tünelin ağzı: son kuru taş, checkpoint ve uyarı
            p.CaveFloor(24f, 29f, bridgeY);
            p.Checkpoint(25f, bridgeY);
            p.Sign(27.4f, bridgeY, "Göl kaynıyor, taşlar çürük.\nDurursan yanarsın!");
            p.BoilingPool(29f, blockStart, lavaY);
            for (float x = 33f; x < blockStart; x += 7f)
                p.Glow(x, lavaY + 1.2f, OrangeLight, 4.5f, 0.2f); // gölün ışığı kayaları alttan boyar

            // 1) Çürük köprü: bazalt kaya, iki çatlak kor taşı (basınca çöker), bazalt kaya. Kaya görselleri Gemini'den
            // (tools/gemini_lav_platform_isle.py): sağlam olanlar koyu bazalt, çökenlerin her yanı kor çatlağı.
            // Tepedeki yarasa dinamit atar: çöken taşta beklenmez.
            p.Basalt(32.5f, bridgeY, "lav_bazalt_orta");
            p.Crumble(36f, bridgeY, "lav_kirik_1");
            p.Crumble(38.6f, bridgeY, "lav_kirik_2");
            p.CrystalArc(34.8f, bridgeY + 1.6f, 40f, bridgeY + 1.6f, 3);
            p.Yarasa(38f, roof);
            p.Basalt(43.25f, bridgeY, "lav_bazalt_uzun");
            p.FallingRock(43.6f, roof); // dinlenilen taşta bile tepe oynar: sarkıtın titremesi burada zararsızca öğrenilir

            // Basamak: alçak tavanın ağzına iniş. Kor taşlarının ilki buradan düşürülür.
            p.Basalt(47f, 6f, "lav_bazalt_kisa");
            p.Firefly(46.6f, 7.4f);

            // 2) Alçak tavan: kayadan sarkan blok, altında kor taşları
            p.RockMass(48.6f, 61f, lowRoof, roof);
            p.RockEdge(48.6f, roof, lowRoof, -1);
            p.RockEdge(61f, roof, lowRoof, 1);
            foreach (float x in new[] { 50.5f, 53.3f, 56.1f })
                p.Floater(x, lowRoof, lavaY, floaterTime, floaterReach);
            p.Crystal(53.3f, 5.2f);
            p.Crystal(56.1f, 5.2f);

            // 3) Fener kancası: son taştan sallanıp gayzerin taşına (çift zıplayan süzülerek de varır, kanca hızlı yol)
            p.Hook(59.3f, 8.7f, lowRoof);

            // Gayzerin taşı: odanın tek kuru zemini
            p.CaveFloor(blockStart, blockEnd, 3f);
            p.Checkpoint(66.7f, 3f);
            // Gayzerin fırlattığı yerden sola süzülen bulur: tavanın altında saklı raf
            p.Basalt(66.3f, 12.3f, "lav_bazalt_uzun");
            p.Chest(66f, 12.3f, 6);
        }

        // Sıcak ışıklar, kaynak çevresi mantar ve maden kalıntısı: dışarının mavisinden sonra içerisi turuncu olsun.
        static void Dekor_Kaplica(LevelPainter p)
        {
            // Giriş odasından (x < 60) sonrası BardRoom kadar sağda: oda Bard için uzatıldı.
            const float r = BardRoom;
            foreach (var (x, y, radius) in new[] { (32f, 12f, 11f), (50f, 9f, 14f), (62f, 9f, 13f), (66f + r, 14f, 15f), (82f + r, 17f, 15f), (95f + r, 16f, 13f), (109f + r, 11f, 15f), (109f + r, 23f, 15f) })
                p.SpringGlow(x, y, radius, 1.9f);

            p.InCave = true;
            p.Hang("tavan_kok", 25.5f, 15f);
            p.Hang("tavan_sarkit_1", 28f, 15f);
            // Lav gölü: zemin yok, dekor taşların ve kıyının üstünde
            p.Deco("mgr_cevher_turuncu", 32.9f, 9f);
            p.Deco("mgr_varil", 103f + r, 6f);
            p.Deco("mgr_cevher_mavi", 113.5f + r, 6f);
            p.Hang("tavan_sarkit_3", 35f, 15f);
            p.Hang("tavan_kok", 40.5f, 15f);
            p.Hang("tavan_sarkit_2", 61.9f, 15f);
            p.Hang("tavan_kristal", 68f + r, 23f);
            p.Hang("tavan_sarkit_3", 74f + r, 23f);
            p.Hang("tavan_sarkit_2", 83f + r, 23f);
            p.Hang("tavan_damla", 91f + r, 23f);
            p.Hang("tavan_zincir", 96f + r, 23f);
            p.Hang("tavan_sarkit_2", 104f + r, 30f);
            p.Hang("tavan_kok", 113f + r, 30f);
            p.Drip(83f + r, 23f, 14f);
            p.InCave = false;
        }

        // Soğuk Cephe (yüzey). Fikir: arkadan gelen fırtına. Durmadan koşulur; öğrenilen her şey hızlı hızlı gelir.
        static void Ayaz_SogukCephe(LevelPainter p)
        {
            p.Ground(0f, 22f, 24f);
            p.Checkpoint(2.5f, 24f);
            p.Altar(5.5f, 24f, 3.6f);
            p.Sign(9f, 24f, "Ufukta ayaz fırtınası!\nDurma, büyük ateşe koş");
            p.Storm(-14f, 12f, 122f, 5.7f); // koşu hızından biraz hızlı: durmak da duraksamak da yakalanmak demek

            p.Ground(26f, 40f, 22f);
            p.Scorpion(33f, 22f);
            p.Crystal(30f, 23f);

            p.Crumble(41.33f, 22f, "tahta_ray");
            p.Crumble(44f, 22f, "tahta_ray");
            p.Crumble(46.67f, 22f, "tahta_ray");
            p.Ground(49f, 60f, 20f);
            p.Checkpoint(50.5f, 20f);
            p.Altar(53f, 20f);
            p.Jackal(57f, 20f);

            p.Pole(59f, 20f, 7f);
            p.Wire(59f, 27f, 78f, 25f);
            p.Hook(68f, 23.5f);
            p.CrystalArc(64f, 22f, 72f, 21f, 3);
            p.Ground(76f, 90f, 18f);
            p.Pole(78f, 18f, 7f);
            p.Yarasa(76.5f, 25.2f); // fırtına kovalarken telden dinamit: durmak yok
            p.Firefly(84f, 19.6f);
            p.SahteCali(86f, 18f);

            p.Thermal(90f, 96f, 10f, 26f, 22f);
            p.Crystal(93f, 23f);
            p.Ground(97f, 111f, 22f);
            p.Checkpoint(98.5f, 22f);
            p.Snake(104f, 22f);
            p.Fare(108f, 22f);

            // Son atlayış: aşağıda büyük ateş
            p.Ground(116f, 148f, 16f);
            p.Fire(124f, 16f, 5f);
            p.Fire(127f, 16f, 5f);
            p.Deco("yuz_kaya_1", 120f, 16f);
            p.Deco("yuz_cadir", 131f, 16f);
            p.Checkpoint(135f, 16f);
        }

        // Şafak (yüzey). Fikir: gece biter, ayaz kalkar. Son grup gün ışığında, bitiş tepede.
        static void Ayaz_Safak(LevelPainter p)
        {
            p.Scorpion(22f, 16f);
            p.Plant("kaktus_25", 18f, 16f);
            p.Ground(23f, 42f, 18f);
            p.Checkpoint(24.5f, 18f);
            p.SahteCali(28f, 18f);
            p.Snake(32f, 18f);
            p.Armadillo(38.5f, 18f);
            p.Ground(42f, 56f, 20f);
            p.TreasureRock(44.5f, 20f); // üst basamakta: armadillonun ve yılanın yolunu kesmesin, sana ulaşabilsinler
            p.Fare(51f, 20f); // bayrağın önünde: kenardan uzak, köşe kuralına takılmasın
            p.Deco("yuz_degirmen", 48f, 20f);
            p.Goal(53f, 20f);
            p.Boundary(56f);
        }


        // Dekorlar yalnızca görsel: oynanışa dokunmaz, bölümlerin hikâyesini anlatır.
        static readonly Color LampLight = new Color(1f, 0.72f, 0.36f, 0.4f);
        static readonly Color MushroomLight = new Color(1f, 0.9f, 0.5f, 0.32f);
        static readonly Color BlueLight = new Color(0.45f, 0.85f, 1f, 0.34f);
        static readonly Color OrangeLight = new Color(1f, 0.6f, 0.2f, 0.34f);
        static readonly Color VioletLight = new Color(0.65f, 0.5f, 1f, 0.3f);

        // Kanyonun kenarındaki son yerleşim: kurumuş ağaçlar, bozulmuş araba, kuyuyu gösteren tabela.
        static void Dekor_KanyonAgzi(LevelPainter p)
        {
            p.Deco("yuz_tabela_aranan", -1.5f, 0f);
            p.Deco("yuz_cali", 10f, 0f);
            p.Deco("yuz_kaya_1", 26f, 2f);
            p.Deco("yuz_agac_1", 38f, 2f);
            p.Deco("yuz_agac_2", 54.5f, 10f);
            p.Deco("yuz_direk", 60.5f, 10f);
            p.Deco("yuz_araba", 81.5f, 12f);
            p.Fence(88.5f, 91.5f, 12f); // kuyu ağzı açık kalsın: tabela, ok ve çalı faresi sıkışmasın
        }

        // Terk edilmiş işletme: kırık kütükler, kazma kürek yığını, patlayıcı deposu, asansör makinesi. Gizli odada kaybolmuş bir madenci.
        static void Dekor_MadenSafti(LevelPainter p)
        {
            const float a = 1f, b = 4f, roofA = 9.5f, roofB = 11f, roofC = 22f, s = 16f, t = s + GaleriUzama;

            p.InCave = true;
            p.Deco("yuz_kutuk", 4.5f, a);
            // Zikzak baca ve koridorlar
            p.Hang("tavan_kok", 14f, 23f);
            p.Hang("tavan_sarmasik", 22f, 23f);
            // İniş bacasının dibi: fener çentiği ve sarmaşığı aydınlatır
            p.Fener(22.6f, a);
            p.Deco("yuz_kaya_2", 28f, a);
            // Bacanın gizli odası (sahte kayanın arkasında)
            p.Deco("yuz_cuval", 26.8f, 4.5f);
            p.Deco("yuz_kurukafa", 28f, 4.5f);
            p.Glow(28.3f, 6f, LampLight, 2.6f, 0.2f);

            p.Hang("tavan_sarkit_2", 24.5f + s, roofA);
            p.Fener(24f + s - 0.5f, a); // iniş bacasının dibinden sonra
            p.Hang("tavan_damla", 27f + s, roofA);
            p.Drip(26.7f + s, roofA - 0.6f, a);
            p.Deco("mgr_su", 27f + s, a);
            // Göçük galerisi (44..78): tavan 11.5, ortası iskele kayası; süs sarkıtı yok, düşenlerle karışmasın

            p.Deco("yuz_kazma", 39.5f + s, a);
            // Göçük galerisi: yol ayrımında fener, alt tünelde maden kalıntısı, dinamit deposunda vagon ve sandıklar
            p.Fener(44.6f, a);
            p.Deco("yuz_kaya_2", 70.5f, a);
            p.Deco("mgr_vagon", 91f, a);
            p.Deco("mgr_tnt", 94.6f, a);
            p.Deco("yuz_sandik_varil", 102f, a);
            p.Glow(92f, a + 1.5f, LampLight, 3.5f, 0.15f);
            p.Deco("mgr_mantar", 112f, a);
            p.Glow(112f, a + 0.5f, MushroomLight, 2.5f);

            p.Hang("tavan_sarmasik", 64.5f + t, roofB);
            p.Deco("mgr_cevher_mavi", 67f + t, b);
            p.Glow(67f + t, b + 0.5f, BlueLight, 2.5f);
            p.Deco("yuz_cuval", 71.5f + t, b);
            p.Fener(76f + t, b);

            // Gizli oda
            p.Deco("mgr_iskelet", 69f + t, 11.5f);
            p.Deco("yuz_kurukafa", 71.6f + t, 11.5f); // sandığın yeri açılsın diye iskeletin yanına alındı
            p.Glow(71f + t, 13f, LampLight, 3f, 0.2f);

            p.Deco("mgr_cark", 90.5f + t, b);
            p.Deco("yuz_sandik_varil", 83f + t, b);
            p.Hang("tavan_zincir", 88f + t, roofC);
            p.Hang("tavan_ag", 82f + t, roofC);
            p.Fener(98f + t, b);
            p.InCave = false;
        }

        // Yeryüzünde madencilerin kampı ve kuyunun ağzındaki iskele.
        static void Dekor_RuzgarGecidi(LevelPainter p)
        {
            p.Deco("yuz_kamp", 9f, 15f);
            p.Deco("yuz_top_b", 13.5f, 15f);
            p.Deco("yuz_kurukafa", 30f, 18f);
            p.Deco("yuz_agac_2", 34.5f, 18f);
            p.Deco("yuz_sandik_varil", 65f, 19f);
            p.Deco("yuz_cuval", 70f, 19f);
            p.Deco("yuz_kova_direk", 84.8f, 22f);
        }

        // Daha derin ve daha doğal: kökler, kristaller, mantarlar. Girişte dikenli kuyu ve lav, sonda buhar borularının geldiği baca.
        static void Dekor_DerinGaleri(LevelPainter p)
        {
            const float a = 1f, b = 4f, roofA = 9f, roofB = 13f, swingRoof = 10.6f;

            p.InCave = true;
            // Kuyu ve lav gölü: dikensiz sarmaşıklar süs, dikenliler (öldürenler) bölümün kendisinde
            p.Hang("tavan_sarmasik", 25.5f, swingRoof);
            p.Hang("tavan_kok", 33.5f, swingRoof);
            p.Hang("tavan_sarmasik", 39f, swingRoof);

            p.Hang("tavan_sarkit_2", 45f, roofA);
            p.Deco("yuz_mezar", 48.5f, a);
            p.Deco("yuz_kurukafa", 45f, a);

            // Dövüş odası
            p.Deco("mgr_dikit_2", 59.5f, a);
            p.Deco("yuz_sandik_varil", 70.5f, a);
            p.Hang("tavan_zincir", 71f, roofA);
            p.Hang("tavan_sarkit_2", 61f, roofA);
            p.Deco("mgr_tnt", 81f, a);
            p.Fener(76.5f, a);
            p.Hang("tavan_sarkit_3", 79f, roofA);

            // Kuyunun ağzından sonrası (halatlar, yol, baca, labirent) kendi dekoruyla Maden_HalatVeLabirent'te
            p.InCave = false;
        }

        // Finale doğru: yel değirmeni, kaya, son kamp. Bitişin yanında aranıyor ilanı.
        static void Dekor_SonTirmanis(LevelPainter p)
        {
            p.Deco("yuz_degirmen", 13f, 20f);
            p.Deco("yuz_kaya_2", 3.8f, 20f);
            p.Deco("yuz_cali", 53f, 22f);
            p.Deco("yuz_kaya_1", 65.5f, 24f);
            p.Deco("yuz_aranan_kavanoz", 76f, 24f);
        }

        // Level 1 dekoru: oynanışa dokunmaz.
        static void Dekor_IlkAdimlar(LevelPainter p)
        {
            p.Deco("yuz_tabela_yon", -1f, 0f);
            p.Deco("yuz_top_b", 12f, 0f);
            p.Deco("yuz_agac_1", 21.5f, 0f);
            p.Deco("yuz_kaya_2", 27f, 0f);
            p.Fence(34.6f, 46f, 2f); // sağ ucu kayaya dayanır
            p.Deco("yuz_degirmen", 60f, 6f);
            p.Deco("yuz_kurukafa", 67f, 6f);
            p.Deco("yuz_araba", 80.5f, 12f);
            p.Deco("yuz_direk", 108f, 10f);
            p.Deco("yuz_kaya_1", 123.5f, 10f);
            p.Deco("yuz_tabela_yon_2", 129f, 10f);
        }

        static void Dekor_KanyonDuvarlari(LevelPainter p)
        {
            p.Deco("yuz_agac_2", 13f, 0f);
            p.Fence(106.5f, 117f, 13f);
        }

        static void Dekor_AkbabaGolgesi(LevelPainter p)
        {
            p.Deco("yuz_cadir", 151.5f, 26f);
            p.Deco("yuz_aranan_kavanoz", 162.5f, 26f);
        }

        // =====================================================================
        // Level içi menüler
        // =====================================================================

        static LevelCompleteUI BuildCompletePanel(Transform canvas)
        {
            RectTransform overlay = UiKit.Overlay("LevelSonu", canvas, new Color(0f, 0f, 0f, 0.55f));
            RectTransform box = UiKit.Panel("Kutu", overlay, Vector2.zero, new Vector2(280f, 200f));
            Text title = UiKit.Shadowed(UiKit.Label("Baslik", box, "Level tamamlandı!", new Vector2(0f, 68f), new Vector2(260f, 30f), 22, UiKit.ButtonHighlight));
            Text crystals = UiKit.Label("Kristal", box, "Altın: 0", new Vector2(0f, 36f), new Vector2(260f, 22f), 15, UiKit.LightText);
            Button next = UiKit.Button("Sonraki", box, "Sonraki Level", new Vector2(0f, -4f), new Vector2(180f, 30f), out _);
            Button retry = UiKit.Button("Tekrar", box, "Tekrar Oyna", new Vector2(0f, -40f), new Vector2(180f, 30f), out _);
            Button menu = UiKit.Button("AnaMenu", box, "Ana Menü", new Vector2(0f, -76f), new Vector2(180f, 30f), out _);

            var ui = canvas.gameObject.AddComponent<LevelCompleteUI>();
            TestSceneBuilder.SetField(ui, "panel", overlay.gameObject);
            TestSceneBuilder.SetField(ui, "titleLabel", title);
            TestSceneBuilder.SetField(ui, "crystalsLabel", crystals);
            TestSceneBuilder.SetField(ui, "nextButton", next);
            TestSceneBuilder.SetField(ui, "retryButton", retry);
            TestSceneBuilder.SetField(ui, "mainMenuButton", menu);
            overlay.gameObject.SetActive(false); // level bitince açılır
            return ui;
        }

        static void BuildPauseMenu(Transform canvas, PlayerInputReader input) => PauseMenuBuilder.Build(canvas, input);

        // =====================================================================
        // Level 4: Tozlu Dere. Çölden gelinir, kasaba yavaş yavaş belirir: önce yol kenarı, sonra çiftlikler, sonra
        // ana cadde. Trenle kasabadan çıkılır, tren raydan çıkar, çölde yürünüp ikinci kasabaya (Gümüş Vadi) varılır.
        // Gün batımında başlar, istasyonda gece olur, ikinci kasabaya yaklaşırken şafak söker.
        // Düşmanlar karışık: kasabanın insanları (barmen, şerif, iki Siber Hatip) ve çölün hayvanları (akrep, çalı faresi, armadillo,
        // diken mutantı, yılan, çakal). Checkpoint'ler 35-45 birimde bir; çöl yürüyüşü kısa, hemen Gümüş Vadi gelir.
        // Tren film usulü: tren yerinde durur, dünya geriye akar (TrainRide). Lokomotife varınca kaza ara sahnesi (TrainCrash).
        // Binaların yüzeyleri (balkon, saçak, çatı) görselin sol alt köşesinden piksel olarak yazılır (1x görsel).
        // =====================================================================
        const float CiftlikX = 100f, CaddeX = 220f, MadenOcagiX = 355f, IstasyonX = 450f, KazaX = 625f, ColYuruyusX = 677f, GumusVadiX = 735f;

        static void Level_4(LevelPainter p)
        {
            p.Spawn = new Vector2(0f, 0f);
            p.Boundary(-9f);
            p.Night = true;
            p.Cold = false;
            p.DuskStartX = -300f; // level gün batımının ortasında açılır
            p.DuskEndX = IstasyonX - 10f; // istasyonda gece
            p.DawnStartX = ColYuruyusX + 40f;
            p.DawnEndX = GumusVadiX + 35f;
            p.Veins = new[] { "fosil", "kemik", "kok", "kok_ag", "kaya", "kaya_iri", "yarik", "harabe" };
            p.LedgeStyles = new[] { "plat_tahta", "plat_kok", "plat_cakil" };

            Kasaba_ColYolu(p);
            p.OriginX = CiftlikX;
            Kasaba_Ciftlikler(p);
            p.OriginX = CaddeX;
            Kasaba_AnaCadde(p);
            p.OriginX = MadenOcagiX;
            Kasaba_MadenOcagi(p);
            p.OriginX = IstasyonX;
            Kasaba_IstasyonVeTren(p);
            p.OriginX = KazaX;
            Kasaba_KazaYeri(p);
            p.OriginX = ColYuruyusX;
            Kasaba_ColYuruyusu(p);
            p.OriginX = GumusVadiX;
            Kasaba_GumusVadi(p);

            p.OriginX = 0f;
            p.ShotPoints.AddRange(new[]
            {
                new Vector2(8f, 3f), new Vector2(50f, 6f), new Vector2(88f, 7f), new Vector2(125f, 4f), new Vector2(165f, 4f),
                new Vector2(200f, 4f), new Vector2(235f, 5f), new Vector2(262f, 5f), new Vector2(300f, 7f), new Vector2(335f, 8f),
                new Vector2(375f, 6f), new Vector2(410f, 5f), new Vector2(462f, 4f), new Vector2(500f, 3.5f), new Vector2(540f, 3.5f),
                new Vector2(568f, 4f), new Vector2(640f, 1f), new Vector2(665f, 1f), new Vector2(695f, 3f), new Vector2(722f, 3f),
                new Vector2(745f, 4f), new Vector2(770f, 5f), new Vector2(795f, 4f),
            });
        }

        // Çöl Yolu: kasabaya giden yol. Önce çıplak çöl (çalı faresi, akrep), yol kenarında posta direği ve tuvalet
        // (fedai yolu keser), tepede darağacı: kasabanın sınırı. Tepeden çiftliklere inilir.
        static void Kasaba_ColYolu(LevelPainter p)
        {
            p.Ground(-8f, 22f, 0f);
            p.PlaceSign(3f, 0f, "Tozlu Dere\n3 mil"); // altınların (6-8) gerisinde
            p.Plant("kaktus_07", -4f, 0f);
            p.Plant("kaktus_21", 10f, 0f);
            p.CrystalLine(6f, 0.7f, 3, 1f);
            p.Fare(17f, 0f); // yoldaki çalılardan biri canlı
            p.WeaponCache(13f, 0f, "Altipatlar"); // kasabaya silahsız girilmesin: yol kenarında altıpatlar

            p.Ground(26f, 42f, 1.5f);
            p.TownDeco("kasaba_posta_diregi", 30f, 1.5f); // kasabanın ilk izi: yol kenarında posta kutusu
            p.Scorpion(37f, 1.5f);
            p.Crystal(24f, 3.5f);

            p.Ground(46f, 62f, 3f);
            p.Checkpoint(47.5f, 3f);
            p.Plant("kaktus_12", 51f, 3f);
            p.TownDeco("kasaba_tabela_sandik", 58f, 3f);
            p.Armadillo(55f, 3f);
            p.Crystal(44f, 5f);

            p.Ground(66f, 80f, 1f);
            p.TownDeco("kasaba_tuvalet", 70f, 1f);
            p.Barmen(76f, 1f); // yolu kesen fedai

            // Tepede darağacı: kasabanın sınırı, uzaktan görünür
            p.Ground(84f, 97f, 4f);
            p.Checkpoint(86f, 4f);
            p.TownDeco("kasaba_daragaci", 92f, 4f);
            p.Crystal(91f, 5.7f); // güvertede
            p.CrystalArc(95f, 6f, 102f, 3f, 3);
        }

        // Çiftlikler: kasabanın kenarı. Kuyu, kümes, bostan, çiftlik evi; kuru derenin üstünde çürük tahtalar,
        // yel değirmeni, ambar, saman yığınından ahırın katı çatısına (ya da ahırın içinden yürüyerek).
        static void Kasaba_Ciftlikler(LevelPainter p)
        {
            p.Ground(0f, 40f, 0f);
            p.PlaceSign(2.5f, 0f, "Tozlu Dere\nÇiftlikleri");
            p.Scorpion(14f, 0f); // kümesle bostanın arasında
            p.TownDeco("kasaba_kuyu", 8f, 0f);
            p.TownDeco("kasaba_kumes", 12.5f, 0f);
            p.TownDeco("kasaba_bostan", 17.5f, 0f);
            p.TownDeco("kasaba_kopek_kulubesi", 22.5f, 0f);
            p.Building("kasaba_ev", 29f, 0f);
            p.Lamp(27.6f, 1.2f, 1.8f);
            p.Crystal(27.5f, 2.6f);
            p.TownDeco("kasaba_odun", 35.5f, 0f);
            p.Fare(38.5f, 0f); // derenin kıyısındaki çalı

            // Kuru dere: çürük tahtadan köprü
            p.Crumble(41.33f, 0f, "tahta_ray");
            p.Crumble(44f, 0f, "tahta_ray");
            p.Crumble(46.67f, 0f, "tahta_ray");
            p.Crystal(44f, 1.5f);

            p.Ground(48f, 120f, 0f);
            p.Checkpoint(50f, 0f);
            p.WeaponCache(51.5f, 0f, "Pompali");
            p.Building("kasaba_degirmen", 54f, 0f);
            p.Building("kasaba_ambar", 63.5f, 0f);
            p.Crystal(63.6f, 4.6f); // samanlıkta
            p.TownDeco("kasaba_el_arabasi", 70f, 0f, 1f, -8);
            // Saman yığını: ahırın sundurmasına basamak, oradan çatının yamaçlarında çapraz yürünür
            p.TownDeco("kasaba_saman", 74f, 0f);
            p.Crystal(73.6f, 2.4f);
            p.Building("kasaba_ahir", 82f, 0f);
            p.Crystal(80.6f, 3.4f); // çatının yamacında
            p.Crystal(82f, 4.4f); // sırtında
            p.Crystal(83.6f, 3.6f);
            p.Barmen(82f, 0f); // ahırın içinde
            p.Checkpoint(92f, 0f);
            p.TownDeco("kasaba_araba", 89.5f, 0f);
            p.Crystal(88.8f, 2.4f);
            p.TownDeco("kasaba_kutuk", 93.5f, 0f);
            p.TownDeco("kasaba_firin", 98f, 0f);
            p.TownDeco("kasaba_camasir", 102f, 0f);
            p.Armadillo(106f, 0f); // çamaşırlıktan çite yuvarlanır
            p.TownDeco("kasaba_saman", 107f, 0f, 0.8f);
            p.TownDeco("kasaba_cit", 114f, 0f);
        }

        // Ana Cadde: kasaba. Altta sokak, üstte verandalar, balkonlar ve çatılar: iki yol yan yana gider, çatılarda kristal.
        // Hapishanenin taş alt katı tırmanılarak aşılır. Merdivenle üst sokağa çıkılır.
        static void Kasaba_AnaCadde(LevelPainter p)
        {
            const float street = 1f, upper = 3.5f;

            p.Ground(0f, 68f, street);
            p.PlaceSign(1.5f, street, "Tozlu Dere\nNüfus: 112");
            p.Checkpoint(3.5f, street);
            p.TownDeco("kasaba_posta_diregi", 5.8f, street, 1f, -11);
            p.Lamp(6.1f, street + 2.6f, 1.6f);

            p.Building("kasaba_dukkan", 10.5f, street);
            p.TownDeco("kasaba_pazar", 15.6f, street, 1f, -8);
            p.Building("kasaba_saloon", 21.3f, street);
            p.Lamp(19.4f, street + 3f, 1.8f);
            p.Lamp(22.7f, street + 3f, 1.8f);
            p.TownDeco("kasaba_yalak_2", 21.3f, street, 0.8f, -8);
            p.TownDeco("kasaba_ficilar", 25.7f, street, 1f, -8);
            p.Building("kasaba_otel", 30.1f, street);
            p.Lamp(28.3f, street + 1.3f, 1.6f);
            p.Lamp(31.9f, street + 1.3f, 1.6f);
            p.Barmen(25.4f, street); // saloonun fıçılarının yanında: iki verandanın arasında, platforma gömülmesin
            p.TownDeco("kasaba_araba", 36.4f, street, 1f, -9); // otelden berbere geçerken basamak
            p.Building("kasaba_berber", 41.6f, street);
            p.TownDeco("kasaba_fici_teker", 46.3f, street, 1f, -8);
            p.Checkpoint(38.8f, street); // otelle berberin arasında
            p.Serif(48f, street); // ofisinin önünde nöbette
            p.Building("kasaba_serif", 51.4f, street);
            p.TownDeco("kasaba_ilan_tahtasi", 57.5f, street, 0.8f, -11);
            p.Building("kasaba_hapishane", 63.4f, street);
            p.Diken(66f, street); // hapishaneden kaçmış mutant, merdivenin dibinde

            // Çatı yolu: kristaller
            p.CrystalLine(8.5f, street + 4.7f, 3, 1.4f);
            p.CrystalLine(19.2f, street + 4.8f, 3, 1.5f);
            p.CrystalLine(28.4f, street + 4.7f, 3, 1.5f);
            p.CrystalLine(39.8f, street + 4.7f, 3, 1.5f);
            p.CrystalLine(61.2f, street + 4.8f, 3, 1.4f);

            // Üst sokak: ortasında Mavi Dev nöbette, bankanın çatısına sandıklardan çıkılır
            p.Steps(68f, 73f, street, upper);
            p.Ground(73f, 135f, upper);
            p.Checkpoint(74f, upper);
            p.WeaponCache(75.5f, upper, "Pompali"); // Mavi Dev'den önce
            p.Building("kasaba_banka", 79.5f, upper);
            p.Dev(93f, upper); // üst sokağın muhafızı: merdivenin kenarından uzakta, silahçıyla cenazecinin önündeki düz yolda sıçrar
            p.CrystalLine(78f, upper + 4f, 3, 1.4f);
            p.Building("kasaba_silahci", 87.5f, upper);
            p.Barmen(88f, upper + 10f / 32f); // silahçının verandasında (veranda tabanı 10 piksel)
            p.Building("kasaba_cenazeci", 95f, upper);
            p.TownDeco("kasaba_kuyu_tas", 101f, upper);
            p.TownDeco("kasaba_bank_sandalye", 105.3f, upper, 1f, -8);
            p.Checkpoint(101.2f, upper);
            p.WeaponCache(103f, upper, "Dinamit");
            p.Serif(106.5f, upper); // kilisenin yolunu tutar
            p.TownDeco("kasaba_posta_diregi", 108.6f, upper, 1f, -11);
            p.Lamp(108.9f, upper + 2.6f, 1.6f);
            p.Building("kasaba_kilise", 113.5f, upper);
            p.Lamp(111.2f, upper + 1.2f, 1.6f);
            p.Crystal(113.6f, upper + 4f); // çatının sırtında
            // Kilisenin arkasında mezarlık
            p.Deco("yuz_mezar", 119.5f, upper);
            p.Deco("yuz_kurukafa", 122f, upper);
            p.Deco("yuz_mezar", 124.5f, upper);
            p.Siber(124f, upper); // mezarlıkta vaaz veren ikinci konuşmacı: mezar taşları siper
            p.TownDeco("kasaba_cit", 131f, upper);
        }

        // Maden ocağı: kasabanın arka yüzü. Maden ofisi, demirci, iskele ve su kulesi; sonra istasyona inen toprak yol.
        // Demircinin önünde diken mutantı; sandık yığınıyla su kulesinin arasında Siber Hatip süzülür (halkalardan
        // sandığın arkasına saklanılır, dev dalgadan kulenin güvertesine çıkılır). Yolda armadillo ve akrep,
        // istasyonun girişinde şerif.
        static void Kasaba_MadenOcagi(LevelPainter p)
        {
            const float yard = 1.5f;

            p.Ground(0f, 44f, yard);
            p.Checkpoint(2.5f, yard);
            p.Building("kasaba_maden_ofisi", 7f, yard);
            p.Building("kasaba_demirci", 18f, yard);
            p.Lamp(17.6f, yard + 1.1f, 2.2f); // ocağın ateşi
            p.Diken(12.3f, yard); // maden ofisiyle demircinin arasında
            // Demircinin sundurmasından sandık yığınına, oradan su kulesinin güvertesine
            p.TownDeco("kasaba_sandiklar", 25.5f, yard, 1f, -9);
            p.Building("kasaba_su_kulesi", 33f, yard);
            p.Crystal(32.3f, yard + 4.4f); // tankın tepesinde
            p.Siber(30f, yard); // avluyu tutan konuşmacı: sandıklar siper, kulenin güvertesi dev dalgadan kaçış
            p.TownDeco("kasaba_fici_teker", 39.5f, yard, 1f, -8);

            p.Ground(50f, 95f, 0f);
            p.Checkpoint(52f, 0f);
            p.WeaponCache(51f, 0f, "Altipatlar");
            p.PlaceSign(54.5f, 0f, "İstasyon");
            p.TownDeco("kasaba_odun", 60f, 0f);
            p.Armadillo(66f, 0f);
            p.TownDeco("kasaba_tabela_sandik", 76f, 0f);
            p.Scorpion(80f, 0f);
            p.Serif(89f, 0f); // istasyonun bekçisi
            p.Crystal(84f, 1.5f);
        }

        // İstasyon ve tren: peronda bekleyen Gümüş Ekspres. Gila bir vagona basınca kalkar, peron geride kalır, çöl akar.
        // Vagonların damından ya da içinden (kapılardan) lokomotife koşulur; damda ve içeride yılanlar, çakallar.
        // Vagonlar arası boşluktan raylara düşen son checkpoint'e döner. Lokomotifin kabinine varınca kaza sahnesi.
        static void Kasaba_IstasyonVeTren(LevelPainter p)
        {
            p.Checkpoint(2f, 0.8f);
            p.WeaponCache(3.5f, 0.8f, "Pompali"); // trende düşmanlarla dar alanda
            // populate(vagon no, sol x, taban, dam): yerel koordinatta
            p.TrainJourney(7, KazaX + 8f, -2f, (i, left, floor, roof) =>
            {
                float mid = left + 5f;
                switch (i)
                {
                    case 0: // biniş vagonu: boş, ısınma
                        p.CrystalLine(left + 2.5f, roof + 0.9f, 4, 1.6f);
                        break;
                    case 1:
                        p.Snake(mid + 2f, roof);
                        p.CrystalLine(left + 2f, floor + 0.8f, 3, 1.5f); // içeride
                        break;
                    case 2:
                        p.Jackal(mid, floor);
                        p.CrystalLine(left + 2.5f, roof + 0.9f, 4, 1.6f);
                        break;
                    case 3:
                        p.Checkpoint(left + 2f, floor);
                        p.Snake(mid + 2.5f, roof);
                        break;
                    case 4:
                        p.Jackal(mid - 1f, roof);
                        p.Snake(mid + 2f, floor);
                        break;
                    case 5:
                        p.Jackal(mid + 1f, floor);
                        p.CrystalLine(left + 2.5f, roof + 0.9f, 4, 1.6f);
                        break;
                    case 6:
                        p.Snake(mid - 1.5f, roof);
                        p.Jackal(mid + 2f, floor);
                        break;
                }
            });
        }

        // Kaza yeri: setin altı. Dinamitle parçalanmış lokomotifin parçaları (kabin, kazan, baca, tekerlekler) her yere
        // saçılmış, yanıyor ve tütüyor; kömür vagonu burnu yerde, yolcu vagonları yan yatmış. Gila burada yüzüstü uyanır.
        // Soldaki görünmez duvar trene dönüşü kapatır.
        static void Kasaba_KazaYeri(LevelPainter p)
        {
            const float floor = -2f;

            p.InvisibleWall(-0.5f, floor - 2f, floor + 14f);
            p.Ground(0f, 48f, floor);
            p.WeaponCache(4f, floor, "Pompali"); // kazadan sonra uyanınca elde silah olsun
            p.LocoDebris(14f, floor);
            p.TrainWreck("komur", 26f, floor, -32f);
            p.TrainWreck("yolcu", 35.5f, floor, 11f);
            p.TrainWreck("yolcu", 42f, floor, -6f);
            p.Fire(12f, floor, 2.6f); // yanan kazan
            p.Fire(19.5f, floor, 2f);
            p.TownDeco("kasaba_sandiklar", 22f, floor, 0.8f, -8);
            p.TownDeco("kasaba_ficilar", 30f, floor, 1f, -8, true);
            p.TownDeco("kasaba_erzak", 40.5f, floor, 1f, -8);
            p.Scorpion(28.5f, floor); // enkazın altından çıkan
            p.Checkpoint(42.5f, floor);
            p.PlaceSign(45f, floor, "Gümüş Vadi");
            p.ArrowSign(47.4f, floor, "sag");
            p.Barmen(39f, floor); // enkazdan sağ çıkan fedai
        }

        // Çöl yürüyüşü: kısa. Telgraf direklerini izle; çalı faresi, kuru derenin çürük tahtaları, armadillo.
        // Şafak burada söker, tepeden Gümüş Vadi görünür.
        static void Kasaba_ColYuruyusu(LevelPainter p)
        {
            p.Ground(0f, 16f, -2f);
            p.Pole(5f, -2f, 6f);
            p.Fare(11f, -2f);

            p.Ground(19f, 34f, 0f);
            p.Checkpoint(21f, 0f);
            p.WeaponCache(23f, 0f, "Altipatlar");
            p.Pole(28f, 0f, 6f);
            p.Wire(5f, 4f, 28f, 6f);
            p.Armadillo(31f, 0f);
            p.Crystal(17.5f, 1.5f);

            // Kuru dere: çürük tahtalar
            p.Crumble(36.33f, 0f, "tahta_ray");
            p.Crumble(39f, 0f, "tahta_ray");
            p.Crumble(41.67f, 0f, "tahta_ray");
            p.CrystalArc(36f, 1.5f, 42f, 1.5f, 3);

            p.Ground(44f, 55f, 1f);
            p.Pole(50f, 1f, 6f);
            p.Wire(28f, 6f, 50f, 7f);
            p.Diken(52f, 1f);
        }

        // Gümüş Vadi: ikinci kasaba, şafakta. Ana cadde gibi iki yol yan yana gider: altta sokak, üstte binaların
        // tenteleri, balkonları ve çatıları (çatılarda kristal). Demircinin tentesinden çatısına, sandık yığınından maden
        // iskelesine (vagonlar, şerif) çıkılır; iskelenin ucundan bankanın balkonuna, oradan çatısına atlanır.
        // Maden ofisinin tentesinden su kulesinin güvertesine inilir. Alttan sokaktan (fedai, yılan, çakal) da gidilir.
        // Su kulesinin dibinde bitiş: sonraki bölüm buradan devam eder.
        static void Kasaba_GumusVadi(LevelPainter p)
        {
            const float street = 0f, deck = 3f;

            p.Ground(0f, 84f, street);
            p.PlaceSign(2.5f, street, "Gümüş Vadi\nNüfus: 340");
            p.Checkpoint(4.5f, street);
            p.WeaponCache(9.5f, street, "Pompali");
            p.TownDeco("kasaba_cit", 7f, street);

            // Demirci: tente (3 birim), tabelalı cephenin tepesi, baca. Sağdaki kulübenin çatısı sokağa iner.
            p.Building("kasaba_demirci_2", 15f, street);
            p.Lamp(16.4f, street + 1.1f, 2.2f); // ocağın ateşi
            p.Barmen(13f, street); // ocağın önünde
            p.CrystalLine(12.8f, street + 5.4f, 3, 1.6f); // cephenin tepesinde

            // Sandık yığını iskeleye basamak
            p.TownDeco("kasaba_sandiklar", 24.5f, street, 1f, -9);
            // Maden iskelesi: caddenin üstünde tahta yol, vagonlar ve şerif. Altı açık: sokaktan da geçilir.
            p.Ledge(23.5f, 47.5f, deck, register: true, style: "plat_tahta");
            p.Deco("mgr_vagon", 30f, deck, -9);
            p.Deco("mgr_vagon", 33.2f, deck, -9);
            p.Serif(39.5f, deck);
            p.CrystalLine(26f, deck + 1.4f, 3, 1.6f);
            p.Checkpoint(44.5f, deck);
            p.Snake(36f, street); // iskelenin gölgesinde, alttan gidene

            // Banka: iskelenin ucundan balkonuna, oradan çatısına
            p.Building("kasaba_banka_2", 52f, street);
            p.Lamp(49.6f, street + 2.4f, 1.6f);
            p.Lamp(54.4f, street + 2.4f, 1.6f);
            p.CrystalLine(50.4f, street + 6.6f, 3, 1.6f);
            p.Jackal(57.5f, street);

            // Maden ofisi: veranda, tente, çatı
            p.Building("kasaba_maden_ofisi", 62.5f, street);
            p.Lamp(60.6f, street + 1.3f, 1.6f);
            p.Crystal(62.5f, street + 4.2f);

            p.TownDeco("kasaba_pazar", 67.6f, street);
            p.Building("kasaba_su_kulesi", 73f, street);
            p.Crystal(72.3f, street + 4.4f); // tankın tepesinde
            p.TownDeco("kasaba_fici_teker", 78.5f, street, 1f, -8);
            p.Goal(81.5f, street);
            p.Boundary(84f);
        }

        // =====================================================================
        // Level çizim aracı
        // =====================================================================

        internal partial class LevelPainter
        {
            readonly TestSceneBuilder.SceneContext ctx;
            readonly Transform geometry, decor, actors;
            const float BoundaryTop = 60f;
            readonly List<(float xMin, float xMax, float top)> grounds = new List<(float, float, float)>();
            readonly List<float> boundaries = new List<float>();
            readonly Dictionary<(float, float, float), Transform> groundObjects = new Dictionary<(float, float, float), Transform>();
            // Sadece havadaki platformlar; yerdeki masalar boşluk geçişine yardım etmez.
            readonly List<(float xMin, float xMax, float top)> platforms = new List<(float, float, float)>();
            readonly List<float> checkpoints = new List<float>();
            readonly List<(float xMin, float xMax)> indoors = new List<(float, float)>();
            readonly List<(float x, float half)> occupied = new List<(float, float)>();
            readonly List<(float x, float y, float half)> bigDecor = new List<(float, float, float)>();
            readonly List<(float xMin, float xMax, float top)> lifts = new List<(float, float, float)>();
            readonly List<(float xMin, float xMax, float top)> caveFloors = new List<(float, float, float)>();
            readonly List<(float xMin, float xMax, float yMin, float yMax)> rockMasses = new List<(float, float, float, float)>();
            // Döşemeler (dünya koordinatı): yan yüzleri DressExposedSides örter.
            readonly List<(float xMin, float xMax, float bottom, float top)> slabs = new List<(float, float, float, float)>();
            readonly Dictionary<(float, float, float, float), Transform> rockObjects = new Dictionary<(float, float, float, float), Transform>();
            // Sahte kayalar: komşu kayanın yüzünü örter (sırrı ele vermesin), kendi yüzleri onunla birlikte saydamlaşır.
            readonly List<(float xMin, float xMax, float yMin, float yMax, Transform rock)> secretRocks = new List<(float, float, float, float, Transform)>();
            // Çizilmiş pürüzlü yüzler (yüzün x'i, baktığı yön, dikey aralık): aynı yere ikinci kez çizilmesin.
            readonly List<(float x, int side, float yMin, float yMax)> faces = new List<(float, int, float, float)>();
            // RockEdge istekleri: kütlelerden çıkarılamayan bir kenar kalırsa yine pürüzlü yüzle örtülür.
            readonly List<(float x, int side, float yMin, float yMax)> edgeRequests = new List<(float, int, float, float)>();
            int count;

            /// <summary>Toprağın içine gömülecek süslerin temaları (mg_damar_*). Level tanımı kendi temasını seçer.</summary>
            public string[] Veins = { "kaya", "kaya_iri", "kok", "fosil", "kemik", "yarik" };
            bool hasGoal;

            public Vector2 Spawn;
            /// <summary>Bölüm tanımlarındaki x'lere eklenir; ShotPoints ve Spawn dünya koordinatıdır.</summary>
            public float OriginX;
            public readonly List<Vector2> ShotPoints = new List<Vector2>();

            static Sprite poleSprite, flagSprite, pitSprite, glowSprite;

            public LevelPainter(TestSceneBuilder.SceneContext ctx)
            {
                this.ctx = ctx;
                var root = new GameObject("Level").transform;
                geometry = Child(root, "Zemin");
                decor = Child(root, "Dekor");
                actors = new GameObject("Oyun").transform;
                poleSprite = poleSprite != null ? poleSprite : PlaceholderArt.GoalPole();
                flagSprite = flagSprite != null ? flagSprite : PlaceholderArt.GoalFlag();
                pitSprite = pitSprite != null ? pitSprite : PlaceholderArt.PitGradient();
            }

            /// <summary>
            /// Zemin parçaları arasındaki her boşluğa yukarıdan aşağı koyulaşan bir karanlık koyar.
            /// Yoksa arka plandaki tepelerin koyu alt kısmı uçurumu zemin gibi gösteriyor.
            /// </summary>
            public void FillPits()
            {
                // Üst sınır alçak kenarda kalır: yüksek kenara çıksa boşluğun üstünde sahte bir zemin görünürdü.
                var sorted = grounds.OrderBy(g => g.xMin).ToList();
                for (int i = 0; i + 1 < sorted.Count; i++)
                {
                    float x0 = sorted[i].xMax, x1 = sorted[i + 1].xMin;
                    if (x1 - x0 <= 0f)
                        continue;
                    float rim = Mathf.Min(sorted[i].top, sorted[i + 1].top);
                    Pit(x0, x1, rim - 0.05f, -50);
                    OutdoorPitZones(x0, x1, rim);
                }
            }

            // Zeminler arası boşluk mağaranın üstüne denk gelebilir: orası uçurum değil, tabanı var.
            void OutdoorPitZones(float x0, float x1, float rim)
            {
                float from = x0;
                foreach (var r in indoors.OrderBy(r => r.xMin))
                {
                    if (r.xMax <= from || r.xMin >= x1)
                        continue;
                    if (r.xMin > from)
                        PitKillZone(from, r.xMin, rim);
                    from = Mathf.Max(from, r.xMax);
                }
                if (from < x1)
                    PitKillZone(from, x1, rim);
            }

            /// <summary>Alçak kenarın bu kadar altına inen oyuncu düşmüş sayılır; bol pay süzülüşe ve yapışmaya yer bırakır.</summary>
            void PitKillZone(float x0, float x1, float rim)
            {
                const float depthBelowRim = 4.5f, zoneHeight = 40f;
                var go = new GameObject(Name("UcurumBolgesi"));
                go.transform.SetParent(geometry);
                go.transform.position = new Vector3((x0 + x1) / 2f, rim - depthBelowRim - zoneHeight / 2f, 0f);
                go.AddComponent<BoxCollider2D>().size = new Vector2(x1 - x0, zoneHeight);
                go.AddComponent<PitZone>();
            }

            // order: açık havada arka planın, mağarada arka duvarın hemen önünde; dekorun arkasında.
            void Pit(float x0, float x1, float top, int order)
            {
                const float fadeHeight = 2.5f, bottom = GroundBottom - 4f;
                float width = x1 - x0;

                var pit = new GameObject(Name("Ucurum")).transform;
                pit.SetParent(geometry);
                pit.position = new Vector3((x0 + x1) / 2f, top, 0f);

                var fade = new GameObject("Gecis").AddComponent<SpriteRenderer>();
                fade.transform.SetParent(pit, false);
                fade.sprite = pitSprite;
                fade.sortingOrder = order;
                fade.transform.localScale = new Vector3(width / pitSprite.bounds.size.x, fadeHeight / pitSprite.bounds.size.y, 1f);

                var solid = new GameObject("Karanlik").AddComponent<SpriteRenderer>();
                solid.transform.SetParent(pit, false);
                solid.sprite = ctx.Solid;
                float depth = top - fadeHeight - bottom;
                Vector2 unit = solid.sprite.bounds.size;
                solid.transform.localScale = new Vector3(width / unit.x, depth / unit.y, 1f); // düz renk: tekrar değil ölçek
                solid.transform.localPosition = new Vector3(0f, -fadeHeight - depth / 2f, 0f);
                solid.color = new Color32(0x1A, 0x0C, 0x09, 0xFF); // zeminlerin derin toprağıyla aynı: dipte düz siyah blok durmasın
                solid.sortingOrder = order;
            }

            /// <summary>
            /// Her açık zemin kenarına pürüzlü kaya sütunu, omuz ve dibine taş yığını koyar; cetvelle
            /// kesilmiş köşeleri ve alt zeminle birleşimi örter. Yalnızca görsel, çarpışma değişmez.
            /// </summary>
            public void DressCliffs()
            {
                const float eps = 0.01f, minHeight = 0.8f, minRubbleRoom = 4f;
                foreach (var g in grounds)
                {
                    foreach (int side in new[] { -1, 1 }) // zeminin sol ve sağ kenarı
                    {
                        float x = side < 0 ? g.xMin : g.xMax;
                        if (boundaries.Any(b => Mathf.Abs(x - b) < eps || Mathf.Abs(x - (b + 1f)) < eps))
                            continue; // orada dağ var
                        var next = grounds.Concat(caveFloors).Where(o => !o.Equals(g) && o.xMin <= x + eps && o.xMax >= x - eps).ToList();
                        bool pit = next.Count == 0;
                        float low = pit ? GroundBottom : next.Max(o => o.top);
                        if (g.top - low < minHeight)
                            continue;
                        CliffEdge(x, g.top, side);
                        if (!pit && next.Max(o => o.xMax - o.xMin) >= minRubbleRoom)
                            Rubble(x, low, side);
                    }
                }
            }

            /// <summary>Yer altı tabanlarının açık kenarlarını da aynı pürüzlü yamaçla örter. Yalnızca görsel.</summary>
            public void DressCaveFloors()
            {
                const float eps = 0.01f, minHeight = 1f, minRubbleRoom = 4f;
                var all = grounds.Concat(caveFloors).ToList();
                foreach (var f in caveFloors)
                {
                    foreach (int side in new[] { -1, 1 })
                    {
                        float x = side < 0 ? f.xMin : f.xMax;
                        var next = all.Where(o => !o.Equals(f) && o.xMin <= x + eps && o.xMax >= x - eps).ToList();
                        if (next.Count > 0 && f.top - next.Max(o => o.top) < minHeight)
                            continue; // komşusu aynı boyda ya da yüksek: kenar görünmez
                        CliffEdge(x, f.top, side, 2); // taban görseliyle aynı sırada olursa çizim sırası rastgele değişir
                        if (next.Count > 0 && next.Max(o => o.xMax - o.xMin) >= minRubbleRoom)
                            Rubble(x, next.Max(o => o.top), side);
                    }
                }
            }

            /// <summary>
            /// Zeminlerin ve tavanların görünen kısmına gömülü süsler dağıtır (kökler, fosiller, cevher, maden kalıntısı...):
            /// uzun toprak bantları tekdüze görünmesin. Yüzeye yakın durmaz, birbirine binmez. Yalnızca görsel.
            /// </summary>
            public void ScatterVeins()
            {
                Sprite[] sprites = Veins.Select(v => LayerArt("mg_damar_" + v)).Where(s => s != null).ToArray();
                if (sprites.Length == 0)
                    return;
                var rng = new System.Random(4271);
                var placed = new List<Rect>();
                int last = -1;

                // Zemin ve mağara tabanı: yüzeyin 2-6 birim altı. Tavan: alt yüzün (katmanlı toprak) hemen üstü.
                var bands = new List<(float xMin, float xMax, float topMin, float topMax, int order)>();
                // Kamera yüzeyin ancak birkaç birim altını görür: süsler katmanlı toprağın hemen altına, görünür yere.
                foreach (var g in grounds)
                    bands.Add((g.xMin, g.xMax, g.top - 3.2f, g.top - 1.9f, 0));
                foreach (var f in caveFloors)
                    bands.Add((f.xMin, f.xMax, f.top - 3.2f, f.top - 1.9f, 1));
                foreach (var r in rockMasses.Where(r => r.yMin > GroundBottom + 1f && r.yMax - r.yMin > 4f))
                    bands.Add((r.xMin, r.xMax, r.yMin + 3.6f, r.yMin + 5f, 2));

                foreach (var b in bands.Where(b => b.xMax - b.xMin >= 5f).OrderBy(b => b.xMin))
                {
                    for (float x = b.xMin + 2f + (float)rng.NextDouble() * 4f; x < b.xMax - 2f; x += 5f + (float)rng.NextDouble() * 4f)
                    {
                        int pick = rng.Next(sprites.Length);
                        if (pick == last && sprites.Length > 1)
                            pick = (pick + 1) % sprites.Length;
                        Sprite s = sprites[pick];
                        Vector2 size = s.bounds.size;
                        float cx = Mathf.Clamp(x, b.xMin + 1f + size.x / 2f, b.xMax - 1f - size.x / 2f);
                        float top = Mathf.Lerp(b.topMin, b.topMax, (float)rng.NextDouble());
                        var rect = new Rect(cx - size.x / 2f - 0.8f, top - size.y - 0.8f, size.x + 1.6f, size.y + 1.6f);
                        if (placed.Any(p => p.Overlaps(rect)))
                            continue;
                        placed.Add(rect);
                        last = pick;

                        var sr = new GameObject(Name("Damar")).AddComponent<SpriteRenderer>();
                        sr.transform.SetParent(geometry);
                        sr.transform.position = new Vector3(cx, top, -0.05f); // aynı sıradaki toprağın önünde
                        sr.sprite = s;
                        sr.flipX = rng.Next(2) == 0;
                        sr.sortingOrder = b.order;
                    }
                }
            }

            void CliffEdge(float x, float top, int side, int order = 1, float bottom = GroundBottom)
            {
                const float faceOffset = 0.375f; // görselde yamaç yüzeyi, ortanın bu kadar dışında
                Sprite face = LayerArt("zemin_yamac"), cap = LayerArt("zemin_yamac_ust");
                float capHeight = cap.bounds.size.y;
                var position = new Vector2(x - side * faceOffset, top);

                var capSr = new GameObject(Name("YamacUst")).AddComponent<SpriteRenderer>();
                capSr.transform.SetParent(geometry);
                capSr.transform.position = position;
                capSr.sprite = cap;
                capSr.flipX = side > 0;
                capSr.sortingOrder = order;

                SpriteRenderer sr = TiledArt(geometry, Name("Yamac"), face, position + Vector2.down * capHeight,
                    new Vector2(face.bounds.size.x, top - capHeight - bottom), order);
                sr.flipX = side > 0;
                faces.Add((x, side, bottom, top));
            }

            void Rubble(float x, float groundTop, int side)
            {
                Sprite s = LayerArt("zemin_yamac_dip");
                var sr = new GameObject(Name("Tas")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(geometry);
                sr.transform.position = new Vector2(x + side * s.bounds.size.x / 2f, groundTop + s.bounds.size.y - 0.06f);
                sr.sprite = s;
                sr.flipX = side > 0;
                sr.sortingOrder = 3;
            }

            /// <summary>
            /// Dağın açık havaya bakan pürüzlü yüzü (mağara ağzının üstü): zemin kenarlarındaki yamaç görseli,
            /// cetvelle kesilmiş düz kaya yüzü yerine. side: yüzün baktığı yön.
            /// </summary>
            public void MountainFace(float x, float yTop, float yBottom, int side) => CliffEdge(x + OriginX, yTop, side, 3, yBottom);

            /// <summary>Duvara dayalı ahşap merdiven. Görseldir; tırmanma duvar tırmanışıyla olur.</summary>
            public void Ladder(float x, float yMin, float yMax) =>
                TiledArt(geometry, Name("Merdiven"), LayerArt("merdiven"), new Vector2(x + OriginX, yMax), new Vector2(1f, yMax - yMin), 3);

            static Transform Child(Transform parent, string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent);
                return t;
            }

            string Name(string prefix) => $"{prefix}_{++count}";

            /// <param name="climbable">false: yanlarına yapışılmaz (platform geçişinin yanındaki kaya, yol kestirilmesin).</param>
            /// <param name="bottom">Zeminin dibi: altında oyulmuş bir yer (labirent) varsa oraya kadar iner.</param>
            public void Ground(float xMin, float xMax, float top, bool climbable = true, float bottom = GroundBottom)
            {
                xMin += OriginX;
                xMax += OriginX;
                TestSceneBuilder.Ground(geometry, Name("Zemin"), xMin, xMax, bottom, top, ctx.Tile, ctx.GroundLayer);
                grounds.Add((xMin, xMax, top));
                Transform ground = geometry.GetChild(geometry.childCount - 1);
                groundObjects[(xMin, xMax, top)] = ground;
                if (!climbable)
                {
                    ground.gameObject.AddComponent<NoClimbSurface>();
                    unclimbable.Add((xMin, xMax, top));
                }
            }

            readonly List<(float xMin, float xMax, float top)> unclimbable = new List<(float, float, float)>();

            /// <summary>
            /// İki zemin yüksekliği arasına yaklaşık 1 birimlik eşit basamaklar koyar. Gila alçak yüzeylere
            /// yapışmadığı için zıplayarak çıkar (eğimli yüzeyde duvar sensörü rampaya yapışırdı).
            /// </summary>
            public void Steps(float xMin, float xMax, float fromTop, float toTop)
            {
                int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(toTop - fromTop)) - 1);
                float width = (xMax - xMin) / count;
                float rise = (toTop - fromTop) / (count + 1);
                for (int i = 0; i < count; i++)
                    Ground(xMin + i * width, xMin + (i + 1) * width, fromTop + (i + 1) * rise);
            }

            // --- Katmanlı level parçaları ---

            static Sprite LayerArt(string name) =>
                AssetDatabase.LoadAssetAtPath<Sprite>(SpriteImportRules.LayerArtFolder + name + ".png");

            static SpriteRenderer TiledArt(Transform parent, string name, Sprite sprite, Vector2 topCenter, Vector2 size, int order)
            {
                var sr = new GameObject(name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(parent);
                sr.transform.position = topCenter;
                sr.sprite = sprite;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = size;
                sr.sortingOrder = order;
                return sr;
            }

            // Mağara toprak paketi (tools/magara_toprak_paketi_isle.py): arka duvar, toprak katmanları, sarkıtlar.
            const string CaveBackArt = "mg_arka", RimArt = "mg_ust", SoilArt = "mg_toprak", DeepArt = "mg_derin",
                FaceArt = "mg_kenar", FringeArt = "mg_sacak";

            /// <summary>Çarpışmasız mağara arka duvarı. Gökyüzünü kapatır, üstü kapalı hissi verir.</summary>
            public void BackWall(float xMin, float xMax, float yMin, float yMax) =>
                WallBase(Name("ArkaDuvar"), xMin + OriginX, xMax + OriginX, yMin, yMax);

            // Uzak mağara sahnesi açık renkli boyanmış: oynanan katmanların arkasında kalsın diye koyulaştırılır.
            static readonly Color CaveWallTint = new Color(0.5f, 0.46f, 0.5f);
            // Uçurum, kuyu ve mağara ağzı karanlığıyla aynı renk (Pit): yan yana gelince arada çizgi görünmesin.
            static readonly Color CaveWallDark = new Color32(0x1A, 0x0C, 0x09, 0xFF);

            readonly List<(float xMin, float xMax, float bottom, float top)> walls = new List<(float, float, float, float)>();

            /// <summary>Yer altının arka duvarı: uçurumların dibine kadar iner, üstü çukurun ağzında biter.</summary>
            public void CaveWall(float xMin, float xMax, float top) =>
                WallBase(Name("MagaraDuvar"), xMin + OriginX, xMax + OriginX, GroundBottom, top);

            /// <summary>
            /// Arka duvarın yüksek, boş kalan kısmını doldurur. Tek doku ızgara gibi tekrar edince desen belli oluyordu:
            /// birbirinden farklı mağara parçaları (mg_parca_*, tools/magara_parca_yap.py) rastgele seçilir, yan yana
            /// aynısı gelmez, aynalanır ve kaydırılır; kenarları karanlığa söndüğü için üst üste binince kaynaşırlar.
            /// Sahne bandının (mg_arka) arkasında kalır. Parça yoksa tekrar eden dokuya (mg_dolgu) döner. Yalnızca görsel.
            /// </summary>
            public void CaveFill(float xMin, float xMax, float yMin, float yMax) =>
                FillWall(xMin + OriginX, xMax + OriginX, yMin, yMax);

            void FillWall(float x0, float x1, float yMin, float yMax)
            {
                Sprite[] pieces = pieceCache ??= CavePieces();
                if (pieces.Length == 0)
                {
                    Sprite art = LayerArt("mg_dolgu");
                    if (art == null)
                        return;
                    SpriteRenderer fill = TiledArt(geometry, Name("DuvarDolgu"), art, new Vector2((x0 + x1) / 2f, yMax),
                        new Vector2(x1 - x0, yMax - yMin), -41);
                    fill.transform.position += Vector3.back * 0.01f;
                    fill.color = CaveWallTint;
                    return;
                }
                var random = new System.Random(Mathf.RoundToInt(x0 * 31f + yMin * 17f + yMax));
                int last = -1;
                const float spill = 0.3f; // duvarın dışına en fazla bu kadar taşar: mağara ağzında gökyüzüne parça düşmesin
                // Sıra sıra yukarıdan aşağı; her sıra soldan sağa. Parçalar kenarlarından biraz üst üste biner.
                for (float y = yMax; y > yMin; )
                {
                    float rowDrop = float.MaxValue;
                    float x = x0 - (float)random.NextDouble() * spill;
                    while (x < x1)
                    {
                        // Sığan, bir öncekinden farklı bir parça: birkaç deneme, sığmazsa sıra biter.
                        Sprite sp = null;
                        for (int attempt = 0; attempt < 8 && sp == null; attempt++)
                        {
                            int k = random.Next(pieces.Length);
                            if (k == last || x + pieces[k].bounds.size.x > x1 + spill)
                                continue;
                            last = k;
                            sp = pieces[k];
                        }
                        if (sp == null)
                            break;
                        Vector2 size = sp.bounds.size;
                        var sr = new GameObject(Name("DuvarParca")).AddComponent<SpriteRenderer>();
                        sr.transform.SetParent(geometry);
                        sr.sprite = sp;
                        sr.flipX = random.NextDouble() < 0.5;
                        float top = y - (float)random.NextDouble() * 1.4f;
                        // Pivot üst orta (Katman görselleri)
                        sr.transform.position = new Vector3(x + size.x / 2f, top, 0.01f * (float)random.NextDouble() - 0.01f);
                        sr.sortingOrder = -41; // düz karanlık zeminin önünde, bandın arkasında
                        sr.color = CaveWallTint;
                        x += size.x * (0.72f + (float)random.NextDouble() * 0.18f);
                        rowDrop = Mathf.Min(rowDrop, size.y);
                    }
                    if (rowDrop == float.MaxValue)
                        break;
                    y -= rowDrop * (0.62f + (float)random.NextDouble() * 0.12f);
                }
            }

            Sprite[] pieceCache;

            // Her kurulumda yeniden aranır: parçalar yeniden üretilince eski liste kalmasın.
            static Sprite[] CavePieces() =>
                AssetDatabase.FindAssets("mg_parca_ t:Sprite", new[] { SpriteImportRules.LayerArtFolder.TrimEnd('/') })
                    .Select(AssetDatabase.GUIDToAssetPath).Where(path => Path.GetFileName(path).StartsWith("mg_parca_"))
                    .OrderBy(path => path).Select(AssetDatabase.LoadAssetAtPath<Sprite>).Where(sp => sp != null).ToArray();

            // Duvarın düz karanlık zemini. Sahne resmi DressCaveWalls'ta her odanın tabanına bant olarak oturur:
            // tek resim üst üste tekrar edince aynı merdiven ve şelale bir kat yukarıda yine görünüyordu.
            void WallBase(string name, float xMin, float xMax, float bottom, float top)
            {
                indoors.Add((xMin, xMax));
                walls.Add((xMin, xMax, bottom, top));
                var sr = new GameObject(name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(geometry);
                sr.sprite = ctx.Solid;
                Vector2 unit = ctx.Solid.bounds.size;
                sr.transform.localScale = new Vector3((xMax - xMin) / unit.x, (top - bottom) / unit.y, 1f);
                sr.transform.position = new Vector3((xMin + xMax) / 2f, (bottom + top) / 2f, 0f);
                sr.color = CaveWallDark;
                sr.sortingOrder = -41;
            }

            /// <summary>
            /// Mağara duvarlarına sahne resmini döşer: her tabanın üstüne bir bant, alt kenarı tabanın biraz altında.
            /// Taban olmayan aralıklar (uçurum) iki komşu arasında ortadan bölünür; farklı yükseklikteki bantların
            /// birleştiği yere koyu kaya sütunu konur. Tabanı olmayan duvar (baca) dibine tek bant alır.
            /// </summary>
            public void DressCaveWalls()
            {
                const float sink = 1.2f, eps = 0.01f;
                Sprite art = LayerArt(CaveBackArt);
                float bandHeight = art.bounds.size.y;
                var floors = grounds.Concat(caveFloors).ToList();
                DrawDoorFades();

                // Yan yana iki duvar (ör. mağara ağzı ile içerisi) ayrı bant alır: aralarındaki sınır da karanlığa söner.
                foreach (var a in walls)
                    foreach (var b in walls.Where(b => Mathf.Abs(b.xMin - a.xMax) < 0.05f))
                    {
                        float bottom = Mathf.Max(a.bottom, b.bottom), top = Mathf.Min(a.top, b.top);
                        if (top - bottom < 1f)
                            continue;
                        WallShade(a.xMax, bottom, top, Mathf.Min(JoinShade, (a.xMax - a.xMin) / 2f), -1);
                        WallShade(a.xMax, bottom, top, Mathf.Min(JoinShade, (b.xMax - b.xMin) / 2f), 1);
                    }
                foreach (var w in walls)
                {
                    var under = floors.Where(f => f.xMax > w.xMin + 0.5f && f.xMin < w.xMax - 0.5f && f.top < w.top - 2f && f.top > w.bottom).ToList();
                    // Bantların üstü düz karanlık kalmasın: duvar en alçak tabanından tepesine kadar parçalarla dolar
                    // (tabansız baca: tepesinden en fazla 30 birim). Kayanın arkasında kalanı zaten görünmez.
                    float fillBottom = under.Count > 0 ? under.Min(f => f.top) : Mathf.Max(w.bottom, w.top - 30f);
                    if (w.top - fillBottom > 1f)
                        FillWall(w.xMin, w.xMax, fillBottom, w.top);
                    if (under.Count == 0)
                    {
                        WallBand(w.xMin, w.xMax, w.bottom + 0.5f, w.top, bandHeight);
                        continue;
                    }

                    // Duvarı tabanların kenarlarından aralıklara böl; her aralık altındaki en alçak tabana ait.
                    var cuts = under.SelectMany(f => new[] { f.xMin, f.xMax }).Append(w.xMin).Append(w.xMax)
                        .Where(x => x >= w.xMin - eps && x <= w.xMax + eps).Distinct().OrderBy(x => x).ToList();
                    var spans = new List<(float x0, float x1, float floor)>();
                    for (int i = 0; i + 1 < cuts.Count; i++)
                    {
                        float mid = (cuts[i] + cuts[i + 1]) / 2f;
                        var cover = under.Where(f => f.xMin <= mid && f.xMax >= mid).ToList();
                        spans.Add((cuts[i], cuts[i + 1], cover.Count > 0 ? cover.Min(f => f.top) : float.NaN));
                    }
                    // Tabansız aralık (uçurum, kuyu): yarısı soldakine, yarısı sağdakine.
                    for (int i = 0; i < spans.Count; i++)
                    {
                        if (!float.IsNaN(spans[i].floor))
                            continue;
                        float left = i > 0 ? spans[i - 1].floor : float.NaN, right = float.NaN;
                        for (int j = i + 1; j < spans.Count && float.IsNaN(right); j++)
                            right = spans[j].floor;
                        if (float.IsNaN(left) && float.IsNaN(right))
                            continue;
                        if (float.IsNaN(left) || float.IsNaN(right))
                        {
                            spans[i] = (spans[i].x0, spans[i].x1, float.IsNaN(left) ? right : left);
                            continue;
                        }
                        float half = (spans[i].x0 + spans[i].x1) / 2f;
                        spans.Insert(i + 1, (half, spans[i].x1, right));
                        spans[i] = (spans[i].x0, half, left);
                        i++;
                    }
                    // Aynı yükseklikteki komşuları birleştir, her birine bir bant.
                    var merged = new List<(float x0, float x1, float floor)>();
                    foreach (var s in spans.Where(s => !float.IsNaN(s.floor)))
                    {
                        if (merged.Count > 0 && Mathf.Abs(merged[^1].floor - s.floor) < 0.6f && Mathf.Abs(merged[^1].x1 - s.x0) < eps)
                            merged[^1] = (merged[^1].x0, s.x1, merged[^1].floor);
                        else
                            merged.Add(s);
                    }
                    for (int i = 0; i < merged.Count; i++)
                    {
                        var m = merged[i];
                        WallBand(m.x0, m.x1, m.floor - sink, w.top, bandHeight);
                        if (i > 0)
                        {
                            // Ek yeri: farklı yükseklikteki iki sahne çizgiyle birleşmesin. Her iki yandan karanlığa
                            // yumuşakça söner, sınırda tümüyle koyu: araya derin bir kaya girintisi gibi okunur.
                            float span = Mathf.Min(JoinShade, (m.x1 - m.x0) / 2f, (merged[i - 1].x1 - merged[i - 1].x0) / 2f);
                            WallShade(m.x0, w.bottom, w.top, span, 1);
                            WallShade(m.x0, w.bottom, w.top, span, -1);
                        }
                    }
                }
            }

            const float JoinShade = 3f;

            // Duvarın karanlık zemin rengiyle basamaklı geçiş: x'te tümüyle koyu, dir yönünde width kadar ötede saydam.
            void WallShade(float x, float bottom, float top, float width, int dir)
            {
                var sr = new GameObject(Name("DuvarGecisi")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(geometry);
                sr.sprite = pitSprite;
                sr.sortingOrder = -39;
                // Görsel: pivot üstte, üstü saydam, aşağı doğru koyulaşır. -90° dönünce sola, +90° dönünce sağa uzanır.
                sr.transform.rotation = Quaternion.Euler(0f, 0f, dir > 0 ? -90f : 90f);
                sr.transform.position = new Vector3(x + dir * width, (bottom + top) / 2f, 0f);
                Vector2 unit = pitSprite.bounds.size;
                sr.transform.localScale = new Vector3((top - bottom) / unit.x, width / unit.y, 1f);
            }

            void WallBand(float x0, float x1, float bottom, float wallTop, float bandHeight)
            {
                float height = Mathf.Min(bandHeight, wallTop - bottom);
                if (height <= 0.5f || x1 - x0 <= 0.1f)
                    return;
                SpriteRenderer sr = TiledArt(geometry, Name("DuvarResmi"), LayerArt(CaveBackArt), new Vector2((x0 + x1) / 2f, bottom),
                    new Vector2(x1 - x0, height), -40);
                sr.color = CaveWallTint;
            }

            /// <summary>
            /// Gökyüzüne açılan mağara ağzı: arka duvar düz bir çizgiyle bitmez, yukarı doğru basamak basamak açılır.
            /// top: geçişin en üstü, fade: geçişin yüksekliği.
            /// </summary>
            public void CaveMouth(float xMin, float xMax, float top, float fade)
            {
                const float lip = 2.5f; // ağzın altında duvarın üstüne düşen gölge
                float solidTop = top - fade;
                CaveWall(xMin, xMax, solidTop);
                // Arka duvar bir sahne resmi: saydam şeritlere bölününce kayıp çizgili görünüyordu. Onun yerine
                // gökyüzü aşağı doğru kararır, duvar da bu karanlığın altından açılır.
                float cx = (xMin + xMax) / 2f + OriginX;
                MouthShade(cx, top, xMax - xMin, fade, false);
                MouthShade(cx, solidTop, xMax - xMin, lip, true);
            }

            // Basamaklı karanlık geçişi. Düz: üstü saydam, altı koyu. Ters: tepesi koyu, aşağı doğru söner.
            void MouthShade(float centerX, float edgeY, float width, float height, bool downward)
            {
                var sr = new GameObject(Name("MagaraAgzi")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(geometry);
                sr.sprite = pitSprite;
                sr.sortingOrder = downward ? -39 : -40;
                Vector2 unit = pitSprite.bounds.size;
                sr.transform.localScale = new Vector3(width / unit.x, height / unit.y, 1f);
                // Görselin pivotu üst kenarda; ters çevrilince pivot alt kenara geçer.
                sr.transform.position = new Vector3(centerX, downward ? edgeY - height : edgeY, 0f);
                if (downward)
                    sr.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
            }

            /// <summary>
            /// Tünel kapısı: içerinin karanlığı dışarı doğru basamak basamak açılır, düz çizgiyle gökyüzüne geçilmez.
            /// outerX: tünelin dış ağzı, side: dışarının yönü (1 sağ, -1 sol), length: geçişin uzunluğu.
            /// </summary>
            public void DoorFade(float outerX, int side, float length, float yMin, float yMax)
            {
                float outer = outerX + OriginX, inner = outer - side * length;
                indoors.Add((Mathf.Min(inner, outer) - 1f, Mathf.Max(inner, outer) + 0.5f));
                doorFades.Add((outer, side, length, yMin, yMax));
            }

            readonly List<(float outer, int side, float length, float yMin, float yMax)> doorFades = new List<(float, int, float, float, float)>();
            static Sprite softFadeSprite;

            /// <summary>
            /// Tünel ağızlarının karanlık geçişini çizer (DressCaveWalls'tan, bütün duvarlar bilinince). Geçiş, tünelin
            /// arka duvarının bittiği yerde tümüyle koyu başlar ve ağza doğru yumuşakça söner: duvarın kenarında
            /// gökyüzü birden belirmez.
            /// </summary>
            void DrawDoorFades()
            {
                softFadeSprite = softFadeSprite != null ? softFadeSprite : PlaceholderArt.SoftFade();
                foreach (var f in doorFades)
                {
                    float inner = f.outer - f.side * f.length;
                    // Ağza en yakın duvar kenarı (ağızla tasarlanan iç uç arasında): geçiş tam oradan başlar.
                    foreach (var w in walls.Where(w => w.bottom <= f.yMax && w.top >= f.yMin))
                    {
                        float edge = f.side > 0 ? w.xMax : w.xMin;
                        bool between = f.side > 0 ? edge > inner - 1f && edge < f.outer : edge < inner + 1f && edge > f.outer;
                        if (between)
                            inner = f.side > 0 ? Mathf.Max(inner, edge) : Mathf.Min(inner, edge);
                    }
                    float length = Mathf.Abs(f.outer - inner);
                    if (length < 0.5f)
                        continue;
                    var sr = new GameObject(Name("KapiGecisi")).AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(geometry);
                    sr.transform.position = new Vector3(f.outer, (f.yMin + f.yMax) / 2f, 0f);
                    sr.transform.rotation = Quaternion.Euler(0f, 0f, f.side > 0 ? -90f : 90f); // saydam ucu dışarı baksın
                    sr.sprite = softFadeSprite;
                    sr.sortingOrder = -39;
                    Vector2 unit = softFadeSprite.bounds.size;
                    sr.transform.localScale = new Vector3((f.yMax - f.yMin) / unit.x, length / unit.y, 1f);
                }
            }

            /// <summary>
            /// Duvardan çıkan kaya rafı: kutu gibi değil, duvara yaklaştıkça kalınlaşan bir çıkıntı. Çarpışması düz Slab'dır,
            /// altındaki kademeler ve pürüzlü uç yalnızca görsel. wallSide: rafın yaslandığı duvarın yönü (-1 sol, 1 sağ).
            /// </summary>
            public void Shelf(float xMin, float xMax, float top, float thickness, int wallSide, bool register = false)
            {
                Slab(xMin, xMax, top, thickness, register, fringe: false);
                xMin += OriginX;
                xMax += OriginX;
                float width = xMax - xMin;
                float wallX = wallSide < 0 ? xMin : xMax;
                float freeX = wallSide < 0 ? xMax : xMin;
                CliffEdge(freeX, top, -wallSide, 3, top - thickness - 0.15f);

                float y = top - thickness;
                foreach ((float reach, float depth) in new[] { (0.72f, 0.5f), (0.42f, 0.45f) })
                {
                    float near = wallX, far = wallX - wallSide * width * reach;
                    float a = Mathf.Min(near, far), b = Mathf.Max(near, far);
                    SpriteRenderer belly = TiledArt(geometry, Name("RafKarni"), LayerArt(DeepArt), new Vector2((a + b) / 2f, y),
                        new Vector2(b - a, depth), 2);
                    Fringe(belly.transform, a, b, y - depth);
                    CliffEdge(far, y, -wallSide, 3, y - depth - 0.1f);
                    y -= depth;
                }
                Rubble(wallX, top, -wallSide); // duvar dibinde taşlar: birleşim yeri görünmesin
            }

            /// <summary>Yer altı tabanı: dibe kadar katı kaya. Yanlarına Gila yapışıp tırmanabilir.</summary>
            public void CaveFloor(float xMin, float xMax, float top)
            {
                caveFloors.Add((xMin + OriginX, xMax + OriginX, top));
                Slab(xMin, xMax, top, top - GroundBottom, register: true);
            }

            /// <summary>
            /// Kaya kütlesinin dik yüzü: toprak katmanlarını kesen çerçeveli kenar (cetvelle kesilmiş görünmesin).
            /// Görsel kütlenin içine doğru uzanır, yüzü tam x'te. side: yüzün baktığı yön. Yalnızca görsel.
            /// </summary>
            public void RockEdge(float x, float yTop, float yBottom, int side) =>
                // Çerçeveli düz şerit (mg_kenar) cetvelle kesilmiş gibi duruyordu: artık DressExposedSides kütlelerin açık
                // yüzlerini pürüzlü yamaçla örter (üstte omuz, altta yuvarlak köşe). İstek, kütleden çıkarılamayan
                // bir kenar kalırsa diye saklanır.
                edgeRequests.Add((x + OriginX, side, yBottom, yTop));

            /// <summary>
            /// RockEdge'in pürüzlü karşılığı: çerçeveli düz kenar yerine yamaç görseli, kenar boyunca girintili çıkıntılı.
            /// Göz önündeki ince duvarlarda (iki yüzü birden görünen kaya sütunu) cetvelle kesilmiş gibi durmasın diye.
            /// shape: Top → üstü omuzla biter (üstünde yürünen kütle), Bottom → alt köşesi yuvarlak (tavandan sarkan kütle),
            /// None → yalnız yüz (üstü/altı başka bir şeyle örtülü). Yalnızca görsel.
            /// </summary>
            public void RoughFace(float x, float yTop, float yBottom, int side, FaceCap shape)
            {
                x += OriginX;
                switch (shape)
                {
                    case FaceCap.Top:
                        CliffEdge(x, yTop, side, 3, yBottom);
                        break;
                    case FaceCap.Bottom:
                        HangingEdge(x, yBottom, yTop, side);
                        break;
                    default:
                        Sprite face = LayerArt("zemin_yamac");
                        TiledArt(geometry, Name("Yamac"), face, new Vector2(x - side * 0.375f, yTop),
                            new Vector2(face.bounds.size.x, yTop - yBottom), 3).flipX = side > 0;
                        faces.Add((x, side, yBottom, yTop));
                        break;
                }
            }

            public enum FaceCap { None, Top, Bottom }

            /// <summary>Tavandan sarkan kütlenin yanı: yamacın omzu ters çevrilip alt köşeye, yüzü üstüne. Yalnızca görsel.</summary>
            void HangingEdge(float x, float yBottom, float yTop, int side)
            {
                const float faceOffset = 0.375f;
                Sprite face = LayerArt("zemin_yamac"), cap = LayerArt("zemin_yamac_ust");
                float capHeight = cap.bounds.size.y;
                var position = new Vector2(x - side * faceOffset, yBottom);

                var capSr = new GameObject(Name("TavanKosesi")).AddComponent<SpriteRenderer>();
                capSr.transform.SetParent(geometry);
                capSr.transform.position = position;
                capSr.sprite = cap;
                capSr.flipX = side > 0;
                capSr.flipY = true;
                capSr.sortingOrder = 3;

                float faceBottom = yBottom + capHeight;
                if (yTop > faceBottom)
                {
                    SpriteRenderer sr = TiledArt(geometry, Name("TavanYuzu"), face, new Vector2(position.x, yTop),
                        new Vector2(face.bounds.size.x, yTop - faceBottom), 3);
                    sr.flipX = side > 0;
                }
                faces.Add((x, side, yBottom, Mathf.Max(yTop, faceBottom)));
            }

            /// <summary>
            /// Bütün katı gövdelerin (zemin, döşeme, kaya kütlesi) açıkta kalan yan yüzlerini bulur ve pürüzlü yamaçla örter:
            /// hiçbir yerde cetvelle kesilmiş dik kenar kalmasın. Yüzü komşu bir gövde ya da daha önce çizilmiş bir yüz
            /// örtüyorsa dokunmaz. Üstünde yürünen gövdenin yüzü omuzla, tavandan sarkanınki yuvarlak köşeyle biter.
            /// Sahte kayaların yüzleri kayanın çocuğudur: oyuncu girince onunla birlikte saydamlaşır. Yalnızca görsel.
            /// </summary>
            public void DressExposedSides()
            {
                const float eps = 0.05f, minLength = 0.45f;
                var solids = grounds.Select(g => (g.xMin, g.xMax, bottom: GroundBottom, g.top, hangs: false, parent: geometry, order: 3))
                    .Concat(slabs.Select(s => (s.xMin, s.xMax, s.bottom, s.top, hangs: true, parent: geometry, order: 3)))
                    .Concat(rockMasses.Select(r => (r.xMin, r.xMax, bottom: r.yMin, top: r.yMax, hangs: true, parent: geometry, order: 3)))
                    .Concat(secretRocks.Select(r => (r.xMin, r.xMax, bottom: r.yMin, top: r.yMax, hangs: true, parent: r.rock, order: SecretOrder + 1)))
                    .ToList();

                List<(float a, float b)> Exposed(float x, int side, float bottom, float top, int self)
                {
                    var open = new List<(float a, float b)> { (bottom, top) };
                    for (int i = 0; i < solids.Count; i++)
                    {
                        var s = solids[i];
                        if (i == self)
                            continue;
                        // Yüzün dışına taşan komşu: o aralıkta yüz görünmez (içerideki aynı kenarlı gövde sayılmaz).
                        bool outside = side < 0 ? s.xMin < x - eps && s.xMax >= x - eps : s.xMax > x + eps && s.xMin <= x + eps;
                        if (outside)
                            open = Subtract(open, s.bottom, s.top);
                    }
                    foreach (var f in faces.Where(f => f.side == side && Mathf.Abs(f.x - x) < eps))
                        open = Subtract(open, f.yMin, f.yMax);
                    return open.Where(o => o.b - o.a >= minLength).ToList();
                }

                for (int i = 0; i < solids.Count; i++)
                {
                    var r = solids[i];
                    // Oyulmuş kayanın (labirent) parçaları süslenmez: deliklerin ve şaftların kenarındaki yamaç koridorun
                    // ortasında duvar varmış gibi duruyordu. Komşu yüzleri örtmeye yine devam ederler.
                    if (carvedSlabs.Contains((r.xMin, r.xMax, r.bottom, r.top)))
                        continue;
                    foreach (int side in new[] { -1, 1 })
                    {
                        float x = side < 0 ? r.xMin : r.xMax;
                        if (r.parent == geometry && boundaries.Any(b => Mathf.Abs(x - b) < eps || Mathf.Abs(x - (b + 1f)) < eps))
                            continue; // levelin ucundaki dağ duvarı (DressBoundaries)
                        foreach (var (a, b) in Exposed(x, side, r.bottom, r.top, i))
                        {
                            // Omuz: gövdenin tepesi açıkta (üstüne başka gövde oturmuyor). Köşe: tavandan sarkan gövdenin altı.
                            bool topCap = b >= r.top - eps && !solids.Any(s => Mathf.Abs(s.bottom - r.top) < eps && s.xMin < x + 0.5f && s.xMax > x - 0.5f);
                            bool bottomCap = r.hangs && a <= r.bottom + eps && !solids.Any(s => Mathf.Abs(s.top - r.bottom) < eps && s.xMin < x + 0.5f && s.xMax > x - 0.5f);
                            if (StoneSides.Any(t => t.Contains(new Vector2(x, (a + b) / 2f))))
                                continue; // taş kenarı level tanımı çiziyor (StoneEdge)
                            DrawFace(r.parent, x, a, b, side, topCap, bottomCap, r.order);
                        }
                    }
                }

                // Kütleden çıkarılamayan RockEdge istekleri (kenar başka bir şeyin üstünde): düz yüzle örtülür.
                foreach (var e in edgeRequests)
                {
                    var open = new List<(float a, float b)> { (e.yMin, e.yMax) };
                    foreach (var f in faces.Where(f => f.side == e.side && Mathf.Abs(f.x - e.x) < eps).ToList())
                        open = Subtract(open, f.yMin, f.yMax);
                    foreach (var (a, b) in open.Where(o => o.b - o.a >= minLength).ToList())
                        DrawFace(geometry, e.x, a, b, e.side, false, false, 3);
                }
            }

            /// <summary>Aralık listesinden [cutMin, cutMax] çıkarılır.</summary>
            static List<(float a, float b)> Subtract(List<(float a, float b)> spans, float cutMin, float cutMax)
            {
                var result = new List<(float a, float b)>();
                foreach (var (a, b) in spans)
                {
                    if (cutMax <= a || cutMin >= b)
                    {
                        result.Add((a, b));
                        continue;
                    }
                    if (cutMin > a)
                        result.Add((a, cutMin));
                    if (cutMax < b)
                        result.Add((cutMax, b));
                }
                return result;
            }

            /// <summary>Pürüzlü yamaç yüzü: istenirse üstü omuzla, altı yuvarlak köşeyle biter. x yüzün kendisi.</summary>
            void DrawFace(Transform parent, float x, float a, float b, int side, bool topCap, bool bottomCap, int order)
            {
                const float faceOffset = 0.375f;
                Sprite face = LayerArt("zemin_yamac"), cap = LayerArt("zemin_yamac_ust");
                float capHeight = cap.bounds.size.y;
                if (b - a < capHeight * (topCap && bottomCap ? 2f : 1f) + 0.1f)
                    topCap = bottomCap = false; // kısa yüze iki uç sığmaz
                float px = x - side * faceOffset;
                float faceTop = b, faceBottom = a;
                if (topCap)
                {
                    var capSr = new GameObject(Name("YamacUst")).AddComponent<SpriteRenderer>();
                    capSr.transform.SetParent(parent);
                    capSr.transform.position = new Vector2(px, b);
                    capSr.sprite = cap;
                    capSr.flipX = side > 0;
                    capSr.sortingOrder = order;
                    faceTop = b - capHeight;
                }
                if (bottomCap)
                {
                    var capSr = new GameObject(Name("TavanKosesi")).AddComponent<SpriteRenderer>();
                    capSr.transform.SetParent(parent);
                    capSr.transform.position = new Vector2(px, a);
                    capSr.sprite = cap;
                    capSr.flipX = side > 0;
                    capSr.flipY = true;
                    capSr.sortingOrder = order;
                    faceBottom = a + capHeight;
                }
                if (faceTop > faceBottom)
                    TiledArt(parent, Name("Yamac"), face, new Vector2(px, faceTop), new Vector2(face.bounds.size.x, faceTop - faceBottom), order)
                        .flipX = side > 0;
                faces.Add((x, side, a, b));
            }

            /// <summary>Yer altı uçurumu: dipsiz görünsün diye arka duvarın önüne karanlık koyar.</summary>
            public void Chasm(float xMin, float xMax, float top)
            {
                Pit(xMin + OriginX, xMax + OriginX, top - 0.05f, -35);
                PitKillZone(xMin + OriginX, xMax + OriginX, top);
            }

            /// <summary>
            /// Tavan ve dış cephe: katı kaya, Default katmanında. Gila çarpar ama yapışıp tırmanamaz;
            /// böylece mesanın üstüne çıkılıp katlar atlanamaz. Alt kenarından saçak sarkar.
            /// </summary>
            /// <param name="climbable">true: zemin katmanında, yüzlerine yapışılıp tırmanılır (yamaçtan sarkan kaya çıkıntısı).</param>
            public void RockMass(float xMin, float xMax, float yMin, float yMax, bool climbable = false)
            {
                bool temple = TempleAt != null && TempleAt((xMin + xMax) / 2f, (yMin + yMax) / 2f);
                xMin += OriginX;
                xMax += OriginX;
                var size = new Vector2(xMax - xMin, yMax - yMin);
                if (temple)
                {
                    SpriteRenderer stone = TempleBody(Name("TapinakTas"), xMin, xMax, yMin, yMax, 2, top: true, bottom: true, sky: false);
                    if (climbable)
                        stone.gameObject.layer = ctx.GroundLayer;
                    var box = stone.gameObject.AddComponent<BoxCollider2D>();
                    box.size = size;
                    box.offset = new Vector2(0f, -size.y / 2f);
                    rockMasses.Add((xMin, xMax, yMin, yMax));
                    rockObjects[(xMin, xMax, yMin, yMax)] = stone.transform;
                    return;
                }
                SpriteRenderer sr = TiledArt(geometry, Name("Kaya"), LayerArt(DeepArt),
                    new Vector2((xMin + xMax) / 2f, yMax), size, 2);
                if (climbable)
                    sr.gameObject.layer = ctx.GroundLayer;
                var col = sr.gameObject.AddComponent<BoxCollider2D>();
                col.size = size;
                col.offset = new Vector2(0f, -size.y / 2f);
                // Altı taş kuşakla örtülen kütle (NoFringe): katmanlı alt yüz ve saçak çizilmez
                if (!NoFringe.Any(r => r.Contains(new Vector2((xMin + xMax) / 2f, yMin + 0.25f))))
                {
                    Underside(sr.transform, xMin, xMax, yMin, size.y, 2);
                    Fringe(sr.transform, xMin, xMax, yMin);
                }
                rockMasses.Add((xMin, xMax, yMin, yMax));
                rockObjects[(xMin, xMax, yMin, yMax)] = sr.transform;
            }

            /// <summary>
            /// Bu bölge tapınak taşı mı (yerel x, dünya y): Slab ve RockMass toprak yerine Mısır tapınağı taşıyla çizilir
            /// (Kuru Vaha). Boşsa her yer toprak.
            /// </summary>
            public System.Func<float, float, bool> TempleAt;

            /// <summary>Bu nokta açık hava mı (yerel x, dünya y): tapınak taşının gökyüzüne bakan üstüne kum/toprak katmanı gelir.</summary>
            public System.Func<float, float, bool> SkyAt;

            /// <summary>
            /// Tapınak taşı gövdesi (tools/gemini_vaha_isle.py misir_*): oturtulmuş kumtaşı blok dolgu; üstü açıksa taş
            /// zemin kenarı (gökyüzüne bakıyorsa toprak/kum katmanı: tapınak kumun altında), altı açıksa hiyeroglifli
            /// tavan şeridi. Koordinatlar dünya. Yalnızca görsel; çarpışmayı çağıran kurar.
            /// </summary>
            SpriteRenderer TempleBody(string name, float xMin, float xMax, float yMin, float yMax, int order, bool top, bool bottom, bool sky)
            {
                Sprite fill = TestSceneBuilder.Prop("misir_dolgu"), floorArt = TestSceneBuilder.Prop("misir_zemin"),
                    ceilingArt = TestSceneBuilder.Prop("misir_tavan");
                var size = new Vector2(xMax - xMin, yMax - yMin);
                var sr = new GameObject(name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(geometry);
                sr.transform.position = new Vector3((xMin + xMax) / 2f, yMax, 0f);
                sr.sprite = fill;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = size;
                sr.sortingOrder = order;
                sr.gameObject.layer = ctx.GroundLayer;
                // Dolgu tek parça (TempleFill, dünyaya hizalı): parçalar arasında blok deseni kaymasın. Bu gövde
                // yalnız maskesini koyar, dolgu maskelerin içinde görünür.
                sr.sprite = null;
                if (fill != null && TempleFillArea.width > 0f)
                {
                    EnsureTempleFill(fill);
                    var mask = new GameObject("TasMaskesi").AddComponent<SpriteMask>();
                    mask.transform.SetParent(sr.transform);
                    mask.sprite = ctx.Solid;
                    Vector2 unit = ctx.Solid.bounds.size;
                    mask.transform.localScale = new Vector3(size.x / unit.x, size.y / unit.y, 1f);
                    mask.transform.position = new Vector3((xMin + xMax) / 2f, (yMin + yMax) / 2f, 0f);
                    mask.isCustomRangeActive = true; // yalnız dolguyu açar (kapının maskeli yarılarını etkilemesin)
                    mask.backSortingOrder = TempleFillOrder - 1;
                    mask.frontSortingOrder = TempleFillOrder;
                }
                if (bottom && ceilingArt != null)
                {
                    float h = Mathf.Min(ceilingArt.bounds.size.y, size.y);
                    Strip(sr.transform, "TavanSeridi", ceilingArt, xMin, xMax, yMin, yMin + h, order + 1);
                }
                if (top && sky)
                {
                    // Gökyüzüne bakan üst: toprak katmanı ve pürüzlü kenar, altından taş başlar (tapınak kumun altında)
                    Sprite soil = LayerArt(SoilArt), rim = LayerArt(RimArt);
                    float h = Mathf.Min(size.y, soil.bounds.size.y);
                    TiledArt(sr.transform, "Kum", soil, new Vector2((xMin + xMax) / 2f, yMax), new Vector2(size.x, h), order + 1);
                    TiledArt(sr.transform, "Kenar", rim, new Vector2((xMin + xMax) / 2f, yMax + RimRise), new Vector2(size.x, rim.bounds.size.y), order + 2);
                }
                else if (top && floorArt != null)
                {
                    float h = Mathf.Min(floorArt.bounds.size.y, size.y);
                    Strip(sr.transform, "ZeminSeridi", floorArt, xMin, xMax, yMax - h + 2f / 32f, yMax + 2f / 32f, order + 1);
                }
                return sr;
            }

            /// <summary>Bu alanlarda (dünya x ve y) gövdenin yan yüzü toprak yamaçla örtülmez: taş kenarı level çizer.</summary>
            public readonly List<Rect> StoneSides = new List<Rect>();

            /// <summary>Bu alanlarda (dünya x ve y) döşemenin ve kaya kütlesinin altından toprak saçağı sarkmaz.</summary>
            public readonly List<Rect> NoFringe = new List<Rect>();

            /// <summary>Tapınak taşı dolgusunun kapladığı alan (yerel x, dünya y); TempleAt ile birlikte verilir.</summary>
            public Rect TempleFillArea;

            const int TempleFillOrder = 1;
            SpriteRenderer templeFill;

            void EnsureTempleFill(Sprite fill)
            {
                if (templeFill != null)
                    return;
                Rect a = TempleFillArea;
                templeFill = Strip(geometry, Name("TapinakDolgu"), fill, a.xMin + OriginX, a.xMax + OriginX, a.yMin, a.yMax, TempleFillOrder);
                templeFill.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            }

            /// <summary>Alt orta pivotlu (Props) bir görseli x0..x1 / y0..y1 alanına döşer.</summary>
            static SpriteRenderer Strip(Transform parent, string name, Sprite sprite, float x0, float x1, float y0, float y1, int order)
            {
                var sr = new GameObject(name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(parent);
                sr.transform.position = new Vector3((x0 + x1) / 2f, y0, 0f);
                sr.sprite = sprite;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(x1 - x0, y1 - y0);
                sr.sortingOrder = order;
                return sr;
            }

            /// <summary>Tavanın alt yüzü: katmanlı toprak ters çevrilir, açık kenarı aşağı, odaya bakar.</summary>
            static void Underside(Transform parent, float xMin, float xMax, float yMin, float depth, int order)
            {
                Sprite soil = LayerArt(SoilArt);
                float height = Mathf.Min(depth, soil.bounds.size.y);
                // Üstten pivotlu görsel ters çevrilince pivotun üstüne uzanır: alt kenara konur.
                SpriteRenderer sr = TiledArt(parent, "AltYuz", soil, new Vector2((xMin + xMax) / 2f, yMin), new Vector2(xMax - xMin, height), order);
                sr.flipY = true;
                sr.transform.position += Vector3.back * 0.01f; // aynı sıradaki kaya dolgusunun önünde
            }

            static void Fringe(Transform parent, float xMin, float xMax, float y)
            {
                Sprite s = LayerArt(FringeArt);
                TiledArt(parent, "Sacak", s, new Vector2((xMin + xMax) / 2f, y), new Vector2(xMax - xMin, s.bounds.size.y), 2);
            }

            /// <summary>
            /// Yürünen kaya/toprak gövdesi: topraklı kenar, altında bir kez katmanlı toprak, daha derini taşlı toprak.
            /// Çarpışma ayrı kurulur; bu yalnızca görsel. order: gövdenin çizim sırası (kenar bir üstte).
            /// </summary>
            static SpriteRenderer SoilBody(Transform parent, string name, Vector2 topCenter, Vector2 size, int order)
            {
                Sprite soil = LayerArt(SoilArt), deep = LayerArt(DeepArt), rim = LayerArt(RimArt);
                float soilHeight = Mathf.Min(size.y, soil.bounds.size.y);
                SpriteRenderer body = TiledArt(parent, name, soil, topCenter, new Vector2(size.x, soilHeight), order);
                if (size.y > soilHeight)
                    TiledArt(body.transform, "Derin", deep, topCenter + Vector2.down * soilHeight, new Vector2(size.x, size.y - soilHeight), order);
                // Pürüzlü kenarın taşları çarpışma çizgisinin biraz üstüne taşar (aracın yazdığı yüzey satırı).
                TiledArt(body.transform, "Kenar", rim, topCenter + Vector2.up * RimRise, new Vector2(size.x, rim.bounds.size.y), order + 1);
                return body;
            }

            const float RimRise = 3f / 32f;

            /// <summary>
            /// Yan yana iki tavan farklı yükseklikte bitiyorsa aşağı sarkanın yanına pürüzlü bir kaya yüzü ve yuvarlak
            /// bir alt köşe koyar: katmanlı alt yüz ve sarkıtlar cetvelle kesilmiş gibi bitmesin. Yalnızca görsel.
            /// </summary>
            public void DressCeilings()
            {
                const float eps = 0.05f, minStep = 0.6f;
                foreach (var a in rockMasses)
                {
                    foreach (int side in new[] { -1, 1 })
                    {
                        float x = side < 0 ? a.xMin : a.xMax;
                        var neighbours = rockMasses.Where(b => !b.Equals(a) && Mathf.Abs((side < 0 ? b.xMax : b.xMin) - x) < eps
                            && b.yMin > a.yMin + minStep && b.yMin < a.yMax).ToList();
                        if (neighbours.Count == 0)
                            continue;
                        // Basamağı sahte kaya dolduruyor: köşe çizilirse gizli oda ele verilir.
                        if (secretRocks.Any(s => Mathf.Abs((side < 0 ? s.xMax : s.xMin) - x) < eps && s.yMin <= a.yMin + eps))
                            continue;
                        float top = neighbours.Min(b => b.yMin) + 0.4f; // komşunun sarkıtlarının arkasından başlar
                        HangingEdge(x, a.yMin, top, side);
                    }
                }
            }

            /// <summary>
            /// Kat döşemesi: üstünde yürünür, aynı zamanda alt katın tavanıdır (altından geçilemez).
            /// register: level akışının parçası, menzil kontrolünde yüzey sayılır.
            /// </summary>
            /// <param name="climbable">false: yanına yapışılmaz (parkur rafı: ucundan tutunup kestirilmesin).</param>
            /// <param name="surface">false: üstü başka kayaya gömülü (oyulmuş kayanın iç parçası): topraklı kenar ve
            /// katmanlı toprak çizilmez, yalnız derin kaya.</param>
            public void Slab(float xMin, float xMax, float top, float thickness = 1f, bool register = false, bool fringe = true,
                bool climbable = true, bool surface = true)
            {
                if (TempleAt != null)
                {
                    // Tapınak sınırını geçen döşeme ikiye bölünür: bir yanı toprak, öbürü taş
                    float midY = top - thickness / 2f;
                    bool first = TempleAt(xMin + 0.25f, midY);
                    for (float cut = xMin + 0.5f; cut < xMax - 0.01f; cut += 0.5f)
                        if (TempleAt(cut + 0.25f, midY) != first)
                        {
                            Slab(xMin, cut, top, thickness, register, fringe, climbable, surface);
                            Slab(cut, xMax, top, thickness, register, fringe, climbable, surface);
                            return;
                        }
                }
                if (fringe && NoFringe.Any(r => r.Contains(new Vector2((xMin + xMax) / 2f + OriginX, top - thickness / 2f))))
                    fringe = false;
                bool temple = TempleAt != null && TempleAt((xMin + xMax) / 2f, top - thickness / 2f);
                bool sky = surface && SkyAt != null && SkyAt((xMin + xMax) / 2f, top + 0.25f);
                xMin += OriginX;
                xMax += OriginX;
                var size = new Vector2(xMax - xMin, thickness);
                var center = new Vector2((xMin + xMax) / 2f, top);
                SpriteRenderer sr = temple ? TempleBody(Name("TapinakTas"), xMin, xMax, top - thickness, top, 1, surface, fringe, sky)
                    : surface ? SoilBody(geometry, Name("Doseme"), center, size, 1)
                    : TiledArt(geometry, Name("Kaya"), LayerArt(DeepArt), center, size, 1);
                if (temple)
                    fringe = false; // tapınak taşının alt kenarı TempleBody'de (hiyeroglifli şerit)
                sr.gameObject.layer = ctx.GroundLayer;
                var col = sr.gameObject.AddComponent<BoxCollider2D>();
                col.size = size;
                col.offset = new Vector2(0f, -thickness / 2f);
                if (fringe)
                    Fringe(sr.transform, xMin, xMax, top - thickness);
                if (register)
                    platforms.Add((xMin, xMax, top));
                if (!climbable)
                    sr.gameObject.AddComponent<NoClimbSurface>();
                slabs.Add((xMin, xMax, top - thickness, top));
            }

            /// <summary>
            /// Tek yönlü collider: alttan ve yandan geçilir, üstüne inilir, S + Space ile aşağı inilir.
            /// </summary>
            static void AddOneWayCollider(GameObject go, float width, float thickness, Vector2 offset)
            {
                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(width, thickness);
                col.offset = offset;
                col.usedByEffector = true;
                var effector = go.AddComponent<PlatformEffector2D>();
                effector.useOneWay = true;
                effector.surfaceArc = 170f;
                effector.useSideFriction = false;
                effector.useSideBounce = false;
            }

            /// <summary>Geçirgen platform türleri (plat_*); level tanımı kendi temasını seçer. Yakındaki çıkıntılar aynı türü alır.</summary>
            public string[] LedgeStyles = { "plat_kok", "plat_cakil", "plat_tas" };

            // Platform görselinde yürünen yüzeyin tepeden uzaklığı (piksel): otlar ve taşlar çarpışma çizgisinin üstüne taşar.
            // Değerler tools/platform_paketi_isle.py çıktısı.
            static readonly Dictionary<string, int> LedgeSurfaces = new Dictionary<string, int>
            {
                { "plat_tahta", 1 }, { "plat_sarmasik", 7 }, { "plat_izgara", 2 }, { "plat_kok", 3 },
                { "plat_tas", 3 }, { "plat_bitki", 6 }, { "plat_cakil", 4 },
            };

            /// <summary>Geçirgen çıkıntı: alttan zıplayarak geçilen, S + Space ile inilen tek yönlü platform.</summary>
            public void Ledge(float xMin, float xMax, float top, bool register = false, string style = null)
            {
                xMin += OriginX;
                xMax += OriginX;
                if (register)
                    platforms.Add((xMin, xMax, top));
                // 30 birimlik bölgeler aynı türü alır: bir odadaki çıkıntılar birbirine benzer, odadan odaya değişir.
                style ??= LedgeStyles[Mathf.Abs(Mathf.FloorToInt(xMin / 30f)) % LedgeStyles.Length];
                Sprite s = LayerArt(style);
                float rise = (LedgeSurfaces.TryGetValue(style, out int px) ? px : 0) / 32f;
                SpriteRenderer sr = TiledArt(geometry, Name("Cikinti"), s, new Vector2((xMin + xMax) / 2f, top + rise),
                    new Vector2(xMax - xMin, s.bounds.size.y), 1);
                sr.gameObject.layer = ctx.GroundLayer;
                AddOneWayCollider(sr.gameObject, xMax - xMin, 0.3f, new Vector2(0f, -rise - 0.15f));
            }

            /// <summary>Otomatik testteki botun sırayla gideceği noktalar: x, y, x, y...</summary>
            public void Route(params float[] xy)
            {
                var root = new GameObject("BotRota").transform;
                for (int i = 0; i + 1 < xy.Length; i += 2)
                {
                    var point = new GameObject((i / 2).ToString()).transform;
                    point.SetParent(root);
                    point.position = new Vector2(xy[i] + OriginX, xy[i + 1]);
                }
            }

            public void Wall(float xMin, float xMax, float yMin, float yMax) =>
                TestSceneBuilder.Block(geometry, Name("Duvar"), xMin + OriginX, xMax + OriginX, yMin, yMax, TestSceneBuilder.Rock, ctx.Tile, ctx.GroundLayer);

            /// <summary>
            /// Level kenarı: yüksek, 1 birim kalın görünmez duvar. Ground katmanında değil (Default), bu yüzden
            /// Gila çarpar ama yapışıp tırmanamaz, tepeden level dışına atlayamaz. Görünüşünü dağ verir.
            /// </summary>
            public void Boundary(float xMin)
            {
                xMin += OriginX;
                var wall = new GameObject(Name("Kenar")).AddComponent<BoxCollider2D>();
                wall.transform.SetParent(geometry);
                wall.transform.position = new Vector2(xMin + 0.5f, (GroundBottom + BoundaryTop) / 2f);
                wall.size = new Vector2(1f, BoundaryTop - GroundBottom);
                boundaries.Add(xMin);
            }

            /// <summary>
            /// Her level kenarının ardına dağ koyar; bitişik zeminin görselini dağın altına uzatır, böylece
            /// toprak katmanları dikişsiz devam eder. Zeminin çarpışması değişmez.
            /// </summary>
            public void DressBoundaries()
            {
                const float eps = 0.01f, rockAheadOfFace = 0.9f, soilWidth = 30f;
                Sprite mountain = LayerArt("dag");
                Vector2 size = mountain.bounds.size;
                foreach (float xMin in boundaries)
                {
                    // Sol kenarda level duvarın sağında, sağ kenarda solunda başlar.
                    var inner = grounds.Where(g => Mathf.Abs(g.xMin - (xMin + 1f)) < eps || Mathf.Abs(g.xMax - xMin) < eps).ToList();
                    bool levelOnRight = inner.Any(g => Mathf.Abs(g.xMin - (xMin + 1f)) < eps);
                    float top = inner[0].top;
                    float face = levelOnRight ? xMin + 1f : xMin;
                    int outward = levelOnRight ? -1 : 1;

                    WidenGroundArt(groundObjects[inner[0]], outward, soilWidth);

                    // Görselin dibindeki kaya yüzün önüne taşar: oyuncu önünden geçer, dekordur.
                    var sr = new GameObject(Name("Dag")).AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(geometry);
                    sr.transform.position = new Vector2(face + outward * (size.x / 2f - rockAheadOfFace), top + size.y - 0.06f);
                    sr.sprite = mountain;
                    sr.flipX = outward > 0;
                    sr.sortingOrder = 2;

                    ShotPoints.Add(new Vector2(face - outward * 5f, top + 1.5f));
                }
            }

            static void WidenGroundArt(Transform ground, int outward, float width)
            {
                var col = ground.GetComponent<BoxCollider2D>();
                col.offset -= new Vector2(outward * width / 2f, 0f);
                ground.position += new Vector3(outward * width / 2f, 0f, 0f);
                foreach (SpriteRenderer sr in ground.GetComponentsInChildren<SpriteRenderer>())
                    sr.size += new Vector2(width, 0f);
            }

            public void Platform(float centerX, float top, string sprite)
            {
                centerX += OriginX;
                var surface = Surface(sprite);
                TestSceneBuilder.PropPlatform(geometry, Name("Platform"), centerX, top, sprite, ctx.Tile, ctx.GroundLayer,
                    surfaceDepth: surface.depth, widthFactor: surface.width);
                Sprite s = TestSceneBuilder.Prop(sprite);
                float half = s != null ? s.bounds.size.x / 2f : 1.5f;
                platforms.Add((centerX - half, centerX + half, top));
                airPlatforms.Add((centerX - half, centerX + half, top));
            }

            // Havada duran platformlar (sabit ve hareketli): yanlarındaki uçurumlara tutunulmasın diye.
            readonly List<(float xMin, float xMax, float top)> airPlatforms = new List<(float, float, float)>();

            /// <summary>
            /// Havadaki bir platformdan atlanarak varılan zeminin yüzüne yapışılmaz: platformu kaçıran oyuncu
            /// uçurumun kenarına tutunup tırmanarak geçişi kestiremesin, düşsün. Platformun kenarı zeminin
            /// yüzüne reach kadar yakınsa (iki yönde de) o zemin tırmanılmaz olur. Tüm level tanımlandıktan sonra çağrılır.
            /// </summary>
            public void BlockClimbNearPlatforms()
            {
                const float reach = 8f;
                foreach (var g in grounds)
                {
                    if (unclimbable.Contains(g))
                        continue;
                    bool approached = airPlatforms.Any(p =>
                        (p.xMax <= g.xMin + 0.5f && g.xMin - p.xMax <= reach)    // platform solda, zeminin sol yüzü
                        || (p.xMin >= g.xMax - 0.5f && p.xMin - g.xMax <= reach)); // platform sağda, zeminin sağ yüzü
                    if (!approached)
                        continue;
                    groundObjects[g].gameObject.AddComponent<NoClimbSurface>();
                    unclimbable.Add(g);
                }
            }

            // --- Level 2 mekanikleri ---

            // Yürünen yüzey her görselde sprite'ın tepesinde değil: üstteki bitki, korkuluk ya da halat için piksel payı.
            // Değerler: tools/magara_paketi_isle.py çıktısı, gözle düzeltilmiş. width: yürünen genişlik oranı.
            static readonly Dictionary<string, (int depth, float width)> Surfaces = new Dictionary<string, (int, float)>
            {
                { "ada_1", (10, 0.8f) }, { "ada_2", (15, 0.8f) }, { "ada_3", (12, 0.85f) }, { "ada_4", (14, 0.85f) },
                { "tahta_zincir", (5, 0.9f) }, { "tahta_ray", (4, 0.94f) }, { "tahta_tekerlek", (7, 0.9f) },
                { "tahta_kafes", (58, 0.72f) }, { "asansor_kafes", (89, 0.86f) }, { "iskele_kirmizi", (3, 0.9f) }, { "tahta_korkuluk", (11, 0.9f) },
                // Lav gölünün bazalt kayaları (tools/gemini_lav_platform_isle.py): üstte tek sıra siyah çerçeve
                { "lav_bazalt_uzun", (2, 0.92f) }, { "lav_bazalt_orta", (2, 0.92f) }, { "lav_bazalt_kisa", (2, 0.9f) },
                { "lav_kirik_1", (2, 0.85f) }, { "lav_kirik_2", (2, 0.85f) },
                // Akbaba Gölgesi'nin uçan sütunları (tools/gemini_akbaba_sutun_isle.py): üstte kuru ot
                { "akb_ucan_sutun_uzun", (4, 0.85f) }, { "akb_ucan_sutun_kisa", (5, 0.85f) },
            };

            /// <summary>Lavın üstünde duran sağlam bazalt kaya: tek yönlü, alttan zıplanır.</summary>
            public void Basalt(float centerX, float top, string sprite)
            {
                OneWayProp("Bazalt", centerX + OriginX, top, sprite);
                float half = TestSceneBuilder.Prop(sprite).bounds.size.x / 2f;
                platforms.Add((centerX + OriginX - half, centerX + OriginX + half, top));
            }

            /// <summary>
            /// Havada asılı dönen dikey sütun (SpinningColumn): yüzüne yapışan Gila'yı yarım tur dönüp öbür yüzüne
            /// taşır. (centerX, centerY): sütunun ortası, dönüş merkezi.
            /// </summary>
            public void SpinColumn(float centerX, float centerY, string sprite = "akb_donen_sutun")
            {
                float wx = centerX + OriginX;
                Sprite art = TestSceneBuilder.Prop(sprite);
                Vector2 size = art != null ? (Vector2)art.bounds.size : new Vector2(1.25f, 4f);

                var root = new GameObject(Name("DonenSutun"));
                root.transform.SetParent(actors);
                root.transform.position = new Vector2(wx, centerY);

                var body = new GameObject("Govde") { layer = ctx.GroundLayer };
                body.transform.SetParent(root.transform, false);
                var col = body.AddComponent<BoxCollider2D>();
                col.size = new Vector2(size.x * 0.8f, size.y * 0.96f);

                // Görselin kökü sütunun ortasında; sprite alt ortadan pivotlu olduğu için yarım boy aşağıda durur.
                var visual = new GameObject("Gorsel").transform;
                visual.SetParent(body.transform, false);
                var sr = new GameObject("Tas").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(visual, false);
                if (art != null)
                {
                    sr.sprite = art;
                    sr.transform.localPosition = new Vector2(0f, -size.y / 2f);
                }
                else
                {
                    sr.sprite = ctx.Solid;
                    Vector2 unit = ctx.Solid.bounds.size;
                    sr.transform.localScale = new Vector3(size.x / unit.x, size.y / unit.y, 1f);
                    sr.color = new Color32(0x9C, 0x5A, 0x3C, 0xFF);
                }
                sr.sortingOrder = 2;

                root.AddComponent<SpinningColumn>().Configure(body.transform, col, visual);
            }

            /// <summary>
            /// Havada asılı kaya sütunu: üstünde durulur, climbable ise yüzüne yapışılır. Sivri dibi çarpışmaz.
            /// top: yürünen yüzey.
            /// </summary>
            public void FloatingColumn(float centerX, float top, string sprite, bool climbable = true, bool crumbles = false)
            {
                float wx = centerX + OriginX;
                Sprite art = TestSceneBuilder.Prop(sprite);
                Vector2 size = art != null ? (Vector2)art.bounds.size : new Vector2(1.5f, 4f);
                var surface = Surface(sprite);
                float solidHeight = size.y * 0.72f; // sivrilen dibin üstüne kadar
                var go = new GameObject(Name("UcanSutun")) { layer = ctx.GroundLayer };
                go.transform.SetParent(geometry);
                go.transform.position = new Vector2(wx, top + surface.depth - size.y);
                var sr = go.AddComponent<SpriteRenderer>();
                if (art != null)
                    sr.sprite = art;
                else
                {
                    sr.sprite = ctx.Solid;
                    Vector2 unit = ctx.Solid.bounds.size;
                    sr.transform.localScale = new Vector3(size.x / unit.x, size.y / unit.y, 1f);
                    sr.color = new Color32(0x9C, 0x5A, 0x3C, 0xFF);
                }
                sr.sortingOrder = 1;
                var col = go.AddComponent<BoxCollider2D>();
                float scaleY = art != null ? 1f : go.transform.localScale.y;
                col.size = new Vector2(size.x * surface.width / go.transform.localScale.x, solidHeight / scaleY);
                col.offset = new Vector2(0f, (size.y - surface.depth - solidHeight / 2f) / scaleY);
                if (!climbable)
                {
                    go.AddComponent<NoClimbSurface>();
                }
                if (crumbles)
                    go.AddComponent<CrumblingColumn>(); // dokunulunca alttan yukarı dökülür, sonra yerine gelir
                platforms.Add((wx - size.x / 2f, wx + size.x / 2f, top));
            }

            /// <summary>
            /// Menzil kontrolünün bilmediği bir mekanikle geçilen aralık (dönen ya da yapışılan sütunlar):
            /// fromX kenarından toX'e kadarki boşluk uyarı vermez.
            /// </summary>
            public void MechanicPassage(float fromX, float toX) => teleports.Add((fromX + OriginX, toX + OriginX));

            /// <summary>Zeminin tepesini kaplayan dikenli çalı: basan ölür, üstünden süzülerek geçilir.</summary>
            public void ThornTop(float xMin, float xMax, float top)
            {
                float x0 = xMin + OriginX, x1 = xMax + OriginX;
                var random = new System.Random(Mathf.RoundToInt(x0 * 13f + top * 5f));
                for (float x = x0 + 0.4f; x < x1 - 0.2f; x += 0.8f + (float)random.NextDouble() * 0.3f)
                    ThornArt("dikenli_cali", x, top - 0.15f, random.NextDouble() < 0.5, 4, 0.85f);
                DeadlyBox("DikenBolgesi", x0, x1, top - 0.1f, top + 0.7f);
            }

            static (float depth, float width) Surface(string sprite) =>
                Surfaces.TryGetValue(sprite, out var s) ? (s.depth / 32f, s.width) : (0f, 0.94f);

            GameObject OneWayProp(string prefix, float centerX, float top, string sprite)
            {
                var surface = Surface(sprite);
                TestSceneBuilder.PropPlatform(geometry, Name(prefix), centerX, top, sprite, ctx.Tile, ctx.GroundLayer, oneWay: true,
                    surfaceDepth: surface.depth, widthFactor: surface.width);
                return geometry.GetChild(geometry.childCount - 1).gameObject;
            }

            // --- Level 3: gece mekanikleri ---

            /// <summary>Bu level gece: arka plan, ışıklar, vücut ısısı ve ısı çubuğu kurulur.</summary>
            public bool Night;
            public float DawnStartX, DawnEndX;
            /// <summary>Gün batımıyla açılan level: DuskStartX'ten DuskEndX'e kararır (ikisi de 0 ise yok).</summary>
            public float DuskStartX, DuskEndX;

            const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
            static readonly Color FireLight = new Color(1f, 0.62f, 0.3f);
            static readonly Color SpringLight = new Color(1f, 0.55f, 0.28f);
            const int SwingOrder = 3;

            static Material Unlit => AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);

            static Light2D PointLight(Transform parent, Vector2 world, Color color, float radius, float intensity, float flicker = 0f)
            {
                var light = new GameObject("Isik").AddComponent<Light2D>();
                light.transform.SetParent(parent);
                light.transform.position = world;
                light.lightType = Light2D.LightType.Point;
                light.pointLightOuterRadius = radius;
                light.pointLightInnerRadius = radius * 0.2f;
                light.color = color;
                light.intensity = intensity;
                if (flicker > 0f)
                    light.gameObject.AddComponent<LightFlicker>().Configure(flicker);
                return light;
            }

            // Gökyüzünün önünde de görünen ışık halesi: arka plan ışıktan etkilenmediği için ayrıca çizilir.
            void Halo(Transform parent, Vector2 world, Color color, float radius)
            {
                glowSprite = glowSprite != null ? glowSprite : PlaceholderArt.Glow();
                var sr = new GameObject(Name("Hale")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(parent);
                sr.transform.position = world;
                sr.transform.localScale = Vector3.one * (radius * 2f / glowSprite.bounds.size.x);
                sr.sprite = glowSprite;
                sr.sharedMaterial = Unlit;
                sr.color = color;
                sr.sortingOrder = -30;
                sr.gameObject.AddComponent<AmbientGlow>().Configure(1.5f, 0.12f, 0.25f);
            }

            static WarmthSource HeatCircle(Transform parent, Vector2 world, float radius, float rate)
            {
                var go = new GameObject("Isi");
                go.transform.SetParent(parent);
                go.transform.position = world;
                go.AddComponent<CircleCollider2D>().radius = radius;
                var source = go.AddComponent<WarmthSource>();
                source.Configure(rate, false);
                return source;
            }

            /// <summary>Kamp ateşi: taş halka, alev, sıcak ışık. Yanından koşarak geçen bile büyük ölçüde ısınır.</summary>
            public void Fire(float x, float y, float radius = 3.6f)
            {
                Deco("mgr_kamp_ates", x, y);
                Campfire(x + OriginX, y + 0.1f);
                FireGlow(x, y, radius);
            }

            /// <summary>
            /// Çadırlı kamp: çadırın önündeki ateş (yuz_kamp görselinin kendi ateşi) x'te yanar; ısıtır ve aydınlatır.
            /// Ayrı taş halkalı ateş koyulmaz: iki ateş yan yana derinlik hissini bozuyordu.
            /// </summary>
            public void Camp(float fireX, float y, float radius = 3.6f)
            {
                Deco("yuz_kamp", fireX - CampfireOffsetX, y);
                FireGlow(fireX, y, radius);
                float wx = fireX + OriginX;
                bareGround.Add((wx - 0.4f, wx + 0.6f)); // ateşin içine ya da dibine çalı serpilmesin (önde de arkada da)
            }

            /// <summary>Çalı ve taş serpilmeyen aralıklar (dünya x'i).</summary>
            readonly List<(float x0, float x1)> bareGround = new List<(float, float)>();

            void FireGlow(float x, float y, float radius)
            {
                float wx = x + OriginX;
                foreach (var loop in decor.GetComponentsInChildren<DesertGecko.Effects.SpriteLoop>())
                    loop.GetComponent<SpriteRenderer>().sharedMaterial = Unlit; // alev gecede de parlak
                HeatCircle(decor, new Vector2(wx, y + 0.8f), radius, 1.4f);
                PointLight(decor, new Vector2(wx, y + 1f), FireLight, radius * 2.8f, 1.9f, 0.14f);
                Halo(decor, new Vector2(wx, y + 1f), new Color(1f, 0.58f, 0.25f, 0.42f), radius * 1.5f);
            }

            const int AltarFrames = 7; // ates_sunak_1..7 (0 yeni tutuşan kor, döngüye girmez)

            /// <summary>
            /// Ateş sunağı: boynuzlu ahşap direğin tepesinde demir sepette yanan ateş (tools/ates_sunak_isle.py).
            /// Isı noktası ve gecenin uzaktan görünen işareti. Işık ve hale alevin hizasında.
            /// Sepetin ağzı tek yönlü platform: üstüne inilir, alttan içinden geçilir. Üstünde duran her
            /// seferinde yarım kalp yanar ve savrulur; direğe yandan ya da alttan çarpmak can yakmaz.
            /// </summary>
            public void Altar(float x, float y, float heatRadius = 2.6f)
            {
                float wx = x + OriginX;
                var sr = new GameObject(Name("AtesSunagi")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(wx, y - 0.06f, 0f); // direğin dibi toprağa gömülsün
                var frames = new Sprite[AltarFrames];
                for (int i = 0; i < AltarFrames; i++)
                    frames[i] = TestSceneBuilder.Prop("ates_sunak_" + (i + 1));
                sr.sprite = frames[0];
                sr.sortingOrder = -9;
                var loop = sr.gameObject.AddComponent<DesertGecko.Effects.SpriteLoop>();
                var so = new SerializedObject(loop);
                SerializedProperty prop = so.FindProperty("frames");
                prop.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                so.FindProperty("fps").floatValue = 9f;
                so.ApplyModifiedPropertiesWithoutUndo();
                occupied.Add((wx, 0.6f));

                const float FlameY = 1.45f; // sepetteki alevin ortası, direğin dibinden
                HeatCircle(decor, new Vector2(wx, y + 0.8f), heatRadius, 1.2f);
                PointLight(decor, new Vector2(wx, y + FlameY), FireLight, heatRadius * 2.8f, 1.8f, 0.12f);
                Halo(decor, new Vector2(wx, y + FlameY), new Color(1f, 0.58f, 0.25f, 0.38f), heatRadius * 1.3f);
                // Sepetin ağzı: üstüne basılır. Tepesindeki alev yalnız üstte durana değer.
                const float RimY = 1.32f, RimWidth = 0.7f;
                var rim = new GameObject(Name("SunakTepe")) { layer = ctx.GroundLayer };
                rim.transform.SetParent(geometry);
                rim.transform.position = new Vector3(wx, y + RimY, 0f);
                AddOneWayCollider(rim, RimWidth, 0.2f, new Vector2(0f, -0.1f));

                GameObject flame = FlameHazard(wx, y + RimY - 0.1f, new Vector2(RimWidth + 0.1f, 0.7f));
                flame.GetComponent<FireHazard>().Configure(1, fromAboveOnly: true, surfaceHeight: 0.1f);
            }

            /// <summary>
            /// Alevin kendisi: dokunan Gila yarım kalp yanar ve savrulur. Isınma alanından (HeatCircle) çok dar,
            /// yalnız alevin gövdesi. Üstünde binilen kor arabasına eklenmez: o yolculuk için.
            /// </summary>
            GameObject FlameHazard(float wx, float baseY, Vector2 size)
            {
                var go = new GameObject(Name("AlevHasar"));
                go.transform.SetParent(decor);
                go.transform.position = new Vector3(wx, baseY, 0f);
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = size;
                box.offset = new Vector2(0f, size.y / 2f);
                go.AddComponent<FireHazard>();
                return go;
            }

            /// <summary>Üstünde kor sepeti taşıyan platform: boşluğu geçerken ısıtır.</summary>
            public void BrazierCart(float centerX, float top, Vector2 travel, float speed, float phase = 0f)
            {
                Mover(centerX, top, "tahta_zincir", travel, speed, phase);
                Transform cart = geometry.GetChild(geometry.childCount - 1);
                float wx = centerX + OriginX;
                var sr = new GameObject("Mangal").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(cart);
                sr.transform.position = new Vector3(wx, top - 0.05f, 0f);
                sr.sprite = TestSceneBuilder.Prop("gece_mangal");
                sr.sortingOrder = 0;
                HeatCircle(cart, new Vector2(wx, top + 0.8f), 2.6f, 1f);
                PointLight(cart, new Vector2(wx, top + 1f), FireLight, 7f, 1.6f, 0.1f);
                Halo(cart, new Vector2(wx, top + 1f), new Color(1f, 0.58f, 0.25f, 0.34f), 3f);
            }

            /// <summary>Gece için zümrüt böcek: dille yakalanır, can ve ısı verir. Karnıyla birlikte zonklayan kendi ışığı var.</summary>
            public void Firefly(float x, float y)
            {
                Bug(x, y);
                Transform bug = actors.GetChild(actors.childCount - 1);
                // Titreme yok: ışığın gücünü Bug karnın zonklamasıyla birlikte sürer.
                PointLight(bug, new Vector2(x + OriginX, y), new Color(0.45f, 1f, 0.6f), 2.6f, 0.9f);
            }

            // Hat parçaları: fenerlerin zinciri bu hatta çıkar. y(x): sarkık hattın yüksekliği.
            readonly List<(float x0, float y0, float x1, float y1)> wires = new List<(float, float, float, float)>();
            const float WireSag = 1.1f;

            /// <summary>Tahta telgraf direği: tepesi yuz_direk'ten, gövdesi tekrar eder.</summary>
            public void Pole(float x, float groundTop, float height)
            {
                float wx = x + OriginX;
                Sprite head = LayerArt("gece_direk_tepe"), trunk = LayerArt("gece_direk_govde");
                float headHeight = head.bounds.size.y;
                float top = groundTop + height;
                occupied.Add((wx, 0.6f));
                TiledArt(decor, Name("DirekGovde"), trunk, new Vector2(wx, top - headHeight + 0.05f), new Vector2(trunk.bounds.size.x, height - headHeight + 0.2f), -6);
                TiledArt(decor, Name("DirekTepe"), head, new Vector2(wx, top), head.bounds.size, -6);
            }

            /// <summary>İki direğin tepesi arasında sarkan hat.</summary>
            public void Wire(float xA, float yA, float xB, float yB)
            {
                const int segments = 12;
                xA += OriginX;
                xB += OriginX;
                wires.Add((xA, yA, xB, yB));
                Vector2 unit = ctx.Solid.bounds.size;
                for (int i = 0; i < segments; i++)
                {
                    Vector2 a = WirePoint(xA, yA, xB, yB, (float)i / segments), b = WirePoint(xA, yA, xB, yB, (i + 1f) / segments);
                    var sr = new GameObject(Name("Hat")).AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(decor);
                    sr.transform.position = (a + b) / 2f;
                    Vector2 d = b - a;
                    sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    sr.transform.localScale = new Vector3((d.magnitude + 0.04f) / unit.x, 0.07f / unit.y, 1f);
                    sr.sprite = ctx.Solid;
                    sr.color = new Color32(0x24, 0x18, 0x18, 0xFF);
                    sr.sortingOrder = -6;
                }
            }

            static Vector2 WirePoint(float xA, float yA, float xB, float yB, float t) =>
                new Vector2(Mathf.Lerp(xA, xB, t), Mathf.Lerp(yA, yB, t) - Mathf.Sin(t * Mathf.PI) * WireSag);

            float WireYAt(float wx, float fallback)
            {
                foreach (var w in wires)
                    if (wx >= w.x0 && wx <= w.x1)
                        return WirePoint(w.x0, w.y0, w.x1, w.y1, Mathf.InverseLerp(w.x0, w.x1, wx)).y;
                return fallback;
            }

            /// <summary>Hatta zincirle asılı kanca feneri: dil yapışır, yanından geçeni de ısıtır. Hat yoksa zincir roofY'ye çıkar.</summary>
            public void Hook(float x, float y, float roofY = 0f)
            {
                float wx = x + OriginX;
                BuildHook(actors, wx, y, WireYAt(wx, roofY));
                platforms.Add((wx - 3f, wx + 3f, y - 4.2f));
                lifts.Add((wx - 3f, wx + 3f, y - 4.2f));
            }

            /// <summary>Hat üstünde gidip gelen makaralı kanca.</summary>
            public void MovingHook(float x, float y, float wireY, float travelX, float speed, float phase = 0f)
            {
                float wx = x + OriginX;
                // Makara hattın üstünde gider: kök hattın tam üstünde, hat sarktıkça o da iner çıkar.
                (float x0, float y0, float x1, float y1)? wire = null;
                foreach (var w in wires)
                    if (wx >= w.x0 && wx + travelX <= w.x1)
                        wire = w;
                float onWire = wire.HasValue ? WireYAt(wx, wireY) : wireY;

                var trolley = new GameObject(Name("Makara"));
                trolley.transform.SetParent(actors);
                trolley.transform.position = new Vector2(wx, onWire);

                // gece_makara: 16 px, alt orta pivot; tekerleğin oluğu (1.5. satır) hatta, askının halkası en altta.
                Sprite art = TestSceneBuilder.Prop("gece_makara");
                float artHeight = art.bounds.size.y;
                float grooveFromBottom = artHeight * (16f - 1.5f) / 16f;
                var wheel = new GameObject("Teker").AddComponent<SpriteRenderer>();
                wheel.transform.SetParent(trolley.transform);
                wheel.transform.position = new Vector2(wx, onWire - grooveFromBottom);
                wheel.sprite = art;
                wheel.sortingOrder = -5; // hattın (-6) önünde: hat oluğa girer gibi görünür

                BuildHook(trolley.transform, wx, y, onWire - grooveFromBottom + 0.06f);
                var body = trolley.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                var mover = trolley.AddComponent<MovingPlatform>();
                mover.Configure(new Vector2(travelX, 0f), speed, phase);
                if (wire.HasValue)
                    mover.FollowWire(new Vector2(wire.Value.x0, wire.Value.y0), new Vector2(wire.Value.x1, wire.Value.y1), WireSag);
                platforms.Add((wx - 3f, wx + travelX + 3f, y - 4.2f));
                lifts.Add((wx - 3f, wx + travelX + 3f, y - 4.2f));
            }

            void BuildHook(Transform parent, float wx, float y, float chainTop)
            {
                var root = new GameObject(Name("Kanca"));
                root.transform.SetParent(parent);
                root.transform.position = new Vector2(wx, y);

                Vector2 unit = ctx.Solid.bounds.size;
                float length = Mathf.Max(0.1f, chainTop - y);
                var chain = new GameObject("Zincir").AddComponent<SpriteRenderer>();
                chain.transform.SetParent(root.transform);
                chain.transform.position = new Vector2(wx, y + length / 2f);
                chain.transform.localScale = new Vector3(0.09f / unit.x, length / unit.y, 1f);
                chain.sprite = ctx.Solid;
                chain.color = new Color32(0x2C, 0x20, 0x20, 0xFF);
                chain.sortingOrder = SwingOrder - 1;

                Sprite art = TestSceneBuilder.Prop("gece_kanca_fener");
                var lantern = new GameObject("Fener").AddComponent<SpriteRenderer>();
                lantern.transform.SetParent(root.transform);
                lantern.transform.position = new Vector2(wx, y - art.bounds.size.y + 0.12f); // halkası kancanın noktasında
                lantern.sprite = art;
                lantern.sharedMaterial = Unlit;
                lantern.sortingOrder = SwingOrder;

                var marker = new GameObject("Hedef").AddComponent<SpriteRenderer>();
                marker.transform.SetParent(root.transform);
                marker.transform.position = new Vector2(wx, y);
                marker.sprite = ctx.Combat.Ring;
                marker.sharedMaterial = Unlit;
                marker.color = new Color(1f, 0.95f, 0.6f, 0.95f);
                marker.sortingOrder = SwingOrder + 1;

                root.AddComponent<SwingPoint>().Configure(marker);
                HeatCircle(root.transform, new Vector2(wx, y - 1.5f), 2.8f, 0.9f);
                PointLight(root.transform, new Vector2(wx, y - 0.5f), FireLight, 6f, 1.6f, 0.1f);
                Halo(root.transform, new Vector2(wx, y - 0.5f), new Color(1f, 0.7f, 0.35f, 0.4f), 2.4f);
            }

            /// <summary>Periyotla fışkıran gayzer. reach: sütunun boyu; cycle: tur süresi.</summary>
            public void Geyser(float x, float floorY, float reach, float cycle, float phase, float width = 2f)
            {
                float wx = x + OriginX;
                var go = new GameObject(Name("Gayzer"));
                go.transform.SetParent(actors);
                go.transform.position = new Vector2(wx, floorY);
                go.AddComponent<BoxCollider2D>();

                Sprite[] flow = Enumerable.Range(0, 4).Select(i => LayerArt("gece_gayzer_akis_" + i)).ToArray();
                SpriteRenderer column = TiledArt(go.transform, "Sutun", flow[0], new Vector2(wx, floorY + reach), new Vector2(flow[0].bounds.size.x, reach), 4); // görselin kendi genişliği: yan yana tekrar etmesin
                column.sharedMaterial = Unlit;
                Sprite[] spray = Enumerable.Range(0, 4).Select(i => TestSceneBuilder.Prop("gece_gayzer_tepe_" + i)).ToArray();
                var crown = new GameObject("Tepe").AddComponent<SpriteRenderer>();
                crown.transform.SetParent(go.transform, false);
                crown.sprite = spray[0];
                crown.sharedMaterial = Unlit;
                crown.sortingOrder = 5;
                crown.enabled = false;
                Deco("mgr_su", x, floorY);
                SpriteRenderer foam = ChildSprite(go.transform, "Kopuk", TestSceneBuilder.Prop("gece_gayzer_kopuk_0"), new Vector2(wx, floorY - 0.05f), 6);
                SpriteRenderer surge = ChildSprite(go.transform, "Kabarma", TestSceneBuilder.Prop("gece_gayzer_kabarma_0"), new Vector2(wx, floorY), 4);
                var geyser = go.AddComponent<Geyser>();
                geyser.Configure(width, reach, cycle, phase, column);
                geyser.SetArt(flow, crown, spray, foam, Enumerable.Range(0, 8).Select(i => TestSceneBuilder.Prop("gece_gayzer_kopuk_" + i)).ToArray(),
                    surge, Enumerable.Range(0, 3).Select(i => TestSceneBuilder.Prop("gece_gayzer_kabarma_" + i)).ToArray());
                PointLight(go.transform, new Vector2(wx, floorY + reach * 0.5f), new Color(0.65f, 0.85f, 1f), reach * 0.7f + 2f, 0.55f);
                platforms.Add((wx - 3f, wx + 3f, floorY + reach * 0.75f));
                lifts.Add((wx - 3f, wx + 3f, floorY + reach * 0.75f));
            }

            SpriteRenderer ChildSprite(Transform parent, string name, Sprite sprite, Vector2 world, int order)
            {
                var sr = new GameObject(name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(parent, false);
                sr.transform.position = world;
                sr.sprite = sprite;
                sr.sharedMaterial = Unlit;
                sr.sortingOrder = order;
                sr.enabled = false;
                return sr;
            }

            /// <summary>Yer altının sıcak bölgesi: içinde Gila hızlanır, çubuk dolu kalır. Duvarlar turuncu aydınlanır.</summary>
            public void HotZone(float xMin, float xMax, float yMin, float yMax)
            {
                var go = new GameObject(Name("SicakBolge"));
                go.transform.SetParent(actors);
                go.transform.position = new Vector2((xMin + xMax) / 2f + OriginX, (yMin + yMax) / 2f);
                go.AddComponent<BoxCollider2D>().size = new Vector2(xMax - xMin, yMax - yMin);
                go.AddComponent<WarmthSource>().Configure(0f, true);
            }

            /// <summary>Mağara ışığı: sıcak yer altı duvarını boyar.</summary>
            public void SpringGlow(float x, float y, float radius = 11f, float intensity = 0.95f) =>
                PointLight(decor, new Vector2(x + OriginX, y), SpringLight, radius, intensity, 0.06f);

            /// <summary>Kaynar çamur havuzu: değen yanar. Üstünden gayzerle ya da kayalarla geçilir.</summary>
            public void BoilingPool(float xMin, float xMax, float y)
            {
                float wx0 = xMin + OriginX, wx1 = xMax + OriginX;
                Pit(wx0, wx1, y - 0.05f, -35);
                MudArt(geometry, (wx0 + wx1) / 2f, y, xMax - xMin, 7f, LavaOrder); // yüzeyin altı da lav (gövde), dipte karanlığa karışır
                PointLight(decor, new Vector2((wx0 + wx1) / 2f, y + 1f), SpringLight, (xMax - xMin) * 0.6f + 3f, 0.85f, 0.05f);
                var zone = new GameObject(Name("KaynarHavuz"));
                zone.transform.SetParent(geometry);
                zone.transform.position = new Vector2((wx0 + wx1) / 2f, y - 0.45f - 5f);
                zone.AddComponent<BoxCollider2D>().size = new Vector2(xMax - xMin, 10f);
                zone.AddComponent<PitZone>();
            }

            // --- Dikenli sarmaşık ve sarı lav (tools/sarmasik_paketi_isle.py) ---
            // Kural: kırmızı dikenli sarmaşık görülen her yer öldürür; dikensiz sarmaşık süs.

            static readonly Color LavaLight = new Color(1f, 0.78f, 0.25f);

            /// <summary>Anında öldüren görünmez kutu (dünya koordinatı).</summary>
            void DeadlyBox(string name, float x0, float x1, float y0, float y1)
            {
                var go = new GameObject(Name(name));
                go.transform.SetParent(geometry);
                go.transform.position = new Vector2((x0 + x1) / 2f, (y0 + y1) / 2f);
                go.AddComponent<BoxCollider2D>().size = new Vector2(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
                go.AddComponent<DeadlyZone>();
            }

            /// <summary>Dikenli sarmaşık görseli (Props). Tehlike olduğu için mağara karartması almaz.</summary>
            void ThornArt(string sprite, float wx, float wy, bool flip, int order, float scale = 1f)
            {
                var sr = new GameObject(sprite).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(wx, wy, 0f);
                sr.transform.localScale = Vector3.one * scale;
                sr.sprite = TestSceneBuilder.Prop(sprite);
                sr.flipX = flip;
                sr.sortingOrder = order;
            }

            /// <summary>
            /// Duvar yüzünü saran kabarık dikenli sarmaşık: değen (yapışan, yaslanan) ölür. x: duvarın yüzü,
            /// face: yüzün baktığı yön (1 sağa, -1 sola). Sık sarmaşık sütunu, üstüne çalı yumakları.
            /// </summary>
            public void ThornWall(float x, float yMin, float yMax, int face)
            {
                const float reach = 0.7f;
                float wx = x + OriginX;
                Sprite art = LayerArt(face > 0 ? "sarmasik_duvar_sol" : "sarmasik_duvar_sag");
                float width = art.bounds.size.x;
                // İki sütun: biri kayanın üstünde, biri yüzden taşar
                SpriteRenderer inner = TiledArt(decor, Name("DikenliDuvar"), art, new Vector2(wx - face * (width / 2f - 0.1f), yMax + 0.2f),
                    new Vector2(width, yMax - yMin + 0.4f), 3);
                SpriteRenderer outer = TiledArt(decor, Name("DikenliDuvar"), art, new Vector2(wx + face * 0.15f, yMax - 0.6f),
                    new Vector2(width, Mathf.Max(0.5f, yMax - yMin - 0.4f)), 4);
                outer.flipX = true;
                // Sütunların tepesi düz kesik durmasın: üstlerine yukarı doğru seyrekleşen uç (tools/sarmasik_uc_yap.py)
                Sprite cap = LayerArt((face > 0 ? "sarmasik_duvar_sol" : "sarmasik_duvar_sag") + "_uc");
                if (cap != null)
                    foreach (SpriteRenderer column in new[] { inner, outer })
                    {
                        var tip = new GameObject("DikenliUc").AddComponent<SpriteRenderer>();
                        tip.transform.SetParent(decor);
                        tip.transform.position = column.transform.position + Vector3.up * cap.bounds.size.y; // pivot üstte
                        tip.sprite = cap;
                        tip.flipX = column.flipX;
                        tip.sortingOrder = column.sortingOrder;
                    }
                var random = new System.Random(Mathf.RoundToInt(wx * 11f + yMin * 7f));
                for (float y = yMin + 0.3f; y < yMax - 0.6f; y += 1.3f + (float)random.NextDouble() * 0.5f)
                    ThornArt("dikenli_cali", wx + face * 0.1f, y - 0.5f, random.NextDouble() < 0.5, 4, 0.75f);
                DeadlyBox("DikenBolgesi", wx, wx + face * reach, yMin, yMax);
            }

            /// <summary>
            /// Her yanı kabarık dikenli sarmaşıkla sarılı kaya rafı: üstüne basan, altına ya da ucuna değen ölür.
            /// Durulacak yer değil, yanından süzülerek geçilir. wallSide: rafın yaslandığı duvar (-1 sol, 1 sağ).
            /// </summary>
            public void ThornShelf(float xMin, float xMax, float top, float thickness, int wallSide)
            {
                Shelf(xMin, xMax, top, thickness, wallSide);
                float wx0 = xMin + OriginX, wx1 = xMax + OriginX, width = wx1 - wx0;
                float wallX = wallSide < 0 ? wx0 : wx1, freeX = wallSide < 0 ? wx1 : wx0;
                float bottom = top - thickness;
                int free = -wallSide; // ucun baktığı yön
                var random = new System.Random(Mathf.RoundToInt(wallX * 7f + top * 13f));
                bool Coin() => random.NextDouble() < 0.5;
                float Jitter(float a) => ((float)random.NextDouble() - 0.5f) * 2f * a;

                // Üst: üst üste iki sıra kabarık sarmaşık
                for (float x = wx0 + 0.9f; x < wx1 - 0.3f; x += 1.15f)
                    ThornArt(Coin() ? "dikenli_zemin_a" : "dikenli_zemin_b", x + Jitter(0.2f), top - 0.35f, Coin(), 5);
                for (float x = wx0 + 1.4f; x < wx1 - 0.8f; x += 1.7f)
                    ThornArt("dikenli_cali", x + Jitter(0.3f), top - 0.1f, Coin(), 4, 0.8f);
                // Duvarla birleşim: iç köşe; serbest uç: dış köşe ve çalı
                ThornArt("dikenli_kose_ic", wallX + free * 0.9f, top - 0.4f, wallSide > 0, 6);
                ThornArt("dikenli_kose_dis", freeX - free * 0.7f, bottom - 0.5f, wallSide < 0, 6);
                ThornArt("dikenli_cali", freeX + free * 0.1f, bottom - 0.4f, Coin(), 6);

                // Alt: sarkan dikenler (karnın kademeleri boyunca)
                for (float x = wx0 + 0.8f; x < wx1 - 0.3f; x += 1.2f)
                {
                    float fromWall = Mathf.Abs(x - wallX) / width;
                    float under = fromWall < 0.42f ? bottom - 0.95f : fromWall < 0.72f ? bottom - 0.5f : bottom;
                    ThornArt(Coin() ? "tavan_dikenli_sarkit" : "tavan_dikenli_sarkan", x + Jitter(0.2f), under + 0.3f, Coin(), 4, 0.75f);
                }

                // Ölüm: rafın tamamı ve kabarık sarmaşığın kapladığı pay
                float x0 = Mathf.Min(wallX, freeX + free * 0.6f), x1 = Mathf.Max(wallX, freeX + free * 0.6f);
                DeadlyBox("DikenliRaf", x0, x1, bottom - 0.6f, top + 0.8f);
                float bellyNear = wallX - wallSide * width * 0.72f;
                DeadlyBox("DikenliRaf", Mathf.Min(wallX, bellyNear), Mathf.Max(wallX, bellyNear), bottom - 1.2f, bottom);
                float bellyDeep = wallX - wallSide * width * 0.42f;
                DeadlyBox("DikenliRaf", Mathf.Min(wallX, bellyDeep), Mathf.Max(wallX, bellyDeep), bottom - 1.6f, bottom);
            }

            /// <summary>
            /// Tavandan sarkan halkalı sarmaşık: fener kancası gibi dil yapışır, J basılı sallanılır.
            /// Halka sarmaşığın ucunda, tavandan ~1.6 birim aşağıda.
            /// </summary>
            public void VineRing(float x, float roofY)
            {
                const float scale = 1.25f, ringFromBottom = 5f / 32f; // halkanın merkezi görselin altından 5 piksel yukarıda
                float wx = x + OriginX;
                Sprite art = TestSceneBuilder.Prop("tavan_sarmasik_halka");
                float top = roofY + 0.15f;
                float ringY = top - (art.bounds.size.y - ringFromBottom) * scale;

                var root = new GameObject(Name("SarmasikHalka"));
                root.transform.SetParent(actors);
                root.transform.position = new Vector2(wx, ringY);

                var vine = new GameObject("Sarmasik").AddComponent<SpriteRenderer>();
                vine.transform.SetParent(root.transform);
                vine.transform.position = new Vector2(wx, top);
                vine.transform.localScale = Vector3.one * scale;
                vine.sprite = art;
                vine.color = CaveTint;
                vine.sortingOrder = SwingOrder;

                var marker = new GameObject("Hedef").AddComponent<SpriteRenderer>();
                marker.transform.SetParent(root.transform);
                marker.transform.position = new Vector2(wx, ringY);
                marker.sprite = ctx.Combat.Ring;
                marker.sharedMaterial = Unlit;
                marker.color = new Color(0.75f, 1f, 0.45f, 0.95f);
                marker.sortingOrder = SwingOrder + 1;

                root.AddComponent<SwingPoint>().Configure(marker);
                platforms.Add((wx - 3f, wx + 3f, ringY - 4.2f));
                lifts.Add((wx - 3f, wx + 3f, ringY - 4.2f));
            }

            /// <summary>
            /// Tavandan sarkan diken kozası: kendi saatiyle (cycle, offset) titreyip dikenli top olarak düşer, bir kalp götürür,
            /// lavda sıçratıp yeniden büyür.
            /// </summary>
            public void ThornPod(float x, float roofY, float cycle, float offset, float lavaY)
            {
                float wx = x + OriginX;
                var sr = new GameObject(Name("DikenKozasi")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(actors);
                sr.transform.position = new Vector3(wx, roofY + 0.1f, 0f);
                sr.sprite = TestSceneBuilder.Prop("tavan_diken_koza");
                sr.color = CaveTint;
                sr.sortingOrder = 4;

                var splash = new GameObject("Sicrama").AddComponent<SpriteRenderer>();
                splash.transform.SetParent(actors);
                splash.transform.position = new Vector3(wx, lavaY - 0.3f, 0f);
                splash.sprite = TestSceneBuilder.Prop("sari_lav_sicrama");
                splash.sharedMaterial = Unlit;
                splash.sortingOrder = 8;
                splash.enabled = false;

                sr.gameObject.AddComponent<ThornPod>().Configure(sr.sprite, TestSceneBuilder.Prop("tavan_diken_top"), splash, cycle, offset, lavaY);
            }

            /// <summary>Sarı lav gölü: değen ölür. Yüzey kaynar lavın dalgalanan karelerinin sarı boyanmışı.</summary>
            public void YellowLava(float xMin, float xMax, float y)
            {
                float wx0 = xMin + OriginX, wx1 = xMax + OriginX, cx = (wx0 + wx1) / 2f;
                Pit(wx0, wx1, y - 0.05f, -35);
                // Yüzey görselinin üst ~0.7 birimi dalga tepeleri: dolu lav y'de başlasın, öldüren kutu onunla aynı yerde.
                MudArt(geometry, cx, y + 0.5f, xMax - xMin, 7f, LavaOrder, "sari_lav"); // göl: yüzeyin altı da lav, sonra karanlık
                for (float lx = xMin + 5f; lx < xMax; lx += 10f)
                {
                    PointLight(decor, new Vector2(lx + OriginX, y + 1.2f), LavaLight, 8f, 1f, 0.06f);
                    Glow(lx, y + 0.6f, new Color(1f, 0.8f, 0.3f, 0.12f), 3.5f, 0.2f); // arka duvara vuran sarı ışık
                }
                DeadlyBox("SariLav", wx0, wx1, y - 10f, y - 0.2f);
            }

            // Kaynar yüzey: Gemini'nin lav setinden 8 karelik dalgalanan şerit. Üstü verilen y'de (komşu zeminin altında),
            // altı sadece yükselen çamurda koyu lavla dolar; havuzda altını uçurum karanlığı örter.
            // Lav, zeminin ve kaya kenarlarının (1..3) arkasında, mağara duvarı (-41..-39) ve uçurum karanlığının (-35) önünde:
            // kıyıdaki kaya lavın önünde durur, lav kenarın üstüne taşmaz.
            const int LavaOrder = -26;

            static void MudArt(Transform parent, float wx, float y, float width, float depth, int order, string art = "gece_lav")
            {
                Sprite[] surface = Enumerable.Range(0, 8).Select(i => LayerArt(art + "_yuzey_" + i)).ToArray();
                float crestHeight = surface[0].bounds.size.y;
                var material = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
                SpriteRenderer c = TiledArt(parent, "CamurUst", surface[0], new Vector2(wx, y + 0.1f), new Vector2(width, crestHeight), order + 1);
                c.sharedMaterial = material;
                c.gameObject.AddComponent<DesertGecko.Effects.SpriteLoop>().Configure(surface, 6f, wx * 0.37f);
                if (depth > crestHeight)
                {
                    // Gövde: yana akan damarlı, kabarcıklı lav (tools/sarmasik_paketi_isle.py), yüzeyle aynı ritimde kıpırdar.
                    // Üstüne basamaklı karanlık: derinleştikçe koyulaşır, dipte uçurum karanlığına karışır.
                    Sprite[] body = Enumerable.Range(0, 8).Select(i => LayerArt(art + "_govde_" + i)).ToArray();
                    float fill = depth - crestHeight + 0.2f;
                    float bodyTop = y + 0.1f - crestHeight + 0.1f;
                    SpriteRenderer b = TiledArt(parent, "Camur", body[0], new Vector2(wx, bodyTop), new Vector2(width, fill), order - 1);
                    b.sharedMaterial = material;
                    b.gameObject.AddComponent<DesertGecko.Effects.SpriteLoop>().Configure(body, 6f, wx * 0.37f);

                    Sprite fade = pitSprite != null ? pitSprite : PlaceholderArt.PitGradient();
                    var shade = new GameObject("Derinlik").AddComponent<SpriteRenderer>();
                    shade.transform.SetParent(parent, false);
                    shade.transform.position = new Vector2(wx, bodyTop);
                    shade.transform.localScale = new Vector3(width / fade.bounds.size.x, fill / fade.bounds.size.y, 1f);
                    shade.sprite = fade;
                    shade.sharedMaterial = material;
                    shade.color = new Color(1f, 1f, 1f, 0.85f);
                    shade.sortingOrder = order;
                }

                // Fışkırmalar: her 5-6 birimde bir, farklı zamanlarda.
                Sprite[] spurt = Enumerable.Range(0, 8).Select(i => TestSceneBuilder.Prop(art + "_fiskirma_" + i)).ToArray();
                var random = new System.Random(Mathf.RoundToInt(wx * 10f));
                for (float sx = wx - width / 2f + 2.5f; sx < wx + width / 2f - 1.5f; sx += 8f + (float)random.NextDouble() * 4f)
                {
                    var sr = new GameObject("Fiskirma").AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(parent, false);
                    sr.transform.position = new Vector2(sx, y - 0.55f); // dibi yüzeyin arkasında kalsın: lavdan çıkıyor görünsün
                    sr.sprite = spurt[0];
                    sr.sharedMaterial = material;
                    sr.sortingOrder = order; // yüzeyin arkasında
                    sr.gameObject.AddComponent<DesertGecko.Effects.SpriteLoop>().Configure(spurt, 5f, (float)random.NextDouble() * 4f, 2.5f + (float)random.NextDouble() * 2f);
                }
            }

            /// <summary>Bacada yükselen kaynar çamur. Oyuncu triggerY'yi geçince kabarır.</summary>
            public RisingMud Mud(float xMin, float xMax, float bottomY, float topY, float triggerY, float speed)
            {
                float wx0 = xMin + OriginX, wx1 = xMax + OriginX;
                var go = new GameObject(Name("YukselenCamur"));
                go.transform.SetParent(actors);
                go.transform.position = new Vector2((wx0 + wx1) / 2f, bottomY);
                MudArt(go.transform, (wx0 + wx1) / 2f, bottomY, xMax - xMin, 30f, LavaOrder);
                PointLight(go.transform, new Vector2((wx0 + wx1) / 2f, bottomY + 1f), SpringLight, 10f, 1.1f, 0.06f);
                var mud = go.AddComponent<RisingMud>();
                mud.Configure(bottomY, topY, new Vector2(wx0, wx1), triggerY, speed);
                return mud;
            }

            /// <summary>Arkadan gelen ayaz fırtınası: triggerX'i geçince başlar, endX'te dağılır.</summary>
            public void Storm(float behindX, float triggerX, float endX, float speed)
            {
                const float backWidth = 60f, scale = 2f;
                float x = behindX + OriginX;
                var go = new GameObject("AyazFirtinasi");
                go.transform.SetParent(actors);
                go.transform.position = new Vector2(x, 0f);
                var material = Unlit;
                Color night = new Color(0.72f, 0.64f, 0.7f); // gecenin içinde: gündüz renkleri biraz karartılır

                // Gövde: bulutların arkasında ekranı dolduran koyu toz.
                Sprite pixel = ctx.Solid;
                Vector2 unit = pixel.bounds.size;
                var body = new GameObject("Govde").AddComponent<SpriteRenderer>();
                body.transform.SetParent(go.transform, false);
                body.transform.localPosition = new Vector3(-4.5f - backWidth / 2f, 0f, 0f);
                body.transform.localScale = new Vector3(backWidth / unit.x, 40f / unit.y, 1f);
                body.sprite = pixel;
                body.sharedMaterial = material;
                body.color = new Color32(0x4E, 0x36, 0x2A, 0xFF);
                body.sortingOrder = 38; // yedi bulut sırasının (46..40) arkasında

                // Bulut sıraları: yerdeki en önde, yukarı çıktıkça geride ama düz bir eğimle değil, dalgalı
                // (ortada bir kabarma öne taşar). Yedi sıra ekranın tepesini de kapatır: arkadaki gövdenin
                // dümdüz kenarı hiçbir yükseklikte görünmez.
                string[] kinds = { "a", "b", "a", "b", "a", "b", "a" };
                float[] leads = { 1.4f, 0.1f, -1.1f, -0.2f, -1.4f, -2.6f, -2.0f };
                var rows = new List<Transform>();
                for (int i = 0; i < kinds.Length; i++)
                {
                    Sprite[] frames = Enumerable.Range(0, 6).Select(f => TestSceneBuilder.Prop($"gece_firtina_bulut_{kinds[i]}_{f}")).ToArray();
                    var row = new GameObject("Bulut" + i).AddComponent<SpriteRenderer>();
                    row.transform.SetParent(go.transform, false);
                    row.transform.localScale = new Vector3(scale, scale, 1f);
                    row.sprite = frames[0];
                    row.sharedMaterial = material;
                    row.color = Color.Lerp(night, Color.white, i * 0.06f);
                    row.sortingOrder = 46 - i; // yerdeki önde
                    row.gameObject.AddComponent<DesertGecko.Effects.SpriteLoop>().Configure(frames, 5f + i * 0.4f, i * 0.37f);
                    rows.Add(row.transform);
                }
                var front = go.AddComponent<ColdFront>();
                front.Configure(x, triggerX + OriginX, endX + OriginX, speed);
                front.SetArt(rows.ToArray(), leads, body.transform);
                foreach (SpriteRenderer sr in go.GetComponentsInChildren<SpriteRenderer>())
                    sr.enabled = false; // başlayınca görünür
            }

            /// <summary>Oyuncu ve sahne kurulduktan sonra gece düzeni. Gündüz leveli için çağrılmaz.</summary>
            public void FinishNight(GameObject player)
            {
                SpriteRenderer[] nightLayers = BackgroundBuilder.BuildNight();
                if (Cold)
                {
                    var heat = player.AddComponent<BodyHeat>();
                    CombatSetupBuilder.BuildHeatBar(heat, ctx.Solid, TestSceneBuilder.Prop("gece_alev_simge"));
                }

                // Gila'nın çevresi soluk aydınlık: gece karanlığında kaybolmasın.
                Light2D aura = PointLight(player.transform, player.transform.position + Vector3.up * 0.6f, new Color(0.85f, 0.88f, 1f), 7f, 0.5f);

                var sun = GameObject.Find("Global Light 2D").GetComponent<Light2D>();
                var sky = new GameObject("Gece").AddComponent<NightSky>();
                sky.Configure(player.transform, sun, nightLayers, new[] { aura }, DawnStartX, DawnEndX, Camera.main,
                    new Color32(22, 17, 53, 255)); // gökyüzü görselinin en üst rengi
                if (DuskEndX > DuskStartX)
                    sky.SetDusk(DuskStartX, DuskEndX);
            }

            // --- Kasaba (Level 4 ve 5): tools/kasaba_paketi_isle.py görselleri ---

            /// <summary>
            /// Kasaba binaları 1:1 çizilir: görselin bir pikseli bir oyun pikseli (1/32 birim). Büyütülünce pikseller
            /// eşit büyümüyor, satırlar yer yer kalınlaşıp bozuk görünüyordu.
            /// </summary>
            const float TownPixel = 1f / 32f;
            const int BuildingOrder = -12; // uzak serpintinin (-25) önünde, eşyaların (-10) ve çalıların (-9) arkasında

            /// <summary>Bina parçası, görselin sol alt köşesinden piksel olarak. Eğimde (X0, Y0) ile (X1, Y1) iki uçtur.</summary>
            readonly struct BuildingPart
            {
                public readonly float X0, X1, Y0, Y1;
                public readonly bool Solid, Slope;

                public BuildingPart(float x0, float x1, float y0, float y1, bool solid, bool slope = false)
                {
                    X0 = x0; X1 = x1; Y0 = y0; Y1 = y1; Solid = solid; Slope = slope;
                }
            }

            /// <summary>Geçilebilir yüzey: veranda tabanı, saçak, balkon, çatı. Tek yönlü: alttan zıplanıp üstüne çıkılır.</summary>
            static BuildingPart Gecit(float x0, float x1, float y) => new BuildingPart(x0, x1, y, y, false);
            /// <summary>Katı blok: içinden geçilmez, duvarına yapışıp tırmanılır, tepesinde yürünür.</summary>
            static BuildingPart Blok(float x0, float x1, float y0, float y1) => new BuildingPart(x0, x1, y0, y1, true);
            /// <summary>Eğimli yüzey (çatı yamacı, merdiven): üstünde çapraz yürünür. (x0, y0) bir uç, (x1, y1) öbür uç.</summary>
            static BuildingPart Egim(float x0, float y0, float x1, float y1) => new BuildingPart(x0, x1, y0, y1, false, true);

            // Her binanın kendi tasarımı (görseller tools/kasaba_paketi_isle.py çıktısı, ölçüler görselin pikseliyle).
            static readonly Dictionary<string, BuildingPart[]> BuildingParts = new Dictionary<string, BuildingPart[]>
            {
                // Saloon: veranda, balkon, saçaklı çatı. Çatının ortasında tabela yükselir: üstünde de durulur
                // (çatı yüzeyleri görselin üst silüetine göre: cephenin tepesi ve tabelanın tepesi). Çatıdan tabelaya
                // iki yanda kısa eğim: yürüyen Gila basamağa kendiliğinden çıkar, aradaki boşluktan balkona düşmez.
                { "kasaba_saloon", new[] { Gecit(12, 180, 10), Gecit(15, 175, 68), Gecit(25, 42, 127), Egim(42, 127, 58, 143),
                    Gecit(58, 136, 143), Egim(136, 143, 152, 127), Gecit(152, 168, 127) } },
                // Otel: saloonun ikizi, balkonu daha geniş; çatının ortasında HOTEL tabelası yükselir (iki yanda aynı eğim)
                { "kasaba_otel", new[] { Gecit(8, 200, 10), Gecit(5, 200, 68), Gecit(30, 56, 124), Egim(56, 124, 72, 137),
                    Gecit(72, 134, 137), Egim(134, 137, 150, 124), Gecit(150, 175, 124) } },
                // Dükkân, silahçı, berber: veranda, tente, çatı
                { "kasaba_dukkan", new[] { Gecit(10, 185, 10), Gecit(15, 180, 78), Gecit(22, 165, 122) } },
                { "kasaba_silahci", new[] { Gecit(10, 190, 10), Gecit(20, 185, 80), Gecit(30, 175, 124) } },
                { "kasaba_berber", new[] { Gecit(15, 185, 10), Gecit(22, 177, 74), Gecit(30, 175, 124) } },
                // Şerif: alçak veranda ve küçük tente, üstte tabelalı cephe
                { "kasaba_serif", new[] { Gecit(35, 160, 8), Gecit(28, 105, 65), Gecit(25, 120, 110), Egim(120, 78, 205, 68) } }, // yan ek binanın eğik çatısı
                // Hapishane: alt kat taş ve demir, içinden geçilmez; tırmanılıp pervaza çıkılır, pencerelerin önünden
                // yürünür, çatıya ya da yandaki ek binanın çatısına atlanır
                { "kasaba_hapishane", new[] { Blok(22, 158, 0, 62), Gecit(30, 167, 128), Egim(152, 76, 200, 63) } },
                // Banka (öbür binalardan biraz küçük çıkarılır): önünden yürünerek geçilir (katı değil: Mavi Dev kapısında
                // nöbet tutar, Gila'ya sıçrayabilsin). Çatısına yanındaki sandıklardan zıplanıp çıkılır.
                { "kasaba_banka", new[] { Gecit(12, 144, 100), Gecit(144, 160, 31) } },
                // Cenazeci: veranda ve düz çatı
                { "kasaba_cenazeci", new[] { Gecit(20, 180, 10), Gecit(30, 167, 128), Egim(165, 72, 210, 55) } },
                // Maden ofisi: veranda, tente, çatı
                { "kasaba_maden_ofisi", new[] { Gecit(5, 185, 10), Gecit(2, 182, 70), Gecit(25, 173, 110) } },
                // İstasyon: peron verandası, tente, çatı, saat kulesi
                { "kasaba_istasyon", new[] { Gecit(0, 195, 12), Gecit(4, 184, 70), Gecit(29, 177, 110), Gecit(85, 120, 138) } },
                // Ahır: içinden yürünerek geçilir; çatısının iki yamacında ve sundurmasında çapraz yürünür
                { "kasaba_ahir", new[] { Egim(38, 80, 118, 121), Egim(118, 121, 222, 80), Egim(6, 54, 38, 64) } },
                // Çiftlik evi: veranda tabanı ve veranda çatısı
                { "kasaba_ev", new[] { Gecit(5, 110, 6), Gecit(8, 100, 56) } },
                // Kilise: giriş merdiveni, çatının sırtı
                { "kasaba_kilise", new[] { Gecit(0, 60, 8), Gecit(65, 150, 100) } },
                // Demirci: açık ocağın sundurma çatısı
                { "kasaba_demirci", new[] { Egim(4, 57, 40, 68), Gecit(40, 170, 108), Egim(170, 104, 198, 72) } }, // iki yanda eğik çatılar
                // Gümüş Vadi demircisi (büyük): ocağın tentesi, tabelalı cephenin tepesi, baca; sağdaki ek kulübenin
                // eğik çatısı tenteden sokağa iner
                { "kasaba_demirci_2", new[] { Gecit(37, 200, 95), Gecit(40, 202, 148), Gecit(152, 180, 170), Egim(200, 89, 250, 72) } },
                // Gümüş Vadi bankası: sütunlu girişin çatısı (balkon) ve cephenin tepesi. Kapısı açık: önünden geçilir.
                { "kasaba_banka_2", new[] { Gecit(12, 198, 119), Gecit(10, 200, 189) } },
                // Su kulesi: iki kat. Güverte boydan boya yürünür (tank oyuncunun arkasında kalır, yolu kesmez);
                // tankın kenarı ikinci kat, güverteden zıplanıp çıkılır.
                { "kasaba_su_kulesi", new[] { Gecit(37, 112, 67), Gecit(47, 103, 113) } },
                // Ambar (tam boy): yan sundurma ve samanlık kapısının eşiği
                { "kasaba_ambar", new[] { Gecit(5, 40, 68), Gecit(120, 158, 120) } }, // samanlık: sadece kapının açıklığı
                // Eşyalar
                { "kasaba_daragaci", new[] { Gecit(15, 100, 31), Egim(100, 31, 128, 4), Gecit(20, 68, 97) } }, // güverte, merdiven, kiriş
                // Yığınlar: yalnızca görünen tepeler (yaba, arabanın oku, tekerlek boşluğu üstünde durulmaz)
                { "kasaba_saman", new[] { Gecit(24, 78, 52), Gecit(4, 24, 30) } },
                { "kasaba_araba", new[] { Gecit(2, 83, 33), Gecit(19, 41, 52) } },
                { "kasaba_sandiklar", new[] { Gecit(4, 20, 32), Gecit(20, 46, 62), Gecit(116, 156, 55), Gecit(158, 176, 22) } },
                { "kasaba_kuyu", new[] { Gecit(22, 85, 32) } }, // kuyunun ağzı
                { "kasaba_tuvalet", new[] { Gecit(30, 95, 80) } }, // tuvaletin çatısı
                { "kasaba_pazar", new[] { Gecit(10, 65, 58) } }, // tezgâhın tentesi
                { "kasaba_ilan_tahtasi", new[] { Gecit(15, 135, 72) } }, // tahtanın üstü
            };

            /// <summary>
            /// Kasaba binası: oyuncunun arkasında duran görsel, üstünde BuildingParts'taki geçilebilir yüzeyler ve katı
            /// bloklar. Önüne çalı serpilmez.
            /// </summary>
            public void Building(string sprite, float x, float groundTop)
            {
                Sprite s = TestSceneBuilder.Prop(sprite);
                float wx = x + OriginX;
                float width = s.bounds.size.x;
                var sr = new GameObject(sprite).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(wx, groundTop - 1f / 32f, 0f); // alttaki toprak çizgisi zemine gömülsün
                sr.sprite = s;
                sr.sortingOrder = BuildingOrder;
                sr.gameObject.AddComponent<DesertGecko.Effects.DestructibleSprite>(); // Mavi Dev'in darbesiyle kenarları kırılır
                occupied.Add((wx, width / 2f));
                bareGround.Add((wx - width / 2f, wx + width / 2f));
                PlaceParts(sprite, wx - width / 2f, groundTop, 1f, 0f);
            }

            /// <summary>BuildingParts'taki yüzey ve blokları yerleştirir. mirrorWidth > 0 ise görsel yatay çevrilmiştir.</summary>
            void PlaceParts(string sprite, float left, float groundTop, float scale, float mirrorWidth)
            {
                if (!BuildingParts.TryGetValue(sprite, out BuildingPart[] parts))
                    return;
                float unit = TownPixel * scale;
                foreach (BuildingPart part in parts)
                {
                    float x0 = part.X0 * unit, x1 = part.X1 * unit;
                    if (part.Slope)
                    {
                        if (mirrorWidth > 0f)
                            (x0, x1) = (mirrorWidth - x0, mirrorWidth - x1);
                        SlopeLine(left + x0, groundTop + part.Y0 * unit, left + x1, groundTop + part.Y1 * unit);
                        continue;
                    }
                    if (mirrorWidth > 0f)
                        (x0, x1) = (mirrorWidth - x1, mirrorWidth - x0);
                    if (part.Solid)
                        WallBlock(left + x0, left + x1, groundTop + part.Y0 * unit, groundTop + part.Y1 * unit);
                    else
                        RoofEdge(left + x0, left + x1, groundTop + part.Y0 * unit);
                }
            }

            /// <summary>Görünmez eğim (dünya koordinatı): binanın kendi görselinde çizili çatı yamacı ya da merdiven.</summary>
            void SlopeLine(float wx0, float wy0, float wx1, float wy1)
            {
                var go = new GameObject(Name("Egim"));
                go.transform.SetParent(geometry);
                go.transform.position = new Vector2((wx0 + wx1) / 2f, (wy0 + wy1) / 2f);
                go.AddComponent<RoofSlope>().Configure(new Vector2(wx0, wy0), new Vector2(wx1, wy1));
                platforms.Add((Mathf.Min(wx0, wx1), Mathf.Max(wx0, wx1), Mathf.Max(wy0, wy1)));
            }

            /// <summary>Görünmez katı blok (dünya koordinatı): binanın kendi görselinde çizili duvar ya da çatı.</summary>
            void WallBlock(float wx0, float wx1, float bottom, float top)
            {
                var go = new GameObject(Name("BinaDuvar")) { layer = ctx.GroundLayer };
                go.transform.SetParent(geometry);
                go.transform.position = new Vector2((wx0 + wx1) / 2f, (bottom + top) / 2f);
                go.AddComponent<BoxCollider2D>().size = new Vector2(wx1 - wx0, top - bottom);
                platforms.Add((wx0, wx1, top));
            }

            /// <summary>Görünmez tek yönlü yüzey (dünya koordinatı): binanın kendi görselinde çizili saçak ya da çatı.</summary>
            void RoofEdge(float wx0, float wx1, float top)
            {
                var go = new GameObject(Name("Cati")) { layer = ctx.GroundLayer };
                go.transform.SetParent(geometry);
                go.transform.position = new Vector2((wx0 + wx1) / 2f, top);
                AddOneWayCollider(go, wx1 - wx0, 0.3f, new Vector2(0f, -0.15f));
                platforms.Add((wx0, wx1, top));
            }

            /// <summary>Kasaba eşyası (kuyu, yalak, çamaşır ipi...): zemine oturan süs, istenirse küçültülür.</summary>
            public void TownDeco(string sprite, float x, float groundTop, float scale = 1f, int order = -10, bool flip = false)
            {
                Sprite s = TestSceneBuilder.Prop(sprite);
                float wx = x + OriginX;
                PlaceParts(sprite, wx - s.bounds.size.x * scale / 2f, groundTop, scale, flip ? s.bounds.size.x * scale : 0f);
                var sr = new GameObject(sprite).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(wx, groundTop - 0.06f, 0f);
                sr.transform.localScale = Vector3.one * scale;
                sr.sprite = s;
                sr.flipX = flip;
                sr.sortingOrder = order;
                sr.gameObject.AddComponent<DesertGecko.Effects.DestructibleSprite>();
                float half = s.bounds.size.x * scale / 2f;
                occupied.Add((wx, half));
                bareGround.Add((wx - half, wx + half));
            }

            /// <summary>Yanan pencere ya da fener: akşam karardıkça belirginleşen sıcak ışık.</summary>
            public void Lamp(float x, float y, float radius = 2.6f)
            {
                Glow(x, y, LampLight, radius, 0.3f);
                PointLight(decor, new Vector2(x + OriginX, y), FireLight, radius * 2f, 0.9f, 0.08f);
            }

            void SolidRect(Transform parent, string name, float x0, float x1, float y0, float y1, Color color, int order)
            {
                var sr = new GameObject(name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(parent);
                sr.sprite = ctx.Solid;
                Vector2 unit = ctx.Solid.bounds.size;
                sr.transform.position = new Vector2((x0 + x1) / 2f, (y0 + y1) / 2f);
                sr.transform.localScale = new Vector3((x1 - x0) / unit.x, (y1 - y0) / unit.y, 1f);
                sr.color = color;
                sr.sortingOrder = order;
            }

            void Solid(Transform parent, float x0, float x1, float y0, float y1)
            {
                var go = new GameObject("Carpisma") { layer = ctx.GroundLayer };
                go.transform.SetParent(parent);
                go.transform.position = new Vector2((x0 + x1) / 2f, (y0 + y1) / 2f);
                go.AddComponent<BoxCollider2D>().size = new Vector2(x1 - x0, y1 - y0);
            }

            /// <summary>Gece kipinde vücut ısısı (Level 3). Kasaba akşamı ve kaza gecesi soğuk değil.</summary>
            public bool Cold = true;

            // --- Dekor (çarpışmasız) ---

            /// <summary>Mağara içinde true: nesneler duvarın karanlığına uysun, altlarına gölge düşsün.</summary>
            public bool InCave;

            /// <summary>Oyuncunun düşüp öldüğü yükseklik (LevelManager). Yer altına inen bölümler (Derin Galeri'nin
            /// labirenti) daha aşağı çeker; uçurumlar kendi öldürme bölgesiyle çalışır.</summary>
            public float KillY = -14f;

            static readonly Color CaveTint = new Color(0.74f, 0.7f, 0.68f);
            // Görseller yandan çizili ve düz tabanlı; bunlar ayrıca zemine gömülür (görsel yüksekliğine oran).
            static readonly Dictionary<string, float> SinkOverride = new Dictionary<string, float>
            {
                { "mgr_su", 0.62f },
            };

            /// <summary>Zemine oturan görsel: düz tabanıyla toprağa hafifçe girer, mağarada altına gölge düşer.</summary>
            public void Deco(string sprite, float x, float y, int order = -10)
            {
                Sprite s = TestSceneBuilder.Prop(sprite);
                float wx = x + OriginX;
                float sink = SinkOverride.TryGetValue(sprite, out float fraction) ? s.bounds.size.y * fraction : 0.1f; // kaynaktaki ince zemin çizgisi toprağın arkasında kalsın
                var sr = new GameObject(sprite).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(wx, y - sink, 0f);
                sr.sprite = s;
                sr.sortingOrder = order;
                sr.gameObject.AddComponent<DesertGecko.Effects.DestructibleSprite>();
                occupied.Add((wx, s.bounds.size.x / 2f));
                if (InCave)
                {
                    sr.color = CaveTint;
                    Shadow(wx, y, s.bounds.size.x);
                }
                else if (s.bounds.size.x >= BigDecorWidth)
                    bigDecor.Add((wx, y, s.bounds.size.x / 2f));
                if (sprite == "yuz_kamp")
                    Campfire(wx + CampfireOffsetX, y);
            }

            const float CampfireOffsetX = -0.7f; // yuz_kamp görselinde ateşin yeri
            const int CampfireFrames = 12;

            /// <summary>Dalgalanan alev ve tüten duman: kareler tools/yuzey_paketi_isle.py çiziyor.</summary>
            void Campfire(float wx, float y)
            {
                var sr = new GameObject(Name("KampAtesi")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(wx, y + 0.05f, 0f);
                var frames = new Sprite[CampfireFrames];
                for (int i = 0; i < CampfireFrames; i++)
                    frames[i] = TestSceneBuilder.Prop("yuz_ates_" + i);
                sr.sprite = frames[0];
                sr.sortingOrder = -9;
                FlameHazard(wx, y, new Vector2(0.6f, 0.95f)); // alevin içine giren yanar
                var loop = sr.gameObject.AddComponent<DesertGecko.Effects.SpriteLoop>();
                var so = new SerializedObject(loop);
                SerializedProperty prop = so.FindProperty("frames");
                prop.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                so.FindProperty("fps").floatValue = 10f;
                so.ApplyModifiedPropertiesWithoutUndo();
                occupied.Add((wx, 0.5f));
                Glow(wx - OriginX, y + 0.5f, new Color(1f, 0.62f, 0.25f, 0.28f), 1.8f, 0.5f);
            }

            /// <summary>Çit: direkten direğe dizilir, iki ucu da direkte biter (ya da kayanın arkasına girer).</summary>
            public void Fence(float xMin, float xMax, float y)
            {
                float width = TestSceneBuilder.Prop("yuz_cit").bounds.size.x;
                int count = Mathf.Max(1, Mathf.RoundToInt((xMax - xMin) / width));
                float step = count > 1 ? (xMax - xMin - width) / (count - 1) : 0f;
                for (int i = 0; i < count; i++)
                    Deco("yuz_cit", xMin + width / 2f + i * step, y);
            }

            // --- Zemin örtüsü: nesneler yalnız kalmasın, zemin boş durmasın ---

            const float BigDecorWidth = 1.8f;
            const int CoverOrder = -9, DistantOrder = -25;
            static readonly Color DistantTint = new Color(0.86f, 0.66f, 0.6f); // arka planın sıcak pusuna yakın
            static readonly string[] CoverSprites = { "yuz_cali_a", "yuz_cali_c", "yuz_top_a", "yuz_top_b", "yuz_top_c", "yuz_kaktus_b" };
            static readonly string[] DistantSprites =
            {
                "yuz_kaya_1", "yuz_kaya_2", "yuz_cali_b", "yuz_agac_1", "yuz_agac_2", "yuz_kaktus_a", "yuz_kaktus_c", "yuz_cali_a", "yuz_top_b",
            };
            static readonly string[] CaveSprites = { "mgr_dikit_1", "yuz_kaya_2", "yuz_kaya_1" };

            /// <summary>
            /// Açık havadaki her zemine önde küçük çalı ve taşlar, arkada puslu kaya ve ağaçlar; büyük nesnelerin
            /// yanına da çalı serper. Mağara tabanına seyrek taş. Yerleşim sabit tohumlu: her kurulumda aynı çıkar.
            /// </summary>
            public void ScatterGroundCover()
            {
                var random = new System.Random(4242);
                float Between(float a, float b) => a + (float)random.NextDouble() * (b - a);
                string Pick(string[] list) => list[random.Next(list.Length)];
                bool Indoors(float x) => indoors.Any(r => x >= r.xMin && x <= r.xMax);
                bool Free(float x, float half) => !occupied.Any(o => Mathf.Abs(o.x - x) < o.half + half);

                foreach (var g in grounds)
                {
                    if (g.xMax - g.xMin < 3f)
                        continue;
                    // Arka sıra: sürekli bir uzak bant, oyuncu ile gökyüzü arasını doldurur.
                    for (float x = g.xMin + Between(0.4f, 1.5f); x < g.xMax; x += Between(2.2f, 4.2f))
                        if (!Indoors(x))
                            Cover(Pick(DistantSprites), x, g, 0.72f, DistantTint, DistantOrder);
                    // Ön sıra: küçük çalılar ve taş öbekleri, çoğu yerde ikişer ikişer.
                    for (float x = g.xMin + Between(1f, 3f); x < g.xMax; x += Between(3f, 6.5f))
                    {
                        if (Indoors(x) || !Free(x, 0.7f))
                            continue;
                        Cover(Pick(CoverSprites), x, g, 1f, Color.white, CoverOrder);
                        if (random.NextDouble() < 0.5)
                            Cover(Pick(CoverSprites), x + Between(0.9f, 1.5f), g, 0.8f, Color.white, CoverOrder);
                    }
                }

                foreach (var d in bigDecor)
                    foreach (int side in new[] { -1, 1 })
                    {
                        float x = d.x + side * (d.half + Between(0.1f, 0.5f));
                        var g = grounds.FirstOrDefault(o => x >= o.xMin && x <= o.xMax && Mathf.Abs(o.top - d.y) < 0.01f);
                        if (g.xMax > g.xMin)
                            Cover(Pick(CoverSprites), x, g, 0.9f, Color.white, CoverOrder);
                    }

                foreach (var f in caveFloors)
                {
                    if (f.xMax - f.xMin < 4f)
                        continue;
                    for (float x = f.xMin + Between(1f, 4f); x < f.xMax; x += Between(5f, 9f))
                        if (Free(x, 0.6f))
                            Cover(Pick(CaveSprites), x, f, 0.55f, CaveTint, CoverOrder);
                }
            }

            // Görsel zeminin kenarından taşarsa havada kalır: sığmıyorsa koyulmaz.
            void Cover(string sprite, float x, (float xMin, float xMax, float top) surface, float scale, Color color, int order)
            {
                Sprite s = TestSceneBuilder.Prop(sprite);
                if (order == CoverOrder && sprite.StartsWith("yuz_top_"))
                    scale = 1f; // Çalı Faresi'nin gizli haliyle aynı boy: küçükse ayırt edilirdi
                float half = s.bounds.size.x * scale / 2f;
                if (x - half < surface.xMin || x + half > surface.xMax)
                    return;
                if (bareGround.Any(b => x + half > b.x0 && x - half < b.x1))
                    return;
                var sr = new GameObject(sprite).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(x, surface.top - 0.1f * scale, 0f);
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.sprite = s;
                sr.color = color;
                sr.sortingOrder = order;
            }

            // Duvara düşen yumuşak gölge: nesneyi arkasındaki kayaya bağlar.
            void Shadow(float wx, float y, float width)
            {
                glowSprite = glowSprite != null ? glowSprite : PlaceholderArt.Glow();
                var sr = new GameObject("Golge").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(wx, y, 0f);
                float unit = glowSprite.bounds.size.x;
                sr.transform.localScale = new Vector3(width * 1.5f / unit, 2.2f / unit, 1f);
                sr.sprite = glowSprite;
                sr.color = new Color(0f, 0f, 0f, 0.75f);
                sr.sortingOrder = -11;
            }

            // --- Boru ağı: arka duvarda, parıltının arkasında ---

            const int PipeOrder = -32;
            static readonly Color PipeTint = new Color(0.72f, 0.7f, 0.72f);
            const float PipeThickness = 0.5f;

            /// <summary>Dikey boru; iki ucu da birleşim parçasıyla biter.</summary>
            public void PipeUp(float x, float yMin, float yMax)
            {
                Sprite s = PlaceholderArt.PipeVertical();
                TiledArt(decor, Name("Boru"), s, new Vector2(x + OriginX, yMax), new Vector2(PipeThickness, yMax - yMin), PipeOrder).color = PipeTint;
                PipePart(PlaceholderArt.PipeJoint(), x, yMin);
                PipePart(PlaceholderArt.PipeJoint(), x, yMax);
            }

            /// <summary>Yatay boru; iki ucu da birleşim parçasıyla biter.</summary>
            public void PipeAcross(float xMin, float xMax, float y)
            {
                Sprite s = PlaceholderArt.PipeHorizontal();
                TiledArt(decor, Name("Boru"), s, new Vector2((xMin + xMax) / 2f + OriginX, y + PipeThickness / 2f), new Vector2(xMax - xMin, PipeThickness), PipeOrder).color = PipeTint;
                PipePart(PlaceholderArt.PipeJoint(), xMin, y);
                PipePart(PlaceholderArt.PipeJoint(), xMax, y);
            }

            public void PipeValve(float x, float y) => PipePart(PlaceholderArt.PipeValve(), x, y);

            void PipePart(Sprite s, float x, float y)
            {
                var sr = new GameObject(Name("BoruParca")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(x + OriginX, y, 0f);
                sr.sprite = s;
                sr.color = PipeTint;
                sr.sortingOrder = PipeOrder + 1;
            }

            /// <summary>Tavandan sarkan görsel (tavan_ ile başlayanlar). Kökü kayanın saçağını örter.</summary>
            public void Hang(string sprite, float x, float roofY)
            {
                var sr = new GameObject(sprite).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(x + OriginX, roofY + 0.12f, 0f);
                sr.sprite = TestSceneBuilder.Prop(sprite);
                sr.sortingOrder = 3;
                if (InCave)
                    sr.color = CaveTint;
            }

            /// <summary>Arka duvarı aydınlatan yumuşak parıltı.</summary>
            public void Glow(float x, float y, Color color, float radius, float flicker = 0f)
            {
                glowSprite = glowSprite != null ? glowSprite : PlaceholderArt.Glow();
                var sr = new GameObject(Name("Parilti")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(x + OriginX, y, 0f);
                sr.transform.localScale = Vector3.one * (radius * 2f / glowSprite.bounds.size.x);
                sr.sprite = glowSprite;
                sr.color = color;
                sr.sortingOrder = -30;
                sr.gameObject.AddComponent<AmbientGlow>().Configure(1.5f, 0.18f, flicker);
            }

            /// <summary>Direğinde fener asılı kazma küreği yığını; feneri gerçekten yanar.</summary>
            public void Fener(float x, float y)
            {
                Deco("mgr_fener", x, y);
                Glow(x - 0.39f, y + 1.44f, LampLight, 3f, 0.35f);
            }

            public void Drip(float x, float top, float bottom)
            {
                var sr = new GameObject(Name("Damla")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(x + OriginX, top, 0f);
                sr.transform.localScale = new Vector3(0.09f, 0.2f, 1f) * (1f / ctx.Solid.bounds.size.x);
                sr.sprite = ctx.Solid;
                sr.color = new Color(0.55f, 0.82f, 0.95f, 0.9f);
                sr.sortingOrder = 2;
                sr.gameObject.AddComponent<WaterDrip>().Configure(top, bottom);
            }

            /// <summary>Gidip gelen platform. Menzil kontrolünde yolunun tamamı tek yüzey sayılır.</summary>
            public void Mover(float centerX, float top, string sprite, Vector2 travel, float speed, float phase = 0f)
            {
                centerX += OriginX;
                GameObject go = OneWayProp("Hareketli", centerX, top, sprite);
                go.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                go.AddComponent<MovingPlatform>().Configure(travel, speed, phase);
                if (sprite == "tahta_kafes")
                    Rope(go.transform);
                float half = TestSceneBuilder.Prop(sprite).bounds.size.x * Surface(sprite).width / 2f;
                var surface = (centerX - half, centerX + half + travel.x, top);
                platforms.Add(surface);
                airPlatforms.Add(surface);
                if (travel.y > 0f)
                    lifts.Add(surface); // asansör: yüksekliği değişir, yanındaki yüzeylere yetişir
            }

            /// <summary>
            /// Elektriği kesik asansör (tools/gemini_asansor_isle.py): tabanı yerden biraz havada durur, tepesindeki lamba
            /// kırmızı yanıp söner. Saklı şalter (Lever) güç verince yeşile döner; Gila kafesteki kolu dille çekince
            /// kalkar ve Mover gibi gidip gelir. Dönen nesne şaltere bağlanır.
            /// </summary>
            public PoweredLift PowerLift(float centerX, float top, Vector2 travel, float speed)
            {
                const string sprite = "asansor_kafes";
                centerX += OriginX;
                GameObject go = OneWayProp("Asansor", centerX, top, sprite);
                go.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                go.AddComponent<MovingPlatform>().Configure(travel, speed, 0f);
                Rope(go.transform, sprite);
                float half = TestSceneBuilder.Prop(sprite).bounds.size.x * Surface(sprite).width / 2f;
                var surface = (centerX - half, centerX + half + travel.x, top);
                platforms.Add(surface);
                airPlatforms.Add(surface);
                lifts.Add(surface);

                // Tepedeki lamba: görseldeki sönük lambanın üstüne biner (yeri işleme betiğinin çıktısı, alt ortadan pivotlu)
                var lamp = new GameObject("Lamba").AddComponent<SpriteRenderer>();
                lamp.transform.SetParent(go.transform, false);
                lamp.transform.localPosition = new Vector2(LiftLampPx.x, LiftLampBottomPx) / 32f; // sönük lambanın tam üstü
                lamp.sprite = TestSceneBuilder.Prop("asansor_lamba_kirmizi");
                lamp.sortingOrder = 6;
                Light2D light = PointLight(go.transform, (Vector2)go.transform.position + LiftLampPx / 32f, new Color(1f, 0.25f, 0.2f), 2.2f, 1.1f);

                // Kafesin içindeki kol: dille çekilir (görseldeki kolun yeri)
                var lever = new GameObject("AsansorKolu") { layer = LayerMask.NameToLayer("Default") };
                lever.transform.SetParent(go.transform, false);
                lever.transform.localPosition = LiftLeverPx / 32f;
                var box = lever.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(0.6f, 0.8f);
                var control = lever.AddComponent<PowerLever>();
                SpriteRenderer hint = LeverHint(lever.transform, 2.6f); // kafesin tepesinin üstünde, lambaya binmesin
                // Kolun kendisi: kafes görselinden ayrıldı (inip kalkabilsin). Kare alt ortası kafesin alt ortasından piksel.
                var handle = new GameObject("Kol").AddComponent<SpriteRenderer>();
                handle.transform.SetParent(lever.transform, false);
                handle.transform.localPosition = (LiftHandlePx - LiftLeverPx) / 32f;
                handle.sprite = TestSceneBuilder.Prop("asansor_kol_yukari");
                handle.sortingOrder = 6;

                var lift = go.AddComponent<PoweredLift>();
                var so = new SerializedObject(lift);
                so.FindProperty("lamp").objectReferenceValue = lamp;
                so.FindProperty("lampRed").objectReferenceValue = TestSceneBuilder.Prop("asansor_lamba_kirmizi");
                so.FindProperty("lampGreen").objectReferenceValue = TestSceneBuilder.Prop("asansor_lamba_yesil");
                so.FindProperty("lampOff").objectReferenceValue = TestSceneBuilder.Prop("asansor_lamba_sonuk");
                so.FindProperty("lampLight").objectReferenceValue = light;
                so.FindProperty("powerSound").objectReferenceValue = Audio("siber_isinma");
                so.FindProperty("startSound").objectReferenceValue = Audio("kapi_zincir");
                so.FindProperty("deniedSound").objectReferenceValue = Audio("tambur_tik");
                so.ApplyModifiedPropertiesWithoutUndo();

                var cso = new SerializedObject(control);
                cso.FindProperty("role").enumValueIndex = (int)PowerLever.Role.LiftControl;
                cso.FindProperty("lift").objectReferenceValue = lift;
                cso.FindProperty("pullSound").objectReferenceValue = Audio("horoz_kurma");
                cso.FindProperty("slamSound").objectReferenceValue = Audio("tambur_kapanma");
                cso.FindProperty("hint").objectReferenceValue = hint;
                cso.FindProperty("sprite").objectReferenceValue = handle;
                cso.FindProperty("upSprite").objectReferenceValue = TestSceneBuilder.Prop("asansor_kol_yukari");
                cso.FindProperty("downSprite").objectReferenceValue = TestSceneBuilder.Prop("asansor_kol_asagi");
                // Kolun ucu (kol karesinin alt ortasından piksel): dil buraya yapışıp aşağı çeker
                cso.FindProperty("tipUp").vector2Value = new Vector2(-2.5f, 37f);
                cso.FindProperty("tipDown").vector2Value = new Vector2(-2.5f, 1f);
                cso.ApplyModifiedPropertiesWithoutUndo();
                return lift;
            }

            // tools/gemini_asansor_isle.py çıktısı: kafes görselinin alt ortasından piksel
            static readonly Vector2 LiftLampPx = new Vector2(15f, 76.5f), LiftLeverPx = new Vector2(17f, 37f);
            static readonly Vector2 LiftHandlePx = new Vector2(16.5f, 7f); // kol karesinin alt ortası
            const float LiftLampBottomPx = 71f; // lambanın alt kenarı: üst kirişin üstü

            static AudioClip Audio(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/{name}.wav");

            /// <summary>"J + dil" ipucu (sandıkla aynı): Gila yaklaşınca kolun üstünde belirir.</summary>
            static SpriteRenderer LeverHint(Transform parent, float height)
            {
                var hint = new GameObject("Ipucu").AddComponent<SpriteRenderer>();
                hint.transform.SetParent(parent, false);
                hint.transform.localPosition = new Vector3(0f, height, 0f);
                hint.sprite = TestSceneBuilder.Prop("sandik_ipucu");
                hint.sortingOrder = 24; // gizli odadaki kolun ipucu sahte kayanın (25) arkasında kalsın
                return hint;
            }

            /// <summary>Duvara asılı şalter: dille indirilince asansöre güç verir. y: şalterin alt kenarı.</summary>
            public void Lever(float x, float y, PoweredLift lift)
            {
                var go = new GameObject(Name("Salter")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x + OriginX, y, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = TestSceneBuilder.Prop("salter_yukari");
                sr.sortingOrder = 4;
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(0.7f, 0.9f);
                box.offset = new Vector2(0f, 0.4f);
                var lever = go.AddComponent<PowerLever>();
                var so = new SerializedObject(lever);
                so.FindProperty("role").enumValueIndex = (int)PowerLever.Role.PowerSwitch;
                so.FindProperty("lift").objectReferenceValue = lift;
                so.FindProperty("sprite").objectReferenceValue = sr;
                so.FindProperty("upSprite").objectReferenceValue = TestSceneBuilder.Prop("salter_yukari");
                so.FindProperty("downSprite").objectReferenceValue = TestSceneBuilder.Prop("salter_asagi");
                so.FindProperty("pullSound").objectReferenceValue = Audio("horoz_kurma");
                so.FindProperty("slamSound").objectReferenceValue = Audio("kapi_carpma");
                so.FindProperty("hint").objectReferenceValue = LeverHint(go.transform, 1.5f);
                so.ApplyModifiedPropertiesWithoutUndo();
                occupied.Add((x + OriginX, 0.5f));
            }

            // --- Derin Galeri sonu: halat hattı, dümen vanaları, çıkmaz boruları, labirent karanlığı ---

            /// <summary>
            /// Sonradan yıkılacak kaya tıkacı: yanındaki kayayla aynı derin toprak, tırmanılmaz katı duvar. Kenar süsü
            /// almaz (RockMass değil: süsleri yıkılınca havada kalırdı). Nesnesi döner, kapatılınca görseli ve çarpışması gider.
            /// </summary>
            public GameObject Plug(float xMin, float xMax, float yMin, float yMax)
            {
                xMin += OriginX;
                xMax += OriginX;
                var size = new Vector2(xMax - xMin, yMax - yMin);
                SpriteRenderer sr = TiledArt(geometry, Name("Tikac"), LayerArt(DeepArt), new Vector2((xMin + xMax) / 2f, yMax), size, 2);
                sr.gameObject.layer = LayerMask.NameToLayer("Default");
                var col = sr.gameObject.AddComponent<BoxCollider2D>();
                col.size = size;
                col.offset = new Vector2(0f, -size.y / 2f);
                sr.gameObject.AddComponent<NoClimbSurface>();
                return sr.gameObject;
            }

            /// <summary>Görünmez düşüş bölgesi: top'un altına düşen uçuruma düşmüş sayılır (ölür, checkpoint'te doğar).
            /// Uçurum karanlığı çizilmez: arka plan görünür kalır.</summary>
            public void FallZone(float xMin, float xMax, float top) =>
                PitKillZone(xMin + OriginX, xMax + OriginX, top + 4.5f);

            /// <summary>Dipsiz görünen kuyu: uçurum karanlığı çizilir, öldürme bölgesi yok (düşen killY'de ölür).
            /// İçinde başka yer (halatın indiği baca) olan derin boşluklar için.</summary>
            public void OpenPit(float xMin, float xMax, float top) => Pit(xMin + OriginX, xMax + OriginX, top, -35);

            /// <summary>
            /// Halat hattı (Zipline): kanca noktaları a (üst uç) ve b arasında gergin halat. Gila'nın kuyruğu kanca olur.
            /// Halat şeridi (tools/gemini_halat_isle.py halat_ip) iki uç arasında döndürülüp tekrar eder. İki ucu da
            /// halatın bağlandığı kazıkta; kazık yalnız yere/kayaya bağlanan uçta çizilir (havada asılı ip yok).
            /// Menzil kontrolünde halat, boyunca kayılan bir asansör gibi sayılır.
            /// </summary>
            public void Zipline(float x0, float y0, float x1, float y1, bool anchorStart, bool anchorEnd)
            {
                Vector2 a = new Vector2(x0 + OriginX, y0), b = new Vector2(x1 + OriginX, y1);
                var go = new GameObject(Name("HalatHatti"));
                go.transform.SetParent(actors);
                go.transform.position = (a + b) / 2f;
                go.AddComponent<DesertGecko.Environment.Zipline>().Configure(a, b, Audio("horoz_kurma"));

                Sprite rope = TestSceneBuilder.Prop("halat_ip");
                var sr = new GameObject("Halat").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(go.transform, false);
                sr.sprite = rope;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(Vector2.Distance(a, b) + 0.2f, rope.bounds.size.y);
                sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
                sr.sortingOrder = 9; // Gila'nın (10, 11) arkasında: kuyruk halatın önünden sarılır
                if (InCave)
                    sr.color = CaveTint;

                if (anchorStart)
                    RopeAnchor(a, 1);
                if (anchorEnd)
                    RopeAnchor(b, -1);
                float lo = Mathf.Min(a.y, b.y) - DesertGecko.Environment.Zipline.HookHeight;
                platforms.Add((Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x), lo));
                lifts.Add((Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x), lo));
            }

            // Halatın bağlandığı kazık (halat_kazik: solda kaya, sağa uzanan kiriş, düğüm kirişin ortasında).
            // toward: halatın uzandığı yön (kazık halata bakar).
            void RopeAnchor(Vector2 at, int toward)
            {
                Sprite s = TestSceneBuilder.Prop("halat_kazik");
                var sr = new GameObject(Name("HalatKazigi")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                // Düğüm görselin ortasında, alt orta pivotun ~yarım boy üstünde: düğüm halatın ucuna otursun.
                sr.transform.position = at - new Vector2(-toward * s.bounds.size.x * 0.12f, s.bounds.size.y * 0.5f);
                sr.sprite = s;
                sr.flipX = toward < 0;
                sr.sortingOrder = 8;
                if (InCave)
                    sr.color = CaveTint;
            }

            /// <summary>
            /// Dümen çarklı buhar vanası (SteamValve): duvara vidalı yuva, üstünde dille çevrilen dümen, yanında
            /// kırmızı yanıp sönen lamba (açılınca yeşil). x, y: çarkın merkezi. wallSide: yaslandığı duvar (-1 sol,
            /// 1 sağ); lamba duvardan uzak yana konur.
            /// </summary>
            public SteamValve HelmValve(float x, float y, int wallSide)
            {
                var go = new GameObject(Name("DumenVana")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x + OriginX, y, 0f);
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(1f, 1f);

                // Dikey boru ve vana gövdesi (tools/gemini_halat_isle.py vana_govde): gövdenin şişkin ortası çarkın
                // arkasında. Boy 1.5 birim: 1.5 aralıklı iki vana tek bir boru gibi birleşir.
                Sprite bodyArt = TestSceneBuilder.Prop("vana_govde");
                if (bodyArt != null)
                {
                    var body = new GameObject("Govde").AddComponent<SpriteRenderer>();
                    body.transform.SetParent(go.transform, false);
                    body.transform.localPosition = new Vector3(0f, -bodyArt.bounds.size.y * 0.48f, 0f);
                    body.sprite = bodyArt;
                    body.sortingOrder = 4;
                }
                // Dümen: ortadan pivotlu (SpriteImportRules), kendi merkezinde döner
                var wheel = new GameObject("Dumen").AddComponent<SpriteRenderer>();
                wheel.transform.SetParent(go.transform, false);
                wheel.sprite = TestSceneBuilder.Prop("vana_dumen");
                wheel.sortingOrder = 5;

                var lamp = new GameObject("Lamba").AddComponent<SpriteRenderer>();
                lamp.transform.SetParent(go.transform, false);
                lamp.transform.localPosition = new Vector3(-wallSide * 0.75f, 0.35f, 0f);
                lamp.sprite = TestSceneBuilder.Prop("asansor_lamba_kirmizi");
                lamp.sortingOrder = 6;

                var valve = go.AddComponent<SteamValve>();
                var so = new SerializedObject(valve);
                so.FindProperty("wheel").objectReferenceValue = wheel;
                so.FindProperty("lamp").objectReferenceValue = lamp;
                so.FindProperty("lampRed").objectReferenceValue = TestSceneBuilder.Prop("asansor_lamba_kirmizi");
                so.FindProperty("lampGreen").objectReferenceValue = TestSceneBuilder.Prop("asansor_lamba_yesil");
                so.FindProperty("lampOff").objectReferenceValue = TestSceneBuilder.Prop("asansor_lamba_sonuk");
                so.FindProperty("hint").objectReferenceValue = LeverHint(go.transform, 1.1f);
                so.FindProperty("turnSound").objectReferenceValue = Audio("horoz_kurma");
                so.FindProperty("openSound").objectReferenceValue = Audio("siber_isinma");
                so.ApplyModifiedPropertiesWithoutUndo();
                return valve;
            }

            /// <summary>
            /// Çıkmaz sokağın işareti: tavandan yere inen sağlam boru, tepesinde yeşil yanan lamba ("bu hat sağlam,
            /// burada iş yok"). Lamba hafifçe ışık saçar.
            /// </summary>
            public void DeadEndPipe(float x, float floorY, float ceilingY)
            {
                PipeUp(x, floorY, ceilingY);
                var lamp = new GameObject(Name("CikmazLamba")).AddComponent<SpriteRenderer>();
                lamp.transform.SetParent(decor);
                lamp.transform.position = new Vector3(x + OriginX + 0.32f, ceilingY - 0.75f, 0f);
                lamp.sprite = TestSceneBuilder.Prop("asansor_lamba_yesil");
                lamp.sortingOrder = PipeOrder + 3;
                // Işık yok: labirentin toprak örtüsüne vurup çıkmazın yerini uzaktan ele verirdi
            }

            /// <summary>
            /// Labirentin örtüsü ve karanlığı (MazeFog): zones (yerel x, dünya y). Dışarıdan her bölge tek parça, yanındaki
            /// kayayla aynı toprakla örtülü. İçeride örtü kalkar, bölgeyi koyu karanlık kaplar; Gila'nın etrafında küçük,
            /// kenarı yumuşak bir ışık deliği ve sıcak parıltı. radius: ışığın yarıçapı.
            /// </summary>
            public void MazeFog(Rect[] zones, float radius)
            {
                // Sıralar: parıltı 8, yumuşak kenar 29, karanlık 30, toprak örtü 31 (dışarıdan en önde).
                const int edgeOrder = 29, darkOrder = 30, soilOrder = 31;
                var root = new GameObject(Name("LabirentOrtusu"));
                root.transform.SetParent(actors);
                glowSprite = glowSprite != null ? glowSprite : PlaceholderArt.Glow();
                Sprite soil = LayerArt(DeepArt);
                var dark = new Color(0.07f, 0.045f, 0.035f, 0.97f);
                Vector2 unit = ctx.Solid.bounds.size;

                var areas = new Rect[zones.Length];
                var soilCovers = new SpriteRenderer[zones.Length];
                var darkness = new SpriteRenderer[zones.Length];
                for (int i = 0; i < zones.Length; i++)
                {
                    Rect r = zones[i];
                    r.x += OriginX;
                    areas[i] = r;
                    soilCovers[i] = TiledArt(root.transform, $"Toprak{i}", soil, new Vector2(r.center.x, r.yMax), r.size, soilOrder);
                    var d = new GameObject($"Karanlik{i}").AddComponent<SpriteRenderer>();
                    d.transform.SetParent(root.transform);
                    d.sprite = ctx.Solid;
                    d.color = dark;
                    d.transform.position = r.center;
                    d.transform.localScale = new Vector3(r.width / unit.x, r.height / unit.y, 1f);
                    d.sortingOrder = darkOrder;
                    d.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
                    darkness[i] = d;
                }

                var mask = new GameObject("IsikDeligi").AddComponent<SpriteMask>();
                mask.transform.SetParent(root.transform);
                mask.alphaCutoff = 0.5f;
                var edge = new GameObject("YumusakKenar").AddComponent<SpriteRenderer>();
                edge.transform.SetParent(root.transform);
                edge.sortingOrder = edgeOrder;
                var warm = new GameObject("Parilti").AddComponent<SpriteRenderer>();
                warm.transform.SetParent(root.transform);
                warm.sprite = glowSprite;
                warm.color = new Color(1f, 0.78f, 0.45f, 0.22f);
                warm.transform.localScale = Vector3.one * (radius * 1.8f / glowSprite.bounds.size.x);
                warm.sortingOrder = 8;
                root.AddComponent<MazeFog>().Configure(areas, soilCovers, darkness, mask, edge, warm, radius);
            }
            /// <summary>Yerde buruşuk not: dille (J) açılır, oyun durur, ekranın ortasında okunur (bilmece ipuçları).
            /// Yakında düşman varken açılmaz.</summary>
            public NotePickup Note(float x, float groundTop, string text)
            {
                var go = new GameObject(Name("Not")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x + OriginX, groundTop - 1f / 32f, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = TestSceneBuilder.Prop("not_kagit");
                sr.sortingOrder = 4;
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(0.9f, 0.8f);
                box.offset = new Vector2(0f, 0.4f);
                // Hafif parıltı: kâğıdın üstünde sönüp yanan açık bir kopya (yerde bir şey var)
                var glint = new GameObject("Parilti").AddComponent<SpriteRenderer>();
                glint.transform.SetParent(go.transform, false);
                glint.sprite = TestSceneBuilder.Prop("not_kagit");
                glint.color = new Color(1f, 0.95f, 0.7f, 0.4f);
                glint.sortingOrder = 5;
                var note = go.AddComponent<NotePickup>();
                var so = new SerializedObject(note);
                so.FindProperty("text").stringValue = text;
                so.FindProperty("paper").objectReferenceValue = TestSceneBuilder.Prop("not_sayfa"); // tools/gemini_asansor_isle.py
                so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(ParchmentFont);
                so.FindProperty("glint").objectReferenceValue = glint;
                so.FindProperty("hint").objectReferenceValue = LeverHint(go.transform, 1.1f);
                so.FindProperty("openSound").objectReferenceValue = Audio("sandik_acilma");
                so.ApplyModifiedPropertiesWithoutUndo();
                occupied.Add((x + OriginX, 0.6f));
                return note;
            }

            /// <summary>
            /// Yerdeki gizli tahta kapak (TrapDoor): x0..x1 arası delik, menteşe sağ uçta. Yol zemini tek parçadır (kapağın
            /// ayrı çarpışması yok: birleşim yerinde Gila da düşmanlar da takılırdı); kapak açılınca Gila deliğin üstündeyken
            /// zemin onu tutmaz. Not okunana kadar kapak görünmez (düz zemin); okununca belirir, dille halkasından kaldırılır.
            /// Delik ancak kapak kalkınca görünür. Çağrılmadan önce zemin (CarvedRock) kurulmuş olmalı.
            /// </summary>
            public TrapDoor TrapDoor(float x0, float x1, float floorY, float holeDepth, NotePickup note)
            {
                float wx0 = x0 + OriginX, wx1 = x1 + OriginX, width = wx1 - wx0;
                var root = new GameObject(Name("Kapak")) { layer = LayerMask.NameToLayer("Default") };
                root.transform.SetParent(actors);
                root.transform.position = new Vector3((wx0 + wx1) / 2f, floorY, 0f);
                var trigger = root.AddComponent<BoxCollider2D>();
                trigger.isTrigger = true;
                trigger.size = new Vector2(width, 1.2f);
                trigger.offset = new Vector2(0f, 0.5f);

                // Kapağın oturduğu tek parça yol zemini: deliğin ortasının hemen altındaki zemin çarpışması
                var probe = new Vector2((wx0 + wx1) / 2f, floorY - 0.3f);
                BoxCollider2D floor = geometry.GetComponentsInChildren<BoxCollider2D>()
                    .Where(c => c.gameObject.layer == ctx.GroundLayer && !c.isTrigger)
                    .FirstOrDefault(c =>
                    {
                        Vector2 center = (Vector2)c.transform.position + c.offset;
                        return Mathf.Abs(probe.x - center.x) <= c.size.x / 2f && Mathf.Abs(probe.y - center.y) <= c.size.y / 2f;
                    });
                if (floor == null)
                    Debug.LogWarning("[DesertGecko] Kapağın altında yol zemini bulunamadı.");

                // Kapak kalkınca görünen geçiş (tools/kapak_delik_yap.py): içi alttaki koridorun mağara rengi, kenarlarda
                // toprağın kesitinden mağaraya noktalı yumuşak geçiş; altı koridorun tavanına taşıp saydamlaşarak biter.
                // Yüzeyin toprağının ve pürüzlü kenarının önünde: açılınca ağızda toprak kalmasın.
                var hole = new GameObject("Delik").AddComponent<SpriteRenderer>();
                hole.transform.SetParent(root.transform);
                hole.sortingOrder = 6;
                Sprite holeArt = TestSceneBuilder.Prop("kapak_delik");
                if (holeArt != null)
                {
                    const float holeArtWidth = 2f, above = 3f / 32f; // iç genişlik 64 px; üst kenarı zeminin 3 px üstünde
                    hole.sprite = holeArt;
                    hole.transform.position = new Vector2((wx0 + wx1) / 2f, floorY + above - holeArt.bounds.size.y);
                    hole.transform.localScale = new Vector3(width / holeArtWidth, 1f, 1f);
                }
                else
                {
                    hole.sprite = ctx.Solid;
                    hole.color = CaveWallDark;
                    Vector2 holeUnit = ctx.Solid.bounds.size;
                    hole.transform.position = new Vector2((wx0 + wx1) / 2f, floorY - holeDepth / 2f);
                    hole.transform.localScale = new Vector3(width / holeUnit.x, (holeDepth + 0.1f) / holeUnit.y, 1f);
                }

                // Menteşe sağ uçta; kapak görseli (menteşesi solda çizilmiş) aynalanıp onun soluna uzanır
                var hinge = new GameObject("Mentese").transform;
                hinge.SetParent(root.transform, false);
                hinge.position = new Vector3(wx1 - 0.1f, floorY - 0.12f, 0f);
                Sprite art = TestSceneBuilder.Prop("yer_kapak");
                var board = new GameObject("Kapak").AddComponent<SpriteRenderer>();
                board.transform.SetParent(hinge, false);
                board.sprite = art;
                board.flipX = true;
                board.sortingOrder = 7; // açılınca deliğin önünde sarkar
                float artW = art != null ? art.bounds.size.x : width, artH = art != null ? art.bounds.size.y : 0.3f;
                board.transform.localPosition = new Vector3(-artW / 2f + 0.1f, -0.02f, 0f);

                var door = root.AddComponent<DesertGecko.Environment.TrapDoor>();
                var so = new SerializedObject(door);
                so.FindProperty("hinge").objectReferenceValue = hinge;
                so.FindProperty("floor").objectReferenceValue = floor;
                so.FindProperty("holeRange").vector2Value = new Vector2(wx0, wx1);
                so.FindProperty("holeOpen").objectReferenceValue = hole.gameObject;
                // Halka kapağın yakın (sol) ucunda, üstünde (tools/gemini_halat_isle.py yer_kapak)
                so.FindProperty("handleOffset").vector2Value = new Vector2(-artW * KapakHalkaX + 0.1f, artH * 0.9f);
                so.FindProperty("hint").objectReferenceValue = LeverHint(root.transform, 1.6f);
                so.FindProperty("pullSound").objectReferenceValue = Audio("horoz_kurma");
                so.FindProperty("creakSound").objectReferenceValue = Audio("kapi_zincir");
                so.FindProperty("slamSound").objectReferenceValue = Audio("kapi_carpma");
                so.FindProperty("revealSound").objectReferenceValue = Audio("tambur_tik");
                so.FindProperty("requiredNote").objectReferenceValue = note;
                so.ApplyModifiedPropertiesWithoutUndo();
                occupied.Add(((wx0 + wx1) / 2f, width / 2f));
                return door;
            }

            // yer_kapak görselinde halkanın menteşeden uzaklığı (genişliğe oran): halka karşı uçta
            const float KapakHalkaX = 0.86f;

            // Kafesin halatı tavana kadar uzansın: kafes görselinde kısa kesilmiş.
            void Rope(Transform cage, string sprite = "tahta_kafes")
            {
                const float length = 30f;
                float top = TestSceneBuilder.Prop(sprite).bounds.size.y;
                var sr = new GameObject("Halat").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(cage, false);
                sr.transform.localPosition = new Vector3(0f, top + length / 2f - 0.05f, 0f);
                Vector2 unit = ctx.Solid.bounds.size;
                sr.transform.localScale = new Vector3(0.12f / unit.x, length / unit.y, 1f);
                sr.sprite = ctx.Solid;
                sr.color = new Color32(0x6B, 0x4A, 0x2E, 0xFF);
                sr.sortingOrder = 0; // tavan kayasının arkasında kalır
            }

            /// <summary>Basılınca yıkılan tahta. Düşen tahta menzil kontrolünde yüzey sayılır: üstünden koşulur.</summary>
            public void Crumble(float centerX, float top, string sprite, bool staysFallen = false)
            {
                centerX += OriginX;
                var plank = OneWayProp("Curuk", centerX, top, sprite).AddComponent<CrumblingPlatform>();
                if (staysFallen)
                {
                    var so = new SerializedObject(plank);
                    so.FindProperty("staysFallen").boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                float half = TestSceneBuilder.Prop(sprite).bounds.size.x / 2f;
                platforms.Add((centerX - half, centerX + half, top));
            }

            /// <summary>Tavandan sarkan, oyuncu altına gelince düşen kaya.</summary>
            public void FallingRock(float x, float roofY)
            {
                var sr = new GameObject(Name("Sarkit")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(actors);
                sr.transform.position = new Vector3(x + OriginX, roofY + 0.2f, 0f); // kökü tavana gömülü
                sr.sprite = TestSceneBuilder.Prop("tavan_sarkit_1");
                sr.sortingOrder = 1; // tavanın arkasından sarksın
                sr.gameObject.AddComponent<FallingRock>();
            }

            /// <summary>
            /// Göçük tıkacı: tüneli tabandan tavana kapatan kaya blok, mağaranın kendi kaya dokusuyla (RockMass gibi) ve
            /// iki yanında kaya yüzüyle çizilir; üstündeki çatlaklar kırılabileceğini söyler. Kuyruk, mermi ve dil seker;
            /// yalnız patlama (yarasanın dinamiti) kırar: boyu boyunca taş parçaları fizikle saçılır, toz kalkar.
            /// Ground katmanında: dinamit çarpınca orada patlar. Yapışılıp tırmanılmaz.
            /// </summary>
            public void CrackedWall(float x, float floorY, float roofY, GameObject[] guards = null, bool onlyPlayerBlast = false)
            {
                // Görsel tavanın içine biraz uzanır ve iskelenin (gövde 1, saçak 2) arkasında çizilir: üstü kayaya gömülü,
                // iskelenin sarkıtları önüne sarkar; ek yeri görünmez.
                const float width = 2.4f, sink = 0.45f;
                float wx = x + OriginX, height = roofY - floorY, artTop = roofY + sink;
                SpriteRenderer block = TiledArt(actors, Name("GocukTikaci"), LayerArt(DeepArt), new Vector2(wx, artTop), new Vector2(width, height + sink), -1);
                GameObject go = block.gameObject;
                go.layer = ctx.GroundLayer;
                var box = go.AddComponent<BoxCollider2D>();
                box.size = new Vector2(width, height);
                box.offset = new Vector2(0f, -sink - height / 2f);
                // İki yanda kaya yüzü (mağara duvarlarının kenarı gibi)
                Sprite face = LayerArt(FaceArt);
                if (face != null)
                    foreach (int side in new[] { -1, 1 })
                    {
                        float fw = face.bounds.size.x;
                        SpriteRenderer edge = TiledArt(go.transform, "Yuz", face, new Vector2(wx + side * (width / 2f - fw / 2f), artTop), new Vector2(fw, height + sink), 0);
                        edge.flipX = side < 0;
                    }
                // Gevşek kaya damarları (mağaranın kendi damarları): tıkacın yığılmış taştan olduğunu, kırılabileceğini söyler
                Sprite[] loose = { LayerArt("mg_damar_kaya_iri"), LayerArt("mg_damar_kaya") };
                int n = 0;
                for (float y = roofY - 0.5f; y > floorY + 0.6f; y -= 1.4f, n++)
                {
                    Sprite art = loose[n % 2];
                    if (art == null)
                        continue;
                    var c = new GameObject("GevsekKaya").AddComponent<SpriteRenderer>();
                    c.transform.SetParent(go.transform);
                    c.transform.position = new Vector3(wx + (n % 2 == 0 ? -0.2f : 0.25f), y, 0f);
                    c.sprite = art;
                    c.flipX = n % 3 == 1;
                    c.sortingOrder = 0;
                }
                go.AddComponent<NoClimbSurface>();
                var rock = go.AddComponent<BreakableRock>();
                var so = new SerializedObject(rock);
                so.FindProperty("goldSparkle").boolValue = false;
                so.FindProperty("debrisChunks").intValue = 7;
                so.FindProperty("cinematic").boolValue = true;
                so.FindProperty("stumpHeight").floatValue = 0.55f;
                SetSprites(so.FindProperty("explosionFrames"), TrenFrames("tren_patlama"));
                SetSprites(so.FindProperty("dustFrames"), TrenFrames("tren_toz"));
                SetSprites(so.FindProperty("chunkSprites"), Enumerable.Range(0, 8).Select(i => TestSceneBuilder.Prop("enkaz_toprak_" + i))
                    .Where(c => c != null).ToArray()); // ortadan pivotlu: dönerek savrulur
                so.FindProperty("onlyPlayerBlast").boolValue = onlyPlayerBlast;
                if (guards != null)
                {
                    var list = guards.Where(g => g != null).Select(g => g.GetComponent<DesertGecko.Enemies.EnemyBase>()).Where(e => e != null).ToArray();
                    var prop = so.FindProperty("guards");
                    prop.arraySize = list.Length;
                    for (int i = 0; i < list.Length; i++)
                        prop.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                occupied.Add((wx, width / 2f));
            }

            static void SetSprites(SerializedProperty list, Sprite[] sprites)
            {
                list.arraySize = sprites.Length;
                for (int i = 0; i < sprites.Length; i++)
                    list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }

            /// <summary>
            /// Göçük: tavandaki kayalar (rockXs) ve galerinin destek kirişleri (beamXs, tabanı floorY). Oyuncu triggerX'i
            /// floorY hizasında geçince çöküş startX'ten sağa ilerler; kirişler kare kare kırılır, kayalar sırayla düşer.
            /// </summary>
            float[] pourXs;
            float pourFloor, pourCeiling;

            /// <summary>Bir sonraki CaveIn için: göçüğün üst kattaki yarıklardan alt tünele döküleceği yerler.</summary>
            float[] pourHalves;

            public void CaveInPours(float lowerFloor, float lowerCeiling, float[] xs, float[] gapHalves)
            {
                pourXs = xs.Select(x => x + OriginX).ToArray();
                pourHalves = gapHalves;
                pourFloor = lowerFloor;
                pourCeiling = lowerCeiling;
            }

            public void CaveIn(float trigger, float start, float floorY, float roofY, float sealX, float[] rockXs, float[] beamXs)
            {
                var rocks = new List<FallingRock>();
                foreach (float x in rockXs)
                {
                    var sr = new GameObject(Name("GocukKayasi")).AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(actors);
                    sr.transform.position = new Vector3(x + OriginX, roofY + 0.2f, 0f);
                    sr.sprite = TestSceneBuilder.Prop(rocks.Count % 2 == 0 ? "tavan_sarkit_1" : "tavan_sarkit_3");
                    sr.sortingOrder = 1;
                    var rock = sr.gameObject.AddComponent<FallingRock>();
                    rock.MakeManual();
                    rocks.Add(rock);
                }
                Sprite[] beamFrames = Enumerable.Range(0, 5).Select(i => TestSceneBuilder.Prop("mgr_destek_" + i)).ToArray();
                var beams = new List<SpriteRenderer>();
                foreach (float x in beamXs)
                    beams.Add(Prop(Name("DestekKirisi"), beamFrames[0], x + OriginX, floorY - 0.05f, -3)); // içinden geçilir

                // Mühür: görünmez çarpışma (Default: durdurur, tırmanılmaz). Görüntüsü göçük kütlesinin kendisi (CaveIn).
                var sealGo = new GameObject(Name("Muhur"));
                sealGo.transform.SetParent(actors);
                sealGo.transform.position = new Vector3(sealX + OriginX, floorY, 0f);
                var sealBox = sealGo.AddComponent<BoxCollider2D>();
                sealBox.size = new Vector2(1.4f, roofY - floorY + 0.2f);
                sealBox.offset = new Vector2(-0.7f, (roofY - floorY) / 2f + 0.1f);
                sealBox.enabled = false;

                var go = new GameObject(Name("Gocuk"));
                go.transform.SetParent(actors);
                go.AddComponent<DesertGecko.Environment.CaveIn>().Configure(trigger + OriginX, floorY - 0.5f, start + OriginX, floorY, roofY,
                    sealX + OriginX, rocks.ToArray(), beams.ToArray(), beamFrames, LayerArt(DeepArt),
                    Enumerable.Range(0, 8).Select(i => TestSceneBuilder.Prop("enkaz_toprak_" + i)).Where(c => c != null).ToArray(),
                    sealBox);
                if (pourXs != null)
                    go.GetComponent<DesertGecko.Environment.CaveIn>().ConfigurePours(pourXs, pourHalves, pourFloor, pourCeiling);
                pourXs = null;
            }

            SpriteRenderer Prop(string name, Sprite sprite, float wx, float y, int order)
            {
                var sr = new GameObject(name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(actors);
                sr.transform.position = new Vector3(wx, y, 0f);
                sr.sprite = sprite;
                sr.sortingOrder = order;
                if (InCave)
                    sr.color = CaveTint;
                return sr;
            }

            /// <summary>
            /// Kor taşı: lav gölünün üstünde tavandan sarkan sarkıt. Oyuncu reach kadar yaklaşınca düşer, ucu lava saplanır
            /// ve seconds boyunca tepesine basılır; ısınıp kızarır, sonra erir ve tavanda yeniden belirir.
            /// </summary>
            public void Floater(float x, float roofY, float lavaY, float seconds, float reach)
            {
                var sr = new GameObject(Name("KorSarkit")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(actors);
                sr.transform.position = new Vector3(x + OriginX, roofY + 0.2f, 0f);
                sr.sprite = TestSceneBuilder.Prop("tavan_sarkit_2"); // en enlisi: tepesi basılacak kadar geniş
                sr.sortingOrder = 1;
                // Tavanın süs sarkıtlarından ayrılsın: kor gibi turuncu, altında hafif ışık. "Turuncu sarkıt düşer" kuralı.
                sr.color = new Color(1f, 0.72f, 0.5f);
                sr.sharedMaterial = Unlit;
                Glow(x, roofY - 0.9f, OrangeLight, 1.6f, 0.25f);
                sr.gameObject.AddComponent<FallingRock>().ConfigureFloat(lavaY, seconds, reach);
                platforms.Add((x + OriginX - 0.6f, x + OriginX + 0.6f, lavaY + 0.5f));
            }

            /// <summary>Sıcak hava sütunu. flowY: menzil kontrolünde sütunun sayıldığı yükseklik.</summary>
            readonly HashSet<(float, float, float, float)> carvedSlabs = new HashSet<(float, float, float, float)>();

            public GameObject Thermal(float xMin, float xMax, float yMin, float yMax, float flowY, float lift = 6f)
            {
                xMin += OriginX;
                xMax += OriginX;
                var go = new GameObject(Name("SicakHava"));
                go.transform.SetParent(actors);
                go.transform.position = new Vector3((xMin + xMax) / 2f, (yMin + yMax) / 2f, 0f);
                go.AddComponent<BoxCollider2D>();
                go.AddComponent<Thermal>().Configure(new Vector2(xMax - xMin, yMax - yMin), lift, ctx.Solid);
                platforms.Add((xMin, xMax, flowY));
                return go;
            }

            /// <summary>
            /// Oyulmuş kaya bloğu (labirent): bounds'un tamamı kaya, open dikdörtgenleri boş koridor. Kaya, yarım
            /// birimlik ızgarada en büyük dikdörtgenlere bölünüp Slab olarak kurulur (zemin katmanı: üstünde yürünür,
            /// yanına yapışılıp tırmanılır). noClimbBelowX: bu x'in solundaki kaya parçalarına yapışılmaz (dış duvar).
            /// Koordinatlar yerel x, dünya y.
            /// </summary>
            public void CarvedRock(Rect bounds, Rect[] open, float noClimbBelowX)
            {
                const float cell = 0.5f;
                int w = Mathf.RoundToInt(bounds.width / cell), h = Mathf.RoundToInt(bounds.height / cell);
                var solid = new bool[w, h];
                for (int i = 0; i < w; i++)
                    for (int j = 0; j < h; j++)
                    {
                        var c = new Vector2(bounds.xMin + (i + 0.5f) * cell, bounds.yMin + (j + 0.5f) * cell);
                        solid[i, j] = !open.Any(r => r.Contains(c));
                    }
                bool Open(int i, int j) => i >= 0 && i < w && j >= 0 && j < h && !solid[i, j];
                // Yukarıdan aşağı, soldan sağa en büyük dikdörtgenler
                var used = new bool[w, h];
                for (int j = h - 1; j >= 0; j--)
                    for (int i = 0; i < w; i++)
                    {
                        if (!solid[i, j] || used[i, j])
                            continue;
                        int i1 = i;
                        while (i1 + 1 < w && solid[i1 + 1, j] && !used[i1 + 1, j])
                            i1++;
                        int j0 = j;
                        while (j0 - 1 >= 0 && Enumerable.Range(i, i1 - i + 1).All(k => solid[k, j0 - 1] && !used[k, j0 - 1]))
                            j0--;
                        for (int a = i; a <= i1; a++)
                            for (int b = j0; b <= j; b++)
                                used[a, b] = true;
                        float x0 = bounds.xMin + i * cell, x1 = bounds.xMin + (i1 + 1) * cell;
                        float top = bounds.yMin + (j + 1) * cell, bottom = bounds.yMin + j0 * cell;
                        bool openBelow = Enumerable.Range(i, i1 - i + 1).Any(k => Open(k, j0 - 1));
                        bool openAbove = Enumerable.Range(i, i1 - i + 1).Any(k => Open(k, j + 1));
                        Slab(x0, x1, top, top - bottom, fringe: openBelow, climbable: x0 >= noClimbBelowX, surface: openAbove);
                        carvedSlabs.Add(slabs[slabs.Count - 1]);
                    }
            }

            /// <summary>
            /// İçinden geçilen, oyuncu girince saydamlaşan sahte kaya. Arkasındaki odanın duvarı CaveWall'dan gelir.
            /// Odadaki her şeyin (sandık, altın, böcek, düşman) önünde çizilir: dışarıdan hiçbiri görünmez. Odayı belli
            /// eden yalnız kayanın kendisi: üstünde çatlaklar, altından ara ara sızan toz ve çatlaktan çakan altın pırıltısı
            /// (SecretWall).
            /// </summary>
            public void SecretRock(float xMin, float xMax, float yMin, float yMax)
            {
                xMin += OriginX;
                xMax += OriginX;
                var size = new Vector2(xMax - xMin, yMax - yMin);
                // Görsel, aynı hizada biten komşu kayaların üstüne de taşar: tek parça çizilir, alt yüzün katmanları ve
                // sarkıtlar kesintisiz sürer (iki ayrı parçanın dokusu sınırda kayıp dikiş gibi görünüyordu).
                const float eps = 0.05f;
                float vMin = xMin, vMax = xMax;
                foreach (var r in rockMasses)
                {
                    if (Mathf.Abs(r.yMin - yMin) > eps)
                        continue;
                    if (Mathf.Abs(r.xMax - xMin) < eps)
                        vMin = Mathf.Max(r.xMin, xMin - 4f);
                    if (Mathf.Abs(r.xMin - xMax) < eps)
                        vMax = Mathf.Min(r.xMax, xMax + 4f);
                }
                SpriteRenderer sr = TiledArt(geometry, Name("SahteKaya"), LayerArt(DeepArt), new Vector2((vMin + vMax) / 2f, yMax),
                    new Vector2(vMax - vMin, size.y), SecretOrder);
                var col = sr.gameObject.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = size;
                col.offset = new Vector2((xMin + xMax) / 2f - (vMin + vMax) / 2f, -size.y / 2f);
                Underside(sr.transform, vMin, vMax, yMin, size.y, SecretOrder);
                Fringe(sr.transform, vMin, vMax, yMin);
                // Sahte kayanın üstüne oturan kütlenin alt yüzü (açık renkli katmanlar) odanın genişliğinde bir dikdörtgen
                // çizip yeri ele veriyordu: kaldırılır, üstteki kaya doğrudan sahte kayanın dokusuna bağlanır.
                foreach (var r in rockMasses.Where(r => Mathf.Abs(r.yMin - yMax) < eps && r.xMin < xMax && r.xMax > xMin))
                    if (rockObjects.TryGetValue(r, out Transform rock))
                        foreach (Transform child in rock.Cast<Transform>().Where(c => c.name == "AltYuz" || c.name == "Sacak").ToList())
                            Object.DestroyImmediate(child.gameObject);
                foreach (SpriteRenderer child in sr.GetComponentsInChildren<SpriteRenderer>())
                    child.sortingOrder = SecretOrder;
                // Çatlaklar: kayanın alt yarısında, biri sola biri sağa yakın.
                Sprite crack = LayerArt("mg_damar_yarik");
                if (crack != null)
                {
                    foreach (float t in new[] { 0.3f, 0.72f })
                    {
                        var c = new GameObject("Catlak").AddComponent<SpriteRenderer>();
                        c.transform.SetParent(sr.transform);
                        c.transform.position = new Vector3(Mathf.Lerp(xMin, xMax, t), yMin + Mathf.Min(size.y * 0.75f, 2.6f), -0.05f);
                        c.sprite = crack;
                        c.flipX = t > 0.5f;
                        c.sortingOrder = SecretOrder + 1;
                        LightLeak(sr.transform, c);
                    }
                }
                sr.gameObject.AddComponent<SecretWall>();
                secretRocks.Add((xMin, xMax, yMin, yMax, sr.transform));
            }

            /// <summary>
            /// Kaya yüzünü saran dikensiz sarmaşık örtüsü (değince öldürmez; dikenli ThornWall'dan ayrı görsel).
            /// Görselin sık tarafı duvara oturur, gevşek dalları boşluğa sarkar; dikey olarak tekrar eder (tools/gemini_sarmasik_isle.py).
            /// x: duvarın yüzü, face: yüzün baktığı yön (1 sağa, -1 sola).
            /// </summary>
            public void WallIvy(float x, float yMin, float yMax, int face, int variant = 0) =>
                IvyColumn(decor, x, yMin, yMax, face, 4, variant);

            /// <summary>
            /// Son kurulan sahte kayanın yan yüzüne sarmaşık örtüsü: yandan girilen gizli odanın kapısı. Kayanın çocuğu,
            /// Gila içeri girince kayayla birlikte saydamlaşır.
            /// </summary>
            public void SecretVines(float x, float yMin, float yMax, int face, int variant = 0) =>
                IvyColumn(secretRocks[secretRocks.Count - 1].rock, x, yMin, yMax, face, SecretOrder + 2, variant);

            // Örtü çeşitleri: görsel adı, sık tarafı sağda mı, duvarın üstüne ne kadar biner (birim), ayrı sülük sayısı.
            // Sülükler (<ad>_sus_<n>) gövdeyle birlikte tekrar edince hep aynı yerde çıkıyordu: ayrı serpiştirilir.
            static readonly (string art, bool denseRight, float sink, int tendrils)[] IvyArts =
            {
                ("sarmasik_ortu", true, 0.8f, 0),     // sık kümeler, solda ince gövdeler
                ("sarmasik_ortu_2", false, 0.5f, 2),  // kuru yapraklı gövde; kıvrık sülükler ayrı
            };

            void IvyColumn(Transform parent, float x, float yMin, float yMax, int face, int order, int variant)
            {
                var (artName, denseRight, sink, tendrils) = IvyArts[variant % IvyArts.Length];
                Sprite art = LayerArt(artName);
                float width = art.bounds.size.x, wx = x + OriginX;
                // Sülüklerin yeri sütunun konumundan türeyen tohumla seçilir: her sütun farklı, her kurulumda aynı.
                var random = new System.Random(Mathf.RoundToInt(wx * 17f + yMin * 7f + variant));
                float height = yMax - yMin;
                SpriteRenderer sr = TiledArt(parent, Name("Sarmasik"), art, new Vector2(wx + face * (width / 2f - sink), yMax),
                    new Vector2(width, height), order);
                sr.flipX = denseRight == face > 0; // sık taraf duvara baksın
                sr.transform.position += Vector3.back * 0.06f;
                sr.color = CaveTint; // yalnız mağarada kullanılıyor

                // Sülükler: gövdenin dış kenarından, rastgele aralıkla; bazı yerlerde hiç yok.
                if (tendrils == 0)
                    return;
                float edge = wx + face * (width - sink);
                for (float y = yMax - 0.4f - (float)random.NextDouble(); y > yMin + 0.8f; y -= 1.1f + (float)random.NextDouble() * 1.8f)
                {
                    if (random.NextDouble() < 0.45)
                        continue;
                    Sprite t = LayerArt($"{artName}_sus_{random.Next(tendrils)}");
                    if (t == null || y - t.bounds.size.y < yMin)
                        continue;
                    var tr = new GameObject("Suluk").AddComponent<SpriteRenderer>();
                    tr.transform.SetParent(sr.transform);
                    float tw = t.bounds.size.x;
                    // Görselin pivotu üst orta: sol kenarı gövdenin kenarına oturur (sola bakan duvarda aynalanır).
                    tr.transform.position = new Vector3(edge + face * (tw / 2f - 0.1f), y, sr.transform.position.z);
                    tr.sprite = t;
                    tr.flipX = face < 0;
                    tr.sortingOrder = order;
                    tr.color = CaveTint;
                }
            }

            /// <summary>
            /// Gizli odanın çatlağından sızan ışık: yarığın siyah aralıklarına dağınık, soluk sıcak ışık pikselleri biner
            /// (mg_damar_yarik_isik, tools/yarik_isik_yap.py), içerideki fenerin ışığı çatlakta titrer. Oyuncu "bu kayanın
            /// arkasında bir şey var" desin. Kayanın çocuğu: girince saydamlaşır.
            /// </summary>
            void LightLeak(Transform rock, SpriteRenderer crack)
            {
                Sprite art = LayerArt("mg_damar_yarik_isik");
                if (art != null)
                {
                    var leak = new GameObject("CatlakIsigi").AddComponent<SpriteRenderer>();
                    leak.transform.SetParent(rock);
                    leak.transform.position = crack.transform.position + Vector3.back * 0.01f;
                    leak.sprite = art;
                    leak.flipX = crack.flipX;
                    leak.sortingOrder = crack.sortingOrder + 1;
                }
                // Görsel üst kenarından pivotlu: titreyen ışık çatlağın ortasında
                Vector2 middle = (Vector2)crack.transform.position + Vector2.down * (crack.sprite.bounds.size.y * 0.5f);
                PointLight(rock, middle, new Color(1f, 0.74f, 0.38f), 2.2f, 1.2f, 0.3f);
            }

            /// <summary>Sahte kayanın çizim sırası: odadaki her şeyin ve Gila'nın önünde (Gila girince kaya saydamlaşır).</summary>
            const int SecretOrder = 25;

            /// <summary>Dövüş odası: triggerX'i geçince giriş kapısı iner, xMin-xMax arasındaki düşmanlar ölünce kapılar kalkar.</summary>
            public void Arena(float xMin, float xMax, float triggerX, float floorY, float roofY)
            {
                xMin += OriginX;
                xMax += OriginX;
                triggerX += OriginX;
                float height = roofY - floorY;
                var go = new GameObject(Name("DovusOdasi"));
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(triggerX, floorY + height / 2f, 0f);
                var zone = go.AddComponent<BoxCollider2D>();
                zone.isTrigger = true;
                zone.size = new Vector2(1f, height);
                float doorHeight = height * GateDoorShare;
                go.AddComponent<ArenaGate>().Configure(Gate(xMin - 0.5f, floorY, height), Gate(xMax + 0.5f, floorY, height), doorHeight + 0.4f,
                    new Vector2(xMin, xMax), new Vector2(floorY - 1f, roofY));
            }

            const float GateDoorShare = 0.5f; // odanın alt yarısı ahşap kanat, üst yarısı tavandan sarkan taş

            // Tavandan inen kapı: üst yarısı tavandan sarkan sabit taş sütun, alt yarısı dikenli ahşap kanat.
            // Kanat açıkken taşın arkasına çekilir; altından geçilir. Default katmanında, Gila yapışamaz.
            Transform Gate(float x, float floorY, float height)
            {
                const float hidden = 1f, sink = 2f / 32f; // kanadın üstü hep taşın arkasında; alt dikenler zemine hafif gömülü
                float roofY = floorY + height;
                float doorHeight = height * GateDoorShare;
                float stoneBottom = floorY + doorHeight;

                // Taş sütun kayanın ve kanadın önünde: kanat açıkken arkasında saklanır, inerken altından çıkar.
                Sprite stoneSprite = TestSceneBuilder.Prop("tavan_kapi_ust");
                float stoneWidth = stoneSprite.rect.width / stoneSprite.pixelsPerUnit;
                SpriteRenderer stone = TiledArt(geometry, Name("KapiTasi"), stoneSprite, new Vector2(x, roofY + 0.15f),
                    new Vector2(stoneWidth, roofY + 0.15f - stoneBottom), 3);
                var stoneCol = stone.gameObject.AddComponent<BoxCollider2D>();
                stoneCol.size = new Vector2(stoneWidth - 0.2f, roofY - stoneBottom);
                stoneCol.offset = new Vector2(0f, -0.15f - stoneCol.size.y / 2f);

                Sprite wing = TestSceneBuilder.Prop("tavan_kapi_kanat");
                float width = wing.rect.width / wing.pixelsPerUnit;
                SpriteRenderer sr = TiledArt(geometry, Name("Kapi"), wing, new Vector2(x, stoneBottom + hidden), new Vector2(width, doorHeight + hidden + sink), 1);
                var col = sr.gameObject.AddComponent<BoxCollider2D>();
                col.size = new Vector2(width - 0.3f, doorHeight);
                col.offset = new Vector2(0f, -hidden - doorHeight / 2f);

                var gate = sr.gameObject.AddComponent<CeilingGate>();
                TestSceneBuilder.SetField(gate, "releaseSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/kapi_zincir.wav"));
                TestSceneBuilder.SetField(gate, "slamSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/kapi_carpma.wav"));
                TestSceneBuilder.SetField(gate, "riseSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/kapi_kalkma.wav"));
                TestSceneBuilder.SetField(gate, "dustSprite", TestSceneBuilder.Prop("kapi_toz"));
                return sr.transform;
            }

            public void Table(float centerX, float groundTop, string sprite)
            {
                var surface = Surface(sprite);
                TestSceneBuilder.PropPlatform(geometry, Name("Masa"), centerX + OriginX, groundTop, sprite, ctx.Tile, ctx.GroundLayer, onGround: true,
                    surfaceDepth: surface.depth, widthFactor: surface.width);
            }

            public void Plant(string sprite, float x, float groundTop)
            {
                occupied.Add((x + OriginX, 0.8f));
                TestSceneBuilder.PropDecor(decor, sprite, x + OriginX, groundTop, ctx.Tile);
            }

            public GameObject Scorpion(float x, float groundTop) => CombatSetupBuilder.Place(ctx.Combat.Scorpion, actors, Name("Akrep"), x + OriginX, groundTop);
            /// <summary>Bard: yarasa çağıran gitarist. Yarasalarını kendi getirir; yanına ayrıca Yarasa koyma.</summary>
            public void Bard(float x, float groundTop) => CombatSetupBuilder.Place(ctx.Combat.Bard, actors, Name("Bard"), x + OriginX, groundTop);
            public void Barmen(float x, float groundTop) => CombatSetupBuilder.Place(ctx.Combat.Barman, actors, Name("Barmen"), x + OriginX, groundTop);
            public void Serif(float x, float groundTop) => CombatSetupBuilder.Place(ctx.Combat.Deputy, actors, Name("Serif"), x + OriginX, groundTop);
            public GameObject Jackal(float x, float groundTop) => CombatSetupBuilder.Place(ctx.Combat.Jackal, actors, Name("Cakal"), x + OriginX, groundTop);
            public void Armadillo(float x, float groundTop) => CombatSetupBuilder.Place(ctx.Combat.Armadillo, actors, Name("Armadillo"), x + OriginX, groundTop);
            public void Diken(float x, float groundTop) => CombatSetupBuilder.Place(ctx.Combat.SpikeMutant, actors, Name("DikenMutanti"), x + OriginX, groundTop);
            /// <summary>Mavi Dev: sıçrayıp yere çarpan, şok dalgası çıkaran mini-boss. Önünde düz, geniş zemin ister.</summary>
            public void Dev(float x, float groundTop) => CombatSetupBuilder.Place(ctx.Combat.BlueGiant, actors, Name("MaviDev"), x + OriginX, groundTop);
            /// <summary>
            /// Siber Hatip: yerin biraz üstünde süzülüp ses halkası (yatay, çapraz, yukarı) ve dev frekans dalgası atar.
            /// Yuvasından en fazla 7 birim kayar: önünde düz zemin, yakınında saklanılacak kasa ve çıkılacak balkon iyi olur.
            /// </summary>
            public void Siber(float x, float groundTop) => CombatSetupBuilder.Place(ctx.Combat.CyberOrator, actors, Name("SiberHatip"), x + OriginX, groundTop);
            /// <summary>
            /// Altın damarlı kaya: kazmayla iki, dinamitle tek darbede kırılır, içinden kristal fırlar. İsteğe bağlı ödül;
            /// yolu kapatmaz, üstünden atlanabilir. Default katmanında: Gila'yı ve düşmanları durdurur.
            /// </summary>
            public void TreasureRock(float x, float groundTop)
            {
                x += OriginX;
                Sprite intact = TestSceneBuilder.Prop("kaya_damar_0");
                var go = new GameObject(Name("AltinKaya")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x, groundTop - 2f / 32f, 0f); // alt kenarı toprağa biraz gömülü
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = intact;
                sr.sortingOrder = 4;
                var box = go.AddComponent<BoxCollider2D>();
                Vector2 size = intact != null ? (Vector2)intact.bounds.size : new Vector2(1.25f, 1.4f);
                box.size = new Vector2(size.x * 0.85f, size.y * 0.9f);
                box.offset = new Vector2(0f, size.y * 0.45f);
                var rock = go.AddComponent<BreakableRock>();
                TestSceneBuilder.SetField(rock, "intactSprite", intact);
                TestSceneBuilder.SetField(rock, "crackedSprite", TestSceneBuilder.Prop("kaya_damar_1"));
                TestSceneBuilder.SetField(rock, "breakSound", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/kazma.wav"));
                TestSceneBuilder.SetField(rock, "rewardWeapon", AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Data/Weapons/Pompali.asset"));
                var drop = go.AddComponent<DesertGecko.Collectibles.CrystalDrop>();
                var so = new SerializedObject(drop);
                so.FindProperty("crystalPrefab").objectReferenceValue = ctx.Combat.Crystal != null
                    ? ctx.Combat.Crystal
                    : AssetDatabase.LoadAssetAtPath<DesertGecko.Collectibles.Crystal>("Assets/Prefabs/Crystal.prefab");
                so.FindProperty("minCount").intValue = 4;
                so.FindProperty("maxCount").intValue = 5;
                so.FindProperty("spawnOffset").vector2Value = new Vector2(0f, 0.8f);
                so.ApplyModifiedPropertiesWithoutUndo();
                occupied.Add((x, size.x / 2f));
            }

            /// <summary>
            /// Kertenkele sandığı: yalnız dille açılır, içinden altın saçılır. İsteğe bağlı ödül; yolu kapatmaz
            /// (tetikleyici collider, önünden geçilir). coins: saçılan altın sayısı.
            /// </summary>
            public void Chest(float x, float groundTop, int coins = 8)
            {
                x += OriginX;
                var frames = Enumerable.Range(0, 8).Select(i => TestSceneBuilder.Prop("sandik_" + i)).ToArray();
                var go = new GameObject(Name("Sandik")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x, groundTop - 1f / 32f, 0f); // ayakları zemine oturur
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = frames[0];
                sr.sortingOrder = 4;
                // Görsel kıvılcımlar için uzun; collider yalnız sandığın gövdesi (~1.2 x 1.1 birim, Gila boyunda).
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(1.15f, 1.05f);
                box.offset = new Vector2(0f, 0.52f);
                // İçerideki altının ışığı: başta sönük, aralıktan sızar, açılınca patlar.
                Light2D glow = PointLight(go.transform, new Vector2(x, groundTop + 0.85f), new Color(1f, 0.78f, 0.35f), 2.4f, 0f);
                // Gila yaklaşınca üstünde beliren ipucu: J tuşu ve dil (kilit dille açılır).
                var hint = new GameObject("Ipucu").AddComponent<SpriteRenderer>();
                hint.transform.SetParent(go.transform, false);
                hint.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                hint.sprite = TestSceneBuilder.Prop("sandik_ipucu");
                hint.sortingOrder = 24; // gizli odadaki sandığın ipucu sahte kayanın (25) arkasında kalsın
                glow.enabled = false;
                var chest = go.AddComponent<TreasureChest>();
                var so = new SerializedObject(chest);
                var list = so.FindProperty("frames");
                list.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                    list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                so.FindProperty("openSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sandik_acilma.wav");
                AssetDatabase.ImportAsset("Assets/Audio/sandik_gerilim.wav", ImportAssetOptions.ForceSynchronousImport);
                so.FindProperty("teaseSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sandik_gerilim.wav");
                so.FindProperty("glow").objectReferenceValue = glow;
                so.FindProperty("hint").objectReferenceValue = hint;
                so.ApplyModifiedPropertiesWithoutUndo();
                var drop = go.AddComponent<DesertGecko.Collectibles.CrystalDrop>();
                var dso = new SerializedObject(drop);
                dso.FindProperty("crystalPrefab").objectReferenceValue = ctx.Combat.Crystal != null
                    ? ctx.Combat.Crystal
                    : AssetDatabase.LoadAssetAtPath<DesertGecko.Collectibles.Crystal>("Assets/Prefabs/Crystal.prefab");
                dso.FindProperty("minCount").intValue = coins;
                dso.FindProperty("maxCount").intValue = coins + 2;
                dso.FindProperty("launchSpeed").floatValue = 6f;
                dso.FindProperty("spawnOffset").vector2Value = new Vector2(0f, 1f);
                dso.ApplyModifiedPropertiesWithoutUndo();
                occupied.Add((x, 0.9f));
            }

            /// <summary>Yerde duran silah (Assets/Data/Weapons/&lt;ad&gt;.asset): süresi dolmaz, ölünce yeniden konur.</summary>
            public void WeaponCache(float x, float groundTop, string weapon)
            {
                var data = AssetDatabase.LoadAssetAtPath<WeaponData>($"Assets/Data/Weapons/{weapon}.asset");
                if (data == null)
                {
                    Debug.LogWarning($"[DesertGecko] Silah verisi yok: {weapon} (önce Desert Gecko/Silahları Kur)");
                    return;
                }
                var go = new GameObject(Name("Silah_" + weapon));
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x + OriginX, groundTop, 0f);
                TestSceneBuilder.SetField(go.AddComponent<WeaponSpawner>(), "weapon", data);
            }

            public void Fare(float x, float groundTop) => CombatSetupBuilder.Place(ctx.Combat.TumbleweedMouse, actors, Name("CaliFaresi"), x + OriginX, groundTop);

            /// <summary>
            /// Haydut Yarasa: <paramref name="roofY"/> tavanın/telin alt yüzü; yarasa oraya asılı uyur.
            /// <paramref name="wakeHalfWidth"/> verilirse Gila yatayda bu kadar yaklaşınca uyanır (dövüş odasında odanın tamamı).
            /// </summary>
            public GameObject Yarasa(float x, float roofY, float wakeHalfWidth = 0f)
            {
                GameObject bat = CombatSetupBuilder.Place(ctx.Combat.BanditBat, actors, Name("Yarasa"), x + OriginX, roofY - 0.5f);
                if (wakeHalfWidth <= 0f)
                    return bat;
                var so = new SerializedObject(bat.GetComponent<BanditBat>());
                so.FindProperty("wakeHalfWidth").floatValue = wakeHalfWidth;
                so.ApplyModifiedPropertiesWithoutUndo();
                return bat;
            }

            /// <summary>Çalı Faresi'nin gizli haliyle aynı, zararsız çalı: oyuncu her çalıdan şüphelensin.</summary>
            public void SahteCali(float x, float groundTop) => Deco("yuz_top_a", x, groundTop);

            public GameObject Snake(float x, float groundTop) => CombatSetupBuilder.Place(ctx.Combat.Rattlesnake, actors, Name("Yilan"), x + OriginX, groundTop);
            public void Bug(float x, float y) => CombatSetupBuilder.Place(ctx.Combat.Bug, actors, Name("Bocek"), x + OriginX, y);
            public void Crystal(float x, float y) => CombatSetupBuilder.Place(ctx.Combat.Crystal, actors, Name("Kristal"), x + OriginX, y);
            /// <param name="reach">Checkpoint'i yakan sütunun boyu. Normalde uzun (üstünden atlayan da alsın); üstünde
            /// başka bir kat varsa (Göçük galerisinin iskelesi) kısaltılır: üst kattan geçen alt kattakini yakmasın.</param>
            public void Checkpoint(float x, float groundTop, float reach = 12f)
            {
                x += OriginX;
                checkpoints.Add(x);
                occupied.Add((x, 1f));
                GameObject cp = CombatSetupBuilder.Place(ctx.Combat.Checkpoint, actors, Name("Checkpoint"), x, groundTop);
                var col = cp.GetComponent<BoxCollider2D>();
                if (col != null && !Mathf.Approximately(reach, col.size.y))
                {
                    col.size = new Vector2(col.size.x, reach);
                    col.offset = new Vector2(col.offset.x, reach / 2f);
                }
            }

            public void CrystalLine(float x, float y, int n, float spacing, bool vertical = false)
            {
                for (int i = 0; i < n; i++)
                    Crystal(vertical ? x : x + i * spacing, vertical ? y + i * spacing : y);
            }

            /// <summary>Süzülüş yolunu gösteren kristal yayı (iki nokta arasında hafif bükülen çizgi).</summary>
            public void CrystalArc(float x0, float y0, float x1, float y1, int n)
            {
                for (int i = 0; i < n; i++)
                {
                    float t = n == 1 ? 0.5f : (float)i / (n - 1);
                    float sag = Mathf.Sin(t * Mathf.PI) * 0.6f;
                    Crystal(Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, t) + sag);
                }
            }

            /// <summary>
            /// Yön tabelası: kuma çakılı ahşap ok (tools/gemini_yon_oku_isle.py). dir: asagi, yukari, sag, sag_asagi,
            /// sag_yukari; "sol" ile başlayanlar sağdakinin aynası (sol, sol_asagi, sol_yukari). Oyuncuya yolu gösterir.
            /// </summary>
            /// <param name="order">çizim sırası; duvara çakılan tabela kayanın (2) önünde kalsın diye büyük verilir.</param>
            public GameObject ArrowSign(float x, float groundTop, string dir, int order = 0)
            {
                bool left = dir.StartsWith("sol");
                string art = "yon_oku_" + (left ? "sag" + dir.Substring(3) : dir);
                Sprite s = TestSceneBuilder.Prop(art);
                if (s == null)
                {
                    Debug.LogWarning($"[DesertGecko] Yön tabelası görseli yok: {art} (python tools/gemini_yon_oku_isle.py)");
                    return null;
                }
                float wx = x + OriginX;
                var sr = new GameObject(Name("YonOku")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(wx, groundTop - 0.1f, 0f); // kum yığını toprağa gömülsün
                sr.sprite = s;
                sr.flipX = left;
                sr.sortingOrder = order; // kaktüs ve süslerin (-1) önünde: yol gösteren tabela hiçbir şeyin arkasında kalmasın
                if (InCave)
                    sr.color = CaveTint;
                occupied.Add((wx, s.bounds.size.x / 2f));
                return sr.gameObject;
            }

            /// <summary>
            /// Vanalar açılınca yanan çıkış oku: yeşil ışıklı yön tabelası, başta kapalı (SteamLine açar). Labirentin
            /// loş perdesinin (9) önünde durur.
            /// </summary>
            public GameObject ExitArrow(float x, float groundTop, string dir)
            {
                GameObject arrow = ArrowSign(x, groundTop, dir, 12);
                if (arrow == null)
                    return null;
                arrow.GetComponent<SpriteRenderer>().color = Color.white;
                PointLight(arrow.transform, (Vector2)arrow.transform.position + Vector2.up * 0.8f, new Color(0.4f, 1f, 0.5f), 2.4f, 1.1f, 0.2f);
                arrow.SetActive(false);
                return arrow;
            }

            /// <summary>
            /// Duvara asılı aşağı ok (tools/yon_oku_asili_yap.py): demir kolu duvara çakılı, tahta zincirlerle boşluğa sarkar.
            /// x: duvarın yüzü, top: kolun üstü, face: yüzün baktığı yön (-1 sola, 1 sağa).
            /// </summary>
            public void WallArrow(float x, float top, int face)
            {
                Sprite s = TestSceneBuilder.Prop("yon_oku_asili");
                if (s == null)
                    return;
                var sr = new GameObject(Name("AsiliOk")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.sprite = s;
                sr.flipX = face > 0; // görselde kol sağda (sola bakan duvar)
                Bounds b = s.bounds;
                // Kolun plakası duvarın yüzüne biraz gömülür; pivot nerede olursa olsun üst kenar top'ta.
                float wallEdge = x + OriginX - face * 0.06f;
                float centerX = wallEdge + face * b.size.x / 2f;
                sr.transform.position = new Vector3(centerX - b.center.x * (face > 0 ? -1f : 1f), top - b.max.y, 0f);
                sr.sortingOrder = 5; // kayanın (2) ve yüzünün (3) önünde
                if (InCave)
                    sr.color = CaveTint;
            }

            /// <summary>
            /// Yer adı tabelası (kasaba, vadi, bölüm adı): iki direkli ahşap levha, yazı üstüne boyalı. Levha
            /// (tools/gemini_yer_tabelasi_isle.py) uçları sabit, ortası yan yana tekrar ederek yazının boyuna uzar.
            /// Parşömen değil: her zaman görünür, oyuncu yaklaşınca bir şey açılmaz. Satır sonu "\n" ile iki satır.
            /// </summary>
            public void PlaceSign(float x, float groundTop, string text)
            {
                Sprite board = TestSceneBuilder.Prop(PlaceSignArt);
                if (board == null)
                {
                    Debug.LogWarning($"[DesertGecko] Yer tabelası görseli yok: {PlaceSignArt} (python tools/gemini_yer_tabelasi_isle.py)");
                    return;
                }
                float wx = x + OriginX;
                var root = new GameObject(Name("YerTabelasi"));
                root.transform.SetParent(decor);
                root.transform.position = new Vector3(wx, groundTop - PlaceSignSinkPx / PlaceSignPpu, 0f);

                // Yazı: dünya-uzayı kanvas, 1 birim = 1 sanat pikseli; 4 kat çözünürlükte yumuşak (parşömenle aynı font)
                var canvasGo = new GameObject("Yazi", typeof(RectTransform));
                canvasGo.transform.SetParent(root.transform, false);
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = 1;
                canvas.referencePixelsPerUnit = PlaceSignPpu;
                var scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.dynamicPixelsPerUnit = 4f;
                scaler.referencePixelsPerUnit = PlaceSignPpu;
                var rect = (RectTransform)canvasGo.transform;
                rect.sizeDelta = new Vector2(400f, 60f);
                rect.localScale = Vector3.one / PlaceSignPpu;
                rect.localPosition = new Vector3(0f, PlaceSignTextCenterPx / PlaceSignPpu, 0f);
                Text label = UiKit.Label("Metin", canvasGo.transform, text, Vector2.zero, new Vector2(400f, 60f), PlaceSignFontSize, PlaceSignPaint);
                var font = AssetDatabase.LoadAssetAtPath<Font>(ParchmentFont);
                if (font != null)
                    label.font = font;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.lineSpacing = 0.95f;
                var shadow = label.gameObject.AddComponent<Shadow>(); // boya kenarı: koyu ahşapta okunsun
                shadow.effectColor = new Color(0.12f, 0.06f, 0.03f, 0.9f);
                shadow.effectDistance = new Vector2(0.6f, -0.6f);

                // Levha yazıya göre: en uzun satır + iki yan boşluk, en az görselin kendi boyu; tam piksel
                float width = Mathf.Max(board.rect.width, Mathf.Ceil(label.preferredWidth + 2f * PlaceSignPaddingPx));
                var sr = new GameObject("Levha").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(root.transform, false);
                sr.sprite = board;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                sr.size = new Vector2(width / PlaceSignPpu, board.rect.height / PlaceSignPpu);
                sr.sortingOrder = 0;
                canvas.sortingOrder = 1;
                if (InCave)
                    sr.color = CaveTint;
                occupied.Add((wx, width / PlaceSignPpu / 2f));
            }

            const string PlaceSignArt = "tabela_yer";          // Props klasöründe; SpriteImportRules kenarlığı ayarlar
            const float PlaceSignPpu = 32f;
            const float PlaceSignPaddingPx = 8f;                // yazı ile levhanın ucu arası
            const float PlaceSignTextCenterPx = 25.5f;          // levhanın ortası tabanından (tabela_yer.png: levha üstten 4-26. satır, boy 41)
            const float PlaceSignSinkPx = 2f;                   // kum yığınının dibi toprağa gömülür
            const int PlaceSignFontSize = 8;
            static readonly Color PlaceSignPaint = new Color32(0xF6, 0xE6, 0xC0, 0xFF);   // kirli beyaz boya

            /// <summary>Eğitim tabelası: oyuncu yaklaşınca üstünde parşömen açılır, ipucu harf harf yazılır (SignPost).</summary>
            public void Sign(float x, float groundTop, string text)
            {
                occupied.Add((x + OriginX, 0.6f));
                var root = new GameObject(Name("Tabela"));
                root.transform.SetParent(decor);
                root.transform.position = new Vector3(x + OriginX, groundTop, 0f);
                // Tahta tabela yok: parşömen kendisi tabeladır, oyuncu yaklaşınca havada açılır.
                // Dünya-uzayı kanvas: 1 kanvas birimi = 1 sanat pikseli (32 PPU). Yazı okunaklı olsun diye piksel
                // değil, 4 kat çözünürlükte yumuşak çizilir (dynamicPixelsPerUnit).
                var canvasGo = new GameObject("Balon", typeof(RectTransform));
                canvasGo.transform.SetParent(root.transform, false);
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = 50;
                canvas.referencePixelsPerUnit = ParchmentPpu;   // tekrar eden kâğıt dokusu sanat pikseliyle örtüşsün
                var scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.dynamicPixelsPerUnit = 4f;
                scaler.referencePixelsPerUnit = ParchmentPpu;
                var rect = (RectTransform)canvasGo.transform;
                rect.sizeDelta = new Vector2(320f, 80f);
                rect.localScale = Vector3.one * (ParchmentScale / ParchmentPpu);
                rect.localPosition = new Vector3(0f, ParchmentCenterY * ParchmentScale, 0f);
                var group = canvasGo.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;

                var scroll = UiKit.Rect("Parsomen", canvasGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                Sprite paperSprite = LoadParchment("parsomen_kagit");
                var reveal = UiKit.Rect("Acilan", scroll, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, ParchmentHeight));
                reveal.gameObject.AddComponent<RectMask2D>();
                var paper = UiKit.Rect("Kagit", reveal, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(77f, ParchmentHeight));
                var paperImage = paper.gameObject.AddComponent<Image>();
                paperImage.sprite = paperSprite;
                paperImage.type = Image.Type.Tiled;   // kenarlar sabit, orta yan yana: kâğıt yazının boyuna uzar
                paperImage.raycastTarget = false;
                Image Part(string name, string sprite, Transform parent)
                {
                    var r = UiKit.Rect(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                    var img = r.gameObject.AddComponent<Image>();
                    img.sprite = LoadParchment(sprite);
                    img.raycastTarget = false;
                    if (img.sprite != null)
                        r.sizeDelta = img.sprite.rect.size;   // 1 kanvas birimi = 1 sanat pikseli
                    return img;
                }
                Image left = Part("SolTutamak", "parsomen_sol", scroll);
                Image right = Part("SagTutamak", "parsomen_sag", scroll);
                Image rolled = Part("Rulo", "parsomen_rulo_0", scroll);

                Text label = UiKit.Label("Yazi", scroll, text, Vector2.zero, new Vector2(240f, 40f), ParchmentFontSize, ParchmentInk);
                var font = AssetDatabase.LoadAssetAtPath<Font>(ParchmentFont);
                if (font != null)
                    label.font = font;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;   // satırları yazı belirler, kâğıt ona uyar
                label.lineSpacing = 1f;

                var sign = root.AddComponent<SignPost>();
                TestSceneBuilder.SetField(sign, "bubble", group);
                var so = new SerializedObject(sign);
                so.FindProperty("scroll").objectReferenceValue = scroll;
                so.FindProperty("rolled").objectReferenceValue = rolled;
                SerializedProperty frames = so.FindProperty("rolledFrames");
                frames.arraySize = 2;
                frames.GetArrayElementAtIndex(0).objectReferenceValue = LoadParchment("parsomen_rulo_0");
                frames.GetArrayElementAtIndex(1).objectReferenceValue = LoadParchment("parsomen_rulo_1");
                so.FindProperty("reveal").objectReferenceValue = reveal;
                so.FindProperty("paper").objectReferenceValue = paper;
                so.FindProperty("leftRoller").objectReferenceValue = left.rectTransform;
                so.FindProperty("rightRoller").objectReferenceValue = right.rectTransform;
                so.FindProperty("label").objectReferenceValue = label;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            const string ParchmentArt = "Assets/Sprites/UI/Parsomen/";   // tools/parsomen_isle.py
            const string ParchmentFont = "Assets/Fonts/Merriweather-Bold.ttf";
            const float ParchmentPpu = 32f;
            const float ParchmentHeight = 57f;     // tutamak boyu (sanat pikseli)
            const float ParchmentCenterY = 2.75f;  // parşömenin ortası tabelanın dibinden (dünya birimi)
            const float ParchmentScale = 0.8f;     // sahnede az yer kaplasın (kullanıcı: parşömenler çok büyük)
            const int ParchmentFontSize = 10;      // sanat pikseli (1080p'de ~30 ekran pikseli)
            static readonly Color ParchmentInk = new Color32(0x3B, 0x24, 0x14, 0xFF);

            static Sprite LoadParchment(string name)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ParchmentArt + name + ".png");
                if (sprite == null)
                    Debug.LogWarning($"[DesertGecko] Parşömen görseli yok: {name} (python tools/parsomen_isle.py)");
                return sprite;
            }

            public void Goal(float x, float groundTop)
            {
                hasGoal = true;
                var root = new GameObject("Bitis");
                root.transform.SetParent(actors);
                root.transform.position = new Vector3(x + OriginX, groundTop, 0f);
                var col = root.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(1.2f, 3f);
                col.offset = new Vector2(0f, 1.5f);

                var pole = new GameObject("Direk").AddComponent<SpriteRenderer>();
                pole.transform.SetParent(root.transform, false);
                pole.sprite = poleSprite;
                pole.sortingOrder = 2;

                var flag = new GameObject("Bayrak").AddComponent<SpriteRenderer>();
                flag.transform.SetParent(root.transform, false);
                flag.transform.localPosition = new Vector3(0.12f, 2.35f, 0f);
                flag.sprite = flagSprite;
                flag.sortingOrder = 3;

                var goal = root.AddComponent<LevelGoal>();
                TestSceneBuilder.SetField(goal, "flag", flag.transform);
            }

            /// <summary>
            /// Zemin parçaları arasındaki her boşluğun Gila'nın menzilinde olduğunu kontrol eder.
            /// Boşlukta platform varsa geçiş platformla sağlanıyor sayılır.
            /// </summary>
            public int Validate(string levelName)
            {
                int warnings = 0;
                void Warn(string message)
                {
                    warnings++;
                    Debug.LogWarning($"[DesertGecko][{levelName}] {message}");
                }

                if (!hasGoal) Warn("Bitiş noktası yok.");
                var sorted = grounds.OrderBy(g => g.xMin).ToList();
                bool spawnOnGround = sorted.Any(g => Spawn.x >= g.xMin && Spawn.x <= g.xMax && Mathf.Abs(Spawn.y - g.top) < 0.5f);
                if (!spawnOnGround) Warn("Başlangıç noktası bir zeminin üst yüzeyinde değil.");

                // Zeminler ve havadaki platformlar tek bir yüzey zinciri: soldan sağa her adım menzilde mi?
                var surfaces = sorted.Concat(platforms).OrderBy(s => s.xMin).ToList();
                for (int i = 0; i + 1 < surfaces.Count; i++)
                {
                    var a = surfaces[i];
                    // Bir sonraki yüzey: a'nın sağ kenarından sonra başlayan en yakın yüzey.
                    var next = surfaces.Skip(i + 1).Where(s => s.xMax > a.xMax).OrderBy(s => s.xMin).FirstOrDefault();
                    if (next.xMax <= a.xMax)
                        continue;
                    float gap = next.xMin - a.xMax;
                    float rise = next.top - a.top;
                    if (Mathf.Abs(gap) < 0.01f && Mathf.Abs(rise) < 0.01f && grounds.Contains(a) && grounds.Contains(next))
                        Warn($"x={a.xMax:0.#}: aynı yükseklikte bitişik iki zemin, birleşim yerinde karakter takılır; tek parça yapın.");
                    if (gap <= 0f)
                        continue; // bitişik/üst üste: yükseliyorsa duvar, Gila tırmanır

                    bool reachable = (rise <= SingleJumpRise && gap <= SingleJumpGap)
                        || (gap <= SingleJumpGap && (lifts.Contains(a) || lifts.Contains(next)))
                        || (rise <= DoubleJumpRise && gap <= DoubleJumpGap)
                        || (rise > 0f && gap <= ClingGap && grounds.Contains(next) && !unclimbable.Contains(next)) // platformun yüzüne yapışılmaz
                        || (rise <= 0f && gap <= MaxApexRun + (MaxApexRise - rise) * GlideRunPerDrop); // çift zıpla + süzül
                    // Çatıdan atlanamıyorsa altındaki zemine inilir; o zeminin devamı kendi sırasında denetlenir.
                    if (!reachable)
                        reachable = surfaces.Any(g => g.xMin <= a.xMax && g.xMax >= a.xMax && g.top < a.top - 0.01f);
                    if (!reachable)
                        reachable = IsTeleport(a.xMax, next.xMin); // ara sahne oyuncuyu taşır (tren kazası)
                    if (!reachable)
                        Warn($"x={a.xMax:0.#}→{next.xMin:0.#} arası {gap:0.#} birimlik boşluk ({rise:+0.#;-0.#;0} yükseklik) Gila'nın menzili dışında.");
                }

                // En uzun süzülüş (çift zıplama + süzülme) bir checkpoint'in üstünden geçiyorsa
                // oyuncu bölümü atlayabilir.
                for (int i = 0; i + 1 < sorted.Count; i++)
                {
                    var a = sorted[i];
                    if (sorted[i + 1].xMin - a.xMax <= 0f)
                        continue;
                    float landing = MaxGlideLanding(a, sorted.Skip(i + 1));
                    foreach (float cp in checkpoints.Where(cp => cp > sorted[i + 1].xMax && cp < landing))
                        Warn($"x={a.xMax:0.#} kenarından süzülen oyuncu x={landing:0.#}'e iniyor, x={cp:0.#} checkpoint'ini içeren bölüm atlanıyor.");
                }
                return warnings;
            }

            /// <summary>Kenardan en uzun süzülüşün ilk değdiği zemin noktası (yüzüne çarpma ya da üstüne iniş).</summary>
            static float MaxGlideLanding((float xMin, float xMax, float top) from, IEnumerable<(float xMin, float xMax, float top)> rest)
            {
                float apexX = from.xMax + MaxApexRun, apexY = from.top + MaxApexRise;
                float HeightAt(float x) => x <= apexX ? apexY : apexY - (x - apexX) / GlideRatio;
                foreach (var g in rest)
                {
                    if (HeightAt(g.xMin) <= g.top)
                        return g.xMin; // yüzüne çarpar
                    if (HeightAt(g.xMax) <= g.top)
                        return apexX + (apexY - g.top) * GlideRatio;
                }
                return float.PositiveInfinity;
            }
        }
    }
}
