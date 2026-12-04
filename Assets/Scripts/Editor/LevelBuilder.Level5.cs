using DesertGecko.Environment;
using UnityEngine;

namespace DesertGecko.EditorTools
{
    // Level 5: Gümüş Damar. Önceki levellerde olmayan beş fikir, her biri önce tanıtılır, sonra sıkıştırılır, sonunda
    // beklenmedik bir yerde kullanılır:
    //   A Kum Denizi     : bataklık kum, kayan kum yamacı, titreşimi duyan kum solucanı (sonunda göçüğü ona kırdırırsın)
    //   B Gümüş Madeni   : ayna ışını bulmacası (mühür, tutma kapısı, barikat yakma; sonunda gövdenle ışığı kesersin)
    //   C Maden Hattı    : maden arabası, kırık ray, makas (giderken kolu çevirirsin)
    //   D Rafineri       : fenerli bekçiler, saklanma; sonunda lambanın huzmesiyle nöbetçinin gözünü alırsın
    //   E Kaçış          : solucan ve bataklık birlikte, gece
    public static partial class LevelBuilder
    {
        const float L5MadenX = 143f, L5HatX = 265f, L5RafineriX = 410f, L5KacisX = 544f;

        static void Level_5(LevelPainter p)
        {
            p.Spawn = new Vector2(0f, 0f);
            p.Boundary(-9f);
            p.Night = true;
            p.Cold = false;
            p.DuskStartX = 250f; // madenin içinde akşam olur: maden hattından gece çıkılır
            p.DuskEndX = L5RafineriX - 10f;
            p.DawnStartX = 1e5f;
            p.DawnEndX = 1e5f + 1f;
            p.Veins = new[] { "maden", "cevher", "kristal", "kaya", "fosil", "kemik", "yarik" };
            p.LedgeStyles = new[] { "plat_tahta", "plat_tas", "plat_cakil" };

            Gumus_KumDenizi(p);
            p.OriginX = L5MadenX;
            Gumus_Maden(p);
            p.OriginX = L5HatX;
            Gumus_MadenHatti(p);
            p.OriginX = L5RafineriX;
            Gumus_Rafineri(p);
            p.OriginX = L5KacisX;
            Gumus_Kacis(p);

            p.OriginX = 0f;
            p.ShotPoints.AddRange(new[]
            {
                new Vector2(10f, 3f), new Vector2(36f, 3f), new Vector2(60f, 4f), new Vector2(80f, 3f), new Vector2(110f, 3f),
                new Vector2(136f, 3f), new Vector2(155f, 3f), new Vector2(180f, 3f), new Vector2(205f, 3f), new Vector2(240f, 3f),
                new Vector2(280f, 1f), new Vector2(320f, 0f), new Vector2(360f, -1f), new Vector2(395f, 0f), new Vector2(430f, 0f),
                new Vector2(470f, 0f), new Vector2(500f, 0f), new Vector2(530f, 0f), new Vector2(560f, -1f), new Vector2(590f, 1f),
            });
        }

