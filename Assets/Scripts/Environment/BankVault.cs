using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Levels;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Patron odasındaki demir kasa. Dille açılır ama şifre gerekir: şifre üst kattaki notta (<see cref="NotePickup"/>).
    /// Not okunmadan dil değince kasa yalnızca sarsılır, kadranı boşa döner ve "Şifre lazım" yazısı çıkar.
    /// Not okunduktan sonra dil kadranı tutar, şifre tık tık çevrilir (sayılar yazı olarak belirir), kasa titrer,
    /// kapak açılır ve içindeki anahtar (<see cref="BankKey"/>) dışarı fırlar.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public class BankVault : MonoBehaviour, IDamageable, ITongueLatch
    {
        [SerializeField] NotePickup codeNote;
        [SerializeField] BankKey key;
        [SerializeField] Sprite closedSprite, openSprite;
        [SerializeField] string code = "7 - 3 - 9";
        [SerializeField] Font font;
        [SerializeField] SpriteRenderer hint;
        [SerializeField] float hintRange = 3.5f;
        [SerializeField] AudioClip clickSound, strainSound, openSound;
        [Tooltip("Kadranın görselin alt ortasından uzaklığı (piksel)")]
        [SerializeField] Vector2 dialPx = new Vector2(-6f, 32f);
        [SerializeField] Color sparkColor = new Color32(0xFF, 0xD8, 0x5A, 0xFF);

        [Header("Süreler (sn)")]
        [SerializeField] float lockedTug = 0.45f;
        [SerializeField] float dialTime = 1.5f;
        [SerializeField] float rattleTime = 0.5f;

        const float Pixel = 1f / 32f;

        SpriteRenderer sr;
        Vector3 home, hintHome;
        bool opened, dialing;
        float animTime, tease, hintAlpha, nextClickAt;
        int clicks;
        PlayerHealth player;

        public bool IsAlive => !opened && !dialing;
        public float TeaseDuration => tease;
        public Vector2 LockPoint => (Vector2)transform.position + dialPx * Pixel;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            GetComponent<BoxCollider2D>().isTrigger = true;
            home = transform.position;
            if (key != null)
                key.gameObject.SetActive(false);
            if (hint != null)
            {
                hintHome = hint.transform.localPosition;
                SetHint(0f);
            }
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (!IsAlive)
                return false;
            if (info.Kind != DamageKind.Tongue)
            {
                PixelBurst.Spawn(transform.position + Vector3.up * 0.8f, sparkColor, 3, 2f, 0.25f); // mermi demirde seker
                return false;
            }
            if (codeNote == null || !codeNote.HasBeenRead)
            {
                tease = lockedTug;
                animTime = 0f;
                OneShotSound.Play(clickSound, 0.6f);
                WorldMessage.Show(transform, 2.6f, "Kilitli... şifre lazım.", font);
                return true;
            }
            tease = dialTime;
            dialing = true;
            animTime = 0f;
            clicks = 0;
            nextClickAt = 0.12f;
            return true;
        }

        void Update()
        {
            animTime += Time.deltaTime;
            if (dialing)
                Dial();
            else if (!opened && animTime < lockedTug)
                Shake(0.04f);
            else if (!opened)
                transform.position = home;
            UpdateHint();
        }

        void Dial()
        {
            // Şifre tık tık çevrilir: her rakamda kadran tıklar ve rakam yazı olarak belirir
            string[] digits = code.Split('-');
            for (int i = 0; i < digits.Length; i++)
                digits[i] = digits[i].Trim();
            if (animTime >= nextClickAt && clicks < digits.Length)
            {
                clicks++;
                nextClickAt += dialTime / (digits.Length + 0.5f);
                OneShotSound.Play(clickSound, 0.9f);
                PixelBurst.Spawn(LockPoint, sparkColor, 3, 1.5f, 0.25f);
                WorldMessage.Show(transform, 2.6f, string.Join(" - ", digits, 0, clicks), font, 0.8f);
            }
            if (animTime < dialTime)
            {
                Shake(0.015f);
                return;
            }
            if (animTime < dialTime + rattleTime)
            {
                if (animTime - Time.deltaTime < dialTime)
                    OneShotSound.Play(strainSound, 0.8f);
                Shake(0.03f + 0.05f * (animTime - dialTime) / rattleTime);
                return;
            }
            Open();
        }

        void Open()
        {
            dialing = false;
            opened = true;
            transform.position = home;
            sr.sprite = openSprite;
            OneShotSound.Play(openSound);
            CameraShake.AddAt(transform.position, 0.25f);
            PixelBurst.Spawn(transform.position + Vector3.up * 1f, sparkColor, 14, 4f, 0.55f);
            WorldMessage.Show(transform, 2.6f, "Tık! Kasa açıldı.", font, 1.6f);
            if (key != null)
                key.Pop(transform.position + new Vector3(-0.3f, 1.1f, 0f), home.y + 0.05f, 1);
        }

        void Shake(float amount)
        {
            transform.position = home + new Vector3(Mathf.Round(Random.Range(-amount, amount) * 32f) * Pixel, 0f, 0f);
        }

        void UpdateHint()
        {
            if (hint == null)
                return;
            if (player == null)
                player = FindAnyObjectByType<PlayerHealth>();
            bool near = IsAlive && player != null && player.IsAlive
                && Vector2.Distance(player.transform.position, home) <= hintRange;
            hintAlpha = Mathf.MoveTowards(hintAlpha, near ? 1f : 0f, Time.deltaTime * 4f);
            SetHint(hintAlpha);
            hint.transform.localPosition = hintHome + Vector3.up * (Mathf.Round(Mathf.Sin(Time.time * 4f) * 1.5f) * Pixel);
        }

        void SetHint(float alpha)
        {
            Color c = hint.color;
            c.a = alpha;
            hint.color = c;
            hint.enabled = alpha > 0.01f;
        }
    }
}
