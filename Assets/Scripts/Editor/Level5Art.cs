using UnityEngine;

namespace DesertGecko.EditorTools
{
    /// <summary>
    /// Level 5'in yeni mekaniklerinin geçici piksel görselleri (Assets/Sprites/Placeholder). Gerçek görseller
    /// (Gemini) gelince LevelPainter'daki çağrılar Props'taki dosyalara çevrilir.
    /// </summary>
    public static class Level5Art
    {
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Color32 SandLight = new Color32(0xEC, 0xCF, 0x8E, 0xFF), Sand = new Color32(0xD9, 0xB3, 0x6C, 0xFF),
            SandDark = new Color32(0xB9, 0x8E, 0x4E, 0xFF), SandShadow = new Color32(0x8F, 0x6A, 0x3A, 0xFF),
            QuickTop = new Color32(0xC8, 0x9E, 0x5C, 0xFF), Quick = new Color32(0xA8, 0x80, 0x48, 0xFF), QuickDeep = new Color32(0x7C, 0x5A, 0x32, 0xFF);

        static readonly Vector2 Center = new Vector2(0.5f, 0.5f), BottomCenter = new Vector2(0.5f, 0f), TopCenter = new Vector2(0.5f, 1f),
            BottomLeft = Vector2.zero, LeftCenter = new Vector2(0f, 0.5f);

        static int Hash(int x, int y) => (x * 73856093 ^ y * 19349663) & 0x7fffffff;

        // --- Kum ---

        /// <summary>Kumun üstüne serilen dalgalı kum şeridi (yatay tekrar eder).</summary>
        public static Sprite SandStrip() => PlaceholderArt.Create("l5_kum_serit", 32, 16, TopCenter, c =>
        {
            for (int x = 0; x < 32; x++)
            {
                int wave = (int)(Mathf.Sin(x / 32f * Mathf.PI * 2f) * 1.5f + 1.5f);
                for (int y = 0; y < 13 + wave; y++)
                {
                    Color32 col = y >= 11 + wave ? SandLight : (y + x / 3) % 5 == 0 ? SandDark : Sand;
                    if (y < 3 && Hash(x, y) % 3 == 0)
                        continue; // alt kenar toprağa dağılır
                    c.Set(x, y, col);
                }
            }
        });

        /// <summary>Bataklık kumun gövdesi (her yöne tekrar eder): koyu, ıslak, kabarcıklı.</summary>
        public static Sprite QuicksandBody() => PlaceholderArt.Create("l5_bataklik_govde", 32, 32, TopCenter, c =>
        {
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                int h = Hash(x, y) % 23;
                Color32 col = h == 0 ? QuickDeep : h == 1 ? QuickTop : (x + y * 2) % 11 == 0 ? QuickDeep : Quick;
                c.Set(x, y, col);
            }
        });

        /// <summary>Bataklığın yüzeyi: girdaplı açık kum çizgisi.</summary>
        public static Sprite QuicksandSurface() => PlaceholderArt.Create("l5_bataklik_yuzey", 32, 16, TopCenter, c =>
        {
            for (int x = 0; x < 32; x++)
            {
                int top = 12 + (int)(Mathf.Sin(x / 32f * Mathf.PI * 4f) * 1.2f);
                for (int y = 0; y <= top; y++)
                    c.Set(x, y, y >= top - 1 ? SandLight : y >= top - 4 ? QuickTop : Quick);
                // girdap halkaları
                if (x % 8 == 3) c.Set(x, top - 6, QuickDeep);
                if (x % 8 == 4) c.Set(x, top - 7, QuickDeep);
                if (x % 8 == 5) c.Set(x, top - 6, QuickDeep);
            }
        });

        /// <summary>
        /// Kayan kum yamacı: üst kenarı yamacın çizgisi, altı 16 piksel toprağa gömülü. Rüzgâr çizgileri eğime paralel.
        /// </summary>
        public static Sprite Dune(float width, float height, bool descendingRight)
        {
            int w = Mathf.Max(8, Mathf.RoundToInt(width * 32f)), hh = Mathf.RoundToInt(height * 32f), h = hh + 16;
            string name = $"l5_kum_yamac_{w}x{hh}_{(descendingRight ? "sag" : "sol")}";
            return PlaceholderArt.Create(name, w, h, BottomLeft, c =>
            {
                for (int x = 0; x < w; x++)
                {
                    float t = x / (float)(w - 1);
                    int surface = 16 + Mathf.RoundToInt(descendingRight ? Mathf.Lerp(hh, 0f, t) : Mathf.Lerp(0f, hh, t));
                    for (int y = 0; y < surface; y++)
                    {
                        int fromTop = surface - y;
                        Color32 col = fromTop <= 2 ? SandLight : fromTop <= 5 ? Sand : (fromTop % 7 == 0) ? SandDark : Sand;
                        if (fromTop > 20 && (fromTop + x / 4) % 9 == 0) col = SandDark;
                        if (fromTop > 30) col = Hash(x, y) % 5 == 0 ? SandShadow : SandDark;
                        if (Hash(x, y) % 41 == 0) col = SandShadow;
                        c.Set(x, y, col);
                    }
                    // akan kum: yüzeyin altında kesik çizgiler (kayışı gösterir)
                    if ((x / 3) % 4 == 0 && surface > 24)
                        c.Set(x, surface - 4, SandLight);
                }
            });
        }

