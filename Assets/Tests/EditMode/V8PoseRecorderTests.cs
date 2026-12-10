using NUnit.Framework;
using UnityEngine;
using EscapeFire.Diagnostics;

namespace EscapeFire.Tests
{
    public class V8PoseRecorderTests
    {
        [Test]
        public void PoseRecording_CreateSampleAndRoundTripJson()
        {
            var head = new Vector3(0f, 1.6f, 0f);
            var start = new Vector3(0.2f, 1.2f, 0.3f);
            var end = new Vector3(0.4f, 1.3f, 0.6f);

            var rec = PoseRecording.CreateSample("reach_test", head, start, end, frameCount: 30);
            Assert.AreEqual("reach_test", rec.exercise);
            Assert.AreEqual(30, rec.frames.Count);

            for (int i = 1; i < rec.frames.Count; i++)
                Assert.Greater(rec.frames[i].time, rec.frames[i - 1].time, "Timestamps must increase monotonically");

            string json = rec.ToJson();
            var loaded = PoseRecording.FromJson(json);
            Assert.IsNotNull(loaded);
            Assert.AreEqual(30, loaded.frames.Count);
            Assert.AreEqual(end.x, PoseRecording.ToVector3(loaded.frames[29].rightPos).x, 1e-4f);
            Assert.AreEqual(end.z, PoseRecording.ToVector3(loaded.frames[29].rightPos).z, 1e-4f);
        }
    }
}
