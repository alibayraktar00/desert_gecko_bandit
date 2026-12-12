using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Gizli tünelin ağzını örten çürük taş (Level 1, kestirme tünelin meydana açılan ucu): kendisi görünmez zemin,
    /// dışarıdan tavanın kesintisiz taş kuşağı görünür. Gila üstüne basınca toz sızar, kısa süre sonra toz saçarak çöker
    /// ve açık ağız (reveal: karanlık delik, kırık taş uçları) belirir.
    /// </summary>
    public class CrumbleCover : MonoBehaviour
    {
        [SerializeField] Color dustColor = new Color32(0xC8, 0xA8, 0x78, 0xFF);
        [Tooltip("Basıldıktan sonra çökene kadar (titreme)")]
        [SerializeField] float delay = 0.35f;
        [Tooltip("Çökünce görünen açık ağız")]
        [SerializeField] GameObject reveal;

        float crumbleAt = -1f, nextDust;

        void OnCollisionEnter2D(Collision2D collision)
        {
            if (crumbleAt < 0f && collision.collider.GetComponentInParent<PlayerController>() != null)
                crumbleAt = Time.time + delay;
        }

        void Update()
        {
            if (crumbleAt < 0f)
                return;
            Vector2 c = transform.position;
            if (Time.time < crumbleAt)
            {
                // Çökmeden önce çatlaktan toz sızar
                if (Time.time >= nextDust)
                {
                    nextDust = Time.time + 0.08f;
                    PixelBurst.Spawn(c + new Vector2(Random.Range(-0.8f, 0.8f), 0.1f), dustColor, 2, 1.2f, 0.4f);
                }
                return;
            }
            if (reveal != null)
                reveal.SetActive(true);
            PixelBurst.Spawn(c, dustColor, 30, 4f, 0.7f);
            PixelBurst.Spawn(c + Vector2.down * 0.6f, dustColor, 14, 2.5f, 0.6f);
            CameraShake.AddAt(c, 0.25f);
            gameObject.SetActive(false);
        }
    }
}
