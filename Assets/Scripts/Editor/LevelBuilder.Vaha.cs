using System.Collections.Generic;
using System.Linq;
using DesertGecko.Enemies;
using DesertGecko.Environment;
using DesertGecko.Levels;
using UnityEditor;
using UnityEngine;

namespace DesertGecko.EditorTools
{
    public static partial class LevelBuilder
    {
        // =====================================================================
        // Kuru Vaha (Level 1, Kanyon Duvarları ile Akbaba Gölgesi arası). Oyundaki ilk "merkez": soldan sağa bir zincir
        // değil, ortada bir vaha ve ondan ayrılan iki dal; sıra serbest. Görseller Gemini'de, oyunun kendi sprite'ları
        // referans verilerek üretildi (tools/gemini_vaha_isle.py).
        //
        //   Vaha         : tepeden basamaklarla inilen çanak; iki palmiye, ortada gölet. Sağda basamaklarla meydana çıkılır.
        //   1. parça     : AŞAĞI. Meydanın kenarındaki delikten yer altına: zikzak inen koridorlar (sola, sağa), dipte
        //                  göletten sızan suyun döküldüğü havuz. Şelalenin bacasından tırmanıp soldaki tünele, tepenin
        //                  altındaki gizli Akbaba Tapınağı'na. Mührün sol yarısı sunakta. Dönüş: tapınağın tavanındaki
        //                  bacadan tepeye çıkılır (tek yönlü kapak).
        //   2. parça     : YUKARI. Meydandaki iskelelerden kaya tavanın üstüne; tavanın üstünde tapınağın yıkık üst katı,
        //                  zikzak oda: duvarın üstünden aş, öbürünün altından geç. Mührün sağ yarısı en sondaki kaidede.
        //   Mühürlü kapı : tavanın altına asılı taş kapı. İki yarı birleşince kapı toprağa gömülür; tavanın altındaki
        //                  koridordan basamaklarla Akbaba Gölgesi'nin girişine inilir.
        // Koordinatlar vahanın yerel x'inde (VahaX: Kanyon Duvarları'nın tepesinin bittiği yer), y dünya.
        // =====================================================================
        const float VahaX = KanyonX + 120f;
        const float VahaGround = 13f; // tepe, meydan ve kapının önü aynı yükseklikte

