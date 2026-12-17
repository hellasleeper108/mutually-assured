using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>Deterministic missile arc: every client computes the same position from the launch values.</summary>
    public static class MissileMath
    {
        public static float Progress(in MissileState m, double now)
        {
            if (m.Duration <= 0f) return 1f;
            return Mathf.Clamp01((float)((now - m.LaunchTime) / m.Duration));
        }

        public static Vector3 Position(in MissileState m, float t)
        {
            Vector3 p = Vector3.Lerp(m.Start, m.Target, t);
            p.y += m.ArcHeight * 4f * t * (1f - t);
            return p;
        }

        public static Vector3 Position(in MissileState m, double now) => Position(m, Progress(m, now));

        public static Vector3 Velocity(in MissileState m, float t)
        {
            Vector3 v = (m.Target - m.Start) / Mathf.Max(0.01f, m.Duration);
            v.y += m.ArcHeight * 4f * (1f - 2f * t) / Mathf.Max(0.01f, m.Duration);
            return v;
        }

        /// <summary>Squared distance from point p to segment ab.</summary>
        public static float SqrDistancePointSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float denom = ab.sqrMagnitude;
            float t = denom < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / denom);
            return (a + ab * t - p).sqrMagnitude;
        }
    }
}
