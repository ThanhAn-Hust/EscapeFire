using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EscapeFire.Interactions;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// V8 M3 (sections 2.3 + 2.4): heavy extinguisher lift haptic, two-handed horn aiming,
    /// full PASS sequence (Pull pin -> Aim horn -> Squeeze analog trigger -> Sweep) with haptics.
    /// </summary>
    public class V8ExtinguisherPassTests : XRSceneTest
    {
        /// <summary>
        /// The 6 kg bottle trails a fast hand and catches up when the hand stops (weight), and the light settings come
        /// back when it is put down.
        /// </summary>
        [UnityTest]
        public IEnumerator HeavyBottle_TrailsAFastHand_ThenCatchesUp()
        {
            yield return LoadLab();
            var ext = Object.FindObjectsByType<FireExtinguisher>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(e => e.Type == ExtinguisherType.CO2);
            var binding = ext.GetComponent<ExtinguisherXRBinding>();
            var grab = ext.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            var handle = ext.transform.Find("CarryHandle");
            Vector3 grabPos = handle != null ? handle.position : ext.transform.position;
            float sharpBefore = grab.smoothPositionAmount;
            yield return StandAt(grabPos - ext.transform.forward * 0.55f + Vector3.up * 0.25f, grabPos);
            yield return GripAt(Hand.Right, grabPos);
            yield return Xr.MoveHand(Hand.Right, grabPos + Vector3.up * 0.15f, Quaternion.identity, 0.3f);
            yield return Xr.Wait(0.8f);
            Assert.IsTrue(binding.IsHeld);
            Assert.AreEqual(binding.FollowSharpness, grab.smoothPositionAmount, 1e-3f, "held: the bottle follows with its weight");
            Assert.Less(binding.FollowSharpness, ExtinguisherXRBinding.LightFollowSharpness * 0.6f, "6 kg follows slower than a light object");

            Vector3 Offset() => ext.transform.position - Xr.HandPosition(Hand.Right);
            Vector3 rest = Offset();
            Vector3 from = Xr.HandPosition(Hand.Right), to = from + Xr.Camera.transform.right * 0.4f;
            float maxLag = 0f;
            for (float t = 0f; t < 0.15f; t += Time.deltaTime) // a quick 40 cm swing
            {
                Xr.SetHand(Hand.Right, Vector3.Lerp(from, to, t / 0.15f), Quaternion.identity);
                yield return null;
                maxLag = Mathf.Max(maxLag, (Offset() - rest).magnitude);
            }
            Xr.SetHand(Hand.Right, to, Quaternion.identity);
            yield return Xr.Wait(0.8f);
            float settled = (Offset() - rest).magnitude;
            Debug.Log($"[V8 fix] 6 kg bottle: max lag {maxLag * 100f:F1} cm during a 40 cm / 0.15 s swing, {settled * 100f:F1} cm after 0.8 s (follow {binding.FollowSharpness:F1}/s)");
            Assert.Greater(maxLag, 0.04f, "the heavy bottle trails a fast hand");
            Assert.Less(settled, 0.015f, "and catches up once the hand stops");

            yield return Release(Hand.Right);
            yield return Xr.Wait(0.2f);
            Assert.AreEqual(sharpBefore, grab.smoothPositionAmount, 1e-3f, "put down: its own settings are back");
        }

                [UnityTest]
        public IEnumerator PASS_FullSequence_PullAimSqueezeSweep_WithHapticsAndAnalogFlow()
        {
            yield return LoadLab();
            var ext = Object.FindObjectsByType<FireExtinguisher>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(e => e.Type == ExtinguisherType.CO2);
            Assert.IsNotNull(ext, "Expected a CO2 FireExtinguisher in Lab");

            var handle = ext.transform.Find("CarryHandle");
            var pin = ext.GetComponentInChildren<ExtinguisherPin>();
            var horn = ext.GetComponentInChildren<ExtinguisherHorn>();
            var mount = ext.GetComponent<ExtinguisherMount>();
            Assert.IsNotNull(pin);
            Assert.IsNotNull(horn);
            Assert.IsNotNull(mount);

            var events = new List<HapticEvent>();
            void Handler(HapticEvent ev, float amp, float dur) => events.Add(ev);
            HandHaptics.OnRecorded += Handler;
            try
            {
                Vector3 grabPos = handle != null ? handle.position : ext.transform.position;
                yield return StandAt(grabPos - ext.transform.forward * 0.55f + Vector3.up * 0.25f, grabPos);

                // 1) Lift heavy bottle off bracket with Right hand
                yield return GripAt(Hand.Right, grabPos);
                yield return Xr.MoveHand(Hand.Right, grabPos + Vector3.up * 0.08f, Quaternion.identity, 0.25f);
                yield return Xr.Wait(0.1f);
                Assert.IsFalse(mount.IsMounted, "Lifting bottle 8 cm should detach it from wall bracket");
                Assert.Contains(HapticEvent.HeavyLift, events, "Lifting heavy bottle should trigger HeavyLift haptic");

                // 2) Pull safety pin (P) with Left hand along pin axis
                Vector3 pinPos = pin.transform.position;
                Vector3 pullAxis = ext.transform.right;
                yield return GripAt(Hand.Left, pinPos);
                yield return Xr.MoveHand(Hand.Left, pinPos + pullAxis * 0.10f, Quaternion.identity, 0.35f);
                yield return Release(Hand.Left);
                Assert.IsTrue(ext.IsPinPulled, "Pulling pin ring should pull safety pin");
                Assert.Contains(HapticEvent.PinPull, events, "Pulling pin should trigger PinPull haptic");

                // 3) Aim horn (A) with Left hand
                yield return GripAt(Hand.Left, horn.transform.position);
                yield return Xr.Wait(0.1f);
                Assert.IsTrue(horn.IsHeld, "Left hand should hold the extinguisher horn");

                // 4) Squeeze analog trigger (S) & Sweep (S)
                Xr.Trigger(Hand.Right, 0.40f);
                yield return Xr.Wait(0.1f);
                Assert.IsFalse(ext.IsSpraying, "Touch below MinSqueeze (0.6) should not spray");

                Xr.Trigger(Hand.Right, 0.75f);
                yield return Xr.Wait(0.15f);
                Assert.IsTrue(ext.IsSpraying, "Squeeze above MinSqueeze should spray");
                Assert.AreEqual(0.75f, ext.Flow, 0.08f);

                Xr.Trigger(Hand.Right, 1.0f);
                yield return Xr.MoveHand(Hand.Left, horn.transform.position + Vector3.right * 0.2f, Quaternion.identity, 0.25f);
                Assert.AreEqual(1.0f, ext.Flow, 0.08f);
                Assert.Contains(HapticEvent.Spray, events, "Spraying should trigger Spray haptic");

                // 5) Low-pressure setup (scenario setup to test empty-bottle haptic without waiting 12s)
                ext.SetLowPressure(0.4f);
                yield return Xr.Wait(0.6f);
                Assert.IsTrue(ext.IsEmpty, "Bottle should become empty after 0.4s low-pressure spray");
                yield return Xr.Wait(0.15f);
                Assert.Contains(HapticEvent.EmptyExtinguisher, events, "Squeezing empty bottle should trigger EmptyExtinguisher haptic");

                Xr.Trigger(Hand.Right, 0f);
                yield return Release(Hand.Left);
                yield return Release(Hand.Right);
            }
            finally
            {
                HandHaptics.OnRecorded -= Handler;
            }
        }
    }
}
