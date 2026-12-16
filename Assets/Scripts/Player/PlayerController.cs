using System;
using DesertGecko.Environment;
using UnityEngine;

namespace DesertGecko.Player
{
    /// <summary>
    /// Gila'nın hareketi: koşma, zıplama + çift zıplama (kuyruk itişi), süzülme,
    /// duvara yapışma / tırmanma / duvar zıplaması, eğimli çatılarda çapraz yürüme.
    /// Girdi Update'te okunur, fizik FixedUpdate'te uygulanır.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(PlayerInputReader))]
    public class PlayerController : MonoBehaviour
    {
        public enum MoveState { Grounded, Airborne, WallCling, Gliding, Swinging, Riding, Swimming, ClimbingOut }

        [Header("Koşma")]
        [SerializeField] float runSpeed = 5.5f;
        [SerializeField] float groundAcceleration = 60f;
        [SerializeField] float groundDeceleration = 75f;
        [SerializeField] float airAcceleration = 40f;
        [SerializeField] float airDeceleration = 25f;

        [Header("Zıplama")]
        [SerializeField] float jumpHeight = 2.8f;
        [SerializeField] float doubleJumpHeight = 2.2f;
        [Tooltip("Kuyruk fırlatılmışken (yeniden çıkana kadar) çift zıplama yüksekliği")]
        [SerializeField] float weakDoubleJumpHeight = 0.9f;
        [SerializeField] float coyoteTime = 0.1f;
        [SerializeField] float jumpBufferTime = 0.12f;

        [Header("Yerçekimi")]
        [SerializeField] float baseGravityScale = 3.5f;
        [SerializeField] float fallGravityMultiplier = 1.6f;
        [Tooltip("Zıplama tuşu erken bırakılınca yükselişi kesen çarpan")]
        [SerializeField] float jumpCutGravityMultiplier = 2.4f;
        [SerializeField] float maxFallSpeed = 14f;

        [Header("Süzülme")]
        [SerializeField] float glideFallSpeed = 1.8f;
        [SerializeField] float glideHorizontalSpeed = 4.5f;

        [Header("Yüzme")]
        [SerializeField] float swimSpeed = 3.6f;
        [Tooltip("Suyun içinde Space: yukarı kulaç hızı")]
        [SerializeField] float swimStroke = 4.5f;
        [Tooltip("Tuşa basılmazken yüzeye doğru yükselme hızı")]
        [SerializeField] float swimBuoyancy = 2.4f;
        [Tooltip("Sudaki hızın hedefe yaklaşma hızı (birim/sn²): kulaç yavaşça söner")]
        [SerializeField] float swimDrag = 12f;
        [Tooltip("Gövdenin ortası yüzeyin bu kadar altında durur: sırt ve baş su yüzeyinde")]
        [SerializeField] float surfaceDepth = 0.08f;
        [Tooltip("Kıyıya doğru yüzerken kıyının üstü yüzeyden en çok bu kadar yüksekse tırmanıp çıkar")]
        [SerializeField] float climbOutReach = 1.3f;
        [SerializeField] float climbOutTime = 1.1f;

        [Header("Duvar")]
        [SerializeField] float wallClimbSpeed = 2.5f;
        [Tooltip("Yapışmak için duvarın ayakların bu kadar üstüne uzanması gerekir")]
        [SerializeField] float minClingHeight = 1.1f;
        [Tooltip("Yön tuşuna basılmıyorken duvardan kayma hızı (0 = tam yapışır)")]
        [SerializeField] float wallSlideSpeed = 0f;
        [SerializeField] Vector2 wallJumpVelocity = new Vector2(7f, 13f);
        [SerializeField] float wallJumpControlLock = 0.18f;
        [Tooltip("Duvarın tepesine tırmanınca kenara çıkmak için verilen itiş")]
        [SerializeField] Vector2 ledgeHopVelocity = new Vector2(3f, 7f);
        [SerializeField] float wallRegrabDelay = 0.15f;

        [Header("Dille sallanma")]
        [SerializeField] float swingAcceleration = 24f;
        [SerializeField] float maxSwingSpeed = 11.5f;
        [SerializeField] float swingReelSpeed = 8f;
        [Tooltip("Bırakınca savrulmaya eklenen hız")]
        [SerializeField] Vector2 swingReleaseBoost = new Vector2(0.8f, 3f);
        [SerializeField] Vector2 swingAttachOffset = new Vector2(0f, 0.6f);

        [Header("Halat hattı (kuyrukla kayma)")]
        [Tooltip("Halattan zıplayınca verilen yükseklik (yerden zıplamayla aynı); ardından çift zıplama da kalır")]
        [SerializeField] float rideReleaseJumpHeight = 2.8f;
        [Tooltip("Bırakılan halata bu süre geri takılınmaz")]
        [SerializeField] float rideRelatchDelay = 0.35f;
        [Header("Algılama")]
        [SerializeField] LayerMask groundMask;
        [SerializeField] float probeDepth = 0.06f;

        [Header("Tek yönlü platform")]
        [Tooltip("Aşağı + zıplama ile tek yönlü platformdan inerken çarpışmanın kapalı kaldığı süre")]
        [SerializeField] float dropThroughTime = 0.3f;
        [Tooltip("Platformdan inerken verilen aşağı hız: süzülmeyle platformun içinde asılı kalınmasın")]
        [SerializeField] float dropThroughKick = 3f;