        // Kum Denizi (gündüz). Fikir: "durdukça batarsın". Bataklık kumda hoplayarak geçilir; kayan kum yamacında
        // durulmaz, kayarken zıplayan uzağa uçar (sonunda yamaç seni bataklığa atar: zamanında zıpla). Uzun kumsalda
        // solucan koşanı duyar: taştan taşa soluklanarak geçilir. Sonunda tünel göçükle tıkalı: solucanı oraya çekersen
        // göçüğü o kırar.
        static void Gumus_KumDenizi(LevelPainter p)
        {
            // Tanıtım: iki bataklık, aralarında ada
            p.Ground(-8f, 14f, 0f);
            p.PlaceSign(3f, 0f, "Kum Denizi");
            p.Sign(10.5f, 0f, "Bataklık kum: durdukça batarsın.\nZıplaya zıplaya karşıya geç!");
            p.Plant("kaktus_07", -4f, 0f);
            p.CrystalLine(5f, 0.7f, 3, 1f);
            p.Quicksand(14f, 20f, 0f);
            p.CrystalArc(14.5f, 1.5f, 19.5f, 1.5f, 3);
            p.Ground(20f, 30f, 0f);
            p.Scorpion(26f, 0f);
            p.Plant("kaktus_21", 22f, 0f);
            p.Quicksand(30f, 34.5f, 0f);
            p.Ground(34.5f, 36.5f, 0.6f, climbable: false); // ada: kısa soluklanma
            p.Crystal(35.5f, 1.6f);
            p.Quicksand(36.5f, 42f, 0f);
            p.Ground(42f, 47f, 0f);
            p.Checkpoint(45.5f, 0f);

            // Kayan kum yamacı: üstte işaret, yamaçtan kayarak in, dipte zıpla
            p.Ground(47f, 52f, 3f);
            p.Sign(49.5f, 3f, "Kayan kum: üstünde durulmaz.\nKayarken zıpla, uzağa uçarsın!");
            p.Ground(52f, 66f, 0f);
            p.SandSlope(52f, 3f, 60f, 0f);
            p.CrystalArc(61f, 2f, 65f, 3f, 3); // kayarak zıplayanın yolunda
            p.Ground(66f, 71f, 4.5f);
            p.Crystal(68.5f, 5.3f);

            // Bükülme: ikinci yamaç bataklığa iner. Yamacın dibinden zıplamayan bataklığa düşer.
            p.Ground(71f, 80f, 0f);
            p.SandSlope(71f, 4.5f, 80f, 0f, 8.5f);
            p.Quicksand(80f, 86f, 0f);
            p.CrystalArc(80.5f, 2.2f, 85.5f, 2.2f, 3);

            // Solucan kumsalı: uzun kum, arada taşlar
            p.Ground(86f, 143f, 0f);
            p.Checkpoint(88f, 0f);
            p.Sign(90.5f, 0f, "Kumda uzun koşma: solucan titreşimi duyar.\nTaşlarda soluklan, havadayken ses çıkmaz.");
            p.SandCover(92f, 137.8f, 0f);
            foreach (float x in new[] { 99f, 108f, 117f, 126f })
            {
                p.Slab(x - 1.25f, x + 1.25f, 1.3f, 1.3f, surface: false);
                p.Crystal(x, 2.1f);
            }
            p.Jackal(113f, 0f); // solucan çakalı da yer: peşindeki çakalı solucanın üstüne çek
            p.Jackal(121f, 0f);
            // Aralığın sağ ucu göçüğün içine uzanır: solucan göçüğün dibine kadar gelir, ısırığı göçüğe değer.
            p.SandWorm(92f, 138.6f, 0f);

            // Bükülme: tünel göçükle tıkalı. Solucanı göçüğün dibine çek, son anda kaç.
            p.Sign(132.5f, 0f, "Tünel göçükle tıkalı.\nKumun altındaki dev bunu kırabilir mi?");
            p.CrackedWall(139f, 0f, 4f);
            p.RockMass(136f, 149f, 4f, 40f);
            p.MountainFace(136f, 40f, 4f, -1);
            p.DoorFade(136f, -1, 4f, 0f, 4f);
        }

