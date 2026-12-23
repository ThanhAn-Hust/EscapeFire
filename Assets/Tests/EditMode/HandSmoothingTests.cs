using NUnit.Framework;
using UnityEngine;
using EscapeFire.Interactions;

namespace EscapeFire.Tests
{
    /// <summary>The filter between the controllers and a held body: removes hand shake, follows real movement.</summary>
    public class HandSmoothingTests
    {
        private const float Dt = 1f / 72f; // Quest frame time

        [Test]
        public void HandHeldStill_ShakeIsMostlyRemoved()
        {
            var f = new OneEuroFilter3();
            var rng = new System.Random(3);
            float rawSpread = 0f, outSpread = 0f;
            Vector3 prevRaw = Vector3.zero, prevOut = Vector3.zero;
            f.Reset(Vector3.zero);
            for (int i = 0; i < 300; i++)
            {
                var raw = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.03f;
                var o = f.Filter(raw, Dt);
                if (i > 0) { rawSpread += (raw - prevRaw).magnitude; outSpread += (o - prevOut).magnitude; }
                prevRaw = raw; prevOut = o;
            }
            Assert.Less(outSpread, rawSpread * 0.2f, "at least 5x less frame-to-frame movement than the raw shaking hand");
        }

        [Test]
        public void HandMovingSteadily_FollowsWithSmallLag()
        {
            var f = new OneEuroFilter3();
            f.Reset(Vector3.zero);
            Vector3 o = Vector3.zero, raw = Vector3.zero;
            for (int i = 0; i < 144; i++) // 2 s at 0.5 m/s
            {
                raw = Vector3.back * (0.5f * (i + 1) * Dt);
                o = f.Filter(raw, Dt);
            }
            float lag = (raw - o).magnitude;
            Assert.Less(lag, 0.12f, "a walking-speed pull is followed closely");
            Assert.Greater(lag, 0f, "but with a little delay (weight)");
        }
    }
}