        [Header("Kayan kum")]
        [Tooltip("Kayarken yön tuşunun kayma hızına ekleyip çıkardığı")]
        [SerializeField] float slideSteer = 2.5f;

        /// <summary>Sıcaklık sistemi bunu ayarlar (sıcakta &gt; 1, soğukta &lt; 1).</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>Soğukta zıplama kısalır.</summary>
        public float JumpMultiplier { get; set; } = 1f;

        /// <summary>Kuyruk fırlatılınca false olur. Kuyruk yokken çift zıplama zayıflar ve süzülme olmaz.</summary>
        public bool HasTail { get; set; } = true;

        /// <summary>Zemin sayılmayan çarpışma (açık kapağın deliği: yol zemini tek parça, delikte yok sayılır).</summary>
        public Collider2D IgnoredGround { get; set; }

        /// <summary>Saldırı gibi durumlarda hareketi geçici olarak kilitlemek için.</summary>
        public bool MovementLocked { get; set; }

        public MoveState State { get; private set; } = MoveState.Airborne;
        public int FacingDirection { get; private set; } = 1;
        public Vector2 Velocity => body.linearVelocity;
        // Altındaki hareketli platforma göre hız: platformla taşınırken oyuncu "duruyor" sayılır (animasyon için).
        public Vector2 LocalVelocity => body.linearVelocity - new Vector2(CarrierSpeedX, 0f);
        public bool IsGrounded => State == MoveState.Grounded;
        public bool IsSwinging => State == MoveState.Swinging;
        public Transform SwingAnchor => swingAnchor;
        public bool IsRiding => State == MoveState.Riding;
        public bool IsClinging => State == MoveState.WallCling;
        public bool IsSwimming => State == MoveState.Swimming;
        public bool IsClimbingOut => State == MoveState.ClimbingOut;
        /// <summary>Sudan çıkışın ilerleyişi (0..1): görsel karesi buna göre seçilir.</summary>
        public float ClimbOutProgress => State == MoveState.ClimbingOut ? Mathf.Clamp01((Time.time - climbStart) / climbOutTime) : 0f;
        /// <summary>Yapışılan duvarın yönü: -1 sol, 1 sağ, 0 yok.</summary>
        public int WallSide => wallContact;
        /// <summary>Kayan kum yamacında kayıyor.</summary>
        public bool IsSliding => State == MoveState.Grounded && standingSlope != null && standingSlope.SlideSpeed > 0f;
        /// <summary>Kuyruğun takılı olduğu halat (kayarken); yoksa null.</summary>
        public Zipline RideLine => rideLine;

        public event Action Jumped;
        public event Action DoubleJumped;
        public event Action WallJumped;
        public event Action Landed;

        Rigidbody2D body;
        BoxCollider2D box;
        PlayerInputReader input;

        bool groundContact;
        int wallContact;          // -1 sol, 1 sağ, 0 yok
        float lastGroundedTime = float.NegativeInfinity;
        float lastJumpPressTime = float.NegativeInfinity;
        float controlLockUntil;
        float wallRegrabAllowedAt;
        int airJumpsLeft;
        bool jumpCut;
        bool rising;

        const float ThermalAcceleration = 30f;
        const float CarrierRiseSlack = 0.5f;
        const float SurfaceSkin = 0.015f; // fizik motorunun yüzey payı: bitişik katı kata sürtünüp takılmasın
        bool solidUnderfoot;
        Collider2D standingOneWay; // üstünde durulan tek yönlü platform
        Collider2D droppedThrough; // aşağı inerken çarpışması kapatılan platform
        float dropThroughUntil;
        RoofSlope standingSlope; // üstünde yürünen eğim (çatı, merdiven)
        float slopeSurfaceY;
        RoofSlope droppedSlope;
        float droppedSlopeUntil;
        const float SlopeSnapAbove = 0.2f, SlopeSnapBelow = 0.35f; // inişte bir adımlık iniş, düşüşte bir adımlık düşüş payı

        float thermalUntil, thermalSpeed;
        float waterUntil, waterSurface;
        float climbStart;
        Vector2 climbFrom, climbTo, climbFromStart;

        Transform swingAnchor;
        float swingLength, swingTargetLength;
        Vector2 swingVelocity;
        bool carryMomentum; // savrulma hızı havada koşu hızına düşürülmesin

        Zipline rideLine, lastRideLine;
        float rideDistance, rideSpeed, rideReleasedAt = float.NegativeInfinity;

        readonly Collider2D[] probeHits = new Collider2D[8];
        readonly RaycastHit2D[] castHits = new RaycastHit2D[8];

        void Reset()
        {
            groundMask = LayerMask.GetMask("Ground");
        }

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            box = GetComponent<BoxCollider2D>();
            input = GetComponent<PlayerInputReader>();
            if (groundMask == 0)
                groundMask = LayerMask.GetMask("Ground"); // koddan eklenince (testler) Reset çalışmaz

            body.gravityScale = baseGravityScale;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            // Uyuyan gövde, hareket eden trigger'ları (düşen kristal, süzülen böcek) fark etmez.
            body.sleepMode = RigidbodySleepMode2D.NeverSleep;
        }

        void Update()
        {
            if (input.ConsumeJump())
                lastJumpPressTime = Time.time;

            float x = input.Move.x;
            if (State != MoveState.WallCling && !MovementLocked && Mathf.Abs(x) > 0.1f && Time.time >= controlLockUntil)
                FacingDirection = x > 0 ? 1 : -1;
        }

