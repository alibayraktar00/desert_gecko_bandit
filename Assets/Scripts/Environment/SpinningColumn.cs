using System.Collections.Generic;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Havada asılı dönen dikey sütun (Akbaba Gölgesi). İki türlü çalışır:
    /// - Yüzüne yapışılınca: kısa titremeden sonra sütun dik ekseni etrafında yarım tur (180°) döner; Gila yüzeye
    ///   sarılı, önden (sırtı bize dönük, tools/gila_tur_isle.py) geçerek öbür yüze, AYNI yükseklikte yapışık olarak taşınır. Oradan bir sonraki sütuna atlanır.
    /// - Üstünde durulunca: titrer ve yarım tur (180°) devrilir; çarpışması kalkar, Gila üstünde duramaz, düşer.
    /// Dönüş, silindire sarılı hazır karelerle oynar (tools/donen_sutun_tur_yap.py): oyma yüzeyde kayar, siluet daralmaz.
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
        [Tooltip("Yarım turun (yapışınca) süresi (sn)")]
        [SerializeField] float turnTime = 0.8f;
        [Tooltip("Devrilmenin (üstünde durunca) süresi (sn)")]
        [SerializeField] float flipTime = 0.5f;
        [Tooltip("Bir dönüşten sonra yeniden dönmeden önce bekleme (sn)")]
        [SerializeField] float repeatDelay = 1.1f;
        [SerializeField] float shakeAmount = 0.05f;

        const int TurnFrames = 32; // tools/donen_sutun_tur_yap.py KARE ile aynı
        static readonly Dictionary<Sprite, Sprite[]> frameCache = new Dictionary<Sprite, Sprite[]>();

        enum Motion { None, Turn, Flip }

        PlayerController player;
        Collider2D playerCollider;
        SpriteRenderer[] renderers;
        PlayerVisual playerVisual;
        TailAttack playerTail;
        // Gila'nın yandan sırta dönen pozları (30°, 60°, tam sırt) ve kuyruksuz halleri
        readonly Sprite[] backPoses = new Sprite[3], backPosesNoTail = new Sprite[3];
        // Yuvarlak sütuna sarılarak tırmanma kareleri (tools/gila_direk_isle.py): yalnız bu sütunlarda düz duvar kareleri yerine
        readonly Sprite[] climbFrames = new Sprite[ClimbFrameCount], climbFramesNoTail = new Sprite[ClimbFrameCount];
        const int ClimbFrameCount = 4;
        static SpinningColumn climbed; // Gila'nın o an sarıldığı sütun (kareleri yalnız o geri alır)
        SpriteRenderer stone;
        Sprite restSprite;
        Sprite[] turnFrames; // boşsa (karesi olmayan görsel) sütun dönerken düz durur
        bool turnReversed;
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
            {
                playerCollider = player.GetComponent<Collider2D>();
                playerVisual = player.GetComponentInChildren<PlayerVisual>();
                playerTail = player.GetComponentInChildren<TailAttack>();
            }
            for (int i = 0; i < backPoses.Length; i++)
            {
                backPoses[i] = Resources.Load<Sprite>("gila_tur_" + (i + 1));
                backPosesNoTail[i] = Resources.Load<Sprite>("gila_tur_" + (i + 1) + "_k0");
            }
            for (int i = 0; i < ClimbFrameCount; i++)
            {
                climbFrames[i] = Resources.Load<Sprite>("gila_direk_" + i);
                climbFramesNoTail[i] = Resources.Load<Sprite>("gila_direk_" + i + "_k0");
            }
            renderers = visual.GetComponentsInChildren<SpriteRenderer>();
            // Çarpışma genişliği görselden gelir (LevelBuilder.SpinColumn ile aynı oran): sütun inceltilince sahne eskimez
            if (solid is BoxCollider2D box && renderers.Length > 0 && renderers[0].sprite != null)
            {
                box.size = new Vector2(renderers[0].sprite.bounds.size.x * 0.8f, box.size.y);
                Physics2D.SyncTransforms();
            }
            restBounds = solid.bounds;
            visualRest = visual.localPosition;
            if (renderers.Length > 0)
            {
                stone = renderers[0];
                restSprite = stone.sprite;
                turnFrames = LoadTurnFrames(restSprite);
            }
        }

        /// <summary>Resources/(görsel adı)_tur şeridini karelere böler; kareler duran görselle aynı boyda ve pivotta.</summary>
        static Sprite[] LoadTurnFrames(Sprite rest)
        {
            if (rest == null)
                return null;
            if (frameCache.TryGetValue(rest, out Sprite[] cached) && cached != null && cached[0] != null)
                return cached;
            var strip = Resources.Load<Texture2D>(rest.texture.name + "_tur");
            if (strip == null)
                return null;
            float width = strip.width / (float)TurnFrames;
            var pivot = new Vector2(rest.pivot.x / rest.rect.width, rest.pivot.y / rest.rect.height);
            var frames = new Sprite[TurnFrames];
            for (int i = 0; i < TurnFrames; i++)
                frames[i] = Sprite.Create(strip, new Rect(i * width, 0f, width, strip.height), pivot,
                    rest.pixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.zero, false);
            frameCache[rest] = frames;
            return frames;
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
            UseClimbFrames(motion == Motion.None && ClungToMe());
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

        /// <summary>Gila bu sütuna sarılıyken duvar kareleri yerine sarılma kareleri oynar.</summary>
        void UseClimbFrames(bool on)
        {
            if (playerVisual == null || climbFrames[0] == null || on == (climbed == this))
                return;
            if (on)
                playerVisual.SetWallFrames(climbFrames, climbFramesNoTail);
            else
                playerVisual.ClearWallFrames();
            climbed = on ? this : null;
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
            // Şeritte yüzey sağdan sola akar: sağdaki Gila önden sola geçerken doğru yön budur.
            // Soldan başlıyorsa, ya da sütun baş aşağı duruyorsa ters oynar.
            bool upsideDown = Vector3.Dot(visual.up, Vector3.up) < 0f;
            turnReversed = (carryOffset.x < 0f) != upsideDown;
            player.Frozen = true;
            solid.enabled = false;
        }

        void Turn()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / turnTime);
            float eased = t * t * (3f - 2f * t);
            if (turnFrames != null)
            {
                // Ön ve arka yüz aynı: yarım turun sonu yine kare 0
                int frame = Mathf.RoundToInt(eased * TurnFrames) % TurnFrames;
                stone.sprite = turnFrames[turnReversed ? (TurnFrames - frame) % TurnFrames : frame];
            }
            ShowBack(eased * 180f);
            // Gila yarım tur: yüzden yüze, aynı yükseklikte
            player.transform.position = (Vector2)transform.position
                + new Vector2(carryOffset.x * Mathf.Cos(eased * Mathf.PI), carryOffset.y);
            if (t < 1f)
                return;

            motion = Motion.None;
            if (stone != null)
                stone.sprite = restSprite;
            if (playerVisual != null)
                playerVisual.ClearPose();
            solid.enabled = true;
            player.Frozen = false;
            player.ClingTo((Vector2)transform.position + new Vector2(-carryOffset.x, carryOffset.y), -carriedWallSide);
            readyAt = Time.time + repeatDelay;
        }

        /// <summary>Sütuna sarılı Gila'nın o açıdaki pozu: 0° yandan, 90° tam sırttan, sonrası aynalanmış.</summary>
        void ShowBack(float angle)
        {
            bool mirrored = angle > 105f; // sırt karesi ortada biraz kalır
            player.Face(mirrored ? -carriedWallSide : carriedWallSide);
            if (playerVisual == null)
                return;
            float fromSide = mirrored ? 180f - angle : angle;
            int pose = fromSide < 15f ? -1 : fromSide < 45f ? 0 : fromSide < 75f ? 1 : 2;
            bool hasTail = playerTail == null || playerTail.TailGrowth >= 1f;
            Sprite sprite = pose < 0 ? null : (hasTail ? backPoses : backPosesNoTail)[pose];
            if (sprite != null)
                playerVisual.SetPose(sprite);
            else
                playerVisual.ClearPose(); // yandan: duvara tutunma karesi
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
            UseClimbFrames(false);
            if (motion != Motion.Turn)
                return;
            if (player != null)
                player.Frozen = false;
            if (playerVisual != null)
                playerVisual.ClearPose();
        }
    }
}
