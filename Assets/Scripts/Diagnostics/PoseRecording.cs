using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace EscapeFire.Diagnostics
{
    [Serializable]
    public sealed class PoseFrame
    {
        public float time;
        public float frameMs;
        public float[] headPos = new float[3];
        public float[] headRot = new float[4];
        public float[] leftPos = new float[3];
        public float[] leftRot = new float[4];
        public float leftGrip;
        public float leftTrigger;
        public float[] rightPos = new float[3];
        public float[] rightRot = new float[4];
        public float rightGrip;
        public float rightTrigger;
    }

    /// <summary>
    /// Serializable VR head + two-hand trajectory recording for real-headset regression replay in XRInputDriver.
    /// </summary>
    [Serializable]
    public sealed class PoseRecording
    {
        public string exercise = "";
        public string recordedAt = "";
        public List<PoseFrame> frames = new List<PoseFrame>();

        public static float[] ToArray(Vector3 v) => new[] { v.x, v.y, v.z };
        public static Vector3 ToVector3(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;
        public static float[] ToArray(Quaternion q) => new[] { q.x, q.y, q.z, q.w };
        public static Quaternion ToQuaternion(float[] a) => a != null && a.Length >= 4 ? new Quaternion(a[0], a[1], a[2], a[3]) : Quaternion.identity;

        public string ToJson() => JsonConvert.SerializeObject(this, Formatting.Indented);

        public static PoseRecording FromJson(string json) => JsonConvert.DeserializeObject<PoseRecording>(json);

        /// <summary>Builds a deterministic sample trajectory with ±1 cm hand jitter for offline tests when no headset is available.</summary>
        public static PoseRecording CreateSample(string exercise, Vector3 headPos, Vector3 rightStart, Vector3 rightEnd, int frameCount = 45, float dt = 1f / 72f)
        {
            var rec = new PoseRecording
            {
                exercise = exercise,
                recordedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            };
            var rng = new System.Random(7);
            Vector3 leftPos = headPos + new Vector3(-0.22f, -0.35f, 0.25f);
            for (int i = 0; i < frameCount; i++)
            {
                float t = frameCount > 1 ? i / (float)(frameCount - 1) : 1f;
                Vector3 jitter = new Vector3(
                    ((float)rng.NextDouble() * 2f - 1f) * 0.01f,
                    ((float)rng.NextDouble() * 2f - 1f) * 0.01f,
                    ((float)rng.NextDouble() * 2f - 1f) * 0.01f);
                // Fade jitter out on the final 5 frames so endpoint accuracy is well-defined.
                float jScale = i >= frameCount - 5 ? 0f : 1f;
                Vector3 rPos = Vector3.Lerp(rightStart, rightEnd, t) + jitter * jScale;
                rec.frames.Add(new PoseFrame
                {
                    time = i * dt,
                    frameMs = dt * 1000f,
                    headPos = ToArray(headPos),
                    headRot = ToArray(Quaternion.identity),
                    leftPos = ToArray(leftPos),
                    leftRot = ToArray(Quaternion.identity),
                    leftGrip = 0f,
                    leftTrigger = 0f,
                    rightPos = ToArray(rPos),
                    rightRot = ToArray(Quaternion.identity),
                    rightGrip = 0f,
                    rightTrigger = 0f
                });
            }
            return rec;
        }
    }
}
