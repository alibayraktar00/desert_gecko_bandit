using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Maden halat hattı: iki kazık arasında gergin, aşağı inen halat. Havadaki Gila halata değince kuyruğunu
    /// kanca gibi takar (kuyruğu yerindeyse) ve halat boyunca giderek hızlanarak kayar. Space ile zıplayarak,
    /// S ile düşerek bırakır; ucuna gelince hızıyla savrulur (uçtan hemen sonra basılan Space yine tam zıplar).
    /// Makara yok: kancayı kuyruğun kendisi yapar. Kayarken kuyruğun halata sürtündüğü yerden kıvılcım ve toz saçılır.
    ///
    /// Takılma payı: halat, Gila'nın belinin üstünde ve kancanın biraz üstüne kadar bir bantta kalırsa takılır.
    /// Yerde dururken takılmaz (istasyonda kendiliğinden kaymasın): kenardan atlayınca ya da yürüyünce takılır.
    /// </summary>
    public class Zipline : MonoBehaviour
    {
        /// <summary>Gila'nın pivotundan (ayakları) kuyruk kancasına yükseklik.</summary>
        public const float HookHeight = 1.25f; // gila_asili karesinde halatın kuyruktan geçtiği satır (tools/gemini_halat_isle.py HOOK_PX)
        const float LatchBelowHook = 0.95f, LatchAboveHook = 0.45f; // halat bu bantta kalırsa takılır

        [SerializeField] Vector2 start, end;
        [SerializeField] float minSpeed = 4f;
        [SerializeField] float maxSpeed = 11f;
        [Tooltip("Eğimin dikliğiyle artan ivme (dik halat daha çabuk hızlanır)")]
        [SerializeField] float slopeAcceleration = 14f;
        [SerializeField] float baseAcceleration = 1.5f;
        [SerializeField] AudioClip latchSound;
        [SerializeField] Color sparkColor = new Color32(0xFF, 0xD8, 0x5A, 0xFF);

        PlayerController rider;
        static PlayerController player;
        float nextSparkAt;

        public Vector2 Start => start;
        public Vector2 End => end;
        public Vector2 Direction => (end - start).normalized;
        public float Length => Vector2.Distance(start, end);
        public float MinSpeed => minSpeed;
        public float MaxSpeed => maxSpeed;
        public float Acceleration => baseAcceleration + slopeAcceleration * Mathf.Max(0f, -Direction.y);

        public Vector2 PointAt(float distance) => start + Direction * Mathf.Clamp(distance, 0f, Length);

        /// <summary>Editörde bir kez kurulur. a ve b kanca noktaları; inen ucu kendisi bulur.</summary>
        public void Configure(Vector2 a, Vector2 b, AudioClip latch)
        {
            start = a.y >= b.y ? a : b;
            end = a.y >= b.y ? b : a;
            latchSound = latch;
        }

        void FixedUpdate()
        {
            if (player == null)
                player = FindAnyObjectByType<PlayerController>();
            if (player == null || player.IsRiding || player.IsGrounded || !player.HasTail)
                return;

            Vector2 feet = player.transform.position;
            float x0 = Mathf.Min(start.x, end.x), x1 = Mathf.Max(start.x, end.x);
            if (feet.x < x0 || feet.x > x1 || Mathf.Abs(end.x - start.x) < 0.01f)
                return;
            float t = (feet.x - start.x) / (end.x - start.x);
            float ropeY = Mathf.Lerp(start.y, end.y, t);
            float hookY = feet.y + HookHeight;
            if (ropeY < hookY - LatchBelowHook || ropeY > hookY + LatchAboveHook)
                return;
            // Halatın en ucunda takılmak anlamsız: hemen savrulurdu.
            float distance = t * Length;
            if (distance > Length - 0.3f)
                return;
            player.TryBeginRide(this, distance);
        }

        /// <summary>PlayerController takılınca çağırır.</summary>
        public void NotifyLatched(PlayerController who)
        {
            rider = who;
            OneShotSound.Play(latchSound, 0.7f);
            Vector2 hook = (Vector2)who.transform.position + Vector2.up * HookHeight;
            PixelBurst.Spawn(hook, sparkColor, 5, 2.5f, 0.25f);
        }

        /// <summary>PlayerController bırakınca çağırır.</summary>
        public void NotifyReleased(PlayerController who)
        {
            if (rider != who)
                return;
            rider = null;
        }

        void LateUpdate()
        {
            if (rider == null || Time.time < nextSparkAt)
                return;
            // Kuyruğun halata sürtündüğü yer: ara ara kıvılcım ve halat tozu
            nextSparkAt = Time.time + Random.Range(0.07f, 0.15f);
            Vector2 hook = (Vector2)rider.transform.position + Vector2.up * HookHeight;
            float t = Mathf.Clamp01(Vector2.Dot(hook - start, Direction) / Length);
            Vector2 at = Vector2.Lerp(start, end, t);
            PixelBurst.Spawn(at, Random.value < 0.5f ? sparkColor : RopeDust, 1, 1.6f, 0.2f);
        }

        static readonly Color RopeDust = new Color32(0xB0, 0x8A, 0x5A, 0xFF);

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f);
            Gizmos.DrawLine(start, end);
            Gizmos.DrawWireSphere(start, 0.15f);
        }
    }
}
