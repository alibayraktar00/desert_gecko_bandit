using System;
using System.Collections;
using DesertGecko.Core;
using DesertGecko.Effects;
using UnityEngine;

namespace DesertGecko.Player
{
    /// <summary>
    /// Oyuncunun canı: 4 kalp = 8 birim (yarım kalp = 1). Hasar alınca geri itilir ve kısa süre
    /// yanıp sönerek hasar almaz. Can bitince son checkpoint'te yeniden doğar, düşmanlar sıfırlanır.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] int maxHealth = 8;

        [Header("Hasar tepkisi")]
        [SerializeField] float invincibleDuration = 2f;
        [SerializeField] Vector2 knockbackVelocity = new Vector2(7.5f, 7f);
        [SerializeField] float knockbackControlLock = 0.25f;
        [SerializeField] float blinkInterval = 0.08f;
        [Tooltip("Dokunulmazlık biterken hâlâ düşmanın içindeyse hasarsız itilir")]
        [SerializeField] Vector2 separationVelocity = new Vector2(6f, 4f);
        [SerializeField] float separationControlLock = 0.15f;
        [SerializeField] float separationGrace = 0.5f;
        [Tooltip("Tam geri tepmenin yaklaşık gideceği mesafe; orada zemin yoksa kısa itilir")]
        [SerializeField] float knockbackReach = 3f;
        [SerializeField] float ledgeKnockbackSpeed = 3.5f;
        [Tooltip("Yanıp sönecek görsel; boşsa alt objelerdeki ilk SpriteRenderer")]
        [SerializeField] SpriteRenderer blinkRenderer;

        [Header("Ölüm")]
        [SerializeField] float respawnDelay = 1f;
        [SerializeField] float respawnInvincibility = 1f;
        [SerializeField] Color deathBurstColor = new Color32(0xE8, 0xA0, 0x4A, 0xFF);

        public int MaxHealth => maxHealth;
        public int CurrentHealth { get; private set; }
        public bool IsAlive => CurrentHealth > 0;
        public bool IsInvincible => Time.time < Mathf.Max(invincibleUntil, shieldUntil);
        public Vector2 CheckpointPosition { get; private set; }

        public event Action<int> Damaged;
        public event Action<int> Healed;
        public event Action Died;
        public event Action Respawned;

        /// <summary>Oyuncu ölüp checkpoint'e döndü. Yükselen çamur, fırtına gibi kovalayanlar kendini sıfırlar.</summary>
        public event Action ReturnedToCheckpoint;

        /// <summary>Oyuncu öldükten sonra yeniden doğunca. Düşmanlar buna bakıp kendini sıfırlar.</summary>
        public static event Action PlayerRespawned;

        /// <summary>Yeni checkpoint yakıldı: silah gibi durumlar o anki hâlini kaydeder, ölünce ona döner.</summary>
        public event Action CheckpointSet;

        PlayerController controller;
        float invincibleUntil;
        float shieldUntil; // ara sahne koruması: yanıp sönmeyi uzatmasın diye ayrı tutulur
        Coroutine blinkRoutine;
        Collider2D bodyCollider;
        bool separationPending; // hasar başına bir itme: düşmanın içinde durarak hasardan kaçılmasın
        readonly Collider2D[] overlapHits = new Collider2D[1];

        // İtmenin varacağı yerde zemin yoksa kısa it: hasar oyuncuyu uçuruma atmasın.
        float SafeSpeed(float side, float speed)
        {
            Vector2 landing = (Vector2)transform.position + new Vector2(side * knockbackReach, 0.5f);
            return Physics2D.Raycast(landing, Vector2.down, 4f, GameLayers.GroundMask) ? speed : Mathf.Min(speed, ledgeKnockbackSpeed);
        }

        void FixedUpdate()
        {
            // Düşmanın temas kontrolünden önce davranmak için dokunulmazlık bitmeden az önce bakılır.
            if (!separationPending || !IsAlive || Time.time < invincibleUntil - 0.05f)
                return;
            separationPending = false;

            Bounds b = bodyCollider.bounds;
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = GameLayers.EnemyMask, useTriggers = false };
            if (Physics2D.OverlapBox(b.center, b.size * 0.9f, 0f, filter, overlapHits) == 0)
                return;

