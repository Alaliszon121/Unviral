using UnityEngine;

namespace InvestigationGame
{
    /// <summary>Pure fit calculation for a rotating bounding sphere in perspective.</summary>
    public static class InspectionFraming
    {
        public const float ViewportY = .67f;
        public const float Depth = .23f;
        public const float NearPlane = .02f;

        public static bool TryGetScale(float sourceRadius, float verticalFov, float aspect,
            out float scale)
        {
            scale = 0f;
            if (!Finite(sourceRadius) || sourceRadius <= .00001f ||
                !Finite(verticalFov) || verticalFov <= 0f || verticalFov >= 180f ||
                !Finite(aspect) || aspect <= 0f)
                return false;

            float tanHalfFov = Mathf.Tan(verticalFov * .5f * Mathf.Deg2Rad);
            // Limit size in both dimensions and allow arbitrary object orientation.
            float tanAngle = tanHalfFov * Mathf.Min(.38f, aspect * .58f);
            float radius = Depth * Mathf.Sin(Mathf.Atan(tanAngle));
            radius = Mathf.Min(radius, .065f); // stay close to the eye, inside normal player clearance
            if (!Finite(radius) || radius <= .00001f)
                return false;
            scale = radius / sourceRadius;
            return Finite(scale) && scale > 0f;
        }

        internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
