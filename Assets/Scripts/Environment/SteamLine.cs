using DesertGecko.Effects;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Vanalardan bacaya giden buhar hattı. Bütün vanalar açılınca baca gürleyerek çalışır: sıcak hava sütunu
    /// (<see cref="Thermal"/>) ve bacanın buhar görselleri açılır, ekran sarsılır, bacanın ağzından buhar fışkırır.
    /// Bir vana açıldığında bacanın dibinden kısa bir öksürük (buhar puf) çıkar: oyuncu doğru yolda olduğunu anlar.
    /// </summary>
    public class SteamLine : MonoBehaviour
    {
        [SerializeField] SteamValve[] valves;
        [Tooltip("Bütün vanalar açılınca etkinleşir (sıcak hava sütunu, buhar)")]
        [SerializeField] GameObject[] activateWhenOpen;
        [Tooltip("Bütün vanalar açılınca buharla yıkılır (labirentin bacaya açılan çatlak duvarı)")]
        [SerializeField] GameObject[] blastWhenOpen;
        [SerializeField] Color debrisColor = new Color32(0x6E, 0x44, 0x30, 0xFF);
        [Tooltip("Bacanın dibi: puf ve fışkırma buradan")]
        [SerializeField] Transform outlet;
        [SerializeField] AudioClip roarSound, coughSound;
        [SerializeField] Color steamColor = new Color(0.92f, 0.94f, 0.96f, 0.9f);
        [Tooltip("Bacanın dibinde yukarı bakan boru ağızları: baca çalışınca buradan buhar üfler")]
        [SerializeField] Transform[] nozzles;

        bool running;
        float nextPuffAt;

        public void SetNozzles(Transform[] mouths) => nozzles = mouths;

        void Update()
        {
            if (!running || nozzles == null || nozzles.Length == 0 || Time.time < nextPuffAt)
                return;
            nextPuffAt = Time.time + 0.05f;
            Transform n = nozzles[Random.Range(0, nozzles.Length)];
            if (n != null)
                PixelBurst.Spawn((Vector2)n.position + Vector2.up * 0.15f, steamColor, 3, 4.5f, 0.55f);
        }

        public void Configure(SteamValve[] lineValves, GameObject[] targets, GameObject[] blasts, Transform outletPoint,
            AudioClip roar, AudioClip cough)
        {
            valves = lineValves;
            activateWhenOpen = targets;
            blastWhenOpen = blasts;
            outlet = outletPoint;
            roarSound = roar;
            coughSound = cough;
            foreach (GameObject t in targets)
                if (t != null)
                    t.SetActive(false);
        }

        void OnEnable()
        {
            foreach (SteamValve v in valves)
                if (v != null)
                    v.Opened += OnValveOpened;
        }

        void OnDisable()
        {
            foreach (SteamValve v in valves)
                if (v != null)
                    v.Opened -= OnValveOpened;
        }

        void OnValveOpened(SteamValve _)
        {
            if (running)
                return;
            foreach (SteamValve v in valves)
            {
                if (v != null && !v.IsOpen)
                {
                    // Henüz hepsi açık değil: baca öksürür, bir an buhar çıkar.
                    OneShotSound.Play(coughSound, 0.7f);
                    if (outlet != null)
                        PixelBurst.Spawn(outlet.position, steamColor, 12, 3.5f, 0.7f);
                    return;
                }
            }
            running = true;
            foreach (GameObject t in activateWhenOpen)
                if (t != null)
                    t.SetActive(true);
            foreach (GameObject b in blastWhenOpen)
            {
                if (b == null)
                    continue;
                Vector2 at = b.GetComponentInChildren<Collider2D>() is Collider2D c ? (Vector2)c.bounds.center : (Vector2)b.transform.position;
                PixelBurst.Spawn(at, debrisColor, 16, 5f, 0.6f);
                PixelBurst.Spawn(at, steamColor, 12, 4f, 0.7f);
                b.SetActive(false);
            }
            OneShotSound.Play(roarSound, 1f);
            CameraShake.Add(0.45f);
            if (outlet != null)
                for (int i = 0; i < 4; i++)
                    PixelBurst.Spawn((Vector2)outlet.position + Vector2.up * (i * 2.5f), steamColor, 14, 5f, 0.9f);
        }
    }
}
