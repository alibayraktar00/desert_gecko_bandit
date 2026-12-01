using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Tavandan zincirle sarkan lamba: Gila yanından (altından) geçince geçiş hızıyla itilir, yay gibi sallanıp
    /// yavaşça durulur. Bu nesne asılma noktasıdır; lamba görseli, ışığı ve parıltısı onun çocuğudur, birlikte döner.
    /// Durgunken de çok hafif salınır (kuru rüzgâr).
    /// </summary>
    public class LampSway : MonoBehaviour
    {
        [Tooltip("Lambanın boyu (birim): asılma noktasından alta. Gila bu bant içinde geçerse lambayı iter.")]
        [SerializeField] float length = 2.4f;
        [SerializeField] float reachX = 0.9f;
        [Tooltip("Yayın sertliği ve sönümü")]
        [SerializeField] float stiffness = 18f;
        [SerializeField] float damping = 1.6f;
        [Tooltip("Gila'nın yatay hızı başına itiş (derece/sn)")]
        [SerializeField] float pushPerSpeed = 14f;
        [SerializeField] float maxAngle = 24f;
        [SerializeField] float idleAmplitude = 1.2f;

        Transform player;
        Rigidbody2D playerBody;
        float angle, velocity, phase;
        bool inside;

        void Awake() => phase = Random.value * 10f;

        void Update()
        {
            if (player == null)
            {
                var health = FindAnyObjectByType<DesertGecko.Player.PlayerHealth>();
                if (health != null)
                {
                    player = health.transform;
                    playerBody = health.GetComponent<Rigidbody2D>();
                }
            }
            if (player != null && playerBody != null)
            {
                Vector2 d = player.position - transform.position;
                bool near = Mathf.Abs(d.x) < reachX && d.y < 0.3f && d.y > -length - 1.6f;
                if (near)
                {
                    // Geçerken hızla orantılı it: koşan Gila sert, yürüyen hafif sallar
                    float vx = playerBody.linearVelocity.x;
                    if (!inside || Mathf.Abs(vx) > 0.5f)
                        velocity += -vx * pushPerSpeed * Time.deltaTime * (inside ? 1.5f : 6f);
                }
                inside = near;
            }

            float dt = Time.deltaTime;
            velocity += (-stiffness * angle - damping * velocity) * dt;
            angle = Mathf.Clamp(angle + velocity * dt, -maxAngle, maxAngle);
            float idle = Mathf.Sin(Time.time * 1.3f + phase) * idleAmplitude;
            transform.localRotation = Quaternion.Euler(0f, 0f, angle + idle);
        }
    }
}
