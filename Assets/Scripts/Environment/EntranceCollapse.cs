using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Harabe bankanın giriş kapısı, yandan görünüş: kapalıyken duvarın boşluğunda ince bir tahta (kapının kenarı).
    /// Gila dışarıdan yaklaşınca kapı dışarı, bize doğru açılır: ince tahta kaybolur, kanat duvarın dış yüzünde önden
    /// görünür. Gila içeri girip triggerX'i geçince kapının üstü çöker: ekran sarsılır, taş ve toz saçılır, kanat
    /// ezilir, boşluk molozla dolar ve görünmez mühür (tırmanılmaz) dışarı çıkışı kapatır.
    /// Bir kez çöker; ölüp dirilince de kapalı kalır (checkpoint binanın içinde).
    /// </summary>
    public class EntranceCollapse : MonoBehaviour
    {
        [SerializeField] SpriteRenderer closedDoor;
        [SerializeField] GameObject openLeaf;
        [SerializeField] Collider2D doorBlocker;
        [SerializeField] GameObject rubble;
        [SerializeField] Collider2D seal;
        [SerializeField] float triggerX;
        [Tooltip("Gila kapıya bu kadar yaklaşınca kapı açılır")]
        [SerializeField] float openRange = 2.2f;
        [SerializeField] AudioClip openSound, crashSound;
        [SerializeField] Font font;
        [SerializeField] Color stoneColor = new Color32(0xA8, 0x9E, 0x86, 0xFF);
        [SerializeField] Color dustColor = new Color32(0x8A, 0x7E, 0x6A, 0xFF);

        PlayerHealth player;
        bool opened, collapsed;
        float collapsedAt;

        void Awake()
        {
            if (seal != null)
                seal.enabled = false;
            // Kapalı kapı verilmediyse kapı baştan açıktır (kanat duvarın dışında çapraz durur)
            opened = closedDoor == null;
            if (openLeaf != null)
                openLeaf.SetActive(opened);
            if (rubble != null)
                rubble.SetActive(false);
        }

        void Update()
        {
            if (collapsed)
            {
                // Çöküşten sonra bir süre toz dökülmeye devam eder
                if (Time.time - collapsedAt < 1.2f && Random.value < 0.35f)
                    PixelBurst.Spawn(transform.position + new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(0.5f, 3f), 0f), dustColor, 2, 1f, 0.5f);
                return;
            }
            if (player == null)
                player = FindAnyObjectByType<PlayerHealth>();
            if (player == null || !player.IsAlive)
                return;
            Vector2 d = player.transform.position - transform.position;
            if (!opened && Mathf.Abs(d.x) <= openRange && Mathf.Abs(d.y) < 2f)
                Open();
            if (opened && player.transform.position.x >= triggerX)
                Collapse();
        }

        void Open()
        {
            opened = true;
            if (closedDoor != null)
                closedDoor.enabled = false;
            if (openLeaf != null)
                openLeaf.SetActive(true);
            if (doorBlocker != null)
                doorBlocker.enabled = false;
            OneShotSound.Play(openSound, 0.7f);
            PixelBurst.Spawn(transform.position + Vector3.up * 0.3f, dustColor, 5, 1.5f, 0.4f);
        }

        void Collapse()
        {
            collapsed = true;
            collapsedAt = Time.time;
            if (openLeaf != null)
                openLeaf.SetActive(false); // kanat taşların altında kalır
            if (rubble != null)
                rubble.SetActive(true);
            if (seal != null)
                seal.enabled = true;
            OneShotSound.Play(crashSound);
            CameraShake.Add(0.6f);
            Vector3 p = transform.position;
            for (int i = 0; i < 6; i++)
                PixelBurst.Spawn(p + new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(0.3f, 3f), 0f), i % 2 == 0 ? stoneColor : dustColor, 8, 4f, 0.6f);
            WorldMessage.Show(transform, 4.2f, "Kapı çöktü! Geri dönüş yok...", font, 2.4f);
        }
    }
}