        static void Bolum_KuruVaha(LevelPainter p)
        {
            const float top = VahaGround, basin = 7.5f;
            const float slabBottom = 20f, slabTop = 26f, mazeRoof = 38f;
            const float ruinFloor = slabTop + 0.6f, shrineFloorY = 29.4f; // yıkıntının tabanı (tavan bloğunun üstü), ilk tahtalara yetişilsin diye biraz yüksek

            // ---------------------------------------------------------------- yer altı + vaha çanağı (tek oyulmuş kaya)
            // Kaya: x 0..84, y -8..13; üstü tepe, çanak ve meydan. Açık yerler: çanağın havası (teraslar, gölet), meydanın
            // altındaki kapaklı giriş ve halka tünel, zikzak koridorlar, sızıntı bacası, tünel, tapınak ve gizli baca.
            Rect R(float x0, float x1, float y0, float y1) => new Rect(x0, y0, x1 - x0, y1 - y0);
            Rect W(float x0, float x1, float y0, float y1) => new Rect(x0 + p.OriginX, y0, x1 - x0, y1 - y0); // dünya x
            Rect[] open =
            {
                // Çanak: geniş teraslarla iner. Göletin yuvarlak çukuru ayrı (PondCut), kenarı görselle çizilir.
                R(14f, 17f, 11.5f, top), R(17f, 20.5f, 9.5f, top), R(20.5f, 42f, basin, top),
                R(42f, 44.5f, 9.5f, top), R(44.5f, 47f, 11.5f, top),
                // Kapaklı giriş: kapaktan P1'e, P1'in sol ucundan halkanın üstüne iner
                R(58f, 70f, 9f, 12f), R(58f, 61.5f, 7.5f, 9f), // sol duvar x 58
                // Halka: kaya çekirdeğin (x 56..66, y 2..4.5) çevresinde dönen koridor, iki yanından inilir. Üst kolu sola U1 olarak
                // sürer: U1 (sola) → U2 (sağa) → U3 havuz (sola) → sızıntı bacası → tünel → tapınak
                // Üst kol P1'in inişinde kesik (x 56..58 toprak): tapınağa sağ kuyudan inip alt koldan dolaşılır, sol
                // kuyudan çıkılır
                R(43.5f, 56f, 4.5f, 7.5f), R(58f, 70f, 4.5f, 7.5f), R(52f, 56f, -1f, 4.5f), R(66f, 70f, -1f, 4.5f), R(52f, 70f, -1f, 2f),
                // Sol ucu çanaktan (x 42) 1.5 içeride: köşe ile yüzey arasındaki kaya ince kalıyordu
                R(43.5f, 46f, 3.5f, 4.5f),
                R(43.5f, 50f, 0.5f, 3.5f), R(47.5f, 50f, -0.5f, 0.5f),
                R(26f, 50f, -4f, -0.5f),
                // Sızıntı bacası (göletin altı, taş raflarla çıkılır) ve tapınağa giden tünel
                R(28f, 32f, -0.5f, 5.2f),
                R(17f, 28f, 2f, 4.5f),
                // Tapınak ve tavanındaki çıkış bacası
                R(0f, 17f, 0f, 7f), R(2f, 4.5f, 7f, top),
            };
            // Göletler: yuvarlak çukurun 0.5'lik sütunları (görseli tools/vaha_golet_yap.py, aynı eğri)
            Rect[] pond = PondCut(31f, 5.6f, 7.25f, 1.55f, basin, top);
            Rect[] pool = PondCut(30f, 2.3f, -4.1f, 0.85f, -4f, -0.5f);
            // Kapağın altındaki koridorun (P1) tavanından toprak sarkmasın: koridor alçak görünüyordu
            p.NoFringe.Add(W(58f, 70f, 11.9f, 13.1f));
            p.NoFringe.Add(W(60f, 91f, slabBottom - 0.1f, slabBottom + 1f)); // tavanın altı taş kuşak (StoneBand)
            p.CarvedRock(R(0f, 84f, -8f, top), open.Concat(pond).Concat(pool).ToArray(), noClimbBelowX: -1f);
            // Gizli bacanın kenarları süslenmez: yüzleri sahte kayanın dışına taşıp bacayı ele verirdi. Kayanın sağ ucu
            // (koridorun bittiği, mesanın önüne atlanan yer) da pürüzlü yüz alır.
            Rect shaft = R(2f, 4.5f, 7f, top);
            p.StoneSides.Add(W(83.5f, 84.5f, 3f, top)); // inişin taş kenarı (TemplePorch): kayanın yüzü çizilmesin
            p.StoneSides.Add(W(89.5f, 90.5f, 3f, top)); // mesanın yüzü Akbaba'da çizilir; tünel ağzına toprak kenar çizilmesin
            p.DressCarved(open.Concat(new[] { R(84f, 90f, 3f, top) }).ToArray(), -8f, top, skip: shaft);
            // Kayanın üstü gömülü sayılıyor: tepe ve meydanın topraklı katmanları ayrıca çizilir (baca kendi örtüsünü çizer)
            p.SurfaceSoil(0f, 2f, top);
            p.SurfaceSoil(4.5f, 14f, top);
            p.SurfaceSoil(47f, 58f, top);
            p.SurfaceSoil(58f, 70f, top, 1f); // kapağın altındaki koridorun tavanı ince: toprak koridora sarkmasın
            p.SurfaceSoil(70f, 84f, top);
            p.Ground(0f, 84f, -8f); // kayanın altı: zemin listesi kesintisiz (uçurum sayılmasın)
            // Yer altı koridorlarının arkası mağara duvarı (gökyüzü görünmesin); tapınağın kendi duvarı var
            p.DarkBack(17f, 70f, -5f, 7.5f);
            p.DarkBack(58f, 70f, 7.5f, 12f);
            p.DarkBack(2f, 4.5f, 7f, top);
            p.CaveFill(17f, 70f, -4f, 7.5f);
            p.CaveFill(58f, 70f, 7.5f, 10.4f); // üstü düz karanlık: tavandaki toprak parçaları koridoru alçaltıyordu
            p.CaveFill(2f, 4.5f, 7f, top);
            // Çıkış bacası: tapınaktan tepeye taş raflar; en üstteki kapak alttan geçilir, üstünden düşülmez
            foreach (float y in new[] { 2.2f, 4.4f, 6.6f, 8.8f, 11f })
                p.Ledge(2f, 4.5f, y, style: "plat_tas");
            p.Ledge(1.6f, 4.9f, top, style: "plat_tas");
            p.HiddenShaft(2f, 4.5f, 7f, top); // dışarıdan düz toprak; Gila bacaya girince saydamlaşır

            // ---------------------------------------------------------------- vaha
            p.PlaceSign(8f, top, "Kuru Vaha");
            p.Checkpoint(24f, basin); // çanağın ortasında, palmiyenin önünde değil: uzaktan görünsün
            p.Pond("vaha_golet", 31f, 3.2f);
            p.Water(25.4f, 36.6f, 5.6f, 7.26f); // göletin suyu: yüzülür. Yalnız çukurun içi (altındaki koridora taşmasın)
            p.Bug(31f, 8.3f);
            p.CrystalArc(10.5f, 14.6f, 16f, 12.2f, 3);

            // ---------------------------------------------------------------- meydan, kapak, iskeleler, kapı, tavan
            p.Checkpoint(50.5f, top);
            NotePickup note = p.Note(62.4f, top,
                "Çocuklar,\n\nAkbaba Mührü'nü ikiye\nböldüm, kimse geçemesin.\n\n" +
                "Bir yarısı vahanın altındaki\neski tapınakta. Yolu bu\nnotun yanındaki kapaktan.\n\n" +
                "Öbürü tavanın üstündeki\nyıkıntıda.\n\n- Patron");
            TrapDoor hatch = p.TrapDoor(63.8f, 65.8f, top, 1f, note); // üst koridorun (P1) ortasında, notun sağında
            p.Sign(60.2f, top, "Patronun notunu oku");
            p.Ledge(53f, 56f, 15.4f, style: "plat_tahta");
            p.Ledge(57f, 60f, 17.8f, style: "plat_tahta");
            p.Ledge(53f, 56f, 20.2f, style: "plat_tahta");
            p.Ledge(57f, 60f, 22.6f, style: "plat_tahta");
            p.CrystalLine(54.5f, 16.2f, 2, 4.8f, vertical: true);
            p.CrystalLine(58.5f, 18.6f, 2, 4.8f, vertical: true);

            // Kaya tavan: iskelelerin sağından mesaya kadar. Kapı tavanın altına asılı, meydanın sağ ucunda.
            // Kestirme tünel (mühür yarısı alınınca açılır): son odanın zemininden kuyu (x 95..97.5), tavan kayasının
            // içinden sola tünel, meydanın üstünde aşağı ağız (x 66.2..68.2); kapağın sağına düşülür. Tünelin tavanı
            // doğrudan yıkıntının taş döşemesinin altı (arada toprak şerit yok: içeriden toprak görünmesin)
            const float tunnelY0 = 21.8f, tunnelY1 = ruinFloor - 0.95f, exitX0 = 66.2f, exitX1 = 68.2f, wellX0 = 95f, wellX1 = 97.5f;
            // Ağzın solu da oda (içeriden toprak görünmesin): yalnız uçtaki taş kenarın arkası kaya
            const float tunnelX0 = 61.75f;
            p.RockMass(61f, 61.6f, slabBottom, tunnelY1);
            p.RockMass(61.6f, exitX0, slabBottom, tunnelY0);
            p.RockMass(exitX1, 90f, slabBottom, tunnelY0);
            // Tünelin ve kuyunun içi tapınak taşı (toprak değil): dışarıdan gizli toprak örter, girince taş duvar görünür
            p.DarkBack(61.5f, wellX1, tunnelY0, tunnelY1);
            p.DarkBack(exitX0, exitX1, slabBottom, tunnelY0);
            p.DarkBack(wellX0, wellX1, tunnelY1, shrineFloorY);
            p.ShrineWall(61.5f, wellX1, tunnelY0, tunnelY1);
            p.ShrineWall(wellX0, wellX1, tunnelY1, shrineFloorY);
            // Tünelin içi ve örtüsü düz toprak: saçak ve katmanlı alt yüz yok (sert zemin gibi duruyordu)
            p.NoFringe.Add(W(exitX0, 130f, tunnelY1 - 0.1f, tunnelY1 + 0.5f));
            p.NoFringe.Add(W(97f, 130f, tunnelY0 - 0.1f, tunnelY0 + 0.6f));
            p.StoneSides.Add(W(tunnelX0 - 0.5f, tunnelX0 + 0.5f, slabBottom, ruinFloor)); // sol ucu taş kenara yaslanır: kayanın yan yüzü çizilmesin
            p.SoilSecret(tunnelX0, wellX1, tunnelY0, tunnelY1);   // dışarıdan düz toprak, Gila girince saydamlaşır (kuyunun altı dahil)
            // Tünelin tabanı: taş döşeme ve zemin katmanında yürünen yüzey (kayalar Default katmanında: Gila üstlerinde
            // havada sayılıp yürüyemiyordu).
            p.StoneFloor(exitX1, wellX1, tunnelY0, rim: false);
            p.WalkFloor(exitX1, wellX1, tunnelY0);
            p.StoneFloor(61.5f, exitX0, tunnelY0, rim: false);
            p.WalkFloor(61f, exitX0, tunnelY0);
            p.Slab(61f, 93.3f, ruinFloor, ruinFloor - tunnelY1, fringe: false, surface: false); // taş döşemenin arkası; altı tünelin tavanı
            // Ev mantığı: tavan kayası toprak, revakın tavanı onun altına oturan taş kuşak (hiyeroglifli şerit)
            // Tek parça: tünelin ağzı başta hiç görünmez. Üst kenarındaki toprak geçişi tünelin tabanına binmesin
            p.StoneBand(60.5f, 90f, slabBottom, slabBottom + 1.7f, rimTo: exitX0);
            CrumbleCover mouth = p.TunnelMouth(exitX0, exitX1, slabBottom, slabBottom + 1.7f, tunnelY0); // kestirme açılınca kanatlar açılır
            // Tavanın üstü (yıkıntının tabanı) taş döşeme, sol ucu taş kenar: kayanın görünen bütün kenarları taş
            // Yıkıntının tabanı (sağı son odanın taş temeli). Altındaki pürüzlü toprak geçişi yalnız tünelin solunda: tünelin
            // tavanında toprak saçağı olmasın
            p.StoneFloor(60.5f, 93.9f, ruinFloor, rimFrom: 62.2f, rimTo: exitX0);
            p.StoneSides.Add(new Rect(p.OriginX + 60.5f, slabBottom - 0.1f, 1f, ruinFloor - slabBottom + 0.2f)); // dünya x
            p.StoneEdge(60.5f, slabBottom + 1.2f, ruinFloor - 0.3f);
            p.HideSoilRims(W(61f, exitX0 + 0.1f, slabBottom, ruinFloor)); // tünelin solundaki toprak geçişleri: girince toprakla birlikte kaybolur
            SealGate gate = p.SealGateAt(80f, top, -1f, slabBottom);
            // Kapı bölgesi baştan sona tapınak girişi: tavanın altı revak, kapının arkası salon, iniş tuğla temel
            p.TemplePorch(70f, 84f, 90f, top, 3f, slabBottom); // kapağın sağından başlar
            // Sunak artık yıkıntının son odasında (mühür yarısı onun içinde); kapıda yarılar doğrudan yuvada birleşir
            p.Brazier(74.6f, top);
            p.Brazier(82.6f, top);
            float beam = slabBottom - 0.55f - 0.84f; // tavan kirişinin alt kenarı (TemplePorch)
            p.ShrineHang("tapinak_sancak", 70.35f, beam, -11); // dış sütunun üstünde
            p.ShrineHang("tapinak_sancak", 87.6f, beam);
            p.ShrineProp("tapinak_mesale", 75.8f, 15.6f, -12);
            p.LiveFlame(75.8f, 15.6f + 0.95f, 0.7f, -11);
            p.Glow(75.8f, 16.9f, new Color(1f, 0.66f, 0.3f), 3f, 0.3f);
            // Kapının arkası: kısa salon, ucundan mesanın önüne (Akbaba Gölgesi, y 3) atlanır
            p.ArrowSign(83.4f, top, "sag_asagi");

            // Kapaktan inilen koridor (P1): kapağın altına düşülür, sola yürünüp halkanın üstüne inilir
            p.Checkpoint(66.4f, 9f);
            p.CrystalLine(62.5f, 9.8f, 3, 1.4f);
            p.Scorpion(67.8f, 9f);
            p.ArrowSign(62.6f, 9f, "asagi");
            // Halka: üst kolda çekirdeğin üstünden sola gidilir; iki yandaki kuyulardan alt kola (ödül) inilir,
            // dış duvardaki taş raflardan geri çıkılır. Sol kuyunun ağzı tek yönlü: tapınağa yürürken düşülmez,
            // S + Space ile inilir.
            p.CrystalLine(57.5f, -0.2f, 8, 1.3f);
            p.Snake(61f, -1f);
            p.Bug(68f, 3f);
            p.Ledge(68f, 70f, 1.8f, style: "plat_tas");
            p.Ledge(52f, 54f, 1.8f, style: "plat_tas");
            p.Ledge(52f, 56f, 4.5f, style: "plat_tas");

            // ---------------------------------------------------------------- 1. parça: yer altı
            p.CrystalLine(44f, 5.2f, 4, 1.4f);
            p.Scorpion(47f, 0.5f);
            p.CrystalLine(44f, 1.2f, 3, 1.5f);
            p.Checkpoint(46.5f, -4f);
            p.Snake(37f, -4f);
            p.Bug(42f, -2.7f);
            p.Seep(30.6f, 5.2f, -4.2f);
            p.Pond("vaha_havuz", 30f, -7f);
            p.Water(27.7f, 32.3f, -5f, -4.1f); // havuzun suyu da yüzülür (içinde yürünüyordu)
            p.Ledge(29.6f, 32f, -1.9f, style: "plat_tas");
            p.Ledge(28f, 30.4f, 0.2f, style: "plat_tas");
            p.Sign(34.5f, -4f, "Taş raflardan\nyukarı çık");
            p.CrystalLine(30.8f, -1.1f, 2, 1f);
            p.CrystalLine(28.7f, 1f, 2, 1f);
            p.Fare(23f, 2f);
            p.CrystalLine(19.5f, 2.8f, 4, 2f);

            // Gizli Akbaba Tapınağı (tepenin altı): arka duvar, sütunlar, friz, sunak
            p.ShrineWall(0f, 17f, 0f, 7f);
            p.ShrineWallEnd(17f, 2f, 4.5f); // tünele açılan uç: tuğlalar kırılıp mağaranın karanlığına karışır
            p.ShrineProp("tapinak_sutun", 0.9f, 0f);
            p.ShrineProp("tapinak_sutun", 16.1f, 0f);
            p.ShrineFrieze(0f, 17f, 7f);
            p.ShrineProp("tapinak_duvar_resmi", 8.6f, 2.8f, -14);
            p.ShrineProp("tapinak_akbaba_heykel", 13.4f, 0f);
            p.ShrineProp("tapinak_sunak", 8.6f, 0f, -11);
            p.ShrineProp("tapinak_kemikler", 3.4f, 0f, -10);
            p.ShrineProp("tapinak_nis", 5.6f, 0f);
            p.ShrineHang("tapinak_kokler", 14f, 7f);
            p.ShrineLamp(6.2f, 4.2f);
            p.ShrineLamp(11.2f, 4.2f);
            GameObject templeGuard = p.Jackal(5.5f, 0f);
            Sprite altar = TestSceneBuilder.Prop("tapinak_sunak");
            float altarTop = altar != null ? altar.bounds.size.y - 0.35f : 2f;
            // Tapınaktaki çakal ölmeden yarı alınmaz; yanındayken J ile dille alınır
            SealHalf left = p.SealHalfAt("muhur_sol", -1, 8.6f, altarTop, null, templeGuard);
            p.ArrowSign(1f, 0f, "yukari"); // çıkış: taş raflardan tavandaki gizli bacaya

            // ---------------------------------------------------------------- 2. parça: tavanın üstündeki yıkıntı
            // Kullanıcının çizimi (yan çevrilmiş): soldan sağa
            //  1. Sol duvar tavandan sarkar, altından girilir; tahta çıkıntılarla T1'e çıkılır.
            //  2. T1: yerden yükselen ayağın üstünde raf (akrep). Sağ ucundan inilir.
            //  3. T2: alçak raf, ortasına tavandan duvar iner; altında yerde düşman (çakal). Altından geçilir.
            //  4. T3: yüksek raf (akrep), sağında yerden yükselen W3 duvarı; duvarın tepesindeki taş kapaktan aşılır.
            //     Tavan T2'nin sağından itibaren daha yüksek (roof2).
            //  5. L: tavandan inen duvar ve sol yanında kalın taş raf; aradaki boşluktan aşağı inilir, L'nin altından
            //     alt odaya geçilir: 2 yılan, 1 akrep, mührün sağ yarısı. Geri: çıkıntılar → L'nin üstü → kapak → T3.
            const float roof2 = 41.9f, mazeEnd = 120.3f, roofStep = 81.4f; // basamak T2 sütununun hizasında: sütun tavana kadar çıkar, geçiş geniş
            p.NoFringe.Add(W(62f, roofStep + 0.1f, mazeRoof - 0.1f, mazeRoof + 1f));
            p.NoFringe.Add(W(roofStep - 0.1f, mazeEnd + 10f, roof2 - 0.1f, roof2 + 1f)); // Akbaba'daki uzantının tavanı da
            p.RockMass(63f, roofStep, mazeRoof, 60f);   // ilk bölümün tavanı (içi eski toprak)
            p.RockMass(roofStep, 90f, roof2, 60f);
            p.ShrineWall(64.2f, mazeEnd, slabTop, roof2); // sol ucu sütunun arkasında; sütunun altında kırık tuğla kenar
            // Taş çerçeve: tavanların altında hiyeroglifli kuşak, basamağın yüzü, sağ uçtaki duvar ve sol uç taş kenar
            p.StoneBand(63f, roofStep + 0.45f, mazeRoof, mazeRoof + 1.7f); // sağ ucu sütunun kenarına biner (kırık uçtan toprak görünmesin)
            p.StoneBand(roofStep - 1f, mazeEnd, roof2, roof2 + 1.7f, soilLeft: true); // sol ucu toprağa bakar (yüzü basamağın taş kenarı çizer)
            // Tavanın alt çizgisi düz kalmasın: kırık taş sarkıntılar (akb_tavan_kirik); son odada kemerler var
            p.CeilingBreakup(64.5f, roofStep - 0.2f, mazeRoof, 71.1f, 76.2f); // işaretli iki yer boş
            p.CeilingBreakup(roofStep + 1.2f, 100f, roof2, 88.4f, 90.3f, 93.7f); // işaretli yerler boş
            p.StoneSides.Add(new Rect(p.OriginX + roofStep - 0.5f, mazeRoof - 0.1f, 1f, roof2 - mazeRoof + 0.2f));
            p.StoneEdge(roofStep, mazeRoof + 1.2f, roof2 + 1.7f, 1, soilTop: -0.15f, soilBottom: 0.55f, outerFace: false); // altı kuşağın üstünde; sağı sütuna düz yaslanır // üst kuşağın ucuna kadar: toprak geçişi tek parça
            // Sağ duvar: döşemenin altından tavan kuşağının üstüne kadar taş (toprak köşeler kalmasın)
            p.StoneSides.Add(new Rect(p.OriginX + mazeEnd - 0.5f, slabBottom, 1f, roof2 + 2f - slabBottom));
            p.StoneEdge(mazeEnd, ruinFloor - 0.95f, roof2 + 1.7f, soilTop: 0.05f, soilBottom: -0.15f); // döşemenin altıyla aynı hizada biter
            p.UnderRim(mazeEnd - 0.2f, mazeEnd + 1.6f, ruinFloor - 0.95f); // altında toprakla pürüzlü geçiş
            // Sol ucun üstü: kuşağın taş ucu köşeyi kapatır, üstündeki toprağın dışa bakan yüzü çizilmez (taşıyordu)
            p.StoneSides.Add(new Rect(p.OriginX + 62.5f, mazeRoof - 0.1f, 1f, 60f - mazeRoof));

            // Tavan süsleri (tools/gemini_vaha_isle.py misir_*): zincirli kandiller, örümcek ağları, çatlak tavan taşı,
            // yırtık bez, kum sarkıtları; tavan düz bir şerit olmasın
            p.ShrineHang("misir_zincir_kandil", 68.2f, mazeRoof, -11);
            p.Glow(68.2f, mazeRoof - 1.5f, new Color(1f, 0.7f, 0.36f), 3.5f, 0.15f);
            // T2 duvarının sol köşesi: ağ ters çevrilip köşeye yaslanır
            Sprite cornerWeb = TestSceneBuilder.Prop("misir_ag_sag");
            p.ShrineHang("misir_ag_sag", 81.4f - (cornerWeb != null ? cornerWeb.bounds.extents.x : 0.8f), mazeRoof, 9);
            p.LastDecor().flipX = true;
            p.ShrineHang("misir_sarkit", 79.2f, mazeRoof, -11);
            // Örümcekler, sarmaşık, yarasalar, kırık zincir, sancak (2. set)
            p.ShrineHang("misir_ag_sol", 64.5f + 0.8f, mazeRoof, 9);         // sol duvarın sağ köşesi, taşın önünde
            p.ShrineHang("misir_ag_sol", roofStep + 0.8f, roof2, -11);       // basamağın köşesi
            p.ShrineHang("misir_ag_orumcek", 73.2f, mazeRoof, -10);
            p.ShrineHang("misir_ag_orumcek", 89.4f, 35.9f, -10);              // T3'ün altından sarkan örümcek
            p.ShrineHang("misir_ag_raf", 79.4f, 30.4f, 2);                    // rafların altına gerilmiş ağ
            p.ShrineHang("misir_ag_raf", 75.6f, 33.8f, 2);
            p.ShrineHang("misir_ag_raf", 98.2f, 35.6f, 2);
            p.ShrineHang("misir_sarmasik", 77.6f, mazeRoof, -11);
            p.ShrineHang("misir_sancak_bocek", 86.9f, roof2, -11);
            p.ShrineProp("misir_moloz_raf", 86.6f, ruinFloor, -10);
            // Köşe süsleri (akb_kose_*, akb_raf_payanda, zemin köşeleri): duvarla tavanın, rafla duvarın, zeminle duvarın
            // birleştiği yerler boş ve düz kalmasın. Hw: parçanın yarı genişliği, köşeye yaslamak için
            float Hw(string n) => TestSceneBuilder.Prop(n) is Sprite hs ? hs.bounds.extents.x : 0.7f;
            p.ShrineHang("akb_kose_konsol_sag", 100f - Hw("akb_kose_konsol_sag"), roof2, 6);      // L duvarının tavan köşesi
            p.ShrineHang("akb_kose_konsol_sol", 82.9f + Hw("akb_kose_konsol_sol"), roof2, 6); // basamak sütununun tavan köşesi
            // Raf payandaları küçük (0.6): rafın altında duvara yaslanır
            foreach (var (bx, by) in new[] { (100f, 35.25f), (92.8f, 35.55f) })
            {
                const float k = 0.6f;
                Sprite brace = TestSceneBuilder.Prop("akb_raf_payanda");
                if (brace == null)
                    continue;
                p.ShrineProp("akb_raf_payanda", bx - brace.bounds.extents.x * k, by - brace.bounds.size.y * k, 3);
                p.LastDecor().transform.localScale = new Vector3(k, k, 1f);
            }
            p.ShrineProp("akb_mumluk", 98.9f, 37.1f, -10);
            p.LiveFlame(98.91f, 38.41f, 0.35f, -9); // fitilin üstünde (görselin 8. satırı), çizili alevi örter
            p.Glow(98.9f, 38.4f, new Color(1f, 0.72f, 0.38f), 2.6f, 0.14f);
            p.ShrineProp("akb_madalyon", 90.1f, 33.3f, -13);
            // Zemin köşeleri: duvar diplerinde moloz, kemik, tablet, ot
            p.ShrineProp("akb_moloz_sag", 71.4f - Hw("akb_moloz_sag") + 0.1f, ruinFloor, -9);
            p.ShrineProp("akb_moloz_sol", 72.9f + Hw("akb_moloz_sol") - 0.1f, ruinFloor, -9);
            p.ShrineProp("akb_kose_zemin", 92.8f - Hw("akb_kose_zemin") + 0.1f, ruinFloor, -9);
            p.ShrineProp("akb_tambur", 88.6f, ruinFloor, -9);
            p.ShrineProp("akb_ot", 82.9f + Hw("akb_ot"), 31f, -9);
            p.ShrineProp("akb_tablet", 84.5f, 31f, -10);
            p.ShrineProp("akb_kemik_yigin", 92.8f - Hw("akb_kemik_yigin"), 36.5f, -9);
            p.ShrineProp("akb_moloz_sol", 93.9f + Hw("akb_moloz_sol") - 0.1f, 29.4f, -9);
            p.ShrineProp("akb_kup_devrik", 66.9f, ruinFloor, -9);
            // T2 rafının sağ ucu, sütunun dibi: adak köşesi
            p.ShrineProp("akb_kemik", 78.4f, 31f, -9);
            p.ShrineProp("akb_kup", 79.7f, 31f, -10);
            p.ShrineProp("akb_heykel_kucuk", 80.75f, 31f, -10);

            // 1. Sol duvar ve tırmanış. Arka duvarın gökyüzüne bakan ucu kırılarak biter (düz kesik değil)
            Sprite wallEnd = TestSceneBuilder.Prop("tapinak_duvar_kenar");
            float wallEndH = wallEnd != null ? wallEnd.bounds.size.y : 2.625f;
            p.ShrineWallEnd(64.2f, ruinFloor - 0.3f, ruinFloor - 0.3f + wallEndH, -1); // zemine oturan tam parça
            p.ShrineWallEnd(64.2f, 29.6f - wallEndH, 29.6f, -1); // sütunun dibine uzanan tam parça (ikisi üst üste) // sol giriş: katmanlı kırık tuğla kenar, tek tam parça (yarım döşeme üstte çizgi bırakıyordu)
            p.ShrineBlock(63f, 64.5f, 29.5f, mazeRoof, hanging: true, plainTop: true); // dış duvar: lotus kökü dışarı taşmasın
            p.Checkpoint(69.2f, ruinFloor); // tahtanın (65..68, 29.3) altında kaktüs tahtaya giriyordu
            p.Ledge(65f, 68f, 29.3f, style: "plat_tahta");
            p.Ledge(67.5f, 70.5f, 32f, style: "plat_tahta");
            p.CrystalLine(66.5f, 30.1f, 3, 1f);
            // 2. T1
            p.ShrineBlock(71.4f, 72.9f, ruinFloor, 33.8f, hanging: false, baseOrder: 1); // rafın arkasında: başlığı rafın altına girer
            p.StoneShelf(70.5f, 77f, 34.4f, brokenLeft: true, brokenRight: true);
            p.Scorpion(75f, 34.4f);
            p.CrystalLine(73.6f, 35.2f, 3, 1.1f);
            // 3. T2 ve ortasına inen duvar; altında çakal
            p.StoneShelf(76.6f, 87.8f, 31f, brokenLeft: true, brokenRight: true);
            p.ShrineBlock(81.4f, 82.9f, 31f, roof2, hanging: true, plainFoot: true, baseOrder: 2); // basamağın duvarı: tavana kadar, soldaki taş kenarın arkasında
            p.Jackal(84f, ruinFloor);
            p.CrystalLine(74.5f, ruinFloor + 0.8f, 6, 1.6f);
            p.ShrineProp("tapinak_nis", 78.6f, ruinFloor);
            // 4. T3, W3 duvarı ve tepesindeki kapak
            p.Ledge(89.4f, 91.4f, 28.9f, style: "plat_tahta"); // yerden T2'nin sağ ucuna
            p.Ledge(83.2f, 85.2f, 33.6f, style: "plat_tahta"); // T2'den T3'e
            p.StoneShelf(85.9f, 92.8f, 36.5f, brokenLeft: true);
            p.Scorpion(90f, 36.5f);
            p.CrystalLine(86.8f, 37.3f, 3, 1.2f);
            // Başlıksız düz sütun: altı yüksek zeminin duvarının önünde, üstü rafın içine girer (rafın arkasında)
            p.ShrineBlock(92.8f, 93.9f, ruinFloor, 29.4f, hanging: false, plainTop: true, baseOrder: 6);
            p.ShrineBlock(92.8f, 93.9f, 29.4f, 39.3f, hanging: false, plainTop: true, plainFoot: true, baseOrder: 2);
            p.StoneShelf(92f, 95.8f, 39.4f, brokenLeft: true, brokenRight: true); // kapak
            // 5. L ve alt oda
            p.StoneShelf(96.6f, 100f, 36.2f, brokenLeft: true);
            p.ShrineBlock(100f, 101.5f, 34f, roof2, hanging: true, plainTop: true, baseOrder: 8); // önde: oda duvarı arkasından geçer
            p.ArrowSign(95.2f, 39.4f, "asagi");
            // Sütundan sağ duvara kadar zemin bir kat yüksekte (tavan çok yüksek kalıyordu)
            const float shrineFloor = 29.4f;
            p.RaisedFloor(93.9f, wellX0, ruinFloor - 0.95f, shrineFloor, edge: false); // tabana kadar taş temel, sol yüzü sütunun arkasında
            p.RaisedFloor(wellX1, mazeEnd, ruinFloor - 0.95f, shrineFloor, edge: false); // arası kestirme tünelin kuyusu
            p.UnderRim(wellX1, mazeEnd, ruinFloor - 0.95f); // temelin altında toprakla geçiş (solu tünelin tavanı: taş)
            // Dönüş: yükseltilmiş zeminden basamaklı tahtalarla L'nin üstüne, oradan kapağa (her basamak tek zıplama)
            p.Ledge(97.2f, 99f, shrineFloor + 2.2f, style: "plat_tahta");
            p.Ledge(94.4f, 96.2f, shrineFloor + 4.5f, style: "plat_tahta");
            p.Checkpoint(98.6f, shrineFloor);
            p.CrystalLine(102.4f, shrineFloor + 0.8f, 4, 1.3f);
            GameObject[] roomGuards = { p.Snake(104.2f, shrineFloor), p.Snake(111.4f, shrineFloor), p.Scorpion(109.3f, shrineFloor) };
            // Son oda: ortada iki kemer, yanları kemerin duvarı; mühür yarısı kırık orta sütunun altındaki sunağın kâsesinde
            float shrineMid = p.VultureShrineRoom(101.5f, mazeEnd, shrineFloor, roof2);
            Sprite altarArt = TestSceneBuilder.Prop("kapi_sunak");
            // Kâsenin hemen üstünde havada. Odadaki iki yılan ve akrep ölmeden alınmaz
            SealHalf right = p.SealHalfAt("muhur_sag", 1, shrineMid, shrineFloor + (altarArt != null ? altarArt.bounds.size.y - 0.1f : 2.2f), null, roomGuards);
            p.SealTunnelCover(wellX0, wellX1, tunnelY1, shrineFloor, right, mouth); // yarı alınınca ara sahnede çöker, tünelin ağzı da açılır

            // ---------------------------------------------------------------- tanıtım turu
            Transform gateStop = p.Marker("TurKapi", 80f, top + 2.2f);
            Transform shrineStop = p.Marker("TurTapinak", 8.6f, 3.2f);
            Transform ruinStop = p.Marker("TurYikinti", shrineMid, 29.4f + 3.2f);
            p.SetupSealGate(gate, left, right, 4f,
                new[] { gateStop, shrineStop, ruinStop },
                new[] { "Akbaba Mührü'nün yuvası... boş.", "Bir yarısı vahanın altındaki tapınakta,", "öbürü tavanın üstündeki yıkıntıda!" });

            // ---------------------------------------------------------------- kapak açılana kadar yer altı dolu toprak
            // Sütunlar (x0, x1, üstteki yüzey): toprak katmanları yüzeyinkiyle aynı hizada sürer. Alanlar yüzeyin,
            // basamak yamaçlarının ve göletin altında kalır; oyukların pürüzlü kenarlarını da (1.3 birim) örter.
            p.CoverCaves(hatch, shrineStop, -8f,
                new[] { (-1.3f, 14f, top), (14f, 17f, 11.5f), (17f, 20.5f, 9.5f), (20.5f, 42f, basin), (42f, 44.5f, 9.5f),
                    (44.5f, 47f, 11.5f), (47f, 58f, top), (58f, 70f, top), (70f, 84f, top) },
                new[] { (-1.3f, 14f, 10.5f), (14f, 17f, 9f), (17f, 20.5f, 7f), (20.5f, 32.1f, 5.25f), (32.1f, 37.6f, 3.25f),
                    (37.6f, 42f, 5f), (42f, 56.5f, 7.55f), (56.5f, 82.5f, 12.05f) });
        }

