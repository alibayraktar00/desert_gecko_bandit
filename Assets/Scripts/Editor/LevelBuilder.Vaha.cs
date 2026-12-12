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
                R(59.5f, 70f, 9f, 12f), R(59.5f, 61.5f, 7.5f, 9f),
                // Halka: kaya çekirdeğin (x 56..66, y 2..4.5) çevresinde dönen koridor, iki yanından inilir. Üst kolu sola U1 olarak
                // sürer: U1 (sola) → U2 (sağa) → U3 havuz (sola) → sızıntı bacası → tünel → tapınak
                // Üst kol P1'in inişinde kesik (x 56..59.5 toprak): tapınağa sağ kuyudan inip alt koldan dolaşılır, sol
                // kuyudan çıkılır
                R(42f, 56f, 4.5f, 7.5f), R(59.5f, 70f, 4.5f, 7.5f), R(52f, 56f, -1f, 4.5f), R(66f, 70f, -1f, 4.5f), R(52f, 70f, -1f, 2f),
                R(42f, 44.5f, 3.5f, 4.5f),
                R(42f, 50f, 0.5f, 3.5f), R(47.5f, 50f, -0.5f, 0.5f),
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
            p.NoFringe.Add(W(59.5f, 70f, 11.9f, 13.1f));
            p.NoFringe.Add(W(60f, 91f, slabBottom - 0.1f, slabBottom + 1f)); // tavanın altı taş kuşak (StoneBand)
            p.CarvedRock(R(0f, 84f, -8f, top), open.Concat(pond).Concat(pool).ToArray(), noClimbBelowX: -1f);
            // Gizli bacanın kenarları süslenmez: yüzleri sahte kayanın dışına taşıp bacayı ele verirdi. Kayanın sağ ucu
            // (koridorun bittiği, mesanın önüne atlanan yer) da pürüzlü yüz alır.
            Rect shaft = R(2f, 4.5f, 7f, top);
            p.DressCarved(open.Concat(new[] { R(84f, 90f, 3f, top) }).ToArray(), -8f, top, skip: shaft);
            // Kayanın üstü gömülü sayılıyor: tepe ve meydanın topraklı katmanları ayrıca çizilir (baca kendi örtüsünü çizer)
            p.SurfaceSoil(0f, 2f, top);
            p.SurfaceSoil(4.5f, 14f, top);
            p.SurfaceSoil(47f, 59.5f, top);
            p.SurfaceSoil(59.5f, 70f, top, 1f); // kapağın altındaki koridorun tavanı ince: toprak koridora sarkmasın
            p.SurfaceSoil(70f, 84f, top);
            p.Ground(0f, 84f, -8f); // kayanın altı: zemin listesi kesintisiz (uçurum sayılmasın)
            // Yer altı koridorlarının arkası mağara duvarı (gökyüzü görünmesin); tapınağın kendi duvarı var
            // Yer altı koridorlarının arkası mağara duvarı (gökyüzü görünmesin); tapınağın kendi duvarı var
            p.DarkBack(17f, 70f, -5f, 7.5f);
            p.DarkBack(59.5f, 70f, 7.5f, 12f);
            p.DarkBack(2f, 4.5f, 7f, top);
            p.CaveFill(17f, 70f, -4f, 7.5f);
            p.CaveFill(59.5f, 70f, 7.5f, 10.4f); // üstü düz karanlık: tavandaki toprak parçaları koridoru alçaltıyordu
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
            p.Bug(31f, 8.3f);
            p.CrystalArc(10.5f, 14.6f, 16f, 12.2f, 3);

            // ---------------------------------------------------------------- meydan, kapak, iskeleler, kapı, tavan
            p.Checkpoint(50.5f, top);
            NotePickup note = p.Note(62.4f, top,
                "Çocuklar,\n\nAkbaba Mührü'nü ikiye\nböldüm, kimse geçemesin.\n\n" +
                "Bir yarısı vahanın altındaki\neski tapınakta. Yolu bu\nnotun yanındaki kapaktan.\n\n" +
                "Öbürü tavanın üstündeki\nyıkıntıda.\n\n- Patron");
            p.TrapDoor(63.8f, 65.8f, top, 1f, note); // üst koridorun (P1) ortasında, notun sağında
            p.Sign(60.2f, top, "Patronun notunu oku");
            p.Sign(56.6f, top, "İskelelerden tavanın\nüstüne çık");
            p.Ledge(53f, 56f, 15.4f, style: "plat_tahta");
            p.Ledge(57f, 60f, 17.8f, style: "plat_tahta");
            p.Ledge(53f, 56f, 20.2f, style: "plat_tahta");
            p.Ledge(57f, 60f, 22.6f, style: "plat_tahta");
            p.CrystalLine(54.5f, 16.2f, 2, 4.8f, vertical: true);
            p.CrystalLine(58.5f, 18.6f, 2, 4.8f, vertical: true);

            // Kaya tavan: iskelelerin sağından mesaya kadar. Kapı tavanın altına asılı, meydanın sağ ucunda.
            p.RockMass(61f, 90f, slabBottom, slabTop - 1f);
            p.Slab(61f, 90f, slabTop, 1f, fringe: false, surface: false); // içi her yerdeki eski toprak
            // Ev mantığı: tavan kayası toprak, revakın tavanı onun altına oturan taş kuşak (hiyeroglifli şerit)
            p.StoneBand(60.5f, 90f, slabBottom, slabBottom + 1.7f);
            // Tavanın üstü (yıkıntının tabanı) taş döşeme, sol ucu taş kenar: kayanın görünen bütün kenarları taş
            p.StoneFloor(60.5f, 111f, slabTop, rim: false); // yıkıntının tabanı, Akbaba'daki uzantı dahil
            p.StoneSides.Add(new Rect(p.OriginX + 60.5f, slabBottom - 0.1f, 1f, slabTop - slabBottom + 0.2f)); // dünya x
            p.StoneEdge(60.5f, slabBottom + 1.2f, slabTop - 0.3f);
            SealGate gate = p.SealGateAt(80f, top, -1f, slabBottom);
            // Kapı bölgesi baştan sona tapınak girişi: tavanın altı revak, kapının arkası salon, iniş tuğla temel
            p.TemplePorch(70f, 84f, 90f, top, 3f, slabBottom); // kapağın sağından başlar
            // Kapının önünde sunak: mühür yarıları üstünde birleşir, oradan kapının yuvasına uçar
            p.SealAltar(gate, 77f, top);
            p.Brazier(74.6f, top);
            p.Brazier(82.6f, top);
            float beam = slabBottom - 0.55f - 0.84f; // tavan kirişinin alt kenarı (TemplePorch)
            p.ShrineHang("tapinak_sancak", 70.9f, beam, -11); // dış sütunun üstünde
            p.ShrineHang("tapinak_sancak", 87.6f, beam);
            p.ShrineProp("tapinak_mesale", 75.8f, 15.6f, -12);
            p.LiveFlame(75.8f, 15.6f + 0.95f, 0.7f, -11);
            p.Glow(75.8f, 16.9f, new Color(1f, 0.66f, 0.3f), 3f, 0.3f);
            p.ShrineProp("tapinak_moloz", 71.4f, top, 5); // dış sütunun kırılıp düşen alt parçası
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
            p.Sign(64f, 4.5f, "Sağdaki kuyudan in,\nhalkadan dolaş");
            p.CrystalLine(57.5f, -0.2f, 8, 1.3f);
            p.Snake(61f, -1f);
            p.Bug(68f, 3f);
            p.Ledge(68f, 70f, 1.8f, style: "plat_tas");
            p.Ledge(52f, 54f, 1.8f, style: "plat_tas");
            p.Ledge(52f, 56f, 4.5f, style: "plat_tas");

            // ---------------------------------------------------------------- 1. parça: yer altı
            p.Sign(46.5f, 4.5f, "Sola yürü, aşağı atla");
            p.CrystalLine(44f, 5.2f, 4, 1.4f);
            p.Scorpion(47f, 0.5f);
            p.CrystalLine(44f, 1.2f, 3, 1.5f);
            p.Checkpoint(46.5f, -4f);
            p.Snake(37f, -4f);
            p.Bug(42f, -2.7f);
            p.Seep(30.6f, 5.2f, -4.2f);
            p.Pond("vaha_havuz", 30f, -7f);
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
            p.Jackal(5.5f, 0f);
            Sprite altar = TestSceneBuilder.Prop("tapinak_sunak");
            float altarTop = altar != null ? altar.bounds.size.y - 0.35f : 2f;
            SealHalf left = p.SealHalfAt("muhur_sol", -1, 8.6f, altarTop, null);
            p.ArrowSign(1f, 0f, "yukari"); // çıkış: taş raflardan tavandaki gizli bacaya

            // ---------------------------------------------------------------- 2. parça: tavanın üstündeki yıkıntı
            // Sol duvar (altından girilir), A duvarı (yerden yükselir, üstünden aşılır), B duvarı (tavandan sarkar,
            // altından geçilir). Sağ duvar mesanın kendisi.
            p.NoFringe.Add(W(62f, 112f, mazeRoof - 0.1f, mazeRoof + 1f)); // Akbaba'daki uzantının tavanı da
            p.NoFringe.Add(W(62f, 91f, mazeRoof + 2.9f, mazeRoof + 4f));
            p.RockMass(63f, 90f, mazeRoof + 3f, 60f); // çatının üstü dolu toprak: yukarıda boşluk görünmesin
            p.RockMass(63f, 90f, mazeRoof, mazeRoof + 2f);
            p.Slab(63f, 90f, mazeRoof + 3f, 1f, fringe: false, surface: false);
            p.ShrineWall(63f, 111f, slabTop, mazeRoof);
            // Çatı da taş çerçeve: altında hiyeroglifli kuşak, sol ucu taş kenar, içi eski toprak
            p.StoneBand(63f, 111f, mazeRoof, mazeRoof + 1.7f);
            // Sağ duvar (mesanın içi, x 111): taş kenar
            p.StoneSides.Add(new Rect(p.OriginX + 110.5f, slabTop - 0.1f, 1f, mazeRoof - slabTop + 0.2f));
            p.StoneEdge(111f, slabTop, mazeRoof);
            p.StoneSides.Add(new Rect(p.OriginX + 62.5f, mazeRoof - 0.1f, 1f, 3.2f));
            p.StoneEdge(63f, mazeRoof + 1.2f, mazeRoof + 2.7f);
            p.ShrineBlock(63f, 64.5f, 29.5f, mazeRoof, hanging: true, plainTop: true); // dış duvar: lotus kökü dışarı taşmasın
            p.ShrineBlock(70.8f, 72.3f, slabTop, 34.5f, hanging: false);
            p.ShrineBlock(79f, 80.5f, 30f, mazeRoof, hanging: true);
            // C3: sondaki oda
            p.Checkpoint(65.5f, slabTop);
            p.Ledge(65f, 68f, 29.3f, style: "plat_tahta"); // taş duvarın önünde taş raf görünmüyordu
            p.Ledge(67.5f, 70.5f, 32f, style: "plat_tahta");
            // İki katlı iniş: A duvarının üstünden A rafına, sağ ucundaki boşluktan B rafına, B'nin sol ucundan zemine;
            // oradan B duvarının altından geçilir. Raflar katı: aşağı kestirme yok.
            p.StoneShelf(72.3f, 77.5f, 33f);
            p.StoneShelf(74f, 79f, 30.9f);
            p.CrystalLine(73.6f, 33.8f, 3, 1.3f);
            p.CrystalLine(77.4f, 31.7f, 3, -1.3f);
            p.ArrowSign(78f, 30.9f, "asagi");
            p.CrystalLine(66.5f, 30.1f, 3, 1f);
            p.ShrineProp("tapinak_nis", 75.5f, slabTop);
            p.Scorpion(76f, slabTop);
            p.CrystalLine(73.5f, slabTop + 0.8f, 4, 1.4f);

            // Uzantı (x 80.5..111, mesanın içine): B duvarının altından geçince tahta çıkıntılarla üst kata (U1) çıkılır.
            // U1'de tavandan sarkıt düşer; ucundaki çürük tahta köprü basılınca yıkılır (düşen alttaki odaya iner,
            // çıkıntılardan yeniden çıkar). Köprünün ötesindeki U2 taş ayağın üstünde; ucundan mühür odasına inilir,
            // odadan tahta çıkıntılarla U2'ye geri çıkılır.
            p.Checkpoint(81.6f, slabTop);
            p.Ledge(82f, 84f, 28.8f, style: "plat_tahta");
            p.Ledge(85.5f, 87.5f, 31.8f, style: "plat_tahta");
            p.ArrowSign(84.6f, slabTop, "yukari");
            p.StoneShelf(88.2f, 94f, 35.4f);                // U1
            p.FallingRock(91.6f, mazeRoof - 0.3f);
            p.CrystalLine(89f, 36.2f, 3, 1.1f);
            p.Crumble(95.5f, 35.4f, "tahta_ray");           // çürük köprü
            p.Crumble(98.3f, 35.4f, "tahta_ray");
            p.ShrineBlock(99.8f, 101.3f, slabTop, 34.8f, hanging: false); // U2'yi taşıyan ayak, alttaki odayı ikiye böler
            p.StoneShelf(99.8f, 102.6f, 35.4f);             // U2
            p.CrystalLine(100.2f, 36.2f, 2, 1.2f);
            p.ArrowSign(102f, 35.4f, "sag_asagi");
            // Köprünün altındaki oda: düşen buraya iner (ödül kristalleri, böcek)
            p.CrystalLine(89.4f, slabTop + 0.8f, 6, 1.4f);
            p.Bug(93f, 28f);
            p.ShrineLamp(96.5f, 30.5f);
            p.Scorpion(91f, slabTop);
            // Mühür odası
            p.ShrineProp("tapinak_kemikler", 103.4f, slabTop, -10);
            p.ShrineProp("tapinak_akbaba_heykel", 109.6f, slabTop);
            p.Snake(107.4f, slabTop);
            p.Ledge(106.5f, 108.8f, 29.6f, style: "plat_tahta");
            p.Ledge(103.6f, 105.6f, 32.6f, style: "plat_tahta");
            p.ShrineProp("tapinak_kaide", 105f, slabTop, -11);
            Sprite plinth = TestSceneBuilder.Prop("tapinak_kaide");
            SealHalf right = p.SealHalfAt("muhur_sag", 1, 105f, slabTop + (plinth != null ? plinth.bounds.size.y - 0.2f : 1.2f), null);

            // ---------------------------------------------------------------- tanıtım turu
            Transform gateStop = p.Marker("TurKapi", 80f, top + 2.2f);
            Transform shrineStop = p.Marker("TurTapinak", 8.6f, 3.2f);
            Transform ruinStop = p.Marker("TurYikinti", 105f, slabTop + 2.4f);
            p.SetupSealGate(gate, left, right, 4f,
                new[] { gateStop, shrineStop, ruinStop },
                new[] { "Akbaba Mührü'nün yuvası... boş.", "Bir yarısı vahanın altındaki tapınakta,", "öbürü tavanın üstündeki yıkıntıda!" });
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
            p.Deco("vaha_tas_sag", 38.4f, basin, -8);
            // Sazlar suyun içinden çıkar: dipleri çukurun kıyısının (4) ve suyun (20) arkasında
            p.Deco("vaha_sazlik", 26.7f, 6.3f, 3);
            p.Deco("vaha_sazlik", 35.3f, 6.3f, 3);
            p.Deco("vaha_ot", 22.6f, basin);
            p.Deco("vaha_ot", 40.6f, basin);
            p.Deco("yuz_kurukafa", 11f, VahaGround);
            p.Deco("yuz_kaktuslar", 58.6f, VahaGround);
            p.Deco("vaha_ot", 52.8f, VahaGround);
        }

        internal partial class LevelPainter
        {
            const int ShrineBackOrder = -17;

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
            /// Göletten tavandaki çatlağa sızan su: çatlaktan kısa, ince bir sızıntı ve aralıklı damlalar; dipte küçük
            /// halkalar. Şelale gibi kesintisiz akmaz.
            /// </summary>
            public void Seep(float x, float top, float bottom)
            {
                Sprite stream = TestSceneBuilder.Prop("vaha_su_selale");
                if (stream != null)
                {
                    float w = stream.bounds.size.x * 0.5f;
                    SpriteRenderer sr = TileProp("vaha_su_selale", x - w / 2f, x + w / 2f, top - 1.1f, top, -8);
                    sr.color = new Color(0.85f, 0.95f, 0.95f, 0.55f);
                }
                foreach (float dx in new[] { 0f, -0.25f, 0.3f })
                    Drip(x + dx, top - 1.1f, bottom);
                Drip(x - 1.4f, top, bottom);
                if (TestSceneBuilder.Prop("vaha_su_kopuk") != null)
                {
                    ShrineProp("vaha_su_kopuk", x, bottom - 0.15f, 22);
                    occupied.RemoveAt(occupied.Count - 1);
                }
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
                }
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
                                if (stone && segTop - segBottom >= 0.5f)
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
            public void ShrineBlock(float x0, float x1, float yMin, float yMax, bool hanging, bool plainTop = false)
            {
                Sprite shaft = TestSceneBuilder.Prop("misir_ayak_govde"),
                    head = TestSceneBuilder.Prop(plainTop ? "misir_ayak_govde" : hanging ? "misir_ayak_kok" : "misir_ayak_ust"),
                    foot = TestSceneBuilder.Prop(hanging ? "misir_ayak_kirik" : "misir_ayak_alt");
                if (shaft != null && head != null && foot != null && yMax - yMin > head.bounds.size.y + foot.bounds.size.y)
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
                    TileProp(foot.name, cx - foot.bounds.extents.x, cx + foot.bounds.extents.x, yMin - sink, footTop - sink, hanging ? 4 : 3)
                        .transform.SetParent(root.transform);
                    footTop -= sink;
                    TileProp(shaft.name, cx - sw, cx + sw, footTop - 0.05f, headBottom + 0.05f, 3).transform.SetParent(root.transform);
                    TileProp(head.name, cx - head.bounds.extents.x, cx + head.bounds.extents.x, headBottom, yMax, 4).transform.SetParent(root.transform);
                    return;
                }
                SpriteRenderer body = TileProp("tapinak_duvar", x0, x1, yMin, yMax, 3);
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
                    SpriteRenderer cap = TileProp("tapinak_friz", x0 - 0.1f, x1 + 0.1f, y0, y0 + h, 4);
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
                    edge.sortingOrder = 5;
                }
            }

            /// <summary>Katı taş raf (yıkıntının iniş katları): üstüne inilir, içinden geçilmez. top yerel x'te üst kenar.</summary>
            public void StoneShelf(float x0, float x1, float top)
            {
                const float thick = 0.6f;
                SpriteRenderer sr = TileProp("misir_zemin", x0, x1, top - thick, top + 0.1f, 4);
                sr.transform.SetParent(geometry);
                sr.gameObject.layer = ctx.GroundLayer;
                var box = sr.gameObject.AddComponent<BoxCollider2D>();
                box.size = new Vector2(x1 - x0, thick);
                box.offset = new Vector2(0f, thick / 2f);
            }

            /// <summary>Akbaba Mührü'nün bir yarısı: yerde (y alt kenar) ya da carrier'ın ağzında.</summary>
            public SealHalf SealHalfAt(string sprite, int side, float x, float y, EnemyBase carrier)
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
                so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BankFont);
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
                // Yuvanın ortası: kapının alt yarısının boyu (tools/muhur_kapi_bol.py, alttan 75 px)
                Sprite lower = TestSceneBuilder.Prop("muhur_kapi_alt");
                so.FindProperty("socketOffset").vector2Value = new Vector2(0f, lower != null ? lower.bounds.size.y : size.y * 0.6f);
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
                ShrineWall(x0, edge, floor, ceilingY);
                ShrineWall(edge, x1, landing, ceilingY);
                ShrineWallEnd(x0, floor, ceilingY, -1); // revağın dış ucu: tuğlalar kırılarak gökyüzüne açılır
                Sprite friz = TestSceneBuilder.Prop("tapinak_friz");
                float fh = friz != null ? friz.bounds.size.y : 0.8f;
                float from = x0;
                foreach (Vector2 gap in floorGaps ?? new Vector2[0])
                {
                    StoneFloor(from, gap.x, floor);
                    from = gap.y;
                }
                StoneFloor(from, edge, floor);
                float pillarTop = ceilingY + 0.1f; // tavandaki taş kuşağa kadar
                EgyptColumn(x0 + 0.9f, floor, pillarTop, brokenAt: floor + 1.1f); // alt ucu kırık, parçaları yerde
                foreach (float px in pillars ?? new float[0])
                    EgyptColumn(px, floor, pillarTop);
                EgyptColumn(x1 - 2.4f, landing, pillarTop);
                // İnişin yüzü: taş kenar, arkası katmanlı toprak (tavanla aynı taş çerçeve mantığı)
                StoneEdge(edge, landing, floor - 0.9f, 1);
            }

            /// <summary>
            /// Taş döşeme (misir_zemin): zeminin üstüne oturan taş kat, altı toprak (ev mantığı). Altındaki toprağın
            /// pürüzlü kenarı taşın alt kenarını yer: geçiş cetvel çizgisi olmasın. Yalnızca görsel.
            /// </summary>
            public void StoneFloor(float x0, float x1, float floor, float rimFrom = float.NaN, bool rim = true)
            {
                Sprite slab = TestSceneBuilder.Prop("misir_zemin") ?? TestSceneBuilder.Prop("kapi_esik");
                if (slab == null || x1 - x0 <= 0.2f)
                    return;
                float h = slab.bounds.size.y, bottom = floor - h + 0.14f;
                TileProp(slab.name, x0, x1, bottom, floor + 0.14f, 4);
                if (!rim)
                    return;
                Sprite rimArt = LayerArt(RimArt);
                float r0 = float.IsNaN(rimFrom) ? x0 : rimFrom; // yandaki taş kenarın üstüne binmesin
                TiledArt(decor, Name("DosemeAltKenar"), rimArt, new Vector2((r0 + x1) / 2f + OriginX, bottom + RimRise),
                    new Vector2(x1 - r0, rimArt.bounds.size.y), 5);
            }

            /// <summary>Kayanın sol ucunda dikey taş kenar (x sol dış kenar): blok dolgu ve kırık taş kenar. Yalnızca görsel.</summary>
            public void StoneEdge(float x, float yMin, float yMax, int side = -1)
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
                }
                else
                {
                    TileProp("misir_dolgu", x - 1f, x - w * 0.5f, yMin, yMax, 4);
                    TileProp("misir_kenar", x - w, x, yMin, yMax, 6);
                    TileProp("misir_kenar", x - 1f + 0.15f - w, x - 1f + 0.15f, yMin, yMax, 5).flipX = true;
                }
            }

            /// <summary>
            /// Toprak tavanın altına oturan taş kuşak: blok dolgu, altında hiyeroglifli tavan şeridi, üstünde ince taş
            /// korniş. Uçlar kırık taş kenarla biter. Yalnızca görsel.
            /// </summary>
            public void StoneBand(float x0, float x1, float yMin, float yMax)
            {
                Sprite band = TestSceneBuilder.Prop("misir_tavan"), cornice = TestSceneBuilder.Prop("misir_zemin"),
                    edge = TestSceneBuilder.Prop("misir_kenar");
                if (band == null)
                    return;
                TileProp("misir_dolgu", x0, x1, yMin, yMax, 4);
                TileProp("misir_tavan", x0, x1, yMin, yMin + band.bounds.size.y, 5);
                if (cornice != null)
                    TileProp("misir_zemin", x0, x1, yMax - 0.45f, yMax, 5);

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
