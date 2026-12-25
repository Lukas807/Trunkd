using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>Umriss eines Spielfelds: Rechteck mit runden Ecken. Ist die Ecke so groß wie die halbe Seite, wird daraus ein Kreis.</summary>
    [Serializable]
    public struct ArenaOutline
    {
        public Vector2 halfSize;
        [Min(0.1f)] public float corner;

        public ArenaOutline(float halfWidth, float halfDepth, float corner)
        {
            halfSize = new Vector2(halfWidth, halfDepth);
            this.corner = corner;
        }

        Vector2 Straight => halfSize - Vector2.one * corner;

        /// <summary>Abstand des fernsten Punkts von der Mitte.</summary>
        public float Reach => Straight.magnitude + corner;

        public float Perimeter => 4f * (Straight.x + Straight.y) + 2f * Mathf.PI * corner;

        /// <summary>Abstand zum Rand in Metern, innen negativ. Punkte als (x, z).</summary>
        public float Distance(Vector2 point)
        {
            Vector2 q = Beyond(point);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - corner;
        }

        /// <summary>Richtung vom Feld weg an der Stelle des Rands, die dem Punkt am nächsten liegt.</summary>
        public Vector2 Outward(Vector2 point)
        {
            Vector2 q = Beyond(point);
            var side = new Vector2(point.x < 0f ? -1f : 1f, point.y < 0f ? -1f : 1f);
            if (q.x > 0f && q.y > 0f) return Vector2.Scale(q.normalized, side);
            return q.x > q.y ? new Vector2(side.x, 0f) : new Vector2(0f, side.y);
        }

        Vector2 Beyond(Vector2 point) => new Vector2(Mathf.Abs(point.x), Mathf.Abs(point.y)) - Straight;

        /// <summary>Punkt auf dem Rand. 0 = hinten in der Mitte, dann im Uhrzeigersinn einmal herum bis 1.</summary>
        public Vector2 PointAt(float share, out Vector2 outward)
        {
            float arc = corner * Mathf.PI / 2f;
            float along = Mathf.Repeat(share, 1f) * Perimeter + Straight.x;
            for (int side = 0;; side++)
            {
                bool flat = side % 2 == 0;
                float half = flat ? Straight.x : Straight.y;
                float angle = side * Mathf.PI / 2f;
                var direction = new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle));
                outward = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                Vector2 middle = outward * (flat ? halfSize.y : halfSize.x);
                if (along <= 2f * half) return middle + direction * (along - half);

                along -= 2f * half;
                if (along <= arc)
                {
                    Vector2 center = middle - outward * corner + direction * half;
                    angle += along / corner;
                    outward = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                    return center + outward * corner;
                }
                along -= arc;
            }
        }
    }
}