        void FixedUpdate()
        {
            EndDropThrough();
            ProbeSurroundings();
            if (State == MoveState.Swinging)
            {
                Swing();
                return;
            }
            if (State == MoveState.Riding)
            {
                Ride();
                return;
            }
            if (State == MoveState.ClimbingOut)
            {
                ClimbOut();
                return;
            }
            UpdateState();
            if (State == MoveState.Swimming && TryStartClimbOut())
                return;
            HandleJump();
            ApplyHorizontal();
            ApplyVertical();
        }

        /// <summary>Kancaya yapışır. targetLength: halatın kısalacağı boy (dil çekerek yukarı alır).</summary>
        public void BeginSwing(Transform anchor, float targetLength)
        {
            swingAnchor = anchor;
            swingLength = Vector2.Distance(body.position + swingAttachOffset, anchor.position);
            swingTargetLength = Mathf.Min(targetLength, swingLength);
            swingVelocity = body.linearVelocity;
            State = MoveState.Swinging;
            airJumpsLeft = 1;
            rising = false;
            jumpCut = false;
            lastJumpPressTime = float.NegativeInfinity;
            lastGroundedTime = float.NegativeInfinity;
        }

        /// <summary>Kancayı bırakır: savrulduğu yöne uçar, çift zıplaması yenilenmiş olur.</summary>
        public void EndSwing()
        {
            if (State != MoveState.Swinging)
                return;
            swingAnchor = null;
            State = MoveState.Airborne;
            Vector2 v = swingVelocity;
            if (Mathf.Abs(v.x) > 1f)
                v.x += Mathf.Sign(v.x) * swingReleaseBoost.x;
            if (v.magnitude > 4f)
                v.y += swingReleaseBoost.y;
            body.linearVelocity = v;
            carryMomentum = true;
            airJumpsLeft = 1;
            body.gravityScale = baseGravityScale;
        }

        void Swing()
        {
            if (swingAnchor == null || !swingAnchor.gameObject.activeInHierarchy)
            {
                swingAnchor = null;
                State = MoveState.Airborne;
                return;
            }
            // Zıplama tuşu da bırakır: oyuncu dili tutarken havada karar verebilsin.
            if (Time.time - lastJumpPressTime <= jumpBufferTime)
            {
                lastJumpPressTime = float.NegativeInfinity;
                EndSwing();
                return;
            }

            float dt = Time.fixedDeltaTime;
            body.gravityScale = 0f;
            Vector2 anchor = swingAnchor.position;
            Vector2 at = body.position + swingAttachOffset;
            Vector2 toBody = at - anchor;
            float distance = toBody.magnitude;
            Vector2 radial = distance > 0.01f ? toBody / distance : Vector2.down;
            Vector2 tangent = new Vector2(-radial.y, radial.x); // sağa doğru
            if (tangent.x < 0f)
                tangent = -tangent;

            // Fizik motoru duvarda hızı kestiyse onu kabul et.
            Vector2 v = body.linearVelocity;
            if (groundContact && v.y <= 0.01f && radial.y > 0.9f && distance < swingTargetLength + 0.05f)
            {
                // Yere değdiyse sallanma biter: halat yere sürtmesin.
                swingVelocity = new Vector2(v.x, 0f);
                swingAnchor = null;
                State = MoveState.Airborne;
                return;
            }

            v += Vector2.down * (Mathf.Abs(Physics2D.gravity.y) * baseGravityScale * 0.7f * dt);
            v += tangent * (input.Move.x * swingAcceleration * dt);

            swingLength = Mathf.MoveTowards(swingLength, swingTargetLength, swingReelSpeed * dt);
            float excess = distance - swingLength;
            if (excess > -0.02f)
            {
                // Halat gergin: dışa doğru hız kalkar, kalan fark bir sonraki adımda toparlanır.
                float along = Vector2.Dot(v, tangent);
                along = Mathf.Clamp(along, -maxSwingSpeed, maxSwingSpeed);
                swingVelocity = tangent * along;
                body.linearVelocity = swingVelocity - radial * Mathf.Clamp(excess / dt, -2f, 10f);
            }
            else
            {
                swingVelocity = v;
                body.linearVelocity = v;
            }

            if (Mathf.Abs(input.Move.x) > 0.1f)
                FacingDirection = input.Move.x > 0f ? 1 : -1;
        }

        // --- Halat hattı: kuyruk halata kanca gibi takılır, Gila halat boyunca kayar ---

        static readonly Vector2 HookOffset = new Vector2(0f, Zipline.HookHeight);

        /// <summary>
        /// Havadaki Gila'nın kuyruğu halata takılır (Zipline çağırır). distance: halatın başından takıldığı yere uzaklık.
        /// Kuyruk fırlatılmışsa (kanca yok) ya da az önce aynı halattan bırakıldıysa takılmaz.
        /// </summary>
        public bool TryBeginRide(Zipline line, float distance)
        {
            if (State == MoveState.Riding || State == MoveState.Swinging || State == MoveState.WallCling || !HasTail || Frozen)
                return false;
            if (line == lastRideLine && Time.time < rideReleasedAt + rideRelatchDelay)
                return false;
            rideLine = line;
            rideDistance = distance;
            // Düşerken takılınca hızın halat yönündeki payı korunur: halattan halata akış kesilmesin.
            rideSpeed = Mathf.Clamp(Vector2.Dot(body.linearVelocity, line.Direction), line.MinSpeed, line.MaxSpeed);
            State = MoveState.Riding;
            carryMomentum = false;
            airJumpsLeft = 1;
            rising = jumpCut = false;
            lastJumpPressTime = float.NegativeInfinity;
            lastGroundedTime = float.NegativeInfinity;
            body.gravityScale = 0f;
            line.NotifyLatched(this);
            return true;
        }

