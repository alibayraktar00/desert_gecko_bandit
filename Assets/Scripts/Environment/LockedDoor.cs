using System;
using System.Collections;
using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Harabe bankanın çatı katındaki kaçış kapısı: zincirli ve asma kilitli. Kepenk (gate) verildiyse zincir kepengin
    /// alt çubuğunu duvara bağlar; açılınca kepenk kalkar. Gila kapıya dayanınca ya da dille çekince kapı zorlanır:
    /// zincir şıngırdar, kapı (kepenk) titrer, "Kilitli!" yazısı çıkar. Anahtar (<see cref="BankKey"/>) alındıysa
    /// ilk dokunuşta kilit açma sahnesi oynar (<see cref="UnlockScene"/>): şeritler iner, kamera kilide yaklaşır,
    /// anahtar köşedeki simgeden Gila'nın ağzına uçar, dil anahtarı kilide sokar, biraz uğraşır, çevirir;
    /// asma kilit düşer, kapı açılır, kamera kalkan kepengi izleyip oyuncuya döner.
    /// Çarpışma ayrı bir çocukta (Default katmanı: tırmanılmaz).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public class LockedDoor : MonoBehaviour, IDamageable, ITongueLatch
    {
        [SerializeField] BankKey key;
        [SerializeField] Sprite closedSprite, openSprite;
        [Tooltip("Açılan kanadın yeri (birim): kapalı kapıdan dışarıya, menteşe duvarın dış yüzünde")]
        [SerializeField] Vector2 openOffset = new Vector2(2.4f, 0f);
        [Tooltip("Açılan kanat oyuncunun arkasında kalsın")]
        [SerializeField] int openOrder = -11;
        [Tooltip("Varsa açılış bu kanatla oynatılır: kapalı (zincirli) görsel gizlenir, kanat menteşesinden döner")]
        [SerializeField] DoorSwing swing;
        [Tooltip("Varsa kapı bir kepenktir: başta iner, kilit açılınca kalkar (swing yerine)")]
        [SerializeField] CeilingGate gate;
        [SerializeField] float gateOpenHeight = 3f;
        [Tooltip("Asma kilidin yeri (kapının alt ortasından, birim): kilit odanın içinde, kapının iç yüzünde")]
        [SerializeField] Vector2 lockOffset = new Vector2(0f, 1.3f);
        [SerializeField] Collider2D blocker;
        [SerializeField] Sprite padlockSprite;
        [SerializeField] Font font;
        [SerializeField] AudioClip rattleSound, openSound;
        [Tooltip("Kilit sahnesi: anahtar gelişi, kilit tıkırtısı, zorlanma")]
        [SerializeField] AudioClip keySound, clickSound, strainSound;
        [Tooltip("Gila kapıya bu kadar yaklaşınca zorlar")]
        [SerializeField] float pushRange = 1.9f;
        [SerializeField] float rattleCooldown = 1.6f;
        [SerializeField] Color sparkColor = new Color32(0xFF, 0xD8, 0x5A, 0xFF);

        const float Pixel = 1f / 32f;

        SpriteRenderer sr;
        Vector3 home, gateHome, lockShake;
        bool open, busy;
        float rattleUntil, nextRattleAt;
        int tries;
        PlayerHealth player;
        Transform padlock;
        Vector2 padlockVelocity;

        public bool IsAlive => !open && !busy;
        public float TeaseDuration => 0.45f;
        public Vector2 LockPoint => (Vector2)transform.position + lockOffset;
        public bool IsOpen => open;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            GetComponent<BoxCollider2D>().isTrigger = true;
            home = transform.position;
        }

        void Start()
        {
            if (gate == null)
                return;
            gate.SetOpenHeight(gateOpenHeight);
            gate.Snap(false);
            gateHome = gate.transform.position;
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (open || busy)
                return false;
            if (info.Kind != DamageKind.Tongue)
            {
                PixelBurst.Spawn(LockPoint, sparkColor, 3, 2f, 0.25f);
                return false;
            }
            Try();
            return true;
        }

        void Update()
        {
            if (!open && !busy)
            {
                if (player == null)
                    player = FindAnyObjectByType<PlayerHealth>();
                if (player != null && player.IsAlive && Time.time >= nextRattleAt
                    && Mathf.Abs(player.transform.position.x - home.x) <= pushRange
                    && Mathf.Abs(player.transform.position.y - (home.y + 0.5f)) <= 1.6f)
                    Try();
                Vector3 shake = Time.time < rattleUntil
                    ? new Vector3(Mathf.Round(Mathf.Sin(Time.time * 70f) * 1.5f) * Pixel, 0f, 0f)
                    : Vector3.zero;
                transform.position = home + shake;
                if (gate != null && gate.IsClosed)
                    gate.transform.position = gateHome + shake * 0.7f; // kepenk de zincirle birlikte sarsılır
            }
            else if (busy)
            {
                transform.position = home + lockShake;
                if (gate != null && gate.IsClosed)
                    gate.transform.position = gateHome + lockShake * 0.5f;
            }
            if (padlock != null)
            {
                padlockVelocity.y -= 22f * Time.deltaTime;
                padlock.position += (Vector3)(padlockVelocity * Time.deltaTime);
                padlock.Rotate(0f, 0f, 400f * Time.deltaTime);
                if (padlock.position.y < home.y - 6f)
                    Destroy(padlock.gameObject);
            }
        }

        void Try()
        {
            nextRattleAt = Time.time + rattleCooldown;
            if (key != null && key.Collected)
            {
                busy = true;
                StartCoroutine(UnlockScene());
                return;
            }
            tries++;
            rattleUntil = Time.time + 0.45f;
            OneShotSound.Play(rattleSound, 0.8f);
            PixelBurst.Spawn(LockPoint, new Color32(0x8A, 0x6E, 0x4E, 0xFF), 4, 1.5f, 0.35f);
            string text = tries == 1 ? "Kilitli! Zincir sağlam."
                : tries == 2 ? "Açılmıyor... anahtar lazım."
                : "Anahtar patronun kasasında olmalı.";
            WorldMessage.Show(transform, 3.4f, text, font);
        }

        /// <summary>Kilit açma ara sahnesi (bkz. sınıf açıklaması). Gila sahne boyunca kıpırdamaz ve hasar almaz.</summary>
        IEnumerator UnlockScene()
        {
            if (player == null)
                player = FindAnyObjectByType<PlayerHealth>();
            var pc = player != null ? player.GetComponent<PlayerController>() : null;
            var tongue = player != null ? player.GetComponent<TongueAttack>() : null;
            if (pc == null || tongue == null || key == null)
            {
                if (key != null)
                    key.Use();
                Unlock();
                yield break;
            }
            var visual = player.GetComponentInChildren<PlayerVisual>();
            Transform body = visual != null ? visual.transform : null;
            Vector3 bodyHome = body != null ? body.localPosition : Vector3.zero;
            var follow = FindAnyObjectByType<CameraFollow>();
            Camera cam = follow != null ? follow.GetComponent<Camera>() : null;
            float baseSize = cam != null ? cam.orthographicSize : 5f;
            Vector2 lockPoint = LockPoint;
            int side = lockPoint.x >= player.transform.position.x ? 1 : -1;
            int keyBehind = sr.sortingOrder - 1;

            // 1) Kontrol kesilir, şeritler iner, kamera Gila ile kilidin arasına yaklaşır.
            pc.MovementLocked = true;
            player.Shield(9f);
            CinematicOverlay.Bars(true, 0.45f);
            if (follow != null)
            {
                follow.SetFocus(((Vector2)player.transform.position + lockPoint) / 2f + Vector2.up * 0.5f, 0.5f);
                follow.ZoomTo(baseSize * 0.62f, 0.8f);
            }
            for (float t = 0f; t < 1f && !pc.IsGrounded; t += Time.deltaTime)
            {
                pc.MovementLocked = true;
                yield return null;
            }
            pc.Frozen = true;
            pc.Face(side);
            yield return Hold(pc, 0.45f, null);

            // 2) Anahtar köşedeki simgeden çıkar, yay çizip Gila'nın başının üstüne gelir, sonra ağzına iner.
            Vector3 from = key.TakeOut();
            OneShotSound.Play(keySound, 0.8f);
            PixelBurst.Spawn(from, sparkColor, 8, 2.5f, 0.4f);
            Vector2 head = (Vector2)player.transform.position + new Vector2(0f, 2.2f);
            yield return Hold(pc, 0.6f, k =>
            {
                float e = k * k * (3f - 2f * k);
                Vector2 p = Vector2.Lerp(from, head, e) + Vector2.up * (Mathf.Sin(k * Mathf.PI) * 1.5f);
                key.Pose(p, (1f - k) * 540f, side, 1f, 30);
            });
            PixelBurst.Spawn(head, sparkColor, 10, 3f, 0.45f);
            yield return Hold(pc, 0.3f, k =>
                key.Pose(head + Vector2.up * (Mathf.Sin(k * Mathf.PI * 2f) * 0.06f), 0f, side, 1f, 30));
            Vector2 MouthHold() => tongue.Mouth + new Vector2(side * key.HalfLength * 0.8f, 0f);
            yield return Hold(pc, 0.22f, k =>
            {
                float e = k * k;
                key.Pose(Vector2.Lerp(head, MouthHold(), e), 0f, side, 1f, 30);
            });
            WorldMessage.Show(player.transform, 2.4f, "Hadi bakalım...", font, 1.2f);
            yield return Hold(pc, 0.45f, k =>
                key.Pose(MouthHold() + Vector2.up * (Mathf.Round(Mathf.Sin(k * 20f)) / 32f), 0f, side, 1f, 30));

            // 3) Dil fırlar: anahtar dilin ucunda kilide gider; dişi kilide girince anahtar kilidin arkasına geçer.
            float half = key.HalfLength;
            Vector2 seated = lockPoint - new Vector2(side * (half - 0.28f), 0f); // diş kilidin içinde
            Vector2 Bow(Vector2 center) => center - new Vector2(side * half * 0.85f, 0f);
            Vector2 start = MouthHold();
            yield return Hold(pc, 0.28f, k =>
            {
                float e = 1f - (1f - k) * (1f - k);
                Vector2 c = Vector2.Lerp(start, seated, e);
                key.Pose(c, 0f, side, 1f, k > 0.75f ? keyBehind : 30);
                tongue.ExtendTo(Bow(c));
            });
            OneShotSound.Play(clickSound, 0.7f);
            PixelBurst.Spawn(lockPoint, sparkColor, 4, 1.5f, 0.25f);
            CameraShake.AddAt(lockPoint, 0.06f);

            // 4) Uğraş: anahtar kilitte sıkışır; dil çekiştirir, anahtar oynar, kilit tıkırdar, Gila asılır.
            if (follow != null)
            {
                follow.SetFocus(lockPoint + new Vector2(-side * 0.9f, 0.3f), 0.9f);
                follow.ZoomTo(baseSize * 0.5f, 1.6f);
            }
            float fiddle = 2f, nextTick = 0.1f;
            bool strained = false;
            yield return Hold(pc, fiddle, k =>
            {
                float t = k * fiddle;
                bool yank = Mathf.Sin(t * 7f) > 0.6f;
                float angle = Mathf.Sin(t * 17f) * 7f + (yank ? side * 4f : 0f);
                float jiggle = Mathf.Round(Mathf.Sin(t * 23f) * 1.4f) / 32f - (yank ? side * 1f / 32f : 0f);
                Vector2 c = seated + new Vector2(jiggle, 0f);
                key.Pose(c, angle, side, 1f, keyBehind);
                tongue.ExtendTo(Bow(c) + new Vector2(0f, Mathf.Sin(t * 26f) * 0.03f));
                lockShake = new Vector3(Mathf.Round(Mathf.Sin(t * 31f) * (yank ? 1.5f : 0.6f)) / 32f, 0f, 0f);
                if (body != null)
                    body.localPosition = bodyHome + Vector3.left * (side * (yank ? 1f : 0f) / 32f);
                if (t >= nextTick)
                {
                    nextTick = t + UnityEngine.Random.Range(0.22f, 0.4f);
                    OneShotSound.Play(clickSound, UnityEngine.Random.Range(0.35f, 0.6f));
                    PixelBurst.Spawn(lockPoint, new Color32(0x8A, 0x6E, 0x4E, 0xFF), 2, 1f, 0.2f);
                }
                if (!strained && k >= 0.45f)
                {
                    strained = true;
                    OneShotSound.Play(strainSound, 0.7f);
                    WorldMessage.Show(player.transform, 2.4f, "Sıkışmış... hıııh!", font, 1.3f);
                }
            });
            if (body != null)
                body.localPosition = bodyHome;
            lockShake = Vector3.zero;

            // 5) Son bir asılma ve çevirme: anahtar kendi ekseninde döner, "Tık!".
            yield return Hold(pc, 0.18f, k =>
            {
                key.Pose(seated, 0f, side, Mathf.Lerp(1f, 0.25f, k * k), keyBehind);
                tongue.ExtendTo(Bow(seated) + new Vector2(0f, -0.08f * k));
            });
            OneShotSound.Play(clickSound, 1f);
            CameraShake.AddAt(lockPoint, 0.18f);
            HitStop.Request(0.06f);
            PixelBurst.Spawn(lockPoint, sparkColor, 10, 3f, 0.4f);
            WorldMessage.Show(player.transform, 2.4f, "Tık!", font, 0.9f);
            yield return Hold(pc, 0.35f, k =>
            {
                key.Pose(seated, 0f, side, 0.25f, keyBehind);
                tongue.ExtendTo(Bow(seated) + new Vector2(0f, -0.08f));
            });

            // 6) Kilit düşer, anahtar kilitte kalıp söner, dil sarılır; kamera kalkan kepengi izler.
            key.Use();
            Unlock();
            Vector2 bowEnd = Bow(seated);
            yield return Hold(pc, 0.1f, k => tongue.ExtendTo(Vector2.Lerp(bowEnd, tongue.Mouth, k)));
            tongue.HideTongue();
            if (follow != null)
            {
                follow.SetFocus(new Vector2(home.x, home.y + 1.6f), 0.7f);
                follow.ZoomTo(baseSize * 0.78f, 0.9f);
            }
            yield return Hold(pc, 1.5f, null);

            // 7) Kamera oyuncuya döner, şeritler kalkar, kontrol geri gelir.
            if (follow != null)
            {
                follow.ClearFocus();
                follow.ZoomTo(baseSize, 0.8f);
            }
            CinematicOverlay.Bars(false, 0.5f);
            pc.Frozen = false;
            pc.MovementLocked = false;
        }

        /// <summary>duration boyunca her kare step(0..1) çağırır; dil saldırısı kilidi bıraksa da Gila kilitli kalır.</summary>
        static IEnumerator Hold(PlayerController pc, float duration, Action<float> step)
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                pc.MovementLocked = true;
                step?.Invoke(Mathf.Clamp01(t / duration));
                yield return null;
            }
            pc.MovementLocked = true;
            step?.Invoke(1f);
        }

        void Unlock()
        {
            open = true;
            busy = false;
            lockShake = Vector3.zero;
            transform.position = home;
            Vector2 lockPoint = LockPoint;
            if (gate != null)
            {
                sr.enabled = false; // zincir ve kilit düşer, kepenk kalkar
                gate.transform.position = gateHome;
                gate.Open();
            }
            else if (swing != null)
            {
                sr.enabled = false; // zincirli kapalı kapı gider, kanat menteşesinden dönerek açılır
                swing.Open();
            }
            else
            {
                sr.sprite = openSprite;
                sr.sortingOrder = openOrder;
                transform.position = home + (Vector3)openOffset;
                home = transform.position;
            }
            if (blocker != null)
                blocker.enabled = false;
            OneShotSound.Play(openSound);
            CameraShake.AddAt(home, 0.2f);
            PixelBurst.Spawn(lockPoint, sparkColor, 12, 3.5f, 0.5f);
            WorldMessage.Show(transform, 3.8f, "Kilit açıldı!", font, 1.4f);
            if (padlockSprite != null)
            {
                var go = new GameObject("DusenKilit");
                go.transform.position = lockPoint;
                var psr = go.AddComponent<SpriteRenderer>();
                psr.sprite = padlockSprite;
                psr.sortingOrder = sr.sortingOrder + 1;
                padlock = go.transform;
                padlockVelocity = new Vector2(-1.5f, 4f);
            }
        }
    }
}
