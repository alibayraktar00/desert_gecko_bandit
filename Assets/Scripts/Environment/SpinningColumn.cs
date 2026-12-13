using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Havada asılı dönen dikey sütun (Akbaba Gölgesi). Gila yüzüne yapışınca kısa bir titremeden sonra
    /// sütun yarım tur döner ve onu tepesinin üstünden öbür yüzüne taşır; oradan bir sonraki sütuna atlanır.
    /// Hâlâ yapışık kalırsa bir süre sonra yine döner.
    /// Görsel 180° simetrik: tur bitince gövde sıfırlanır, görsel çevrilir; çarpışma kutusu hep dik kalır.
    /// </summary>
    public class SpinningColumn : MonoBehaviour
    {
        [SerializeField] Transform body;
        [SerializeField] Collider2D solid;
        [Tooltip("Görselin kökü: merkezi sütunun ortasında")]
        [SerializeField] Transform visual;

        [Tooltip("Yapıştıktan ne kadar sonra döner (sn)")]
        [SerializeField] float clingDelay = 0.5f;
        [Tooltip("Yarım turun süresi (sn)")]
        [SerializeField] float spinTime = 0.55f;
        [Tooltip("Bir turdan sonra, hâlâ yapışıksa yeniden dönmeden önce bekleme (sn)")]
        [SerializeField] float repeatDelay = 1.1f;
        [SerializeField] float shakeAmount = 0.05f;

        PlayerController player;
        Collider2D playerCollider;
        Bounds restBounds; // kapalı collider'ın bounds'u boş döner: sütunun yeri başta saklanır
        Vector3 visualRest;
        float clingTime, spinElapsed, readyAt;
        bool spinning;
        float spinDirection; // +1 saat yönünün tersi, -1 saat yönü
        Vector2 carryOffset;
        int carriedWallSide;

        public void Configure(Transform bodyTransform, Collider2D solidCollider, Transform visualRoot)
        {
            body = bodyTransform;
            solid = solidCollider;
            visual = visualRoot;
        }

        void Start()
        {
            player = FindAnyObjectByType<PlayerController>();
            if (player != null)
                playerCollider = player.GetComponent<Collider2D>();
            restBounds = solid.bounds;
            visualRest = visual.localPosition;
        }

        void Update()
        {
            if (player == null)
                return;
            if (spinning)
            {
                Spin();
                return;
            }

            if (Time.time >= readyAt && ClungToMe())
            {
                clingTime += Time.deltaTime;
                visual.localPosition = visualRest + (Vector3)(Random.insideUnitCircle * shakeAmount); // dönmek üzere: titrer
                if (clingTime >= clingDelay)
                    BeginSpin();
            }
            else
            {
                clingTime = 0f;
                visual.localPosition = visualRest;
            }
        }

        bool ClungToMe()
        {
            if (!player.IsClinging || playerCollider == null)
                return false;
            Bounds p = playerCollider.bounds;
            p.Expand(new Vector3(0.2f, 0f, 0f));
            int side = restBounds.center.x > p.center.x ? 1 : -1; // sütun Gila'nın hangi yanında
            return player.WallSide == side && p.Intersects(restBounds);
        }

        void BeginSpin()
        {
            spinning = true;
            spinElapsed = 0f;
            clingTime = 0f;
            visual.localPosition = visualRest;
            carriedWallSide = player.WallSide;
            carryOffset = (Vector2)player.transform.position - (Vector2)transform.position;
            // Soldaki Gila saat yönünde, sağdaki tersine taşınır: ikisinde de sütunun tepesinden geçer.
            spinDirection = carryOffset.x < 0f ? -1f : 1f;
            player.Frozen = true;
            solid.enabled = false;
        }

        void Spin()
        {
            spinElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(spinElapsed / spinTime);
            float eased = t * t * (3f - 2f * t);
            float angle = 180f * eased * spinDirection;
            body.localRotation = Quaternion.Euler(0f, 0f, angle);
            Vector2 at = (Vector2)transform.position + (Vector2)(Quaternion.Euler(0f, 0f, angle) * carryOffset);
            player.transform.position = at;
            if (t < 1f)
                return;

            // Tur bitti: gövde dik, görsel ters (simetrik olduğu için aynı görünür), Gila öbür yüzde yapışık.
            spinning = false;
            body.localRotation = Quaternion.identity;
            visual.localRotation *= Quaternion.Euler(0f, 0f, 180f);
            solid.enabled = true;
            player.Frozen = false;
            player.ClingTo((Vector2)transform.position - carryOffset, -carriedWallSide);
            readyAt = Time.time + repeatDelay;
        }

        void OnDisable()
        {
            if (spinning && player != null)
                player.Frozen = false;
        }
    }
}
