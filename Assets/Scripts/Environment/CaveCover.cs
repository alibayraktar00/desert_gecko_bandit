using System.Collections.Generic;
using DesertGecko.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Yer altını örten toprak (Level 1, Kuru Vaha): kapak açılana kadar üstte gezen oyuncu mağarayı değil dolu toprak
    /// görür. Kapak (TrapDoor) aralanınca ya da Gila bir yoldan içeri girince örtü kalıcı olarak saydamlaşır. Kamera
    /// turu gizli tapınağı gösterirken (peekPoint) yalnız o süre açılır. Örtülüyken içerideki ışıklar da söner: toprağın
    /// üstünde aydınlık leke bırakıp yeri ele vermesinler.
    /// </summary>
    public class CaveCover : MonoBehaviour
    {
        [SerializeField] TrapDoor door;
        [Tooltip("Örtülen alanlar (dünya)")]
        [SerializeField] Rect[] zones;
        [Tooltip("Kamera turunun yer altındaki durağı")]
        [SerializeField] Transform peekPoint;
        [SerializeField] float peekRange = 2.5f;
        [SerializeField] float fadeSpeed = 2.5f;

        SpriteRenderer[] renderers;
        readonly List<Light2D> lights = new List<Light2D>();
        PlayerController player;
        Camera cam;
        bool opened;
        float alpha = 1f;

        void Start()
        {
            renderers = GetComponentsInChildren<SpriteRenderer>();
            foreach (Light2D l in FindObjectsByType<Light2D>())
                if (l.enabled && l.lightType != Light2D.LightType.Global && Covers(l.transform.position))
                    lights.Add(l);
            SetLights(false);
        }

        bool Covers(Vector2 p)
        {
            foreach (Rect zone in zones)
                if (zone.Contains(p))
                    return true;
            return false;
        }

        void Update()
        {
            if (!opened)
            {
                if (player == null)
                    player = FindAnyObjectByType<PlayerController>();
                opened = (door != null && door.IsHoleOpen)
                    || (player != null && Covers((Vector2)player.transform.position + Vector2.up * 0.5f));
            }
            float target = opened || Peeking() ? 0f : 1f;
            if (Mathf.Approximately(alpha, target))
                return;
            if (alpha >= 1f)
                SetLights(true);
            alpha = Mathf.MoveTowards(alpha, target, fadeSpeed * Time.deltaTime);
            foreach (SpriteRenderer sr in renderers)
            {
                Color c = sr.color;
                c.a = alpha;
                sr.color = c;
            }
            if (alpha >= 1f)
                SetLights(false);
            else if (opened && alpha <= 0f)
                gameObject.SetActive(false);
        }

        bool Peeking()
        {
            if (peekPoint == null)
                return false;
            if (cam == null)
                cam = Camera.main;
            return cam != null && Vector2.Distance(cam.transform.position, peekPoint.position) < peekRange;
        }

        void SetLights(bool on)
        {
            foreach (Light2D l in lights)
                if (l != null)
                    l.enabled = on;
        }
    }
}