        void Ride()
        {
            if (rideLine == null || !rideLine.isActiveAndEnabled)
            {
                EndRide(false, false);
                return;
            }
            // Space zıplayarak, S düşerek bırakır.
            if (Time.time - lastJumpPressTime <= jumpBufferTime)
            {
                lastJumpPressTime = float.NegativeInfinity;
                EndRide(true, false);
                return;
            }
            if (!MovementLocked && input.Move.y < -0.6f)
            {
                EndRide(false, false);
                return;
            }

            float dt = Time.fixedDeltaTime;
            rideSpeed = Mathf.Min(rideLine.MaxSpeed, rideSpeed + rideLine.Acceleration * dt);
            rideDistance += rideSpeed * dt;
            if (rideDistance >= rideLine.Length)
            {
                // Halatın ucu: hızıyla savrulur. Kısa bir an zıplama hâlâ geçerli (halatın coyote süresi).
                rideDistance = rideLine.Length;
                EndRide(false, true);
                return;
            }
            Vector2 target = rideLine.PointAt(rideDistance) - HookOffset;
            body.gravityScale = 0f;
            body.linearVelocity = (target - body.position) / dt;
            FacingDirection = rideLine.Direction.x >= 0f ? 1 : -1;
        }

        /// <param name="jump">Zıplayarak bıraktı: yukarı itiş, çift zıplama yine kalır.</param>
        /// <param name="reachedEnd">Halatın ucuna geldi: kısa süre zıplama hakkı kalır.</param>
        void EndRide(bool jump, bool reachedEnd)
        {
            if (State != MoveState.Riding)
                return;
            Zipline line = rideLine;
            Vector2 v = line != null ? line.Direction * rideSpeed : body.linearVelocity;
            if (line != null)
                line.NotifyReleased(this);
            lastRideLine = line;
            rideLine = null;
            rideReleasedAt = Time.time;
            State = MoveState.Airborne;
            body.gravityScale = baseGravityScale;
            airJumpsLeft = 1;
            carryMomentum = true;
            if (jump)
            {
                float gravity = Mathf.Abs(Physics2D.gravity.y) * baseGravityScale;
                v.y = Mathf.Max(v.y, 0f) + Mathf.Sqrt(2f * gravity * rideReleaseJumpHeight * JumpMultiplier);
                StartRise();
                Jumped?.Invoke();
            }
            else if (reachedEnd)
            {
                lastGroundedTime = Time.time; // coyote: uçtan hemen sonra basılan Space tam zıplama verir
            }
            body.linearVelocity = v;
        }

        /// <summary>Dışarıdan halattan düşürme (çarpma, ölüm, ışınlanma).</summary>
        public void DropFromRide() => EndRide(false, false);

        /// <summary>Gayzer gibi dışarıdan fırlatma: yukarı hız verir, çift zıplamayı yeniler.</summary>
        public void Launch(float upwardSpeed)
        {
            if (State == MoveState.Swinging)
                swingAnchor = null;
            if (State == MoveState.Riding)
                EndRide(false, false);
            Vector2 v = body.linearVelocity;
            if (v.y >= upwardSpeed)
                return;
            body.linearVelocity = new Vector2(v.x, upwardSpeed);
            State = MoveState.Airborne;
            lastGroundedTime = float.NegativeInfinity;
            airJumpsLeft = 1;
            rising = false;
            jumpCut = false;
        }

        bool InThermal => Time.time < thermalUntil;

        /// <summary>Sıcak hava sütunu her fizik adımında çağırır: süzülen Gila bu hıza doğru yükselir.</summary>
        public void RideThermal(float speed)
        {
            thermalSpeed = speed;
            thermalUntil = Time.time + Time.fixedDeltaTime * 1.5f;
        }

        bool InWater => Time.time < waterUntil && box.bounds.center.y < waterSurface + 0.02f;

        /// <summary>Su bölgesi her fizik adımında çağırır: Gila yüzer (surfaceY: suyun yüzeyi).</summary>
        public void TouchWater(float surfaceY)
        {
            waterSurface = surfaceY;
            waterUntil = Time.time + Time.fixedDeltaTime * 1.5f;
        }

