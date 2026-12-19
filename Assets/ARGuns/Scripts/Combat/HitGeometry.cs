using UnityEngine;

namespace ARGuns
{
    /// <summary>Hitbox del giocatore ricavate dalla posa del telefono, nello spazio condiviso.</summary>
    public struct PlayerHitShape
    {
        public Vector3 Head;
        public Vector3 BodyTop;
        public Vector3 BodyBottom;

        public static PlayerHitShape FromPhone(Vector3 phonePos, Quaternion phoneRot, float floorY)
        {
            Vector3 fwd = phoneRot * Vector3.forward;
            fwd.y = 0;
            fwd = fwd.sqrMagnitude < 1e-4f ? Vector3.forward : fwd.normalized;
            Vector3 head = phonePos - fwd * GameConfig.PhoneToHeadBack;
            var s = new PlayerHitShape { Head = head };
            s.BodyTop = head - Vector3.up * GameConfig.NeckDrop;
            s.BodyBottom = new Vector3(head.x, floorY + GameConfig.FootHeight, head.z);
            if (s.BodyBottom.y > s.BodyTop.y) s.BodyBottom.y = s.BodyTop.y; // giocatore accovacciato
            return s;
        }

        public Vector3 Center => (BodyTop + BodyBottom) * 0.5f;
    }

    public static class HitGeometry
    {
        /// <summary>Distanza minima tra il raggio (segmento lungo range) e il segmento a-b. Restituisce anche la distanza lungo il raggio.</summary>
        public static float RaySegmentDistance(Vector3 origin, Vector3 dir, float range, Vector3 a, Vector3 b, out float along)
        {
            ClosestPointsSegmentSegment(origin, origin + dir * range, a, b, out var s, out _, out var p1, out var p2);
            along = s * range;
            return Vector3.Distance(p1, p2);
        }

        public static float PointSegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float denom = Vector3.Dot(ab, ab);
            float t = denom < 1e-8f ? 0 : Mathf.Clamp01(Vector3.Dot(p - a, ab) / denom);
            return Vector3.Distance(p, a + ab * t);
        }

        // Ericson, Real-Time Collision Detection, 5.1.9
        static void ClosestPointsSegmentSegment(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2,
            out float s, out float t, out Vector3 c1, out Vector3 c2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            const float eps = 1e-8f;
            if (a <= eps && e <= eps) { s = t = 0; c1 = p1; c2 = p2; return; }
            if (a <= eps) { s = 0; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= eps) { t = 0; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom != 0 ? Mathf.Clamp01((b * f - c * e) / denom) : 0;
                    t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1) { t = 1; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
        }
    }
}
