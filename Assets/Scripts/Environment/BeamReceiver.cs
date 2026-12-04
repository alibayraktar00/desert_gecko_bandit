using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Huzmenin hedefi. Üç türü var:
    ///  - Kapı (Hold): ışık aldığı sürece bağlı kapıyı açar; ışık kesilince kısa bir gecikmeyle kapanır. Gila huzmenin
    ///    önüne girerse ışık kesilir: kapıdan geçmek için huzmeyi Gila'nın yolundan geçmeyecek biçimde kurmak gerekir.
    ///  - Mühür (Latch): bir kez yeterince ışık alınca kapı açık kalır.
    ///  - Yakma (Burn): kuru dikenli çalı, tahta barikat. Işıkta tüter, kızarır, sonra tutuşup yok olur; yolu açar.
    ///  - Karanlık (Dark): tersi. Kapı ancak mercek karanlıkken açık: ışığı gövdeyle kesen açar, çekilince mercek
    ///    dolar ve kapı kapanır. Gila ışığın altından kapıya koşmalı.
    /// Mercek ışık aldıkça dolar (charge); dolunca iş görür. Alıcının ışığı dolulukla parlar.
    /// </summary>
    public class BeamReceiver : MonoBehaviour, IBeamTarget
    {
        public enum Mode { Hold, Latch, Burn, Dark }

        [SerializeField] Mode mode = Mode.Hold;
        [SerializeField] SlidingDoor door;
        [Tooltip("Dolmak için gereken ışık süresi (sn)")]
        [SerializeField] float chargeTime = 0.5f;
        [Tooltip("Kapı türünde ışık kesildikten sonra kapının açık kaldığı süre")]
        [SerializeField] float holdOpen = 0.6f;
        [SerializeField] SpriteRenderer lens;
        [SerializeField] Light2D glow;
        [SerializeField] Color idleColor = new Color(0.55f, 0.5f, 0.45f), litColor = new Color(1f, 0.95f, 0.6f);
        [SerializeField] AudioClip doneSound;
        [Tooltip("Yakma türünde yok olacak nesneler (barikat, çalı)")]
        [SerializeField] GameObject[] burnAway;

        float charge, lastLitAt = float.NegativeInfinity, nextSmoke;
        bool done;
        PlayerHealth health;

        public void Configure(Mode receiverMode, SlidingDoor linkedDoor, SpriteRenderer lensRenderer, Light2D light, GameObject[] burn)
        {
            mode = receiverMode;
            door = linkedDoor;
            lens = lensRenderer;
            glow = light;
            burnAway = burn;
            if (mode == Mode.Burn)
                chargeTime = 1.4f;
            else if (mode == Mode.Dark)
                chargeTime = 1f;
        }

        void Start()
        {
            health = FindAnyObjectByType<PlayerHealth>();
            if (health != null)
                health.ReturnedToCheckpoint += ResetReceiver;
            if (mode == Mode.Dark)
                charge = 1f;
            Show(charge);
        }

        void OnDestroy()
        {
            if (health != null)
                health.ReturnedToCheckpoint -= ResetReceiver;
        }

        // Yanan barikat ve mühürlenen kapı geri gelmez: çözülen bulmaca çözülmüş kalır.
        void ResetReceiver()
        {
            if (done)
                return;
            charge = mode == Mode.Dark ? 1f : 0f;
            if (door != null)
                door.Open = false;
        }

        public void Illuminate(Vector2 dir)
        {
            lastLitAt = Time.time;
        }

        void Update()
        {
            bool lit = Time.time - lastLitAt < 0.08f;
            if (done && mode != Mode.Hold && mode != Mode.Dark)
                return;

            charge = Mathf.Clamp01(charge + (lit ? 1f : -1.5f) * Time.deltaTime / chargeTime);
            Show(charge);

            switch (mode)
            {
                case Mode.Hold:
                    if (door != null)
                    {
                        bool open = charge >= 1f || (door.Open && Time.time - lastLitAt < holdOpen);
                        if (open && !door.Open)
                            OneShotSound.Play(doneSound, 0.6f);
                        door.Open = open;
                    }
                    break;

                case Mode.Dark:
                    if (door != null)
                    {
                        bool open = charge < 1f;
                        if (open && !door.Open)
                            OneShotSound.Play(doneSound, 0.6f);
                        door.Open = open;
                    }
                    break;

                case Mode.Latch:
                    if (charge >= 1f)
                    {
                        done = true;
                        OneShotSound.Play(doneSound);
                        if (door != null)
                            door.Open = true;
                    }
                    break;

                case Mode.Burn:
                    if (lit && Time.time >= nextSmoke)
                    {
                        nextSmoke = Time.time + 0.1f;
                        PixelBurst.Spawn(transform.position + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0f, 1.2f)),
                            Color.Lerp(new Color(0.4f, 0.38f, 0.36f), new Color(1f, 0.55f, 0.2f), charge), 2, 1.5f, 0.5f);
                    }
                    if (charge >= 1f)
                    {
                        done = true;
                        OneShotSound.Play(doneSound);
                        if (burnAway != null)
                            foreach (GameObject go in burnAway)
                                if (go != null)
                                {
                                    PixelBurst.Spawn(go.transform.position + Vector3.up * 0.8f, new Color(1f, 0.6f, 0.2f), 16, 4f, 0.7f);
                                    go.SetActive(false);
                                }
                        gameObject.SetActive(false);
                    }
                    break;
            }
        }

        void Show(float t)
        {
            if (lens != null)
                lens.color = Color.Lerp(idleColor, litColor, t);
            if (glow != null)
                glow.intensity = Mathf.Lerp(0.1f, 1.4f, t);
        }
    }
}
