using System.Collections.Generic;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Enemies
{
    /// <summary>
    /// Saklanma yeri (fıçı, sandık yığını, çuval). İçinde yerde duran Gila fenerli bekçiye görünmez; yürürken
    /// gölgeden taşar, görünür. Saklanınca Gila koyulaşır: oyuncu saklandığını bilsin.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    [DefaultExecutionOrder(1000)] // Gila'nın görseli rengini yazdıktan sonra boyansın
    public class HidingSpot : MonoBehaviour
    {
        static readonly List<HidingSpot> All = new List<HidingSpot>();
        static readonly Color HiddenTint = new Color(0.42f, 0.42f, 0.55f);

        BoxCollider2D zone;
        PlayerController player;
        SpriteRenderer[] playerArt;
        static bool tinted;

        void Awake()
        {
            zone = GetComponent<BoxCollider2D>();
            zone.isTrigger = true;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            player = FindAnyObjectByType<PlayerController>();
            if (player != null)
                playerArt = player.GetComponentsInChildren<SpriteRenderer>(true);
        }

        bool Covers(PlayerController who)
        {
            Vector2 feet = who.transform.position;
            Bounds b = zone.bounds;
            return feet.x > b.min.x && feet.x < b.max.x && feet.y > b.min.y - 0.2f && feet.y < b.max.y;
        }

        /// <summary>Gila şu an bir saklanma yerinde, yerde ve neredeyse kıpırtısız mı.</summary>
        public static bool IsHidden(PlayerController who)
        {
            if (who == null || !who.IsGrounded || Mathf.Abs(who.LocalVelocity.x) > 1.2f)
                return false;
            foreach (HidingSpot spot in All)
                if (spot.Covers(who))
                    return true;
            return false;
        }

        void LateUpdate()
        {
            // Tek bir saklanma yeri boyar (listedeki ilk): hepsi aynı oyuncuyu boyuyor.
            if (All.Count == 0 || All[0] != this || player == null || playerArt == null)
                return;
            bool hidden = IsHidden(player);
            if (!hidden && !tinted)
                return;
            tinted = hidden;
            foreach (SpriteRenderer sr in playerArt)
                if (sr != null)
                    sr.color = hidden ? new Color(HiddenTint.r, HiddenTint.g, HiddenTint.b, sr.color.a) : new Color(1f, 1f, 1f, sr.color.a);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            All.Clear();
            tinted = false;
        }
    }
}
