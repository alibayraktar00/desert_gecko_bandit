using UnityEditor;
using UnityEngine;

namespace DesertGecko.EditorTools
{
    /// <summary>
    /// Assets/Sprites altındaki görseller için piksel sanat içe aktarma ayarları:
    /// Sprite, 32 PPU, Point filtre, sıkıştırmasız. Gila kareleri ayak hizasından,
    /// arka plan katmanları ve düşman kareleri alt kenarından pivotlanır (gökyüzü ortadan).
    /// _Gelen klasörü (Gemini'nin ham çıktıları) dokunulmadan bırakılır.
    /// </summary>
    public class SpriteImportRules : AssetPostprocessor
    {
        public const string GilaFolder = "Assets/Sprites/Player/Gila/";
        public const string BackgroundFolder = "Assets/Sprites/Environment/Background/";
        public const string PropsFolder = "Assets/Sprites/Environment/Props/";
        public const string GroundFolder = "Assets/Sprites/Environment/Ground/";
        public const string EnemiesFolder = "Assets/Sprites/Enemies/";
        public const string LayerArtFolder = "Assets/Sprites/Environment/Katman/";
        public const string ParchmentFolder = "Assets/Sprites/UI/Parsomen/";
        const float ParchmentPaperBorder = 12f; // tools/parsomen_isle.py PAPER_BORDER
        const float PlaceSignBorder = 25f;      // tabela_yer.png: direk ve kum yığını uçlarda sabit, ortadaki 37 px tekrar eder
        const string SpritesFolder = "Assets/Sprites/";
        const string RawFolder = "Assets/Sprites/_Gelen/";
        const float PlatformCap = 30f; // tools/platform_paketi_isle.py CAP ile aynı

        // tools/gemini_sprite_isle.py: 64x64 tuval, ayaklar 48. satırda -> alttan 16/64
        static readonly Vector2 GilaPivot = new Vector2(0.5f, 0.25f);

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(SpritesFolder) || assetPath.StartsWith(RawFolder))
                return;