        // --- Kum solucanı ---

        static readonly Color32 WormSkin = new Color32(0xA8, 0x64, 0x4C, 0xFF), WormRing = new Color32(0x74, 0x40, 0x31, 0xFF),
            WormBelly = new Color32(0xD8, 0x9E, 0x78, 0xFF), WormMouth = new Color32(0x3A, 0x12, 0x14, 0xFF),
            WormTooth = new Color32(0xF4, 0xEA, 0xCC, 0xFF), WormOutline = new Color32(0x2B, 0x14, 0x10, 0xFF);

        /// <summary>Kum solucanının başı (alt orta pivot): yukarı açılmış dişli ağız.</summary>
        public static Sprite WormHead() => PlaceholderArt.Create("l5_solucan_bas", 40, 48, BottomCenter, c =>
        {
            for (int y = 0; y < 48; y++)
            {
                // gövde ağza doğru genişler, ağız dudakları dışa kıvrılır
                float half = y < 34 ? 13f + y * 0.12f : 17f + (y - 34) * 0.35f;
                for (int x = 0; x < 40; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - 20f);
                    if (dx > half) continue;
                    Color32 col = dx > half - 1f ? WormOutline : dx < 5f ? WormBelly : (y % 6 == 0) ? WormRing : WormSkin;
                    if (y >= 36 && dx < half - 3f) col = WormMouth; // ağzın içi
                    c.Set(x, y, col);
                }
            }
            // dişler: ağzın kenarında içe bakan üçgenler
            for (int i = 0; i < 6; i++)
            {
                int tx = 6 + i * 5;
                for (int k = 0; k < 4; k++)
                {
                    c.Set(tx + k / 2, 46 - k, WormTooth);
                    c.Set(tx + 1, 45 - k, WormTooth);
                }
            }
            for (int i = 0; i < 4; i++)
                c.Set(12 + i * 5, 38, WormTooth);
        });

        /// <summary>Gövde halkası (dikey tekrar eder).</summary>
        public static Sprite WormSegment() => PlaceholderArt.Create("l5_solucan_govde", 32, 16, TopCenter, c =>
        {
            for (int y = 0; y < 16; y++)
            for (int x = 3; x < 29; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - 16f);
                Color32 col = dx > 12f ? WormOutline : dx < 4f ? WormBelly : y % 8 < 2 ? WormRing : WormSkin;
                c.Set(x, y, col);
            }
        });

        /// <summary>Kumun altında yüzen solucanın kabarttığı kum (alt orta pivot).</summary>
        public static Sprite WormMound() => PlaceholderArt.Create("l5_solucan_kabarti", 48, 12, BottomCenter, c =>
        {
            for (int x = 0; x < 48; x++)
            {
                int top = Mathf.RoundToInt(Mathf.Sin(x / 47f * Mathf.PI) * 10f);
                for (int y = 0; y <= top; y++)
                    c.Set(x, y, y >= top - 1 ? SandLight : (x + y) % 6 == 0 ? SandDark : Sand);
                if (top > 3 && Hash(x, 1) % 4 == 0)
                    c.Set(x, top - 2, SandShadow); // çatlaklar
            }
        });

        // --- Ayna ışını ---

        static readonly Color32 Frame = new Color32(0x5C, 0x56, 0x66, 0xFF), Silver = new Color32(0xDD, 0xE6, 0xF0, 0xFF),
            SilverShade = new Color32(0x9A, 0xA6, 0xB8, 0xFF), Shine = new Color32(0xFF, 0xFF, 0xFF, 0xFF),
            Brass = new Color32(0xB0, 0x8A, 0x3C, 0xFF), BrassDark = new Color32(0x6B, 0x4F, 0x1E, 0xFF),
            Glass = new Color32(0xCF, 0xE9, 0xF7, 0xFF), Iron = new Color32(0x4A, 0x4A, 0x55, 0xFF),
            IronLight = new Color32(0x74, 0x74, 0x82, 0xFF), Rust = new Color32(0x6B, 0x3F, 0x2A, 0xFF),
            Wood = new Color32(0x7A, 0x52, 0x30, 0xFF), WoodDark = new Color32(0x4E, 0x32, 0x20, 0xFF),
            Thorn = new Color32(0x6E, 0x6A, 0x34, 0xFF), ThornDark = new Color32(0x3D, 0x3A, 0x1E, 0xFF);

        /// <summary>Gümüş ayna plakası (orta pivot): plakanın boyu sağa, yüzü yukarı.</summary>
        public static Sprite MirrorPlate() => PlaceholderArt.Create("l5_ayna_plaka", 44, 8, Center, c =>
        {
            c.Rect(0, 0, 43, 7, Frame);
            c.Rect(1, 3, 42, 6, Silver);
            c.Rect(1, 1, 42, 2, SilverShade);
            for (int x = 4; x < 40; x += 9)
            {
                c.Set(x, 5, Shine);
                c.Set(x + 1, 5, Shine);
            }
        });

        /// <summary>Aynanın döner ayağı (alt orta pivot, 20 piksel: plakanın merkezi ayağın tepesinde).</summary>
        public static Sprite MirrorStand() => PlaceholderArt.Create("l5_ayna_ayak", 16, 20, BottomCenter, c =>
        {
            c.Rect(2, 0, 13, 2, Frame);      // taban
            c.Rect(7, 3, 8, 16, Frame);      // direk
            c.Rect(5, 16, 10, 19, BrassDark); // mafsal
            c.Rect(6, 17, 9, 18, Brass);
        });

        /// <summary>Işık alıcısının merceği (orta pivot): pirinç halka, cam.</summary>
        public static Sprite Lens() => PlaceholderArt.Create("l5_mercek", 20, 20, Center, c =>
        {
            c.Disc(10f, 10f, 9.5f, BrassDark);
            c.Disc(10f, 10f, 8f, Brass);
            c.Disc(10f, 10f, 5.5f, Glass);
            c.Set(8, 12, Shine);
            c.Set(9, 13, Shine);
        });

        /// <summary>Demir parmaklıklı kapı (alt orta pivot, dikey tekrar eder).</summary>
        public static Sprite IronDoor() => PlaceholderArt.Create("l5_demir_kapi", 32, 32, BottomCenter, c =>
        {
            for (int x = 2; x < 30; x += 6)
            {
                c.Rect(x, 0, x + 2, 31, Iron);
                c.Rect(x, 0, x, 31, IronLight);
            }
            c.Rect(0, 12, 31, 15, Iron);
            c.Rect(0, 13, 31, 13, IronLight);
            c.Set(5, 14, Rust);
            c.Set(17, 13, Rust);
            c.Set(26, 14, Rust);
        });

        /// <summary>Kuru dikenli tahta barikat (alt orta pivot, dikey tekrar eder).</summary>
        public static Sprite Barricade() => PlaceholderArt.Create("l5_barikat", 56, 32, BottomCenter, c =>
        {
            for (int x = 4; x < 52; x += 8)
                c.Rect(x, 0, x + 4, 31, x % 16 == 4 ? Wood : WoodDark);
            for (int y = 4; y < 32; y += 11)
                c.Rect(0, y, 55, y + 2, WoodDark);
            // kuru diken dalları
            for (int i = 0; i < 40; i++)
            {
                int h = Hash(i, 7);
                int x = h % 56, y = (h / 56) % 32;
                c.Set(x, y, i % 3 == 0 ? ThornDark : Thorn);
                c.Set(Mathf.Min(55, x + 1), Mathf.Min(31, y + 1), Thorn);
            }
        });

        // --- Maden arabası ---

        static readonly Color32 RailSteel = new Color32(0x9A, 0x9A, 0xA4, 0xFF), RailDark = new Color32(0x5A, 0x5A, 0x66, 0xFF),
            Tie = new Color32(0x5E, 0x3D, 0x24, 0xFF), TieDark = new Color32(0x3E, 0x28, 0x18, 0xFF);

        /// <summary>Ray parçası (orta pivot, yatay tekrar eder): üstte çelik, altta traversler.</summary>
        public static Sprite Rail() => PlaceholderArt.Create("l5_ray", 32, 10, Center, c =>
        {
            c.Rect(2, 0, 9, 5, Tie);
            c.Rect(18, 0, 25, 5, Tie);
            c.Rect(2, 0, 9, 0, TieDark);
            c.Rect(18, 0, 25, 0, TieDark);
            c.Rect(0, 6, 31, 8, RailSteel);
            c.Rect(0, 6, 31, 6, RailDark);
            c.Rect(0, 9, 31, 9, RailDark);
        });

        /// <summary>Rayı taşıyan iskele direği (üst orta pivot, dikey tekrar eder).</summary>
        public static Sprite TrestlePost() => PlaceholderArt.Create("l5_iskele_direk", 8, 32, TopCenter, c =>
        {
            c.Rect(1, 0, 6, 31, Tie);
            c.Rect(1, 0, 1, 31, TieDark);
            c.Rect(0, 30, 7, 31, TieDark);
        });

        /// <summary>Makasın yön oku (sol orta pivot: döner).</summary>
        public static Sprite SwitchArrow() => PlaceholderArt.Create("l5_makas_ok", 20, 11, LeftCenter, c =>
        {
            c.Rect(0, 4, 13, 6, new Color32(0xF0, 0xD0, 0x50, 0xFF));
            for (int k = 0; k < 6; k++)
                c.Rect(13 + k, k, 13 + k, 10 - k, new Color32(0xF0, 0xD0, 0x50, 0xFF));
            c.Rect(0, 3, 13, 3, WoodDark);
        });

        /// <summary>Makasın uzaktan vurulan hedef levhası (orta pivot).</summary>
        public static Sprite TargetPlate() => PlaceholderArt.Create("l5_makas_hedef", 16, 16, Center, c =>
        {
            c.Disc(8f, 8f, 7.5f, WoodDark);
            c.Disc(8f, 8f, 6.5f, new Color32(0xE8, 0xE0, 0xC8, 0xFF));
            c.Disc(8f, 8f, 4.5f, new Color32(0xC0, 0x30, 0x28, 0xFF));
            c.Disc(8f, 8f, 2.5f, new Color32(0xE8, 0xE0, 0xC8, 0xFF));
            c.Disc(8f, 8f, 1f, new Color32(0xC0, 0x30, 0x28, 0xFF));
        });

        // --- Fener devriyesi ---

        /// <summary>Fenerin ışık konisi (sol orta pivot): sağa doğru açılır ve söner. 128x64 = 4x2 birim.</summary>
        public static Sprite LanternCone() => PlaceholderArt.Create("l5_fener_koni", 128, 64, LeftCenter, c =>
        {
            for (int x = 0; x < 128; x++)
            {
                float t = x / 127f;
                float half = Mathf.Lerp(2f, 32f, t);
                byte a = (byte)(Mathf.Lerp(150f, 40f, t) * (1f - Mathf.Pow(t, 6f)));
                for (int y = 0; y < 64; y++)
                {
                    float dy = Mathf.Abs(y + 0.5f - 32f);
                    if (dy > half) continue;
                    byte edge = dy > half - 2f ? (byte)(a * 0.6f) : a;
                    c.Set(x, y, new Color32(255, 255, 255, edge));
                }
            }
        });

        /// <summary>Bekçinin şüphe işareti: ?</summary>
        public static Sprite Question() => PlaceholderArt.Create("l5_uyari_soru", 10, 16, BottomCenter, c =>
        {
            Color32 w = new Color32(255, 255, 255, 255);
            c.Rect(2, 13, 7, 15, w);
            c.Rect(7, 9, 9, 14, w);
            c.Rect(4, 7, 7, 9, w);
            c.Rect(4, 5, 5, 6, w);
            c.Rect(4, 0, 5, 2, w);
            c.Rect(0, 11, 2, 13, w);
        });

        /// <summary>Bekçinin yakaladı işareti: !</summary>
        public static Sprite Exclaim() => PlaceholderArt.Create("l5_uyari_unlem", 6, 16, BottomCenter, c =>
        {
            Color32 w = new Color32(255, 255, 255, 255);
            c.Rect(1, 5, 4, 15, w);
            c.Rect(1, 0, 4, 2, w);
        });

        /// <summary>Gözü kamaşmış bekçinin başında dönen yıldızlar.</summary>
        public static Sprite Stars() => PlaceholderArt.Create("l5_uyari_yildiz", 20, 10, BottomCenter, c =>
        {
            Color32 w = new Color32(255, 255, 255, 255);
            foreach (int cx in new[] { 3, 10, 17 })
            {
                int cy = cx == 10 ? 6 : 4;
                c.Set(cx, cy, w);
                c.Set(cx - 1, cy, w);
                c.Set(cx + 1, cy, w);
                c.Set(cx, cy - 1, w);
                c.Set(cx, cy + 1, w);
            }
        });
    }
}
