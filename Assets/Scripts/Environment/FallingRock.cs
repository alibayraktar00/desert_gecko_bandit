using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Tavandan sarkan kaya: oyuncu altına gelince titrer ve düşer, zemine çarpınca parçalanır,
    /// değdiği oyuncunun canını yakar. Bir süre sonra aynı yerde yeniden belirir.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class FallingRock : MonoBehaviour
    {
        enum Phase { Hanging, Shaking, Falling, Floating, Sinking, Gone }

        [SerializeField] float triggerHalfWidth = 1.2f;
        [SerializeField] float triggerDepth = 12f;
        [SerializeField] float shakeTime = 0.4f;
        [SerializeField] float shakeAmount = 0.05f;
        [SerializeField] float gravity = 26f;
        [SerializeField] float regrowTime = 3f;
        [SerializeField] int damage = 1;
        [SerializeField] float killY = -14f;
        [SerializeField] Vector2 hitSize = new Vector2(0.6f, 0.9f);
        [SerializeField] Color burstColor = new Color32(0x6E, 0x44, 0x30, 0xFF);

        // Kor taşı: lav gölünün üstündeki sarkıt lavda parçalanmaz, ucu saplanıp yüzer ve bir süre basılacak taş olur.
        // Isındıkça kızarır (kalan süre rengiyle okunur), sonra titreyip erir.
        [Header("Kor taşı (lavda yüzer)")]
        [SerializeField] bool floatsOnLava;
        [SerializeField] float lavaY;
        [SerializeField] float floatTime = 4f;
        [SerializeField] float meltWarning = 0.8f;
        [SerializeField] float sinkTime = 0.6f;
        [SerializeField] float aboveLava = 0.5f; // yüzerken tepesinin lavdan yüksekliği
        [SerializeField] Color hotColor = new Color(1f, 0.45f, 0.15f);

        public bool IsFalling => phase == Phase.Falling;

        SpriteRenderer sr;
        PlayerHealth player;
        Vector3 home;
        Phase phase;
        float phaseEnds, speed;
        bool hitPlayer;
        readonly Collider2D[] hits = new Collider2D[1];
        Collider2D raft;
        int hangingOrder;
        Color hangingColor;

        /// <summary>Lav gölünün üstündeki sarkıt: lava düşünce floatTime boyunca basılan tek yönlü taş olur.</summary>
        public void ConfigureFloat(float lavaSurfaceY, float seconds, float triggerWidth)
        {
            floatsOnLava = true;
            lavaY = lavaSurfaceY;
            floatTime = seconds;
            triggerHalfWidth = triggerWidth;
        }

        // Göçük: kaya kendi kendine düşmez, CaveIn sırası gelince Drop() ile düşürür; oyuncu yeniden doğana kadar yerine dönmez.
        [SerializeField] bool manual;

        /// <summary>Kaya yalnız Drop() ile düşer (göçük sırası).</summary>
        public void MakeManual() => manual = true;

        /// <summary>Asılıysa titretip düşürür.</summary>
        public void Drop()
        {
            if (phase != Phase.Hanging)
                return;
            phase = Phase.Shaking;
            phaseEnds = Time.time + shakeTime;
        }

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            home = transform.position;
            hangingOrder = sr.sortingOrder;
            hangingColor = sr.color;
            PlayerHealth.PlayerRespawned += Rehang;
            if (floatsOnLava)
                raft = BuildRaft();
        }

        // Taşın tepesinde ince, tek yönlü zemin: alttan zıplayınca geçilir, üstüne basılır.
        Collider2D BuildRaft()
        {
            var go = new GameObject("KorTasi");
            go.transform.SetParent(transform, false);
            int ground = LayerMask.NameToLayer(GameLayers.Ground);
            if (ground >= 0)
                go.layer = ground;
            float width = sr.sprite != null ? sr.sprite.bounds.size.x * 0.85f : 1f;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(width, 0.3f);
            box.offset = new Vector2(sr.sprite != null ? sr.sprite.bounds.center.x : 0f, -0.15f);
            box.usedByEffector = true;
            var effector = go.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.surfaceArc = 160f;
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            box.enabled = false;
            return box;
        }

        void OnDestroy()
        {
            PlayerHealth.PlayerRespawned -= Rehang;
        }

        void Start()
        {
            player = FindAnyObjectByType<PlayerHealth>();
        }

        void Update()
        {
            switch (phase)
            {
                case Phase.Hanging:
                    if (!manual && player != null && player.IsAlive && PlayerBelow())
                    {
                        phase = Phase.Shaking;
                        phaseEnds = Time.time + shakeTime;
                    }
                    break;
                case Phase.Shaking:
                    transform.position = home + Vector3.right * (Mathf.Sin(Time.time * 60f) * shakeAmount);
                    if (Time.time >= phaseEnds)
                    {
                        transform.position = home;
                        phase = Phase.Falling;
                        speed = 0f;
                        hitPlayer = false;
                    }
                    break;
                case Phase.Falling:
                    Fall();
                    break;
                case Phase.Floating:
                    Float();
                    break;
                case Phase.Sinking:
                    Sink();
                    break;
                case Phase.Gone:
                    if (!manual && Time.time >= phaseEnds) // göçük kayası oyuncu doğunca geri gelir (Rehang)
                        Rehang();
                    break;
            }
        }

        bool PlayerBelow()
        {
            Vector2 delta = player.transform.position - home;
            return Mathf.Abs(delta.x) <= triggerHalfWidth && delta.y < 0f && delta.y >= -triggerDepth;
        }

        void Fall()
        {
            speed += gravity * Time.deltaTime;
            float step = speed * Time.deltaTime;
            Vector2 tip = transform.position;
            float tipOffset = sr.sprite != null ? sr.sprite.bounds.size.y : 1f;
            RaycastHit2D ground = Physics2D.Raycast(tip + Vector2.down * tipOffset, Vector2.down, step, GameLayers.GroundMask);
            transform.position += Vector3.down * step;

            if (!hitPlayer)
            {
                var filter = new ContactFilter2D { useLayerMask = true, layerMask = GameLayers.PlayerMask, useTriggers = false };
                Vector2 center = (Vector2)transform.position + Vector2.down * (tipOffset / 2f);
                if (Physics2D.OverlapBox(center, hitSize, 0f, filter, hits) > 0)
                {
                    hitPlayer = true;
                    var health = hits[0].GetComponentInParent<PlayerHealth>();
                    if (health != null)
                        health.TakeDamage(damage, new Vector2(health.transform.position.x >= transform.position.x ? 1f : -1f, 0f));
                }
            }

            if (floatsOnLava && transform.position.y <= lavaY + aboveLava)
            {
                Plunge();
                return;
            }
            if (ground || transform.position.y < killY)
                Shatter();
        }

        // Ucu lava saplanır: sıçrama, taş lavın yüzeyinin arkasına geçer (ucu lavın içinde görünür), tepesi basılır olur.
        void Plunge()
        {
            transform.position = new Vector3(home.x, lavaY + aboveLava, home.z - 0.05f);
            PixelBurst.Spawn(new Vector2(home.x, lavaY + 0.2f), hotColor, 12, 5f, 0.5f);
            sr.sortingOrder = -26; // lav yüzeyinin (-25) arkasında: dalgalar ucunu örter, tepesi lavdan çıkar.
            // Gövdenin derinlik gölgesi de -26: z biraz kameraya yakın, taş gölgenin önünde kalsın.
            phase = Phase.Floating;
            phaseEnds = Time.time + floatTime;
            if (raft != null)
                raft.enabled = true;
        }

        void Float()
        {
            float left = phaseEnds - Time.time;
            // Isındıkça kızarır: oyuncu ne kadar vakti kaldığını renkten okur.
            float heat = 1f - Mathf.Clamp01(left / floatTime);
            sr.color = Color.Lerp(hangingColor, hotColor, heat * heat);
            float shake = left < meltWarning ? Mathf.Sin(Time.time * 70f) * 0.04f : 0f;
            transform.position = new Vector3(home.x + shake, lavaY + aboveLava, home.z - 0.05f);
            if (left <= 0f)
            {
                phase = Phase.Sinking;
                phaseEnds = Time.time + sinkTime;
                if (raft != null)
                    raft.enabled = false;
            }
        }

        void Sink()
        {
            transform.position += Vector3.down * (2.5f / sinkTime * Time.deltaTime);
            if (Time.time >= phaseEnds)
            {
                PixelBurst.Spawn(new Vector2(home.x, lavaY + 0.2f), hotColor, 6, 3f, 0.4f);
                sr.enabled = false;
                phase = Phase.Gone;
                phaseEnds = Time.time + regrowTime;
            }
        }

        void Shatter()
        {
            PixelBurst.Spawn((Vector2)transform.position + Vector2.down * 0.6f, burstColor, 10, 4f, 0.45f);
            sr.enabled = false;
            phase = Phase.Gone;
            phaseEnds = Time.time + regrowTime;
        }

        void Rehang()
        {
            phase = Phase.Hanging;
            transform.position = home;
            sr.enabled = true;
            sr.sortingOrder = hangingOrder;
            sr.color = hangingColor;
            if (raft != null)
                raft.enabled = false;
        }
    }
}
