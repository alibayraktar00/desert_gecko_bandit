using DesertGecko.Effects;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Kestirme tünelin kapağı (Level 1, yıkıntının son odası): mühür yarısı alınınca kapak toz saçarak çöker ve altındaki
    /// kuyu açılır; kuyudan tavanın içindeki tünelle meydana, kapının yanına inilir. Kapak alınmadan önce zeminin parçası.
    /// </summary>
    public class SealTunnel : MonoBehaviour
    {
        [Tooltip("Alınınca kapağı açan mühür yarısı")]
        [SerializeField] SealHalf half;
        [SerializeField] Color dustColor = new Color32(0xC8, 0xA8, 0x78, 0xFF);
        [Tooltip("Açılmadan önce bekleme (yarı HUD'a uçarken)")]
        [SerializeField] float delay = 0.8f;

        bool opening;
        float openAt;

        void Update()
        {
            if (half == null)
                return;
            if (!opening)
            {
                if (!half.Collected)
                    return;
                opening = true;
                openAt = Time.time + delay;
                return;
            }
            if (Time.time < openAt)
                return;
            Vector2 c = transform.position;
            PixelBurst.Spawn(c, dustColor, 34, 4.5f, 0.8f);
            PixelBurst.Spawn(c + Vector2.up * 1.2f, dustColor, 16, 3f, 0.6f);
            CameraShake.AddAt(c, 0.35f);
            gameObject.SetActive(false);
        }
    }
}
