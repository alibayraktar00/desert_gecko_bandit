using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Maden arabası. Rayın başında bekler; Gila üstüne basınca kalkar ve ray boyunca gider: düzde sabit, inişte
    /// hızlanır, yokuşta yavaşlar. Rayın ucunda devam rayına ya da makasın seçtiği kola geçer. Tamponda durur;
    /// kırık rayda boşluğa uçar, düşer ve parçalanır (Gila önceden atlamalı).
    /// Arabanın üstü tek yönlü platform (Ground katmanı): Gila onunla taşınır (PlayerController taşıyıcı hızını ekler).
    /// Araba dik durur, görseli rayın eğimine göre hafifçe yatar. Oyuncu checkpoint'e dönünce araba başa döner.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class MineCart : MonoBehaviour
    {
        enum Phase { Waiting, Rolling, Flying, Stopped, Wrecked }

        [SerializeField] RailLine startLine;
        [Tooltip("Tekerleklerden üst yüzeye (basılan yer) yükseklik")]
        [SerializeField] float deckHeight = 0.9f;
        [SerializeField] float cruiseSpeed = 6.5f;
        [SerializeField] float minSpeed = 4f, maxSpeed = 11f;
        [Tooltip("Eğimin hıza etkisi (yerçekimi payı)")]
        [SerializeField] float slopeGravity = 14f;
        [SerializeField] Transform visual;
        [SerializeField] AudioClip rollLoop, crashSound, bumpSound;
        [SerializeField] Color sparkColor = new Color32(0xFF, 0xC8, 0x60, 0xFF);

        Rigidbody2D body;
        PlayerController player;
        PlayerHealth health;
        Phase phase;
        RailLine line;
        float distance, speed, nextSpark, flyTime;
        Vector2 flyVelocity;
        AudioSource loop;

        public void Configure(RailLine first, float deck, Transform art)
        {
            startLine = first;
            deckHeight = deck;
            visual = art;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            if (rollLoop != null)
            {
                loop = gameObject.AddComponent<AudioSource>();
                loop.clip = rollLoop;
                loop.loop = true;
                loop.playOnAwake = false;
                loop.volume = 0.5f;
            }
        }

        void Start()
        {
            player = FindAnyObjectByType<PlayerController>();
            health = player != null ? player.GetComponent<PlayerHealth>() : null;
            if (health != null)
                health.ReturnedToCheckpoint += ResetCart;
            ResetCart();
        }

        void OnDestroy()
        {
            if (health != null)
                health.ReturnedToCheckpoint -= ResetCart;
        }

        void ResetCart()
        {
            line = startLine;
            distance = 0f;
            speed = 0f;
            phase = Phase.Waiting;
            gameObject.SetActive(true);
            SetVisible(true);
            if (line != null)
            {
                Vector2 at = line.PointAt(0f, out Vector2 dir);
                body.position = at;
                transform.position = at;
                Tilt(dir);
            }
            body.linearVelocity = Vector2.zero;
            if (loop != null)
                loop.Stop();
        }

        bool PlayerAboard()
        {
            if (player == null || !player.IsGrounded)
                return false;
            Vector2 feet = player.transform.position;
            Vector2 at = body.position;
            return Mathf.Abs(feet.x - at.x) < 0.9f && Mathf.Abs(feet.y - (at.y + deckHeight)) < 0.25f;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            switch (phase)
            {
                case Phase.Waiting:
                    body.linearVelocity = Vector2.zero;
                    if (PlayerAboard())
                    {
                        phase = Phase.Rolling;
                        speed = cruiseSpeed * 0.6f;
                        OneShotSound.Play(bumpSound, 0.6f);
                        if (loop != null)
                            loop.Play();
                    }
                    break;

                case Phase.Rolling:
                    Roll(dt);
                    break;

                case Phase.Flying:
                    flyVelocity += Physics2D.gravity * 2.2f * dt;
                    body.linearVelocity = flyVelocity;
                    if (visual != null)
                        visual.Rotate(0f, 0f, -Mathf.Sign(flyVelocity.x) * 120f * dt);
                    flyTime += dt;
                    if (flyTime > 0.9f) // kinematik: zemine çarpmaz, havada parçalanır gibi görünsün
                        Wreck();
                    break;

                default:
                    body.linearVelocity = Vector2.zero;
                    break;
            }
        }

        void Roll(float dt)
        {
            line.PointAt(distance, out Vector2 dir);
            // İnişte hızlanır, yokuşta yavaşlar; düzde yolculuk hızına döner.
            speed += -dir.y * slopeGravity * dt;
            if (Mathf.Abs(dir.y) < 0.05f)
                speed = Mathf.MoveTowards(speed, cruiseSpeed, 3f * dt);
            speed = Mathf.Clamp(speed, minSpeed, maxSpeed);

            distance += speed * dt;
            float length = line.Length;
            while (distance > length)
            {
                RailLine next = line.Continuation;
                if (next == null)
                {
                    LeaveRail(dir, line.EndKind == RailLine.End.Broken);
                    return;
                }
                distance -= length;
                line = next;
                length = line.Length;
                OneShotSound.Play(bumpSound, 0.35f);
            }

            Vector2 target = line.PointAt(distance, out dir);
            body.linearVelocity = (target - body.position) / dt;
            Tilt(dir);
            if (Time.time >= nextSpark && speed > cruiseSpeed + 1f)
            {
                nextSpark = Time.time + 0.08f;
                PixelBurst.Spawn(body.position + new Vector2(-dir.x * 0.6f, 0.05f), sparkColor, 2, 2.5f, 0.25f);
            }
        }

        void LeaveRail(Vector2 dir, bool broken)
        {
            if (loop != null)
                loop.Stop();
            if (broken)
            {
                phase = Phase.Flying;
                flyTime = 0f;
                flyVelocity = dir * speed;
                PixelBurst.Spawn(body.position, sparkColor, 10, 4f, 0.4f);
                return;
            }
            // Tampon: sert duruş, toz.
            phase = Phase.Stopped;
            body.linearVelocity = Vector2.zero;
            OneShotSound.Play(bumpSound);
            CameraShake.AddAt(body.position, 0.15f);
            PixelBurst.Spawn(body.position + Vector2.up * 0.3f, new Color(0.55f, 0.45f, 0.35f), 8, 3f, 0.4f);
        }

        void Wreck()
        {
            phase = Phase.Wrecked;
            body.linearVelocity = Vector2.zero;
            OneShotSound.Play(crashSound);
            CameraShake.AddAt(body.position, 0.3f);
            PixelBurst.Spawn(body.position + Vector2.up * 0.4f, new Color32(0x6B, 0x4A, 0x2E, 0xFF), 16, 5f, 0.6f);
            PixelBurst.Spawn(body.position + Vector2.up * 0.4f, sparkColor, 8, 4f, 0.4f);
            SetVisible(false);
        }

        void SetVisible(bool on)
        {
            foreach (Collider2D c in GetComponentsInChildren<Collider2D>(true))
                c.enabled = on;
            foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>(true))
                sr.enabled = on;
        }

        void Tilt(Vector2 dir)
        {
            if (visual == null)
                return;
            float angle = Mathf.Atan2(dir.y, Mathf.Abs(dir.x)) * Mathf.Rad2Deg * Mathf.Sign(dir.x == 0f ? 1f : dir.x);
            visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -25f, 25f) * 0.6f);
        }
    }
}
