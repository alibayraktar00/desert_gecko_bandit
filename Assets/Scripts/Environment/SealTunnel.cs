using DesertGecko.Effects;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Kestirme tünelin kapağı (Level 1, yıkıntının son odası): mühür yarısı alınınca kapak toz saçarak çöker ve altındaki
    /// kuyu açılır; kuyudan tavanın içindeki tünelle meydana, kapının yanına inilir. Kapak alınmadan önce zeminin parçası.
    /// Tünelin meydana açılan ağzı (mouth) da aynı anda açılır: aşağı geçiş açık durur (üstüne basmayı beklemez).
    /// Açılışı yarının dille alma ara sahnesi yönetir (<see cref="SealHalf"/>); sahne yoksa yarı alınınca kendi açılır.
    /// </summary>
    public class SealTunnel : MonoBehaviour
    {
        [Tooltip("Alınınca kapağı açan mühür yarısı")]
        [SerializeField] SealHalf half;
        [Tooltip("Tünelin meydana açılan ağzı: kestirmeyle birlikte açılır")]
        [SerializeField] CrumbleCover mouth;
        [SerializeField] Color dustColor = new Color32(0xC8, 0xA8, 0x78, 0xFF);

        public bool IsOpen { get; private set; }
        public bool HasMouth => mouth != null;
        public Vector2 MouthPoint => mouth != null ? (Vector2)mouth.transform.position : (Vector2)transform.position;

        void Update()
        {
            // Yedek: ara sahne olmadan alındıysa (ör. sahne kesildi) kestirme yine açılsın
            if (!IsOpen && half != null && half.Collected && !half.InScene)
            {
                Open();
                OpenMouth();
            }
        }

        /// <summary>Kapak toz saçarak çöker, kuyu açılır.</summary>
        public void Open()
        {
            if (IsOpen)
                return;
            IsOpen = true;
            Vector2 c = transform.position;
            PixelBurst.Spawn(c, dustColor, 34, 4.5f, 0.8f);
            PixelBurst.Spawn(c + Vector2.up * 1.2f, dustColor, 16, 3f, 0.6f);
            CameraShake.AddAt(c, 0.35f);
            foreach (Collider2D col in GetComponents<Collider2D>())
                col.enabled = false;
            foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>())
                sr.enabled = false;
        }

        /// <summary>Tünelin meydana açılan ağzının kanatları açılır.</summary>
        public void OpenMouth()
        {
            if (mouth != null)
                mouth.OpenNow();
        }
    }
}
