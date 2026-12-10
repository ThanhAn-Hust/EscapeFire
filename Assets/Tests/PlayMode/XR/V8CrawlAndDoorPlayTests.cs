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
