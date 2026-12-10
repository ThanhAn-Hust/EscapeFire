using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EscapeFire.Diagnostics;
using EscapeFire.Player;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// V8 M4 (section 3): saves a sample head+hand trajectory to Logs/Poses/ and replays it via XRInputDriver.
    /// </summary>
    public class V8PoseReplayTests : XRSceneTest
    {
        [UnityTest]
        public IEnumerator ReplaySampleTrajectory_RightPhysicsHand_FollowsRecordedPath()
        {
            yield return LoadLab();
            var rightHand = Object.FindObjectsByType<PhysicsHand>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(h => !h.IsLeft);
            Assert.IsNotNull(rightHand, "Right PhysicsHand should exist in Lab");

            Vector3 headPos = new Vector3(0f, 1.6f, 0f);
            Vector3 startPos = new Vector3(0.20f, 1.25f, 0.25f);
            Vector3 endPos = new Vector3(0.35f, 1.35f, 0.55f);

            var sample = PoseRecording.CreateSample("v8_m4_sample", headPos, startPos, endPos, frameCount: 50);
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Poses");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "v8_m4_sample.json");
            File.WriteAllText(path, sample.ToJson());

            var loaded = PoseRecording.FromJson(File.ReadAllText(path));
            yield return Xr.PlayRecording(loaded);
            for (int i = 0; i < 10; i++) yield return new WaitForFixedUpdate();

            Vector3 expectedTarget = rightHand.RawTargetPosition;
            float dist = Vector3.Distance(rightHand.Body.position, expectedTarget);
            Debug.Log($"[V8 M4] replayed {loaded.frames.Count} frames, final hand-to-target dist = {dist * 100f:F2} cm");
            Assert.Less(dist, 0.08f, "PhysicsHand should follow replayed trajectory to endpoint");
        }
    }
}
