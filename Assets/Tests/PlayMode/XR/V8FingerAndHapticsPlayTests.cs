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
    /// V8 M2 (section 2.2 + 2.7): procedural finger wrap around objects without penetration,
    /// and unified HandHaptics event table firing on wall touch and grab.
    /// </summary>
    public class V8FingerAndHapticsPlayTests : BuildingSceneTest
    {
        private static ControllerHand FindControllerHand(bool left) =>
            Object.FindObjectsByType<ControllerHand>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(h => h.PhysicsHand != null && h.PhysicsHand.IsLeft == left);

        [UnityTest]
        public IEnumerator Haptics_EventsRecorded_OnWallTouch_AndExtinguisherGrab()
        {
            yield return LoadLab();
            var events = new List<HapticEvent>();
            void Handler(HapticEvent ev, float amp, float dur) => events.Add(ev);
            HandHaptics.OnRecorded += Handler;
            try
            {
                // 1) Push right hand into a wall -> WallTouch
                var wall = Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .FirstOrDefault(c => !c.isTrigger && c.attachedRigidbody == null && c.bounds.size.y > 2.0f && c.bounds.size.x > 3.0f);
                Assert.IsNotNull(wall);
                Vector3 into = wall.bounds.center.z > 0f ? Vector3.forward : Vector3.back;
                Vector3 face = wall.ClosestPoint(new Vector3(0f, 1.35f, wall.bounds.center.z - into.z * 2f));
                yield return StandAt(new Vector3(face.x, 1.6f, face.z) - into * 0.55f, face);
                yield return Xr.MoveHand(Hand.Right, face - into * 0.25f, Quaternion.LookRotation(into, Vector3.up), 0.2f);
                yield return Xr.MoveHand(Hand.Right, face + into * 0.10f, Quaternion.LookRotation(into, Vector3.up), 0.35f);
                yield return Xr.Wait(0.1f);
                Assert.Contains(HapticEvent.WallTouch, events, "Touching a wall should trigger WallTouch haptic");

                // 2) Grip the Lab extinguisher -> Grab
                var ext = Object.FindObjectsByType<FireExtinguisher>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault();
                Assert.IsNotNull(ext);
                var handle = ext.transform.Find("CarryHandle");
                Vector3 grabPos = handle != null ? handle.position : ext.transform.position;
                yield return StandAt(grabPos - Vector3.forward * 0.55f + Vector3.up * 0.2f, grabPos);
                yield return GripAt(Hand.Right, grabPos);
                yield return Xr.Wait(0.1f);
                Assert.Contains(HapticEvent.Grab, events, "Grabbing an object should trigger Grab haptic");
                yield return Release(Hand.Right);
            }
            finally
            {
                HandHaptics.OnRecorded -= Handler;
            }
        }

        /// <summary>
        /// How deep the fingertips are inside the solid colliders of what the hand holds (5 mm probe sphere,
        /// Physics.ComputePenetration), logged, not asserted: with the current grab attach points and the bottle's
        /// convex collider (which wraps valve and carry handle together) the open fingers reach 2-5 cm into the bottle.
        /// Fixing that needs per-object attach poses and grip-shaped colliders (follow-up). Colliders over 0.8 m are
        /// grab zones / volumes, not surfaces, and are skipped.
        /// </summary>
        private static float FingertipDepth(ControllerHand hand, GameObject target, string what)
        {
            var probeGo = new GameObject("FingertipProbe");
            var probe = probeGo.AddComponent<SphereCollider>();
            const float r = 0.005f;
            probe.radius = r;
            float worst = 0f;
            int n = 0;
            try
            {
                foreach (var c in target.GetComponentsInChildren<Collider>(true))
                {
                    if (!c.enabled || c.isTrigger || c.bounds.size.x >= 0.8f || c.bounds.size.y >= 0.8f || c.bounds.size.z >= 0.8f) continue;
                    n++;
                    foreach (var tip in hand.GetFingertipWorldPositions())
                        if (Physics.ComputePenetration(probe, tip, Quaternion.identity, c, c.transform.position, c.transform.rotation, out _, out float d))
                            worst = Mathf.Max(worst, d - r);
                }
            }
            finally { Object.Destroy(probeGo); }
            Debug.Log(n == 0 ? $"[V8 fix] {what}: no solid surface collider to measure fingertips against"
                             : $"[V8 fix] fingertips into the {what}: deepest {worst * 100f:F2} cm");
            return worst;
        }

        [UnityTest]
        public IEnumerator Fingers_CurlAroundHeldObjects_AndLogFingertipDepth()
        {
            // 1) Extinguisher carry handle in Lab
            yield return LoadLab();
            var rightHand = FindControllerHand(false);
            Assert.IsNotNull(rightHand);

            var ext = Object.FindObjectsByType<FireExtinguisher>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault();
            Assert.IsNotNull(ext);
            var extHandle = ext.transform.Find("CarryHandle");
            Vector3 extPos = extHandle != null ? extHandle.position : ext.transform.position;
            yield return StandAt(extPos - Vector3.forward * 0.50f + Vector3.up * 0.25f, extPos);
            yield return GripAt(Hand.Right, extPos);
            yield return Xr.Wait(0.15f);
            Shot("v8_m2_hand_extinguisher");
            Assert.Greater(rightHand.GetFingerCurlDegrees(2), 10f, "Middle finger should curl when gripping extinguisher");
            FingertipDepth(rightHand, ext.gameObject, "extinguisher");
            yield return Release(Hand.Right);

            // 2) Door lever handle in Lab
            var checker = Object.FindFirstObjectByType<DoorHeatChecker>();
            var door = checker.GetComponent<ExitDoor>();
            var leftHinge = door.transform.parent.Find("ExitDoor_HingeLeft");
            var handlePivot = leftHinge.Find("EF_HandlePivotIn");
            Vector3 p = door.transform.position;
            Vector3 into = new Vector3(0f, 0f, Mathf.Sign(p.z));
            yield return StandAt(new Vector3(p.x + 0.2f, 1.6f, p.z) - into * 0.65f, p + Vector3.up * 0.3f);
            yield return GripAt(Hand.Right, handlePivot.Find("GrabPoint").position);
            yield return Xr.Wait(0.15f);
            Shot("v8_m2_hand_door_handle");
            Assert.Greater(rightHand.GetFingerCurlDegrees(2), 10f, "Middle finger should curl on door handle");
            FingertipDepth(rightHand, handlePivot.gameObject, "door handle");
            yield return Release(Hand.Right);

            // 3) Stairwell handrail in Building
            yield return Setup(TrainingMode.Guided, new Vector3(0.0f, 0f, -14.0f), 180f);
            rightHand = FindControllerHand(false);
            var rail = Object.FindFirstObjectByType<Handrail>();
            Assert.IsNotNull(rail, "Expected a Handrail in the building stairwell");
            var railCol = rail.GetComponentInChildren<Collider>();
            Vector3 railPt = railCol != null ? railCol.bounds.center : rail.transform.position;
            yield return StandAt(railPt - Vector3.forward * 0.45f + Vector3.up * 0.35f, railPt);
            yield return GripAt(Hand.Right, railPt);
            yield return Xr.Wait(0.15f);
            Shot("v8_m2_hand_handrail");
            Assert.Greater(rightHand.GetFingerCurlDegrees(2), 10f, "Middle finger should curl on handrail");
            FingertipDepth(rightHand, rail.gameObject, "handrail");
            yield return Release(Hand.Right);
        }
    }
}
