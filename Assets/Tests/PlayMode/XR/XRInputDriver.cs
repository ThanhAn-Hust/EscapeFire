using System;
using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using Object = UnityEngine.Object;

namespace EscapeFire.Tests.PlayMode.XR
{
    public enum Hand { Left, Right }

    /// <summary>
    /// Headset-free VR driver for PlayMode tests and demo recordings. It replaces the keyboard simulator with an
    /// HMD and two controllers created as Input System devices (the same device types the XR Interaction
    /// Simulator uses), and feeds them world-space poses and grip / trigger values every frame. The XR rig and
    /// XRI interactors then react exactly as they do to a real headset: nothing in the game is called directly.
    /// </summary>
    public sealed class XRInputDriver : IDisposable
    {
        private readonly XRSimulatedHMD _hmd;
        private readonly XRSimulatedController _left, _right;
        private XRSimulatedHMDState _hs;
        private XRSimulatedControllerState _ls, _rs;
        private readonly Pump _pump;
        private readonly InputSettings.BackgroundBehavior _bgWas;
        private readonly InputSettings.EditorInputBehaviorInPlayMode _editorWas;

        public XROrigin Origin { get; }

        /// <summary>Hand movements take this many times longer (recordings: a pace a viewer can follow).</summary>
        public float HandPace { get; set; } = 1f;

        /// <summary>
        /// Recordings: a hand that is not doing anything is held up in view, pointing at the thing the learner is about
        /// to use, as a person does, instead of hanging below the picture. The test still reads and moves its own pose.
        /// </summary>
        public static bool ShowHands;
        private readonly IdleHand[] _idle = { new IdleHand(), new IdleHand() };
        private readonly System.Collections.Generic.List<Transform> _targets = new System.Collections.Generic.List<Transform>();
        private float _nextScan;

        private sealed class IdleHand
        {
            public float Weight, BusyUntil;
            public bool Keep;
            public Vector3 Pos;
            public Quaternion Rot = Quaternion.identity;
        }

        /// <summary>The hand is doing something without gripping (feeling a wall, testing a door): leave it where it is.</summary>
        public void Keep(Hand hand, bool on) => _idle[(int)hand].Keep = on;

        /// <summary>The hand has finished its movement: an idle hand comes up into view at once.</summary>
        public void Relax(Hand hand) => _idle[(int)hand].BusyUntil = 0f;

        public Transform TrackingSpace => Origin.CameraFloorOffsetObject != null ? Origin.CameraFloorOffsetObject.transform : Origin.transform;
        public Camera Camera => Origin.Camera;

        private XRInputDriver(XROrigin origin)
        {
            Origin = origin;
            // Batchmode / an unfocused Game view never has focus: without this the Input System resets the
            // simulated devices every frame and the rig never moves.
            _bgWas = InputSystem.settings.backgroundBehavior;
            _editorWas = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _hmd = InputSystem.AddDevice<XRSimulatedHMD>("EF Test HMD");
            _left = InputSystem.AddDevice<XRSimulatedController>("EF Test Left");
            _right = InputSystem.AddDevice<XRSimulatedController>("EF Test Right");
            InputSystem.SetDeviceUsage(_left, UnityEngine.InputSystem.CommonUsages.LeftHand);
            InputSystem.SetDeviceUsage(_right, UnityEngine.InputSystem.CommonUsages.RightHand);
            _hs.Reset();
            _ls.Reset();
            _rs.Reset();
            _hs.isTracked = true; _hs.trackingState = 3;
            _ls.isTracked = true; _ls.trackingState = 3;
            _rs.isTracked = true; _rs.trackingState = 3;
            _hs.deviceRotation = _hs.centerEyeRotation = _ls.deviceRotation = _rs.deviceRotation = Quaternion.identity;
            _pump = new GameObject("_XRInputDriverPump").AddComponent<Pump>();
            _pump.Driver = this;
            Flush();
        }

