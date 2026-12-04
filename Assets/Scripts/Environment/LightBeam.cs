using System.Collections.Generic;
using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Tavandaki yarıktan giren güneş huzmesi. Düz gider; gümüş aynaya (<see cref="BeamMirror"/>) çarpınca yansır,
    /// ışık alıcısına (<see cref="BeamReceiver"/>) çarpınca onu yakar, fenerli bekçinin yüzüne çarpınca gözünü alır,
    /// kayaya, duvara, düşmana ya da Gila'nın kendi gövdesine çarpınca kesilir. Tek yönlü tahtalar ve tetikleyiciler
    /// ışığı geçirir. Her fizik adımında yeniden izlenir: ayna dönünce ya da Gila önüne girince huzme hemen değişir.
    /// İki çizgiyle çizilir: ince parlak öz ve geniş soluk hale.
    /// </summary>
    public class LightBeam : MonoBehaviour
    {
        [SerializeField] Vector2 direction = Vector2.down;
        [SerializeField] float maxLength = 60f;
        [SerializeField] int maxBounces = 10;
        [SerializeField] LineRenderer core, haze;
        [Tooltip("Huzmenin çarptığı yerdeki parıltı")]
        [SerializeField] Transform spark;

        readonly List<Vector3> points = new List<Vector3>();
        readonly RaycastHit2D[] hits = new RaycastHit2D[16];
        ContactFilter2D filter;
        float shimmer;

        public void Configure(Vector2 dir, LineRenderer coreLine, LineRenderer hazeLine, Transform hitSpark)
        {
            direction = dir.normalized;
            core = coreLine;
            haze = hazeLine;
            spark = hitSpark;
        }

        void Awake()
        {
            filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = LayerMask.GetMask("Default", "Ground", "Player", "Enemy"),
                useTriggers = true,
            };
        }

        void FixedUpdate() => Trace();

        void Trace()
        {
            points.Clear();
            Vector2 origin = transform.position;
            Vector2 dir = direction;
            float left = maxLength;
            points.Add(origin);
            Collider2D lastMirror = null;

            for (int bounce = 0; bounce <= maxBounces && left > 0.01f; bounce++)
            {
                int count = Physics2D.Raycast(origin, dir, filter, hits, left);
                bool stopped = false;
                for (int i = 0; i < count; i++)
                {
                    RaycastHit2D hit = hits[i];
                    Collider2D c = hit.collider;
                    if (c == lastMirror || hit.distance < 0.001f && c.isTrigger)
                        continue;

                    if (c.TryGetComponent(out BeamMirror mirror))
                    {
                        Vector2 at = mirror.ReflectPoint(origin, dir, hit.point);
                        points.Add(at);
                        left -= Vector2.Distance(origin, at);
                        dir = Vector2.Reflect(dir, mirror.Normal).normalized;
                        origin = at;
                        lastMirror = c;
                        stopped = true; // bu doğru bitti, yansıyan doğru izlenecek
                        break;
                    }
                    if (c.TryGetComponent(out IBeamTarget target) || (c.attachedRigidbody != null && c.attachedRigidbody.TryGetComponent(out target)))
                    {
                        target.Illuminate(dir);
                        End(hit.point);
                        return;
                    }
                    if (c.isTrigger || c.usedByEffector)
                        continue; // tetikleyiciler ve tek yönlü tahtalar ışığı geçirir
                    End(hit.point);
                    return;
                }
                if (!stopped)
                {
                    End(origin + dir * left);
                    return;
                }
            }
            End(origin);
        }

        void End(Vector2 at)
        {
            points.Add(at);
            Draw(core);
            Draw(haze);
            if (spark != null)
            {
                spark.position = at;
                shimmer += Time.fixedDeltaTime * 9f;
                float s = 0.85f + Mathf.Sin(shimmer) * 0.15f;
                spark.localScale = new Vector3(s, s, 1f);
            }
        }

        void Draw(LineRenderer line)
        {
            if (line == null)
                return;
            line.positionCount = points.Count;
            for (int i = 0; i < points.Count; i++)
                line.SetPosition(i, points[i]);
        }
    }

    /// <summary>Huzmenin çarpınca etkilediği şey: ışık alıcısı, bekçinin feneri.</summary>
    public interface IBeamTarget
    {
        /// <summary>Huzme bu fizik adımında buna çarptı. dir: huzmenin geliş yönü.</summary>
        void Illuminate(Vector2 dir);
    }
}
