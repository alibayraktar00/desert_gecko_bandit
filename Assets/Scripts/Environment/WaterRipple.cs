using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Durgun su görselini hafifçe dalgalandırır: su gövdesi piksel piksel yavaşça iner kalkar, yüzeyde açık renkli
    /// kısa parıltı çizgileri sağa sola kayarak belirip söner. Görsel alt ortadan pivotlu olmalı.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class WaterRipple : MonoBehaviour
    {
        const float Px = 1f / 32f;

        [Tooltip("Suyun yüzeyi görselin üst kenarından kaç piksel aşağıda (saydam üst satırlar)")]
        [SerializeField] int surfaceInset = 0;
        [Tooltip("Yüzeyin yatay genişliği (görselin ortasına göre, birim); 0: görselin genişliğinin %80'i")]
        [SerializeField] float surfaceWidth = 0f;
        [SerializeField] int glints = 9;
        [SerializeField] Color glintColor = new Color(0.86f, 0.95f, 0.9f, 0.75f);
        [SerializeField] float bobPeriod = 2.6f;

        SpriteRenderer sr;
        Vector3 home;
        Transform[] lines;
        SpriteRenderer[] lineRenderers;
        float[] phase, speed, baseX, depth;
        static Sprite pixel;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            home = transform.localPosition;
            if (sr.sprite == null)
                return;
            Bounds b = sr.sprite.bounds;
            float top = b.max.y - surfaceInset * Px;
            float width = surfaceWidth > 0f ? surfaceWidth : b.size.x * 0.8f;
            lines = new Transform[glints];
            lineRenderers = new SpriteRenderer[glints];
            phase = new float[glints];
            speed = new float[glints];
            baseX = new float[glints];
            depth = new float[glints];
            var random = new System.Random(Mathf.RoundToInt(transform.position.x * 13f + transform.position.y * 7f));
            for (int i = 0; i < glints; i++)
            {
                var line = new GameObject("Parilti").AddComponent<SpriteRenderer>();
                line.transform.SetParent(transform, false);
                line.sprite = Pixel();
                line.sortingOrder = sr.sortingOrder + 1;
                int len = 2 + random.Next(4);
                line.transform.localScale = new Vector3(len * Px, Px, 1f);
                lines[i] = line.transform;
                lineRenderers[i] = line;
                baseX[i] = Mathf.Lerp(-width / 2f, width / 2f, (i + 0.5f) / glints) + (float)(random.NextDouble() - 0.5) * 0.3f;
                depth[i] = top - (1 + random.Next(i % 3 == 0 ? 6 : 2)) * Px;
                phase[i] = (float)random.NextDouble() * Mathf.PI * 2f;
                speed[i] = 0.6f + (float)random.NextDouble() * 0.8f;
            }
        }

        void Update()
        {
            float t = Time.time;
            // Su gövdesi 1 piksel iner kalkar (piksele oturur: titremez)
            float bob = Mathf.Round(Mathf.Sin(t * Mathf.PI * 2f / bobPeriod)) * Px;
            transform.localPosition = home + new Vector3(0f, bob, 0f);
            if (lines == null)
                return;
            for (int i = 0; i < lines.Length; i++)
            {
                float k = t * speed[i] + phase[i];
                float x = baseX[i] + Mathf.Round(Mathf.Sin(k) * 6f) * Px;
                lines[i].localPosition = new Vector3(x, depth[i], 0f);
                Color c = glintColor;
                c.a *= Mathf.Clamp01(Mathf.Sin(k * 0.7f + phase[i]) * 1.4f);
                lineRenderers[i].color = c;
            }
        }

        static Sprite Pixel()
        {
            if (pixel == null)
            {
                var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                pixel = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0f, 0.5f), 1f);
            }
            return pixel;
        }
    }
}