        /// <summary>
        /// Yuvarlak gölet çukuru: 0.5 birimlik sütunlar, tabanı eğriye en yakın ızgara çizgisinde. Eğri
        /// tools/vaha_golet_yap.py ile aynı: düz tabanlı, tümsekli (görseldeki piksel pürüzünü çarpışma görmez).
        /// </summary>
        static Rect[] PondCut(float cx, float hw, float surface, float depth, float ground, float roof)
        {
            var cut = new System.Collections.Generic.List<Rect>();
            for (float x = Mathf.Floor((cx - hw) * 2f) / 2f; x < cx + hw; x += 0.5f)
            {
                float t = (x + 0.25f - cx) / hw;
                if (Mathf.Abs(t) >= 1f)
                    continue;
                float cx0 = x + 0.25f;
                float bumps = 1f + 0.07f * Mathf.Sin(2.3f * cx0) + 0.04f * Mathf.Sin(5.7f * cx0 + 1.3f);
                float floor = Mathf.Round((surface - depth * Mathf.Sqrt(1f - t * t * t * t) * bumps) * 2f) / 2f;
                if (floor < ground)
                    cut.Add(new Rect(x, floor, 0.5f, roof - floor));
            }
            return cut.ToArray();
        }

        static void Dekor_KuruVaha(LevelPainter p)
        {
            const float basin = 7.5f;
            p.Deco("vaha_palmiye_uzun", 21.4f, basin, -9);
            p.Deco("vaha_palmiye_egik", 39.6f, basin, -9);
            p.Deco("vaha_tas_yigin", 39.3f, basin, -8); // iki yarım görsel (vaha_tas_sag + vaha_tas_sol) tek yığın: sağı kesik durmasın
            // Sazlar suyun içinden çıkar: dipleri çukurun kıyısının (4) ve suyun (20) arkasında
            p.Deco("vaha_sazlik", 26.7f, 6.3f, 3);
            p.Deco("vaha_sazlik", 35.3f, 6.3f, 3);
            p.Deco("vaha_ot", 22.6f, basin);
            p.Deco("vaha_ot", 40.6f, basin);
            p.Deco("yuz_kurukafa", 11f, VahaGround);
            p.Deco("yuz_kaktuslar", 58.6f, VahaGround);
            p.Deco("vaha_ot", 52.8f, VahaGround);
            // Çanağın basamakları boş kalmasın: kuru çalı, ot, küçük kaktüs
            p.Deco("yuz_cali_b", 15f, 11.5f);
            p.Deco("yuz_kaktus_c", 16.3f, 11.5f);
            p.Deco("vaha_ot", 18.3f, 9.5f);
            p.Deco("yuz_cali_a", 19.8f, 9.5f);
            p.Deco("yuz_cali_c", 42.7f, 9.5f);
            p.Deco("dikenli_cali", 43.8f, 9.5f);
            p.Deco("vaha_ot", 45.4f, 11.5f);
            p.Deco("yuz_kaktus_b", 46.5f, 11.5f);
        }

