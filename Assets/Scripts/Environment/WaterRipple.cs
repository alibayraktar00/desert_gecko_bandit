using System.Collections.Generic;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Su görselinin yüzeyi. Su kendiliğinden durgundur; yalnızca bir şey dokununca dalgalanır (Disturb): yüzen Gila,
    /// suya giriş/çıkış, tavandan düşen damla. Dalga dokunulan yerden iki yana yayılır ve söner.
    /// Görselin üst SurfaceRows satırı ince sütunlara bölünür; sütunlar küçük bir yay simülasyonunun yüksekliğine göre
    /// piksel piksel iner kalkar. Suyun gövdesi yerinde durur. Yüzeyde açık renkli kısa parıltılar belirip söner.
    /// Görsel alt ortadan pivotlu olmalı.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class WaterRipple : MonoBehaviour
    {
        const float Px = 1f / 32f;
        const int SurfaceRows = 3;   // dalgalanan üst şeridin kalınlığı (piksel)
        const int ColumnWidth = 2;   // dalga sütunlarının genişliği (piksel)
        const float Step = 1f / 60f; // simülasyon adımı
        const float Tension = 0.03f; // sütunu dinlenme hizasına çeken yay
        const float Damping = 0.045f;// sönüm
        const float Spread = 0.22f;  // komşu sütunlara yayılma
        const int SpreadPasses = 6;
        const int MaxOffset = 2;     // en fazla kaç piksel iner/kalkar

        [Tooltip("Suyun yüzeyi görselin üst kenarından kaç piksel aşağıda (saydam üst satırlar)")]
        [SerializeField] int surfaceInset = 0;
        [Tooltip("Yüzeyin yatay genişliği (görselin ortasına göre, birim); 0: görselin genişliğinin %80'i")]
        [SerializeField] float surfaceWidth = 0f;
        [SerializeField] int glints = 9;
        [SerializeField] Color glintColor = new Color(0.86f, 0.95f, 0.9f, 0.75f);

        static readonly List<WaterRipple> all = new List<WaterRipple>();

        SpriteRenderer sr;
        Transform[] columns;
        float[] columnY, height, speed, leftDelta, rightDelta;
        int[] shown;
        float accumulator;
        bool active;
        float surfaceWorldY, leftWorldX;
        Transform[] lines;
        SpriteRenderer[] lineRenderers;
        float[] phase, glintSpeed, baseX, depth;
        static Sprite pixel;

        /// <summary>
        /// Dünyadaki at noktasına düşen bir dokunuş: oradaki su yüzeyini çökertir (strength &gt; 0: aşağı itiş, piksel/adım).
        /// Noktanın altında/yakınında yüzey yoksa false.
        /// </summary>
        public static bool Disturb(Vector2 at, float strength, float radius = 0.1f)
        {
            bool hit = false;
            foreach (WaterRipple ripple in all)
                hit |= ripple.Push(at, strength, radius);
            return hit;
        }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            if (sr.sprite == null)
                return;
            Bounds b = sr.sprite.bounds;
            surfaceWorldY = transform.TransformPoint(new Vector3(0f, b.max.y - surfaceInset * Px, 0f)).y;
            leftWorldX = transform.TransformPoint(b.min).x;
            SplitSurface();
            MakeGlints(b);
        }

        bool Push(Vector2 at, float strength, float radius)
        {
            if (columns == null || Mathf.Abs(at.y - surfaceWorldY) > 0.7f)
                return false;
            float colW = ColumnWidth * Px * transform.lossyScale.x;
            int center = Mathf.FloorToInt((at.x - leftWorldX) / colW);
            int reach = Mathf.Max(0, Mathf.RoundToInt(radius / colW));
            if (center + reach < 0 || center - reach >= columns.Length)
                return false;
            for (int i = center - reach; i <= center + reach; i++)
                if (i >= 0 && i < columns.Length)
                    speed[i] -= strength * (1f - Mathf.Abs(i - center) / (reach + 1f));
            active = true;
            return true;
        }

        void Update()
        {
            if (columns != null && active)
                Simulate();
            UpdateGlints();
        }

        void Simulate()
        {
            accumulator = Mathf.Min(accumulator + Time.deltaTime, Step * 4f);
            int n = columns.Length;
            while (accumulator >= Step)
            {
                accumulator -= Step;
                for (int i = 0; i < n; i++)
                {
                    speed[i] += -Tension * height[i] - Damping * speed[i];
                    height[i] += speed[i];
                }
                for (int pass = 0; pass < SpreadPasses; pass++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        leftDelta[i] = i > 0 ? Spread * (height[i] - height[i - 1]) : 0f;
                        rightDelta[i] = i < n - 1 ? Spread * (height[i] - height[i + 1]) : 0f;
                    }
                    for (int i = 0; i < n; i++)
                    {
                        if (i > 0) { speed[i - 1] += leftDelta[i]; height[i - 1] += leftDelta[i]; }
                        if (i < n - 1) { speed[i + 1] += rightDelta[i]; height[i + 1] += rightDelta[i]; }
                    }
                }
            }
            bool moving = false;
            for (int i = 0; i < n; i++)
            {
                int px = Mathf.Clamp(Mathf.RoundToInt(height[i]), -MaxOffset, MaxOffset);
                if (Mathf.Abs(height[i]) > 0.05f || Mathf.Abs(speed[i]) > 0.05f)
                    moving = true;
                if (px == shown[i])
                    continue;
                shown[i] = px;
                columns[i].localPosition = new Vector3(columns[i].localPosition.x, columnY[i] + px * Px, 0f);
            }
            if (moving)
                return;
            // Durgunlaştı: simülasyonu uyut
            for (int i = 0; i < n; i++)
                height[i] = speed[i] = 0f;
            active = false;
        }

        void UpdateGlints()
        {
            if (lines == null)
                return;
            float t = Time.time;
            for (int i = 0; i < lines.Length; i++)
            {
                float k = t * glintSpeed[i] + phase[i];
                float x = baseX[i] + Mathf.Round(Mathf.Sin(k) * 6f) * Px;
                lines[i].localPosition = new Vector3(x, depth[i], 0f);
                Color c = glintColor;
                c.a *= Mathf.Clamp01(Mathf.Sin(k * 0.7f + phase[i]) * 1.4f);
                lineRenderers[i].color = c;
            }
        }

        void MakeGlints(Bounds b)
        {
            float top = b.max.y - surfaceInset * Px;
            float width = surfaceWidth > 0f ? surfaceWidth : b.size.x * 0.8f;
            lines = new Transform[glints];
            lineRenderers = new SpriteRenderer[glints];
            phase = new float[glints];
            glintSpeed = new float[glints];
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
                glintSpeed[i] = 0.6f + (float)random.NextDouble() * 0.8f;
            }
        }

        /// <summary>
        /// Görseli ikiye ayırır: gövde (üst SurfaceRows satırı hariç, yerinde durur) ve yüzey sütunları (üst SurfaceRows
        /// satırı + gövdeyle örtüşen 1 satır). Sütun kalkınca gövdeyle arasında boşluk açılmaz, inince üstte çukur görünür.
        /// </summary>
        void SplitSurface()
        {
            Sprite s = sr.sprite;
            // textureRect değil: o, saydam kenarları kırpılmış alandır; su kırpılan pay kadar yer altına kayıyordu
            if (s.packed)
                return;
            Rect r = s.rect;
            float ppu = s.pixelsPerUnit;
            int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            // surfaceInset: builder'ın saydığı satır, ilk opak satır dahil (LevelBuilder.Vaha Ripple)
            int surfaceTop = h;                                              // şerit görselin tepesine kadar uzanır
            int bodyTop = Mathf.Min(h, h - surfaceInset + 1) - SurfaceRows;  // gövdenin üst kenarı
            if (bodyTop < 2 || w < ColumnWidth * 2)
                return;

            Bounds b = s.bounds;
            Vector2 pivot = new Vector2(s.pivot.x / w, s.pivot.y / bodyTop);
            sr.sprite = Sprite.Create(s.texture, new Rect(r.x, r.y, w, bodyTop), pivot, ppu, 0, SpriteMeshType.FullRect);

            int count = Mathf.CeilToInt(w / (float)ColumnWidth);
            columns = new Transform[count];
            columnY = new float[count];
            height = new float[count];
            speed = new float[count];
            leftDelta = new float[count];
            rightDelta = new float[count];
            shown = new int[count];
            int stripBottom = bodyTop - 1;
            int stripHeight = surfaceTop - stripBottom;
            for (int i = 0; i < count; i++)
            {
                int x0 = i * ColumnWidth;
                int cw = Mathf.Min(ColumnWidth, w - x0);
                var col = new GameObject("Yuzey").AddComponent<SpriteRenderer>();
                col.transform.SetParent(transform, false);
                col.sprite = Sprite.Create(s.texture, new Rect(r.x + x0, r.y + stripBottom, cw, stripHeight),
                    Vector2.zero, ppu, 0, SpriteMeshType.FullRect);
                col.sharedMaterial = sr.sharedMaterial;
                col.color = sr.color;
                col.sortingLayerID = sr.sortingLayerID;
                col.sortingOrder = sr.sortingOrder;
                col.maskInteraction = sr.maskInteraction;
                columnY[i] = b.min.y + stripBottom / ppu;
                col.transform.localPosition = new Vector3(b.min.x + x0 / ppu, columnY[i], 0f);
                columns[i] = col.transform;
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
