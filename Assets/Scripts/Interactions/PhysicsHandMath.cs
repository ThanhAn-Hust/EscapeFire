using UnityEngine;

namespace EscapeFire.Interactions
{
    /// <summary>Tuning parameters for the PD-driven physics hand, ghost indicator, and One Euro smoothing.</summary>
    public struct PhysicsHandParams
    {
        public float PositionKp;
        public float PositionKd;
        public float MaxLinearSpeed;
        public float RotationKp;
        public float RotationKd;
        public float MaxAngularSpeed;
        public float TeleportDistance;
        public float GhostShowDistance;
        public float GhostFullDistance;
        public float GhostMaxAlpha;
        public float FilterMinCutoff;
        public float FilterBeta;

        public static PhysicsHandParams Default => new PhysicsHandParams
        {
            PositionKp = 300f,
            PositionKd = 35f,
            MaxLinearSpeed = 8f,
            RotationKp = 300f,
            RotationKd = 35f,
            MaxAngularSpeed = 25f,
            TeleportDistance = 0.30f,
            GhostShowDistance = 0.03f,
            GhostFullDistance = 0.12f,
            GhostMaxAlpha = 0.45f,
            FilterMinCutoff = 1.8f,
            FilterBeta = 10f // moving hands stay within a few cm of the controller; at rest the jitter filter is unchanged
        };
    }

    /// <summary>
    /// Pure-logic PD controller, teleport threshold, and ghost-hand alpha math for VR physics hands.
    /// Separated from MonoBehaviour so EditMode tests can verify stability outside Unity's player loop.
    /// </summary>
    public static class PhysicsHandMath
    {
        public static Vector3 StepLinearPD(Vector3 currentPos, Vector3 currentVel, Vector3 targetPos, float dt, PhysicsHandParams p)
        {
            if (dt <= 0f) return Vector3.zero;
            Vector3 accel = p.PositionKp * (targetPos - currentPos) - p.PositionKd * currentVel;
            return Vector3.ClampMagnitude(currentVel + accel * dt, p.MaxLinearSpeed);
        }

        /// <summary>
        /// Velocity that closes most of the gap to the target in one physics step. No momentum, so no overshoot (a light
        /// touch stays a light touch) and only ~1.5 steps of lag; the PD above trails Kd/Kp = 0.12 s behind (13 cm at
        /// walking pace, a ghost hand all the time).
        /// </summary>
        public static Vector3 FollowVelocity(Vector3 currentPos, Vector3 targetPos, float dt, float maxSpeed, float gain = 0.8f) =>
            dt <= 0f ? Vector3.zero : Vector3.ClampMagnitude((targetPos - currentPos) * (gain / dt), maxSpeed);

        /// <summary>Angular counterpart of <see cref="FollowVelocity"/> (rad/s).</summary>
        public static Vector3 FollowAngularVelocity(Quaternion current, Quaternion target, float dt, float maxSpeed, float gain = 0.8f)
        {
            if (dt <= 0f) return Vector3.zero;
            Quaternion d = target * Quaternion.Inverse(current);
            if (d.w < 0f) d = new Quaternion(-d.x, -d.y, -d.z, -d.w);
            var v = new Vector3(d.x, d.y, d.z);
            float sinHalf = v.magnitude;
            return sinHalf < 1e-5f ? Vector3.zero : Vector3.ClampMagnitude(v / sinHalf * (2f * Mathf.Atan2(sinHalf, d.w) * gain / dt), maxSpeed);
        }

        public static Vector3 StepLinearPDForMass(Vector3 currentPos, Vector3 currentVel, Vector3 targetPos, float dt, PhysicsHandParams p, float massKg)
        {
            float factor = HeavyObjectMath.MassFollowFactor(massKg);
            var scaled = p;
            scaled.PositionKp *= factor;
            scaled.MaxLinearSpeed *= factor;
            return StepLinearPD(currentPos, currentVel, targetPos, dt, scaled);
        }

        public static Vector3 StepAngularPD(Quaternion currentRot, Vector3 currentAngVel, Quaternion targetRot, float dt, PhysicsHandParams p)
        {
            if (dt <= 0f) return Vector3.zero;
            Quaternion invCur = new Quaternion(-currentRot.x, -currentRot.y, -currentRot.z, currentRot.w);
            Quaternion dq = targetRot * invCur;
            if (dq.w < 0f) dq = new Quaternion(-dq.x, -dq.y, -dq.z, -dq.w);
            Vector3 v = new Vector3(dq.x, dq.y, dq.z);
            float sinHalf = v.magnitude;
            Vector3 rotErr = Vector3.zero;
            if (sinHalf > 1e-5f)
            {
                float angleRad = 2f * Mathf.Atan2(sinHalf, Mathf.Clamp(dq.w, -1f, 1f));
                rotErr = (v / sinHalf) * angleRad;
            }
            Vector3 angAccel = p.RotationKp * rotErr - p.RotationKd * currentAngVel;
            return Vector3.ClampMagnitude(currentAngVel + angAccel * dt, p.MaxAngularSpeed);
        }

        public static bool ShouldTeleport(Vector3 handPos, Vector3 targetPos, float maxDist = 0.30f) =>
            Vector3.Distance(handPos, targetPos) > maxDist;

        public static float GhostAlpha(Vector3 handPos, Vector3 targetPos, float showDist = 0.03f, float fullDist = 0.12f, float maxAlpha = 0.45f)
        {
            float d = Vector3.Distance(handPos, targetPos);
            if (d <= showDist) return 0f;
            return Mathf.Clamp01((d - showDist) / Mathf.Max(1e-4f, fullDist - showDist)) * maxAlpha;
        }
    }

    /// <summary>One Euro position filter wrapper for tracking a controller target without rest jitter.</summary>
    public sealed class PhysicsHandTracker
    {
        private readonly OneEuroFilter3 _filter;

        public PhysicsHandTracker(PhysicsHandParams p)
        {
            _filter = new OneEuroFilter3(p.FilterMinCutoff, p.FilterBeta);
        }

        public PhysicsHandTracker() : this(PhysicsHandParams.Default) { }

        public void Reset(Vector3 pos) => _filter.Reset(pos);

        public Vector3 FilterTarget(Vector3 rawTarget, float dt) => _filter.Filter(rawTarget, dt);
    }
}
