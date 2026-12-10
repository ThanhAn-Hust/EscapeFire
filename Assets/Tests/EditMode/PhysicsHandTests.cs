using NUnit.Framework;
using UnityEngine;
using EscapeFire.Interactions;

namespace EscapeFire.Tests
{
    public class PhysicsHandTests
    {
        [Test]
        public void LinearPD_ConvergesWithoutOvershoot_At50_72_90Hz()
        {
            var p = PhysicsHandParams.Default;
            foreach (float hz in new[] { 50f, 72f, 90f })
            {
                float dt = 1f / hz;
                Vector3 pos = Vector3.zero;
                Vector3 vel = Vector3.zero;
                Vector3 target = new Vector3(0.15f, -0.05f, 0.10f);
                float maxDist = Vector3.Distance(pos, target);

                for (int i = 0; i < Mathf.CeilToInt(hz * 0.8f); i++)
                {
                    vel = PhysicsHandMath.StepLinearPD(pos, vel, target, dt, p);
                    pos += vel * dt;
                    // Should not overshoot past target by more than 1 cm.
                    Assert.LessOrEqual(pos.x, target.x + 0.01f, $"overshoot at {hz} Hz");
                }
                Assert.Less(Vector3.Distance(pos, target), 0.003f, $"did not converge at {hz} Hz (started {maxDist:F3})");
            }
        }

        private static Quaternion AxisAnglePure(Vector3 axis, float deg)
        {
            Vector3 n = axis.normalized;
            float half = deg * Mathf.Deg2Rad * 0.5f;
            float s = Mathf.Sin(half);
            return new Quaternion(n.x * s, n.y * s, n.z * s, Mathf.Cos(half));
        }

        [Test]
        public void AngularPD_ConvergesShortestArc()
        {
            var p = PhysicsHandParams.Default;
            float dt = 1f / 72f;
            Quaternion rot = AxisAnglePure(Vector3.up, -170f);
            Quaternion target = AxisAnglePure(Vector3.up, 170f); // 20 deg apart via wraparound
            Vector3 angVel = Vector3.zero;

            for (int i = 0; i < 60; i++)
            {
                angVel = PhysicsHandMath.StepAngularPD(rot, angVel, target, dt, p);
                float rad = angVel.magnitude * dt;
                if (rad > 1e-5f)
                    rot = AxisAnglePure(angVel / angVel.magnitude, rad * Mathf.Rad2Deg) * rot;
            }
            float dot = Mathf.Clamp01(Mathf.Abs(Quaternion.Dot(rot, target)));
            float errDeg = 2f * Mathf.Acos(dot) * Mathf.Rad2Deg;
            Assert.Less(errDeg, 2f);
        }

        [Test]
        public void TeleportThreshold_TriggersAbove30Cm()
        {
            Assert.IsFalse(PhysicsHandMath.ShouldTeleport(Vector3.zero, new Vector3(0.29f, 0f, 0f)));
            Assert.IsTrue(PhysicsHandMath.ShouldTeleport(Vector3.zero, new Vector3(0.31f, 0f, 0f)));
        }

        [Test]
        public void GhostAlpha_HiddenBelow3Cm_RampsToMax()
        {
            Assert.AreEqual(0f, PhysicsHandMath.GhostAlpha(Vector3.zero, new Vector3(0.02f, 0f, 0f)), 1e-5f);
            float mid = PhysicsHandMath.GhostAlpha(Vector3.zero, new Vector3(0.075f, 0f, 0f));
            Assert.Greater(mid, 0.1f);
            Assert.Less(mid, 0.45f);
            Assert.AreEqual(0.45f, PhysicsHandMath.GhostAlpha(Vector3.zero, new Vector3(0.20f, 0f, 0f)), 1e-5f);
        }

        [Test]
        public void Tracker_ReducesRestJitterByMoreThanHalf()
        {
            var tracker = new PhysicsHandTracker();
            var rng = new System.Random(42);
            Vector3 center = new Vector3(1f, 1.2f, 0.5f);
            float dt = 1f / 72f;
            tracker.Reset(center);

            float rawSumSq = 0f, filtSumSq = 0f;
            int n = 90;
            for (int i = 0; i < n; i++)
            {
                Vector3 jitter = new Vector3(
                    ((float)rng.NextDouble() * 2f - 1f) * 0.015f,
                    ((float)rng.NextDouble() * 2f - 1f) * 0.015f,
                    ((float)rng.NextDouble() * 2f - 1f) * 0.015f);
                Vector3 raw = center + jitter;
                Vector3 filt = tracker.FilterTarget(raw, dt);
                rawSumSq += (raw - center).sqrMagnitude;
                filtSumSq += (filt - center).sqrMagnitude;
            }
            float rawRms = Mathf.Sqrt(rawSumSq / n);
            float filtRms = Mathf.Sqrt(filtSumSq / n);
            Assert.Less(filtRms, rawRms * 0.5f, $"rawRms={rawRms:F4}, filtRms={filtRms:F4}");
        }
    }
}