        // Gümüş Madeni (mağara). Fikir: ayna ışını. Tavandaki yarıklardan güneş girer; gümüş aynalar dille çevrilir.
        //   B1 tanıtım: tek ayna, mühür mercek (bir kez yanınca kapı açık kalır)
        //   B2 sıkıştırma: alçak yol kayayla kapalı; ışık iki ayna ve iki asılı aynayla tavandan dolaşır. Tutma kapısı:
        //      ışık kesilince kapanır, ışığın altında durma.
        //   B3 başka kullanım: ışık kapı açmaz, kuru barikatı yakar
        //   B4 bükülme: mercek ışık gördükçe kapıyı kilitler; ışığı gövdenle kesip kapıya koşarsın
        static void Gumus_Maden(LevelPainter p)
        {
            const float f = -0.5f, roof = 7.5f;
            p.InCave = true;
            p.CaveWall(-6f, 122f, 40f);
            p.RockEdge(6f, roof, 4f, 1);
            // Tavan: güneş yarıklarının (8, 35.5, 64.5, 97.5) arasında kaya
            p.RockMass(6f, 7.5f, roof, 40f);
            p.RockMass(8.5f, 35f, roof, 40f);
            p.RockMass(36f, 64f, roof, 40f);
            p.RockMass(65f, 97f, roof, 40f);
            p.RockMass(98f, 122f, roof, 40f);
            foreach (float x in new[] { 8f, 35.5f, 64.5f, 97.5f })
                p.SunSlot(x, roof);
            p.CaveFloor(0f, 122f, f);

            // B1: tek ayna, mühür
            p.Checkpoint(1.5f, f);
            p.Sign(4f, f, "Gümüş ayna güneşi yansıtır.\nAynayı dille çevir (J).");
            p.Sunbeam(8f, roof, Vector2.down);
            p.Mirror(8f, f, new[] { 45f, 135f }, 0); // başta ışığı geriye (sola) atar
            SlidingDoor door1 = p.IronDoor(21.5f, f, roof - f, 3f);
            p.Lens(20f, f, BeamReceiver.Mode.Latch, door1);
            p.CrystalLine(12f, f + 1.5f, 3, 1.5f);

            // B2: alçak yol kayayla kapalı, ışık tavandan dolaşır. Tutma kapısı.
            p.Sign(24.5f, f, "Gövden ışığı keser.\nBu kapı ancak ışık sürerken açık kalır.");
            p.Mirror(30f, f, new[] { 45f, 135f }, 0); // 135'te soldan gelen ışığı yukarı atar
            p.Mirror(30f, f, new[] { 45f }, 0, hangY: f + 6f, roofY: roof); // yukarı gelen ışığı sağa
            p.Sunbeam(35.5f, roof, Vector2.down);
            p.Mirror(35.5f, f, new[] { 45f, 135f }, 1); // başta sağa: kayaya çarpar
            p.Slab(44f, 47f, f + 1.6f, 1.6f, surface: false); // alçak yolu kesen kaya
            p.Crystal(45.5f, f + 2.4f);
            p.Mirror(54f, f, new[] { 135f }, 0, hangY: f + 6f, roofY: roof); // sağa gelen ışığı aşağı, merceğe
            SlidingDoor door2 = p.IronDoor(57.5f, f, roof - f, 3f);
            p.Lens(54f, f, BeamReceiver.Mode.Hold, door2);
            p.CrystalLine(38f, f + 5.5f, 4, 1.5f); // ışığın tavandaki yolunu gösterir

            // B3: barikatı yak
            p.Checkpoint(60.5f, f);
            p.Sunbeam(64.5f, roof, Vector2.down);
            p.Mirror(64.5f, f, new[] { 45f, 135f }, 0);
            p.Sign(72f, f, "Kuru dikenli barikat.\nGüneşle tutuştur!");
            p.BurnBarricade(79f, f, roof);
            p.Snake(84f, f);
            // Barikat yandıktan sonra huzme sağa sürer: B4'ün merceğine ulaşmasın
            p.Slab(88f, 90f, f + 1.2f, 1.2f, surface: false);
            p.Crystal(89f, f + 2f);

            // B4: karanlık mercek. Işığı gövdenle kes, kapı açılınca koş.
            p.Checkpoint(91.5f, f);
            p.Sign(94f, f, "Bu mercek ışık gördükçe kapıyı kilitler.\nGölgen işe yarar mı?");
            p.Sunbeam(97.5f, roof, Vector2.down);
            SlidingDoor door4 = p.IronDoor(102.5f, f, roof - f, 3f, 5f);
            p.Lens(97.5f, f + 0.2f, BeamReceiver.Mode.Dark, door4, onStand: false);
            p.Yarasa(112f, roof, 3f);
            p.CrystalLine(106f, f + 1f, 4, 1.5f);
            p.InCave = false;
        }

