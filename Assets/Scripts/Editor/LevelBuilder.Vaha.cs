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
        // Kuru Vaha (Level 1, Kanyon Duvarları ile Akbaba Gölgesi arası). Oyundaki ilk "merkez": bölüm soldan sağa
        // bir zincir değil, ortada bir meydan ve ondan ayrılan iki dal. Sıra serbest.
        //   Meydan       : kurumuş kuyu, çetenin notu. Gila ilk girince kamera turu: mühürlü kapı, yuva, Çakal Reis.
        //   Akbaba Kayası: YUKARI dal, hareket dersi. Mesanın yamacından sarkan kaya çıkıntısı: iskeleden zıpla,
        //                  çıkıntının yüzüne yapış, tırman, çift zıplayıp üst kayaya tutun. Tepede akbaba yuvası ve
        //                  mührün sol yarısı. Dönüş süzülerek.
        //   Kuru Dere    : AŞAĞI dal, dövüş dersi. Meydanın ortasında yarık, üstünde taş köprü (atlanıp geçilir).
        //                  Dere yatağında akrep, yılan (silahını bırakır) ve mührün sağ yarısını ağzında taşıyan
        //                  Çakal Reis. Ölünce yarı fırlar. Dönüş duvara tırmanarak.
        //   Mühürlü kapı : mesanın girişinde, çıkıntının altında. İki yarı birleşince kapı toprağa gömülür.
        // Koordinatlar Akbaba Gölgesi'nin yerel x'inde: meydan negatif tarafta, kapı mesanın ağzında (27).
        // =====================================================================
        const float VahaL = -60f; // Kanyon Duvarları'nın tepesi burada biter

        static void Bolum_KuruVaha(LevelPainter p)
        {
            const float plaza = 3f, creek = -5f;

            // --- Tepeden meydana iniş ---
            p.Ground(VahaL, VahaL + 4f, 10f);
            p.Ground(VahaL + 4f, VahaL + 8f, 6.5f);
            p.CrystalArc(VahaL + 1f, 12.2f, VahaL + 7f, 8f, 3);

            // --- Meydan ---
            p.Ground(VahaL + 8f, -30f, plaza);
            p.Checkpoint(-49f, plaza);
            p.PlaceSign(-45.5f, plaza, "Kuru Vaha");
            p.Bug(-43f, plaza + 1.3f);
            p.Deco("kasaba_kuyu_tas", -39.5f, plaza);
            p.Note(-36.5f, plaza,
                "Çocuklar,\n\nAkbaba Mührü'nü ikiye\nböldüm. Kimse geçemesin.\n\n" +
                "Bir yarısı yamaçtaki\nakbaba yuvasında.\n\nÖbürü Çakal Reis'te,\nderede. Ona bulaşmayın.\n\n- Patron");
            p.Deco("yuz_agac_2", -34f, plaza);
            p.Sign(-31.8f, plaza, "Yarıklardan atla ya da\nderinin dibine in");

            // --- Kuru Dere: yarık ve taş köprü ---
            p.Slab(-27f, -17f, plaza, 1.4f);
            p.CrystalLine(-25f, plaza + 0.8f, 3, 3f);
            p.Ground(-30f, -14f, creek);
            p.Sign(-28.4f, creek, "Kuyruk, dil, silah:\nÇakal Reis'i indir");
            p.Bug(-29.2f, creek + 1.3f);
            p.Scorpion(-25.5f, creek);
            p.Ledge(-24f, -20f, creek + 2.6f, style: "plat_tas");
            p.CrystalLine(-23f, creek + 3.4f, 2, 2f);
            p.Snake(-21f, creek);
            GameObject boss = p.Jackal(-16.5f, creek);
            p.ChiefJackal(boss);
            p.BankProp("inek_kafatasi", -27.6f, creek - 0.05f, -9);
            p.BankProp("at_iskelet", -19f, creek - 0.05f, -9);
            p.WallArrow(-14.3f, creek + 3f, -1); // dönüş: duvara yapış, tırman
            SealHalf right = p.SealHalfAt("muhur_sag", 1, -16.5f, creek, boss.GetComponent<EnemyBase>());

            // --- Akbaba Kayası: mesanın yamacından sarkan, tırmanılan kaya çıkıntısı ---
            p.Ground(-14f, 64f, plaza); // meydanın devamı mesanın birinci katına kadar tek parça
            p.Ledge(3f, 6f, 5.1f, style: "plat_tahta");   // eski iskele: çıkıntının altından yüzüne
            p.Ledge(6.5f, 9.2f, 7.3f, style: "plat_tahta");
            p.Sign(1f, plaza, "Yamaçtaki çıkıntıya yapış,\ntırman: yuva tepede");
            p.RockMass(10f, 27f, 9f, 13f, climbable: true);
            p.Slab(10f, 27f, 14f, 1f, fringe: false);
            p.CrystalLine(9.6f, 10f, 3, 1.3f, vertical: true);
            p.Bug(12f, 15.3f);
            p.Crystal(22f, 15f);              // üst kayanın altındaki kovuk
            p.Crystal(24f, 15f);
            p.RockMass(17f, 27f, 18f, 23f, climbable: true);
            p.Slab(17f, 27f, 24f, 1f, fringe: false);
            p.CrystalLine(16.6f, 18.8f, 3, 1.4f, vertical: true);
            p.Deco("akbaba_yuva", 21.5f, 24f, -9);
            p.Deco("yuz_kurukafa", 25.2f, 24f);
            SealHalf left = p.SealHalfAt("muhur_sol", -1, 21.5f, 24.35f, null);
            p.CrystalArc(16f, 25.5f, 6f, 18f, 5); // dönüş: atla, süzül

            // --- Mühürlü kapı: mesanın girişi ---
            Transform gateStop = p.Marker("TurKapi", 25.7f, plaza + 2.6f);
            Transform nestStop = p.Marker("TurYuva", 21.5f, 25.5f);
            Transform bossStop = p.Marker("TurCakal", -16.5f, creek + 1.5f);
            p.SealGateAt(25.7f, plaza, left, right, -47f,
                new[] { gateStop, nestStop, bossStop },
                new[] { "Akbaba Mührü'nün yuvası... boş.", "Bir yarısı akbaba yuvasında,", "öbürü Çakal Reis'in ağzında!" });
        }

        static void Dekor_KuruVaha(LevelPainter p)
        {
            p.Deco("yuz_kutuk", -47.5f, 3f);
            p.Deco("yuz_kova_direk", -42f, 3f);
            p.Deco("yuz_top_c", -33f, 3f);
            p.BankProp("yalak", -2.5f, 3f - 0.05f, -9);
            p.Deco("yuz_kaya_2", 4.5f, 3f);
            p.Deco("yuz_kaktuslar", -10f, 3f);
            p.Plant("kaktus_19", 16f, 3f);
        }

        internal partial class LevelPainter
        {
            /// <summary>Kamera turunun durağı ve yazının çıktığı yer (görünmez).</summary>
            public Transform Marker(string name, float x, float y)
            {
                var t = new GameObject(Name(name)).transform;
                t.SetParent(actors);
                t.position = new Vector3(x + OriginX, y, 0f);
                return t;
            }

            /// <summary>Çakal Reis: sıradan çakaldan iri ve dayanıklı.</summary>
            public void ChiefJackal(GameObject jackal)
            {
                jackal.name = Name("CakalReis");
                var enemy = jackal.GetComponent<EnemyBase>();
                if (enemy != null)
                {
                    var so = new SerializedObject(enemy);
                    SerializedProperty hp = so.FindProperty("maxHealth");
                    if (hp != null)
                        hp.intValue = Mathf.Max(hp.intValue * 2, 6);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                var sr = jackal.GetComponentInChildren<SpriteRenderer>();
                if (sr != null && sr.transform != jackal.transform)
                    sr.transform.localScale *= 1.2f;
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
                box.size = new Vector2(0.8f, 1f);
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

            /// <summary>Mühürlü taş kapı: alt ortası (x, floor). introX yerel: Gila onu geçince kamera turu oynar.</summary>
            public SealGate SealGateAt(float x, float floor, SealHalf left, SealHalf right, float introX, Transform[] stops, string[] texts)
            {
                Sprite closed = TestSceneBuilder.Prop("akbaba_kapi");
                var go = new GameObject(Name("MuhurluKapi")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(x + OriginX, floor - 1f / 32f, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = closed;
                sr.sortingOrder = 4;

                Vector2 size = closed != null ? (Vector2)closed.bounds.size : new Vector2(2.5f, 4.5f);
                var block = new GameObject("KapiEngeli") { layer = LayerMask.NameToLayer("Default") };
                block.transform.SetParent(go.transform, false);
                var col = block.AddComponent<BoxCollider2D>();
                col.size = new Vector2(size.x - 0.1f, size.y);
                col.offset = new Vector2(0f, size.y / 2f);
                block.AddComponent<NoClimbSurface>();

                var gate = go.AddComponent<SealGate>();
                var so = new SerializedObject(gate);
                so.FindProperty("leftHalf").objectReferenceValue = left;
                so.FindProperty("rightHalf").objectReferenceValue = right;
                so.FindProperty("filledSprite").objectReferenceValue = TestSceneBuilder.Prop("akbaba_kapi_dolu");
                so.FindProperty("wholeSprite").objectReferenceValue = TestSceneBuilder.Prop("muhur_tam");
                so.FindProperty("blocker").objectReferenceValue = col;
                // Yuva görselde alttan 65 piksel yukarıda (tools/pxl/akbaba_muhur.px.js)
                so.FindProperty("socketOffset").vector2Value = new Vector2(0f, 65f / 32f);
                so.FindProperty("introX").floatValue = introX + OriginX;
                SerializedProperty stopList = so.FindProperty("tourStops");
                stopList.arraySize = stops.Length;
                for (int i = 0; i < stops.Length; i++)
                    stopList.GetArrayElementAtIndex(i).objectReferenceValue = stops[i];
                SerializedProperty textList = so.FindProperty("tourTexts");
                textList.arraySize = texts.Length;
                for (int i = 0; i < texts.Length; i++)
                    textList.GetArrayElementAtIndex(i).stringValue = texts[i];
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
        }
    }
}