        internal partial class LevelPainter
        {
            const int ShrineBackOrder = -17;

            /// <summary>
            /// Yer altını örten toprak (CaveCover): columns (x0, x1, yüzey) toprağın çizildiği sütunlar, zones (x0, x1, üst)
            /// örtünün göründüğü alanlar, hepsi bottom'a kadar. Mağaradaki her şeyin önünde çizilir, kapak açılınca söner.
            /// </summary>
            public void CoverCaves(TrapDoor door, Transform peek, float bottom, (float x0, float x1, float surface)[] columns,
                (float x0, float x1, float top)[] zones)
            {
                var root = new GameObject(Name("YerAltiOrtusu"));
                root.transform.SetParent(geometry);
                foreach (var (x0, x1, surface) in columns)
                {
                    SpriteRenderer body = SoilBody(root.transform, "Ortu", new Vector2((x0 + x1) / 2f + OriginX, surface),
                        new Vector2(x1 - x0, surface - bottom), SecretOrder);
                    Object.DestroyImmediate(body.transform.Find("Kenar").gameObject);
                }
                foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>())
                    sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                Vector2 unit = ctx.Solid.bounds.size;
                foreach (var (x0, x1, zoneTop) in zones)
                {
                    var mask = new GameObject("OrtuMaskesi").AddComponent<SpriteMask>();
                    mask.transform.SetParent(root.transform);
                    mask.sprite = ctx.Solid;
                    mask.transform.localScale = new Vector3((x1 - x0) / unit.x, (zoneTop - bottom) / unit.y, 1f);
                    mask.transform.position = new Vector3((x0 + x1) / 2f + OriginX, (bottom + zoneTop) / 2f, 0f);
                    mask.isCustomRangeActive = true;
                    mask.backSortingOrder = SecretOrder - 1;
                    mask.frontSortingOrder = SecretOrder;
                }
                var so = new SerializedObject(root.AddComponent<CaveCover>());
                so.FindProperty("door").objectReferenceValue = door;
                so.FindProperty("peekPoint").objectReferenceValue = peek;
                SerializedProperty areas = so.FindProperty("zones");
                areas.arraySize = zones.Length;
                for (int i = 0; i < zones.Length; i++)
                    areas.GetArrayElementAtIndex(i).rectValue =
                        new Rect(zones[i].x0 + OriginX, bottom, zones[i].x1 - zones[i].x0, zones[i].top - bottom);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            /// <summary>Kamera turunun durağı ve yazının çıktığı yer (görünmez).</summary>
            public Transform Marker(string name, float x, float y)
            {
                var t = new GameObject(Name(name)).transform;
                t.SetParent(actors);
                t.position = new Vector3(x + OriginX, y, 0f);
                return t;
            }

            /// <summary>Alt kenarı yMin'de, x0..x1 / yMin..yMax alanını kaplayan döşenmiş görsel (Props, alt orta pivot).</summary>
            SpriteRenderer TileProp(string sprite, float x0, float x1, float yMin, float yMax, int order)
            {
                var sr = new GameObject(sprite).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3((x0 + x1) / 2f + OriginX, yMin, 0f);
                sr.sprite = TestSceneBuilder.Prop(sprite);
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(x1 - x0, yMax - yMin);
                sr.sortingOrder = order;
                return sr;
            }

            /// <summary>Tapınağın arka duvarı: oyma kumtaşı bloklar, dışarıdaki mağara duvarından farklı ve loş.</summary>
            public void ShrineWall(float x0, float x1, float yMin, float yMax)
            {
                SpriteRenderer sr = TileProp("tapinak_duvar", x0, x1, yMin, yMax, ShrineBackOrder);
                sr.color = new Color(0.62f, 0.56f, 0.5f, 1f);
            }

            /// <summary>Tavanın altında boydan boya akbaba frizi (üst kenarı ceilingY'de).</summary>
            public void ShrineFrieze(float x0, float x1, float ceilingY)
            {
                Sprite s = TestSceneBuilder.Prop("tapinak_friz");
                float h = s != null ? s.bounds.size.y : 0.8f;
                SpriteRenderer sr = TileProp("tapinak_friz", x0, x1, ceilingY - h, ceilingY, ShrineBackOrder + 1);
                sr.color = new Color(0.75f, 0.7f, 0.64f, 1f);
            }

            /// <summary>Tapınak eşyası: alt orta (x, y), çarpışmasız.</summary>
            public void ShrineProp(string sprite, float x, float y, int order = -13)
            {
                var sr = new GameObject(sprite).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(x + OriginX, y - 1f / 32f, 0f);
                sr.sprite = TestSceneBuilder.Prop(sprite);
                sr.sortingOrder = order;
                occupied.Add((x + OriginX, sr.sprite != null ? sr.sprite.bounds.extents.x : 0.5f));
            }

            /// <summary>Tavandan sarkan eşya (kökler): üst kenarı ceilingY'de.</summary>
            /// <summary>En son eklenen dekor (çevirmek, boyamak için).</summary>
            public SpriteRenderer LastDecor() => decor.GetChild(decor.childCount - 1).GetComponent<SpriteRenderer>();

            public void ShrineHang(string sprite, float x, float ceilingY, int order = -12)
            {
                Sprite s = TestSceneBuilder.Prop(sprite);
                ShrineProp(sprite, x, ceilingY - (s != null ? s.bounds.size.y : 2f) + 1f / 32f, order);
                // Sancak hafifçe dalgalanır (tools/alev_yap.py: <sprite>_0..5, çubuk sabit, kumaş satır satır kayar)
                var frames = new List<Sprite>();
                for (int i = 0; TestSceneBuilder.Prop(sprite + "_" + i) is Sprite f; i++)
                    frames.Add(f);
                if (frames.Count > 1)
                    decor.GetChild(decor.childCount - 1).gameObject.AddComponent<DesertGecko.Effects.SpriteLoop>()
                        .Configure(frames.ToArray(), 4f, x * 0.37f);
            }

            /// <summary>
            /// Canlı alev (tools/alev_yap.py, pixelfx fire/torch oyunun paletinde): x, y alevin dibi (yerel x), scale
            /// boyu. Gece de parlak kalsın diye ışıksız malzemede; komşu alevler aynı karede oynamasın diye kaydırılır.
            /// </summary>
            public void LiveFlame(float x, float y, float scale, int order)
            {
                var frames = new List<Sprite>();
                for (int i = 0; TestSceneBuilder.Prop("alev_" + i) is Sprite f; i++)
                    frames.Add(f);
                if (frames.Count == 0)
                    return;
                var sr = new GameObject(Name("Alev")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(x + OriginX, y, 0f);
                sr.transform.localScale = Vector3.one * scale;
                sr.sprite = frames[0];
                sr.sortingOrder = order;
                if (Unlit != null)
                    sr.sharedMaterial = Unlit;
                sr.gameObject.AddComponent<DesertGecko.Effects.SpriteLoop>().Configure(frames.ToArray(), 7.5f, x * 0.53f % 2f);
            }

            /// <summary>Duvar kandili: taş rafta yanan kandil ve sıcak ışık.</summary>
            public void ShrineLamp(float x, float y)
            {
                ShrineProp("tapinak_kandil", x, y, -12);
                LiveFlame(x - 0.344f, y + 1.25f, 0.4f, -11);
                Glow(x, y + 1.2f, new Color(1f, 0.72f, 0.38f), 4.5f, 0.15f);
            }

            /// <summary>
            /// Göletten tavandaki çatlağa sızan su: çatlaktan aralıklı damlalar. Şelale ve köpük yok.
            /// </summary>
            public void Seep(float x, float top, float bottom)
            {
                // Şelale ve dipteki köpük yok (kullanıcı): yalnız çatlaktan aralıklı damlalar
                foreach (float dx in new[] { 0f, -0.25f, 0.3f })
                    Drip(x + dx, top - 0.2f, bottom);
                Drip(x - 1.4f, top, bottom);
            }

            /// <summary>
            /// Gizli baca: sahte kaya (SecretRock) bacayı kapatır, üstüne tepenin topraklı yüzeyi çizilir. Tepeden
            /// geçerken baca görünmez; Gila içine girince kaya ve toprak birlikte saydamlaşır. Tetik, üst yüzeyin biraz
            /// altında biter: tepede yürürken açılmasın.
            /// </summary>
            public void HiddenShaft(float x0, float x1, float yMin, float top)
            {
                SecretRock(x0, x1, yMin, top - 0.4f);
                Transform rock = secretRocks[secretRocks.Count - 1].rock;
                // Tavandaki katmanlı alt yüz ve saçak tapınaktan yama gibi görünüyordu: tavan düz kaya kalsın
                foreach (Transform child in rock.Cast<Transform>().Where(t => t.name == "AltYuz" || t.name == "Sacak").ToList())
                    Object.DestroyImmediate(child.gameObject);
                Sprite fill = TestSceneBuilder.Prop("misir_dolgu");
                if (TempleAt != null && TempleAt((x0 + x1) / 2f, (yMin + top) / 2f) && fill != null && TempleFillArea.width > 0f)
                {
                    // Tapınak taşının içinde: sahte kaya komşu taşla aynı dolguyu gösterir (dolgu kopyası dünyaya hizalı,
                    // bacanın maskesiyle kırpılır); toprak dokusu kapatılır. Saydamlaşınca dolgu da birlikte söner.
                    foreach (SpriteRenderer own in rock.GetComponentsInChildren<SpriteRenderer>())
                        own.enabled = false; // toprak dokusu ve çatlaklar: taşın içinde toprak lekesi gibi duruyordu
                    Rect a = TempleFillArea;
                    SpriteRenderer copy = Strip(rock, "TasDolgu", fill, a.xMin + OriginX, a.xMax + OriginX, a.yMin, a.yMax, SecretOrder);
                    copy.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                    var mask = new GameObject("BacaMaskesi").AddComponent<SpriteMask>();
                    mask.transform.SetParent(rock);
                    mask.sprite = ctx.Solid;
                    Vector2 unit = ctx.Solid.bounds.size;
                    mask.transform.localScale = new Vector3((x1 - x0) / unit.x, (top - yMin) / unit.y, 1f);
                    mask.transform.position = new Vector3((x0 + x1) / 2f + OriginX, (yMin + top) / 2f, 0f);
                    mask.isCustomRangeActive = true;
                    mask.backSortingOrder = SecretOrder - 1;
                    mask.frontSortingOrder = SecretOrder;
                    // Altı tapınak tavanının hiyeroglifli şeridi sürer (şeritte boşluk bacayı ele verirdi)
                    Sprite band = TestSceneBuilder.Prop("misir_tavan");
                    if (band != null)
                        Strip(rock, "TavanSeridi", band, x0 + OriginX, x1 + OriginX, yMin, yMin + band.bounds.size.y, SecretOrder + 1);
                    // Üstü komşu taşla aynı ince kum ve pürüzlü kenar
                    Sprite soil = LayerArt(SoilArt), rim = LayerArt(RimArt);
                    float cx = (x0 + x1) / 2f + OriginX;
                    TiledArt(rock, "UstKum", soil, new Vector2(cx, top), new Vector2(x1 - x0, soil.bounds.size.y), SecretOrder + 1);
                    TiledArt(rock, "UstKenar", rim, new Vector2(cx, top + RimRise), new Vector2(x1 - x0, rim.bounds.size.y), SecretOrder + 2);
                    return;
                }
                // Üstü komşu tepeyle aynı topraklı katmanlar (SurfaceSoil): dışarıdan dikiş görünmesin
                SpriteRenderer cover = SoilBody(rock, "UstToprak", new Vector2((x0 + x1) / 2f + OriginX, top), new Vector2(x1 - x0, 2.5f), SecretOrder + 1);
                cover.transform.position += Vector3.back * 0.01f;
            }

            /// <summary>
            /// Yuvarlak gölet (tools/vaha_golet_yap.py): <name>_kiyi toprağı ve çukurun pürüzlü kenarını basamaklı kayanın
            /// önüne çizer; <name>_su çukurun içinde, Gila'nın önünde yarı saydam. x: görselin ortası, bottom: alt kenarı.
            /// </summary>
            public void Pond(string name, float x, float bottom, bool bank = true)
            {
                foreach (var (suffix, order, alpha) in new[] { ("_kiyi", 4, 1f), ("_su", 20, 0.86f) })
                {
                    if (!bank && suffix == "_kiyi")
                        continue;
                    Sprite s = TestSceneBuilder.Prop(name + suffix);
                    if (s == null)
                        continue;
                    var sr = new GameObject(Name(name + suffix)).AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(decor);
                    sr.transform.position = new Vector3(x + OriginX, bottom, 0f);
                    sr.sprite = s;
                    sr.sortingOrder = order;
                    sr.color = new Color(1f, 1f, 1f, alpha);
                    if (suffix == "_su")
                        Ripple(sr.gameObject.AddComponent<WaterRipple>(), s); // hafif dalgalanma
                }
            }

            /// <summary>Dalgalanmanın yüzeyi: su görselinin ilk opak satırı ve o satırın genişliği (PNG'den okunur).</summary>
            static void Ripple(WaterRipple ripple, Sprite water)
            {
                var tex = new Texture2D(2, 2);
                if (!tex.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(water))))
                    return;
                int inset = 0, minX = tex.width, maxX = -1;
                for (int y = tex.height - 1; y >= 0 && maxX < 0; y--, inset++)
                    for (int x = 0; x < tex.width; x++)
                        if (tex.GetPixel(x, y).a > 0.5f)
                        {
                            minX = Mathf.Min(minX, x);
                            maxX = Mathf.Max(maxX, x);
                        }
                Object.DestroyImmediate(tex);
                var so = new SerializedObject(ripple);
                so.FindProperty("surfaceInset").intValue = Mathf.Max(0, inset - 1);
                if (maxX > minX)
                    so.FindProperty("surfaceWidth").floatValue = (maxX - minX) / 32f * 0.85f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            /// <summary>Yüzülen su bölgesi (WaterZone): x0..x1, dipten yüzeye. Görseli ayrıca çizilir (Pond).</summary>
            public void Water(float x0, float x1, float bottom, float surface)
            {
                var go = new GameObject(Name("Su"));
                go.transform.SetParent(geometry);
                go.transform.position = new Vector3((x0 + x1) / 2f + OriginX, (bottom + surface) / 2f, 0f);
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(x1 - x0, surface - bottom);
                go.AddComponent<WaterZone>();
            }