        // Maden Hattı (mağara). Fikir: maden arabası. Bin, kalkar; inişte hızlanır, yokuşta yavaşlar.
        //   Tanıtım: tamponda biten ray. Sıkıştırma: kırık ray, ucunda atla. Bükülme: makas yanlış yolda; giderken
        //   kolu dille (ya da asılı levhayı kurşunla) çevir, yoksa araba kırık kola sapar.
        static void Gumus_MadenHatti(LevelPainter p)
        {
            const float roof = 7.5f;
            p.InCave = true;
            p.CaveWall(0f, 141f, 40f);
            p.RockMass(0f, 134f, roof, 40f);
            p.RockMass(134f, 145f, 1.5f, 40f);
            p.RockEdge(134f, roof, 1.5f, -1);
            p.MountainFace(145f, 40f, 1.5f, 1);
            p.DoorFade(145f, 1, 4.5f, -3.5f, 1.5f);

            // İstasyon ve ilk ray: tamponda biter
            p.CaveFloor(0f, 10f, -1f);
            p.Checkpoint(3f, -1f);
            p.Sign(5.5f, -1f, "Maden arabası: üstüne bin, kalkar.\nKırık rayda atla!");
            RailLine rail1 = p.Rail(RailLine.End.Buffer, 8.5f, -1f, 22f, -1f, 32f, -4f, 44f, -4f);
            p.Cart(rail1);
            p.CrystalArc(24f, 1.5f, 31f, -1f, 3);

            p.CaveFloor(42f, 52f, -4f);
            p.Checkpoint(46f, -4f);
            p.Sign(48f, -4f, "Makas: kolu dille ya da kurşunla çevir.\nAraba okun gösterdiği yola sapar.");
            p.Jackal(44.5f, -4f);

            // Kırık ray: yokuşun ucunda atla, karşıdaki arabaya
            RailLine rail2 = p.Rail(RailLine.End.Broken, 51f, -4f, 62f, -4f, 70f, -2f);
            p.Cart(rail2);
            p.CrystalArc(68f, 0.5f, 72.5f, 1f, 3);
            p.CaveFloor(72f, 76f, -2f);

            // Makaslı ray: inişten sonra makas. Başta kırık kola bakar.
            RailLine rail3 = p.Rail(RailLine.End.Switch, 74f, -2f, 88f, -2f, 96f, -5f, 106f, -5f);
            p.Cart(rail3);
            RailLine upper = p.Rail(RailLine.End.Buffer, 106f, -5f, 114f, -3f, 124f, -3f, 132f, -3f);
            RailLine lower = p.Rail(RailLine.End.Broken, false, 106f, -5f, 113f, -7.5f, 120f, -7.5f); // tuzak kol
            p.Switch(rail3, 99f, -5f, upper, lower, false, 101f, -1.3f, roof);
            p.Yarasa(90f, roof, 4f);
            p.CrystalLine(84f, 0f, 3, 1.2f);

            p.CaveFloor(128f, 145f, -3f);
            p.Checkpoint(136f, -3f);

            // Maden fenerleri: istasyonlar ve rayların üstü aydınlık, çukurlar karanlık
            p.Fener(1.5f, -1f);
            p.Fener(50f, -4f);
            p.Fener(75.5f, -2f);
            p.Fener(130f, -3f);
            p.Lamp(27f, 2.5f, 2.6f);
            p.Lamp(62f, 1f, 2.6f);
            p.Lamp(99f, 0f, 3f); // makasın kolu görünsün
            p.Lamp(116f, 1f, 2.6f);
            p.InCave = false;
        }

