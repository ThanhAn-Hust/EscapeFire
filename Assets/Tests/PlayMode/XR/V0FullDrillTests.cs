using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EscapeFire.Analytics;
using EscapeFire.Core;
using EscapeFire.Interactions;
using EscapeFire.NPC;
using EscapeFire.Scenario;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// V0.9 — a complete drill done ONLY through simulated VR input (head + two controllers, grip / trigger / poke).
    /// The only direct calls set the scenario up (start the fire, Hoa faints); every learner action goes through the
    /// XR rig and XRI interactors exactly as on the headset. Screenshots of each step: Logs/Demo/&lt;time&gt;_xr.
    /// </summary>
    public class V0FullDrillTests : BuildingSceneTest
    {
        private const float FrontRowZ = -5.6f;
        private const float EastAisleX = 7.0f;
        private const float AlongFrontWallZ = -6.3f; // the lab's south wall is at z = -7: within arm's reach

        private Vector3 _eye;
        private float _eyeHeight = 1.6f;
        private FakeStt _stt;

        [TearDown]
        public void UnregisterStt()
        {
            if (_stt != null) SpeechServices.Unregister(_stt);
            _stt = null;
        }

        /// <summary>Walks the learner's body (head + both hands keep their offsets) through waypoints at walking pace.</summary>
        private IEnumerator WalkTo(float speed, params Vector3[] points)
        {
            foreach (var target in points)
            {
                Vector3 goal = new Vector3(target.x, _eyeHeight, target.z);
                while (Vector3.Distance(_eye, goal) > 0.02f)
                {
                    Vector3 step = Vector3.MoveTowards(_eye, goal, speed * Time.deltaTime) - _eye;
                    Vector3 l = Xr.HandPosition(Hand.Left) + step, r = Xr.HandPosition(Hand.Right) + step;
                    _eye += step;
                    Vector3 fwd = Flat(goal - _eye);
                    Xr.SetHead(_eye, Quaternion.LookRotation(fwd));
                    Xr.SetHand(Hand.Left, l, Xr.HandRotation(Hand.Left));
                    Xr.SetHand(Hand.Right, r, Xr.HandRotation(Hand.Right));
                    yield return null;
                }
            }
        }

        /// <summary>
        /// Like <see cref="WalkTo"/>, but the free left hand trails along the nearest wall within arm's reach (what the
        /// lesson asks in smoke: "một tay lần tường"); where there is no wall in reach it is held in front of the chest.
        /// </summary>
        private IEnumerator WalkTo_LeftHandOnWall(float speed, params Vector3[] points)
        {
            foreach (var target in points)
            {
                Vector3 goal = new Vector3(target.x, _eyeHeight, target.z);
                while (Vector3.Distance(_eye, goal) > 0.02f)
                {
                    Vector3 step = Vector3.MoveTowards(_eye, goal, speed * Time.deltaTime) - _eye;
                    Vector3 r = Xr.HandPosition(Hand.Right) + step;
                    _eye += step;
                    Vector3 fwd = Flat(goal - _eye);
                    Xr.SetHead(_eye, Quaternion.LookRotation(fwd));
                    Vector3 shoulder = _eye + Vector3.down * 0.3f;
                    Vector3 left = shoulder + fwd * 0.35f + Vector3.Cross(fwd, Vector3.up) * 0.2f;
                    if (NearestWall(shoulder, out var hit)) left = hit.point + hit.normal * 0.03f;
                    Xr.SetHand(Hand.Left, left, Quaternion.LookRotation(fwd));
                    Xr.SetHand(Hand.Right, r, Xr.HandRotation(Hand.Right));
                    yield return null;
                }
            }
        }

        private static bool NearestWall(Vector3 from, out RaycastHit best)
        {
            best = default;
            float bestD = 0.8f; // arm's reach
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                foreach (var h in Physics.RaycastAll(from, dir, bestD, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.distance >= bestD || Mathf.Abs(h.normal.y) > 0.3f || h.collider.bounds.size.y < 0.8f) continue;
                    if (h.collider.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null || h.collider.GetComponentInParent<NPCSimulator>() != null) continue;
                    best = h; bestD = h.distance;
                }
            }
            return bestD < 0.8f;
        }

        private void Look(Vector3 target) => Xr.LookAt(_eye, target);

        /// <summary>
        /// Pushes a door leaf open along its arc while stepping in after it, so the hand never gets further than an
        /// arm's length (~0.55 m horizontally) from the head. The other hand (supporting someone) moves with the body.
        /// </summary>
        private IEnumerator PushDoorWalking(Hand hand, Vector3 hinge, float degrees, float seconds)
        {
            Hand other = hand == Hand.Left ? Hand.Right : Hand.Left;
            Vector3 start = Xr.HandPosition(hand);
            Quaternion rot = Xr.HandRotation(hand);
            for (float t = 0f; t <= seconds; t += Time.deltaTime)
            {
                Quaternion q = Quaternion.AngleAxis(degrees * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds)), Vector3.up);
                Vector3 h = hinge + q * (start - hinge);
                Vector3 flat = new Vector3(h.x - _eye.x, 0f, h.z - _eye.z);
                if (flat.magnitude > 0.55f)
                {
                    Vector3 step = flat - flat.normalized * 0.55f;
                    Xr.SetHand(other, Xr.HandPosition(other) + step, Xr.HandRotation(other));
                    _eye += step;
                }
                Xr.SetHead(_eye, Quaternion.LookRotation(Flat(h - _eye)));
                Xr.SetHand(hand, h, q * rot);
                yield return null;
            }
            yield return Xr.Wait(0.1f);
        }

        private IEnumerator SetEyeHeight(float h)
        {
            float from = _eyeHeight;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                _eyeHeight = Mathf.Lerp(from, h, t / 0.5f);
                _eye.y = _eyeHeight;
                Xr.SetHead(_eye, Xr.Camera.transform.rotation);
                yield return null;
            }
            _eyeHeight = h;
            _eye.y = h;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator FullDrill_ThroughVRInputOnly()
        {
            yield return LoadLab(TrainingMode.Guided);
            var c = LabProgressiveScenarioController.Instance;
            var alarm = Object.FindFirstObjectByType<FireAlarmButton>();
            var breaker = Object.FindFirstObjectByType<CircuitBreakerSwitch>();
            var checker = Object.FindFirstObjectByType<DoorHeatChecker>();
            var exitDoor = checker.GetComponent<ExitDoor>();
            FireExtinguisher co2 = null;
            foreach (var e in Object.FindObjectsByType<FireExtinguisher>(FindObjectsSortMode.None)) if (e.Type == ExtinguisherType.CO2) co2 = e;
            NPCSimulator hoa = null;
            foreach (var n in Object.FindObjectsByType<NPCSimulator>(FindObjectsSortMode.None)) if (n.Role == NPCRole.HoaFaint) hoa = n;
            var fire = c.ServerFire;

            // ---- start: standing in the lab, fire breaks out (scenario)
            _eye = new Vector3(-0.5f, _eyeHeight, -4.5f);
            yield return StandAt(_eye, new Vector3(6f, 1.2f, 4f));
            c.SetPhase(ScenarioPhase.Phase2_ServerExplosionFire);
            yield return Xr.Wait(1.5f);
            Shot("01_fire_breaks_out");

            // ---- 1. raise the alarm: walk to the call point, press it with the fingertip
            Vector3 a = alarm.transform.position;
            yield return WalkTo(1.3f, new Vector3(a.x, 0f, a.z + 0.6f));
            Look(a);
            Vector3 face = alarm.GetComponent<Collider>().ClosestPoint(a + Vector3.forward);
            yield return Poke(Hand.Right, face, Vector3.back, 0.015f);
            Shot("02_call_point_pressed");
            Assert.IsTrue(alarm.IsActivated, "alarm raised with a fingertip press");

            // ---- 1b. call 114 on the radio: pick it up, hold it at the mouth, press-to-talk, report all four items
            _stt = new FakeStt(); // stands in for the speech-to-text adapter (the learner's voice)
            SpeechServices.Register(_stt);
            var radio = GameObject.Find("[RESCUE_V3]").transform.Find("RadioDock/Radio");
            Vector3 dock = radio.position;
            yield return WalkTo(1.3f, new Vector3(dock.x, 0f, dock.z + 0.55f));
            Look(dock);
            yield return GripAt(Hand.Right, dock, 0.4f);
            Transform headT = Xr.Camera.transform;
            yield return Xr.MoveHand(Hand.Right, WetTowel.Mouth(headT) + headT.forward * 0.04f, Quaternion.LookRotation(-headT.forward), 0.5f);
            Xr.Trigger(Hand.Right, 1f);
            yield return Xr.Wait(0.3f);
            Shot("02b_calling_114");
            _stt.Say("Alo 114, cháy tủ server phòng Lab 302 tầng 3 tòa B1 Đại học Bách Khoa, số 1 Đại Cồ Việt, có người bị ngất");
            yield return Xr.Wait(0.3f);
            Xr.Trigger(Hand.Right, 0f);
            Assert.IsTrue(Call114Dialogue.Instance.IsComplete, "114 call with address, floor, what is burning, people trapped");
            yield return Xr.MoveHand(Hand.Right, dock + Vector3.up * 0.01f, Quaternion.identity, 0.5f);
            yield return Release(Hand.Right);

            // ---- 2. take the CO2 extinguisher off its bracket (crouch, grip the carry handle, lift, pull out)
            Transform handle = co2.transform.Find("CarryHandle");
            yield return WalkTo(1.3f, new Vector3(handle.position.x, 0f, handle.position.z + 0.55f));
            yield return SetEyeHeight(1.35f);
            Look(handle.position);
            yield return Xr.MoveHand(Hand.Right, handle.position, handle.rotation, 0.5f);
            Xr.Grip(Hand.Right, true);
            yield return Xr.Wait(0.2f);
            yield return Xr.MoveHand(Hand.Right, handle.position + Vector3.up * 0.07f, handle.rotation, 0.4f);
            Quaternion body = Quaternion.LookRotation(Vector3.forward);
            yield return Xr.MoveHand(Hand.Right, _eye + body * new Vector3(0.15f, -0.5f, 0.3f), body, 0.6f);
            yield return Xr.Wait(0.4f);
            Shot("03_extinguisher_in_hand");

            // ---- 3. pull the pin with the other hand while holding the bottle
            Transform pin = co2.transform.Find("SafetyPin");
            Vector3 ring = pin.position + co2.transform.right * 0.035f;
            yield return GripAt(Hand.Left, ring, 0.5f);
            for (float d = 0f; d <= 0.09f; d += 0.01f) { Xr.SetHand(Hand.Left, ring + co2.transform.right * d, Xr.HandRotation(Hand.Left)); yield return Xr.Wait(0.03f); }
            yield return Release(Hand.Left);
            Shot("04_pin_pulled");
            Assert.IsTrue(co2.IsPinPulled, "pin pulled by the second hand");
            yield return SetEyeHeight(1.6f);

            // ---- 4. cut the power: walk to the panel, open its door, pull the lever down (left hand; right keeps the bottle)
            Vector3 bp = breaker.transform.position;
            yield return WalkTo(1.3f, new Vector3(1.5f, 0f, FrontRowZ), new Vector3(EastAisleX, 0f, FrontRowZ), new Vector3(EastAisleX, 0f, -1.0f), new Vector3(bp.x - 0.7f, 0f, bp.z - 0.3f));
            Look(bp);
            var door = breaker.transform.Find("EF_PanelDoorHinge").GetComponent<HingeGrab>();
            var lever = breaker.transform.Find("EF_BreakerLever").GetComponent<HingeGrab>();
            yield return GripAt(Hand.Left, door.transform.Find("GrabPoint").position, 0.5f);
            yield return ArcMove(Hand.Left, door.transform.position, Vector3.up, 100f * Mathf.Sign(DoorMax(door)), 1.0f);
            yield return Release(Hand.Left);
            yield return GripAt(Hand.Left, lever.transform.Find("Arm/GrabPoint").position, 0.5f);
            yield return ArcMove(Hand.Left, lever.transform.position, lever.transform.right, 75f, 0.8f);
            yield return Release(Hand.Left);
            Shot("05_power_cut");
            Assert.IsFalse(breaker.IsPowerOn, "power cut at the breaker with a full lever pull");

            // ---- 5. PASS: take the horn, approach to ~1.8 m crouched, aim at the base, squeeze, sweep
            Transform horn = co2.transform.Find("Horn");
            yield return GripAt(Hand.Left, horn.position - horn.forward * 0.05f, 0.4f);
            Vector3 basePt = fire.BasePoint;
            yield return WalkTo(1.0f, new Vector3(EastAisleX, 0f, 1.6f));
            yield return SetEyeHeight(1.2f);
            Look(basePt);
            Quaternion toFire = Quaternion.LookRotation(Flat(basePt - _eye));
            Vector3 hornHand = _eye + toFire * new Vector3(-0.15f, -0.35f, 0.4f);
            yield return Xr.MoveHand(Hand.Right, _eye + toFire * new Vector3(0.12f, -0.5f, 0.25f), toFire, 0.4f);
            yield return Xr.MoveHand(Hand.Left, hornHand, Quaternion.LookRotation(basePt - hornHand), 0.4f);
            Xr.Trigger(Hand.Right, 1f);
            Quaternion aim = Quaternion.LookRotation(basePt - hornHand);
            bool shot = false;
            for (float t = 0f; t < 12f && !fire.IsExtinguished; t += Time.deltaTime)
            {
                Xr.SetHand(Hand.Left, hornHand, Quaternion.AngleAxis(Mathf.Sin(t * Mathf.PI) * 18f, Vector3.up) * aim);
                if (!shot && t > 1.2f) { Shot("06_spraying_at_the_base"); shot = true; }
                yield return null;
            }
            Xr.Trigger(Hand.Right, 0f);
            Assert.IsTrue(fire.IsExtinguished, "fire put out with PASS");
            yield return Xr.Wait(0.5f);
            Shot("07_fire_out");
            yield return Release(Hand.Left);

            // ---- 6. put the extinguisher down, help Hoa up and support her out
            yield return Xr.MoveHand(Hand.Right, new Vector3(_eye.x, 0.5f, _eye.z) + toFire * new Vector3(0.3f, 0f, 0.3f), Xr.HandRotation(Hand.Right), 0.5f);
            yield return Release(Hand.Right);
            if (!hoa.IsFainted) hoa.TriggerEmergencyReaction(); // scenario: she has collapsed in the smoke
            var grip = hoa.GetComponent<EscortGrip>();
            yield return Xr.Wait(0.3f);
            Vector3 gp = grip.GripPoint;
            yield return SetEyeHeight(1.6f);
            yield return WalkTo(1.2f, new Vector3(EastAisleX, 0f, gp.z - 0.3f));
            yield return SetEyeHeight(0.95f);
            Look(gp);
            yield return GripAt(Hand.Right, grip.GripPoint, 0.6f);
            // she gets up slowly: the supporting hand rises with her shoulder while the rescuer stands up too
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                _eyeHeight = Mathf.Lerp(0.95f, 1.15f, t / 1.5f); // stays low in the smoke
                _eye.y = _eyeHeight;
                Xr.SetHead(_eye, Quaternion.LookRotation(Flat(grip.GripPoint - _eye)));
                Xr.SetHand(Hand.Right, grip.GripPoint + Vector3.down * 0.05f, Xr.HandRotation(Hand.Right));
                yield return null;
            }
            Shot("08_helping_hoa_up");
            Assert.IsTrue(hoa.IsRescued && grip.IsSupported, "Hoa helped up by the arm");
            Vector3 doorPt = exitDoor.transform.position;
            // in the smoke: over to the front (south) wall, then along it to the exit, the free hand trailing the wall
            yield return WalkTo_LeftHandOnWall(0.6f, new Vector3(EastAisleX, 0f, FrontRowZ), new Vector3(EastAisleX, 0f, AlongFrontWallZ),
                new Vector3(doorPt.x + 0.45f, 0f, AlongFrontWallZ), new Vector3(doorPt.x + 0.45f, 0f, doorPt.z + 0.75f));
            Shot("09_leading_hoa_to_the_door");
            Debug.Log($"[FullDrill] at door: hoa {hoa.transform.position} supported={grip.IsSupported} eye={_eye}");
            Assert.IsTrue(hoa.gameObject.activeInHierarchy, "Hoa does not walk through a closed door");

            // ---- 7. back of the (left) hand on the door for a second, then turn the handle and push
            Look(doorPt + Vector3.up * 0.2f);
            Vector3 surf = checker.GetComponent<Collider>().ClosestPoint(doorPt + Vector3.forward + Vector3.up * 0.1f - Vector3.right * 0.3f);
            Quaternion backToDoor = Quaternion.LookRotation(Vector3.Cross(Vector3.forward, Vector3.up), Vector3.up); // left palm = +right, back = -right = into door
            yield return Xr.MoveHand(Hand.Left, surf + Vector3.forward * 0.03f, backToDoor, 0.5f);
            yield return Xr.Wait(1.3f);
            Shot("10_back_of_hand_on_door");
            Assert.IsTrue(checker.HasCheckedHeat, "door checked with the back of the hand");
            var leftHinge = exitDoor.transform.parent.Find("ExitDoor_HingeLeft");
            var hp = leftHinge.Find("EF_HandlePivotIn");
            yield return GripAt(Hand.Left, hp.Find("GrabPoint").position, 0.4f);
            yield return ArcMove(Hand.Left, hp.position, hp.forward, 40f, 0.5f);
            yield return PushDoorWalking(Hand.Left, leftHinge.position, 95f, 1.8f); // steps in with the door, arm within reach
            yield return Release(Hand.Left);
            Shot("11_door_open");
            Assert.IsTrue(exitDoor.IsOpen, "door opened: handle turned, leaf pushed");

            // ---- 8. through the door into the floor-3 corridor (Hoa follows out of the lab), walk up to stairwell A
            // just outside the lab: Minh is at the lift, so Hoa is set down here and the learner runs to stop him
            // the corridor is smoky too: the free hand keeps trailing the wall (before the extinguisher prefabs lost
            // their invisible 1 m box, that box counted as "wall" in the lab and hid that this walk had no hand on it)
            yield return WalkTo_LeftHandOnWall(0.6f, new Vector3(0.3f, 0f, doorPt.z + 0.4f), new Vector3(0.3f, 0f, -8.3f));
            yield return SetEyeHeight(1.6f);
            yield return Xr.Wait(0.5f);
            Look(new Vector3(0f, 1f, -5f));
            yield return Xr.Wait(0.2f);
            Shot("12_out_in_the_corridor");
            Assert.AreNotEqual(ScenarioPhase.Phase4_CompletedWin, c.CurrentPhase, "the corridor is not safe yet: the drill ends at the assembly point");
            Assert.IsTrue(!hoa.gameObject.activeInHierarchy || hoa.transform.position.z < exitDoor.transform.position.z,
                $"Hoa came out through the open door with the rescuer (at {hoa.transform.position})");

            // From here on the learner stays at this spot of the play area and moves with the thumbstick.
            yield return Release(Hand.Right); // set Hoa down by the wall: she sits and waits; Minh will help her down
            Vector3 spot = Xr.TrackingSpace.InverseTransformPoint(Xr.HeadPosition);
            PlayAreaSpot = new Vector3(spot.x, 0f, spot.z);

            // ---- 9. Minh is jabbing the lift button: take him by the arm before the doors open
            yield return StopMinh("13_stopping_minh_at_the_lift");

            // ---- 10. Nam lies unconscious by stairwell A: Rautek drag into the protected stairwell
            var nam = GameObject.Find("[RESCUE_V3]").transform.Find("Victim_Nam").GetComponent<VictimBody>();
            yield return StickWalk(new Vector3(0.75f, 0f, -11.9f)); // beside Nam
            yield return RautekIntoStairwellA(nam, "14_rautek_");
            Xr.Grip(Hand.Left, false); Xr.Grip(Hand.Right, false);
            yield return Xr.Wait(0.3f);
            Assert.IsFalse(hoa.gameObject.activeInHierarchy, "Hoa was not left behind: Minh helped her down stairwell B");

            // ---- 11. stairs, not the lift: thumbstick on down two storeys (gravity on the flights)
            var building = GameObject.Find("[BUILDING_V2]").transform;
            Vector3 W(float x, float z) => new Vector3(-x, 0f, -13.2f - z); // stairwell A local -> world
            yield return StickWalk(W(-0.65f, 4.2f));
            yield return TurnHead(W(0.65f, 4.2f) + Vector3.down * 3.5f);
            Shot("15_going_down_the_stairs");
            yield return StickWalk(W(0f, 4.75f), W(0.65f, 4.2f), W(0.65f, 1.2f), W(0f, 0.6f), W(-0.65f, 1.2f), W(-0.65f, 4.2f), W(0f, 4.75f), W(0.65f, 4.2f), W(0.65f, 1.2f), W(0.6f, 0.7f));
            Assert.AreEqual(-8f, Xr.Origin.transform.position.y, 0.35f, "walked down two storeys");
            Assert.IsFalse(ElevatorTrap.ElevatorUsedThisSession, "never touched the lift");

            // ---- 12. out through the ground-floor exit to the assembly point, report to the warden
            var groundExit = building.Find("StairwellA/ExitDoor_Ground").GetComponent<PushBarDoor>();
            yield return PushBar(groundExit);
            Assert.IsTrue(groundExit.IsOpen, "ground exit pushed open");
            yield return StickWalk(W(2.4f, 0.7f), new Vector3(-6f, 0f, -18f), new Vector3(-7f, 0f, -22.5f));
            yield return TurnHead(new Vector3(-2f, -5f, -14f));
            Shot("16_at_the_assembly_point");
            var ap = AssemblyPoint.Instance;
            Assert.IsTrue(ap.Arrived, "the warden asks for the roll call");
            Assert.AreEqual(AssemblyPoint.Report.StillInsideStairwell, ap.Expected, "Nam is in stairwell A, everyone else is out");
            yield return StickWalk(new Vector3(-7f, 0f, -23.5f));
            Body(180f, 1.6f, 20f);
            yield return PressReport("Report_Stairwell");
            Shot("17_reported_to_the_warden");
            Assert.IsTrue(ap.AnswerCorrect, "told the warden where Nam is");
            Assert.AreEqual(ScenarioPhase.Phase4_CompletedWin, c.CurrentPhase, "reported at the assembly point: the drill is complete");
            Debug.Log($"[FullDrill] hoa at {hoa.transform.position} active={hoa.gameObject.activeInHierarchy} supported={grip.IsSupported} rescued={hoa.IsRescued}");
            int total = SessionResult.Scorecard.Count > 0 ? AfterActionReport.Total(SessionResult.Scorecard) : -1;
            foreach (var it in SessionResult.Scorecard) Debug.Log($"[FullDrill] {it.Key} {it.Points}/{it.MaxPoints} {it.Note}");
            // VL.1: the drill becomes evidence per PCCC skill, folded into the learner's skill model
            foreach (var o in SessionResult.SkillObservations) Debug.Log($"[FullDrill] skill {o.Skill} {(o.Correct ? "ok" : "NOT")} ({o.Why}) -> {SessionResult.SkillMastery[o.Skill]:F2}");
            Assert.GreaterOrEqual(SessionResult.SkillObservations.Count, 8, "the drill tested most PCCC skills");
            Assert.IsTrue(SessionResult.SkillObservations.TrueForAll(o => o.Correct), "a correct drill shows every tested skill");
            Debug.Log($"[FullDrill] passed={SessionResult.Passed} score={total} handrail={Handrail.SecondsTouched:F1}s");
        }

        /// <summary>Turns the head (yaw + pitch) towards a point without moving it in the play area.</summary>
        private IEnumerator TurnHead(Vector3 target)
        {
            Vector3 d = target - Xr.HeadPosition;
            Xr.SetHeadTracking(Xr.TrackingSpace.InverseTransformPoint(Xr.HeadPosition), Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg,
                -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
            yield return Xr.Wait(0.4f);
        }

        private static float DoorMax(HingeGrab h) =>
            (float)typeof(HingeGrab).GetField("maxAngle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(h);
    }
}
