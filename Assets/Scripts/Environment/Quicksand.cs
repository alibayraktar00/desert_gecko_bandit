using DesertGecko.Effects;
using DesertGecko.Levels;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Bataklık kum. Gila'nın üstüne bastığı taban kumun altına doğru iner: durdukça batar, yürüdükçe daha yavaş batar,
    /// kumda adımlar ağırlaşır ve zıplama kısalır (battıkça daha da kısalır). Havadayken taban yüzeye geri kabarır:
    /// zıplaya zıplaya kurtulunur. Baş kumun altına girerse son checkpoint'e dönülür.
    /// Görünüş: kum gövdesi oyuncunun önünde çizilir, batan kısım kumun içinde kalır.
    /// </summary>
    public class Quicksand : MonoBehaviour
    {
        [SerializeField] float surfaceY;
        [SerializeField] Vector2 rangeX;
        [Tooltip("Tabanın kayan kinematik gövdesi (Ground katmanında, tırmanılmaz)")]
        [SerializeField] Rigidbody2D floor;

        [Header("Batma (birim/sn)")]
        [SerializeField] float sinkStill = 0.75f;
        [SerializeField] float sinkMoving = 0.45f;
        [Tooltip("Yere iniş kumu yarar: iniş anında bu kadar batılır")]
        [SerializeField] float landingSink = 0.18f;
        [Tooltip("Üstünde kimse yokken taban yüzeye bu hızla kabarır")]
        [SerializeField] float recover = 1.6f;
        [Tooltip("Bu derinlikte baş kumun altında kalır")]
        [SerializeField] float killDepth = 1.05f;

        [Header("Gila kumdayken")]
        [SerializeField] float speedFactor = 0.45f;
        [Tooltip("Yüzeyde ve en dipte zıplama çarpanı")]
        [SerializeField] Vector2 jumpFactor = new Vector2(0.85f, 0.55f);
        [SerializeField] Color sandColor = new Color32(0xD9, 0xB3, 0x6C, 0xFF);

        PlayerController player;
        PlayerHealth health;
        float depth;
        bool wasOn;
        float nextPuff;

        public float Depth => depth;

        public void Configure(float surface, Vector2 xRange, Rigidbody2D floorBody)
        {
            surfaceY = surface;
            rangeX = xRange;
            floor = floorBody;
        }

        void Start()
        {
            player = FindAnyObjectByType<PlayerController>();
            health = player != null ? player.GetComponent<PlayerHealth>() : null;
            if (health != null)
                health.ReturnedToCheckpoint += ResetSand;
        }

        void OnDestroy()
        {
            if (health != null)
                health.ReturnedToCheckpoint -= ResetSand;
        }

        void ResetSand()
        {
            depth = 0f;
            if (wasOn && player != null)
                Release();
            if (floor != null)
                floor.position = new Vector2(floor.position.x, surfaceY);
        }

        bool StandingOnSand()
        {
            if (player == null || !player.IsGrounded)
                return false;
            float x = player.transform.position.x;
            float feet = player.transform.position.y;
            return x > rangeX.x && x < rangeX.y && Mathf.Abs(feet - (surfaceY - depth)) < 0.25f;
        }

        void FixedUpdate()
        {
            if (player == null || floor == null || (health != null && !health.IsAlive))
                return;

            bool on = StandingOnSand();
            float dt = Time.fixedDeltaTime;
            if (on)
            {
                if (!wasOn)
                    depth += landingSink;
                bool moving = Mathf.Abs(player.LocalVelocity.x) > 0.5f;
                depth += (moving ? sinkMoving : sinkStill) * dt;
                player.SpeedMultiplier = speedFactor;
                player.JumpMultiplier = Mathf.Lerp(jumpFactor.x, jumpFactor.y, depth / killDepth);
                if (Time.time >= nextPuff && moving)
                {
                    nextPuff = Time.time + 0.18f;
                    PixelBurst.Spawn(new Vector2(player.transform.position.x, surfaceY + 0.05f), sandColor, 2, 1.6f, 0.35f);
                }
            }
            else
            {
                if (wasOn)
                    Release();
                depth = Mathf.Max(0f, depth - recover * dt);
            }
            wasOn = on;

            if (depth >= killDepth)
            {
                PixelBurst.Spawn(new Vector2(player.transform.position.x, surfaceY + 0.1f), sandColor, 10, 3f, 0.5f);
                depth = killDepth;
                if (LevelManager.Current != null)
                    LevelManager.Current.PlayerFell();
                return;
            }
            floor.MovePosition(new Vector2(floor.position.x, surfaceY - depth));
        }

        void Release()
        {
            // Kumdan çıkınca hız ve zıplama eski haline döner; zıplarken hava hızı tam kalsın diye hemen.
            player.SpeedMultiplier = 1f;
            player.JumpMultiplier = 1f;
            PixelBurst.Spawn(new Vector2(player.transform.position.x, surfaceY + 0.05f), sandColor, 4, 2.4f, 0.4f);
        }
    }
}