            /// <summary>Tapınak duvarının yıkık ucu (tools/tapinak_kenar_yap.py): x'ten sağa, tünelin yMin..yMax'ında.</summary>
            /// <param name="side">1: duvar solda, uç sağa kırılır; -1: aynalı (duvar sağda, uç sola).</param>
            public void ShrineWallEnd(float x, float yMin, float yMax, int side = 1)
            {
                Sprite s = TestSceneBuilder.Prop("tapinak_duvar_kenar");
                if (s == null)
                    return;
                float w = s.bounds.size.x;
                SpriteRenderer sr = TileProp("tapinak_duvar_kenar", side > 0 ? x : x - w, side > 0 ? x + w : x, yMin, yMax, ShrineBackOrder);
                sr.flipX = side < 0;
                sr.color = new Color(0.62f, 0.56f, 0.5f, 1f);
            }

            /// <summary>Tepenin topraklı yüzü (kenar + katmanlı toprak), oyulmuş kayanın gömülü üstüne.</summary>
            public void SurfaceSoil(float x0, float x1, float top, float depth = 2.5f)
            {
                if (TempleAt != null && TempleAt((x0 + x1) / 2f, top - 1f))
                {
                    // Tapınak taşının üstü: ince kum ve pürüzlü kenar, altından taş görünür (tapınak kumun altında)
                    Sprite soil = LayerArt(SoilArt), rim = LayerArt(RimArt);
                    float cx = (x0 + x1) / 2f + OriginX;
                    TiledArt(geometry, Name("TepeKum"), soil, new Vector2(cx, top), new Vector2(x1 - x0, soil.bounds.size.y), 2);
                    TiledArt(geometry, Name("TepeKenar"), rim, new Vector2(cx, top + RimRise), new Vector2(x1 - x0, rim.bounds.size.y), 3);
                    return;
                }
                SoilBody(geometry, Name("TepeToprak"), new Vector2((x0 + x1) / 2f + OriginX, top), new Vector2(x1 - x0, depth), 2);
            } // oyulmuş kayanın (1) önünde

            /// <summary>
            /// Oyulmuş kayanın düz kesilmiş yan kenarlarına pürüzlü kaya yüzü (uçurum yamacı görseli). Kenarın üstü
            /// açıksa (basamak) yuvarlak üst kenarı da çizilir; yer altında koyulaştırılır. Yalnızca görsel.
            /// </summary>
            public void DressCarved(Rect[] open, float bottom, float top, Rect skip = default)
            {
                const float cell = 0.5f, minHeight = 0.8f, faceOffset = 0.375f;
                bool Solid(float x, float y) => y > bottom && y < top && !open.Any(r => r.Contains(new Vector2(x, y)));
                Sprite face = LayerArt("zemin_yamac"), cap = LayerArt("zemin_yamac_ust");
                foreach (Rect r in open.Where(r => r != skip))
                    foreach (int side in new[] { 1, -1 }) // 1: solundaki kaya sağa bakar
                    {
                        float x = side > 0 ? r.xMin : r.xMax;
                        float probe = x - side * cell / 2f, inside = x + side * cell / 2f;
                        float segTop = float.NaN;
                        for (float y = r.yMax - cell / 2f; y > r.yMin - cell; y -= cell)
                        {
                            bool wall = y > r.yMin && Solid(probe, y) && !Solid(inside, y);
                            if (wall && float.IsNaN(segTop))
                                segTop = y + cell / 2f;
                            if (!wall && !float.IsNaN(segTop))
                            {
                                float segBottom = y + cell / 2f;
                                float midY = (segTop + segBottom) / 2f;
                                bool stone = TempleAt != null && TempleAt(probe, midY) && (SkyAt == null || !SkyAt(inside, segTop));
                                // Taş kenarla örtülü yüz (StoneSides, dünya x) çizilmez: toprak taşın üstüne binmesin
                                bool covered = StoneSides.Any(sr => sr.Contains(new Vector2(x + OriginX, midY)));
                                if (covered)
                                {
                                }
                                else if (stone && segTop - segBottom >= 0.5f)
                                {
                                    Sprite edge = TestSceneBuilder.Prop("misir_kenar");
                                    if (edge != null)
                                    {
                                        float w = edge.bounds.size.x;
                                        float ex0 = side > 0 ? x - w : x, ex1 = side > 0 ? x : x + w;
                                        TileProp("misir_kenar", ex0, ex1, segBottom, segTop, 3).flipX = side < 0;
                                    }
                                }
                                else if (segTop - segBottom >= minHeight)
                                {
                                    bool openAbove = !Solid(probe, segTop + cell / 2f);
                                    var pos = new Vector2(x - side * faceOffset + OriginX, segTop);
                                    Color tint = segTop < 7f ? new Color(0.5f, 0.42f, 0.4f) : Color.white;
                                    float capH = 0f;
                                    if (openAbove)
                                    {
                                        var c = new GameObject(Name("OyukUst")).AddComponent<SpriteRenderer>();
                                        c.transform.SetParent(geometry);
                                        c.transform.position = pos;
                                        c.sprite = cap;
                                        c.flipX = side > 0;
                                        c.sortingOrder = 3;
                                        c.color = tint;
                                        capH = cap.bounds.size.y;
                                    }
                                    if (segTop - capH > segBottom)
                                    {
                                        SpriteRenderer f = TiledArt(geometry, Name("OyukKenar"), face, pos + Vector2.down * capH,
                                            new Vector2(face.bounds.size.x, segTop - capH - segBottom), 3);
                                        f.flipX = side > 0;
                                        f.color = tint;
                                    }
                                }
                                segTop = float.NaN;
                            }
                        }
                    }
            }

