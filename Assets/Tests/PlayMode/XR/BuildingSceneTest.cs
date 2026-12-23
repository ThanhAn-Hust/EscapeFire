using System.Collections;
using NUnit.Framework;
using UnityEngine;
using EscapeFire.UI;
using UnityEngine.SceneManagement;
using EscapeFire.Core;
using EscapeFire.Interactions;
using EscapeFire.NPC;
using EscapeFire.Scenario;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// Shared helpers for tests in the V2 building: start in the corridor (rig placed = scenario setup), walk with the
    /// left thumbstick (real XRI locomotion + gravity), push a fire door's bar with the palm.
    /// </summary>
    public abstract class BuildingSceneTest : XRSceneTest
    {
        /// <summary>
        /// Where the learner stands in the real play area (tracking space x/z). Thumbstick locomotion moves the rig,
        /// the head stays at this spot. Zero = centre; a test that walked room-scale first sets it to where it ended.
        /// </summary>
        protected Vector3 PlayAreaSpot;

        protected IEnumerator Setup(TrainingMode mode, Vector3 originPos, float yaw)
        {
            PlayAreaSpot = Vector3.zero;
            yield return LoadLab(mode);
            Assert.IsNotNull(GameObject.Find("[BUILDING_V2]"), "Run EscapeFire > V3 > Build Rescue Scenario");
            LabProgressiveScenarioController.Instance.SetPhase(ScenarioPhase.Phase2_ServerExplosionFire);
            // Scenario setup: the learner starts this test already at this spot (not a learner action).
            PlaceRig(originPos);
            Body(yaw);
            yield return Xr.Wait(0.3f);
        }

        protected void PlaceRig(Vector3 originPos)
        {
            var cc = Xr.Origin.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            Xr.Origin.transform.SetPositionAndRotation(originPos, Quaternion.identity);
            if (cc != null) cc.enabled = true;
        }

        /// <summary>Head height above the rig's floor, corrected for the camera offset object (Device mode).</summary>
        protected float TrackingHeadY(float headY) => headY - (Xr.TrackingSpace.position.y - Xr.Origin.transform.position.y);

        /// <summary>Head at the centre of the play area looking along <paramref name="yaw"/>, hands relaxed in front.</summary>
        protected void Body(float yaw, float headY = 1.6f, float pitch = 0f)
        {
            headY = TrackingHeadY(headY);
            Vector3 spot = new Vector3(PlayAreaSpot.x, headY, PlayAreaSpot.z);
            Xr.SetHeadTracking(spot, yaw, pitch);
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 tl = Xr.TrackingSpace.InverseTransformDirection(q * new Vector3(-0.2f, -0.5f, 0.25f));
            Vector3 tr = Xr.TrackingSpace.InverseTransformDirection(q * new Vector3(0.2f, -0.5f, 0.25f));
            Xr.SetHandTracking(Hand.Left, spot + tl, q);
            Xr.SetHandTracking(Hand.Right, spot + tr, q);
        }

        /// <summary><see cref="Body"/>, turning at a human pace while recording.</summary>
        protected IEnumerator BodyTo(float yaw, float headY = 1.6f, float pitch = 0f)
        {
            if (HumanPace)
            {
                float y0 = Xr.HeadRotation.eulerAngles.y, p0 = Mathf.DeltaAngle(0f, Xr.HeadRotation.eulerAngles.x);
                float h0 = Xr.HeadPosition.y - Xr.Origin.transform.position.y;
                float seconds = Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(y0, yaw)) / 130f, Mathf.Abs(pitch - p0) / 90f, Mathf.Abs(headY - h0) / 1.2f);
                for (float t = 0f; t < seconds; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                    Body(Mathf.LerpAngle(y0, yaw, k), Mathf.Lerp(h0, headY, k), Mathf.Lerp(p0, pitch, k));
                    yield return null;
                }
            }
            Body(yaw, headY, pitch);
        }

        protected IEnumerator WaitForScene(string name, float timeout = 20f)
        {
            for (float t = 0f; SceneManager.GetActiveScene().name != name; t += Time.unscaledDeltaTime)
            {
                Assert.Less(t, timeout, $"scene {name} never loaded (still in {SceneManager.GetActiveScene().name})");
                yield return null;
            }
            yield return null;
            yield return null;
            Xr?.Dispose(); // the rig of the previous scene is gone
            Xr = XRInputDriver.Create();
            PlayAreaSpot = Vector3.zero;
            yield return Xr.Wait(0.5f);
            Debug.Log($"[Flow] {name}: origin {Xr.Origin.transform.position} yaw {Xr.Origin.transform.eulerAngles.y:F0}, camera {Xr.Camera.transform.position} fwd {Xr.Camera.transform.forward}");
        }

        /// <summary>Learner turns to face the menu / result board (for the screenshot).</summary>
        protected IEnumerator FaceBoard()
        {
            var canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) yield break;
            Vector3 d = canvas.transform.position - Xr.Camera.transform.position;
            Body(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 1.6f, 5f);
            yield return Xr.Wait(0.3f);
        }

        /// <summary>Walks up to a canvas button and presses it with the right fingertip.</summary>
        protected IEnumerator PressUi(string label)
        {
            UIButtonPoke target = null;
            foreach (var b in Object.FindObjectsByType<UIButtonPoke>(FindObjectsSortMode.None))
                if (b.name.Contains(label)) target = b;
            Assert.IsNotNull(target, "button " + label);
            Vector3 into = target.transform.forward; // into the canvas
            Vector3 stand = target.transform.position - Flat(into) * 0.45f;
            yield return StickWalk(new Vector3(stand.x, 0f, stand.z));
            Body(Mathf.Atan2(into.x, into.z) * Mathf.Rad2Deg, 1.6f, 20f);
            yield return Xr.Wait(0.2f);
            int before = target.Presses;
            Vector3 face = target.GetComponent<Collider>().ClosestPoint(target.transform.position - into * 0.2f);
            yield return PressAndHold(Hand.Right, face, into);
            Assert.Greater(target.Presses, before, "fingertip pressed " + label);
        }

        /// <summary>
        /// Fingertip press that stays on the button: these buttons change the scene, so the hand must not move again
        /// afterwards (the rig is destroyed with the old scene).
        /// </summary>
        protected IEnumerator PressAndHold(Hand hand, Vector3 surfacePoint, Vector3 into)
        {
            Quaternion rot = Quaternion.LookRotation(into, Vector3.up);
            Xr.SetHand(hand, surfacePoint - into * 0.25f, rot);
            yield return Xr.Wait(0.4f); // the physical hand catches up
            var tip = PokeTip(hand);
            Vector3 tipOffset = tip != null ? tip.position - Xr.HandPosition(hand) : Vector3.zero;
            Vector3 from = surfacePoint - into * 0.06f - tipOffset, to = surfacePoint + into * 0.015f - tipOffset;
            Xr.SetHand(hand, from, rot);
            yield return Xr.Wait(0.1f);
            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                if (Xr.Origin == null) yield break; // the press already changed the scene
                Xr.SetHand(hand, Vector3.Lerp(from, to, t / 0.4f), rot);
                yield return null;
            }
            // the physical hand trails the controller a little: hold the finger there, as a person does
            for (float t = 0f; t < 0.3f && Xr.Origin != null; t += Time.deltaTime) yield return null;
        }

        /// <summary>On the stairs the left hand slides along the handrail (it is on the left all the way down).</summary>
        protected bool HoldRail;

        private void LeftHandOnRail()
        {
            Vector3 shoulder = Xr.Camera.transform.position + Vector3.down * 0.3f;
            foreach (var rail in Object.FindObjectsByType<EscapeFire.Interactions.Handrail>(FindObjectsSortMode.None))
            {
                Transform r = rail.transform; // a cylinder: its length runs along its own y
                float half = r.lossyScale.y;
                Vector3 p = r.position + r.up * Mathf.Clamp(Vector3.Dot(shoulder - r.position, r.up), -half, half);
                if (Vector3.Distance(p, shoulder) > 0.85f) continue; // out of an arm's reach
                Vector3 down = r.up.y > 0f ? -r.up : r.up;
                Xr.SetHand(Hand.Left, p + Vector3.up * 0.03f, Quaternion.LookRotation(down));
                return;
            }
        }

        /// <summary>Walks with the left thumbstick (head-relative) to each waypoint.</summary>
        protected IEnumerator StickWalk(params Vector3[] waypoints)
        {
            foreach (var wp in waypoints)
            {
                float t = 0f;
                while (true)
                {
                    Vector3 head = Xr.Camera.transform.position;
                    Vector3 d = wp - head;
                    d.y = 0f;
                    if (d.magnitude < 0.25f) break;
                    t += Time.unscaledDeltaTime; // real time: a paused game must fail here, not hang the run
                    Assert.Less(t, 20f, $"stuck walking to {wp} (head at {head}, timeScale {Time.timeScale})");
                    float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    float yaw = HumanPace ? Mathf.MoveTowardsAngle(Xr.HeadRotation.eulerAngles.y, want, 160f * Time.deltaTime) : want;
                    Body(yaw, 1.6f, HumanPace ? 8f : 0f);
                    if (HoldRail) LeftHandOnRail();
                    Vector3 stick = Quaternion.Euler(0f, want - yaw, 0f) * Vector3.forward; // still straight to the waypoint while turning
                    Xr.Thumbstick(Hand.Left, new Vector2(stick.x, stick.z));
                    yield return null;
                }
            }
            Xr.Thumbstick(Hand.Left, Vector2.zero);
            yield return Xr.Wait(0.2f);
        }

        /// <summary>Pushes a door's bar with the right hand (4 cm in) and holds a moment.</summary>
        protected IEnumerator PushBar(PushBarDoor door)
        {
            Collider bar = null;
            foreach (var c in door.GetComponentsInChildren<Collider>(true)) if (c.name == "PushBar") bar = c;
            Vector3 push = door.transform.forward;
            Vector3 face = bar.bounds.center - push * 0.03f;
            Quaternion rot = Quaternion.LookRotation(push);
            yield return Xr.MoveHand(Hand.Right, face - push * 0.15f, rot, 0.3f);
            yield return Xr.MoveHand(Hand.Right, face + push * 0.04f, rot, 0.3f);
            yield return Xr.Wait(0.6f);
        }

        protected static PushBarDoor Door(string stairwell, string name) =>
            GameObject.Find("[BUILDING_V2]").transform.Find(stairwell + "/" + name).GetComponent<PushBarDoor>();

        /// <summary>Both hands under the victim's armpits, rescuer low, hands about 45 cm above the floor.</summary>
        protected void HoldUnderArms(VictimBody v)
        {
            Xr.SetHand(Hand.Left, v.Armpit(true) + Vector3.up * 0.33f, Quaternion.LookRotation(Flat(v.ChestPoint - Xr.Camera.transform.position)));
            Xr.SetHand(Hand.Right, v.Armpit(false) + Vector3.up * 0.33f, Quaternion.LookRotation(Flat(v.ChestPoint - Xr.Camera.transform.position)));
        }

        /// <summary>Kneeling, facing the victim, backing away with the thumbstick while the hands keep hold under the arms.</summary>
        protected IEnumerator DragBackTo(VictimBody v, params Vector3[] waypoints)
        {
            foreach (var wp in waypoints)
            {
                for (float t = 0f; ; t += Time.deltaTime)
                {
                    Vector3 head = Xr.Camera.transform.position;
                    Vector3 d = wp - head; d.y = 0f;
                    if (d.magnitude < 0.2f) break;
                    Assert.Less(t, 25f, $"stuck dragging to {wp} (head {head})");
                    Assert.IsTrue(v.IsDragged, $"lost the grip at head {head}");
                    Vector3 look = Flat(v.ChestPoint - head);
                    float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                    Body(yaw, 0.85f, HumanPace ? 32f : 0f); // looking at him, as the rescuer does
                    Vector3 hands = head + look * 0.42f;
                    hands.y = v.Heels.y + 0.45f;
                    Vector3 side = Vector3.Cross(Vector3.up, look);
                    Xr.SetHand(Hand.Left, hands - side * 0.2f, Quaternion.LookRotation(look));
                    Xr.SetHand(Hand.Right, hands + side * 0.2f, Quaternion.LookRotation(look));
                    Vector3 local = Quaternion.Inverse(Quaternion.LookRotation(look)) * d.normalized;
                    Xr.Thumbstick(Hand.Left, new Vector2(local.x, local.z));
                    yield return null;
                }
            }
            Xr.Thumbstick(Hand.Left, Vector2.zero);
            yield return Xr.Wait(0.2f);
        }

        protected IEnumerator KneelAndGrip(VictimBody v, bool bothHands)
        {
            Vector3 look = Flat(v.ChestPoint - Xr.Camera.transform.position);
            yield return BodyTo(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 0.85f, 35f);
            yield return Xr.Wait(0.2f);
            yield return Xr.MoveHand(Hand.Right, v.Armpit(false), Quaternion.LookRotation(look), 0.4f);
            Xr.Grip(Hand.Right, true);
            if (bothHands)
            {
                yield return Xr.MoveHand(Hand.Left, v.Armpit(true), Quaternion.LookRotation(look), 0.4f);
                Xr.Grip(Hand.Left, true);
            }
            yield return Xr.Wait(0.3f);
        }

        /// <summary>
        /// The victim lying in the corridor (learner already kneeling at his head): both hands under the
        /// armpits, drag back to the stairwell door, put him down, push the fire door's bar, kneel again in the doorway
        /// and drag him through onto the landing and the first steps.
        /// </summary>
        protected IEnumerator DragIntoStairwellA(VictimBody v, string shotPrefix)
        {
            // open the stairwell door first (he lies with his head at it), then kneel in the doorway at his head
            Xr.Grip(Hand.Left, false); Xr.Grip(Hand.Right, false);
            var door = Door("StairwellA", "FireDoor_F3");
            yield return StickWalk(new Vector3(0.7f, 0f, -12.9f));
            yield return BodyTo(185f, 1.6f, HumanPace ? 12f : 0f);
            yield return Xr.Wait(0.2f);
            yield return PushBar(door);
            Assert.IsTrue(door.IsOpen, "fire door pushed open");
            yield return StickWalk(new Vector3(0.3f, 0f, -13.15f)); // in the doorway (keeps the door open), at his head
            yield return KneelAndGrip(v, true);
            Assert.IsTrue(v.IsDragged, "Rautek hold with both hands");
            HoldUnderArms(v);
            yield return Xr.Wait(0.5f);
            Shot(shotPrefix + "02_two_hands_under_the_arms");
            // walk backwards straight through the doorway: his body follows in line with it
            yield return DragBackTo(v, new Vector3(0.3f, 0f, -14.0f));
            Shot(shotPrefix + "03_dragging_backwards");
            yield return DragBackTo(v, new Vector3(0.5f, 0f, -14.6f), new Vector3(0.6f, 0f, -15.5f));
            yield return Xr.Wait(0.3f);
            Shot(shotPrefix + "04_in_the_stairwell");
            Debug.Log($"[Rautek] heels {v.Heels} chest {v.ChestPoint} safe={v.IsSafe} maxHead={v.MaxHeadHeight:F2} dragged={v.DragDistance:F1}m");
            Assert.IsTrue(v.IsSafe, $"victim inside the protected stairwell (heels {v.Heels}, chest {v.ChestPoint})");
            Assert.Less(v.MaxHeadHeight, 1.0f, "his head stayed low while dragged");
        }

        /// <summary>Walks up to Minh at the lift and takes him by the shoulder; he goes to the stairs.</summary>
        protected IEnumerator StopMinh(string shot = null)
        {
            var minh = Object.FindFirstObjectByType<PanicRunner>();
            Assert.IsTrue(minh.Active, "Minh is at the lift");
            yield return StickWalk(new Vector3(-7.45f, 0f, -11.15f)); // an arm's length from him
            Vector3 look = Flat(minh.ShoulderPoint - Xr.Camera.transform.position);
            yield return BodyTo(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
            yield return GripAt(Hand.Right, minh.ShoulderPoint, 0.4f);
            yield return Xr.Wait(0.3f);
            if (shot != null) Shot(shot);
            Debug.Log($"[StopMinh] stopped={minh.Stopped} trapped={minh.Trapped} shoulder={minh.ShoulderPoint} hand={Xr.HandPosition(Hand.Right)} head={Xr.HeadPosition} t={Time.time:F1}");
            Assert.IsTrue(minh.Stopped, "taken by the arm, he listens");
            yield return Release(Hand.Right);
        }

        /// <summary>
        /// Way down two storeys in a stairwell, from the top landing to the exit door on the ground (local x to the
        /// right going in, z away from the door): landings 2.6 m deep, flights in between.
        /// </summary>
        protected static Vector3[] StairsDown(System.Func<float, float, Vector3> at, bool fromTheDoor = true)
        {
            var p = new System.Collections.Generic.List<Vector3>();
            if (fromTheDoor) p.Add(at(0f, 0.7f));
            for (int storey = 0; storey < 2; storey++)
                p.AddRange(new[] { at(-0.65f, 2.3f), at(-0.65f, 5.7f), at(0f, 6.5f), at(0.65f, 5.7f), at(0.65f, 2.3f), storey == 0 ? at(0f, 1.6f) : at(0.6f, 0.7f) });
            return p.ToArray();
        }

        /// <summary>Stairwell A, local -> world.</summary>
        protected static Vector3 StairA(float x, float z) => new Vector3(-x, 0f, -13.2f - z);

        /// <summary>
        /// The casualty lies in the stairwell: put him down, a hand over his mouth and chest until his breathing is felt,
        /// then take his far shoulder and draw it across to roll him onto his side.
        /// </summary>
        protected IEnumerator CareFor(VictimBody v, string shotPrefix)
        {
            Xr.Grip(Hand.Left, false); Xr.Grip(Hand.Right, false);
            yield return Xr.Wait(0.8f); // he is lowered to the floor
            Vector3 look = Flat(v.ChestPoint - Xr.Camera.transform.position);
            Quaternion down = Quaternion.LookRotation(look) * Quaternion.Euler(40f, 0f, 0f);
            yield return BodyTo(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 0.85f, 50f);
            yield return Xr.MoveHand(Hand.Right, v.HeadPoint + Vector3.up * 0.14f, down, 0.5f);
            yield return Xr.Wait(2.5f);
            Shot(shotPrefix + "05_does_he_breathe");
            Assert.IsTrue(v.BreathingChecked, "felt him breathe");
            Vector3 from = v.RollPoint(true);
            yield return Xr.MoveHand(Hand.Right, from, down, 0.5f);
            Xr.Grip(Hand.Right, true);
            yield return Xr.Wait(0.3f);
            yield return Xr.MoveHand(Hand.Right, from - v.transform.right * 0.34f + Vector3.up * 0.12f, down, 1.0f);
            yield return Xr.Wait(0.4f);
            Xr.Grip(Hand.Right, false);
            yield return Xr.Wait(0.8f);
            Shot(shotPrefix + "06_on_his_side");
            Assert.IsTrue(v.OnHisSide, "rolled onto his side");
        }

        /// <summary>
        /// Talks to the commander at the assembly point: waits until he has come up and asked, answers each question by
        /// touching a reply with the fingertip. <paramref name="first"/> = reply to "who is still inside" (default: the truth).
        /// </summary>
        protected IEnumerator TalkToCommander(int first = -1, string shot = null)
        {
            var c = AssemblyPoint.Instance.Commander;
            for (int asked = 0; asked < 3; asked++)
            {
                for (float t = 0f; !c.Waiting && c.Question != 4; t += Time.deltaTime)
                {
                    Assert.Less(t, 20f, $"the commander asks (question {c.Question}: {c.Said})");
                    yield return null;
                }
                if (c.Question == 4) break;
                Vector3 to = c.transform.position - Xr.Camera.transform.position;
                yield return BodyTo(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 1.6f, 14f);
                yield return Xr.Wait(0.5f);
                if (shot != null) Shot($"{shot}_{c.Question}");
                var b = c.Buttons[asked == 0 && first >= 0 ? first : c.TrueReply].transform;
                Vector3 into = b.forward;
                Vector3 face = b.GetComponent<Collider>().ClosestPoint(b.position - into * 0.2f);
                yield return Poke(Hand.Right, face, into, 0.015f);
                Assert.IsFalse(c.Waiting, $"reply touched (question {c.Question})");
                if (asked == 0) Assert.IsTrue(AssemblyPoint.Instance.Answered, "the commander has the answer to the roll call");
            }
            for (float t = 0f; c.Question != 4 && t < 12f; t += Time.deltaTime) yield return null;
            yield return Xr.Wait(0.2f);
        }
    }
}
