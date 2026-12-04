using DesertGecko.Core;
using DesertGecko.Effects;
using DesertGecko.Player;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Makas: rayın ayrıldığı yerde hangi kola gidileceğini seçen kol. Dil, kuyruk ya da kurşun değince öbür kola geçer
    /// (uzaktan, arabanın üstünden vurularak da çevrilir). Kolun yanındaki ok seçili yolu gösterir: üst kol yukarı,
    /// alt kol aşağı bakar. Oyuncu checkpoint'e dönünce makas başlangıç konumuna dönmez: kurulan yol kalır.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class RailSwitch : MonoBehaviour, IDamageable
    {
        [SerializeField] RailLine upper, lower;
        [SerializeField] bool startUpper = true;
        [SerializeField] SpriteRenderer lever;
        [SerializeField] Sprite upSprite, downSprite;
        [SerializeField] Transform arrow;
        [SerializeField] AudioClip clack;
        [SerializeField] float cooldown = 0.35f;

        bool isUpper;
        float readyAt;

        public RailLine Current => isUpper ? upper : lower;
        public bool IsAlive => Time.time >= readyAt;

        public void Configure(RailLine upperLine, RailLine lowerLine, bool beginsUpper, SpriteRenderer leverRenderer, Sprite up, Sprite down, Transform pointer)
        {
            upper = upperLine;
            lower = lowerLine;
            startUpper = beginsUpper;
            lever = leverRenderer;
            upSprite = up;
            downSprite = down;
            arrow = pointer;
        }

        void Awake()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
            isUpper = startUpper;
            Show();
        }

        public bool TakeDamage(DamageInfo info)
        {
            if (!IsAlive || info.Kind == DamageKind.Contact || info.Kind == DamageKind.Hazard)
                return false;
            isUpper = !isUpper;
            readyAt = Time.time + cooldown;
            OneShotSound.Play(clack);
            PixelBurst.Spawn(transform.position + Vector3.up * 0.6f, new Color32(0xFF, 0xD8, 0x5A, 0xFF), 5, 2.5f, 0.3f);
            Show();
            return true;
        }

        void Show()
        {
            if (lever != null && upSprite != null && downSprite != null)
                lever.sprite = isUpper ? upSprite : downSprite;
            if (arrow != null)
                arrow.localRotation = Quaternion.Euler(0f, 0f, isUpper ? 30f : -30f);
        }
    }
}