        /// <summary>Turns off the keyboard/mouse simulators and takes over the rig in the active scene.</summary>
        public static XRInputDriver Create()
        {
            foreach (var sim in Object.FindObjectsByType<XRInteractionSimulator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) sim.gameObject.SetActive(false);
            foreach (var sim in Object.FindObjectsByType<XRDeviceSimulator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) sim.gameObject.SetActive(false);
            foreach (var d in InputSystem.devices.ToArray())
                if (d is XRSimulatedController || d is XRSimulatedHMD) InputSystem.RemoveDevice(d);
            var origin = Object.FindFirstObjectByType<XROrigin>();
            if (origin == null) throw new InvalidOperationException("No XR Origin in the scene");
            return new XRInputDriver(origin);
        }

        public void Dispose()
        {
            if (_pump != null) Object.Destroy(_pump.gameObject);
            foreach (var d in new InputDevice[] { _hmd, _left, _right }) if (d != null && d.added) InputSystem.RemoveDevice(d);
            InputSystem.settings.backgroundBehavior = _bgWas;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorWas;
        }

        // ------------------------------------------------------------------ poses (world space)

        public void SetHead(Vector3 worldPos, Quaternion worldRot)
        {
            Vector3 p = TrackingSpace.InverseTransformPoint(worldPos);
            Quaternion r = Quaternion.Inverse(TrackingSpace.rotation) * worldRot;
            _hs.devicePosition = _hs.centerEyePosition = _hs.leftEyePosition = _hs.rightEyePosition = p;
            _hs.deviceRotation = _hs.centerEyeRotation = _hs.leftEyeRotation = _hs.rightEyeRotation = r;
            Flush();
        }

        /// <summary>
        /// Head at a fixed spot of the play area (tracking space), looking along a world yaw — for thumbstick locomotion,
        /// where the rig (not the head) moves through the building.
        /// </summary>
        public void SetHeadTracking(Vector3 trackingPos, float worldYaw, float pitch = 0f)
        {
            Quaternion world = Quaternion.Euler(pitch, worldYaw, 0f);
            Quaternion r = Quaternion.Inverse(TrackingSpace.rotation) * world;
            _hs.devicePosition = _hs.centerEyePosition = _hs.leftEyePosition = _hs.rightEyePosition = trackingPos;
            _hs.deviceRotation = _hs.centerEyeRotation = _hs.leftEyeRotation = _hs.rightEyeRotation = r;
            Flush();
        }

        /// <summary>Hand at a tracking-space position (moves with the rig).</summary>
        public void SetHandTracking(Hand hand, Vector3 trackingPos, Quaternion worldRot)
        {
            Quaternion r = Quaternion.Inverse(TrackingSpace.rotation) * worldRot;
            if (hand == Hand.Left) { _ls.devicePosition = trackingPos; _ls.deviceRotation = r; }
            else { _rs.devicePosition = trackingPos; _rs.deviceRotation = r; }
            Flush();
        }

        public void LookAt(Vector3 eyeWorld, Vector3 target) => SetHead(eyeWorld, Quaternion.LookRotation(target - eyeWorld));

        public void SetHand(Hand hand, Vector3 worldPos, Quaternion worldRot)
        {
            Vector3 p = TrackingSpace.InverseTransformPoint(worldPos);
            Quaternion r = Quaternion.Inverse(TrackingSpace.rotation) * worldRot;
            if (hand == Hand.Left) { _ls.devicePosition = p; _ls.deviceRotation = r; }
            else { _rs.devicePosition = p; _rs.deviceRotation = r; }
            Flush();
        }

        public Vector3 HandPosition(Hand hand) => TrackingSpace.TransformPoint(hand == Hand.Left ? _ls.devicePosition : _rs.devicePosition);
        public Quaternion HandRotation(Hand hand) => TrackingSpace.rotation * (hand == Hand.Left ? _ls.deviceRotation : _rs.deviceRotation);
        public Quaternion HeadRotation => TrackingSpace.rotation * _hs.deviceRotation;
        public Vector3 HeadPosition => TrackingSpace.TransformPoint(_hs.devicePosition);

        // ------------------------------------------------------------------ buttons / axes

        public void Grip(Hand hand, bool held)
        {
            ref var s = ref State(hand);
            s.grip = held ? 1f : 0f;
            s = s.WithButton(ControllerButton.GripButton, held);
            Flush();
        }

