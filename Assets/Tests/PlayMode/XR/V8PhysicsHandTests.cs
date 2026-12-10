using System.Collections;
using System.Collections.Generic;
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
    /// V8 M1 (section 2.1): PD-driven Rigidbody hand stops at walls (< 1 cm penetration), shows ghost hand when
    /// separated > 3 cm, teleports back when snagged > 30 cm, reduces controller jitter, and pushes doors physically.
    /// </summary>
    public class V8PhysicsHandTests : BuildingSceneTest
    {
        private static PhysicsHand FindHand(bool left) =>
            Object.FindObjectsByType<PhysicsHand>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(h => h.IsLeft == left);

        [UnityTest]
        public IEnumerator Hand_PushedIntoWall_PenetratesLessThan1Cm_ShowsGhost_AndTeleportsWhenStuck()
        {
            yield return LoadLab();
            var hand = FindHand(false);
            Assert.IsNotNull(hand, "Right PhysicsHand should be initialized on Right Controller");

            // Find a solid static wall collider in the Lab room.
            var wall = Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                // a thin wall running along x (the test pushes along z); FindObjectsByType has no fixed order, and a
                // thick block picked by chance put the hand 4.8 m "inside" it in a full-suite run, so pick deterministically
                .Where(c => !c.isTrigger && c.attachedRigidbody == null && c.bounds.size.y > 2.0f && c.bounds.size.x > 3.0f && c.bounds.size.z < 0.4f)
                .OrderBy(c => new Vector2(c.bounds.center.x, c.bounds.center.z).sqrMagnitude).ThenBy(c => c.name)
                .FirstOrDefault();
            Assert.IsNotNull(wall, "Expected a solid Lab wall collider");

            // Stand 0.55 m in front of the wall face, facing into the wall.
            Vector3 wallCenter = wall.bounds.center;
            Vector3 into = wallCenter.z > 0f ? Vector3.forward : Vector3.back;
            Vector3 face = wall.ClosestPoint(new Vector3(0f, 1.35f, wallCenter.z - into.z * 2f));
            Vector3 standEye = new Vector3(face.x, 1.6f, face.z) - into * 0.55f;
            yield return StandAt(standEye, face);

            // Push controller 10 cm past the wall face.
            Vector3 startHand = face - into * 0.25f;
            Vector3 pastWall10Cm = face + into * 0.10f;
            yield return Xr.MoveHand(Hand.Right, startHand, Quaternion.LookRotation(into, Vector3.up), 0.2f);
            yield return Xr.MoveHand(Hand.Right, pastWall10Cm, Quaternion.LookRotation(into, Vector3.up), 0.4f);
            yield return Xr.Wait(0.15f);

            bool overlapping = Physics.ComputePenetration(
                hand.Collider, hand.Body.position, hand.Body.rotation,
                wall, wall.transform.position, wall.transform.rotation,
                out _, out float penDist);
            float penCm = overlapping ? penDist * 100f : 0f;
            Debug.Log($"[V8 M1] wall penetration = {penCm:F2} cm, separation = {hand.Separation * 100f:F1} cm, ghost = {hand.IsGhostVisible}");
            Assert.Less(penDist, 0.01f, $"Hand penetrated wall by {penCm:F2} cm (>= 1 cm)");
            Assert.Greater(hand.Separation, 0.03f, "Hand should stay stopped at wall while controller is 10 cm inside");
            Assert.IsTrue(hand.IsGhostVisible, "Ghost hand should appear when separated > 3 cm");

            // Now move controller 50 cm up into open air (> 30 cm away from stopped hand).
            Vector3 clearAbove = startHand + Vector3.up * 0.50f;
            Xr.SetHand(Hand.Right, clearAbove, Quaternion.LookRotation(into, Vector3.up));
            for (int i = 0; i < 20; i++) yield return new WaitForFixedUpdate();
            Debug.Log($"[V8 M1] after teleport: sep={hand.Separation:F3}, rb={hand.Body.position}, raw={hand.RawTargetPosition}");
            Assert.Less(hand.Separation, 0.05f, "Hand should teleport to controller when separated > 30 cm");
        }

        [UnityTest]
        public IEnumerator Hand_ShakyControllerAtRest_JittersLessThanController()
        {
            yield return LoadLab();
            var hand = FindHand(false);
            Assert.IsNotNull(hand);

            Vector3 basePos = new Vector3(0.25f, 1.3f, 0.3f);
            Quaternion rot = Quaternion.identity;
            yield return StandAt(new Vector3(0f, 1.6f, 0f), new Vector3(0f, 1.3f, 1f));
            yield return Xr.MoveHand(Hand.Right, basePos, rot, 0.3f);
            yield return Xr.Wait(0.2f);

            var rng = new System.Random(42);
            var ctrlSamples = new List<Vector3>();
            var handSamples = new List<Vector3>();

            for (int i = 0; i < 72; i++)
            {
                Vector3 jitter = new Vector3(
                    ((float)rng.NextDouble() * 2f - 1f) * 0.015f,
                    ((float)rng.NextDouble() * 2f - 1f) * 0.015f,
                    ((float)rng.NextDouble() * 2f - 1f) * 0.015f);
                Vector3 target = basePos + jitter;
                Xr.SetHand(Hand.Right, target, rot);
                yield return new WaitForFixedUpdate();
                ctrlSamples.Add(hand.RawTargetPosition);
                handSamples.Add(hand.Body.position);
            }

            float ctrlRms = RmsFromMean(ctrlSamples);
            float handRms = RmsFromMean(handSamples);
            Debug.Log($"[V8 M1] jitter RMS: controller = {ctrlRms * 100f:F2} cm, physics hand = {handRms * 100f:F2} cm (ratio {handRms / ctrlRms:F2})");
            Assert.Less(handRms, ctrlRms * 0.65f, "Physics hand should filter out controller rest jitter");
        }

        [UnityTest]
        public IEnumerator Hand_PushesPushBarDoor_WithoutGripping_OpensDoor()
        {
            // Scenario setup: place learner directly in front of FireDoor_F3 in the building corridor.
            yield return Setup(TrainingMode.Guided, new Vector3(0.2f, 0f, -12.4f), 180f);
            var door = Door("StairwellA", "FireDoor_F3");
            Assert.IsFalse(door.IsOpen);

            var barCol = door.GetComponentsInChildren<Collider>(true).FirstOrDefault(c => c.name.ToLowerInvariant().Contains("bar") || c.bounds.size.y < 0.25f);
            Vector3 barCenter = barCol != null ? barCol.bounds.center : door.transform.position + Vector3.up * 1.0f;
            Vector3 start = barCenter + Vector3.forward * 0.25f;
            Vector3 pushThrough = barCenter - Vector3.forward * 0.15f;

            // Grip remains 0 (open hand pushing the bar physically).
            yield return Xr.MoveHand(Hand.Right, start, Quaternion.LookRotation(Vector3.back, Vector3.up), 0.2f);
            yield return Xr.MoveHand(Hand.Right, pushThrough, Quaternion.LookRotation(Vector3.back, Vector3.up), 0.6f);
            yield return Xr.Wait(0.4f);

            Assert.IsTrue(door.IsOpen, "Open physics hand pushing the bar should open the PushBarDoor without gripping");
        }

        [UnityTest]
        public IEnumerator Hand_PushesLabDoor_AfterTurningHandle_WithoutGrippingLeaf_OpensDoor()
        {
            yield return LoadLab();
            var checker = Object.FindFirstObjectByType<DoorHeatChecker>();
            var door = checker.GetComponent<ExitDoor>();
            var leftHinge = door.transform.parent.Find("ExitDoor_HingeLeft");
            var handlePivot = leftHinge.Find("EF_HandlePivotIn");

            Vector3 p = door.transform.position;
            Vector3 into = new Vector3(0f, 0f, Mathf.Sign(p.z));
            Vector3 eye = new Vector3(p.x + 0.2f, 1.6f, p.z) - into * 0.7f;
            yield return StandAt(eye, p + Vector3.up * 0.3f);

            // Step 1: Turn and hold the spring-loaded lever handle down with Left hand.
            yield return GripAt(Hand.Left, handlePivot.Find("GrabPoint").position);
            yield return ArcMove(Hand.Left, handlePivot.position, handlePivot.forward, 40f, 0.5f);
            Assert.Greater(Mathf.Abs(handlePivot.GetComponent<HingeGrab>().Angle), 25f);

            // Step 2: Push the door leaf open with Right open physics hand (no grip).
            Vector3 leafPoint = new Vector3(Mathf.Lerp(leftHinge.position.x, p.x, 0.5f), p.y, p.z);
            yield return Xr.MoveHand(Hand.Right, leafPoint - into * 0.15f, Quaternion.LookRotation(into, Vector3.up), 0.2f);
            yield return Xr.MoveHand(Hand.Right, leafPoint + into * 0.22f, Quaternion.LookRotation(into, Vector3.up), 0.8f);
            yield return Xr.Wait(0.4f);
            yield return Release(Hand.Left);

            Assert.IsTrue(door.IsOpen, "Unlatched ExitDoor should swing open when pushed by the open physics hand");
        }

        private static float RmsFromMean(List<Vector3> pts)
        {
            Vector3 mean = Vector3.zero;
            for (int i = 0; i < pts.Count; i++) mean += pts[i];
            mean /= pts.Count;
            float sum = 0f;
            for (int i = 0; i < pts.Count; i++) sum += (pts[i] - mean).sqrMagnitude;
            return Mathf.Sqrt(sum / pts.Count);
        }
    }
}
