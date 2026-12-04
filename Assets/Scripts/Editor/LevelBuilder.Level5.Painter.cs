using System.Collections.Generic;
using System.Linq;
using DesertGecko.Enemies;
using DesertGecko.Environment;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DesertGecko.EditorTools
{
    public static partial class LevelBuilder
    {
        // Level 5'in yeni mekaniklerini kuran çizim araçları: bataklık ve kayan kum, kum solucanı, ayna ışını,
        // maden arabası ve makas, fenerli bekçi. Görseller şimdilik Level5Art'ın geçici çizimleri.
        internal partial class LevelPainter
        {
            readonly Dictionary<string, Sprite> l5Art = new Dictionary<string, Sprite>();

            Sprite L5(string key, System.Func<Sprite> make)
            {
                if (!l5Art.TryGetValue(key, out Sprite s) || s == null)
                    l5Art[key] = s = make();
                return s;
            }

            static readonly Color SunCore = new Color(1f, 0.97f, 0.78f, 0.95f), SunHaze = new Color(1f, 0.88f, 0.5f, 0.22f);
            static readonly Color LampCore = new Color(0.85f, 0.95f, 1f, 0.95f), LampHaze = new Color(0.6f, 0.8f, 1f, 0.22f);

            // --- Kum ---

            /// <summary>Zeminin üstüne kum şeridi: bu yüzey kumdur (solucan burada duyar). Yalnızca görsel.</summary>
            public void SandCover(float xMin, float xMax, float top)
            {
                SpriteRenderer sr = TiledArt(decor, Name("KumSeridi"), L5("kum", Level5Art.SandStrip),
                    new Vector2((xMin + xMax) / 2f + OriginX, top + 0.1f), new Vector2(xMax - xMin, 0.5f), 1);
                if (InCave)
                    sr.color = CaveTint;
            }

            /// <summary>
            /// Bataklık kum: iki zeminin arasındaki boşluk. Üstüne basan batar (<see cref="Quicksand"/>); kum Gila'nın
            /// önünde çizilir, batan kısmı kumun içinde kalır. Altı karanlık çukur.
            /// </summary>
            public void Quicksand(float xMin, float xMax, float top)
            {
                const float depth = 3f;
                float wx0 = xMin + OriginX, wx1 = xMax + OriginX, cx = (wx0 + wx1) / 2f, width = wx1 - wx0;
                var root = new GameObject(Name("Bataklik"));
                root.transform.SetParent(actors);
                root.transform.position = new Vector2(cx, top);

                var floorGo = new GameObject("Taban") { layer = ctx.GroundLayer };
                floorGo.transform.SetParent(root.transform);
                floorGo.transform.position = new Vector2(cx, top);
                var body = floorGo.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                var col = floorGo.AddComponent<BoxCollider2D>();
                col.size = new Vector2(width, 1f);
                col.offset = new Vector2(0f, -0.5f);
                floorGo.AddComponent<NoClimbSurface>();

                TiledArt(root.transform, "Kum", L5("bataklik", Level5Art.QuicksandBody), new Vector2(cx, top - 0.2f), new Vector2(width, depth), 12);
                TiledArt(root.transform, "Yuzey", L5("bataklik_yuzey", Level5Art.QuicksandSurface), new Vector2(cx, top + 0.3f), new Vector2(width, 0.5f), 13);
                Pit(wx0, wx1, top - depth + 0.4f, -35);

                root.AddComponent<Quicksand>().Configure(top, new Vector2(wx0, wx1), body);
                platforms.Add((wx0, wx1, top));
            }

            /// <summary>
            /// Kayan kum yamacı (x0, y0) → (x1, y1). Üstünde durulmaz: yokuş aşağı kayılır, kayarken zıplayan hızını korur.
            /// Altı kum tepesi: yandan girilmez, yüzüne yapışılmaz. Alçak ucun zemini tepenin altından geçmeli.
            /// </summary>
            public void SandSlope(float x0, float y0, float x1, float y1, float speed = 7.5f)
            {
                float wx0 = x0 + OriginX, wx1 = x1 + OriginX;
                float low = Mathf.Min(y0, y1), left = Mathf.Min(wx0, wx1), right = Mathf.Max(wx0, wx1);
                float highX = y0 >= y1 ? wx0 : wx1;
                bool descendingRight = (y0 >= y1) == (wx0 <= wx1);

                var go = new GameObject(Name("KayanKum")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(geometry);
                go.transform.position = new Vector3(left, low - 0.5f, 0f);
                var slope = go.AddComponent<RoofSlope>();
                slope.Configure(new Vector2(wx0, y0), new Vector2(wx1, y1));
                slope.MakeSliding(speed);

                Vector2 o = go.transform.position;
                var poly = go.AddComponent<PolygonCollider2D>();
                poly.points = new[]
                {
                    new Vector2(wx0, y0 - 0.15f) - o, new Vector2(wx1, y1 - 0.15f) - o, new Vector2(highX, low - 0.15f) - o,
                };
                go.AddComponent<NoClimbSurface>();

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Level5Art.Dune(right - left, Mathf.Abs(y0 - y1), descendingRight);
                sr.sortingOrder = 1;
                // Yüksek ucuyla kaydedilir (çatı eğimi gibi): alçak ucu altındaki zeminle aynı, zincirde o zemin devam eder.
                platforms.Add((left, right, Mathf.Max(y0, y1)));
            }

            /// <summary>Kum solucanı: xMin..xMax arasındaki kumda (yüzeyi sandTop) titreşimi dinler.</summary>
            public SandWorm SandWorm(float xMin, float xMax, float sandTop)
            {
                const float reach = 3.2f;
                float wx0 = xMin + OriginX, wx1 = xMax + OriginX;
                var root = new GameObject(Name("KumSolucani"));
                root.transform.SetParent(actors);
                root.transform.position = new Vector2((wx0 + wx1) / 2f, sandTop);

                var bodyGo = new GameObject("Govde").transform;
                bodyGo.SetParent(root.transform, false);
                Sprite head = L5("solucan_bas", Level5Art.WormHead);
                float headBottom = reach - head.bounds.size.y;
                var headSr = new GameObject("Bas").AddComponent<SpriteRenderer>();
                headSr.transform.SetParent(bodyGo, false);
                headSr.transform.localPosition = new Vector3(0f, headBottom, 0f);
                headSr.sprite = head;
                headSr.sortingOrder = -2; // zeminin (0) arkasında: kumun altındaki kısmı görünmez
                var trunk = new GameObject("Halkalar").AddComponent<SpriteRenderer>();
                trunk.transform.SetParent(bodyGo, false);
                trunk.transform.localPosition = new Vector3(0f, headBottom + 0.05f, 0f);
                trunk.sprite = L5("solucan_govde", Level5Art.WormSegment);
                trunk.drawMode = SpriteDrawMode.Tiled;
                trunk.size = new Vector2(1f, 7f);
                trunk.sortingOrder = -3;

                var mound = new GameObject("Kabarti").AddComponent<SpriteRenderer>();
                mound.transform.SetParent(root.transform, false);
                mound.sprite = L5("solucan_kabarti", Level5Art.WormMound);
                mound.sortingOrder = 2;
                mound.enabled = false;

                var worm = root.AddComponent<SandWorm>();
                worm.Configure(new Vector2(wx0, wx1), sandTop);
                TestSceneBuilder.SetField(worm, "body", bodyGo);
                TestSceneBuilder.SetField(worm, "mound", mound);
                TestSceneBuilder.SetField(worm, "rumble", Audio("tren_ray"));
                TestSceneBuilder.SetField(worm, "burst", Audio("kazma"));
                var so = new SerializedObject(worm);
                so.FindProperty("reach").floatValue = reach;
                so.ApplyModifiedPropertiesWithoutUndo();
                return worm;
            }

            // --- Ayna ışını ---

            /// <summary>Tavandaki yarıktan giren ışık: yarığın parıltısı ve huzmenin kaynağı. dir: huzmenin yönü.</summary>
            public LightBeam Sunbeam(float x, float y, Vector2 dir, bool lamp = false)
            {
                float wx = x + OriginX;
                var root = new GameObject(Name(lamp ? "LambaHuzmesi" : "GunesHuzmesi"));
                root.transform.SetParent(actors);
                root.transform.position = new Vector2(wx, y);
                LineRenderer core = BeamLine(root.transform, "Oz", 0.14f, lamp ? LampCore : SunCore, 7);
                LineRenderer haze = BeamLine(root.transform, "Hale", 0.6f, lamp ? LampHaze : SunHaze, 6);

                glowSprite = glowSprite != null ? glowSprite : PlaceholderArt.Glow();
                var spark = new GameObject("Parilti").AddComponent<SpriteRenderer>();
                spark.transform.SetParent(root.transform);
                spark.sprite = glowSprite;
                spark.sharedMaterial = Unlit;
                spark.color = lamp ? new Color(0.7f, 0.9f, 1f, 0.8f) : new Color(1f, 0.95f, 0.6f, 0.8f);
                spark.sortingOrder = 8;
                spark.transform.localScale = Vector3.one * (0.9f / glowSprite.bounds.size.x);
                PointLight(root.transform, new Vector2(wx, y - 0.5f), lamp ? new Color(0.7f, 0.85f, 1f) : new Color(1f, 0.92f, 0.65f), 4f, 1.2f);
                Halo(root.transform, new Vector2(wx, y), lamp ? new Color(0.7f, 0.85f, 1f, 0.5f) : new Color(1f, 0.95f, 0.7f, 0.55f), 1.6f);

                var beam = root.AddComponent<LightBeam>();
                beam.Configure(dir, core, haze, spark.transform);
                return beam;
            }

            static LineRenderer BeamLine(Transform parent, string name, float width, Color color, int order)
            {
                var line = new GameObject(name).AddComponent<LineRenderer>();
                line.transform.SetParent(parent, false);
                line.useWorldSpace = true;
                line.sharedMaterial = Unlit;
                line.startWidth = line.endWidth = width;
                line.startColor = line.endColor = color;
                line.numCapVertices = 0;
                line.numCornerVertices = 2;
                line.sortingOrder = order;
                line.positionCount = 0;
                return line;
            }

            /// <summary>Tavandaki ışık yarığının görüntüsü: kayanın arasındaki aydınlık şerit. Yalnızca görsel.</summary>
            public void SunSlot(float x, float roofY, float width = 1f)
            {
                var sr = new GameObject(Name("IsikYarigi")).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(decor);
                sr.sprite = ctx.Solid;
                sr.sharedMaterial = Unlit;
                sr.color = new Color(1f, 0.93f, 0.7f);
                Vector2 unit = ctx.Solid.bounds.size;
                sr.transform.position = new Vector3(x + OriginX, roofY + 3f, 0f);
                sr.transform.localScale = new Vector3(width / unit.x, 6f / unit.y, 1f);
                sr.sortingOrder = 1; // kayanın (2) arkasında: yalnız yarıkta görünür
            }

            /// <summary>
            /// Gümüş ayna. floorY: ayağın bastığı yer (plakanın merkezi 0.6 üstünde). angles: plakanın sırayla döndüğü
            /// açılar; tek açı verilirse sabit ayna. hangY verilirse ayak yerine tavana zincirle asılı (plaka hangY'de).
            /// </summary>
            public BeamMirror Mirror(float x, float floorY, float[] angles, int start = 0, float hangY = float.NaN, float roofY = float.NaN)
            {
                float wx = x + OriginX;
                bool hanging = !float.IsNaN(hangY);
                float plateY = hanging ? hangY : floorY + 0.62f;
                var root = new GameObject(Name("Ayna")) { layer = LayerMask.NameToLayer("Default") };
                root.transform.SetParent(actors);
                root.transform.position = new Vector2(wx, plateY);
                var box = root.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(1.2f, 1.2f);

                if (hanging)
                {
                    var chain = new GameObject("Zincir").AddComponent<SpriteRenderer>();
                    chain.transform.SetParent(root.transform, false);
                    chain.sprite = ctx.Solid;
                    chain.color = new Color32(0x2C, 0x26, 0x2E, 0xFF);
                    float top = float.IsNaN(roofY) ? plateY + 2f : roofY + 0.2f;
                    Vector2 unit = ctx.Solid.bounds.size;
                    chain.transform.position = new Vector3(wx, (plateY + top) / 2f, 0f);
                    chain.transform.localScale = new Vector3(0.08f / unit.x, (top - plateY) / unit.y, 1f);
                    chain.sortingOrder = 3;
                }
                else
                {
                    var stand = new GameObject("Ayak").AddComponent<SpriteRenderer>();
                    stand.transform.SetParent(root.transform, false);
                    stand.transform.position = new Vector3(wx, floorY, 0f);
                    stand.sprite = L5("ayna_ayak", Level5Art.MirrorStand);
                    stand.sortingOrder = 4;
                }

                var pivot = new GameObject("Plaka").transform;
                pivot.SetParent(root.transform, false);
                var plate = pivot.gameObject.AddComponent<SpriteRenderer>();
                plate.sprite = L5("ayna_plaka", Level5Art.MirrorPlate);
                plate.sortingOrder = 5;

                SpriteRenderer hint = null;
                if (angles.Length > 1)
                {
                    hint = LeverHint(root.transform, 1.1f);
                    hint.enabled = false;
                }
                var mirror = root.AddComponent<BeamMirror>();
                mirror.Configure(angles, start, pivot);
                TestSceneBuilder.SetField(mirror, "turnSound", Audio("tambur_tik"));
                TestSceneBuilder.SetField(mirror, "hint", hint);
                occupied.Add((wx, 0.6f));
                return mirror;
            }

            /// <summary>Demir kapı: floorY'den height boyunca; açılınca lift kadar yukarı (tavanın içine) kayar.</summary>
            public SlidingDoor IronDoor(float x, float floorY, float height, float lift, float closeSpeed = 4f)
            {
                float wx = x + OriginX;
                var go = new GameObject(Name("DemirKapi")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(geometry);
                go.transform.position = new Vector3(wx, floorY, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = L5("demir_kapi", Level5Art.IronDoor);
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(1f, height);
                sr.sortingOrder = 1; // açılınca tavanın kayası (2) önünü örter
                if (InCave)
                    sr.color = CaveTint;
                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(0.9f, height);
                col.offset = new Vector2(0f, height / 2f);
                go.AddComponent<NoClimbSurface>();
                var door = go.AddComponent<SlidingDoor>();
                door.Configure(lift, false);
                var so = new SerializedObject(door);
                so.FindProperty("closeSpeed").floatValue = closeSpeed;
                so.FindProperty("moveSound").objectReferenceValue = Audio("kapi_zincir");
                so.FindProperty("slamSound").objectReferenceValue = Audio("kapi_carpma");
                so.ApplyModifiedPropertiesWithoutUndo();
                return door;
            }

            /// <summary>Işık alıcısı (mercek): ayağın üstünde, merkezi floorY + 0.62 (yerdeki aynanın plakasıyla aynı hiza).</summary>
            public BeamReceiver Lens(float x, float y, BeamReceiver.Mode mode, SlidingDoor door, bool onStand = true)
            {
                float wx = x + OriginX;
                float center = onStand ? y + 0.62f : y;
                var root = new GameObject(Name("Mercek")) { layer = LayerMask.NameToLayer("Default") };
                root.transform.SetParent(actors);
                root.transform.position = new Vector2(wx, center);
                var box = root.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(0.7f, 0.7f);
                if (onStand)
                {
                    var stand = new GameObject("Ayak").AddComponent<SpriteRenderer>();
                    stand.transform.SetParent(root.transform, false);
                    stand.transform.position = new Vector3(wx, y, 0f);
                    stand.sprite = L5("ayna_ayak", Level5Art.MirrorStand);
                    stand.sortingOrder = 4;
                }
                var lens = new GameObject("Cam").AddComponent<SpriteRenderer>();
                lens.transform.SetParent(root.transform, false);
                lens.sprite = L5("mercek", Level5Art.Lens);
                lens.sharedMaterial = Unlit;
                lens.sortingOrder = 5;
                Light2D light = PointLight(root.transform, new Vector2(wx, center), new Color(1f, 0.9f, 0.55f), 2.8f, 0.1f);
                var receiver = root.AddComponent<BeamReceiver>();
                receiver.Configure(mode, door, lens, light, null);
                TestSceneBuilder.SetField(receiver, "doneSound", Audio("kapi_kalkma"));
                occupied.Add((wx, 0.4f));
                return receiver;
            }

            /// <summary>Kuru dikenli barikat: tüneli floorY'den roofY'ye kapatır, güneşte tutuşup yanar.</summary>
            public void BurnBarricade(float x, float floorY, float roofY)
            {
                float wx = x + OriginX, height = roofY - floorY;
                var go = new GameObject(Name("Barikat")) { layer = LayerMask.NameToLayer("Default") };
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(wx, floorY, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = L5("barikat", Level5Art.Barricade);
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(1.75f, height + 0.3f);
                sr.sortingOrder = 1;
                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(1.5f, height);
                col.offset = new Vector2(0f, height / 2f);
                go.AddComponent<NoClimbSurface>();
                Light2D light = PointLight(go.transform, new Vector2(wx, floorY + 1f), new Color(1f, 0.55f, 0.25f), 3f, 0.1f, 0.2f);
                var receiver = go.AddComponent<BeamReceiver>();
                receiver.Configure(BeamReceiver.Mode.Burn, null, sr, light, new GameObject[0]);
                var so = new SerializedObject(receiver);
                so.FindProperty("idleColor").colorValue = InCave ? CaveTint : Color.white;
                so.FindProperty("litColor").colorValue = new Color(1f, 0.55f, 0.3f);
                so.FindProperty("doneSound").objectReferenceValue = Audio("patlama");
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // --- Maden arabası ---

            /// <summary>Ray hattı: x, y çiftleri (yerel x). Raylar iskele direkleriyle taşınır; Validate için platform sayılır.</summary>
            public RailLine Rail(RailLine.End end, params float[] xy) => Rail(end, true, xy);

            /// <param name="register">false: tuzak kol (kırık ray, yanlış makas yolu); Validate'in yol zincirine girmez.</param>
            public RailLine Rail(RailLine.End end, bool register, params float[] xy)
            {
                var points = new Vector2[xy.Length / 2];
                for (int i = 0; i < points.Length; i++)
                    points[i] = new Vector2(xy[i * 2] + OriginX, xy[i * 2 + 1]);
                var go = new GameObject(Name("Ray"));
                go.transform.SetParent(geometry);
                go.transform.position = points[0];
                var line = go.AddComponent<RailLine>();
                line.Configure(points, end);

                Sprite rail = L5("ray", Level5Art.Rail), post = L5("iskele_direk", Level5Art.TrestlePost);
                for (int i = 1; i < points.Length; i++)
                {
                    Vector2 a = points[i - 1], b = points[i];
                    var sr = new GameObject("Parca").AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(go.transform);
                    sr.sprite = rail;
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.size = new Vector2(Vector2.Distance(a, b) + 0.1f, rail.bounds.size.y);
                    float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                    sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                    // Rayın üstü çizgide: görselin merkezi çizginin biraz altında
                    Vector2 normal = new Vector2(-(b - a).normalized.y, (b - a).normalized.x);
                    sr.transform.position = (Vector3)((a + b) / 2f - normal * (rail.bounds.size.y / 2f - 0.03f));
                    sr.sortingOrder = 3;
                    if (InCave)
                        sr.color = CaveTint;
                }
                // İskele direkleri: rayın altından aşağı (zemin olan yerde zeminin arkasında kalır)
                float length = line.Length;
                for (float d = 0.6f; d < length - 0.3f; d += 3.2f)
                {
                    Vector2 at = line.PointAt(d, out _);
                    var p = new GameObject("Direk").AddComponent<SpriteRenderer>();
                    p.transform.SetParent(go.transform);
                    p.transform.position = new Vector3(at.x, at.y - 0.25f, 0f);
                    p.sprite = post;
                    p.drawMode = SpriteDrawMode.Tiled;
                    p.size = new Vector2(post.bounds.size.x, at.y - 0.25f - GroundBottom);
                    p.sortingOrder = -4;
                    if (InCave)
                        p.color = CaveTint;
                }
                if (end == RailLine.End.Buffer)
                    Deco("yuz_kutuk", points[points.Length - 1].x + 0.9f - OriginX, points[points.Length - 1].y, 2); // tampon

                if (register)
                {
                    float lowY = points.Min(q => q.y), x0 = points.Min(q => q.x), x1 = points.Max(q => q.x);
                    platforms.Add((x0, x1, lowY + 1f));
                    lifts.Add((x0, x1, lowY + 1f));
                }
                return line;
            }

            /// <summary>Rayın ucunu başka bir raya bağlar.</summary>
            public static void LinkRail(RailLine from, RailLine to)
            {
                var so = new SerializedObject(from);
                so.FindProperty("end").enumValueIndex = (int)RailLine.End.Next;
                so.FindProperty("next").objectReferenceValue = to;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            /// <summary>Rayın başında bekleyen maden arabası.</summary>
            public MineCart Cart(RailLine line)
            {
                Sprite art = TestSceneBuilder.Prop("mgr_vagon");
                float deck = art != null ? art.bounds.size.y * 0.78f : 1.2f;
                var go = new GameObject(Name("MadenArabasi"));
                go.transform.SetParent(actors);
                go.transform.position = line[0];
                go.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;

                var visual = new GameObject("Gorsel").transform;
                visual.SetParent(go.transform, false);
                var sr = visual.gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = art;
                sr.sortingOrder = 6;
                if (InCave)
                    sr.color = CaveTint;

                var top = new GameObject("Ust") { layer = ctx.GroundLayer };
                top.transform.SetParent(go.transform, false);
                top.transform.localPosition = new Vector3(0f, deck, 0f);
                AddOneWayCollider(top, 1.5f, 0.3f, new Vector2(0f, -0.15f));

                var cart = go.AddComponent<MineCart>();
                cart.Configure(line, deck, visual);
                var so = new SerializedObject(cart);
                so.FindProperty("rollLoop").objectReferenceValue = Audio("tren_ray");
                so.FindProperty("crashSound").objectReferenceValue = Audio("tren_kaza");
                so.FindProperty("bumpSound").objectReferenceValue = Audio("tambur_tik");
                so.ApplyModifiedPropertiesWithoutUndo();
                return cart;
            }

            /// <summary>
            /// Makas: from rayının ucunda upper ya da lower'a geçirir. Kol x'te rayın yanında (dil), hedef levhası
            /// (plateX, plateY) noktasında tavandan sarkar (kurşun).
            /// </summary>
            public RailSwitch Switch(RailLine from, float x, float railY, RailLine upper, RailLine lower, bool startUpper, float plateX, float plateY, float roofY)
            {
                float wx = x + OriginX;
                var root = new GameObject(Name("Makas")) { layer = LayerMask.NameToLayer("Default") };
                root.transform.SetParent(actors);
                root.transform.position = new Vector3(wx, railY, 0f);
                var box = root.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                // Arabadaki Gila'nın dili yatay uzanır (ağzı rayın ~1.9 üstünde): kol o yüksekliğe kadar vurulabilir.
                box.size = new Vector2(1.2f, 2.6f);
                box.offset = new Vector2(0f, 1.3f);

                var lever = new GameObject("Kol").AddComponent<SpriteRenderer>();
                lever.transform.SetParent(root.transform, false);
                lever.sprite = TestSceneBuilder.Prop("salter_yukari");
                lever.sortingOrder = 4;
                var arrow = new GameObject("Ok").AddComponent<SpriteRenderer>();
                arrow.transform.SetParent(root.transform, false);
                arrow.transform.localPosition = new Vector3(0.1f, 1.35f, 0f);
                arrow.sprite = L5("makas_ok", Level5Art.SwitchArrow);
                arrow.sharedMaterial = Unlit;
                arrow.sortingOrder = 5;

                // Hedef levhası: katı (kurşun ancak katı çarpıştırıcıya değer), tavandan zincirle sarkar.
                var plate = new GameObject("Hedef") { layer = LayerMask.NameToLayer("Default") };
                plate.transform.SetParent(root.transform);
                plate.transform.position = new Vector3(plateX + OriginX, plateY, 0f);
                plate.AddComponent<BoxCollider2D>().size = new Vector2(0.5f, 0.5f);
                var plateSr = plate.AddComponent<SpriteRenderer>();
                plateSr.sprite = L5("makas_hedef", Level5Art.TargetPlate);
                plateSr.sortingOrder = 5;
                var chain = new GameObject("Zincir").AddComponent<SpriteRenderer>();
                chain.transform.SetParent(plate.transform);
                chain.sprite = ctx.Solid;
                chain.color = new Color32(0x2C, 0x26, 0x2E, 0xFF);
                Vector2 unit = ctx.Solid.bounds.size;
                chain.transform.position = new Vector3(plateX + OriginX, (plateY + roofY) / 2f, 0f);
                chain.transform.localScale = new Vector3(0.07f / unit.x, (roofY - plateY) / unit.y, 1f);
                chain.sortingOrder = 4;

                SpriteRenderer hint = LeverHint(root.transform, 2.2f);
                hint.enabled = true;

                var rs = root.AddComponent<RailSwitch>();
                rs.Configure(upper, lower, startUpper, lever, TestSceneBuilder.Prop("salter_yukari"), TestSceneBuilder.Prop("salter_asagi"), arrow.transform);
                TestSceneBuilder.SetField(rs, "clack", Audio("horoz_kurma"));
                var so = new SerializedObject(from);
                so.FindProperty("end").enumValueIndex = (int)RailLine.End.Switch;
                so.FindProperty("railSwitch").objectReferenceValue = rs;
                so.ApplyModifiedPropertiesWithoutUndo();
                return rs;
            }

            // --- Fener devriyesi ---

            /// <summary>
            /// Fenerli bekçi: (x, groundTop)'ta başlar, patrolL..patrolR arasında gezer (sentry: yerinde durup döner).
            /// Görseli şerifin kareleri; önünde fenerin ışık konisi.
            /// </summary>
            public LanternGuard Guard(float x, float groundTop, float patrolL, float patrolR, int facing, bool sentry = false, float lookTime = 1.6f, float viewRange = 6.5f)
            {
                const float viewHalfAngle = 24f, eyeY = 1.15f;
                float wx = x + OriginX;
                var f = new Sprite[36];
                for (int i = 0; i < f.Length; i++)
                    f[i] = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteImportRules.EnemiesFolder}serif/serif_{i}.png");

                var root = new GameObject(Name("Bekci")) { layer = LayerMask.NameToLayer("Default") };
                root.transform.SetParent(actors);
                root.transform.position = new Vector3(wx, groundTop, 0f);
                var box = root.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(0.8f, 1.4f);
                box.offset = new Vector2(0f, 0.7f);

                var art = new GameObject("Gorsel").AddComponent<SpriteRenderer>();
                art.transform.SetParent(root.transform, false);
                art.sprite = f[0];
                art.sortingOrder = 8;
                art.color = new Color(0.85f, 0.85f, 1f);

                // Koni: kök yönle aynalanır, görsel çocukta ölçeklenir (menzil ve açı).
                var cone = new GameObject("Koni").transform;
                cone.SetParent(root.transform, false);
                cone.localPosition = new Vector3(0f, eyeY, 0f);
                var light = new GameObject("Isik").AddComponent<SpriteRenderer>();
                light.transform.SetParent(cone, false);
                light.transform.localPosition = new Vector3(0.3f, 0f, 0f);
                Sprite coneArt = L5("fener_koni", Level5Art.LanternCone);
                float halfHeight = viewRange * Mathf.Tan(viewHalfAngle * Mathf.Deg2Rad);
                light.transform.localScale = new Vector3(viewRange / coneArt.bounds.size.x, halfHeight * 2f / coneArt.bounds.size.y, 1f);
                light.sprite = coneArt;
                light.sharedMaterial = Unlit;
                light.color = new Color(1f, 0.88f, 0.5f, 0.3f);
                light.sortingOrder = 9;

                Light2D lantern = PointLight(root.transform, new Vector2(wx + 0.45f * facing, groundTop + 0.9f), new Color(1f, 0.75f, 0.4f), 4.5f, 1.1f, 0.1f);
                var lamp = new GameObject("Fener").AddComponent<SpriteRenderer>();
                lamp.transform.SetParent(lantern.transform, false);
                lamp.sprite = TestSceneBuilder.Prop("gece_kanca_fener");
                lamp.transform.localPosition = new Vector3(0f, -0.4f, 0f);
                lamp.sharedMaterial = Unlit;
                lamp.sortingOrder = 9;

                var alert = new GameObject("Uyari").AddComponent<SpriteRenderer>();
                alert.transform.SetParent(root.transform, false);
                alert.transform.localPosition = new Vector3(0f, 1.9f, 0f);
                alert.sharedMaterial = Unlit;
                alert.sortingOrder = 20;
                alert.enabled = false;

                var guard = root.AddComponent<LanternGuard>();
                guard.Configure(patrolL + OriginX, patrolR + OriginX, sentry, facing);
                var so = new SerializedObject(guard);
                so.FindProperty("lookTime").floatValue = lookTime;
                so.FindProperty("viewRange").floatValue = viewRange;
                so.FindProperty("viewHalfAngle").floatValue = viewHalfAngle;
                so.FindProperty("eye").vector2Value = new Vector2(0.3f, eyeY);
                so.FindProperty("art").objectReferenceValue = art;
                so.FindProperty("idleFrame").objectReferenceValue = f[0];
                so.FindProperty("aimFrame").objectReferenceValue = f[8];
                so.FindProperty("fireFrame").objectReferenceValue = f[9];
                SetSprites(so.FindProperty("walkFrames"), new[] { f[1], f[2], f[3], f[4], f[5] });
                SetSprites(so.FindProperty("downFrames"), new[] { f[32], f[33], f[34], f[35] });
                so.FindProperty("spriteFacesLeft").boolValue = false;
                so.FindProperty("cone").objectReferenceValue = cone;
                so.FindProperty("lantern").objectReferenceValue = lantern;
                so.FindProperty("alert").objectReferenceValue = alert;
                so.FindProperty("questionSprite").objectReferenceValue = L5("soru", Level5Art.Question);
                so.FindProperty("exclaimSprite").objectReferenceValue = L5("unlem", Level5Art.Exclaim);
                so.FindProperty("starsSprite").objectReferenceValue = L5("yildiz", Level5Art.Stars);
                so.FindProperty("shoutSound").objectReferenceValue = Audio("silah_al");
                so.FindProperty("shotSound").objectReferenceValue = Audio("silah");
                so.FindProperty("thudSound").objectReferenceValue = Audio("bocek_slap");
                so.ApplyModifiedPropertiesWithoutUndo();
                return guard;
            }

            /// <summary>Saklanma yeri: Gila'nın önünde çizilen fıçı ya da sandık; içinde kıpırtısız duran görünmez.</summary>
            public void Hide(float x, float groundTop, string sprite = "kasaba_ficilar")
            {
                float wx = x + OriginX;
                Sprite s = TestSceneBuilder.Prop(sprite);
                var go = new GameObject(Name("Saklanak"));
                go.transform.SetParent(actors);
                go.transform.position = new Vector3(wx, groundTop, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = s;
                sr.sortingOrder = 11; // Gila'nın (10) önünde: arkasına saklanır
                float width = s != null ? s.bounds.size.x : 1.2f;
                var zone = go.AddComponent<BoxCollider2D>();
                zone.isTrigger = true;
                zone.size = new Vector2(width * 0.75f, 1.2f);
                zone.offset = new Vector2(0f, 0.6f);
                go.AddComponent<HidingSpot>();
                occupied.Add((wx, width / 2f));
            }
        }
    }
}