        /// <summary>Analog grip 0..1: the fingers close as the button travels; the digital button follows at 0.5.</summary>
        public void GripValue(Hand hand, float value)
        {
            ref var s = ref State(hand);
            s.grip = Mathf.Clamp01(value);
            s = s.WithButton(ControllerButton.GripButton, value >= 0.5f);
            Flush();
        }

        /// <summary>Analog trigger 0..1 (squeeze strength); the digital trigger button follows at 0.5.</summary>
        public void Trigger(Hand hand, float value)
        {
            ref var s = ref State(hand);
            s.trigger = Mathf.Clamp01(value);
            s = s.WithButton(ControllerButton.TriggerButton, value >= 0.5f);
            Flush();
        }

        public void Thumbstick(Hand hand, Vector2 value)
        {
            ref var s = ref State(hand);
            s.primary2DAxis = value;
            Flush();
        }

        public IEnumerator PlayRecording(EscapeFire.Diagnostics.PoseRecording recording)
        {
            if (recording == null || recording.frames == null) yield break;
            for (int i = 0; i < recording.frames.Count; i++)
            {
                var f = recording.frames[i];
                SetHead(EscapeFire.Diagnostics.PoseRecording.ToVector3(f.headPos),
                        EscapeFire.Diagnostics.PoseRecording.ToQuaternion(f.headRot));
                SetHand(Hand.Left,
                        EscapeFire.Diagnostics.PoseRecording.ToVector3(f.leftPos),
                        EscapeFire.Diagnostics.PoseRecording.ToQuaternion(f.leftRot));
                SetHand(Hand.Right,
                        EscapeFire.Diagnostics.PoseRecording.ToVector3(f.rightPos),
                        EscapeFire.Diagnostics.PoseRecording.ToQuaternion(f.rightRot));
                Grip(Hand.Left, f.leftGrip >= 0.5f);
                Trigger(Hand.Left, f.leftTrigger);
                Grip(Hand.Right, f.rightGrip >= 0.5f);
                Trigger(Hand.Right, f.rightTrigger);
                yield return new WaitForFixedUpdate();
            }
        }

        private ref XRSimulatedControllerState State(Hand hand)
        {
            if (hand == Hand.Left) return ref _ls;
            return ref _rs;
        }

        internal void Flush()
        {
            // Queued events are processed in the Input System's own update, so XRI sees "pressed this frame"
            // exactly as with a real controller.
            if (_hmd != null && _hmd.added) InputSystem.QueueStateEvent(_hmd, _hs);
            if (_left != null && _left.added) InputSystem.QueueStateEvent(_left, Shown(_ls, _idle[0]));
            if (_right != null && _right.added) InputSystem.QueueStateEvent(_right, Shown(_rs, _idle[1]));
        }

        // ------------------------------------------------------------------ idle hands in view (recordings)

        private static XRSimulatedControllerState Shown(XRSimulatedControllerState s, IdleHand h)
        {
            if (!ShowHands || h.Weight <= 0f) return s;
            float k = Mathf.SmoothStep(0f, 1f, h.Weight);
            s.devicePosition = Vector3.Lerp(s.devicePosition, h.Pos, k);
            s.deviceRotation = Quaternion.Slerp(s.deviceRotation, h.Rot, k);
            return s;
        }

