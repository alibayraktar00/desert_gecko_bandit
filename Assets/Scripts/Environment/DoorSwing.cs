using DesertGecko.Effects;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// 2D yan görünüşte menteşeli kapı kanadı (Terraria tarzı): kapalıyken duvar boşluğunda kenarından görünen ince bir
    /// tahta, açılırken menteşesi etrafında döner ve yüzü görünür. Kareler tools/gemini_banka_isle.py ile kanadın
    /// önden görünüşünden üretilir: 0 kenardan (kapalı), sonuncusu tam açık. Bize doğru açılan kanadın serbest ucu
    /// büyür, arkaya (içeri) açılanınki küçülür ve gölgelenir.
    /// Kareler farklı genişlikte: menteşe kenarı hingeX'te sabit kalsın diye her karede görsel kaydırılır.
    /// Açılış yay gibi biraz fazla dönüp geri oturur; sonunda menteşe gıcırdar, kanat duvara hafifçe çarpar.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class DoorSwing : MonoBehaviour
    {
        [SerializeField] Sprite[] frames;
        [Tooltip("Menteşenin dünya x'i: kanat buradan dışarı uzanır")]
        [SerializeField] float hingeX;
        [Tooltip("Kanat menteşeden sağa mı uzanır (-1: sola)")]
        [SerializeField] int extendDirection = 1;
        [SerializeField] float openTime = 0.45f;
        [SerializeField] bool startOpen;
        [SerializeField] AudioClip creakSound, bumpSound;
        [SerializeField] Color dustColor = new Color32(0x8A, 0x6E, 0x4E, 0xFF);

        SpriteRenderer sr;
        float t = -1f;
        bool bumped;

        public bool IsOpen { get; private set; }

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            Show(startOpen ? frames.Length - 1 : 0);
            IsOpen = startOpen;
        }

        /// <summary>Kanadı açar (animasyonlu). Açıksa bir şey yapmaz.</summary>
        public void Open()
        {
            if (IsOpen)
                return;
            IsOpen = true;
            t = 0f;
            bumped = false;
            OneShotSound.Play(creakSound, 0.7f);
        }

        void Update()
        {
            if (t < 0f)
                return;
            t += Time.deltaTime / openTime;
            // Biraz fazla dönüp geri oturur (EaseOutBack): son karenin ötesine geçemeyeceği için sona yakın sallanır
            float k = EaseOutBack(Mathf.Clamp01(t));
            int last = frames.Length - 1;
            int frame = k >= 1f ? last - Mathf.RoundToInt((k - 1f) * 6f) : Mathf.RoundToInt(k * last);
            Show(Mathf.Clamp(frame, 0, last));
            if (!bumped && k >= 1f)
            {
                bumped = true;
                OneShotSound.Play(bumpSound, 0.5f);
                PixelBurst.Spawn(new Vector2(hingeX + extendDirection * 0.6f, transform.position.y + 0.2f), dustColor, 5, 1.5f, 0.4f);
            }
            if (t >= 1f)
            {
                t = -1f;
                Show(last);
            }
        }

        void Show(int frame)
        {
            if (frames == null || frames.Length == 0)
                return;
            sr.sprite = frames[frame];
            float half = frames[frame].bounds.size.x / 2f;
            Vector3 p = transform.position;
            p.x = hingeX + extendDirection * half; // menteşe kenarı yerinde kalır (alt orta pivot)
            transform.position = p;
            sr.flipX = extendDirection < 0;
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.6f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }
}
