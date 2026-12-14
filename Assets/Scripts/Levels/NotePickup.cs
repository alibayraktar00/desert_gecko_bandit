using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Enemies;
using DesertGecko.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DesertGecko.Levels
{
    /// <summary>
    /// Yerde duran buruşuk not. Sandık gibi dille (J) açılır: oyun durur, not ekranın ortasında üst kenarından
    /// sarkıp yukarıdan aşağı açılır (rulo gibi), yazı harf harf yazılır. Bir tuş yazıyı tamamlar, bir daha basınca kâğıt katlanıp
    /// kapanır. Savaşta açılmaz: yakındaki düşmanlar (çok yukarıdakiler hariç, ör. raftaki yılan) ölmeden ipucu
    /// görünmez, dil değince kâğıt yalnızca kıpırdar. Bilmece notları için (ör. saklı şalterin yeri).
    /// Okuma ekranı ilk açılışta kodda kurulur: karartma, kâğıt, yazı ve alt satırda kapatma ipucu.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class NotePickup : MonoBehaviour, IDamageable
    {
        [SerializeField, TextArea(4, 12)] string text;
        [SerializeField] Sprite paper;
        [SerializeField] Font font;
        [SerializeField] AudioClip openSound;
        [SerializeField] Color ink = new Color32(0x3B, 0x24, 0x14, 0xFF);
        [Tooltip("Yerdeki notun hafif parıltısı")]
        [SerializeField] SpriteRenderer glint;
        [Tooltip("Gila yaklaşınca beliren J + dil ipucu")]
        [SerializeField] SpriteRenderer hint;
        [SerializeField] float hintRange = 2.5f;

        [Header("Savaş")]
        [Tooltip("Bu yarıçaptaki canlı düşmanlar notun açılmasını engeller")]
        [SerializeField] float combatRadius = 11f;
        [Tooltip("Nottan bu kadar yukarıdaki düşmanlar sayılmaz (raftaki yılan)")]
        [SerializeField] float ignoreAbove = 3f;
        [Tooltip("Nottan bu kadar aşağıdaki düşmanlar sayılmaz (alt kattaki koridor, kapağın altı)")]
        [SerializeField] float ignoreBelow = 2.5f;

        [Header("Açılış (sn, gerçek zaman)")]
        [SerializeField] float dimTime = 0.2f;
        [Tooltip("Kâğıdın yukarıdan aşağı açılması")]
        [SerializeField] float unrollTime = 0.42f;
        [SerializeField] float closeTime = 0.2f;
        [SerializeField] float charsPerSecond = 45f;

        enum State { Closed, Opening, Typing, Open, Closing }

        State state = State.Closed;
        float stateTime, typed, hintAlpha, nudgeUntil;
        Vector3 hintHome, home;
        PlayerHealth player;

        GameObject overlay;
        Image dim;
        RectTransform sheet;
        Text body, footer;

        public bool IsAlive => true; // her zaman yeniden okunur

        /// <summary>Not en az bir kez okunup kapatıldı (bilmecenin sonraki adımı buna bağlanabilir: gizli kapak).</summary>
        public bool HasBeenRead { get; private set; }
        public event System.Action Read;

        void Awake()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
            home = transform.position;
            if (hint != null)
            {
                hintHome = hint.transform.localPosition;
                SetHint(0f);
            }
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (info.Kind != DamageKind.Tongue || state != State.Closed)
                return false;
            if (!Safe())
            {
                nudgeUntil = Time.time + 0.3f; // savaş var: kâğıt yalnızca kıpırdar
                return false;
            }
            Open();
            return true;
        }

        /// <summary>Yakında (ve aynı katta) canlı düşman yoksa açılabilir.</summary>
        bool Safe()
        {
            foreach (EnemyBase e in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                if (!e.IsAlive)
                    continue;
                Vector2 d = e.transform.position - home;
                if (d.y > ignoreAbove || d.y < -ignoreBelow)
                    continue; // başka katta: notu okumaya engel değil
                if (d.magnitude <= combatRadius)
                    return false;
            }
            return true;
        }

        void Open()
        {
            if (overlay == null)
                BuildOverlay();
            overlay.SetActive(true);
            body.text = "";
            typed = 0f;
            footer.color = new Color(footer.color.r, footer.color.g, footer.color.b, 0f);
            SetState(State.Opening);
            Time.timeScale = 0f;
            OneShotSound.Play(openSound, 0.7f);
        }

        void SetState(State next)
        {
            state = next;
            stateTime = 0f;
        }

        void Update()
        {
            UpdateWorld();
            if (state == State.Closed)
                return;
            stateTime += Time.unscaledDeltaTime;
            bool pressed = stateTime > 0.15f && AnyPressed();
            switch (state)
            {
                case State.Opening:
                    float t = stateTime;
                    float roll = Mathf.Clamp01((t - dimTime * 0.5f) / unrollTime);
                    Pose(Mathf.Clamp01(t / dimTime), EaseOutBack(roll));
                    if (roll >= 1f)
                        SetState(State.Typing);
                    break;
                case State.Typing:
                    typed += charsPerSecond * Time.unscaledDeltaTime;
                    if (pressed)
                        typed = text.Length; // tuş yazıyı tamamlar
                    body.text = text.Substring(0, Mathf.Min(text.Length, Mathf.FloorToInt(typed)));
                    if (typed >= text.Length)
                        SetState(State.Open);
                    break;
                case State.Open:
                    SetFooter(Mathf.Clamp01(stateTime / 0.3f));
                    if (pressed)
                        SetState(State.Closing);
                    break;
                case State.Closing:
                    float k = 1f - Mathf.Clamp01(stateTime / closeTime);
                    Pose(k, k); // aşağıdan yukarı sarılarak kapanır
                    SetFooter(k);
                    if (k <= 0f)
                    {
                        overlay.SetActive(false);
                        Time.timeScale = 1f;
                        SetState(State.Closed);
                        if (!HasBeenRead)
                        {
                            HasBeenRead = true;
                            Read?.Invoke();
                        }
                    }
                    break;
            }
        }

        /// <summary>Yerdeki kâğıt: parıltı, ipucu ve savaşta dil değince kıpırdama.</summary>
        void UpdateWorld()
        {
            if (glint != null)
            {
                Color c = glint.color;
                c.a = 0.3f + 0.3f * Mathf.Sin(Time.time * 3f);
                glint.color = c;
            }
            transform.position = Time.time < nudgeUntil
                ? home + new Vector3(Mathf.Round(Mathf.Sin(Time.time * 60f) * 1.5f) / 32f, 0f, 0f)
                : home;
            if (hint == null)
                return;
            if (player == null)
                player = FindAnyObjectByType<PlayerHealth>();
            bool near = state == State.Closed && player != null && player.IsAlive
                && Vector2.Distance(player.transform.position, home) <= hintRange && Safe();
            hintAlpha = Mathf.MoveTowards(hintAlpha, near ? 1f : 0f, Time.deltaTime * 4f);
            SetHint(hintAlpha);
            hint.transform.localPosition = hintHome + Vector3.up * (Mathf.Round(Mathf.Sin(Time.time * 4f) * 1.5f) / 32f);
        }

        void SetHint(float alpha)
        {
            Color c = hint.color;
            c.a = alpha;
            hint.color = c;
            hint.enabled = alpha > 0.01f;
        }

        void Pose(float dimAmount, float roll)
        {
            dim.color = new Color(0f, 0f, 0f, 0.62f * dimAmount);
            // Üst kenarı sabit (pivot üstte): kâğıt aşağı doğru uzayarak açılır, sonunda hafifçe esneyip oturur
            sheet.localScale = new Vector3(1f, Mathf.Max(0.02f, roll), 1f);
            sheet.gameObject.SetActive(dimAmount > 0.01f || roll > 0f);
        }

        void SetFooter(float alpha)
        {
            Color c = footer.color;
            c.a = 0.9f * alpha;
            footer.color = c;
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.4f, c3 = c1 + 1f;
            return x <= 0f ? 0f : 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        static bool AnyPressed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                return true;
            var pad = Gamepad.current;
            return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
                || pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame);
        }

        void OnDisable()
        {
            if (state != State.Closed)
                Time.timeScale = 1f; // not açıkken sahne kapanırsa zaman donuk kalmasın
        }

        void BuildOverlay()
        {
            overlay = new GameObject("NotEkrani", typeof(RectTransform));
            var canvas = overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150; // HUD'un üstünde, duraklatma menüsünün (200) altında
            var scaler = overlay.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform Box(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Vector2 pos)
            {
                var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                r.SetParent(parent, false);
                r.anchorMin = anchorMin;
                r.anchorMax = anchorMax;
                r.sizeDelta = size;
                r.anchoredPosition = pos;
                return r;
            }
            Font f = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            dim = Box("Karartma", overlay.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();

            var center = new Vector2(0.5f, 0.5f);
            sheet = Box("Kagit", overlay.transform, center, center, new Vector2(720f, 960f), new Vector2(0f, 20f + 480f));
            sheet.pivot = new Vector2(0.5f, 1f); // üst kenarından sarkar
            var paperImage = sheet.gameObject.AddComponent<Image>();
            paperImage.sprite = paper;
            paperImage.color = paper != null ? Color.white : new Color32(0xD9, 0xC2, 0x93, 0xFF);
            paperImage.preserveAspect = true;

            body = Box("Yazi", sheet, center, center, new Vector2(540f, 720f), new Vector2(0f, -10f)).gameObject.AddComponent<Text>();
            body.font = f;
            body.fontSize = 36;
            body.color = ink;
            body.alignment = TextAnchor.MiddleCenter;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.lineSpacing = 1.1f;

            footer = Box("Ipucu", overlay.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(900f, 60f), new Vector2(0f, 40f))
                .gameObject.AddComponent<Text>();
            footer.font = f;
            footer.text = "Kapatmak için bir tuşa bas";
            footer.fontSize = 28;
            footer.color = new Color(1f, 0.92f, 0.75f, 0f);
            footer.alignment = TextAnchor.MiddleCenter;
            Pose(0f, 0f);
        }
    }
}
