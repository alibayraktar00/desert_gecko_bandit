using UnityEngine;
using UnityEngine.UI;

namespace DesertGecko.Effects
{
    /// <summary>
    /// Bir nesnenin üstünde kısa süre beliren yazı ("Kilitli!", "Şifre lazım..."): hafifçe yukarı kayarak belirir,
    /// bekler, söner. Dünya uzayında küçük bir Canvas; aynı nesneden yeni yazı gelince eskisinin yerini alır.
    /// </summary>
    public class WorldMessage : MonoBehaviour
    {
        const float FadeIn = 0.15f, FadeOut = 0.35f, Rise = 0.35f;
        static readonly Color Ink = new Color32(0xFF, 0xEC, 0xC0, 0xFF);

        Text label;
        CanvasGroup group;
        float shownAt = -10f, hold;
        Vector3 home;

        /// <summary>owner'ın üstünde (height birim yukarıda) yazı gösterir.</summary>
        public static void Show(Transform owner, float height, string text, Font font, float seconds = 2.2f)
        {
            WorldMessage m = owner.GetComponentInChildren<WorldMessage>(true);
            if (m == null)
                m = Create(owner, height, font);
            m.label.text = text;
            m.hold = seconds;
            m.shownAt = Time.time;
            m.gameObject.SetActive(true);
        }

        static WorldMessage Create(Transform owner, float height, Font font)
        {
            var go = new GameObject("Mesaj", typeof(RectTransform));
            go.transform.SetParent(owner, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 60;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(600f, 120f);
            rt.localScale = Vector3.one * (1f / 100f); // 100 UI birimi = 1 oyun birimi
            var m = go.AddComponent<WorldMessage>();
            m.group = go.AddComponent<CanvasGroup>();
            m.home = go.transform.localPosition;

            var textGo = new GameObject("Yazi", typeof(RectTransform));
            textGo.transform.SetParent(go.transform, false);
            var trt = (RectTransform)textGo.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.sizeDelta = Vector2.zero;
            m.label = textGo.AddComponent<Text>();
            m.label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m.label.fontSize = 34;
            m.label.alignment = TextAnchor.MiddleCenter;
            m.label.horizontalOverflow = HorizontalWrapMode.Overflow;
            m.label.verticalOverflow = VerticalWrapMode.Overflow;
            m.label.color = Ink;
            var outline = textGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.1f, 0.05f, 0.02f, 0.95f);
            outline.effectDistance = new Vector2(3f, -3f);
            return m;
        }

        void Update()
        {
            float t = Time.time - shownAt;
            float a = t < FadeIn ? t / FadeIn : t < FadeIn + hold ? 1f : 1f - (t - FadeIn - hold) / FadeOut;
            group.alpha = Mathf.Clamp01(a);
            transform.localPosition = home + Vector3.up * (Rise * Mathf.Clamp01(t / (FadeIn + 0.2f)));
            if (a <= 0f && t > FadeIn)
                gameObject.SetActive(false);
        }
    }
}
