using DesertGecko.Effects;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Elektriği kesik maden asansörü. Başta durur, tepesindeki lamba kırmızı yanıp söner. Saklı bir şalter
    /// (<see cref="PowerLever"/>) indirilince lamba yeşile döner; Gila kafesin içindeki kolu dille çekince asansör
    /// çalışmaya başlar ve <see cref="MovingPlatform"/> gibi gidip gelir. Güç yokken kol çekilirse lamba hızla
    /// kırmızı çakar ve boğuk bir ses çıkar.
    /// </summary>
    [RequireComponent(typeof(MovingPlatform))]
    public class PoweredLift : MonoBehaviour
    {
        [SerializeField] SpriteRenderer lamp;
        [SerializeField] Sprite lampRed, lampGreen, lampOff;
        [SerializeField] Light2D lampLight;
        [SerializeField] Color redLight = new Color(1f, 0.25f, 0.2f);
        [SerializeField] Color greenLight = new Color(0.35f, 1f, 0.45f);
        [Tooltip("Güç gelince (şalter indirilince)")]
        [SerializeField] AudioClip powerSound;
        [Tooltip("Kafesin kolu çekilip asansör kalkınca")]
        [SerializeField] AudioClip startSound;
        [Tooltip("Güç yokken kol çekilince")]
        [SerializeField] AudioClip deniedSound;

        MovingPlatform platform;
        Rigidbody2D body;
        bool powered, running;
        float deniedUntil;

        public bool Powered => powered;
        public bool Running => running;

        void Awake()
        {
            platform = GetComponent<MovingPlatform>();
            body = GetComponent<Rigidbody2D>();
            platform.enabled = false; // güç gelene ve kol çekilene kadar yerinde durur
        }

        void Start()
        {
            if (body != null)
                body.linearVelocity = Vector2.zero;
        }

        /// <summary>Şalter indirildi: lamba yeşil, asansör kolu bekler.</summary>
        public void Power()
        {
            if (powered)
                return;
            powered = true;
            OneShotSound.Play(powerSound);
            if (lamp != null)
                PixelBurst.Spawn(lamp.transform.position, greenLight, 6, 2.5f, 0.4f);
        }

        /// <summary>Kafesin kolu çekildi. Güç yoksa reddeder (false).</summary>
        public bool TryStart()
        {
            if (!powered)
            {
                deniedUntil = Time.time + 0.6f;
                OneShotSound.Play(deniedSound);
                return false;
            }
            if (running)
                return false;
            running = true;
            platform.enabled = true;
            OneShotSound.Play(startSound);
            return true;
        }

        void Update()
        {
            if (lamp == null)
                return;
            bool lit;
            Color color;
            if (!powered)
            {
                // Kırmızı yavaşça yanıp söner; kol reddedilince hızlı çakar.
                float rate = Time.time < deniedUntil ? 10f : 1.6f;
                lit = Mathf.Repeat(Time.time * rate, 1f) < 0.55f;
                color = redLight;
            }
            else
            {
                lit = true;
                color = greenLight;
            }
            lamp.sprite = !lit && lampOff != null ? lampOff : powered ? lampGreen : lampRed;
            if (lampLight != null)
            {
                lampLight.color = color;
                lampLight.intensity = lit ? 1.1f : 0.15f;
            }
        }
    }
}
