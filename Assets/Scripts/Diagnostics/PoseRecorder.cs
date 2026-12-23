using System;
using System.IO;
using Unity.XR.CoreUtils;
using UnityEngine;
using EscapeFire.Player;

namespace EscapeFire.Diagnostics
{
    /// <summary>
    /// Records real headset HMD + two-controller world poses, grip/trigger values, and frame times to Logs/Poses/.
    /// </summary>
    public class PoseRecorder : MonoBehaviour
    {
        private XROrigin _origin;
        private ControllerHand _leftHand;
        private ControllerHand _rightHand;
        private PoseRecording _current;
        private float _startTime;

        public bool IsRecording { get; private set; }
        public PoseRecording Current => _current;

        public void StartRecording(string exercise)
        {
            _origin = FindFirstObjectByType<XROrigin>();
            foreach (var h in FindObjectsByType<ControllerHand>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (h.PhysicsHand != null && h.PhysicsHand.IsLeft) _leftHand = h;
                else if (h.PhysicsHand != null && !h.PhysicsHand.IsLeft) _rightHand = h;
            }
            _current = new PoseRecording
            {
                exercise = exercise,
                recordedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            };
            _startTime = Time.unscaledTime;
            IsRecording = true;
        }

        public string StopAndSave(string directory = null)
        {
            IsRecording = false;
            if (_current == null) return null;
            string dir = string.IsNullOrEmpty(directory)
                ? Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Poses")
                : directory;
            Directory.CreateDirectory(dir);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string safeName = string.IsNullOrEmpty(_current.exercise) ? "session" : _current.exercise;
            string path = Path.Combine(dir, $"{stamp}_{safeName}.json");
            File.WriteAllText(path, _current.ToJson());
            return path;
        }

        private void Update()
        {
            if (!IsRecording || _current == null) return;
            Transform head = _origin != null && _origin.Camera != null ? _origin.Camera.transform : transform;
            Vector3 lPos = _leftHand != null ? _leftHand.transform.position : Vector3.zero;
            Quaternion lRot = _leftHand != null ? _leftHand.transform.rotation : Quaternion.identity;
            Vector3 rPos = _rightHand != null ? _rightHand.transform.position : Vector3.zero;
            Quaternion rRot = _rightHand != null ? _rightHand.transform.rotation : Quaternion.identity;

            _current.frames.Add(new PoseFrame
            {
                time = Time.unscaledTime - _startTime,
                frameMs = Time.unscaledDeltaTime * 1000f,
                headPos = PoseRecording.ToArray(head.position),
                headRot = PoseRecording.ToArray(head.rotation),
                leftPos = PoseRecording.ToArray(lPos),
                leftRot = PoseRecording.ToArray(lRot),
                leftGrip = _leftHand != null ? _leftHand.Grip : 0f,
                leftTrigger = _leftHand != null ? _leftHand.Trigger : 0f,
                rightPos = PoseRecording.ToArray(rPos),
                rightRot = PoseRecording.ToArray(rRot),
                rightGrip = _rightHand != null ? _rightHand.Grip : 0f,
                rightTrigger = _rightHand != null ? _rightHand.Trigger : 0f
            });
        }
    }
}