            float dx = b.center.x - overlapHits[0].bounds.center.x;
            float side = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : -controller.FacingDirection;
            controller.Knockback(new Vector2(side * SafeSpeed(side, separationVelocity.x), separationVelocity.y), separationControlLock);
            StartInvincibility(separationGrace);
        }

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            bodyCollider = GetComponent<Collider2D>();
            if (blinkRenderer == null)
                blinkRenderer = GetComponentInChildren<SpriteRenderer>();
            CurrentHealth = maxHealth;
            CheckpointPosition = transform.position;
        }

        public void SetCheckpoint(Vector2 position)
        {
            CheckpointPosition = position;
            CheckpointSet?.Invoke();
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (!IsAlive || IsInvincible || info.Amount <= 0)
                return false;
            TakeDamage(info.Amount, info.Direction);
            return true;
        }

        public void TakeDamage(int amount, Vector2 knockbackDirection)
        {
            if (!IsAlive || IsInvincible || amount <= 0)
                return;

            if (LoseHealth(amount))
                return;

            if (controller.IsSwinging || controller.IsRiding)
            {
                // Sallanırken ve halatta kayarken itme yok: dil/kuyruk kopsa altındaki lava, uçuruma düşerdi;
                // tek darbe ölüm olurdu.
                StartInvincibility(invincibleDuration);
                return;
            }

            float side = Mathf.Abs(knockbackDirection.x) > 0.01f ? Mathf.Sign(knockbackDirection.x) : -controller.FacingDirection;
            controller.Knockback(new Vector2(side * SafeSpeed(side, knockbackVelocity.x), knockbackVelocity.y), knockbackControlLock);
            StartInvincibility(invincibleDuration);
            separationPending = bodyCollider != null;
        }

        /// <summary>Uçurum, dikenli sarmaşık, lav gibi öldürücü tehlikeler: dokunulmazlığa bakmadan bütün can gider.</summary>
        public void Kill()
        {
            if (IsAlive)
                LoseHealth(CurrentHealth);
        }

        /// <summary>Donma gibi itmeyen hasar: dokunulmazlığa takılmaz, karakteri savurmaz.</summary>
        public void LoseHealthQuietly(int amount)
        {
            if (IsAlive && amount > 0 && !LoseHealth(amount))
                StartInvincibility(0.4f);
        }

        public void Heal(int amount)
        {
            if (!IsAlive || amount <= 0 || CurrentHealth >= maxHealth)
                return;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            Healed?.Invoke(CurrentHealth);
        }

        /// <returns>Oyuncu bu hasarla öldüyse true.</returns>
        bool LoseHealth(int amount)
        {
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            Damaged?.Invoke(CurrentHealth);
            if (CurrentHealth > 0)
                return false;

            StartCoroutine(DieRoutine());
            return true;
        }

        IEnumerator DieRoutine()
        {
            Died?.Invoke();
            separationPending = false;
            StopBlink();
            controller.MovementLocked = true;
            controller.Frozen = true;
            if (blinkRenderer != null)
                blinkRenderer.enabled = false;
            PixelBurst.Spawn((Vector2)transform.position + Vector2.up * 0.5f, deathBurstColor, 16, 5f, 0.7f);

            yield return new WaitForSeconds(respawnDelay);

            controller.Frozen = false;
            controller.Teleport(CheckpointPosition);
            controller.MovementLocked = false;
            CurrentHealth = maxHealth;
            if (blinkRenderer != null)
                blinkRenderer.enabled = true;
            StartInvincibility(respawnInvincibility);

            Respawned?.Invoke();
            ReturnedToCheckpoint?.Invoke();
            PlayerRespawned?.Invoke();
        }

        /// <summary>Ara sahne: Gila bu süre boyunca hasar almaz (yanıp sönmeden).</summary>
        public void Shield(float seconds)
        {
            shieldUntil = Mathf.Max(shieldUntil, Time.time + seconds);
            invincibleUntil = Mathf.Min(invincibleUntil, Time.time); // sahnede yanıp sönme kalmasın
            StopBlink();
        }

        /// <summary>Ara sahne bitti: koruma kısa bir paydan sonra kalkar.</summary>
        public void EndShield(float grace = 0.75f) => shieldUntil = Mathf.Min(shieldUntil, Time.time + grace);

        void StartInvincibility(float duration)
        {
            invincibleUntil = Time.time + duration;
            StopBlink();
            blinkRoutine = StartCoroutine(BlinkRoutine());
        }

        void StopBlink()
        {
            if (blinkRoutine != null)
                StopCoroutine(blinkRoutine);
            blinkRoutine = null;
            if (blinkRenderer != null && IsAlive)
                blinkRenderer.enabled = true;
        }

        IEnumerator BlinkRoutine()
        {
            while (Time.time < invincibleUntil && IsAlive)
            {
                if (blinkRenderer != null)
                    blinkRenderer.enabled = !blinkRenderer.enabled;
                yield return new WaitForSeconds(blinkInterval);
            }
            if (blinkRenderer != null && IsAlive)
                blinkRenderer.enabled = true;
            blinkRoutine = null;
        }
    }
}
