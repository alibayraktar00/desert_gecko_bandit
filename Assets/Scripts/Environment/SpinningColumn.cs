using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Havada asılı dönen dikey sütun (Akbaba Gölgesi). İki türlü çalışır:
    /// - Yüzüne yapışılınca: kısa titremeden sonra sütun dik ekseni etrafında tam tur (360°) döner; Gila arkasından
    ///   geçerek öbür yüze, AYNI yükseklikte yapışık olarak taşınır. Oradan bir sonraki sütuna atlanır.
    /// - Üstünde durulunca: titrer ve yarım tur (180°) devrilir; çarpışması kalkar, Gila üstünde duramaz, düşer.
    /// Görsel 180° simetrik: devrilme bitince gövde sıfırlanır, görsel çevrilir; çarpışma kutusu hep dik kalır.
    /// </summary>
    public class SpinningColumn : MonoBehaviour
    {
        [SerializeField] Transform body;
        [SerializeField] Collider2D solid;
        [Tooltip("Görselin kökü: merkezi sütunun ortasında")]
        [SerializeField] Transform visual;

        [Tooltip("Yapıştıktan ne kadar sonra döner (sn)")]
        [SerializeField] float clingDelay = 0.5f;
        [Tooltip("Üstüne basıldıktan ne kadar sonra devrilir (sn)")]
        [SerializeField] float standDelay = 0.3f;
        [Tooltip("Tam turun (yapışınca) süresi (sn)")]
        [SerializeField] float turnTime = 0.6f;
        [Tooltip("Devrilmenin (üstünde durunca) süresi (sn)")]
        [SerializeField] float flipTime = 0.5f;
        [Tooltip("Bir dönüşten sonra yeniden dönmeden önce bekleme (sn)")]
        [SerializeField] float repeatDelay = 1.1f;
        [SerializeField] float shakeAmount = 0.05f;

        enum Motion { None, Turn, Flip }

        PlayerController player;
        Collider2D playerCollider;
        SpriteRenderer[] renderers;
        int[] baseOrders;
        Bounds restBounds; // kapalı collider'ın bounds'u boş döner: sütunun yeri başta saklanır
        Vector3 visualRest;
        float triggerTime, elapsed, readyAt;
        Motion motion;
        float flipDirection; // +1 saat yönünün tersi, -1 saat yönü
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
            renderers = visual.GetComponentsInChildren<SpriteRenderer>();
            baseOrders = new int[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
                baseOrders[i] = renderers[i].sortingOrder;
        }

        void Update()
        {
            if (player == null)
                return;
            if (motion == Motion.Turn)
            {
                Turn();
                return;
            }
            if (motion == Motion.Flip)
            {
                Flip();
                return;
            }
            if (!solid.enabled)
            {
                // Devrildikten sonra: Gila sütunun içinden tamamen çıkınca çarpışma geri gelir
                if (playerCollider == null || !playerCollider.bounds.Intersects(restBounds))
                    solid.enabled = true;
                return;
            }

            bool clung = Time.time >= readyAt && ClungToMe();
            bool standing = Time.time >= readyAt && StandingOnMe();
            if (clung || standing)
            {
                triggerTime += Time.deltaTime;
                visual.localPosition = visualRest + (Vector3)(Random.insideUnitCircle * shakeAmount); // dönmek üzere: titrer
                if (standing && triggerTime >= standDelay)
                    BeginFlip();
                else if (clung && triggerTime >= clingDelay)
                    BeginTurn();
            }
            else
            {
                triggerTime = 0f;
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

        bool StandingOnMe()
        {
            if (!player.IsGrounded || playerCollider == null)
                return false;
            Bounds p = playerCollider.bounds;
            return Mathf.Abs(p.min.y - restBounds.max.y) < 0.15f
                && p.max.x > restBounds.min.x && p.min.x < restBounds.max.x;
        }

        // ------------------------------------------------------------ yapışınca: tam tur, öbür yüze aynı yükseklikte

        void BeginTurn()
        {
            motion = Motion.Turn;
            elapsed = 0f;
            triggerTime = 0f;
            visual.localPosition = visualRest;
            carriedWallSide = player.WallSide;
            carryOffset = (Vector2)player.transform.position - (Vector2)transform.position;
            player.Frozen = true;
            solid.enabled = false;
            // Gila sütunun arkasından geçer
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].sortingOrder = 60 + baseOrders[i];
        }

        void Turn()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / turnTime);
            float eased = t * t * (3f - 2f * t);
            // Sütun dik ekseni etrafında tam tur döner (genişliği cos ile daralıp açılır, ortada ters yüzü görünür)
            float c = Mathf.Cos(eased * Mathf.PI * 2f);
            visual.localScale = new Vector3(Mathf.Sign(c) * Mathf.Max(Mathf.Abs(c), 0.12f), 1f, 1f);
            // Gila yarım tur: yüzden yüze, aynı yükseklikte
            player.transform.position = (Vector2)transform.position
                + new Vector2(carryOffset.x * Mathf.Cos(eased * Mathf.PI), carryOffset.y);
            if (t < 1f)
                return;

            motion = Motion.None;
            visual.localScale = Vector3.one;
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].sortingOrder = baseOrders[i];
            solid.enabled = true;
            player.Frozen = false;
            player.ClingTo((Vector2)transform.position + new Vector2(-carryOffset.x, carryOffset.y), -carriedWallSide);
            readyAt = Time.time + repeatDelay;
        }

        // ------------------------------------------------------------ üstünde durunca: devrilir, Gila düşer

        void BeginFlip()
        {
            motion = Motion.Flip;
            elapsed = 0f;
            triggerTime = 0f;
            visual.localPosition = visualRest;
            // Gila'nın durduğu yanın tersine devrilir: onu üstünden atar
            flipDirection = player.transform.position.x < transform.position.x ? 1f : -1f;
            solid.enabled = false;
        }

        void Flip()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / flipTime);
            float eased = t * t * (3f - 2f * t);
            body.localRotation = Quaternion.Euler(0f, 0f, 180f * eased * flipDirection);
            if (t < 1f)
                return;
            motion = Motion.None;
            body.localRotation = Quaternion.identity;
            visual.localRotation *= Quaternion.Euler(0f, 0f, 180f);
            readyAt = Time.time + repeatDelay; // çarpışma, Gila sütunun içinden çıkınca geri gelir (Update)
        }

        void OnDisable()
        {
            if (motion == Motion.Turn && player != null)
                player.Frozen = false;
        }
    }
}
