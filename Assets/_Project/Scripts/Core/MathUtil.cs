using UnityEngine;

namespace BlackZone
{
    public static class MathUtil
    {
        public static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        public static Vector2 FromAngle(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        }

        public static float Angle(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;

        public static Vector2 RotateTowards(Vector2 from, Vector2 to, float maxDegrees)
        {
            if (to.sqrMagnitude < 1e-6f) return from;
            if (from.sqrMagnitude < 1e-6f) return to.normalized;
            float a = Mathf.MoveTowardsAngle(Angle(from), Angle(to), maxDegrees);
            return FromAngle(a);
        }

        /// <summary>Triangular distribution in [-1, 1]: shots cluster toward the centre of the cone.</summary>
        public static float Triangular() => Random.value + Random.value - 1f;
    }
}
