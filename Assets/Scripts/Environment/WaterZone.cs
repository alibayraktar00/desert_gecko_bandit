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

        void Awake()
        {
            zone = GetComponent<BoxCollider2D>();
            zone.isTrigger = true;
        }

        float Surface => zone.bounds.max.y;

        void OnTriggerStay2D(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player != null)
                player.TouchWater(Surface);
        }

        void OnTriggerEnter2D(Collider2D other) => Splash(other);
        void OnTriggerExit2D(Collider2D other) => Splash(other);

        void Splash(Collider2D other)
        {
            if (other.GetComponentInParent<PlayerController>() == null)
                return;
            Vector2 at = new Vector2(other.bounds.center.x, Surface);
            PixelBurst.Spawn(at, splashColor, 12, 3f, 0.5f);
        }
    }
}
