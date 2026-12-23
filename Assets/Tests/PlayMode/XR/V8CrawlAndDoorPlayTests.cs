using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EscapeFire.Core;
using EscapeFire.Interactions;
using EscapeFire.Player;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// V8 M5 (sections 2.5 + 2.6): hand-over-hand crawling under smoke without thumbstick,
    /// and PushBarDoor self-closing + body-holding when hands are busy.
    /// </summary>
    public class V8CrawlAndDoorPlayTests : BuildingSceneTest
    {
        [UnityTest]
        public IEnumerator HandCrawl_MovesForwardUnderSmoke_WithoutThumbstick()
        {
            yield return LoadLab();
            var crawl = Xr.Origin.GetComponent<HandCrawlLocomotion>();
            var posture = Xr.Origin.GetComponent<PostureLocomotion>();
            Assert.IsNotNull(crawl, "HandCrawlLocomotion should be added by PostureLocomotion");

            Vector3 startOrigin = Xr.Origin.transform.position;
            float headY = TrackingHeadY(0.85f); // crouched/crawling under smoke
            float handY = TrackingHeadY(0.12f); // hand near the floor
            Xr.SetHeadTracking(new Vector3(0f, headY, 0f), 0f);
            Xr.Thumbstick(Hand.Left, Vector2.zero);

            // 3 alternating hand-over-hand floor-grab-and-pull strokes
            for (int stroke = 0; stroke < 3; stroke++)
            {
                Hand h = (stroke % 2 == 0) ? Hand.Right : Hand.Left;
                float xOff = (h == Hand.Right) ? 0.22f : -0.22f;
                Vector3 reach = new Vector3(xOff, handY, 0.55f);
                Vector3 pull = new Vector3(xOff, handY, 0.20f);

                Xr.SetHandTracking(h, reach, Quaternion.identity);
                yield return Xr.Wait(0.08f);
                Xr.Grip(h, true);
                yield return Xr.Wait(0.06f);
                Assert.AreNotEqual(Posture.Standing, posture.Current, "Head must remain low while crawling");

                const int steps = 8;
                for (int s = 1; s <= steps; s++)
                {
                    Xr.SetHandTracking(h, Vector3.Lerp(reach, pull, s / (float)steps), Quaternion.identity);
                    yield return null;
                }
                Xr.Grip(h, false);
                yield return Xr.Wait(0.05f);
            }

            float moved = Vector3.Distance(
                new Vector3(startOrigin.x, 0f, startOrigin.z),
                new Vector3(Xr.Origin.transform.position.x, 0f, Xr.Origin.transform.position.z));
            Debug.Log($"[V8 M5] hand crawl distance = {crawl.TotalCrawlDistance:F2} m, rig moved = {moved:F2} m");
            Assert.Greater(crawl.TotalCrawlDistance, 0.5f, "Hand crawl distance should exceed 0.5 m");
            Assert.Greater(moved, 0.5f, "XR Origin should advance > 0.5 m without thumbstick");
            // 3 strokes of 35 cm: the rig moves as far as the hands pulled, not further (no self-propelling drift)
            Assert.Less(moved, 3 * 0.35f * 1.1f, "the rig moves no further than the hands pulled");
            Vector3 after = Flat0(Xr.Origin.transform.position);
            float crawled = crawl.TotalCrawlDistance;
            yield return Xr.Wait(0.6f);
            Assert.AreEqual(crawled, crawl.TotalCrawlDistance, 1e-4f, "hands let go: no more crawling");
            Assert.Less(Vector3.Distance(after, Flat0(Xr.Origin.transform.position)), 0.01f, "hands let go: the rig stops at once (along the floor)");
        }

        /// <summary>Standing upright, hands hanging by the sides (well below a door's push bar).</summary>
        private void StandHandsDown(float yaw)
        {
            float headY = TrackingHeadY(1.6f);
            Vector3 spot = new Vector3(PlayAreaSpot.x, headY, PlayAreaSpot.z);
            Xr.SetHeadTracking(spot, yaw);
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Xr.SetHandTracking(Hand.Left, spot + Xr.TrackingSpace.InverseTransformDirection(q * new Vector3(-0.3f, -0.95f, 0f)), q);
            Xr.SetHandTracking(Hand.Right, spot + Xr.TrackingSpace.InverseTransformDirection(q * new Vector3(0.3f, -0.95f, 0f)), q);
        }

        private static Vector3 Flat0(Vector3 v) { v.y = 0f; return v; }

        /// <summary>
        /// Kneeling at Nam with both hands under his arms (low, grip held) and drawing the hands in is the Rautek hold,
        /// not crawling: the learner must not slide towards him.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator HandCrawl_DoesNotFire_WhileHoldingAVictimLow()
        {
            yield return Setup(TrainingMode.Guided, new Vector3(0.3f, 0f, -13.15f), 0f);
            var crawl = Xr.Origin.GetComponent<HandCrawlLocomotion>();
            var v = GameObject.Find("[RESCUE_V3]").transform.Find("Victim_Nam").GetComponent<EscapeFire.NPC.VictimBody>();
            yield return KneelAndGrip(v, true);
            Assert.IsTrue(v.IsDragged, "Rautek hold with both hands");
            Vector3 start = Xr.Origin.transform.position;
            float crawlStart = crawl.TotalCrawlDistance;
            Vector3 look = Flat(v.ChestPoint - Xr.Camera.transform.position);
            for (int s = 1; s <= 20; s++) // both hands drawn 25 cm towards the rescuer, still low
            {
                Vector3 back = -look * (0.25f * s / 20f);
                Xr.SetHand(Hand.Left, v.Armpit(true) + back, Quaternion.LookRotation(look));
                Xr.SetHand(Hand.Right, v.Armpit(false) + back, Quaternion.LookRotation(look));
                yield return null;
            }
            yield return Xr.Wait(0.3f);
            Vector3 d = Xr.Origin.transform.position - start; d.y = 0f;
            Debug.Log($"[V8 fix] rig moved {d.magnitude * 100f:F1} cm while holding Nam, crawl {crawl.TotalCrawlDistance - crawlStart:F2} m");
            Assert.AreEqual(crawlStart, crawl.TotalCrawlDistance, 1e-4f, "no hand-crawl while the hands hold the victim");
            Assert.Less(d.magnitude, 0.02f, "the rescuer did not slide towards the victim");
        }

        /// <summary>Standing right at a closed fire door, on either side, does not open it: the bar must be pushed.</summary>
        [UnityTest]
        public IEnumerator PushBarDoor_Closed_DoesNotOpen_ByStandingAtIt()
        {
            yield return Setup(TrainingMode.Guided, new Vector3(0.2f, 0f, -12.4f), 180f);
            var door = Door("StairwellA", "FireDoor_F3");
            var barCol = door.GetComponentsInChildren<Collider>(true).FirstOrDefault(c => c.name.ToLowerInvariant().Contains("bar") || c.bounds.size.y < 0.25f);
            Vector3 barCenter = barCol != null ? barCol.bounds.center : door.transform.position + Vector3.up * 1.0f;
            StandHandsDown(180f); // hands hanging by the sides before stepping up to the door
            yield return Xr.Wait(0.3f);
            foreach (float dz in new[] { 0.25f, 0.15f, -0.2f }) // in front of the bar (push side), then behind the leaf
            {
                // Scenario setup: the learner stands this close to the closed door, hands down
                PlaceRig(new Vector3(barCenter.x, 0f, barCenter.z + dz));
                StandHandsDown(180f); // not Body(): its hands are held in front of the chest, i.e. on the bar
                yield return Xr.Wait(1.0f);
                Assert.IsFalse(door.IsOpen, $"closed fire door opened with the learner standing {dz:F2} m from the bar");
            }
        }

        [UnityTest]
        public IEnumerator PushBarDoor_SelfCloses_AndBodyHoldsDoorOpen()
        {
            yield return Setup(TrainingMode.Guided, new Vector3(0.2f, 0f, -12.4f), 180f);
            var door = Door("StairwellA", "FireDoor_F3");
            Assert.IsFalse(door.IsOpen);

            var barCol = door.GetComponentsInChildren<Collider>(true).FirstOrDefault(c => c.name.ToLowerInvariant().Contains("bar") || c.bounds.size.y < 0.25f);
            Vector3 barCenter = barCol != null ? barCol.bounds.center : door.transform.position + Vector3.up * 1.0f;

            // 1) Push bar open with right hand, then step back and verify self-close
            yield return Xr.MoveHand(Hand.Right, barCenter + Vector3.forward * 0.25f, Quaternion.LookRotation(Vector3.back, Vector3.up), 0.15f);
            yield return Xr.MoveHand(Hand.Right, barCenter - Vector3.forward * 0.15f, Quaternion.LookRotation(Vector3.back, Vector3.up), 0.5f);
            yield return Xr.Wait(0.4f);
            Assert.IsTrue(door.IsOpen, "Door should open when bar is pushed");

            yield return Xr.MoveHand(Hand.Right, barCenter + Vector3.forward * 0.6f, Quaternion.LookRotation(Vector3.back, Vector3.up), 0.2f);
            yield return Xr.Wait(5.2f);
            Assert.IsFalse(door.IsOpen, "Fire door should self-close after holdOpenSeconds + closeSeconds");

            // 2) Push open again, pull hands away, and hold door open with body/shoulder in doorway
            yield return Xr.MoveHand(Hand.Right, barCenter - Vector3.forward * 0.15f, Quaternion.LookRotation(Vector3.back, Vector3.up), 0.5f);
            yield return Xr.Wait(0.3f);
            Assert.IsTrue(door.IsOpen);
            yield return Xr.MoveHand(Hand.Right, barCenter + Vector3.forward * 0.8f, Quaternion.LookRotation(Vector3.back, Vector3.up), 0.15f);

            // Scenario setup: place body right at the doorway/bar threshold (hands idle)
            PlaceRig(new Vector3(barCenter.x, 0f, barCenter.z + 0.1f));
            Body(180f);
            yield return Xr.Wait(2.6f); // longer than holdOpenSeconds (2.0s)
            Assert.IsTrue(door.IsOpen, "Body/shoulder in doorway should keep the door held open without hands");
        }
    }
}
