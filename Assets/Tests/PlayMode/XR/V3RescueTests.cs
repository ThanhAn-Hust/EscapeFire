using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EscapeFire.Core;
using EscapeFire.Interactions;
using EscapeFire.NPC;
using EscapeFire.Scenario;
using Object = UnityEngine.Object;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// V3 — rescue skills done with simulated VR input only: wet towel at the tap, the 114 radio call (push-to-talk at
    /// the mouth), the drag of an unconscious victim into the stairwell, stopping Minh at the lift.
    /// Speech-to-text is the one sensor replaced: a fake STT returns the sentence the learner "says" (as the real
    /// STT adapter would), everything else goes through the XR rig and XRI.
    /// </summary>
    public class V3RescueTests : BuildingSceneTest
    {
        private static Transform Rescue(string path) => GameObject.Find("[RESCUE_V3]").transform.Find(path);

        [UnityTest]
        public IEnumerator Towel_WetUnderTap_ThenHeldToFace()
        {
            yield return LoadLab(TrainingMode.Guided);
            var tap = Rescue("Sink").GetComponent<WaterTap>();
            var towel = Rescue("Sink/Towel").GetComponent<WetTowel>();
            Vector3 handle = tap.Handle.transform.position;
            yield return StandAt(new Vector3(handle.x - 0.1f, 1.6f, -6.25f), handle);
            Shot("towel_01_sink");

            // turn the tap a quarter turn with the left hand
            yield return GripAt(Hand.Left, tap.Handle.transform.Find("GrabPoint").position, 0.4f);
            yield return ArcMove(Hand.Left, handle, Vector3.up, 95f, 0.8f);
            yield return Release(Hand.Left);
            Assert.IsTrue(tap.IsRunning, $"tap turned on (angle {tap.Handle.Angle:F0})");

            // pick up the towel, hold it under the water
            yield return GripAt(Hand.Right, towel.transform.position, 0.4f);
            Assert.IsTrue(towel.IsHeld, "towel picked up");
            yield return Xr.MoveHand(Hand.Right, tap.SpoutPosition + Vector3.down * 0.12f, Xr.HandRotation(Hand.Right), 0.5f);
            yield return Xr.Wait(1.0f);
            Shot("towel_02_under_the_tap");
            Assert.IsFalse(towel.IsWet, "not soaked after a second");
            yield return Xr.Wait(1.5f);
            Assert.IsTrue(towel.IsWet, "soaked after ~2 s under the water");
            Assert.AreEqual(1f, WetTowel.BreathingFactor(), "no protection while not on the face");

            // hold it over nose and mouth
            Transform head = Xr.Camera.transform;
            yield return Xr.MoveHand(Hand.Right, WetTowel.Mouth(head) + head.forward * 0.03f, Quaternion.LookRotation(-head.forward), 0.5f);
            yield return Xr.Wait(0.3f);
            Shot("towel_03_over_nose_and_mouth");
            Assert.IsTrue(towel.OnFace, "towel held to the face");
            Assert.Less(WetTowel.BreathingFactor(), 0.5f, "wet towel slows the oxygen loss");
        }

        [UnityTest]
        public IEnumerator Radio_PTTAtMouth_Call114_AsksBackForFloor()
        {
            yield return LoadLab(TrainingMode.Guided);
            var stt = new FakeStt();
            SpeechServices.Register(stt);
            try
            {
                var radio = Rescue("RadioDock/Radio").GetComponent<Radio>();
                var call = Call114Dialogue.Instance;
                Vector3 r = radio.transform.position;
                yield return StandAt(new Vector3(r.x, 1.6f, -6.3f), r);
                yield return GripAt(Hand.Right, r, 0.4f);
                Transform head = Xr.Camera.transform;

                // not keyed: nobody hears it
                yield return Xr.MoveHand(Hand.Right, head.position + head.forward * 0.3f + Vector3.down * 0.5f, Xr.HandRotation(Hand.Right), 0.4f);
                stt.Say("Cháy phòng server tầng 3");
                yield return Xr.Wait(0.1f);
                Assert.IsFalse(call.Started || radio.IsTransmitting || stt.Listening, "nobody heard it");
                // at the chest, where a headset player holds it, the button works too
                Xr.Trigger(Hand.Right, 1f);
                yield return Xr.Wait(0.3f);
                Assert.IsTrue(radio.IsTransmitting && stt.Listening, "push-to-talk works at the chest");
                Xr.Trigger(Hand.Right, 0f);
                yield return Xr.Wait(0.2f);
                Assert.IsFalse(stt.Listening, "button released: the microphone closes");

                // radio at the mouth, hold PTT, report (forgetting the floor)
                yield return Xr.MoveHand(Hand.Right, WetTowel.Mouth(head) + head.forward * 0.04f, Quaternion.LookRotation(-head.forward), 0.5f);
                Xr.Trigger(Hand.Right, 1f);
                yield return Xr.Wait(0.3f);
                Shot("radio_01_talking_to_114");
                Assert.IsTrue(radio.IsTransmitting && stt.Listening, "PTT held at the mouth opens the microphone");
                stt.Say("Alo 114, cháy tủ server ở tòa B1 Đại học Bách Khoa, có một người bị ngất");
                yield return Xr.Wait(0.2f);
                Assert.IsFalse(call.IsComplete);
                Assert.AreEqual(1, call.AskBacks);
                StringAssert.Contains("tầng", call.LastReply, "114 asks which floor");
                stt.Say("Tầng ba");
                yield return Xr.Wait(0.2f);
                Xr.Trigger(Hand.Right, 0f);
                Assert.IsTrue(call.IsComplete, "address, floor, what is burning, people trapped all given");
            }
            finally
            {
                SpeechServices.Unregister(stt);
            }
        }

        /// <summary>Headset playtest 16/12: radio in the right hand, the left index presses the red button; no microphone.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Radio_RedButton_WithOtherHand_NoSpeechRecognition_FinishesTheCall()
        {
            yield return LoadLab(TrainingMode.Guided);
            Assert.IsNull(SpeechServices.Input, "this scene has no speech recognition");
            var radio = Rescue("RadioDock/Radio").GetComponent<Radio>();
            var call = Call114Dialogue.Instance;
            Vector3 r = radio.transform.position;
            yield return StandAt(new Vector3(r.x, 1.6f, -6.3f), r);
            yield return GripAt(Hand.Right, r, 0.4f);
            Transform head = Xr.Camera.transform;
            yield return Xr.MoveHand(Hand.Right, head.position + head.forward * 0.42f + Vector3.down * 0.2f, Xr.HandRotation(Hand.Right), 0.4f);
            yield return Xr.Wait(0.4f);
            var button = radio.transform.Find("PTT");
            Vector3 outward = (button.position - radio.transform.position); outward -= Vector3.Project(outward, radio.transform.up);
            outward = outward.normalized;
            Quaternion rot = Quaternion.LookRotation(-outward);
            for (int press = 0; press < 4; press++)
            {
                Xr.SetHand(Hand.Left, button.position + outward * 0.3f, rot);
                yield return Xr.Wait(0.4f);
                Vector3 tip = PokeTip(Hand.Left).position - Xr.HandPosition(Hand.Left);
                Assert.IsFalse(radio.ButtonPressed, "finger away from the button");
                yield return Xr.MoveHand(Hand.Left, button.position + outward * 0.006f - tip, rot, 0.4f);
                Xr.Grip(Hand.Left, press == 1); // squeezing with the pressing hand must not steal the radio
                yield return Xr.Wait(1.0f);
                if (press == 0) Shot("radio_02_red_button_pressed");
                Assert.IsTrue(radio.ButtonPressed && radio.IsTransmitting, $"press {press}: the red button works with a finger");
                Xr.Grip(Hand.Left, false);
                yield return Xr.MoveHand(Hand.Left, button.position + outward * 0.2f - tip, rot, 0.3f);
                yield return Xr.Wait(0.3f);
                Assert.IsFalse(radio.IsTransmitting, "released");
                if (press == 0) Shot("radio_03_my_line");
                yield return Xr.Wait(Call114Dialogue.AnswerDelay);
                if (press == 0) Shot("radio_04_114_answers");
                if (press == 0)
                {
                    Vector3 v = Xr.Camera.WorldToViewportPoint(EscapeFire.UI.ViewSubtitle.Instance.Panel.position);
                    Assert.IsTrue(v.z > 0f && v.x > 0.1f && v.x < 0.9f && v.y > 0.1f && v.y < 0.9f, "the operator's answer is in sight while looking at the radio: " + v);
                }
            }
            Assert.IsTrue(call.IsComplete, "four presses say the four things 114 needs");
            Shot("radio_05_complete");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Rautek_TwoHandsRequired_DragIntoStairwell_HeadKeptLow()
        {
            yield return Setup(TrainingMode.Guided, new Vector3(0.75f, 0f, -12.3f), 270f);
            var v = Rescue("Victim_Nam").GetComponent<VictimBody>();
            Shot("rautek_01_victim_in_the_corridor");

            // one hand is not enough
            yield return KneelAndGrip(v, false);
            yield return Xr.Wait(0.8f);
            Assert.IsFalse(v.IsDragged, "one hand cannot lift an unconscious adult");
            Xr.Grip(Hand.Right, false);
            yield return Xr.Wait(0.2f);

            yield return DragIntoStairwellA(v, "rautek_");
            yield return CareFor(v, "rautek_");
            // nobody leaves him there: the stretcher team comes up the stairs and carries him down
            yield return StickWalk(new Vector3(0.75f, 0f, -11.6f)); // makes room, back in the hall
            Body(180f);
            float t0 = Time.time;
            while (!v.WithRescuers && Time.time - t0 < 60f) yield return null;
            Assert.IsTrue(v.WithRescuers, "the stretcher team has him");
            Debug.Log($"[Stretcher] took him over after {Time.time - t0:F1} s");
            for (float t = 0f; v.transform.position.y > -7.5f; t += Time.deltaTime)
            {
                Assert.Less(t, 60f, $"carried down the stairs (now at {v.transform.position})");
                yield return null;
            }
            Debug.Log($"[Stretcher] on the ground floor after {Time.time - t0:F1} s");
        }

        /// <summary>
        /// Controllers in a real hand shake by a centimetre or two. Held still, the body must not shake or creep with
        /// them; dragged, it must speed up and slow down without jumps, and his head, arms and legs hang limp
        /// (procedural ragdoll) and stay above the floor. The hands shake (±1.5 cm, seeded) the whole time.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Rautek_ShakyControllers_BodyMovesSmoothly_LimbsHangLimp()
        {
            yield return Setup(TrainingMode.Guided, new Vector3(0.75f, 0f, -12.3f), 270f);
            var v = Rescue("Victim_Nam").GetComponent<VictimBody>();
            var door = Door("StairwellA", "FireDoor_F3");
            yield return StickWalk(new Vector3(0.7f, 0f, -12.9f));
            Body(185f);
            yield return Xr.Wait(0.2f);
            yield return PushBar(door);
            yield return StickWalk(new Vector3(0.3f, 0f, -13.15f));
            yield return KneelAndGrip(v, true);
            Assert.IsTrue(v.IsDragged, "Rautek hold with both hands");
            Assert.IsNotNull(v.Limbs, "his limbs hang limp");
            Assert.GreaterOrEqual(v.Limbs.LinkCount, 8, "neck, both arms, both legs");

            var rng = new System.Random(7);
            Vector3 Shake() => new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.03f;
            Vector3 left = v.Armpit(true) + Vector3.up * 0.33f, right = v.Armpit(false) + Vector3.up * 0.33f;
            Quaternion grip = Quaternion.LookRotation(Flat(v.ChestPoint - Xr.Camera.transform.position));

            // 1. held still with shaking hands: the body stays put and its chest does not bob
            Xr.SetHand(Hand.Left, left, grip); // lift his chest, then let it settle before measuring the shake
            Xr.SetHand(Hand.Right, right, grip);
            yield return Xr.Wait(1.5f);
            Vector3 last = v.Heels;
            float path = 0f, tiltMin = 999f, tiltMax = -999f;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                Xr.SetHand(Hand.Left, left + Shake(), grip);
                Xr.SetHand(Hand.Right, right + Shake(), grip);
                yield return null;
                path += (v.Heels - last).magnitude; last = v.Heels;
                tiltMin = Mathf.Min(tiltMin, v.Tilt); tiltMax = Mathf.Max(tiltMax, v.Tilt);
            }
            Debug.Log($"[Smooth] still: heels path {path * 100f:F2} cm, tilt range {tiltMax - tiltMin:F2}°");
            Assert.Less(path, 0.01f, "held still, the body does not creep or shake with the controllers");
            Assert.Less(tiltMax - tiltMin, 2f, "held still, the chest does not bob with the controllers");
            Assert.IsTrue(v.IsDragged);

            // 2. dragged backwards with shaking hands: smooth speed, limbs swinging, nothing through the floor
            var anim = v.Limbs.GetComponent<Animator>();
            Transform[] ends = { anim.GetBoneTransform(HumanBodyBones.LeftHand), anim.GetBoneTransform(HumanBodyBones.RightHand),
                                 anim.GetBoneTransform(HumanBodyBones.LeftFoot), anim.GetBoneTransform(HumanBodyBones.RightFoot), anim.GetBoneTransform(HumanBodyBones.Head) };
            Vector3 wp = new Vector3(0.3f, 0f, -14.6f);
            float maxStepSpeed = 0f, maxSpeedJump = 0f, prevSpeed = 0f, maxSwing = 0f, lowest = 9f, start = v.DragDistance;
            last = v.Heels;
            for (float t = 0f; ; t += Time.deltaTime)
            {
                Vector3 head = Xr.Camera.transform.position;
                Vector3 d = wp - head; d.y = 0f;
                if (d.magnitude < 0.2f) break;
                Assert.Less(t, 25f, $"stuck dragging to {wp}");
                Assert.IsTrue(v.IsDragged, $"lost the grip at head {head}");
                Vector3 look = Flat(v.ChestPoint - head);
                Body(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 0.85f);
                Vector3 hands = head + look * 0.42f;
                hands.y = v.Heels.y + 0.45f;
                Vector3 side = Vector3.Cross(Vector3.up, look);
                Xr.SetHand(Hand.Left, hands - side * 0.2f + Shake(), Quaternion.LookRotation(look));
                Xr.SetHand(Hand.Right, hands + side * 0.2f + Shake(), Quaternion.LookRotation(look));
                Vector3 local = Quaternion.Inverse(Quaternion.LookRotation(look)) * d.normalized;
                Xr.Thumbstick(Hand.Left, new Vector2(local.x, local.z));
                yield return null;
                Vector3 step = v.Heels - last; step.y = 0f; last = v.Heels;
                float speed = step.magnitude / Mathf.Max(1e-4f, Time.deltaTime);
                maxStepSpeed = Mathf.Max(maxStepSpeed, speed);
                maxSpeedJump = Mathf.Max(maxSpeedJump, Mathf.Abs(speed - prevSpeed));
                prevSpeed = speed;
                maxSwing = Mathf.Max(maxSwing, v.Limbs.MaxSwing);
                foreach (var e in ends) if (e != null) lowest = Mathf.Min(lowest, e.position.y - v.Heels.y);
            }
            Xr.Thumbstick(Hand.Left, Vector2.zero);
            yield return Xr.Wait(0.3f);
            Shot("smooth_drag_limbs");
            Debug.Log($"[Smooth] drag {v.DragDistance - start:F2} m, top speed {maxStepSpeed:F2} m/s, largest frame-to-frame speed change {maxSpeedJump:F2} m/s, limb swing {maxSwing:F1}°, lowest hand/foot/head {lowest * 100f:F1} cm");
            Assert.Greater(v.DragDistance - start, 1f, "dragged over a metre");
            Assert.LessOrEqual(maxStepSpeed, 0.8f * 1.05f, "never faster than a drag can go");
            Assert.Less(maxSpeedJump, 0.25f, "speeds up and slows down smoothly (no jumps from one frame to the next)");
            Assert.Greater(maxSwing, 3f, "head, arms and legs swing as he is dragged");
            Assert.Greater(lowest, -0.01f, "no hand, foot or head goes through the floor");
        }

        [UnityTest]
        public IEnumerator Minh_TakenByTheArm_BeforeTheLiftOpens_GoesToTheStairs()
        {
            yield return Setup(TrainingMode.Guided, new Vector3(0.2f, 0f, -8.3f), 180f);
            var minh = Object.FindFirstObjectByType<PanicRunner>();
            yield return Xr.Wait(0.3f);
            Shot("minh_01_at_the_lift");
            yield return StopMinh("minh_02_stopped");
            // he steps, one leg then the other: the angle between the thighs opens both ways while he covers ground
            var legs = minh.GetComponentsInChildren<Transform>();
            Transform left = System.Array.Find(legs, x => x.name == "UpperLeg_L"), right = System.Array.Find(legs, x => x.name == "UpperLeg_R");
            Transform kneeL = System.Array.Find(legs, x => x.name == "LowerLeg_L"), kneeR = System.Array.Find(legs, x => x.name == "LowerLeg_R");
            float ahead = 0f, behind = 0f, walked = 0f, bent = 0f;
            Transform footL = System.Array.Find(legs, x => x.name == "Ankle_L");
            int steps = 0, lead = 0;
            Vector3 last = minh.transform.position;
            for (float t = 0f; minh.InBuilding && t < 30f; t += Time.deltaTime) // the length of the hall, then the door
            {
                yield return null;
                walked += Vector3.Distance(last, minh.transform.position);
                last = minh.transform.position;
                float d = Vector3.Dot((kneeL.position - left.position) - (kneeR.position - right.position), minh.transform.forward);
                ahead = Mathf.Max(ahead, d); behind = Mathf.Min(behind, d);
                bent = Mathf.Max(bent, Vector3.Angle(kneeL.position - left.position, footL.position - kneeL.position));
                int now = d > 0.1f ? 1 : d < -0.1f ? -1 : lead;
                if (now != lead) { lead = now; steps++; if (steps == 4) Shot("minh_03_walking"); }
            }
            Debug.Log($"[Minh] walked {walked:F1} m in {steps} steps, left knee ahead {ahead:F2} / behind {-behind:F2} m, knee bends {bent:F0} deg");
            Assert.Greater(bent, 25f, "the knee bends");
            Assert.Greater(ahead, 0.15f, "left leg steps forward");
            Assert.Greater(-behind, 0.15f, "right leg steps forward");
            Assert.Greater(steps, walked, "at least a step a metre: he walks, he does not slide");
            Assert.IsFalse(minh.Trapped);
            Assert.IsFalse(minh.InBuilding, "he went down the stairs");
            Assert.IsFalse(ElevatorTrap.ElevatorUsedThisSession, "the learner never called the lift");
        }

        [UnityTest]
        public IEnumerator Minh_NotStopped_IsTrappedInTheLift()
        {
            yield return Setup(TrainingMode.Guided, new Vector3(0.2f, 0f, -8.3f), 180f);
            var minh = Object.FindFirstObjectByType<PanicRunner>();
            for (float t = 0f; !minh.Trapped && t < 45f; t += Time.deltaTime) yield return null;
            Assert.IsTrue(minh.Trapped, "nobody stopped him: he took the lift and is stuck");
        }
    }
}
