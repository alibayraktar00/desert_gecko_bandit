using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Gizli tünelin ağzını örten kapak (Level 1, kestirme tünelin meydana açılan ucu): kendisi görünmez zemin,
    /// aşağıdan taş kuşağın altında iki taş kanat görünür. Gila üstüne basınca toz sızar, kısa süre sonra kanatlar
    /// menteşelerinden aşağı açılır ve açık ağız (reveal: karanlık delik) belirir. Kanat verilmemişse kapak çöker.
    /// </summary>
    public class CrumbleCover : MonoBehaviour
    {
        [SerializeField] Color dustColor = new Color32(0xC8, 0xA8, 0x78, 0xFF);
        [Tooltip("Basıldıktan sonra açılana kadar (titreme)")]
        [SerializeField] float delay = 0.35f;
        [Tooltip("Açılınca görünen açık ağız")]
        [SerializeField] GameObject reveal;
        [Tooltip("Sol kanat: menteşesi sol uçta, açılınca aşağı sarkar")]
        [SerializeField] Transform leftLeaf;
        [Tooltip("Sağ kanat: menteşesi sağ uçta")]
        [SerializeField] Transform rightLeaf;
        [SerializeField] float openTime = 0.3f;

        float crumbleAt = -1f, nextDust, openedAt = -1f;

        void OnCollisionEnter2D(Collision2D collision)
        {
            if (crumbleAt < 0f && collision.collider.GetComponentInParent<PlayerController>() != null)
                crumbleAt = Time.time + delay;
        }

        /// <summary>Basılmayı beklemeden açılır (kestirme açılınca).</summary>
        public void OpenNow()
        {
            if (crumbleAt < 0f)
                crumbleAt = Time.time + delay;
        }

        void Update()
        {
            if (openedAt >= 0f)
            {
                SwingLeaves();
                return;
            }
            if (crumbleAt < 0f)
                return;
            Vector2 c = transform.position;
            if (Time.time < crumbleAt)
            {
                // Açılmadan önce aralıktan toz sızar
                if (Time.time >= nextDust)
                {
                    nextDust = Time.time + 0.08f;
                    PixelBurst.Spawn(c + new Vector2(Random.Range(-0.8f, 0.8f), 0.1f), dustColor, 2, 1.2f, 0.4f);
                }
                return;
            }
            if (reveal != null)
                reveal.SetActive(true);
            PixelBurst.Spawn(c + Vector2.down * 0.6f, dustColor, 14, 2.5f, 0.6f);
            CameraShake.AddAt(c, 0.2f);
            if (leftLeaf == null && rightLeaf == null)
            {
                PixelBurst.Spawn(c, dustColor, 30, 4f, 0.7f);
                gameObject.SetActive(false);
                return;
            }
            foreach (Collider2D col in GetComponents<Collider2D>())
                col.enabled = false;
            openedAt = Time.time;
        }

        void SwingLeaves()
        {
            float t = Mathf.Clamp01((Time.time - openedAt) / openTime);
            float angle = 90f * t * t; // yerçekimiyle hızlanarak düşer
            if (leftLeaf != null)
                leftLeaf.localRotation = Quaternion.Euler(0f, 0f, -angle);
            if (rightLeaf != null)
                rightLeaf.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (t >= 1f)
            {
                PixelBurst.Spawn((Vector2)transform.position + Vector2.down * 0.9f, dustColor, 10, 2f, 0.5f);
                enabled = false;
            }
        }
    }
}