        /// <summary>
        /// Yüzeyde kıyıya doğru zıplamadan dümdüz yüzerken: Gila kıyının duvarına değdiği an, kıyının üstü erişilecek
        /// yükseklikteyse köşeye tutunup sudan çıkar. Önce duvara yaslanır, köşe hizasına kalkar, sonra köşenin üstünden
        /// kıyıya geçer. Space basılıysa bu yol açılmaz (sudan zıplayarak çıkış). Çıkış karelerini PlayerVisual oynatır.
        /// </summary>
        bool TryStartClimbOut()
        {
            float dir = MovementLocked ? 0f : input.Move.x;
            if (Mathf.Abs(dir) < 0.5f || box.bounds.center.y < waterSurface - 0.45f)
                return false;
            if (Time.time - lastJumpPressTime <= jumpBufferTime)
                return false; // zıplama isteği var: HandleJump sudan zıplatır
            int side = dir > 0f ? 1 : -1;
            Bounds b = box.bounds;

            // Kıyının duvarı: gövdenin hemen önünde (değiyor ya da neredeyse değiyor)
            RaycastHit2D wall = Physics2D.BoxCast(b.center, new Vector2(0.05f, b.size.y * 0.6f), 0f, Vector2.right * side,
                b.extents.x + 0.14f, groundMask);
            if (wall.collider == null || wall.collider.isTrigger || Mathf.Abs(wall.normal.x) < 0.7f)
                return false;
            float faceX = wall.point.x;

            // Köşe: duvarın hemen arkasındaki kıyı yüzeyi
            Vector2 probe = new Vector2(faceX + side * 0.12f, waterSurface + climbOutReach + 0.1f);
            RaycastHit2D top = Physics2D.Raycast(probe, Vector2.down, climbOutReach + 0.6f, groundMask);
            if (top.collider == null || top.collider.isTrigger || top.distance < 0.05f
                || top.point.y < waterSurface - 0.05f || top.point.y > waterSurface + climbOutReach)
                return false;
            float cornerY = top.point.y;

            // Kıyının üstünde, köşenin hemen ötesinde Gila'ya yer olmalı
            float bodyToCenter = b.center.x - body.position.x;
            Vector2 land = new Vector2(faceX + side * (b.extents.x + 0.06f) - bodyToCenter, cornerY);
            if (Physics2D.OverlapBox(land + new Vector2(bodyToCenter, box.offset.y + 0.05f), box.size * 0.9f, 0f, groundMask) != null)
                return false;

            climbFrom = new Vector2(faceX - side * (b.extents.x + 0.01f) - bodyToCenter, body.position.y);
            climbTo = land;
            climbFromStart = body.position;
            climbStart = Time.time;
            FacingDirection = side;
            State = MoveState.ClimbingOut;
            body.gravityScale = 0f;
            body.linearVelocity = Vector2.zero;
            return true;
        }