        // Gümüş Rafinerisi (gece, avlu). Fikir: fenerli bekçi. Görürse yakalar; fıçının arkasında kıpırdamayan görünmez,
        // arkasından dille bayıltılır.
        //   D1 tanıtım: tek devriye, iki saklanak
        //   D2 sıkıştırma: devriye ve dönüp duran nöbetçi; arkadan bayıltma
        //   D3 iki devriye çaprazlama
        //   D4 bükülme: kasanın önündeki nöbetçi hiç dönmez. Ark lambasının huzmesini aynayla yüzüne çevir, gözü
        //      kamaşınca bayılt; yere yatınca huzme kasanın merceğine ulaşır, kasa açılır.
        static void Gumus_Rafineri(LevelPainter p)
        {
            const float g = -3.5f;
            p.Ground(0f, 134f, g);
            p.PlaceSign(3f, g, "Gümüş\nRafinerisi");
            p.Checkpoint(5.5f, g);
            p.Sign(8.5f, g, "Fenerin ışığına yakalanma!\nFıçının arkasında kıpırdama, bekle.");

            // D1
            p.Hide(13.5f, g);
            p.Guard(26f, g, 16f, 26f, -1);
            p.Hide(22f, g);
            p.Lamp(20f, g + 3.5f, 2.2f);
            p.Crystal(22f, g + 2f);

            // D2
            p.Sign(33.8f, g, "Bekçiyi arkasından dille bayılt.\nÖnünden saldırırsan yakalanırsın!");
            p.Checkpoint(35.2f, g);
            p.Guard(43f, g, 43f, 56f, 1);
            p.Hide(48.5f, g);
            p.Hide(60.5f, g);
            p.Guard(66f, g, 66f, 66f, -1, sentry: true, lookTime: 2.5f);
            p.Lamp(52f, g + 3.5f, 2.2f);
            p.Crystal(60.5f, g + 2.2f);

            // D3
            p.Checkpoint(74.5f, g);
            p.Hide(79f, g);
            p.Guard(82f, g, 82f, 100f, 1);
            p.Guard(98f, g, 84f, 98f, -1);
            p.Hide(91f, g);
            p.Hide(104f, g);
            p.Lamp(88f, g + 3.5f, 2.2f);
            p.CrystalLine(89.5f, g + 2.2f, 3, 1.5f);

            // D4: kasa. Ark lambası tavandan aşağı yanar; aynayla nöbetçinin yüzüne çevrilir.
            p.Checkpoint(108f, g);
            p.Sign(109.6f, g, "Nöbetçi gözünü kasadan ayırmıyor.\nLambanın ışığı gözünü alır mı?");
            p.Slab(111.2f, 112.2f, g + 1.2f, 1.2f, surface: false); // başta sola giden huzme avluya taşmasın
            p.Sunbeam(114f, g + 7f, Vector2.down, lamp: true);
            p.Mirror(114f, g, new[] { 45f, 135f }, 0);
            p.Guard(124f, g, 124f, 124f, -1, sentry: true, lookTime: 9999f);
            SlidingDoor vault = p.IronDoor(130f, g, 3.4f, 3f);
            p.Lens(128.5f, g, BeamReceiver.Mode.Latch, vault);
            p.RockMass(129.3f, 134f, g + 3.4f, g + 16f); // kasanın gövdesi: üstünden aşılmaz
            p.CrystalLine(131f, g + 1f, 3, 1f);
        }

        // Kaçış (gece). Solucan ve bataklık birlikte: bataklıkta oyalanan solucana yem olur.
        static void Gumus_Kacis(LevelPainter p)
        {
            const float s = -4f;
            p.Checkpoint(2f, s);
            p.Sign(4.5f, s, "Son koşu: kumda solucan var!\nBataklıkta oyalanma.");
            p.Ground(0f, 14f, s);
            p.Quicksand(14f, 19f, s);
            p.Ground(19f, 31f, s);
            p.Quicksand(31f, 36f, s);
            p.Ground(36f, 50f, s);
            p.SandCover(0f, 14f, s);
            p.SandCover(19f, 31f, s);
            p.SandCover(36f, 50f, s);
            foreach (float x in new[] { 9f, 24f, 41f })
            {
                p.Slab(x - 1.2f, x + 1.2f, s + 1.3f, 1.3f, surface: false);
                p.Crystal(x, s + 2.1f);
            }
            p.SandWorm(0f, 50f, s);
            p.Lamp(16.5f, s + 3f, 2.4f);
            p.Lamp(33.5f, s + 3f, 2.4f);

            p.Ground(50f, 62f, -1f);
            p.Goal(57f, -1f);
        }
    }
}
