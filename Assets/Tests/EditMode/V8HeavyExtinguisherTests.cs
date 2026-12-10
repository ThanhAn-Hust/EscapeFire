using NUnit.Framework;
using UnityEngine;
using EscapeFire.Interactions;

namespace EscapeFire.Tests
{
    public class V8HeavyExtinguisherTests
    {
        [Test]
        public void HeavyObject_LagsMoreThanLightObject_DuringSwing()
        {
            var p = PhysicsHandParams.Default;
            float dt = 1f / 72f;
            Vector3 target = new Vector3(0.4f, 0f, 0f);

            Vector3 lightPos = Vector3.zero, lightVel = Vector3.zero;
            Vector3 heavyPos = Vector3.zero, heavyVel = Vector3.zero;

            for (int i = 0; i < 11; i++) // ~0.15s swing
            {
                lightVel = PhysicsHandMath.StepLinearPDForMass(lightPos, lightVel, target, dt, p, 0.5f);
                lightPos += lightVel * dt;

                heavyVel = PhysicsHandMath.StepLinearPDForMass(heavyPos, heavyVel, target, dt, p, 6.0f);
                heavyPos += heavyVel * dt;
            }

            float lightLag = Vector3.Distance(lightPos, target);
            float heavyLag = Vector3.Distance(heavyPos, target);
            Assert.Greater(heavyLag, lightLag + 0.03f, $"lightLag={lightLag:F3}, heavyLag={heavyLag:F3}");
        }

        [Test]
        public void OneHandDroop_IsPositiveForHeavyBottle_ZeroWhenTwoHanded()
        {
            Assert.Greater(HeavyObjectMath.OneHandDroopDegrees(6f, false), 10f);
            Assert.AreEqual(0f, HeavyObjectMath.OneHandDroopDegrees(6f, true), 1e-5f);
        }

        [Test]
        public void SprayRecoil_ScalesWithFlow_ZeroWhenOff()
        {
            Assert.AreEqual(Vector3.zero, HeavyObjectMath.SprayRecoilOffset(0f, 1.0f));
            Vector3 half = HeavyObjectMath.SprayRecoilOffset(0.5f, 1.0f);
            Vector3 full = HeavyObjectMath.SprayRecoilOffset(1.0f, 1.0f);
            Assert.Greater(full.magnitude, half.magnitude);
            Assert.Less(full.z, 0f);
        }
    }
}
