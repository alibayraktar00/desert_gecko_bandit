using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Harabe bankanın giriş kapısı: Gila içeri girip triggerX'i geçince kapının üstü çöker. Ekran sarsılır, taş ve
    /// toz saçılır, görsel çökmüş kapıya döner ve görünmez mühür (tırmanılmaz) dışarı çıkışı kapatır.
    /// Bir kez çöker; ölüp dirilince de kapalı kalır (checkpoint binanın içinde).
    /// </summary>
    public class EntranceCollapse : MonoBehaviour
    {
        [SerializeField] SpriteRenderer door;
        [SerializeField] Sprite collapsedSprite;
        [SerializeField] Collider2D seal;
        [SerializeField] float triggerX;
        [SerializeField] AudioClip crashSound;
        [SerializeField] Font font;
        [SerializeField] Color stoneColor = new Color32(0xA8, 0x9E, 0x86, 0xFF);
        [SerializeField] Color dustColor = new Color32(0x8A, 0x7E, 0x6A, 0xFF);

        PlayerHealth player;
        bool collapsed;
        float collapsedAt;

        void Awake()
        {
            if (seal != null)
                seal.enabled = false;
        }

        void Update()
        {
            if (collapsed)
            {
                // Çöküşten sonra bir süre toz dökülmeye devam eder
                float t = Time.time - collapsedAt;
                if (t < 1.2f && Random.value < 0.35f)
                    PixelBurst.Spawn(door.transform.position + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(1f, 3.5f), 0f), dustColor, 2, 1f, 0.5f);
                return;
            }
            if (player == null)
                player = FindAnyObjectByType<PlayerHealth>();
            if (player != null && player.IsAlive && player.transform.position.x >= triggerX)
                Collapse();
        }

        void Collapse()
        {
            collapsed = true;
            collapsedAt = Time.time;
            door.sprite = collapsedSprite;
            if (seal != null)
                seal.enabled = true;
            OneShotSound.Play(crashSound);
            CameraShake.Add(0.6f);
            Vector3 p = door.transform.position;
            for (int i = 0; i < 6; i++)
                PixelBurst.Spawn(p + new Vector3(Random.Range(-1f, 1f), Random.Range(0.3f, 3.2f), 0f), i % 2 == 0 ? stoneColor : dustColor, 8, 4f, 0.6f);
            WorldMessage.Show(door.transform, 5f, "Kapı çöktü! Geri dönüş yok...", font, 2.4f);
        }
    }
}
