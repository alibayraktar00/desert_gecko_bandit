using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Tavandan zemine düşen su damlası; konumu yalnızca zamandan hesaplanır. Çarpışmaz. Altında su yüzeyi varsa
    /// düştüğü yerde suyu dalgalandırır ve minik bir sıçrama yapar.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class WaterDrip : MonoBehaviour
    {
        [SerializeField] float top;
        [SerializeField] float bottom;
        [SerializeField] float fallTime = 0.7f;
        [SerializeField] float waitTime = 1.6f;
        [SerializeField] Color splashColor = new Color(0.62f, 0.85f, 0.95f, 1f);

        SpriteRenderer sr;
        float offset;
        bool falling;

        public void Configure(float topY, float bottomY)
        {
            top = topY;
            bottom = bottomY;
        }

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            offset = transform.position.x % 1f;
        }

        void Update()
        {
            float cycle = (Time.time + offset * waitTime) % (fallTime + waitTime);
            sr.enabled = cycle < fallTime;
            if (!sr.enabled)
            {
                if (falling)
                    Land();
                falling = false;
                return;
            }
            falling = true;
            float t = cycle / fallTime;
            Vector3 p = transform.position;
            p.y = Mathf.Lerp(top, bottom, t * t);
            transform.position = p;
        }

        void Land()
        {
            Vector2 at = new Vector2(transform.position.x, bottom);
            if (WaterRipple.Disturb(at, 1.3f, 0.04f))
                DesertGecko.Effects.PixelBurst.Spawn(at, splashColor, 4, 1.6f, 0.35f);
        }
    }
}
