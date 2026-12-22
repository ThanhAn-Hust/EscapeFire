using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EscapeFire.Core;
using EscapeFire.Interactions;
using EscapeFire.UI;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>Playtest 16/12: guidance went behind the wall when standing close, and there was too much to read.</summary>
    public class V10CaptionTests : BuildingSceneTest
    {
        private const string Line = "Nhấc bình xuống và giữ chắc thân bình bằng một tay, rồi mới rút chốt bằng tay kia.";

        private void AssertInFrontOfEverything(string where)
        {
            var panel = ViewSubtitle.Instance.Panel;
            Vector3 head = Xr.Camera.transform.position;
            Assert.IsTrue(panel.gameObject.activeSelf, "caption shown " + where);
            foreach (var r in panel.GetComponentsInChildren<Renderer>())
            {
                if (r.name != "Back") continue;
                foreach (float x in new[] { -0.5f, 0f, 0.5f })
                foreach (float y in new[] { -0.5f, 0.5f })
                {
                    Vector3 corner = r.transform.TransformPoint(new Vector3(x, y, 0f));
                    foreach (var hit in Physics.RaycastAll(head, corner - head, Vector3.Distance(head, corner), ~0, QueryTriggerInteraction.Ignore))
                        Assert.IsTrue(hit.collider.name.StartsWith("EF_PhysicsHand") || hit.collider.transform.IsChildOf(Xr.Camera.transform.root),
                            $"{hit.collider.name} hides the caption {where}");
                }
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Caption_StaysThisSideOfTheWall_AndIsShort()
        {
            yield return LoadLab(TrainingMode.Guided);
            Vector3 alarm = Object.FindFirstObjectByType<FireAlarmButton>().transform.position;
            foreach (float d in new[] { 2f, 0.8f, 0.5f, 0.38f })
            {
                yield return StandAt(new Vector3(alarm.x, 1.6f, alarm.z + d), new Vector3(alarm.x, 1.45f, alarm.z));
                EventBus<MentorMessageEvent>.Publish(new MentorMessageEvent(Line));
                yield return Xr.Wait(0.8f);
                Shot($"caption_{d}");
                AssertInFrontOfEverything($"{d} m from the wall");
            }
            Assert.AreEqual("Nhấc bình, rồi rút chốt", ViewSubtitle.Instance.Shown, "a few words; the voice says the rest");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Wrist_ShowsPicturesOnly()
        {
            yield return LoadLab(TrainingMode.Guided);
            var hud = Object.FindFirstObjectByType<VRWristHUD>();
            EventBus<MentorMessageEvent>.Publish(new MentorMessageEvent(Line));
            yield return Xr.Wait(0.3f);
            Assert.IsEmpty(hud.GetComponentsInChildren<TMPro.TMP_Text>(), "no words on the hand");
            foreach (bool low in new[] { false, true })
            {
                Vector3 eye = new Vector3(0f, low ? 0.95f : 1.6f, 1.5f);
                Xr.LookAt(eye, eye + new Vector3(0f, -0.35f, 0.6f));
                Xr.SetHand(Hand.Left, eye + new Vector3(-0.03f, -0.2f, 0.33f), Quaternion.Euler(-15f, 0f, 0f));
                yield return Xr.Wait(0.5f);
                Assert.AreEqual(low, Object.FindFirstObjectByType<EscapeFire.Player.VRHeightDetector>().IsCrouching, "posture");
                Assert.AreEqual(low, hud.transform.Find("Crouching").GetComponent<Renderer>().enabled, "posture picture");
                Shot("wrist_" + (low ? "low" : "standing"));
            }
        }
    }
}
