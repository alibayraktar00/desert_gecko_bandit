using DesertGecko.Effects;
using DesertGecko.Enemies;
using DesertGecko.Player;
using UnityEngine;
using UnityEngine.UI;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Akbaba Mührü'nün bir yarısı (Level 1, Kuru Vaha). İki yerde durabilir: bir yuvada açıkta, parlayarak bekler;
    /// ya da bir düşmanın (Çakal Reis) ağzındadır, onunla gezer ve düşman ölünce fırlayıp yere düşer.
    /// Gila üstünden geçince alınır, başının üstünde biraz salınır, sonra ekranın sağ üst köşesine uçar. İki yarının
    /// simgeleri köşede yan yana durur ve birlikte tam bir madalyon oluşturur (eksik olan soluk gölge olarak görünür).
    /// Mühürlü kapı (<see cref="SealGate"/>) yarıları simgeden geri çağırır (<see cref="TakeOut"/>). Ölünce kaybolmaz.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    [DefaultExecutionOrder(100)] // kamera takibinden sonra: köşeye uçarken titremesin
    public class SealHalf : MonoBehaviour
    {
        [Tooltip("-1 sol yarı, 1 sağ yarı: köşedeki simgenin hangi yanda duracağı")]
        [SerializeField] int side = -1;
        [Tooltip("Varsa yarı bu düşmanın ağzındadır; düşman ölünce fırlar")]
        [SerializeField] EnemyBase carrier;
        [Tooltip("Düşmanın ağzındayken gövdesine göre yeri (sağa bakarken)")]
        [SerializeField] Vector2 carrierOffset = new Vector2(0.55f, 0.75f);
        [SerializeField] AudioClip pickupSound;
        [SerializeField] Font font;
        [SerializeField] Color sparkColor = new Color32(0xFF, 0xE0, 0x7A, 0xFF);
        [SerializeField] Vector2 popVelocity = new Vector2(1.8f, 7f);
        [SerializeField] float gravity = 22f;
        [SerializeField] float carryTime = 1.6f;
        [SerializeField] float flyTime = 0.6f;
        [Tooltip("Köşedeki madalyonun ortası: HUD'un sağ üst köşesinden (referans piksel)")]
        [SerializeField] Vector2 hudCenter = new Vector2(-30f, -46f);

        enum Phase { OnCarrier, Flying, Waiting, Carried, ToHud, Stowed, Scripted, Used }

        public bool Collected => phase >= Phase.Carried && phase != Phase.Used;
        public int Side => side;
        public float HalfWidth => sr.sprite != null ? sr.sprite.bounds.extents.x : 0.25f;

        SpriteRenderer sr;
        Transform holder;
        Vector2 velocity;
        Vector3 flyFrom, rest;
        float floorY, nextSparkAt, phaseTime;
        Phase phase = Phase.Waiting;
        Image hudIcon;
        Camera cam;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            GetComponent<BoxCollider2D>().isTrigger = true;
            rest = transform.position;
            if (carrier != null)
            {
                phase = Phase.OnCarrier;
                carrier.Died += OnCarrierDied;
            }
        }

        void OnDestroy()
        {
            if (carrier != null)
                carrier.Died -= OnCarrierDied;
        }

        void OnCarrierDied(EnemyBase enemy)
        {
            if (phase != Phase.OnCarrier)
                return;
            carrier.Died -= OnCarrierDied;
            Vector3 from = transform.position;
            floorY = enemy.transform.position.y;
            velocity = new Vector2(popVelocity.x * -enemy.FacingDirection, popVelocity.y);
            transform.position = from;
            phase = Phase.Flying;
            phaseTime = 0f;
            sr.sortingOrder = 6;
            OneShotSound.Play(pickupSound, 0.6f);
            PixelBurst.Spawn(from, sparkColor, 12, 3.5f, 0.5f);
        }

        void LateUpdate()
        {
            phaseTime += Time.deltaTime;
            switch (phase)
            {
                case Phase.OnCarrier:
                    if (carrier == null || !carrier.gameObject.activeInHierarchy)
                        break;
                    int face = carrier.FacingDirection >= 0 ? 1 : -1;
                    transform.position = carrier.transform.position + new Vector3(carrierOffset.x * face, carrierOffset.y, 0f);
                    transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 9f) * 8f * face);
                    Sparkle(0.9f, 1.6f);
                    break;
                case Phase.Flying:
                    Fall();
                    break;
                case Phase.Waiting:
                {
                    // Yuvada ya da yerde: hafifçe süzülür, ara ara parlar
                    float bob = Mathf.Round(Mathf.Sin(Time.time * 1.8f) * 4f) / 32f; // havada hafif süzülür
                    transform.position = rest + Vector3.up * bob;
                    Sparkle(0.5f, 1.1f);
                    break;
                }
                case Phase.Carried:
                    if (holder == null)
                        break;
                    transform.position = holder.position + new Vector3(0f, 2.1f + Mathf.Round(Mathf.Sin(Time.time * 3f) * 2f) / 32f, 0f);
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
                    float k = Mathf.Clamp01(phaseTime / flyTime);
                    float e = k * k * (3f - 2f * k);
                    Vector3 p = Vector3.Lerp(flyFrom, HudWorldPoint(), e) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 1.2f);
                    transform.position = p;
                    transform.rotation = Quaternion.Euler(0f, 0f, k * 360f);
                    if (k >= 1f)
                        Stow();
                    break;
                }
                case Phase.Stowed:
                    if (hudIcon != null)
                    {
                        float pop = phaseTime < 0.25f ? 1f + Mathf.Sin(phaseTime / 0.25f * Mathf.PI) * 0.35f : 1f;
                        hudIcon.rectTransform.localScale = Vector3.one * pop;
                        float glow = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f + side);
                        hudIcon.color = new Color(glow, glow, glow, 1f);
                    }
                    break;
            }
        }

        void Sparkle(float min, float max)
        {
            if (Time.time < nextSparkAt)
                return;
            nextSparkAt = Time.time + Random.Range(min, max);
            PixelBurst.Spawn(transform.position + new Vector3(Random.Range(-0.25f, 0.25f), 0.3f, 0f), sparkColor, 2, 1f, 0.35f);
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
                    velocity = new Vector2(velocity.x * 0.4f, -velocity.y * 0.3f);
                else
                    landed = true;
            }
            transform.position = p;
            transform.rotation = Quaternion.Euler(0f, 0f, landed ? 0f : Time.time * 720f % 360f);
            if (landed)
            {
                rest = p;
                phase = Phase.Waiting;
            }
        }

        void OnTriggerEnter2D(Collider2D other) => TryPick(other);
        void OnTriggerStay2D(Collider2D other) => TryPick(other); // fırlayıp oyuncunun üstüne düşerse de alınsın

        void TryPick(Collider2D other)
        {
            if (phase != Phase.Waiting)
                return;
            var player = other.GetComponentInParent<PlayerHealth>();
            if (player == null || !player.IsAlive)
                return;
            phase = Phase.Carried;
            phaseTime = 0f;
            holder = player.transform;
            transform.rotation = Quaternion.identity;
            sr.sortingOrder = 30;
            OneShotSound.Play(pickupSound, 0.8f);
            PixelBurst.Spawn(transform.position, sparkColor, 12, 3.5f, 0.5f);
            WorldMessage.Show(player.transform, 3.4f, side < 0 ? "Mührün sol yarısı!" : "Mührün sağ yarısı!", font, 1.8f);
        }

        void Stow()
        {
            phase = Phase.Stowed;
            phaseTime = 0f;
            sr.enabled = false;
            transform.rotation = Quaternion.identity;
            Image icon = HudIcon();
            if (icon != null)
                icon.enabled = true;
            OneShotSound.Play(pickupSound, 0.45f);
        }

        /// <summary>Ara sahne için yarıyı simgeden geri çağırır; konumu bundan sonra çağıran yönetir.</summary>
        public Vector3 TakeOut()
        {
            Vector3 at = phase == Phase.Stowed ? HudWorldPoint() : transform.position;
            phase = Phase.Scripted;
            if (hudIcon != null)
                hudIcon.enabled = false;
            transform.position = at;
            transform.rotation = Quaternion.identity;
            sr.enabled = true;
            sr.sortingOrder = 31;
            return at;
        }

        /// <summary>Ara sahnede yarıyı ortası center'da olacak şekilde yerleştirir.</summary>
        public void Pose(Vector2 center, float angle)
        {
            float mid = sr.sprite != null ? sr.sprite.bounds.center.y : 0f;
            Quaternion rot = Quaternion.Euler(0f, 0f, angle);
            transform.rotation = rot;
            transform.position = (Vector3)center - rot * new Vector3(0f, mid, 0f);
        }

        /// <summary>Yarılar birleşince bu yarı söner (yerine tam mühür gelir).</summary>
        public void Use()
        {
            phase = Phase.Used;
            if (hudIcon != null)
                Destroy(hudIcon.gameObject);
            gameObject.SetActive(false);
        }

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
                w.y -= sr.sprite.bounds.center.y;
            return w;
        }

        Image HudIcon()
        {
            if (hudIcon != null)
                return hudIcon;
            GameObject hud = GameObject.Find("HUD");
            if (hud == null)
                return null;
            hudIcon = MakeIcon(hud.transform, side < 0 ? "MuhurSol" : "MuhurSag", sr.sprite,
                hudCenter + new Vector2(side * (sr.sprite != null ? sr.sprite.rect.width : 14f) / 2f, 0f));
            hudIcon.enabled = false;
            return hudIcon;
        }

        /// <summary>HUD'un sağ üst köşesine sabitlenmiş, ortası at'ta duran bir simge.</summary>
        internal static Image MakeIcon(Transform hud, string name, Sprite sprite, Vector2 at)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)) { layer = hud.gameObject.layer };
            var rect = (RectTransform)go.transform;
            rect.SetParent(hud, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = sprite != null ? new Vector2(sprite.rect.width, sprite.rect.height) : new Vector2(14f, 25f);
            rect.anchoredPosition = at;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Köşedeki madalyonun ortası (HUD referans pikseli), kapının hayalet simgesi için.</summary>
        public Vector2 HudCenter => hudCenter;
    }
}