        void ClimbOut()
        {
            float k = Mathf.Clamp01((Time.time - climbStart) / climbOutTime);
            // 0-15%: duvara yaslanır. 15-55%: duvar dibinde köşe hizasına kalkar (tutunup çekinme kareleri).
            // 55-80%: köşenin üstünden kıyıya geçer. Kalanı: kıyıda çömelip doğrulur (sadece kareler).
            float snap = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.15f));
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.15f) / 0.4f));
            float over = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.55f) / 0.25f));
            float x = Mathf.Lerp(Mathf.Lerp(climbFromStart.x, climbFrom.x, snap), climbTo.x, over);
            float y = Mathf.Lerp(climbFromStart.y, climbTo.y + 0.04f, rise);
            body.linearVelocity = Vector2.zero;
            body.MovePosition(new Vector2(x, y));
            if (k < 1f)
                return;
            body.position = climbTo + new Vector2(0f, 0.02f);
            body.gravityScale = baseGravityScale;
            State = MoveState.Grounded;
            lastGroundedTime = Time.time;
            airJumpsLeft = 1;
            waterUntil = 0f;
        }

        // Üstünde durulan hareketli platformun yatay hızı: oyuncu onunla birlikte taşınır.
        float CarrierSpeedX
        {
            get
            {
                if (State != MoveState.Grounded || standingOneWay == null)
                    return 0f;
                Rigidbody2D carrier = standingOneWay.attachedRigidbody;
                return carrier != null ? carrier.linearVelocity.x : 0f;
            }
        }

        ContactFilter2D GroundFilter => new ContactFilter2D { useLayerMask = true, layerMask = groundMask, useTriggers = false };

        // Tek yönlü platformun (PlatformEffector2D) yan yüzü duvar sayılmaz, altından içine girilebilir.
        static bool IsOneWay(Collider2D c) => c.usedByEffector;

        void ProbeSurroundings()
        {
            Bounds b = box.bounds;
            ContactFilter2D filter = GroundFilter;

            Vector2 groundCenter = new Vector2(b.center.x, b.min.y - probeDepth * 0.5f);
            Vector2 groundSize = new Vector2(b.size.x * 0.9f, probeDepth);
            int count = Physics2D.OverlapBox(groundCenter, groundSize, 0f, filter, probeHits);
            groundContact = false;
            solidUnderfoot = false;
            standingOneWay = null;
            for (int i = 0; i < count; i++)
            {
                Collider2D hit = probeHits[i];
                if (hit == IgnoredGround)
                    continue;
                if (!IsOneWay(hit))
                {
                    groundContact = true;
                    solidUnderfoot = true;
                    continue;
                }
                // Tek yönlü platform ancak ayaklar üst yüzeyindeyse zemindir; içinden geçerken değil.
                if (hit != droppedThrough && b.min.y >= hit.bounds.max.y - probeDepth
                    && (standingOneWay == null || hit.bounds.max.y > standingOneWay.bounds.max.y))
                {
                    groundContact = true;
                    standingOneWay = hit;
                }
            }

            // Eğim: yükselmiyorsa ayakların altındaki çizgiye oturulur. Zeminden başlayan rampada çizgi zeminin üstüne
            // çıktığı an eğime geçilir; eğim zeminin altında kalıyorsa zemin geçerli.
            standingSlope = null;
            if (body.linearVelocity.y <= 0.01f)
            {
                RoofSlope ignore = Time.time < droppedSlopeUntil ? droppedSlope : null;
                RoofSlope slope = RoofSlope.Under(b.center.x, b.min.y, SlopeSnapAbove, SlopeSnapBelow, ignore, out float y);
                if (slope != null && (!solidUnderfoot || y > b.min.y + 0.01f)
                    && (standingOneWay == null || y > standingOneWay.bounds.max.y))
                {
                    standingSlope = slope;
                    slopeSurfaceY = y;
                    standingOneWay = null;
                    solidUnderfoot = false;
                    groundContact = true;
                }
            }

            Vector2 sideSize = new Vector2(probeDepth, b.size.y * 0.7f);
            Vector2 rightCenter = new Vector2(b.max.x + probeDepth * 0.5f, b.center.y);
            Vector2 leftCenter = new Vector2(b.min.x - probeDepth * 0.5f, b.center.y);
            if (HasSolid(rightCenter, sideSize)) wallContact = 1;
            else if (HasSolid(leftCenter, sideSize)) wallContact = -1;
            else wallContact = 0;
        }

        bool HasSolid(Vector2 center, Vector2 size)
        {
            int count = Physics2D.OverlapBox(center, size, 0f, GroundFilter, probeHits);
            for (int i = 0; i < count; i++)
                if (!IsOneWay(probeHits[i]) && probeHits[i] != IgnoredGround)
                    return true;
            return false;
        }

        void BeginDropThrough()
        {
            if (standingSlope != null)
            {
                droppedSlope = standingSlope;
                droppedSlopeUntil = Time.time + dropThroughTime;
            }
            else
            {
                droppedThrough = standingOneWay;
                dropThroughUntil = Time.time + dropThroughTime;
                Physics2D.IgnoreCollision(box, droppedThrough, true);
            }
            // Hafif aşağı itiş: süzülme hemen başlasa da platformun içinde asılı kalmasın.
            body.linearVelocity = new Vector2(body.linearVelocity.x, Mathf.Min(body.linearVelocity.y, -dropThroughKick));
            State = MoveState.Airborne;
            lastGroundedTime = float.NegativeInfinity; // coyote ile geri zıplamasın
            lastJumpPressTime = float.NegativeInfinity;
        }

        void EndDropThrough()
        {
            if (droppedThrough == null || Time.time < dropThroughUntil)
                return;
            // Gövde hâlâ platformun içindeyse çarpışma açılmaz: süzülürken yavaş inen Gila'yı fizik platformun
            // üstüne geri fırlatırdı. Tamamen altına (ya da yanına) çıkınca açılır.
            if (droppedThrough.enabled && box.bounds.Intersects(droppedThrough.bounds))
                return;
            Physics2D.IgnoreCollision(box, droppedThrough, false);
            droppedThrough = null;
        }

        void UpdateState()
        {
            MoveState previous = State;
            if (InWater)
            {
                // Suda: dibe çökmez, yüzer. Çift zıplama yenilenir (sudan çıkınca kullanılabilir).
                State = MoveState.Swimming;
                airJumpsLeft = 1;
                rising = false;
                jumpCut = false;
                carryMomentum = false;
                return;
            }
            Vector2 move = input.Move;
            // Yükselen platform oyuncuyu yukarı iter; bu hız zıplama sayılmasın.
            Rigidbody2D carrier = standingOneWay != null ? standingOneWay.attachedRigidbody : null;
            float allowedRise = carrier != null ? Mathf.Max(0f, carrier.linearVelocity.y) + CarrierRiseSlack : 0f;
            bool grounded = groundContact && body.linearVelocity.y <= 0.01f + allowedRise;

            if (grounded)
            {
                lastGroundedTime = Time.time;
                airJumpsLeft = 1;
                jumpCut = false;
                rising = false;
            }

            if (previous == MoveState.WallCling)
            {
                if (wallContact == 0)
                {
                    // Duvarın tepesine ulaştı: kenara çıkması için küçük bir itiş.
                    if (move.y > 0.1f)
                        body.linearVelocity = new Vector2(FacingDirection * ledgeHopVelocity.x, ledgeHopVelocity.y);
                    State = MoveState.Airborne;
                }
                else if (grounded && move.y <= 0.1f)
                    State = MoveState.Grounded;
                else if (Mathf.Abs(move.x) > 0.5f && Mathf.Sign(move.x) == -wallContact)
                {
                    // Duvardan uzağa basınca bırak.
                    State = MoveState.Airborne;
                    wallRegrabAllowedAt = Time.time + wallRegrabDelay;
                }
                return;
            }

            bool pushingIntoWall = wallContact != 0 && Mathf.Abs(move.x) > 0.5f && Mathf.Sign(move.x) == wallContact;
            bool canGrab = !MovementLocked && Time.time >= wallRegrabAllowedAt && Time.time >= controlLockUntil && WallIsTall();
            if (canGrab && pushingIntoWall && (!grounded || move.y > 0.5f))
            {
                EnterWallCling();
                return;
            }

            if (grounded)
            {
                State = MoveState.Grounded;
                if (previous != MoveState.Grounded)
                    Landed?.Invoke();
                return;
            }

            bool canGlide = HasTail && input.JumpHeld && (body.linearVelocity.y < 0f || InThermal);
            State = canGlide ? MoveState.Gliding : MoveState.Airborne;
        }

        // Basamak gibi alçak yüzeylere yapışmasın: duvar başının üstüne kadar uzanmalı.
        bool WallIsTall()
        {
            if (wallContact == 0)
                return false;
            Bounds b = box.bounds;
            Vector2 origin = new Vector2(wallContact > 0 ? b.max.x : b.min.x, b.min.y + minClingHeight);
            int count = Physics2D.Raycast(origin, Vector2.right * wallContact, GroundFilter, castHits, probeDepth + 0.02f);
            for (int i = 0; i < count; i++)
            {
                Collider2D hit = castHits[i].collider;
                if (!IsOneWay(hit) && !hit.TryGetComponent(out NoClimbSurface _))
                    return true;
            }
            return false;
        }

        void EnterWallCling()
        {
            State = MoveState.WallCling;
            FacingDirection = wallContact;
            airJumpsLeft = 1;
            jumpCut = false;
            rising = false;
            body.linearVelocity = Vector2.zero;
        }

        void HandleJump()
        {
            if (MovementLocked || Time.time - lastJumpPressTime > jumpBufferTime)
                return;

            if (State == MoveState.Grounded && (standingOneWay != null || standingSlope != null) && input.Move.y < -0.5f)
            {
                BeginDropThrough();
                return;
            }

            if (State == MoveState.Swimming)
            {
                if (box.bounds.max.y > waterSurface - 0.15f)
                {
                    // Yüzeydeyken Space: sudan zıplayarak çıkar.
                    SetJumpVelocity(jumpHeight);
                    State = MoveState.Airborne;
                    StartRise();
                    Jumped?.Invoke();
                }
                else
                    body.linearVelocity = new Vector2(body.linearVelocity.x, swimStroke); // kulaç: yukarı itiş
                lastJumpPressTime = float.NegativeInfinity;
                return;
            }

            if (State == MoveState.WallCling)
            {
                int away = -wallContact;
                body.linearVelocity = new Vector2(away * wallJumpVelocity.x, wallJumpVelocity.y);
                FacingDirection = away;
                controlLockUntil = Time.time + wallJumpControlLock;
                wallRegrabAllowedAt = Time.time + wallRegrabDelay;
                State = MoveState.Airborne;
                StartRise();
                WallJumped?.Invoke();
            }
            else if (State == MoveState.Grounded || Time.time - lastGroundedTime <= coyoteTime)
            {
                // Kayan kumdan zıplayan kaymanın hızını havada korur: uzun atlayışların yolu bu.
                if (IsSliding)
                    carryMomentum = true;
                SetJumpVelocity(jumpHeight);
                State = MoveState.Airborne;
                lastGroundedTime = float.NegativeInfinity; // coyote ikinci kez kullanılmasın
                StartRise();
                Jumped?.Invoke();
            }
            else if (airJumpsLeft > 0)
            {
                airJumpsLeft--;
                SetJumpVelocity(HasTail ? doubleJumpHeight : weakDoubleJumpHeight);
                State = MoveState.Airborne;
                StartRise();
                DoubleJumped?.Invoke();
            }
            else
            {
                return; // tampon açık kalsın, yere değince zıplasın
            }

            lastJumpPressTime = float.NegativeInfinity;
        }

        void StartRise()
        {
            rising = true;
            jumpCut = false;
        }

        void SetJumpVelocity(float height)
        {
            float gravity = Mathf.Abs(Physics2D.gravity.y) * baseGravityScale;
            body.linearVelocity = new Vector2(body.linearVelocity.x, Mathf.Sqrt(2f * gravity * height * JumpMultiplier));
        }

        void ApplyHorizontal()
        {
            // Duvar zıplaması sonrası kontrol kilidindeyken hızı koru.
            if (State == MoveState.WallCling || Time.time < controlLockUntil)
                return;

            Vector2 v = body.linearVelocity;
            float inputX = MovementLocked ? 0f : input.Move.x;
            float maxSpeed = (State == MoveState.Gliding ? glideHorizontalSpeed : State == MoveState.Swimming ? swimSpeed : runSpeed) * SpeedMultiplier;
            float target = inputX * maxSpeed + CarrierSpeedX;
            if (IsSliding)
            {
                // Kayan kum: yokuş aşağı sürüklenir. Yön tuşu biraz hızlandırır ya da frenler, yukarı çıkarmaz.
                float down = standingSlope.Downhill;
                target = down * (standingSlope.SlideSpeed + inputX * down * slideSteer);
            }

            if (carryMomentum)
            {
                // Savrulmanın hızı korunur; sadece ters yöne basınca ya da yere inince biter.
                bool againstFlight = inputX * v.x < -0.01f;
                if (State == MoveState.Grounded || State == MoveState.WallCling || againstFlight || Mathf.Abs(v.x) <= maxSpeed)
                    carryMomentum = false;
                else
                    return;
            }

            bool onGround = State == MoveState.Grounded;
            bool speedingUp = Mathf.Abs(target) > 0.01f && (Mathf.Sign(target) == Mathf.Sign(v.x) || Mathf.Abs(v.x) < 0.01f);
            float rate = onGround
                ? (speedingUp ? groundAcceleration : groundDeceleration)
                : (speedingUp ? airAcceleration : airDeceleration);

            v.x = Mathf.MoveTowards(v.x, target, rate * Time.fixedDeltaTime);
            body.linearVelocity = v;
        }

        void ApplyVertical()
        {
            Vector2 v = body.linearVelocity;

            switch (State)
            {
                case MoveState.WallCling:
                    body.gravityScale = 0f;
                    float climb = MovementLocked ? 0f : input.Move.y;
                    v.x = 0f;
                    v.y = Mathf.Abs(climb) > 0.1f ? climb * wallClimbSpeed * SpeedMultiplier : -wallSlideSpeed;
                    body.linearVelocity = v;
                    return;

                case MoveState.Swimming:
                {
                    body.gravityScale = 0f;
                    float swim = MovementLocked ? 0f : input.Move.y;
                    float target = Mathf.Abs(swim) > 0.1f ? swim * swimSpeed : swimBuoyancy;
                    v.y = Mathf.MoveTowards(v.y, target, swimDrag * Time.fixedDeltaTime);
                    // Yüzeyde durur: baş sudan çıkar, daha yukarı (zıplamadan) çıkılmaz.
                    float rest = waterSurface - surfaceDepth;
                    float center = box.bounds.center.y;
                    if (center > rest - 0.02f && v.y > 0f)
                        v.y = Mathf.Min(v.y, Mathf.Max(0f, (rest - center) / Time.fixedDeltaTime));
                    body.linearVelocity = v;
                    return;
                }

                case MoveState.Gliding:
                    if (InThermal)
                    {
                        body.gravityScale = 0f;
                        v.y = Mathf.MoveTowards(v.y, thermalSpeed, ThermalAcceleration * Time.fixedDeltaTime);
                        body.linearVelocity = v;
                        return;
                    }
                    body.gravityScale = baseGravityScale * 0.5f;
                    v.y = Mathf.Max(v.y, -glideFallSpeed);
                    body.linearVelocity = v;
                    return;

                case MoveState.Grounded:
                    if (standingSlope != null)
                    {
                        // Eğimde ayaklar çizgiye oturtulur: yürürken çizgiyi izler, çapraz çıkar ve iner.
                        body.gravityScale = 0f;
                        body.position += Vector2.up * (slopeSurfaceY + SurfaceSkin - box.bounds.min.y);
                        body.linearVelocity = new Vector2(v.x, 0f);
                        return;
                    }
                    if (standingOneWay != null && !solidUnderfoot)
                    {
                        // Yandan gelindiğinde fizik motoru tek yönlü temasını kapatır (ayrılana kadar).
                        // Katı zeminden aynı hizadaki platforma yürürken batmasın diye duruşu burada tutuyoruz.
                        body.gravityScale = 0f;
                        body.position += Vector2.up * (standingOneWay.bounds.max.y + SurfaceSkin - box.bounds.min.y);
                        body.linearVelocity = new Vector2(v.x, 0f);
                        return;
                    }
                    body.gravityScale = baseGravityScale;
                    return;
            }

            if (rising && !input.JumpHeld && v.y > 0f)
                jumpCut = true;
            if (v.y <= 0f)
                rising = false;

            float scale = baseGravityScale;
            if (v.y < 0f) scale *= fallGravityMultiplier;
            else if (jumpCut) scale *= jumpCutGravityMultiplier;
            body.gravityScale = scale;

            if (v.y < -maxFallSpeed)
            {
                v.y = -maxFallSpeed;
                body.linearVelocity = v;
            }
        }

        public void Teleport(Vector2 position)
        {
            swingAnchor = null;
            EndRide(false, false);
            carryMomentum = false;
            body.position = position;
            transform.position = position;
            body.linearVelocity = Vector2.zero;
            State = MoveState.Airborne;
        }

        /// <summary>Hasar alınca geri itme: hızı doğrudan ayarlar ve kısa süre yön kontrolünü kilitler.</summary>
        public void Knockback(Vector2 velocity, float controlLock)
        {
            swingAnchor = null;
            EndRide(false, false);
            carryMomentum = false;
            body.linearVelocity = velocity;
            controlLockUntil = Time.time + controlLock;
            wallRegrabAllowedAt = Time.time + controlLock;
            State = MoveState.Airborne;
            rising = false;
            jumpCut = false;
        }

        /// <summary>
        /// Gila'yı verilen yere koyup oradaki duvara yapıştırır (dönen sütun onu öbür yüzüne taşıyınca).
        /// wallDirection: duvarın Gila'ya göre yönü (1 sağda, -1 solda).
        /// </summary>
        public void ClingTo(Vector2 position, int wallDirection)
        {
            swingAnchor = null;
            EndRide(false, false);
            carryMomentum = false;
            body.position = position;
            transform.position = position;
            body.linearVelocity = Vector2.zero;
            wallContact = wallDirection;
            State = MoveState.WallCling;
            FacingDirection = wallDirection;
            airJumpsLeft = 1;
            jumpCut = false;
            rising = false;
        }

        /// <summary>Ara sahne: Gila'yı verilen yöne (1 sağ, -1 sol) döndürür.</summary>
        public void Face(int direction)
        {
            if (direction != 0)
                FacingDirection = direction > 0 ? 1 : -1;
        }

        /// <summary>Ölüm gibi durumlarda fiziği tamamen durdurur (düşmez, çarpışmaz).</summary>
        public bool Frozen
        {
            get => !body.simulated;
            set
            {
                if (value)
                    EndRide(false, false);
                body.simulated = !value;
                if (value)
                    body.linearVelocity = Vector2.zero;
            }
        }

        void OnDrawGizmosSelected()
        {
            var col = GetComponent<BoxCollider2D>();
            if (col == null) return;
            Bounds b = col.bounds;
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(new Vector3(b.center.x, b.min.y - probeDepth * 0.5f), new Vector3(b.size.x * 0.9f, probeDepth));
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(new Vector3(b.max.x + probeDepth * 0.5f, b.center.y), new Vector3(probeDepth, b.size.y * 0.7f));
            Gizmos.DrawWireCube(new Vector3(b.min.x - probeDepth * 0.5f, b.center.y), new Vector3(probeDepth, b.size.y * 0.7f));
        }
    }
}