        private void UpdateIdleHands()
        {
            if (!ShowHands || Origin == null) return;
            Vector3 head = HeadPosition, gaze = HeadRotation * Vector3.forward;
            Transform target = PointTarget(head, gaze);
            float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(gaze.y, -1f, 1f)) * Mathf.Rad2Deg, -20f, 35f);
            Vector3 flat = new Vector3(gaze.x, 0f, gaze.z);
            Quaternion view = flat.sqrMagnitude < 1e-4f ? HeadRotation : Quaternion.LookRotation(flat) * Quaternion.Euler(pitch, 0f, 0f);
            bool targetOnLeft = target != null && (Quaternion.Inverse(view) * (target.position - head)).x < -0.15f;
            for (int i = 0; i < 2; i++)
            {
                var h = _idle[i];
                ref var s = ref State((Hand)i);
                bool busy = h.Keep || s.grip > 0.1f || s.trigger > 0.1f || Time.time < h.BusyUntil;
                h.Weight = Mathf.MoveTowards(h.Weight, busy ? 0f : 1f, Time.deltaTime / 0.35f);
                float side = i == 0 ? -1f : 1f;
                float sway = Mathf.Sin(Time.time * 1.7f + i * 2f) * 0.006f;
                Vector3 offset = view * new Vector3(side * 0.19f, -0.125f + sway, 0.38f);
                Vector3 pos = head + offset * ClearFraction(head, offset);
                bool points = target != null && targetOnLeft == (i == 0);
                Vector3 at = points ? target.position : head + view * new Vector3(side * 0.35f, -0.25f, 3f);
                Quaternion rot = (at - pos).sqrMagnitude > 0.01f ? Quaternion.LookRotation(at - pos) : view;
                Quaternion local = Quaternion.Inverse(TrackingSpace.rotation) * rot;
                h.Pos = TrackingSpace.InverseTransformPoint(pos);
                h.Rot = Quaternion.Slerp(h.Rot, local, 1f - Mathf.Exp(-7f * Time.deltaTime));
            }
        }

        /// <summary>The usable thing closest to where the learner looks (within about 30 degrees and 5 m).</summary>
        private Transform PointTarget(Vector3 head, Vector3 gaze)
        {
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 0.25f;
                _targets.Clear();
                foreach (var x in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>(FindObjectsSortMode.None))
                    if (x.isActiveAndEnabled && !x.transform.IsChildOf(Origin.transform)) _targets.Add(x.transform);
                foreach (var x in Object.FindObjectsByType<EscapeFire.Lesson.PokeAction>(FindObjectsSortMode.None))
                    if (x.isActiveAndEnabled) _targets.Add(x.transform);
            }
            Transform best = null;
            float bestScore = 45f;
            foreach (var t in _targets)
            {
                if (t == null) continue;
                Vector3 d = t.position - head;
                float dist = d.magnitude, angle = Vector3.Angle(gaze, d);
                if (dist < 0.45f || dist > 5f || angle > 32f) continue;
                float score = angle + dist * 4f;
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        /// <summary>How far the arm can stretch before a wall or a piece of furniture (so an idle hand presses nothing).</summary>
        private float ClearFraction(Vector3 head, Vector3 offset)
        {
            float length = offset.magnitude, free = length;
            foreach (var h in Physics.RaycastAll(head, offset / length, length + 0.22f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(Origin.transform) && !h.collider.name.StartsWith("EF_PhysicsHand"))
                    free = Mathf.Min(free, h.distance - 0.22f);
            return Mathf.Clamp(free / length, 0.45f, 1f);
        }

        // ------------------------------------------------------------------ motions (coroutines)

        /// <summary>Moves a hand along a straight line at a human pace, keeping the given orientation.</summary>
        public IEnumerator MoveHand(Hand hand, Vector3 to, Quaternion rot, float seconds = 0.6f)
        {
            seconds *= HandPace;
            Vector3 from = HandPosition(hand);
            Quaternion fromRot = HandRotation(hand);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                SetHand(hand, Vector3.Lerp(from, to, k), Quaternion.Slerp(fromRot, rot, k));
                _idle[(int)hand].BusyUntil = Time.time + 1.5f;
                yield return null;
            }
            SetHand(hand, to, rot);
            yield return null;
        }

        /// <summary>Waits real game time, but always at least two frames: queued input reaches XRI one frame later.</summary>
        public IEnumerator Wait(float seconds)
        {
            int frames = 0;
            for (float t = 0f; t < seconds || frames < 2; t += Time.deltaTime, frames++) yield return null;
        }

        /// <summary>Re-applies the device state every frame so nothing (e.g. a late simulator) overrides it.</summary>
        private sealed class Pump : MonoBehaviour
        {
            public XRInputDriver Driver;
            private void Update()
            {
                Driver?.UpdateIdleHands();
                Driver?.Flush();
            }
            private void OnApplicationQuit() => Driver?.Dispose();
        }
    }
}
