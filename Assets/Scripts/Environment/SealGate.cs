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
    /// oynar: yarılar köşeden uçup yuvanın iki yanında süzülür, titreyerek birbirine yaklaşır, çarpışıp kaynaşır
    /// (beyaz parlama, kısa donma), tam mühür yuvaya oturur, taş kapı gürleyerek toprağa gömülür.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SealGate : MonoBehaviour
    {
        [SerializeField] SealHalf leftHalf, rightHalf;
        [SerializeField] Sprite filledSprite, wholeSprite;
        [SerializeField] Collider2D blocker;
        [Tooltip("Yuvanın ortası: kapının alt ortasından (birim)")]
        [SerializeField] Vector2 socketOffset = new Vector2(0f, 2f);
        [SerializeField] float pushRange = 2.2f;
        [SerializeField] float sinkTime = 2.6f;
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
            if (Time.time < nextPushAt || Mathf.Abs(p.x - home.x) > pushRange || p.y < home.y - 0.5f || p.y > home.y + 3f)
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
            WorldMessage.Show(transform, 5.2f, have == 0 ? "Yuva boş. Mührün iki yarısı lazım." : "Bir yarı daha lazım.", font, 2.4f);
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
                follow.SetFocus(((Vector2)player.transform.position + socket) / 2f + Vector2.up * 0.3f, 0.5f);
                follow.ZoomTo(baseSize * 0.62f, 0.8f);
            }
            for (float t = 0f; t < 1f && !pc.IsGrounded; t += Time.deltaTime)
                yield return null;
            pc.Frozen = true;
            pc.Face(socket.x >= player.transform.position.x ? 1 : -1);
            yield return Hold(pc, 0.4f, null);

            // 2) Yarılar köşeden çıkar, yay çizip yuvanın iki yanına gelir.
            Vector3 fromL = leftHalf.TakeOut(), fromR = rightHalf.TakeOut();
            OneShotSound.Play(flySound, 0.8f);
            PixelBurst.Spawn(fromL, sparkColor, 6, 2f, 0.3f);
            PixelBurst.Spawn(fromR, sparkColor, 6, 2f, 0.3f);
            const float apart = 1.5f;
            Vector2 restL = socket + new Vector2(-apart, 0.2f), restR = socket + new Vector2(apart, 0.2f);
            yield return Hold(pc, 0.9f, k =>
            {
                float e = k * k * (3f - 2f * k);
                float arc = Mathf.Sin(k * Mathf.PI) * 1.6f;
                leftHalf.Pose(Vector2.Lerp(fromL, restL, e) + Vector2.up * arc, (1f - e) * 540f);
                rightHalf.Pose(Vector2.Lerp(fromR, restR, e) + Vector2.up * arc, -(1f - e) * 540f);
            });
            if (follow != null)
            {
                follow.SetFocus(socket, 0.6f);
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
            Vector2 meetL = socket + new Vector2(-gapL, 0f), meetR = socket + new Vector2(gapR, 0f);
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
                    PixelBurst.Spawn(socket, sparkColor, 2, 1.2f + k * 2f, 0.25f);
                }
            });
            leftHalf.Use();
            rightHalf.Use();
            if (ghost != null)
                Destroy(ghost.gameObject);
            OneShotSound.Play(joinSound, 1f);
            CinematicOverlay.Flash(0.3f);
            HitStop.Request(0.09f);
            CameraShake.AddAt(socket, 0.35f);
            PixelBurst.Spawn(socket, sparkColor, 24, 5f, 0.6f);
            PixelBurst.Spawn(socket, Color.white, 10, 3f, 0.35f);

            // 4) Tam mühür bir an parlar, sonra yuvaya oturur.
            var whole = new GameObject("AkbabaMuhru").AddComponent<SpriteRenderer>();
            whole.sprite = wholeSprite;
            whole.sortingOrder = 31;
            float wholeMid = wholeSprite != null ? wholeSprite.bounds.center.y : 0f;
            yield return Hold(pc, 0.7f, k =>
            {
                float s = 1f + Mathf.Sin(k * Mathf.PI) * 0.35f;
                whole.transform.localScale = Vector3.one * s;
                whole.transform.position = (Vector3)socket + Vector3.down * (wholeMid * s) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.4f);
            });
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

        void Fill()
        {
            if (filledSprite != null)
                sr.sprite = filledSprite;
            PixelBurst.Spawn(Socket, sparkColor, 12, 3f, 0.5f);
        }

        IEnumerator Sink()
        {
            float height = sr.sprite != null ? sr.sprite.bounds.size.y : 4.5f;
            float nextRumble = 0f, nextDust = 0f;
            for (float t = 0f; t < sinkTime; t += Time.deltaTime)
            {
                float k = t / sinkTime;
                float e = k * k * (3f - 2f * k);
                float jitter = Mathf.Round(Mathf.Sin(t * 60f) * 1.5f) / 32f;
                transform.position = home + new Vector3(jitter, -height * e, 0f);
                if (blocker != null && k > 0.6f)
                    blocker.enabled = false;
                if (t >= nextRumble)
                {
                    nextRumble = t + 0.45f;
                    OneShotSound.Play(rumbleSound, 0.6f);
                    CameraShake.AddAt(home, 0.12f);
                }
                if (t >= nextDust)
                {
                    nextDust = t + 0.12f;
                    float half = sr.sprite != null ? sr.sprite.bounds.extents.x : 1.2f;
                    PixelBurst.Spawn(home + new Vector3(UnityEngine.Random.Range(-half, half), 0.1f, 0f), dustColor, 3, 2f, 0.5f);
                }
                yield return null;
            }
            transform.position = home + Vector3.down * height;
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
