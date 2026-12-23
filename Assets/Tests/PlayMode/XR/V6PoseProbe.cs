using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EscapeFire.Core;
using EscapeFire.NPC;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>Screenshots of each NPC body pose (review aid, Demo category).</summary>
    [Category("Demo")]
    public class V6PoseProbe : BuildingSceneTest
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator EachPose_Screenshot()
        {
            yield return LoadLab(TrainingMode.Guided);
            NPCSimulator hoa = null;
            foreach (var n in Object.FindObjectsByType<NPCSimulator>(FindObjectsSortMode.None)) if (n.Role == NPCRole.HoaFaint) hoa = n;
            var pose = hoa.GetComponent<NpcBodyPose>() ?? hoa.gameObject.AddComponent<NpcBodyPose>();
            Vector3 p = hoa.transform.position;
            Vector3 eye = p + hoa.transform.forward * 2.2f + Vector3.right * 0.6f;
            eye.y = 1.4f;
            yield return StandAt(eye, p + Vector3.up * 0.8f);
            foreach (BodyPose b in System.Enum.GetValues(typeof(BodyPose)))
            {
                pose.Set(b, 0.3f);
                yield return Xr.Wait(0.6f);
                Shot("pose_" + b);
            }
        }

        /// <summary>Hoa as the learner first meets her, from the side at floor height, with the height of her feet.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Hoa_StandsOnTheFloor_FromStartToFaint()
        {
            yield return LoadLab(TrainingMode.Guided);
            NPCSimulator hoa = null, minh = null;
            foreach (var n in Object.FindObjectsByType<NPCSimulator>(FindObjectsSortMode.None)) if (n.Role == NPCRole.HoaFaint) hoa = n; else minh = n;
            string log = "";
            foreach (var who in new[] { hoa, minh })
            {
                Vector3 p = who.transform.position;
                foreach (var dir in new[] { Vector3.back, Vector3.left })
                {
                    Xr.LookAt(p + dir * 2.0f + Vector3.up * 0.7f, p + Vector3.up * 0.7f);
                    yield return Xr.Wait(0.3f);
                    Shot($"feet_{who.name}_{dir.x}_{dir.z}");
                }
                log += who.name + " lowest " + LowestVertex(who) + " | ";
                Assert.AreEqual(who.transform.position.y, Low(who), 0.02f, who.name + "'s shoes are on the floor");
            }
            EscapeFire.Scenario.LabProgressiveScenarioController.Instance.SetPhase(EscapeFire.Scenario.ScenarioPhase.Phase2_ServerExplosionFire);
            Vector3 h = hoa.transform.position;
            Xr.LookAt(h + Vector3.left * 2.0f + Vector3.up * 0.7f, h + Vector3.up * 0.7f);
            foreach (float t in new[] { 0.5f, 3f, 14f, 22f })
            {
                yield return Xr.Wait(t - (t == 0.5f ? 0f : t == 3f ? 0.5f : t == 14f ? 3f : 14f));
                log += $"t={t} lowest {LowestVertex(hoa)} | ";
                Shot($"feet_fire_{t}");
                Assert.AreEqual(hoa.transform.position.y, Low(hoa), 0.12f, $"Hoa is on the floor {t} s into the fire");
            }
            Debug.Log("[FEET] " + log);
        }

        private static float Low(NPCSimulator n) => NpcGround.LowestPoint(n.transform, out float y) ? y : float.MaxValue;

        private static string LowestVertex(NPCSimulator n)
        {
            return Low(n).ToString("F3");
        }
    }
}
