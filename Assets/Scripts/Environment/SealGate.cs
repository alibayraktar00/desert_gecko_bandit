using System;
using System.Collections;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;
using UnityEngine.UI;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Kuru Vaha'nın mühürlü taş kapısı (Level 1): Akbaba Gölgesi'ne giden yolu kapatan oyma levha, ortasında boş
    /// mühür yuvası. Akbaba Mührü ikiye kırılmış; yarıları (<see cref="SealHalf"/>) iki ayrı dalda.
    ///
    /// Tanıtım: Gila vahaya ilk girdiğinde (introX'i geçince) kısa bir kamera turu oynar: kapının boş yuvası, sonra
    /// her yarının durduğu yer (tourStops), her durakta bir yazı. Tur bitince köşede madalyonun soluk gölgesi belirir:
    /// toplanan yarılar onun üstüne oturur.
    ///
    /// Gila kapıya dayanınca: yarılar eksikse kaç tane eksik olduğunu söyler. İkisi de alındıysa birleşme sahnesi
    /// oynar: Gila yarıları diliyle sunağın iki yanına yerleştirir, yarılar süzülür, titreyerek birbirine yaklaşır, çarpışıp kaynaşır
    /// (beyaz parlama, kısa donma), tam mühür küçülerek yuvaya oturur. Sonra kapı yuvanın ortasından ikiye ayrılır: yarığından
    /// altın ışık sızar, kapı titrer, mührü taşıyan üst parça yavaşça lentonun içine kalkar, içi boş yarım yuvalı alt
    /// parça yavaşça eşiğin altına iner.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SealGate : MonoBehaviour
    {
        [SerializeField] SealHalf leftHalf, rightHalf;
        [SerializeField] Sprite filledSprite, wholeSprite;
        [Tooltip("Mührün ortasından bölünmüş yarılar (tools/muhur_kapi_bol.py): kapalı ve mühürlü hâli")]
        [SerializeField] Sprite topSprite, bottomSprite, topFilledSprite, bottomFilledSprite;
        [Tooltip("Yuvaya oturan küçük mühür (tools/muhur_yuva_yap.py). Varsa kapının görseli değişmez: mühür yuvada durur, " +
                 "kapı açılırken üst parçayla birlikte kalkar, alt parçada yuvanın boş yarısı kalır.")]
        [SerializeField] Sprite socketSprite;
        [SerializeField] Collider2D blocker;
        [Tooltip("Kapının önündeki sunak (üst ortası): yarılar burada birleşir, tam mühür oradan yuvaya uçar. Boşsa yuvada.")]
        [SerializeField] Transform altar;
        [Tooltip("Yuvanın (deliğin) ortası: kapının alt ortasından (birim)")]
        [SerializeField] Vector2 socketOffset = new Vector2(0f, 2f);
        [SerializeField] float pushRange = 2.2f;
        [Tooltip("Ayrılma süresi: yarılar bu sürede lentoya ve eşiğe çekilir")]
        [SerializeField] float sinkTime = 4.5f;
        [Header("Tanıtım turu")]
        [Tooltip("Gila bu x'i (dünya) geçince tur bir kez oynar")]
        [SerializeField] float introX = float.PositiveInfinity;
        [SerializeField] Transform[] tourStops;
        [SerializeField] string[] tourTexts;
        [SerializeField] float tourZoom = 0.85f;
        [Header("Ses ve yazı")]
        [SerializeField] Font font;
        [SerializeField] AudioClip pushSound, flySound, joinSound, rumbleSound, slamSound;
        [SerializeField] Color sparkColor = new Color32(0xFF, 0xD8, 0x5A, 0xFF);
        [SerializeField] Color dustColor = new Color32(0xC8, 0xAB, 0x80, 0xFF);

        SpriteRenderer sr;
        Vector3 home;
        bool open, busy, toured;
        float nextPushAt;
        PlayerHealth player;
        Image ghost;
        bool filled;
        SpriteRenderer socketSeal;

        public bool IsOpen => open;
        Vector2 Socket => (Vector2)home + socketOffset;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            home = transform.position;
            // Kapı gömülürken toprağın altında kalan kısmı görünmesin: maske kapalı kapının kendi şekli
            var mask = new GameObject("KapiMaskesi").AddComponent<SpriteMask>();
            mask.transform.SetParent(transform.parent, false);
            mask.transform.position = home;
            mask.sprite = sr.sprite;
            // Yalnız kapının sırasını açar: başka maskeli görsellere (tapınak taşı dolgusu) dokunmasın
            mask.isCustomRangeActive = true;
            mask.backSortingOrder = sr.sortingOrder - 1;
            mask.frontSortingOrder = sr.sortingOrder + 1; // yuvadaki mühür kapının bir önünde
            sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        }

        void Update()
        {
            if (open || busy)
                return;
            if (player == null)
                player = FindAnyObjectByType<PlayerHealth>();
            if (player == null || !player.IsAlive)
                return;
            Vector2 p = player.transform.position;
            if (!toured && p.x >= introX)
            {
                toured = true;
                busy = true;
                StartCoroutine(Tour());
                return;
            }
            bool atGate = Mathf.Abs(p.x - home.x) <= pushRange;
            bool atAltar = altar != null && Mathf.Abs(p.x - altar.position.x) <= 1.3f;
            if (Time.time < nextPushAt || !(atGate || atAltar) || p.y < home.y - 0.5f || p.y > home.y + 3f)
                return;
            nextPushAt = Time.time + 1.8f;
            int have = (leftHalf != null && leftHalf.Collected ? 1 : 0) + (rightHalf != null && rightHalf.Collected ? 1 : 0);
            if (have == 2)
            {
                busy = true;
                StartCoroutine(JoinScene());
                return;
            }
            OneShotSound.Play(pushSound, 0.7f);
            PixelBurst.Spawn(Socket, dustColor, 4, 1.5f, 0.35f);
            string text = atAltar ? (have == 0 ? "Sunak boş. Mührün iki yarısı buraya konur." : "Bir yarı daha lazım.")
                : (have == 0 ? "Yuva boş. Mührün iki yarısı lazım." : "Bir yarı daha lazım.");
            WorldMessage.Show(atAltar ? altar : transform, atAltar ? 2.2f : 5.2f, text, font, 2.4f);
        }

        // ---------------------------------------------------------------- tanıtım turu

        IEnumerator Tour()
        {
            var pc = player.GetComponent<PlayerController>();
            var follow = FindAnyObjectByType<CameraFollow>();
            Camera cam = follow != null ? follow.GetComponent<Camera>() : null;
            float baseSize = cam != null ? cam.orthographicSize : 5f;
            if (pc == null || follow == null || tourStops == null || tourStops.Length == 0)
            {
                ShowGhost();
                busy = false;
                yield break;
            }
            pc.MovementLocked = true;
            player.Shield(30f);
            CinematicOverlay.Bars(true, 0.45f);
            follow.ZoomTo(baseSize * tourZoom * 1.15f, 0.9f);
            for (int i = 0; i < tourStops.Length; i++)
            {
                Transform stop = tourStops[i];
                if (stop == null)
                    continue;
                follow.SetFocus(stop.position, 0.7f);
                yield return Hold(pc, i == 0 ? 1.1f : 1.3f, null);
                string text = tourTexts != null && i < tourTexts.Length ? tourTexts[i] : null;
                if (!string.IsNullOrEmpty(text))
                    WorldMessage.Show(stop, 1.2f, text, font, 2.6f);
                PixelBurst.Spawn(stop.position, sparkColor, 6, 2f, 0.4f);
                yield return Hold(pc, 2.4f, null);
            }
            follow.ClearFocus();
            follow.ZoomTo(baseSize, 0.8f);
            yield return Hold(pc, 0.6f, null);
            CinematicOverlay.Bars(false, 0.5f);
            ShowGhost();
            pc.MovementLocked = false;
            player.EndShield();
            busy = false;
        }

        /// <summary>Köşedeki madalyonun soluk gölgesi: yarılar toplandıkça üstüne oturur.</summary>
        void ShowGhost()
        {
            if (ghost != null || wholeSprite == null)
                return;
            GameObject hud = GameObject.Find("HUD");
            if (hud == null)
                return;
            Vector2 at = leftHalf != null ? leftHalf.HudCenter : new Vector2(-30f, -46f);
            ghost = SealHalf.MakeIcon(hud.transform, "MuhurGolgesi", wholeSprite, at);
            ghost.color = new Color(0f, 0f, 0f, 0.35f);
            ghost.transform.SetAsFirstSibling(); // yarıların altında kalsın
        }

        // ---------------------------------------------------------------- birleşme sahnesi

        IEnumerator JoinScene()
        {
            var pc = player.GetComponent<PlayerController>();
            var follow = FindAnyObjectByType<CameraFollow>();
            Camera cam = follow != null ? follow.GetComponent<Camera>() : null;
            float baseSize = cam != null ? cam.orthographicSize : 5f;
            Vector2 socket = Socket;
            Vector2 join = altar != null ? (Vector2)altar.position + Vector2.up * 0.9f : socket;
            if (pc == null)
            {
                leftHalf.Use();
                rightHalf.Use();
                Fill();
                yield return Sink();
                yield break;
            }

            // 1) Kontrol kesilir, şeritler iner, kamera yuvaya yaklaşır.
            pc.MovementLocked = true;
            player.Shield(12f);
            CinematicOverlay.Bars(true, 0.45f);
            if (follow != null)
            {
                follow.SetFocus(((Vector2)player.transform.position + join) / 2f + Vector2.up * 0.3f, 0.5f);
                follow.ZoomTo(baseSize * 0.62f, 0.8f);
            }
            for (float t = 0f; t < 1f && !pc.IsGrounded; t += Time.deltaTime)
                yield return null;
            pc.Frozen = true;
            pc.Face(join.x >= player.transform.position.x ? 1 : -1);
            yield return Hold(pc, 0.4f, null);

            // 2) Gila yarıları dille yerleştirir: her yarı ağzında belirir, dil uzayıp onu sunağın yanına taşır,
            //    dil geri çekilir. Önce sol, sonra sağ yarı.
            const float apart = 1.5f;
            Vector2 restL = join + new Vector2(-apart, 0.2f), restR = join + new Vector2(apart, 0.2f);
            var tongue = player.GetComponent<TongueAttack>();
            leftHalf.TakeOut();
            rightHalf.TakeOut();
            leftHalf.Pose(new Vector2(-9999f, -9999f), 0f); // sırası gelene kadar görünmesin
            rightHalf.Pose(new Vector2(-9999f, -9999f), 0f);
            yield return PlaceWithTongue(pc, tongue, leftHalf, restL, 1f);
            yield return PlaceWithTongue(pc, tongue, rightHalf, restR, -1f);
            if (follow != null)
            {
                follow.SetFocus(join, 0.6f);
                follow.ZoomTo(baseSize * 0.5f, 1.2f);
            }
            WorldMessage.Show(player.transform, 2.4f, "Akbaba Mührü...", font, 1.6f);
            yield return Hold(pc, 0.8f, k =>
            {
                float bob = Mathf.Sin(k * Mathf.PI * 3f) * 0.08f;
                leftHalf.Pose(restL + Vector2.up * bob, 0f);
                rightHalf.Pose(restR - Vector2.up * bob, 0f);
            });

            // 3) Birbirlerini çekerler: titreyerek yaklaşır, son anda çarpışır.
            float gapL = leftHalf.HalfWidth, gapR = rightHalf.HalfWidth;
            Vector2 meetL = join + new Vector2(-gapL, 0f), meetR = join + new Vector2(gapR, 0f);
            float nextSpark = 0f;
            yield return Hold(pc, 1.1f, k =>
            {
                float e = k * k * k;
                float shake = Mathf.Round(Mathf.Sin(k * 90f) * (1f + k * 2f)) / 32f;
                leftHalf.Pose(Vector2.Lerp(restL, meetL, e) + new Vector2(0f, shake), Mathf.Sin(k * 40f) * 6f * k);
                rightHalf.Pose(Vector2.Lerp(restR, meetR, e) - new Vector2(0f, shake), -Mathf.Sin(k * 40f) * 6f * k);
                if (k >= nextSpark)
                {
                    nextSpark = k + 0.12f;
                    PixelBurst.Spawn(join, sparkColor, 2, 1.2f + k * 2f, 0.25f);
                }
            });
            leftHalf.Use();
            rightHalf.Use();
            if (ghost != null)
                Destroy(ghost.gameObject);
            OneShotSound.Play(joinSound, 1f);
            CinematicOverlay.Flash(0.3f);
            HitStop.Request(0.09f);
            CameraShake.AddAt(join, 0.35f);
            PixelBurst.Spawn(join, sparkColor, 24, 5f, 0.6f);
            PixelBurst.Spawn(join, Color.white, 10, 3f, 0.35f);

            // 4) Tam mühür bir an parlar, sonra yuvaya oturur.
            var whole = new GameObject("AkbabaMuhru").AddComponent<SpriteRenderer>();
            whole.sprite = wholeSprite;
            whole.sortingOrder = 31;
            float wholeMid = wholeSprite != null ? wholeSprite.bounds.center.y : 0f;
            // Yuvaya inerken yuvanın boyuna küçülür (yerine aynı boydaki socketSprite geçer: sıçrama olmasın)
            float landScale = socketSprite != null && wholeSprite != null ? socketSprite.bounds.size.x / wholeSprite.bounds.size.x : 1f;
            yield return Hold(pc, 0.7f, k =>
            {
                float s = 1f + Mathf.Sin(k * Mathf.PI) * 0.35f;
                whole.transform.localScale = Vector3.one * s;
                whole.transform.position = (Vector3)join + Vector3.down * (wholeMid * s) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.4f);
            });
            if (altar != null)
            {
                // Sunaktan kalkar, kıvılcım saçarak yay çizip kapının yuvasına uçar; kamera peşinden
                if (follow != null)
                    follow.SetFocus((join + socket) / 2f + Vector2.up * 0.5f, 0.6f);
                OneShotSound.Play(flySound, 0.9f);
                float nextTrail = 0f;
                yield return Hold(pc, 1.1f, k =>
                {
                    float e = k * k * (3f - 2f * k);
                    Vector2 at = Vector2.Lerp(join, socket, e) + Vector2.up * (Mathf.Sin(k * Mathf.PI) * 1.4f);
                    float s = Mathf.Lerp(1f, landScale, e);
                    whole.transform.localScale = Vector3.one * s;
                    whole.transform.position = (Vector3)at + Vector3.down * (wholeMid * s);
                    whole.transform.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(k * Mathf.PI * 2f) * 12f);
                    if (k >= nextTrail)
                    {
                        nextTrail = k + 0.08f;
                        PixelBurst.Spawn(at, sparkColor, 2, 0.8f, 0.4f);
                    }
                });
                if (follow != null)
                    follow.SetFocus(socket, 0.5f);
            }
            Destroy(whole.gameObject);
            Fill();
            OneShotSound.Play(slamSound, 0.8f);
            CameraShake.AddAt(socket, 0.25f);
            WorldMessage.Show(player.transform, 2.4f, "Tık!", font, 0.9f);
            yield return Hold(pc, 0.6f, null);

            // 5) Kapı gürleyerek toprağa gömülür; kamera kapıyı izler.
            if (follow != null)
            {
                follow.SetFocus((Vector2)home + Vector2.up * 2.4f, 0.7f);
                follow.ZoomTo(baseSize * 0.85f, 0.9f);
            }
            yield return Sink();
            yield return Hold(pc, 0.5f, null);

            // 6) Kamera oyuncuya döner, kontrol geri gelir.
            if (follow != null)
            {
                follow.ClearFocus();
                follow.ZoomTo(baseSize, 0.8f);
            }
            CinematicOverlay.Bars(false, 0.5f);
            pc.Frozen = false;
            pc.MovementLocked = false;
        }

        /// <summary>Yarı Gila'nın ağzında belirir; dil onu ucunda taşıyarak rest noktasına uzanır, sonra geri çekilir.</summary>
        IEnumerator PlaceWithTongue(PlayerController pc, TongueAttack tongue, SealHalf half, Vector2 rest, float spin)
        {
            Vector2 Mouth() => tongue != null ? tongue.Mouth : (Vector2)player.transform.position + Vector2.up * 0.6f;
            Vector2 start = Mouth();
            half.Pose(start, 0f);
            OneShotSound.Play(flySound, 0.7f);
            PixelBurst.Spawn(start, sparkColor, 6, 1.6f, 0.3f);
            // Dil fırlar: yarı ucunda, hafif yay çizerek
            yield return Hold(pc, 0.45f, k =>
            {
                float e = 1f - (1f - k) * (1f - k);
                Vector2 tip = Vector2.Lerp(Mouth(), rest, e) + Vector2.up * (Mathf.Sin(k * Mathf.PI) * 0.35f);
                tongue?.ExtendTo(tip);
                half.Pose(tip, spin * (1f - e) * 25f);
            });
            PixelBurst.Spawn(rest, sparkColor, 4, 1.2f, 0.25f);
            OneShotSound.Play(pushSound, 0.6f);
            // Dil bırakır ve geri çekilir; yarı yerinde süzülür
            yield return Hold(pc, 0.22f, k =>
            {
                tongue?.ExtendTo(Vector2.Lerp(rest, Mouth(), k * k));
                half.Pose(rest + Vector2.up * (Mathf.Sin(k * Mathf.PI) * 0.06f), 0f);
            });
            tongue?.HideTongue();
            yield return Hold(pc, 0.15f, null);
        }

        void Fill()
        {
            filled = true;
            if (socketSprite != null)
            {
                // Akbaba Mührü yuvada durur (kapının kendi görseli değişmez)
                socketSeal = new GameObject("YuvadakiMuhur").AddComponent<SpriteRenderer>();
                socketSeal.transform.SetParent(transform.parent, false);
                socketSeal.sprite = socketSprite;
                socketSeal.transform.position = (Vector3)Socket - new Vector3(0f, socketSprite.bounds.center.y, 0f);
                socketSeal.sortingOrder = sr.sortingOrder + 1;
                socketSeal.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            }
            else if (filledSprite != null)
                sr.sprite = filledSprite;
            PixelBurst.Spawn(Socket, sparkColor, 12, 3f, 0.5f);
        }

        /// <summary>Kapı mührün ortasından ikiye ayrılır: üst yarı yukarı, alt yarı aşağı (maske dışında kalan kaybolur).</summary>
        IEnumerator Sink()
        {
            bool artFilled = filled && socketSeal == null; // mühür yuvadaysa yarılar boş yuvalı çizilir, mühür üst yarıya bağlanır
            Sprite topArt = artFilled && topFilledSprite != null ? topFilledSprite : topSprite;
            Sprite bottomArt = artFilled && bottomFilledSprite != null ? bottomFilledSprite : bottomSprite;
            if (topArt == null || bottomArt == null)
            {
                yield return Slide(sr.transform, Vector3.down * (sr.sprite != null ? sr.sprite.bounds.size.y : 4f), sinkTime, null);
                Finish();
                yield break;
            }
            float split = bottomArt.bounds.size.y, topH = topArt.bounds.size.y;
            SpriteRenderer top = Half("UstYari", topArt, home + Vector3.up * split);
            SpriteRenderer bottom = Half("AltYari", bottomArt, home);
            sr.enabled = false;
            if (socketSeal != null)
                socketSeal.transform.SetParent(top.transform, true); // tam mühür üst parçayla kalkar
            Vector3 seam = home + Vector3.up * split;
            float half = sr.sprite != null ? sr.sprite.bounds.extents.x : 1f;

            // 1) Çatlak: mührün iki yanından yarık açılır, altın ışık sızar, kapı titrer.
            var glow = new GameObject("Yarik").AddComponent<SpriteRenderer>();
            glow.sprite = PixelSprite();
            glow.color = new Color(1f, 0.85f, 0.45f, 0f);
            glow.sortingOrder = sr.sortingOrder - 1; // kapı yarılarının arkasında: yalnız aradaki yarıkta görünür
            glow.transform.position = seam;
            OneShotSound.Play(rumbleSound, 0.8f);
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                float k = t / 0.9f;
                float jitter = Mathf.Round(Mathf.Sin(t * 70f) * (1f + k)) / 32f;
                top.transform.position = seam + new Vector3(jitter, k * 2f / 32f, 0f);
                bottom.transform.position = home + new Vector3(-jitter, 0f, 0f);
                glow.transform.localScale = new Vector3(half * 2f * k, 2f / 32f + k * 3f / 32f, 1f);
                glow.color = new Color(1f, 0.85f, 0.45f, k);
                if (UnityEngine.Random.value < 0.25f)
                    PixelBurst.Spawn(seam + new Vector3(UnityEngine.Random.Range(-half, half), 0f, 0f), sparkColor, 1, 1.5f, 0.3f);
                if (k > 0.5f)
                    CameraShake.AddAt(home, 0.04f);
                yield return null;
            }
            OneShotSound.Play(slamSound, 0.7f);
            CinematicOverlay.Flash(0.15f);
            CameraShake.AddAt(seam, 0.3f);
            PixelBurst.Spawn(seam, sparkColor, 18, 4f, 0.5f);
            PixelBurst.Spawn(seam, dustColor, 10, 3f, 0.6f);

            // 2) Ayrılma: üst yarı lentoya, alt yarı eşiğin altına; yarıktan ışık açılır, iki uçta toz.
            float nextRumble = 0f, nextDust = 0f;
            for (float t = 0f; t < sinkTime; t += Time.deltaTime)
            {
                float k = t / sinkTime;
                float e = k * k * (3f - 2f * k);
                float jitter = Mathf.Round(Mathf.Sin(t * 55f) * 1.5f * (1f - k)) / 32f;
                top.transform.position = seam + new Vector3(jitter, (topH + 0.1f) * e + 2f / 32f, 0f);
                bottom.transform.position = home + new Vector3(-jitter, -split * e, 0f);
                // Yarıktan sızan ışık ince bir şerit olarak kalır ve söner: arkadaki taş geçit görünür
                glow.transform.position = seam;
                glow.transform.localScale = new Vector3(half * 2f, 4f / 32f, 1f);
                glow.color = new Color(1f, 0.85f, 0.45f, Mathf.Clamp01(1f - k * 3f) * 0.9f);
                if (blocker != null && k > 0.55f)
                    blocker.enabled = false;
                if (t >= nextRumble)
                {
                    nextRumble = t + 0.4f;
                    OneShotSound.Play(rumbleSound, 0.6f);
                    CameraShake.AddAt(home, 0.12f);
                }
                if (t >= nextDust)
                {
                    nextDust = t + 0.1f;
                    float x = UnityEngine.Random.Range(-half, half);
                    PixelBurst.Spawn(home + new Vector3(x, 0.1f, 0f), dustColor, 2, 2f, 0.5f);
                    PixelBurst.Spawn(home + new Vector3(x, split + topH, 0f), dustColor, 2, 1.5f, 0.5f);
                }
                yield return null;
            }
            Destroy(glow.gameObject);
            top.enabled = bottom.enabled = false;
            if (socketSeal != null)
                socketSeal.enabled = false;
            Finish();
        }

        void Finish()
        {
            sr.enabled = false;
            if (blocker != null)
                blocker.enabled = false;
            open = true;
            busy = false;
            OneShotSound.Play(slamSound, 1f);
            CameraShake.AddAt(home, 0.3f);
            PixelBurst.Spawn(home + Vector3.up * 0.2f, dustColor, 16, 4f, 0.6f);
            WorldMessage.Show(player != null ? player.transform : transform, 2.6f, "Yol açıldı!", font, 1.6f);
        }

        SpriteRenderer Half(string name, Sprite art, Vector3 at)
        {
            var h = new GameObject(name).AddComponent<SpriteRenderer>();
            h.transform.SetParent(transform.parent, false);
            h.transform.position = at;
            h.sprite = art;
            h.sortingOrder = sr.sortingOrder;
            h.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            return h;
        }

        static IEnumerator Slide(Transform target, Vector3 by, float duration, Action<float> step)
        {
            Vector3 from = target.position;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                target.position = from + by * (k * k * (3f - 2f * k));
                step?.Invoke(k);
                yield return null;
            }
            target.position = from + by;
        }

        static Sprite pixel;

        /// <summary>1x1 beyaz piksel: yarıktan sızan ışık şeridi bununla ölçeklenir.</summary>
        static Sprite PixelSprite()
        {
            if (pixel == null)
            {
                var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                pixel = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            }
            return pixel;
        }

        /// <summary>duration boyunca her kare step(0..1) çağırır; Gila kilitli kalır.</summary>
        static IEnumerator Hold(PlayerController pc, float duration, Action<float> step)
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (pc != null)
                    pc.MovementLocked = true;
                step?.Invoke(Mathf.Clamp01(t / duration));
                yield return null;
            }
            step?.Invoke(1f);
        }
    }
}
