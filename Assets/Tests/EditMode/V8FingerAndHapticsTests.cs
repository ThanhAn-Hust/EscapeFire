using System;
using System.Collections.Generic;
using NUnit.Framework;
using EscapeFire.Interactions;

namespace EscapeFire.Tests
{
    public class V8FingerAndHapticsTests
    {
        [Test]
        public void FingerCurl_RelaxedPointingAndFist()
        {
            // Relaxed
            Assert.AreEqual(0f, FingerCurlMath.ComputeDesiredCurl(false, false, 0f, 0f), 1e-5f);
            Assert.AreEqual(0f, FingerCurlMath.ComputeDesiredCurl(true, false, 0f, 0f), 1e-5f);

            // Pointing: grip=1, trigger=0 -> index stays straight (0), middle/ring/little curl (1)
            Assert.AreEqual(0f, FingerCurlMath.ComputeDesiredCurl(true, false, 1f, 0f), 1e-5f);
            Assert.AreEqual(1f, FingerCurlMath.ComputeDesiredCurl(false, false, 1f, 0f), 1e-5f);

            // Fist: grip=1, trigger=1 -> index=1, thumb=0.6, others=1
            Assert.AreEqual(1f, FingerCurlMath.ComputeDesiredCurl(true, false, 1f, 1f), 1e-5f);
            Assert.AreEqual(0.6f, FingerCurlMath.ComputeDesiredCurl(false, true, 1f, 1f), 1e-5f);
        }

        [Test]
        public void ResolveContactCurl_StopsAtObjectSurface()
        {
            Assert.AreEqual(37.5f, FingerCurlMath.ResolveContactCurl(1f, 0.5f, 75f), 1e-4f);
            Assert.AreEqual(30f, FingerCurlMath.ResolveContactCurl(0.4f, 0.8f, 75f), 1e-4f);
        }

        [Test]
        public void HandHaptics_AllEventsHavePositivePatterns_AndRecordViaTrigger()
        {
            var recorded = new List<(HapticEvent ev, float amp, float dur)>();
            void Handler(HapticEvent ev, float amp, float dur) => recorded.Add((ev, amp, dur));
            HandHaptics.OnRecorded += Handler;
            try
            {
                foreach (HapticEvent ev in Enum.GetValues(typeof(HapticEvent)))
                {
                    var p = HandHaptics.GetPattern(ev);
                    Assert.Greater(p.Amplitude, 0f, $"Amplitude missing for {ev}");
                    Assert.Greater(p.Duration, 0f, $"Duration missing for {ev}");
                    HandHaptics.Record(ev);
                }
                Assert.AreEqual(Enum.GetValues(typeof(HapticEvent)).Length, recorded.Count);
            }
            finally
            {
                HandHaptics.OnRecorded -= Handler;
            }
        }
    }
}
