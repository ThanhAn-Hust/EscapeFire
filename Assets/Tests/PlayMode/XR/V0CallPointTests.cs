using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EscapeFire.Interactions;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>V0.3 / B.1-1 — the manual call point is pressed with a fingertip, firmly, towards the wall.</summary>
    public class V0CallPointTests : XRSceneTest
    {
        private FireAlarmButton _alarm;
        private Vector3 _face, _into;

        private IEnumerator Setup()
        {
            yield return LoadLab();
            _alarm = Object.FindFirstObjectByType<FireAlarmButton>();
            Vector3 p = _alarm.transform.position;
            _into = Mathf.Abs(p.x) > Mathf.Abs(p.z) ? new Vector3(Mathf.Sign(p.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(p.z));
            var col = _alarm.GetComponent<Collider>();
            _face = col.ClosestPoint(p - _into * 1f);
            var eye = new Vector3(_face.x, 1.62f, _face.z) - _into * 0.55f;
            yield return StandAt(eye, _face);
        }

        [UnityTest]
        public IEnumerator Poke_Firmly_RaisesAlarm()
        {
            yield return Setup();
            yield return Poke(Hand.Right, _face, _into, 0.015f);
            Shot("poke_pressed");
            Assert.IsTrue(_alarm.IsActivated, "a firm fingertip press must raise the alarm");
        }

        [UnityTest]
        public IEnumerator Poke_LightTouch_DoesNothing()
        {
            yield return Setup();
            yield return Poke(Hand.Right, _face, _into, 0.002f);
            Assert.IsFalse(_alarm.IsActivated, "brushing the face (2 mm) is not a press");
        }

        /// <summary>Puts the visible index fingertip on the T handle, then moves the hand straight down.</summary>
        private IEnumerator PullDown(bool squeeze, float down)
        {
            Quaternion rot = Quaternion.LookRotation(_into);
            Xr.SetHand(Hand.Right, _face - _into * 0.25f, rot);
            yield return Xr.Wait(0.4f);
            Vector3 tip = PokeTip(Hand.Right).position - Xr.HandPosition(Hand.Right);
            Vector3 at = _face - _into * 0.012f - tip;
            yield return Xr.MoveHand(Hand.Right, at, rot, 0.4f);
            if (squeeze) { Xr.Grip(Hand.Right, true); yield return Xr.Wait(0.2f); }
            Assert.IsFalse(_alarm.IsActivated, "touching the handle is not an alarm yet");
            yield return Xr.MoveHand(Hand.Right, at + Vector3.down * down, rot, 0.4f);
            yield return Xr.Wait(0.1f);
            Xr.Grip(Hand.Right, false);
        }

        [UnityTest]
        public IEnumerator Pull_HandleDown_OpenHand_RaisesAlarm()
        {
            yield return Setup();
            yield return PullDown(false, 0.06f);
            Shot("pulled_down");
            Assert.IsTrue(_alarm.IsActivated, "the T handle is pulled down with the fingers");
            yield return Xr.MoveHand(Hand.Right, _face - _into * 0.35f + Vector3.down * 0.3f, Quaternion.LookRotation(_into), 0.4f);
            yield return Xr.Wait(0.5f);
            var handle = _alarm.GetComponent<CallPointHand>();
            Assert.Greater(Vector3.Angle(handle.HandlePivot.up, Vector3.up), 60f, "the T handle is seen lying down, and stays there");
            Assert.IsEmpty(_alarm.GetComponentsInChildren<TMPro.TMP_Text>(true), "no words: the room shows it");
            var beacons = Object.FindFirstObjectByType<EscapeFire.Hazards.AlarmBeacons>();
            Assert.IsTrue(beacons.Flashing, "the red lamps flash");
            bool lit = false, dark = false;
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                foreach (var l in beacons.GetComponentsInChildren<Light>()) { if (l.enabled) { if (!lit) Shot("alarm_lamps"); lit = true; } else dark = true; }
                yield return null;
            }
            Assert.IsTrue(lit && dark, "on and off");
        }

        [UnityTest]
        public IEnumerator Pull_HandleDown_Gripping_RaisesAlarm()
        {
            yield return Setup();
            yield return PullDown(true, 0.06f);
            Assert.IsTrue(_alarm.IsActivated, "the T handle is gripped and pulled down");
        }

        [UnityTest]
        public IEnumerator Touch_WithSmallShake_DoesNothing()
        {
            yield return Setup();
            yield return PullDown(false, 0.015f);
            Assert.IsFalse(_alarm.IsActivated, "a 1.5 cm shake of the hand is not a pull");
            yield return Xr.MoveHand(Hand.Right, _face - _into * 0.35f, Quaternion.LookRotation(_into), 0.4f);
            yield return Xr.Wait(0.6f);
            Assert.Less(_alarm.GetComponent<CallPointHand>().HandleDown, 0.02f, "let go early, the handle springs back up");
        }

        [UnityTest]
        public IEnumerator Point_FromAfar_AndTrigger_RaisesAlarm()
        {
            yield return Setup();
            yield return StandAt(new Vector3(_face.x, 1.5f, _face.z) - _into * 1.8f, _face);
            var ray = System.Array.Find(Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(FindObjectsSortMode.None),
                i => i.GetComponentInParent<EscapeFire.Player.ControllerHand>().name.StartsWith("Right")).curveOrigin;
            yield return AimAt(ray, _face + Vector3.right * 0.6f);
            Xr.Trigger(Hand.Right, 1f);
            yield return Xr.Wait(0.2f);
            Assert.IsFalse(_alarm.IsActivated, "pointing at the wall beside it does nothing");
            var target = _alarm.GetComponent<IRayTarget>();
            Assert.IsFalse(target.AcceptsRay, "ray not gold beside the switch");
            Xr.Trigger(Hand.Right, 0f);
            yield return Xr.Wait(0.2f);
            yield return AimAt(ray, _face);
            yield return Xr.Wait(0.3f);
            Assert.IsFalse(_alarm.IsActivated, "pointing alone does nothing");
            Assert.IsTrue(target.AcceptsRay, "ray gold on the switch: a press works");
            Xr.Trigger(Hand.Right, 1f);
            yield return Xr.Wait(0.2f);
            Shot("pointed_and_pressed");
            Xr.Trigger(Hand.Right, 0f);
            Assert.IsTrue(_alarm.IsActivated, "ray on the switch + trigger raises the alarm");
            Assert.IsFalse(target.AcceptsRay, "nothing left to press");
        }

        private IEnumerator AimAt(Transform ray, Vector3 target)
        {
            for (int i = 0; i < 4; i++)
            {
                Quaternion fix = Quaternion.FromToRotation(ray.forward, target - ray.position);
                Xr.SetHand(Hand.Right, Xr.HandPosition(Hand.Right), fix * Xr.HandRotation(Hand.Right));
                yield return Xr.Wait(0.1f);
            }
        }

        [UnityTest]
        public IEnumerator Grip_Fist_DoesNothing()
        {
            yield return Setup();
            Xr.Grip(Hand.Right, true); // a closed hand first: reaching in with the finger out would be a press
            yield return Xr.Wait(0.2f);
            yield return Xr.MoveHand(Hand.Right, _face - _into * 0.03f, Quaternion.LookRotation(_into), 0.4f);
            yield return Xr.Wait(0.3f);
            yield return Xr.MoveHand(Hand.Right, _face - _into * 0.3f, Quaternion.LookRotation(_into), 0.3f);
            Xr.Grip(Hand.Right, false);
            yield return Xr.Wait(0.2f);
            Assert.IsFalse(_alarm.IsActivated, "a call point is pressed, not grabbed");
        }
    }
}
