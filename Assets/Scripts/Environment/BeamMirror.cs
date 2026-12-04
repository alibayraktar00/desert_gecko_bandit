using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Ayağa takılı gümüş ayna. Huzmeyi (<see cref="LightBeam"/>) yüzeyinden yansıtır. Dil (ya da kuyruk) değince
    /// sıradaki açıya döner; açılar tasarımda verilir (çoğunlukla / ve \ arasında). Dönerken huzme de döner.
    /// Sabit aynalar (angles tek açı) çevrilmez, dil seker.
    /// Gila yaklaşınca üstünde "J + dil" ipucu belirir. Plaka çocuk nesnedir: sağ yönü plakanın boyu, yukarısı normali.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class BeamMirror : MonoBehaviour, IDamageable
    {
        [Tooltip("Plakanın yataydan açısı (derece), sırayla dönülür")]
        [SerializeField] float[] angles = { 45f, 135f };
        [SerializeField] int startIndex;
        [SerializeField] Transform plate;
        [SerializeField] float turnTime = 0.16f;
        [SerializeField] AudioClip turnSound;
        [SerializeField] SpriteRenderer hint;
        [SerializeField] float hintRange = 3.2f;

        int index;
        float fromAngle, toAngle, turnT = 1f, hintAlpha;
        Transform playerTransform;

        public Vector2 Normal => plate != null ? (Vector2)plate.up : Vector2.up;
        public bool IsAlive => angles != null && angles.Length > 1 && turnT >= 1f;

        public void Configure(float[] turnAngles, int start, Transform plateTransform)
        {
            angles = turnAngles;
            startIndex = start;
            plate = plateTransform;
        }

        void Awake()
        {
            index = Mathf.Clamp(startIndex, 0, angles.Length - 1);
            fromAngle = toAngle = angles[index];
            Apply(toAngle);
        }

        void Start()
        {
            var player = FindAnyObjectByType<PlayerController>();
            playerTransform = player != null ? player.transform : null;
        }

        /// <summary>Huzmenin plakanın düzlemini kestiği nokta; düzleme paralel gelirse çarpma noktası.</summary>
        public Vector2 ReflectPoint(Vector2 origin, Vector2 dir, Vector2 fallback)
        {
            Vector2 n = Normal;
            float along = Vector2.Dot(dir, n);
            if (Mathf.Abs(along) < 0.05f)
                return fallback;
            float t = Vector2.Dot((Vector2)plate.position - origin, n) / along;
            return t > 0f ? origin + dir * t : fallback;
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (info.Kind != DamageKind.Tongue && info.Kind != DamageKind.Tail)
                return false;
            if (!IsAlive)
            {
                PixelBurst.Spawn(transform.position + Vector3.up * 0.8f, new Color(0.85f, 0.9f, 1f), 3, 2f, 0.25f);
                return false;
            }
            index = (index + 1) % angles.Length;
            fromAngle = toAngle;
            toAngle = angles[index];
            turnT = 0f;
            OneShotSound.Play(turnSound, 0.7f);
            PixelBurst.Spawn(plate.position, new Color(0.85f, 0.95f, 1f), 5, 2.5f, 0.3f);
            return true;
        }

        void Update()
        {
            if (turnT < 1f)
            {
                turnT = Mathf.Min(1f, turnT + Time.deltaTime / Mathf.Max(0.01f, turnTime));
                float eased = 1f - (1f - turnT) * (1f - turnT);
                Apply(Mathf.LerpAngle(fromAngle, toAngle, eased));
            }
            UpdateHint();
        }

        void Apply(float angle)
        {
            if (plate != null)
                plate.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        void UpdateHint()
        {
            if (hint == null || playerTransform == null)
                return;
            bool near = angles.Length > 1 && Vector2.Distance(playerTransform.position, transform.position) < hintRange;
            hintAlpha = Mathf.MoveTowards(hintAlpha, near ? 1f : 0f, Time.deltaTime * 4f);
            Color c = hint.color;
            c.a = hintAlpha;
            hint.color = c;
            hint.enabled = hintAlpha > 0.01f;
        }
    }
}
