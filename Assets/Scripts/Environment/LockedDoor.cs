using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Harabe bankanın çatı katındaki kaçış kapısı: zincirli ve asma kilitli. Yandan görünüş: kapalı kapı duvarın
    /// boşluğunda ince bir tahta (kenarı görünür); açılınca kanat dışarı, bize doğru döner ve yüzü görünür. Gila kapıya dayanınca ya da dille
    /// çekince kapı zorlanır: zincir şıngırdar, kapı titrer, "Kilitli!" yazısı çıkar. Anahtar (<see cref="BankKey"/>)
    /// alındıysa ilk dokunuşta kilit açılır: asma kilit yere düşer, kapı açılır, çarpışması kalkar.
    /// Çarpışma ayrı bir çocukta (Default katmanı: tırmanılmaz).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public class LockedDoor : MonoBehaviour, IDamageable, ITongueLatch
    {
        [SerializeField] BankKey key;
        [SerializeField] Sprite closedSprite, openSprite;
        [Tooltip("Açılan kanadın yeri (birim): kapalı kapıdan dışarıya, menteşe duvarın dış yüzünde")]
        [SerializeField] Vector2 openOffset = new Vector2(2.4f, 0f);
        [Tooltip("Açılan kanat oyuncunun arkasında kalsın")]
        [SerializeField] int openOrder = -11;
        [Tooltip("Varsa açılış bu kanatla oynatılır: kapalı (zincirli) görsel gizlenir, kanat menteşesinden döner")]
        [SerializeField] DoorSwing swing;
        [Tooltip("Asma kilidin yeri (kapının alt ortasından, birim): kilit odanın içinde, kapının iç yüzünde")]
        [SerializeField] Vector2 lockOffset = new Vector2(0f, 1.3f);
        [SerializeField] Collider2D blocker;
        [SerializeField] Sprite padlockSprite;
        [SerializeField] Font font;
        [SerializeField] AudioClip rattleSound, openSound;
        [Tooltip("Gila kapıya bu kadar yaklaşınca zorlar")]
        [SerializeField] float pushRange = 1.9f;
        [SerializeField] float rattleCooldown = 1.6f;
        [SerializeField] Color sparkColor = new Color32(0xFF, 0xD8, 0x5A, 0xFF);

        const float Pixel = 1f / 32f;

        SpriteRenderer sr;
        Vector3 home;
        bool open;
        float rattleUntil, nextRattleAt;
        int tries;
        PlayerHealth player;
        Transform padlock;
        Vector2 padlockVelocity;

        public bool IsAlive => !open;
        public float TeaseDuration => 0.45f;
        public Vector2 LockPoint => (Vector2)transform.position + lockOffset;
        public bool IsOpen => open;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            GetComponent<BoxCollider2D>().isTrigger = true;
            home = transform.position;
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (open)
                return false;
            if (info.Kind != DamageKind.Tongue)
            {
                PixelBurst.Spawn(LockPoint, sparkColor, 3, 2f, 0.25f);
                return false;
            }
            Try();
            return true;
        }

        void Update()
        {
            if (!open)
            {
                if (player == null)
                    player = FindAnyObjectByType<PlayerHealth>();
                if (player != null && player.IsAlive && Time.time >= nextRattleAt
                    && Mathf.Abs(player.transform.position.x - home.x) <= pushRange
                    && Mathf.Abs(player.transform.position.y - (home.y + 0.5f)) <= 1.6f)
                    Try();
                transform.position = Time.time < rattleUntil
                    ? home + new Vector3(Mathf.Round(Mathf.Sin(Time.time * 70f) * 1.5f) * Pixel, 0f, 0f)
                    : home;
            }
            if (padlock != null)
            {
                padlockVelocity.y -= 22f * Time.deltaTime;
                padlock.position += (Vector3)(padlockVelocity * Time.deltaTime);
                padlock.Rotate(0f, 0f, 400f * Time.deltaTime);
                if (padlock.position.y < home.y - 6f)
                    Destroy(padlock.gameObject);
            }
        }

        void Try()
        {
            nextRattleAt = Time.time + rattleCooldown;
            if (key != null && key.Collected)
            {
                Unlock();
                return;
            }
            tries++;
            rattleUntil = Time.time + 0.45f;
            OneShotSound.Play(rattleSound, 0.8f);
            PixelBurst.Spawn(LockPoint, new Color32(0x8A, 0x6E, 0x4E, 0xFF), 4, 1.5f, 0.35f);
            string text = tries == 1 ? "Kilitli! Zincir sağlam."
                : tries == 2 ? "Açılmıyor... anahtar lazım."
                : "Anahtar patronun kasasında olmalı.";
            WorldMessage.Show(transform, 3.4f, text, font);
        }

        void Unlock()
        {
            open = true;
            if (key != null)
                key.Use();
            Vector2 lockPoint = LockPoint;
            if (swing != null)
            {
                sr.enabled = false; // zincirli kapalı kapı gider, kanat menteşesinden dönerek açılır
                swing.Open();
            }
            else
            {
                sr.sprite = openSprite;
                sr.sortingOrder = openOrder;
                transform.position = home + (Vector3)openOffset;
                home = transform.position;
            }
            if (blocker != null)
                blocker.enabled = false;
            OneShotSound.Play(openSound);
            CameraShake.AddAt(home, 0.2f);
            PixelBurst.Spawn(lockPoint, sparkColor, 12, 3.5f, 0.5f);
            WorldMessage.Show(transform, 3.8f, "Kilit açıldı!", font, 1.4f);
            if (padlockSprite != null)
            {
                var go = new GameObject("DusenKilit");
                go.transform.position = lockPoint;
                var psr = go.AddComponent<SpriteRenderer>();
                psr.sprite = padlockSprite;
                psr.sortingOrder = sr.sortingOrder + 1;
                padlock = go.transform;
                padlockVelocity = new Vector2(-1.5f, 4f);
            }
        }
    }
}
