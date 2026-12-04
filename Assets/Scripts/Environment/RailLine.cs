using UnityEngine;

namespace DesertGecko.Environment
{
    /// <summary>
    /// Maden rayı: soldan sağa (ya da tersine) giden noktalar. Ucunda ne olduğu (<see cref="End"/>): devamı başka bir
    /// ray, makas (iki raydan biri), tampon (araba durur) ya da kırık ray (araba boşluğa uçar ve parçalanır).
    /// Noktalar dünya koordinatı, arabanın tekerleklerinin değdiği çizgi.
    /// </summary>
    public class RailLine : MonoBehaviour
    {
        public enum End { Next, Switch, Buffer, Broken }

        [SerializeField] Vector2[] points;
        [SerializeField] End end = End.Buffer;
        [SerializeField] RailLine next;
        [SerializeField] RailSwitch railSwitch;

        public int Count => points.Length;
        public Vector2 this[int i] => points[i];
        public End EndKind => end;

        public void Configure(Vector2[] railPoints, End endKind, RailLine nextLine = null, RailSwitch junction = null)
        {
            points = railPoints;
            end = endKind;
            next = nextLine;
            railSwitch = junction;
        }

        /// <summary>Ucunda devam edilecek ray; tampon ve kırık rayda null.</summary>
        public RailLine Continuation => end == End.Next ? next : end == End.Switch && railSwitch != null ? railSwitch.Current : null;

        public float Length
        {
            get
            {
                float total = 0f;
                for (int i = 1; i < points.Length; i++)
                    total += Vector2.Distance(points[i - 1], points[i]);
                return total;
            }
        }

        /// <summary>Raydaki noktası ve o andaki yönü; distance rayın başından uzaklık.</summary>
        public Vector2 PointAt(float distance, out Vector2 direction)
        {
            for (int i = 1; i < points.Length; i++)
            {
                float segment = Vector2.Distance(points[i - 1], points[i]);
                if (distance <= segment || i == points.Length - 1)
                {
                    direction = (points[i] - points[i - 1]).normalized;
                    return Vector2.Lerp(points[i - 1], points[i], Mathf.Clamp01(distance / Mathf.Max(0.001f, segment)));
                }
                distance -= segment;
            }
            direction = Vector2.right;
            return points[points.Length - 1];
        }

        void OnDrawGizmos()
        {
            if (points == null)
                return;
            Gizmos.color = end == End.Broken ? Color.red : new Color(0.75f, 0.6f, 0.4f);
            for (int i = 1; i < points.Length; i++)
                Gizmos.DrawLine(points[i - 1], points[i]);
        }
    }
}
