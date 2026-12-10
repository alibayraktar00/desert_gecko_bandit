using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;
using UnityEngine.UI;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Harabe bankanın kaçış kapısının anahtarı. Kasa açılınca kasadan fırlar, yere düşer, parlar; Gila üstünden
    /// geçince alınır, bir süre başının üstünde salınır, sonra ekranın sağ üst köşesine (kristal sayacının altına)
    /// uçup orada simge olarak durur. Kapıda <see cref="LockedDoor"/> anahtarı simgeden geri çağırır
    /// (<see cref="TakeOut"/>) ve ara sahnede kendisi oynatır. Ölünce kaybolmaz.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    [DefaultExecutionOrder(100)] // kamera takibinden sonra: köşeye uçarken titremesin
    public class BankKey : MonoBehaviour
    {
        [SerializeField] AudioClip pickupSound;
        [SerializeField] Color sparkColor = new Color32(0xFF, 0xE0, 0x7A, 0xFF);
        [Tooltip("Fırlayış: yatay ve dikey hız (birim/sn)")]
        [SerializeField] Vector2 popVelocity = new Vector2(2.2f, 6f);
        [SerializeField] float gravity = 22f;
        [Tooltip("Alındıktan sonra başın üstünde kalma süresi (sn); sonra köşeye uçar")]
        [SerializeField] float carryTime = 1.8f;
        [SerializeField] float flyTime = 0.55f;
        [Tooltip("Köşedeki simgenin yeri: HUD'un sağ üst köşesinden (referans piksel)")]
        [SerializeField] Vector2 hudOffset = new Vector2(-10f, -30f);

        enum Phase { Hidden, Flying, Waiting, Carried, ToHud, Stowed, Scripted }

        public bool Collected => phase >= Phase.Carried;

        SpriteRenderer sr;
        Transform carrier;
        Vector2 velocity;
        Vector3 flyFrom;
        float floorY, nextSparkAt, phaseTime;
        Phase phase = Phase.Hidden;
        Image hudIcon;
        Camera cam;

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
            phase = Phase.Flying;
            PixelBurst.Spawn(from, sparkColor, 10, 3f, 0.5f);
        }

        void LateUpdate()
        {
            phaseTime += Time.deltaTime;
            switch (phase)
            {
                case Phase.Flying:
                    Fall();
                    break;
                case Phase.Waiting:
                    if (Time.time >= nextSparkAt)
                    {
                        nextSparkAt = Time.time + Random.Range(0.6f, 1.2f);
                        PixelBurst.Spawn(transform.position + new Vector3(Random.Range(-0.3f, 0.3f), 0.2f, 0f), sparkColor, 2, 1f, 0.35f);
                    }
                    break;
                case Phase.Carried:
                    if (carrier == null)
                        break;
                    transform.position = OverHead();
                    if (phaseTime >= carryTime)
                    {
                        phase = Phase.ToHud;
                        phaseTime = 0f;
                        flyFrom = transform.position;
                        PixelBurst.Spawn(transform.position, sparkColor, 6, 2f, 0.3f);
                    }
                    break;
                case Phase.ToHud:
                {
                    // Yay çizerek köşeye uçar, yaklaştıkça küçülür; varınca dünya görseli söner, simge belirir
                    float k = Mathf.Clamp01(phaseTime / flyTime);
                    float e = k * k * (3f - 2f * k);
                    Vector3 to = HudWorldPoint();
                    Vector3 p = Vector3.Lerp(flyFrom, to, e) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 1.2f);
                    transform.position = p;
                    transform.rotation = Quaternion.Euler(0f, 0f, k * 360f);
                    transform.localScale = Vector3.one * Mathf.Lerp(1.15f, 0.8f, e);
                    if (k >= 1f)
                        Stow();
                    break;
                }
                case Phase.Stowed:
                    if (hudIcon != null)
                    {
                        // Varış zıplaması, sonra hafif soluk parıltı
                        float pop = phaseTime < 0.25f ? 1f + Mathf.Sin(phaseTime / 0.25f * Mathf.PI) * 0.35f : 1f;
                        hudIcon.rectTransform.localScale = Vector3.one * pop;
                        float glow = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f);
                        hudIcon.color = new Color(glow, glow, glow, 1f);
                    }
                    break;
            }
        }

        void Fall()
        {
            velocity.y -= gravity * Time.deltaTime;
            Vector3 p = transform.position + (Vector3)(velocity * Time.deltaTime);
            bool landed = false;
            if (p.y <= floorY && velocity.y < 0f)
            {
                p.y = floorY;
                if (velocity.y < -3f)
                    velocity = new Vector2(velocity.x * 0.4f, -velocity.y * 0.3f); // küçük sekme
                else
                    landed = true;
            }
            transform.position = p;
            transform.rotation = Quaternion.Euler(0f, 0f, landed ? 0f : Time.time * 720f % 360f);
            if (landed)
                phase = Phase.Waiting;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (phase != Phase.Waiting)
                return;
            var player = other.GetComponentInParent<PlayerHealth>();
            if (player == null || !player.IsAlive)
                return;
            phase = Phase.Carried;
            phaseTime = 0f;
            carrier = player.transform;
            transform.rotation = Quaternion.identity;
            sr.sortingOrder = 30;
            OneShotSound.Play(pickupSound, 0.8f);
            PixelBurst.Spawn(transform.position, sparkColor, 12, 3.5f, 0.5f);
        }

        Vector3 OverHead()
        {
            float bob = Mathf.Round(Mathf.Sin(Time.time * 3f) * 2f) / 32f;
            return carrier.position + new Vector3(0f, 2.1f + bob, 0f);
        }

        void Stow()
        {
            phase = Phase.Stowed;
            phaseTime = 0f;
            sr.enabled = false;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            Image icon = HudIcon();
            if (icon != null)
                icon.enabled = true;
            OneShotSound.Play(pickupSound, 0.45f);
        }

        /// <summary>
        /// Ara sahne için anahtarı geri çağırır: simge söner, dünya görseli simgenin (ya da başın üstünün) yerinde
        /// belirir. Bundan sonra konumu ve dönüşü çağıran yönetir; iş bitince <see cref="Use"/>.
        /// </summary>
        public Vector3 TakeOut()
        {
            Vector3 at = phase == Phase.Stowed ? HudWorldPoint() : transform.position;
            phase = Phase.Scripted;
            if (hudIcon != null)
                hudIcon.enabled = false;
            transform.position = at;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            sr.enabled = true;
            sr.sortingOrder = 30;
            return at;
        }

        /// <summary>
        /// Ara sahne: anahtarı ortası center'da olacak şekilde yerleştirir. direction 1 ise dişi sağa bakar;
        /// turn 1 düz, 0'a yaklaştıkça anahtar kendi ekseninde dönmüş (kenarı görünür) olur. order çizim sırası.
        /// </summary>
        public void Pose(Vector2 center, float angle, int direction, float turn, int order)
        {
            Quaternion rot = Quaternion.Euler(0f, 0f, angle);
            float mid = sr.sprite != null ? sr.sprite.bounds.center.y : 0f;
            transform.rotation = rot;
            transform.localScale = new Vector3(direction >= 0 ? 1f : -1f, turn, 1f);
            transform.position = (Vector3)center - rot * new Vector3(0f, mid * turn, 0f);
            sr.sortingOrder = order;
        }

        /// <summary>Anahtarın yarı boyu (birim): dişin ucu ortadan bu kadar uzakta.</summary>
        public float HalfLength => sr.sprite != null ? sr.sprite.bounds.extents.x : 0.5f;

        /// <summary>Kapı açılınca anahtar kilitte kalır ve kaybolur.</summary>
        public void Use()
        {
            PixelBurst.Spawn(transform.position, sparkColor, 8, 2.5f, 0.4f);
            if (hudIcon != null)
                Destroy(hudIcon.gameObject);
            gameObject.SetActive(false);
        }

        /// <summary>Köşedeki simgenin dünyadaki karşılığı (simge yoksa ekranın sağ üstü).</summary>
        Vector3 HudWorldPoint()
        {
            if (cam == null)
                cam = Camera.main;
            if (cam == null)
                return transform.position;
            Image icon = HudIcon();
            Vector3 screen;
            if (icon != null)
            {
                Canvas canvas = icon.canvas;
                Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                screen = RectTransformUtility.WorldToScreenPoint(uiCam, icon.rectTransform.position);
            }
            else
                screen = new Vector3(Screen.width * 0.94f, Screen.height * 0.84f, 0f);
            screen.z = -cam.transform.position.z;
            Vector3 w = cam.ScreenToWorldPoint(screen);
            w.z = 0f;
            if (sr.sprite != null)
                w.y -= sr.sprite.bounds.center.y; // görselin pivotu alt ortada: ortası simgeye otursun
            return w;
        }

        Image HudIcon()
        {
            if (hudIcon != null)
                return hudIcon;
            GameObject hud = GameObject.Find("HUD");
            if (hud == null)
                return null;
            var go = new GameObject("BankaAnahtari", typeof(RectTransform), typeof(Image)) { layer = hud.layer };
            var rect = (RectTransform)go.transform;
            rect.SetParent(hud.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            Sprite s = sr.sprite;
            rect.sizeDelta = s != null ? new Vector2(s.rect.width, s.rect.height) : new Vector2(34f, 14f);
            rect.anchoredPosition = hudOffset - rect.sizeDelta / 2f; // hudOffset simgenin sağ üst köşesi
            hudIcon = go.GetComponent<Image>();
            hudIcon.sprite = s;
            hudIcon.raycastTarget = false;
            hudIcon.enabled = false;
            return hudIcon;
        }
    }
}