            bool isGila = assetPath.StartsWith(GilaFolder);
            bool isBackground = assetPath.StartsWith(BackgroundFolder);
            bool isProp = assetPath.StartsWith(PropsFolder);
            bool isGround = assetPath.StartsWith(GroundFolder);
            bool isEnemy = assetPath.StartsWith(EnemiesFolder);
            bool isLayerArt = assetPath.StartsWith(LayerArtFolder);
            bool isParchment = assetPath.StartsWith(ParchmentFolder);
            // Bu klasörlerdeki görseller script ile üretiliyor, ayarları hep zorla.
            // Diğerlerinde elle yapılan değişikliklere saygı duy.
            if (!isGila && !isBackground && !isProp && !isGround && !isEnemy && !isLayerArt && !isParchment && !assetImporter.importSettingsMissing)
                return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            if (isGila)
            {
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = GilaPivot;
                importer.SetTextureSettings(settings);
            }
            else if (isParchment)
            {
                // Eğitim parşömeni (UI Image): kâğıdın uçları sabit, ortası yan yana tekrar eder (Image.Type.Tiled).
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteBorder = assetPath.EndsWith("parsomen_kagit.png")
                    ? new Vector4(ParchmentPaperBorder, 0f, ParchmentPaperBorder, 0f) : Vector4.zero;
                importer.SetTextureSettings(settings);
            }
            else if (isBackground)
            {
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                bool isSky = assetPath.Contains("gokyuzu");
                settings.spriteAlignment = (int)(isSky ? SpriteAlignment.Center : SpriteAlignment.BottomCenter);
                settings.spriteMeshType = SpriteMeshType.FullRect; // yan yana tekrar (Tiled) için gerekli
                importer.SetTextureSettings(settings);
            }
            else if (isProp || isEnemy)
            {
                // Kaktüsler ve düşmanlar yere, platformlar üst kenarlarından yerleştirilir; hepsi için alt orta pivot.
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                // tavan_ ile başlayanlar (sarkıt, kök, zincir) üst kenarından asılır.
                bool hangs = System.IO.Path.GetFileName(assetPath).StartsWith("tavan_");
                // enkaz_ ile başlayanlar (göçükte savrulan toprak topakları) fizikle döner: ortadan pivotlu.
                bool tumbles = System.IO.Path.GetFileName(assetPath).StartsWith("enkaz_");
                settings.spriteAlignment = (int)(tumbles ? SpriteAlignment.Center : hangs ? SpriteAlignment.TopCenter : SpriteAlignment.BottomCenter);
                if (assetPath.EndsWith("vana_dumen.png"))
                {
                    // Dümen çarkı kendi merkezinde döner.
                    settings.spriteAlignment = (int)SpriteAlignment.Center;
                }
                else if (assetPath.EndsWith("halat_ip.png"))
                {
                    // Halat hattının şeridi: iki kazık arasında döndürülüp boyunca tekrar eder, ortadan pivotlu.
                    settings.spriteAlignment = (int)SpriteAlignment.Center;
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                }
                else if (assetPath.EndsWith("tavan_kapi_kanat.png"))
                {
                    // Dövüş odası kapısı odanın boyuna uzar: kirişler ve dikenler sabit, ortadaki tahtalar tekrar eder.
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    settings.spriteBorder = new Vector4(0f, 11f, 0f, 11f);
                }
                else if (assetPath.EndsWith("tabela_yer.png"))
                {
                    // Yer adı tabelası: direkli uçlar sabit, levhanın ortası yazının boyuna göre yan yana tekrar eder.
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    settings.spriteBorder = new Vector4(PlaceSignBorder, 0f, PlaceSignBorder, 0f);
                }
                else if (assetPath.EndsWith("tavan_kapi_ust.png"))
                {
                    // Kapının üstündeki taş sütun: topraklı üst kenar sabit, iki tuğla sırası tekrar eder.
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    settings.spriteBorder = new Vector4(0f, 15f, 0f, 9f);
                }
                else if (System.IO.Path.GetFileName(assetPath).StartsWith("banka_"))
                {
                    // Harabe banka (Level 1): döşeme, duvar ve korniz yan yana tekrar eder (Tiled), paneller gerilir.
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                }
                else if (System.IO.Path.GetFileName(assetPath).StartsWith("tapinak_") || System.IO.Path.GetFileName(assetPath).StartsWith("vaha_su")
                    || assetPath.EndsWith("/kapi_sutun.png") || assetPath.EndsWith("/kapi_esik.png")
                    || System.IO.Path.GetFileName(assetPath).StartsWith("misir_") || System.IO.Path.GetFileName(assetPath).StartsWith("akb_"))
                {
                    // Kuru Vaha (Level 1): tapınak duvarı, friz ve su parçaları yan yana / üst üste tekrar eder (Tiled).
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                }
                importer.SetTextureSettings(settings);
            }
            else if (isLayerArt)
            {
                // Hepsi üst kenarından pivotlu ve yan yana tekrar eder; kaya çıkıntısının uçları tekrar etmez.
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                // Mağara arka duvarı her odanın tabanına oturur: alt kenarından pivotlu, kısalırsa üstü kesilir.
                settings.spriteAlignment = (int)(assetPath.EndsWith("mg_arka.png") ? SpriteAlignment.BottomCenter : SpriteAlignment.TopCenter);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                if (assetPath.EndsWith("kaya_kenar.png"))
                    settings.spriteBorder = new Vector4(16f, 0f, 16f, 0f);
                // Geçirgen platformlar (tools/platform_paketi_isle.py): uçlar sabit, orta tekrar eder.
                if (System.IO.Path.GetFileName(assetPath).StartsWith("plat_"))
                    settings.spriteBorder = new Vector4(PlatformCap, 0f, PlatformCap, 0f);
                importer.SetTextureSettings(settings);
                // Mağara arka duvarı küçük bir kaynaktan geliyor: oda boyunu kaplasın diye büyütülür. 16'da pikseller
                // kaba kare görünüyordu; 22 oda yüksekliğine (~8.7 birim) yetiyor, pikseller daha ince.
                // Mağara parçaları (tools/magara_parca_yap.py) bandla aynı piksel boyunda olsun.
                if (assetPath.EndsWith("mg_arka.png") || System.IO.Path.GetFileName(assetPath).StartsWith("mg_parca_"))
                    importer.spritePixelsPerUnit = 22;
            }
            else if (isGround)
            {
                // Zemin dokusu üst kenarından pivotlu: blok yüzeyine oturur, aşağı doğru yan yana tekrar eder.
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.TopCenter;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
            }
        }

        /// <summary>
        /// Katman görsellerini zorla yeniden içe aktarır. Kurallar değişip görsel aynı kalınca Unity eski ayarı tutar
        /// (ör. pivot); bu menü yeni kuralı uygular.
        /// </summary>
        [MenuItem("Desert Gecko/Katman Görsellerini Yeniden İçe Aktar")]
        public static string ReimportLayerArt()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { LayerArtFolder.TrimEnd('/') });
            foreach (string guid in guids)
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            return guids.Length + " görsel";
        }

        /// <summary>Harabe banka görsellerini (Props/banka_*) yeni kuralla (FullRect) yeniden içe aktarır.</summary>
        public static string ReimportBankArt()
        {
            string[] guids = AssetDatabase.FindAssets("banka_ t:Texture2D", new[] { PropsFolder.TrimEnd('/') });
            foreach (string guid in guids)
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            return guids.Length + " görsel";
        }

        /// <summary>Kuru Vaha görsellerini (Props/tapinak_*, vaha_su*) yeni kuralla (FullRect) yeniden içe aktarır.</summary>
        public static string ReimportOasisArt()
        {
            int count = 0;
            foreach (string filter in new[] { "tapinak_ t:Texture2D", "vaha_su t:Texture2D", "kapi_sutun t:Texture2D", "kapi_esik t:Texture2D", "misir_ t:Texture2D", "akb_ t:Texture2D" })
                foreach (string guid in AssetDatabase.FindAssets(filter, new[] { PropsFolder.TrimEnd('/') }))
                {
                    AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
                    count++;
                }
            return count + " görsel";
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (string path in imported)
            {
                if (path.StartsWith(GilaFolder) && path.EndsWith(".png"))
                {
                    EditorApplication.delayCall -= GilaSpriteBinder.Bind;
                    EditorApplication.delayCall += GilaSpriteBinder.Bind;
                    return;
                }
            }
        }
    }
}
