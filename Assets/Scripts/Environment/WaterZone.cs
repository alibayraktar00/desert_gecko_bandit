using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Yüzülen su (Kuru Vaha'nın göleti): içindeki Gila dibe çökmez, yüzer. Kutunun üst kenarı suyun yüzeyidir.
    /// Girişte ve çıkışta su sıçrar.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class WaterZone : MonoBehaviour
    {
        [SerializeField] Color splashColor = new Color32(0x9C, 0xC4, 0xB8, 0xFF);

        BoxCollider2D zone;
        float nextWake;

        void Awake()
        {
            zone = GetComponent<BoxCollider2D>();
            zone.isTrigger = true;
        }

        float Surface => zone.bounds.max.y;

        void OnTriggerStay2D(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null)
                return;
            player.TouchWater(Surface);
            Wake(player, other);
        }

        /// <summary>Yüzen Gila yüzeyi dalgalandırır: kulaç attıkça önünde ve arkasında küçük dalgalar, dururken hafif.</summary>
        void Wake(PlayerController player, Collider2D body)
        {
            if (!player.IsSwimming || Time.time < nextWake || body.bounds.max.y < Surface - 0.3f)
                return;
            Rigidbody2D rb = body.attachedRigidbody;
            float vx = rb != null ? rb.linearVelocity.x : 0f;
            bool stroking = Mathf.Abs(vx) > 0.4f;
            nextWake = Time.time + (stroking ? 0.22f : 0.7f);
            float x = body.bounds.center.x;
            WaterRipple.Disturb(new Vector2(x - Mathf.Sign(vx) * body.bounds.extents.x, Surface), stroking ? 0.9f : 0.35f, 0.12f);
            if (stroking)
                WaterRipple.Disturb(new Vector2(x + Mathf.Sign(vx) * body.bounds.extents.x, Surface), 0.5f, 0.08f);
        }

        void OnTriggerEnter2D(Collider2D other) => Splash(other, 2.2f);
        void OnTriggerExit2D(Collider2D other) => Splash(other, 1.4f);

        void Splash(Collider2D other, float strength)
        {
            if (other.GetComponentInParent<PlayerController>() == null)
                return;
            Vector2 at = new Vector2(other.bounds.center.x, Surface);
            PixelBurst.Spawn(at, splashColor, 12, 3f, 0.5f);
            Rigidbody2D rb = other.attachedRigidbody;
            float fall = rb != null ? Mathf.Abs(rb.linearVelocity.y) : 0f;
            WaterRipple.Disturb(at, strength * Mathf.Clamp(0.5f + fall * 0.12f, 0.5f, 1.6f), 0.25f);
        }
    }
}
