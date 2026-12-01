using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Harabe bankanın kaçış kapısının anahtarı. Kasa açılınca kasadan fırlar, yere düşer, parlar; Gila üstünden
    /// geçince alınır ve kapı açılana kadar başının üstünde küçük bir anahtar olarak salınır (anahtarın kimde olduğu
    /// görünsün). Ölünce kaybolmaz.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public class BankKey : MonoBehaviour
    {
        [SerializeField] AudioClip pickupSound;
        [SerializeField] Color sparkColor = new Color32(0xFF, 0xE0, 0x7A, 0xFF);
        [Tooltip("Fırlayış: yatay ve dikey hız (birim/sn)")]
        [SerializeField] Vector2 popVelocity = new Vector2(2.2f, 6f);
        [SerializeField] float gravity = 22f;

        public bool Collected { get; private set; }

        SpriteRenderer sr;
        Transform carrier;
        Vector2 velocity;
        float floorY, nextSparkAt;
        bool flying;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            GetComponent<BoxCollider2D>().isTrigger = true;
        }

        /// <summary>Kasadan fırlat: from noktasından çıkar, floor yüksekliğine düşer.</summary>
        public void Pop(Vector2 from, float floor, int direction)
        {
            gameObject.SetActive(true);
            transform.position = from;
            floorY = floor;
            velocity = new Vector2(popVelocity.x * direction, popVelocity.y);
            flying = true;
            PixelBurst.Spawn(from, sparkColor, 10, 3f, 0.5f);
        }

        void Update()
        {
            if (Collected)
            {
                if (carrier == null)
                    return;
                // Başın üstünde salınır
                float bob = Mathf.Round(Mathf.Sin(Time.time * 3f) * 2f) / 32f;
                transform.position = carrier.position + new Vector3(0f, 2.1f + bob, 0f);
                return;
            }
            if (flying)
            {
                velocity.y -= gravity * Time.deltaTime;
                Vector3 p = transform.position + (Vector3)(velocity * Time.deltaTime);
                if (p.y <= floorY && velocity.y < 0f)
                {
                    p.y = floorY;
                    if (velocity.y < -3f)
                        velocity = new Vector2(velocity.x * 0.4f, -velocity.y * 0.3f); // küçük sekme
                    else
                        flying = false;
                }
                transform.position = p;
                transform.rotation = Quaternion.Euler(0f, 0f, flying ? Time.time * 720f % 360f : 0f);
                return;
            }
            if (Time.time >= nextSparkAt)
            {
                nextSparkAt = Time.time + Random.Range(0.6f, 1.2f);
                PixelBurst.Spawn(transform.position + new Vector3(Random.Range(-0.3f, 0.3f), 0.2f, 0f), sparkColor, 2, 1f, 0.35f);
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (Collected || flying)
                return;
            var player = other.GetComponentInParent<PlayerHealth>();
            if (player == null || !player.IsAlive)
                return;
            Collected = true;
            carrier = player.transform;
            transform.rotation = Quaternion.identity;
            sr.sortingOrder = 30;
            OneShotSound.Play(pickupSound, 0.8f);
            PixelBurst.Spawn(transform.position, sparkColor, 12, 3.5f, 0.5f);
        }

        /// <summary>Kapı açılınca anahtar kilide gider ve kaybolur.</summary>
        public void Use()
        {
            PixelBurst.Spawn(transform.position, sparkColor, 8, 2.5f, 0.4f);
            gameObject.SetActive(false);
        }
    }
}