            /// <summary>Kayanın arkasındaki düz karanlık: mağara parçalarının arasından gökyüzü görünmesin.</summary>
            public void DarkBack(float x0, float x1, float yMin, float yMax)
            {
                var sr = new GameObject(Name("KoyuArka")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(geometry);
                sr.sprite = ctx.Solid;
                Vector2 unit = ctx.Solid.bounds.size;
                sr.transform.localScale = new Vector3((x1 - x0) / unit.x, (yMax - yMin) / unit.y, 1f);
                sr.transform.position = new Vector3((x0 + x1) / 2f + OriginX, (yMin + yMax) / 2f, 0.02f);
                sr.color = CaveWallDark;
                sr.sortingOrder = -42;
            }

            /// <summary>
            /// Yıkıntının taş duvarı: tapınak blokları, üstünde/altında akbaba frizi. Katı, yanına yapışılıp tırmanılır.
            /// hanging: tavandan sarkar (friz alt uçta), değilse yerden yükselir (friz üst uçta).
            /// </summary>
            public void ShrineBlock(float x0, float x1, float yMin, float yMax, bool hanging, bool plainTop = false, bool plainFoot = false, int baseOrder = 3)
            {
                Sprite shaft = TestSceneBuilder.Prop("misir_ayak_govde"),
                    head = TestSceneBuilder.Prop(plainTop ? "misir_ayak_govde" : hanging ? "misir_ayak_kok" : "misir_ayak_ust"),
                    foot = TestSceneBuilder.Prop(plainFoot ? "misir_ayak_govde" : hanging ? "misir_ayak_kirik" : "misir_ayak_alt"); // plainFoot: rafa oturur
                if (shaft != null && head != null && foot != null && yMax - yMin <= head.bounds.size.y + foot.bounds.size.y)
                    head = foot = shaft; // kısa ayak: başlık ve kaide sığmaz, düz gövde
                if (shaft != null && head != null && foot != null)
                {
                    // Mısır taş ayağı (tools/gemini_vaha_isle.py misir_ayak_*): yerden yükselen kaideli ve kornişli,
                    // tavandan sarkan lotuslu kökten çıkıp kırık uçla biter; arası hiyeroglifli gövde
                    float cx = (x0 + x1) / 2f, sw = shaft.bounds.extents.x;
                    var root = new GameObject(Name("TasAyak")).AddComponent<SpriteRenderer>();
                    root.transform.SetParent(geometry);
                    root.transform.position = new Vector3(cx + OriginX, yMin, 0f);
                    root.gameObject.layer = ctx.GroundLayer;
                    var box = root.gameObject.AddComponent<BoxCollider2D>();
                    box.size = new Vector2(x1 - x0, yMax - yMin);
                    box.offset = new Vector2(0f, (yMax - yMin) / 2f);
                    float footTop = yMin + foot.bounds.size.y, headBottom = yMax - head.bounds.size.y;
                    // Kaide döşemenin arkasına gömülür (döşeme önde, sırası 4)
                    float sink = hanging ? 0f : 0.35f;
                    TileProp(foot.name, cx - foot.bounds.extents.x, cx + foot.bounds.extents.x, yMin - sink, footTop - sink, (hanging ? 4 : 3) + baseOrder - 3)
                        .transform.SetParent(root.transform);
                    footTop -= sink;
                    TileProp(shaft.name, cx - sw, cx + sw, footTop - 0.05f, headBottom + 0.05f, baseOrder).transform.SetParent(root.transform);
                    TileProp(head.name, cx - head.bounds.extents.x, cx + head.bounds.extents.x, headBottom, yMax, baseOrder + 1).transform.SetParent(root.transform);
                    return;
                }
                SpriteRenderer body = TileProp("tapinak_duvar", x0, x1, yMin, yMax, baseOrder);
                body.color = new Color(0.92f, 0.86f, 0.78f, 1f);
                body.transform.SetParent(geometry);
                body.gameObject.layer = ctx.GroundLayer;
                var col = body.gameObject.AddComponent<BoxCollider2D>();
                col.size = new Vector2(x1 - x0, yMax - yMin);
                col.offset = new Vector2(0f, (yMax - yMin) / 2f);
                Sprite friz = TestSceneBuilder.Prop("tapinak_friz");
                float h = friz != null ? Mathf.Min(friz.bounds.size.y, 0.8f) : 0.6f;
                if (friz != null)
                {
                    float y0 = hanging ? yMin : yMax - h;
                    SpriteRenderer cap = TileProp("tapinak_friz", x0 - 0.1f, x1 + 0.1f, y0, y0 + h, baseOrder + 1);
                    cap.transform.SetParent(body.transform);
                }
                // Koyu kenar çizgisi: blok arka duvardan ayrılsın
                foreach (float ex in new[] { x0, x1 })
                {
                    var edge = new GameObject("Kenar").AddComponent<SpriteRenderer>();
                    edge.transform.SetParent(body.transform);
                    edge.sprite = ctx.Solid;
                    Vector2 unit = ctx.Solid.bounds.size;
                    edge.transform.localScale = new Vector3(0.09f / unit.x, (yMax - yMin) / unit.y, 1f);
                    edge.transform.position = new Vector3(ex + OriginX, (yMin + yMax) / 2f, 0f);
                    edge.color = new Color32(0x3A, 0x24, 0x18, 0xFF);
                    edge.sortingOrder = baseOrder + 2;
                }
            }

            /// <summary>
            /// Yükseltilmiş taş zemin (x0..x1, bottom'dan top'a): katı blok, üstü taş döşeme, sol yüzü taş kenar. Yalnızca
            /// sol yüz açık (sağı odanın duvarı).
            /// </summary>
            public void RaisedFloor(float x0, float x1, float bottom, float top, bool edge = true)
            {
                // İnce taş döşeme, altı açık renk taş duvar (misir_dolgu, yan duvarlarla aynı)
                TileProp("misir_dolgu", x0, x1, bottom, top - 0.5f, 3);
                var solid = new GameObject(Name("YuksekZemin"));
                solid.transform.SetParent(geometry);
                solid.transform.position = new Vector3((x0 + x1) / 2f + OriginX, bottom, 0f);
                solid.layer = ctx.GroundLayer;
                var box = solid.AddComponent<BoxCollider2D>();
                box.size = new Vector2(x1 - x0, top - bottom);
                box.offset = new Vector2(0f, (top - bottom) / 2f);
                StoneFloor(x0 - 0.05f, x1, top, rim: false);
                StoneSides.Add(new Rect(x0 - 0.5f + OriginX, bottom, 1f, top - bottom));
                if (edge)
                    StoneEdge(x0, bottom, top - 0.9f, -1, soilTop: 0.05f, soilBottom: 0f);
            }

            /// <summary>Kırık tavan taşları (akb_tavan_kirik) x0..x1 boyunca tavanın altına, aralıklı ve farklı boylarda.</summary>
            public void CeilingBreakup(float x0, float x1, float ceilingY, params float[] skip)
            {
                Sprite s = TestSceneBuilder.Prop("akb_tavan_kirik");
                if (s == null)
                    return;
                float w = s.bounds.size.x;
                var rng = new System.Random(Mathf.RoundToInt(x0 * 13f + ceilingY));
                for (float x = x0; x + w <= x1; x += w + (float)rng.NextDouble() * 1.6f)
                {
                    if (skip.Any(k => Mathf.Abs(x + w / 2f - k) < w / 2f + 0.2f))
                        continue;
                    SpriteRenderer sr = ScaledProp("akb_tavan_kirik", x + w / 2f, ceilingY + 0.15f - s.bounds.size.y, 1f, 5);
                    sr.flipX = rng.Next(2) == 0;
                }
            }

            /// <summary>Ölçekli dekor (alt orta pivot): x yerel, y alt kenar. Büyük mimari parçalar için.</summary>
            SpriteRenderer ScaledProp(string sprite, float x, float y, float scale, int order)
            {
                var sr = new GameObject(sprite).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.transform.position = new Vector3(x + OriginX, y, 0f);
                sr.transform.localScale = new Vector3(scale, scale, 1f);
                sr.sprite = TestSceneBuilder.Prop(sprite);
                sr.sortingOrder = order;
                return sr;
            }

            /// <summary>
            /// Akbaba tapınağının son odası (x0..x1, zemin floor, tavan ceilingY): ortada iki büyük kemer (akb_kemer_buyuk,
            /// gerçek piksel boyutunda; büyütülmez), kemerlerle oda duvarları arası taş duvarla dolu (sütunlar duvar dibinden
            /// inmesin). Kemerler çift akbaba başlıklı tüy desenli üç sütuna oturur; ortadaki
            /// yarıdan kırık, altında taş sunak (kapi_sunak) durur. Kemerlerin içinde uzun sancaklar ve saçaklı perdeler, duvarda
            /// kabartmalar, yerde akbaba eşyaları ve mangal. Ortadaki sütunun x'ini döndürür (sunak ve mühür yarısı orada).
            /// </summary>
            public float VultureShrineRoom(float x0, float x1, float floor, float ceilingY)
            {
                Sprite arch = TestSceneBuilder.Prop("akb_kemer_buyuk"), cap = TestSceneBuilder.Prop("akb_baslik"),
                    shaft = TestSceneBuilder.Prop("akb_sutun"), broken = TestSceneBuilder.Prop("akb_sutun_kirik");
                float mid = (x0 + x1) / 2f;
                if (arch == null || cap == null || shaft == null)
                    return mid;
                float aw = arch.bounds.size.x, ah = arch.bounds.size.y;
                float archBottom = ceilingY - ah + 0.05f;
                float a1 = mid - aw, a3 = mid + aw, m1 = mid - aw / 2f, m2 = mid + aw / 2f;
                ScaledProp("akb_kemer_buyuk", m1, archBottom, 1f, 6);
                ScaledProp("akb_kemer_buyuk", m2, archBottom, 1f, 6);
                // Kemerlerin yanları: kemerin kendi duvar şeridi (akb_kemer_duvar) yatay döşenir; tuğla sıraları, renk ve alt
                // kuşak kemerle aynı, birleşim yeri görünmez
                foreach (var (w0, w1) in new[] { (x0 - 0.9f, a1), (a3, x1) }) // sol ucu odanın sol ayağının arkasında
                    if (w1 - w0 > 0.3f)
                        TileProp("akb_kemer_duvar", w0, w1, archBottom, archBottom + ah, 6);
                // Sütunlar kemer ayaklarının tam altında (ayak genişliği ~1.34): solda, ortada (iki ayağın birleştiği yer), sağda
                const float leg = 0.67f;
                float capBottom = archBottom - cap.bounds.size.y + 0.08f;
                foreach (float cx in new[] { a1 + leg, mid, a3 - leg })
                {
                    float shaftBottom = floor;
                    if (Mathf.Abs(cx - mid) < 0.01f && broken != null)
                    {
                        // Orta sütun yarısından kırık: kırık uç havada, parçaları yerde
                        float brokenAt = floor + 4.3f;
                        ScaledProp("akb_sutun_kirik", cx, brokenAt, 1f, -13);
                        shaftBottom = brokenAt + broken.bounds.size.y - 0.05f;
                    }
                    if (capBottom > shaftBottom)
                        TileProp("akb_sutun", cx - shaft.bounds.extents.x, cx + shaft.bounds.extents.x, shaftBottom, capBottom + 0.05f, -14);
                    ScaledProp("akb_baslik", cx, capBottom, 1f, -13);
                }
                // Kırık sütunun altında sunak (mühür yarısı kâsesinde, çağıran koyar), yanında düşen parçalar
                ShrineProp("kapi_sunak", mid, floor, -9);
                ShrineProp("akb_sutun_devrik", mid - 1.9f, floor, -9);
                ShrineProp("akb_bas", mid + 1.6f, floor, -9);
                Glow(mid, floor + 2.6f, new Color(1f, 0.74f, 0.4f), 3.6f, 0.12f);
                // Kemerlerin içi: perde ve uzun sancak
                foreach (var (m, flag) in new[] { (m1, "akb_sancak_kartal"), (m2, "akb_sancak_kafa") })
                {
                    Sprite drape = TestSceneBuilder.Prop("akb_perde_buyuk"), banner = TestSceneBuilder.Prop(flag);
                    float inner = ceilingY - ah * 0.45f; // kemerin iç kavsinin tepesi
                    if (drape != null)
                        ScaledProp("akb_perde_buyuk", m, inner - drape.bounds.size.y + 0.2f, 1f, -12);
                    if (banner != null)
                    {
                        SpriteRenderer flagSr = ScaledProp(flag, m, inner - banner.bounds.size.y + 0.1f, 1f, -11);
                        // Hafif dalgalanır (tools/alev_yap.py: <flag>_0..5, çubuk sabit)
                        var frames = new List<Sprite>();
                        for (int i = 0; TestSceneBuilder.Prop(flag + "_" + i) is Sprite f; i++)
                            frames.Add(f);
                        if (frames.Count > 1)
                            flagSr.gameObject.AddComponent<DesertGecko.Effects.SpriteLoop>().Configure(frames.ToArray(), 4f, m * 0.37f);
                    }
                }
                // Duvar kabartmaları ve yerdeki eşyalar
                // Kabartmalar duvarın tonunda: duvara oyulmuş gibi (açık kumtaşı koyu duvarda yapışık duruyordu)
                var carved = new Color(0.62f, 0.56f, 0.5f, 1f);
                ScaledProp("akb_kabartma", m1, floor + 3.2f, 1f, -14).color = carved; // kemerin ortasında, sancağın altında
                ScaledProp("akb_gunes", m2, floor + 3.2f, 1f, -14).color = carved;
                // Kemer yan duvarlarının altındaki köşeler: akbaba başlı konsollar
                foreach (var (kname, kx) in new[] { ("akb_kose_konsol_sol", x0), ("akb_kose_konsol_sag", x1) })
                    if (TestSceneBuilder.Prop(kname) is Sprite ks)
                        ShrineHang(kname, kx + (kx == x0 ? ks.bounds.extents.x : -ks.bounds.extents.x), archBottom + 0.05f, 7);
                ShrineProp("akb_heykel_kucuk", x0 + 1.9f, floor, -10);
                ShrineProp("akb_totem", x0 + 0.8f, floor, -12); // sol duvarın dibinde, sütundan uzakta
                decor.GetChild(decor.childCount - 1).GetComponent<SpriteRenderer>().color = new Color(0.82f, 0.77f, 0.7f, 1f);
                ShrineProp("akb_nis", x1 - 4.5f, floor, -12);
                Brazier(m1 - 0.2f, floor);
                ShrineProp("akb_tuy", m1 + 1.3f, floor, -8);
                ShrineProp("akb_yuva", m2 - 0.3f, floor, -9);
                ShrineProp("akb_kup", m2 + 1.3f, floor, -10);
                ShrineProp("tapinak_akbaba_heykel", x1 - 1.6f, floor, -10); // odanın bekçisi
                ShrineProp("akb_kemik", x1 - 3.1f, floor, -9);
                return mid;
            }

            /// <summary>Katı taş raf (yıkıntının iniş katları): üstüne inilir, içinden geçilmez. top yerel x'te üst kenar.</summary>
            public void StoneShelf(float x0, float x1, float top, bool brokenLeft = false, bool brokenRight = false)
            {
                // Gövde kırık köşe parçalarıyla aynı boy (misir_zemin tam yükseklik): köşe rafın her yanında devam eder
                Sprite body = TestSceneBuilder.Prop("misir_zemin");
                float thick = body != null ? body.bounds.size.y - 0.1f : 0.6f;
                // Kırık uçlar (misir_raf_sol/sag) ve altından sarkan kök, toz (misir_raf_alti): raf düz bir şerit olmasın
                Sprite endL = TestSceneBuilder.Prop("misir_raf_sol"), endR = TestSceneBuilder.Prop("misir_raf_sag"),
                    under = TestSceneBuilder.Prop("misir_raf_alti");
                float vx0 = x0, vx1 = x1;
                if (brokenLeft && endL != null)
                {
                    float w = endL.bounds.size.x;
                    TileProp("misir_raf_sol", x0 - 0.15f, x0 - 0.15f + w, top + 0.1f - endL.bounds.size.y, top + 0.1f, 5);
                    vx0 = x0 + w - 0.4f;
                }
                if (brokenRight && endR != null)
                {
                    float w = endR.bounds.size.x;
                    TileProp("misir_raf_sag", x1 + 0.15f - w, x1 + 0.15f, top + 0.1f - endR.bounds.size.y, top + 0.1f, 5);
                    vx1 = x1 - w + 0.4f;
                }
                if (under != null && vx1 - vx0 > 1f)
                    TileProp("misir_raf_alti", vx0 + 0.2f, vx1 - 0.2f, top - thick - under.bounds.size.y + 0.25f, top - thick + 0.25f, 3);
                // Gövde kırık köşelerin dolu kısmında başlar/biter: köşenin kırık boşluklarından arkası görünmesin
                SpriteRenderer sr = TileProp("misir_zemin", vx0, vx1, top + 0.1f - (body != null ? body.bounds.size.y : 0.7f), top + 0.1f, 4);
                var solid = new GameObject(Name("TasRaf"));
                solid.transform.SetParent(geometry);
                solid.transform.position = new Vector3((x0 + x1) / 2f + OriginX, top - thick, 0f);
                solid.layer = ctx.GroundLayer;
                var box = solid.AddComponent<BoxCollider2D>();
                box.size = new Vector2(x1 - x0, thick);
                box.offset = new Vector2(0f, thick / 2f);
            }

            /// <summary>Akbaba Mührü'nün bir yarısı: yerde (y alt kenar) ya da carrier'ın ağzında.</summary>
            /// <param name="guards">Bunlar ölmeden yarı alınamaz (odadaki düşmanlar). Yarı J ile, dille alınır.</param>
            public SealHalf SealHalfAt(string sprite, int side, float x, float y, EnemyBase carrier, params GameObject[] guards)
            {
                var go = new GameObject(Name(side < 0 ? "MuhurSolYari" : "MuhurSagYari")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x + OriginX, y, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = TestSceneBuilder.Prop(sprite);
                sr.sortingOrder = 6;
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(0.9f, 1.1f);
                box.offset = new Vector2(0f, 0.45f);
                var half = go.AddComponent<SealHalf>();
                var so = new SerializedObject(half);
                so.FindProperty("side").intValue = side;
                so.FindProperty("carrier").objectReferenceValue = carrier;
                so.FindProperty("pickupSound").objectReferenceValue = Audio("silah_al");
                so.FindProperty("latchSound").objectReferenceValue = Audio("savurma");
                so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BankFont);
                so.FindProperty("hint").objectReferenceValue = LeverHint(go.transform, (sr.sprite != null ? sr.sprite.bounds.size.y : 1.4f) + 0.5f);
                EnemyBase[] enemies = guards.Where(g => g != null).Select(g => g.GetComponent<EnemyBase>()).Where(e => e != null).ToArray();
                SerializedProperty list = so.FindProperty("guards");
                list.arraySize = enemies.Length;
                for (int i = 0; i < enemies.Length; i++)
                    list.GetArrayElementAtIndex(i).objectReferenceValue = enemies[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                return half;
            }

            /// <summary>
            /// Mühürlü taş kapı: alt ortası (x, floor). Kapının üstünden tavana (ceilingY) kadar taş lento: kapı tavana
            /// asılı durur. Bağlantılar (yarılar, tur) SetupSealGate ile.
            /// </summary>
            public SealGate SealGateAt(float x, float floor, float unused, float ceilingY)
            {
                Sprite closed = TestSceneBuilder.Prop("muhur_kapi");
                var go = new GameObject(Name("MuhurluKapi")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x + OriginX, floor - 1f / 32f, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = closed;
                sr.sortingOrder = 4;

                Vector2 size = closed != null ? (Vector2)closed.bounds.size : new Vector2(2f, 4f);
                var block = new GameObject("KapiEngeli") { layer = LayerMask.NameToLayer("Default") };
                block.transform.SetParent(go.transform, false);
                var col = block.AddComponent<BoxCollider2D>();
                col.size = new Vector2(size.x - 0.1f, size.y);
                col.offset = new Vector2(0f, size.y / 2f);
                block.AddComponent<NoClimbSurface>();
                // Kapının çevresi: taş geçit (sütunlar, lento, eşik), lentonun üstünden tavana tuğla duvar
                GateFrame(x, floor, floor + size.y, ceilingY);

                var gate = go.AddComponent<SealGate>();
                var so = new SerializedObject(gate);
                so.FindProperty("filledSprite").objectReferenceValue = TestSceneBuilder.Prop("muhur_kapi_dolu");
                so.FindProperty("wholeSprite").objectReferenceValue = TestSceneBuilder.Prop("muhur_tam");
                // Mührün ortasından ikiye ayrılan yarılar (tools/muhur_kapi_bol.py)
                so.FindProperty("topSprite").objectReferenceValue = TestSceneBuilder.Prop("muhur_kapi_ust");
                so.FindProperty("bottomSprite").objectReferenceValue = TestSceneBuilder.Prop("muhur_kapi_alt");
                so.FindProperty("topFilledSprite").objectReferenceValue = TestSceneBuilder.Prop("muhur_kapi_dolu_ust");
                so.FindProperty("bottomFilledSprite").objectReferenceValue = TestSceneBuilder.Prop("muhur_kapi_dolu_alt");
                so.FindProperty("blocker").objectReferenceValue = col;
                // Yuvaya oturan küçük mühür (tools/muhur_yuva_yap.py). Yuvanın (deliğin) ortası kapının altından 63 px
                // (muhur_kapi.png: 124 px boy, delik 47..74. satırlar); kapı yuvanın ortasının biraz üstünden bölünür
                // (tools/muhur_kapi_bol.py, satır 57): mühür üst parçada kalır, alt parçada yuvanın boş yarısı.
                so.FindProperty("socketSprite").objectReferenceValue = TestSceneBuilder.Prop("muhur_yuva");
                so.FindProperty("socketOffset").vector2Value = new Vector2(0f, closed != null ? 63f / 32f : size.y * 0.5f);
                so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BankFont);
                so.FindProperty("pushSound").objectReferenceValue = Audio("tambur_tik");
                so.FindProperty("flySound").objectReferenceValue = Audio("savurma");
                so.FindProperty("joinSound").objectReferenceValue = Audio("tambur_kapanma");
                so.FindProperty("rumbleSound").objectReferenceValue = Audio("kapi_kalkma");
                so.FindProperty("slamSound").objectReferenceValue = Audio("kapi_carpma");
                so.ApplyModifiedPropertiesWithoutUndo();
                occupied.Add((x + OriginX, size.x / 2f + 0.5f));
                return gate;
            }

            /// <summary>
            /// Mühürlü kapının çevresi: üstünde akbabalı lento, lentodan tavana tuğla duvar, altında eşik (yanında sütun
            /// yok). Üst yarı lentonun, alt yarı eşiğin arkasına çekilir (SealGate maskesi).
            /// </summary>
            void GateFrame(float x, float floor, float gateTop, float ceilingY)
            {
                // Kapının üstü: aynı kumtaşı bloklardan sütun gövdesi tavana kadar sürer, kenarları taş şerit; kapıyla
                // gövde arasında ince bir taş kuşak. Kapı sütunun kendisi gibi okunur.
                Sprite gate = TestSceneBuilder.Prop("muhur_kapi"), edge = TestSceneBuilder.Prop("misir_kenar"),
                    band = TestSceneBuilder.Prop("misir_zemin");
                float half = gate != null ? gate.bounds.extents.x : 1f;
                if (gateTop < ceilingY && TestSceneBuilder.Prop("misir_dolgu") != null)
                {
                    TileProp("misir_dolgu", x - half, x + half, gateTop, ceilingY, 3);
                    if (edge != null)
                        foreach (int side in new[] { -1, 1 })
                        {
                            float ew = edge.bounds.size.x * 0.6f;
                            float ex = x + side * (half - ew / 2f);
                            TileProp("misir_kenar", ex - ew / 2f, ex + ew / 2f, gateTop, ceilingY, 4).flipX = side > 0;
                        }
                    if (band != null)
                        TileProp("misir_zemin", x - half - 0.1f, x + half + 0.1f, gateTop - 0.1f, gateTop + Mathf.Min(band.bounds.size.y, 0.7f), 5);
                }
                // Kapının arkası ayrıca çizilmez: revağın tuğla duvarı (TemplePorch) kapı açılınca çevresiyle aynı görünür
                if (TestSceneBuilder.Prop("kapi_esik") != null)
                    ShrineProp("kapi_esik", x, floor - 0.38f, 6);
            }

            /// <summary>Kapının önündeki sunak (kapi_sunak): mühür yarıları burada birleşir (SealGate.altar).</summary>
            public void SealAltar(SealGate gate, float x, float floor)
            {
                Sprite s = TestSceneBuilder.Prop("kapi_sunak");
                ShrineProp("kapi_sunak", x, floor, 5);
                Transform top = Marker("MuhurSunagi", x, floor + (s != null ? s.bounds.size.y : 1.2f));
                var so = new SerializedObject(gate);
                so.FindProperty("altar").objectReferenceValue = top;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            /// <summary>
            /// Mühürlü kapının çevresini tapınak girişine çevirir (x0..edge zemin floor, edge..x1 aşağıda landing):
            /// tuğla arka duvar, tavanın altında boydan boya taş kiriş ve friz (toprak tavan görünmesin), taş döşeme,
            /// arkada loş sütunlar, inişin yüzünde tuğla temel. Yalnızca görsel.
            /// </summary>
            public void TemplePorch(float x0, float edge, float x1, float floor, float landing, float ceilingY,
                Vector2[] floorGaps = null, float[] pillars = null)
            {
                ShrineWall(x0, x1, landing, ceilingY); // tek parça: iki parçada tuğla sıraları kayıyordu (döşemenin altı kayada gizli)
                // Duvarın iki ucu kırık kenar değil düz: uçlarını tam boy sütunlar örter (kullanıcı: tırtıklı kenar uyumsuz)
                Sprite friz = TestSceneBuilder.Prop("tapinak_friz");
                float fh = friz != null ? friz.bounds.size.y : 0.8f;
                float from = x0;
                foreach (Vector2 gap in floorGaps ?? new Vector2[0])
                {
                    StoneFloor(from, gap.x, floor);
                    from = gap.y;
                }
                StoneFloor(from, edge, floor, rimTo: edge - 1.1f); // alt geçişi inişin taş kenarının üstüne binmesin
                float pillarTop = ceilingY + 0.1f; // tavandaki taş kuşağa kadar
                EgyptColumn(x0 + 0.35f, floor, pillarTop); // revağın dış ucu: duvarın kenarı sütunun arkasında
                EgyptColumn(x1 - 0.35f, landing, pillarTop); // mesaya bakan uç
                foreach (float px in pillars ?? new float[0])
                    EgyptColumn(px, floor, pillarTop);
                EgyptColumn(x1 - 2.4f, landing, pillarTop);
                // İnişin yüzü: taş kenar, arkası katmanlı toprak (tavanla aynı taş çerçeve mantığı)
                StoneEdge(edge, landing, floor - 0.9f, 1, soilTop: 0.05f, soilBottom: 0f);
                UnderRim(edge - 1.3f, edge + 0.1f, landing); // dibinde toprakla geçiş
            }

            /// <summary>
            /// Taş döşeme (misir_zemin): zeminin üstüne oturan taş kat, altı toprak (ev mantığı). Altındaki toprağın
            /// pürüzlü kenarı taşın alt kenarını yer: geçiş cetvel çizgisi olmasın. Yalnızca görsel.
            /// </summary>
            public void StoneFloor(float x0, float x1, float floor, float rimFrom = float.NaN, bool rim = true, float rimTo = float.NaN)
            {
                Sprite slab = TestSceneBuilder.Prop("misir_zemin") ?? TestSceneBuilder.Prop("kapi_esik");
                if (slab == null || x1 - x0 <= 0.2f)
                    return;
                float h = slab.bounds.size.y, bottom = floor - h + 0.14f;
                TileProp(slab.name, x0, x1, bottom, floor + 0.14f, 4);
                if (!rim)
                    return;
                Sprite rimArt = LayerArt(RimArt);
                float r0 = float.IsNaN(rimFrom) ? x0 : rimFrom, r1 = float.IsNaN(rimTo) ? x1 : rimTo; // yandaki taş kenarın üstüne binmesin
                TiledArt(decor, Name("DosemeAltKenar"), rimArt, new Vector2((r0 + r1) / 2f + OriginX, bottom + RimRise),
                    new Vector2(r1 - r0, rimArt.bounds.size.y), 5);
            }

            /// <summary>Görünmez yürüme yüzeyi (zemin katmanı): üstü top'ta. Görseli ayrıca çizilir (ör. StoneFloor).</summary>
            public void WalkFloor(float x0, float x1, float top)
            {
                const float thickness = 0.5f;
                var go = new GameObject(Name("YurumeZemini")) { layer = ctx.GroundLayer };
                go.transform.SetParent(geometry);
                go.transform.position = new Vector3((x0 + x1) / 2f + OriginX, top - thickness / 2f, 0f);
                go.AddComponent<BoxCollider2D>().size = new Vector2(x1 - x0, thickness);
            }

            /// <summary>
            /// Bölgedeki (dünya x) taş-toprak geçişlerini son gizli toprağa bağlar: dışarıdan aynı görünürler, Gila içeri
            /// girince toprakla birlikte saydamlaşırlar.
            /// </summary>
            public void HideSoilRims(Rect area)
            {
                Transform rock = secretRocks[secretRocks.Count - 1].rock;
                Sprite rim = LayerArt(RimArt), side = TestSceneBuilder.Prop("misir_toprak_dikey");
                foreach (SpriteRenderer sr in decor.GetComponentsInChildren<SpriteRenderer>()
                    .Concat(geometry.GetComponentsInChildren<SpriteRenderer>()).ToList())
                {
                    if (sr.sprite == null || (sr.sprite != rim && sr.sprite != side))
                        continue;
                    Bounds b = sr.bounds;
                    if (!area.Contains((Vector2)b.center) || b.min.x < area.xMin || b.max.x > area.xMax)
                        continue;
                    sr.transform.SetParent(rock, true);
                    sr.sortingOrder = SecretOrder + 1;
                }
            }

            /// <summary>Gizli toprak (SecretRock) saçaksız ve alt yüzsüz: yalnız düz toprak ve çatlaklar.</summary>
            public void SoilSecret(float x0, float x1, float yMin, float yMax)
            {
                SecretRock(x0, x1, yMin, yMax);
                Transform rock = secretRocks[secretRocks.Count - 1].rock;
                foreach (Transform child in rock.Cast<Transform>().Where(t => t.name == "AltYuz" || t.name == "Sacak").ToList())
                    Object.DestroyImmediate(child.gameObject);
            }

            /// <summary>
            /// Tünelin meydana açılan ağzı (x0..x1, taş kuşak yMin..yMax): başta kuşak kesintisiz, burada yalnız görünmez
            /// zemin (CrumbleCover, üstü walkTop'ta), kuşağın altında iki taş kanat. Gila basınca kanatlar aşağı açılır;
            /// açık ağız (karanlık delik, kuşağın önünde) o an görünür.
            /// </summary>
            public CrumbleCover TunnelMouth(float x0, float x1, float yMin, float yMax, float walkTop)
            {
                var open = new GameObject(Name("TunelAgziAcik"));
                open.transform.SetParent(decor);
                var hole = new GameObject("Delik").AddComponent<SpriteRenderer>();
                hole.transform.SetParent(open.transform);
                hole.sprite = ctx.Solid;
                Vector2 unit = ctx.Solid.bounds.size;
                hole.transform.localScale = new Vector3((x1 - x0) / unit.x, (walkTop - yMin + 0.1f) / unit.y, 1f);
                hole.transform.position = new Vector3((x0 + x1) / 2f + OriginX, (yMin + walkTop) / 2f, 0f);
                hole.color = CaveWallDark;
                hole.sortingOrder = 7;
                open.SetActive(false);

                var cover = new GameObject(Name("TunelAgziOrtusu"));
                cover.transform.SetParent(geometry);
                cover.transform.position = new Vector3((x0 + x1) / 2f + OriginX, yMin, 0f);
                cover.layer = ctx.GroundLayer;
                var box = cover.AddComponent<BoxCollider2D>();
                box.size = new Vector2(x1 - x0, walkTop - yMin);
                box.offset = new Vector2(0f, (walkTop - yMin) / 2f);
                // İki taş kanat: kuşağın alt kenarında ağzı kapatır (aşağıdan çıkış belli olsun), Gila tünelden
                // gelince menteşelerinden aşağı açılır. Kırık taş uç yok (kullanıcı: kırık kenar uyumsuz).
                Transform Leaf(string name, float hingeX, int side)
                {
                    var hinge = new GameObject(name).transform;
                    hinge.SetParent(decor);
                    hinge.position = new Vector3(hingeX + OriginX, yMin, 0f);
                    var leaf = new GameObject("Kanat").AddComponent<SpriteRenderer>();
                    leaf.transform.SetParent(hinge, false);
                    leaf.sprite = TestSceneBuilder.Prop("tunel_kanat");
                    float w = leaf.sprite != null ? leaf.sprite.bounds.size.x : (x1 - x0) / 2f;
                    leaf.transform.localPosition = new Vector3(side * w / 2f, 0f, 0f); // alt ortadan pivotlu: kuşağın içinde
                    leaf.flipX = side < 0;
                    leaf.sortingOrder = 9;
                    return hinge;
                }
                var crumble = cover.AddComponent<CrumbleCover>();
                var so = new SerializedObject(crumble);
                so.FindProperty("reveal").objectReferenceValue = open;
                so.FindProperty("leftLeaf").objectReferenceValue = Leaf("SolKanat", x0, 1);
                so.FindProperty("rightLeaf").objectReferenceValue = Leaf("SagKanat", x1, -1);
                so.ApplyModifiedPropertiesWithoutUndo();
                return crumble;
            }

            /// <summary>
            /// Kestirme tünelin kuyusunun kapağı: odanın zemininin bir parçası gibi (taş temel ve döşeme), çarpışmalı;
            /// SealTunnel mühür yarısı alınınca onu açar (yarının ara sahnesi), tünelin ağzını (mouth) da açar.
            /// </summary>
            public void SealTunnelCover(float x0, float x1, float bottom, float top, SealHalf half, CrumbleCover mouth)
            {
                var cover = new GameObject(Name("TunelKapagi"));
                cover.transform.SetParent(geometry);
                cover.transform.position = new Vector3((x0 + x1) / 2f + OriginX, (bottom + top) / 2f, 0f);
                cover.layer = ctx.GroundLayer;
                var box = cover.AddComponent<BoxCollider2D>();
                box.size = new Vector2(x1 - x0, top - bottom);
                TileProp("misir_dolgu", x0, x1, bottom, top - 0.5f, 3).transform.SetParent(cover.transform, true);
                if (TestSceneBuilder.Prop("misir_zemin") is Sprite slab)
                    TileProp("misir_zemin", x0, x1, top - slab.bounds.size.y + 0.14f, top + 0.14f, 4).transform.SetParent(cover.transform, true);
                var tunnel = cover.AddComponent<SealTunnel>();
                var so = new SerializedObject(tunnel);
                so.FindProperty("half").objectReferenceValue = half;
                so.FindProperty("mouth").objectReferenceValue = mouth;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (half != null)
                {
                    var hso = new SerializedObject(half);
                    hso.FindProperty("shortcut").objectReferenceValue = tunnel;
                    hso.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            /// <summary>Taşın alt kenarıyla altındaki toprak arasına pürüzlü geçiş (döşemenin altındakiyle aynı).</summary>
            public void UnderRim(float x0, float x1, float bottom)
            {
                Sprite rimArt = LayerArt(RimArt);
                TiledArt(decor, Name("DosemeAltKenar"), rimArt, new Vector2((x0 + x1) / 2f + OriginX, bottom + RimRise),
                    new Vector2(x1 - x0, rimArt.bounds.size.y), 7);
            }

            /// <summary>Kayanın sol ucunda dikey taş kenar (x sol dış kenar): blok dolgu ve kırık taş kenar. Yalnızca görsel.</summary>
            public void StoneEdge(float x, float yMin, float yMax, int side = -1, float soilTop = 0.7f, float soilBottom = 0.5f, bool outerFace = true)
            {
                Sprite edge = TestSceneBuilder.Prop("misir_kenar");
                if (edge == null)
                    return;
                float w = edge.bounds.size.x;
                // x dış kenar; taş içeri doğru 1 birim. İç kenar kırık tuğlalarla toprağa karışarak biter.
                if (side < 0)
                {
                    TileProp("misir_dolgu", x + w * 0.5f, x + 1f, yMin, yMax, 4);
                    TileProp("misir_kenar", x, x + w, yMin, yMax, 6).flipX = true;
                    TileProp("misir_kenar", x + 1f - 0.15f, x + 1f - 0.15f + w, yMin, yMax, 5);
                    SoilSide(x + 1f + w - 0.3f, yMin + soilBottom, yMax - soilTop, -1); // uçlar taş döşemeye/kuşağa taşmasın
                }
                else
                {
                    // outerFace false: dış yüz düz dolgu (bir sütuna yaslanır; kırık kenarın koyu çizgisi görünmesin)
                    TileProp("misir_dolgu", x - 1f, outerFace ? x - w * 0.5f : x + 0.45f, yMin, yMax, 4); // düz yüz sütunun kenarına biner: arada toprak görünmesin
                    if (outerFace)
                        TileProp("misir_kenar", x - w, x, yMin, yMax, 6);
                    TileProp("misir_kenar", x - 1f + 0.15f - w, x - 1f + 0.15f, yMin, yMax, 5).flipX = true;
                    SoilSide(x - 1f - w + 0.3f, yMin + soilBottom, yMax - soilTop, 1);
                }
            }

            /// <summary>
            /// Toprağın taşa bakan dikey pürüzlü kenarı (misir_toprak_dikey, tools/misir_gecis_yap.py): x taşın bittiği
            /// çizgi, stoneSide taşın hangi yanda kaldığı. Zemindeki taş-toprak geçişinin yana çevrilmişi.
            /// </summary>
            void SoilSide(float x, float yMin, float yMax, int stoneSide)
            {
                Sprite rim = TestSceneBuilder.Prop("misir_toprak_dikey");
                if (rim == null || yMax - yMin < 0.5f)
                    return;
                float w = rim.bounds.size.x;
                float x0 = stoneSide < 0 ? x - 3f / 32f : x - w + 3f / 32f;
                TileProp("misir_toprak_dikey", x0, x0 + w, yMin, yMax, 6).flipX = stoneSide > 0;
            }

            /// <summary>
            /// Toprak tavanın altına oturan taş kuşak: blok dolgu, altında hiyeroglifli tavan şeridi, üstünde ince taş
            /// korniş. Uçlar kırık taş kenarla biter. Yalnızca görsel.
            /// </summary>
            /// <param name="rimTo">Üstteki toprak geçişinin sağ ucu (üstü açık bir tünelin tabanına binmesin).</param>
            public void StoneBand(float x0, float x1, float yMin, float yMax, bool soilLeft = false, float rimTo = float.NaN)
            {
                Sprite band = TestSceneBuilder.Prop("misir_tavan"), cornice = TestSceneBuilder.Prop("misir_zemin"),
                    edge = TestSceneBuilder.Prop("misir_kenar");
                if (band == null)
                    return;
                TileProp("misir_dolgu", x0, x1, yMin, yMax, 4);
                TileProp("misir_tavan", x0, x1, yMin, yMin + band.bounds.size.y, 5);
                if (cornice != null)
                    TileProp("misir_zemin", x0, x1, yMax - 0.45f, yMax, 5);
                // Üstündeki toprakla geçiş: toprağın pürüzlü kenarı ters çevrilip kornişe biner (uçlardaki taş kenardan içeride)
                Sprite rim = LayerArt(RimArt);
                // soilLeft: sol uç toprağa bakar; üst geçiş uca kadar sürer (ucun dikey yüzünü yandaki StoneEdge çizer)
                float r0 = soilLeft ? x0 - 0.5f : x0 + 1.5f, r1 = float.IsNaN(rimTo) ? x1 - 1.5f : rimTo; // soilLeft: yandaki dikey geçişle köşede birleşir
                SpriteRenderer edgeRim = TiledArt(decor, Name("KusakUstKenar"), rim, new Vector2((r0 + r1) / 2f + OriginX, yMax - RimRise),
                    new Vector2(r1 - r0, rim.bounds.size.y), 6);
                edgeRim.flipY = true;

                if (edge != null)
                {
                    float w = edge.bounds.size.x;
                    TileProp("misir_kenar", x0, x0 + w, yMin, yMax, 6).flipX = true;
                    TileProp("misir_kenar", x1 - w, x1, yMin, yMax, 6);
                }
            }

            /// <summary>
            /// Mısır sütunu (misir_sutun_*): yuvarlak kaide, hiyeroglif kuşaklı gövde, açık lotus başlık; floor'dan top'a.
            /// front: odanın içinde, önde (daha aydınlık); değilse arka planda loş.
            /// </summary>
            public void EgyptColumn(float x, float floor, float top, bool front = false, float brokenAt = float.NaN)
            {
                Sprite shaft = TestSceneBuilder.Prop("misir_sutun"), cap = TestSceneBuilder.Prop("misir_sutun_baslik"),
                    foot = TestSceneBuilder.Prop("misir_sutun_kaide");
                if (shaft == null || cap == null || foot == null)
                    return;
                var tint = front ? new Color(0.92f, 0.88f, 0.82f, 1f) : new Color(0.7f, 0.65f, 0.6f, 1f);
                int order = front ? -12 : -15;
                float half = shaft.bounds.extents.x;
                float footTop = floor + foot.bounds.size.y, capBottom = top - cap.bounds.size.y;
                Sprite broken = TestSceneBuilder.Prop("misir_sutun_kirik");
                if (!float.IsNaN(brokenAt) && broken != null)
                {
                    // Kırık sütun: kaidesi yok, gövde kırık uçla biter (tools/misir_gecis_yap.py)
                    ShrinePropTint("misir_sutun_kirik", x, brokenAt, order, tint);
                    footTop = brokenAt + broken.bounds.size.y;
                }
                else
                    ShrinePropTint("misir_sutun_kaide", x, floor, order + 1, tint);
                if (capBottom > footTop)
                    TileProp("misir_sutun", x - half, x + half, footTop - 0.05f, capBottom + 0.05f, order).color = tint;
                ShrinePropTint("misir_sutun_baslik", x, capBottom, order + 1, tint);
            }

            /// <summary>Arka plandaki loş sütun: kaide, gövde, başlık (floor'dan top'a).</summary>
            void BackPillar(float x, float floor, float top)
            {
                Sprite shaft = TestSceneBuilder.Prop("kapi_sutun"), cap = TestSceneBuilder.Prop("kapi_sutun_baslik"),
                    foot = TestSceneBuilder.Prop("kapi_sutun_kaide");
                if (shaft == null || cap == null || foot == null)
                    return;
                var tint = new Color(0.55f, 0.5f, 0.46f, 1f);
                float half = shaft.bounds.extents.x;
                float footTop = floor + foot.bounds.size.y, capBottom = top - cap.bounds.size.y;
                ShrinePropTint("kapi_sutun_kaide", x, floor, -15, tint);
                if (capBottom > footTop)
                    TileProp("kapi_sutun", x - half, x + half, footTop - 0.05f, capBottom + 0.05f, -15).color = tint;
                ShrinePropTint("kapi_sutun_baslik", x, capBottom, -15, tint);
            }

            void ShrinePropTint(string sprite, float x, float y, int order, Color tint)
            {
                ShrineProp(sprite, x, y, order);
                occupied.RemoveAt(occupied.Count - 1); // arka plan: önündeki eşyaları itmesin
                decor.GetChild(decor.childCount - 1).GetComponent<SpriteRenderer>().color = tint;
            }

            /// <summary>Taş ayaklı ateş kâsesi: alevin sıcak ışığıyla.</summary>
            public void Brazier(float x, float floor)
            {
                ShrineProp("kapi_mangal", x, floor, 5);
                LiveFlame(x - 0.047f, floor + 0.56f, 1f, 6);
                Glow(x, floor + 1.3f, new Color(1f, 0.66f, 0.3f), 3.5f, 0.3f);
            }

            /// <summary>Kapının yarılarını ve tanıtım turunu bağlar. introX yerel: Gila onu geçince tur bir kez oynar.</summary>
            public void SetupSealGate(SealGate gate, SealHalf left, SealHalf right, float introX, Transform[] stops, string[] texts)
            {
                var so = new SerializedObject(gate);
                so.FindProperty("leftHalf").objectReferenceValue = left;
                so.FindProperty("rightHalf").objectReferenceValue = right;
                so.FindProperty("introX").floatValue = introX + OriginX;
                SerializedProperty stopList = so.FindProperty("tourStops");
                stopList.arraySize = stops.Length;
                for (int i = 0; i < stops.Length; i++)
                    stopList.GetArrayElementAtIndex(i).objectReferenceValue = stops[i];
                SerializedProperty textList = so.FindProperty("tourTexts");
                textList.arraySize = texts.Length;
                for (int i = 0; i < texts.Length; i++)
                    textList.GetArrayElementAtIndex(i).stringValue = texts[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
