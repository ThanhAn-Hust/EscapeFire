using NUnit.Framework;
using UnityEngine;
using EscapeFire.Interactions;

namespace EscapeFire.Tests
{
    public class V8CrawlAndDoorTests
    {
        [Test]
        public void CanCrawl_RequiresLowHead_LowHand_AndGrip()
        {
            float cal = 1.65f;
            Assert.IsTrue(HandCrawlMath.CanCrawl(0.85f, cal, 0.12f, true));
            Assert.IsFalse(HandCrawlMath.CanCrawl(1.60f, cal, 0.12f, true), "Standing cannot hand-crawl");
            Assert.IsFalse(HandCrawlMath.CanCrawl(0.85f, cal, 0.80f, true), "Hand too high above floor");
            Assert.IsFalse(HandCrawlMath.CanCrawl(0.85f, cal, 0.12f, false), "Grip required");
        }

        [Test]
        public void ComputePullDelta_MovesOppositeToHandPull_AndIgnoresY()
        {
            Vector3 prev = new Vector3(0.2f, 0.15f, 0.55f);
            Vector3 curr = new Vector3(0.2f, 0.18f, 0.30f); // pulled hand backward by 0.25m in local Z
            Vector3 delta = HandCrawlMath.ComputePullDelta(prev, curr);
            Assert.AreEqual(0f, delta.y, 1e-5f);
            Assert.Greater(delta.z, 0.20f);
        }
    }
}
