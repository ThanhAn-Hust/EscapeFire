using UnityEngine;

namespace EscapeFire.Interactions
{
    /// <summary>
    /// Pure-logic heavy object lag, one-handed extinguisher droop, hose smoothing, and spray recoil math.
    /// </summary>
    public static class HeavyObjectMath
    {
        public static float MassFollowFactor(float massKg) =>
            Mathf.Clamp(1f / Mathf.Sqrt(Mathf.Max(0.25f, massKg)), 0.25f, 1.0f);

        public static float OneHandDroopDegrees(float massKg, bool twoHanded) =>
            twoHanded ? 0f : Mathf.Clamp((massKg - 1f) * 3.5f, 0f, 22f);

        public static Vector3 SprayRecoilOffset(float flow01, float timeSec)
        {
            float f = Mathf.Clamp01(flow01);
            if (f <= 0.05f) return Vector3.zero;
            return new Vector3(
                Mathf.Sin(timeSec * 55f) * 0.004f * f,
                Mathf.Cos(timeSec * 47f) * 0.004f * f,
                -0.012f * f);
        }

        public static Vector3 HoseSmoothStep(Vector3 currentPos, Vector3 targetPos, float dt, float smoothRate = 14f)
        {
            if (dt <= 0f) return currentPos;
            return Vector3.Lerp(currentPos, targetPos, 1f - Mathf.Exp(-smoothRate * dt));
        }
    }
}
