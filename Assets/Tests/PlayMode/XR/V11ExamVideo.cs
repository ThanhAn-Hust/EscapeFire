using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using EscapeFire.Core;
using EscapeFire.Interactions;
using EscapeFire.NPC;
using EscapeFire.Player;
using EscapeFire.Scenario;
using EscapeFire.UI;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// The exam (no hints) played by an ordinary, slightly clumsy person: <see cref="HumanBody"/> moves the headset and the two
    /// controllers, this class decides what to try next by looking at what happened, misses things, tries again.
    /// Nothing in the game is called, the fire starts when the scenario starts it, and mistakes count in the result.
    /// Output: Logs/Video/&lt;time&gt;_exam/gameplay.mp4. Run alone, with a GPU:
    /// bash Tools/run_playmode.sh "EscapeFire.Tests.PlayMode.XR.V11ExamVideo" exam
    /// </summary>
    [Category("Demo")]
    public class V11ExamVideo : BuildingSceneTest
    {
        private HumanBody _me;
        private XRVideoRecorder _rec;
        private HumanBody.Arm L => _me.Left;
        private HumanBody.Arm R => _me.Right;
        private float _t0;
        private OxygenSystem _air;

        private void Note(string s)
        {
            var c = LabProgressiveScenarioController.Instance;
            var o2 = Object.FindFirstObjectByType<OxygenSystem>();
            Debug.Log($"[Exam] {Time.time - _t0,6:0.0}s {s} | {(c != null ? c.CurrentPhase.ToString() : SceneManager.GetActiveScene().name)} O2 {(o2 != null ? o2.CurrentOxygen : -1f):0} head {(_me != null ? _me.Head : Vector3.zero):F2}");
            _rec?.Caption(s);
        }

        private void OnMentor(MentorMessageEvent e) => Debug.Log($"[Exam] {Time.time - _t0,6:0.0}s   game: {e.Message}");
        private static bool Over => SceneManager.GetActiveScene().name != SceneNames.LAB || LabProgressiveScenarioController.Instance == null ||
                                    LabProgressiveScenarioController.Instance.CurrentPhase >= ScenarioPhase.Phase4_CompletedWin;
        private static Vector3 ServerFireAt => LabProgressiveScenarioController.Instance.ServerFire.transform.position + Vector3.up * 0.8f;

        [UnityTest, Timeout(1500000)]
        public IEnumerator PlayTheExam()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Recording needs a GPU (run without -nographics).");
            int seed = int.TryParse(Environment.GetEnvironmentVariable("EF_EXAM_SEED"), out int s) ? s : 11;
            yield return LoadLab(TrainingMode.Exam, stayInLab: false);
            Random.InitState(seed);
            _t0 = Time.time;
            EventBus<MentorMessageEvent>.Subscribe(OnMentor);
            yield return null;
            _me = HumanBody.Begin(Xr);
            yield return _me.Wait(0.8f);
            _me.Measure();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Video", DateTime.Now.ToString("yyyyMMdd_HHmm") + "_exam");
            _rec = XRVideoRecorder.Begin(dir);
            _rec.Plain("<b>EscapeFire</b> · Bài kiểm tra · tay cầm VR");
            try
            {
                var steps = new Func<IEnumerator>[] { LookAround, Startled, RaiseAlarm, TakeExtinguisher, PullPin, CutPower, FightFire, HelpHoa, BackToTheDoor, Call114, ThroughTheDoor, HoldMinh, SaveNam, DownTheStairs, Report };
                foreach (var step in steps)
                {
                    if (Over) { Note("drill over before " + step.Method.Name); break; }
                    Note("-- " + step.Method.Name);
                    yield return UntilOver(step());
                }
                _me.Stick = _me.RightStick = Vector2.zero;
                yield return ResultRoom();
            }
            finally
            {
                string path = _rec.VideoPath;
                long frames = _rec.Frames;
                _rec.Stop();
                _rec = null;
                Debug.Log($"[Video] {path} frames={frames} ({frames / 30f:0.0}s) seed {seed}");
                foreach (var it in SessionResult.Scorecard) Debug.Log($"[Exam] score {it.Key} {it.Points}/{it.MaxPoints} {it.Note}");
            }
        }

        /// <summary>Plays a step, dropped at once when the drill ends (the result scene takes the rig away).</summary>
        private IEnumerator UntilOver(IEnumerator step)
        {
            var stack = new System.Collections.Generic.Stack<IEnumerator>();
            stack.Push(step);
            while (stack.Count > 0 && !Over)
            {
                // coughs, sees the oxygen falling on the wrist: ducks, and stays down until the clean stairwell
                if (_air == null) _air = Object.FindFirstObjectByType<OxygenSystem>();
                if (_me.Ceiling > 1.3f && _air != null && _air.CurrentOxygen < 68f) { Note("ducks under the smoke"); _me.Ceiling = 1.2f; }
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator inner) stack.Push(inner);
                else yield return top.Current;
            }
        }

        [TearDown]
        public void StopRecording() // a failed step never reaches its finally block: keep the video anyway
        {
            EventBus<MentorMessageEvent>.Unsubscribe(OnMentor);
            if (_rec != null) _rec.Stop();
            _rec = null;
            if (_me != null) Object.Destroy(_me.gameObject);
        }

        // ------------------------------------------------------------------ before the fire

        private IEnumerator LookAround()
        {
            var c = LabProgressiveScenarioController.Instance;
            Vector3 start = _me.Head;
            float y = _me.Yaw;
            _me.Yaw = y - 38f; _me.Pitch = 4f;
            yield return _me.Wait(1.5f);
            _me.Yaw = y + 30f; _me.Pitch = 14f;
            yield return _me.Wait(1.3f);
            // plays with the controllers: turns them over, waves the ray about
            R.Target = _me.Carry(new Vector3(0.14f, -0.22f, 0.42f), new Vector3(-8f, -4f, 0f));
            _me.Yaw = y + 8f; _me.Pitch = 16f;
            yield return _me.Wait(0.8f);
            R.Target = _me.Carry(new Vector3(0.13f, -0.2f, 0.4f), new Vector3(-14f, -24f, 72f));
            yield return _me.Wait(0.7f);
            R.Target = _me.Carry(new Vector3(0.15f, -0.22f, 0.42f), new Vector3(6f, 22f, -48f));
            L.Target = _me.Carry(new Vector3(-0.15f, -0.24f, 0.42f), new Vector3(-10f, 14f, -55f));
            yield return _me.Wait(0.8f);
            R.TriggerWanted = 1f;
            L.Target = _me.Carry(new Vector3(-0.16f, -0.24f, 0.4f), new Vector3(4f, -8f, 30f));
            yield return _me.Wait(0.3f);
            R.TriggerWanted = 0f;
            _me.Relax(R);
            yield return _me.Wait(0.5f);
            _me.Relax(L);
            // strolls a little and points at a screen
            yield return _me.Walk(start + _me.Body * new Vector3(0.3f, 0f, 1.6f), 0.4f, null, 0.7f, 4f);
            _me.Yaw += 45f;
            yield return _me.Wait(1f);
            for (int i = 0; c.CurrentPhase == ScenarioPhase.Phase0_PeacefulPractice; i++) yield return Dawdle(i);
        }

        /// <summary>Waiting, bored: follows a classmate with the ray, reads the wrist, tries the radio and the bottles with the ray, wanders.</summary>
        private IEnumerator Dawdle(int i)
        {
            if (i % 4 == 0)
            {
                var n = Object.FindObjectsByType<NPCSimulator>(FindObjectsSortMode.None).OrderBy(x => Vector3.Distance(x.transform.position, _me.Head)).First();
                _me.LookAt(n.transform.position + Vector3.up * 1.2f, 4f, 3f);
                yield return _me.PointAt(R, () => n.transform.position + Vector3.up * 1.1f, 12f);
                R.AimError = new Vector2(9f, -7f);
                yield return _me.Wait(0.35f);
                R.AimError = new Vector2(-8f, 4f);
                yield return _me.Wait(0.4f);
                _me.Relax(R);
            }
            else if (i % 4 == 1)
            {
                // the wrist display: lifts the left hand and turns it to the eyes
                _me.Pitch = 22f;
                L.Tremble = 0.7f;
                L.Target = _me.Carry(new Vector3(-0.06f, -0.2f, 0.4f), new Vector3(-18f, 34f, -20f));
                yield return _me.Wait(0.9f);
                L.Target = _me.Carry(new Vector3(-0.05f, -0.18f, 0.38f), new Vector3(-24f, 40f, 12f));
                yield return _me.Wait(1.1f);
                _me.Relax(L);
                _me.Pitch = 8f;
            }
            else if (i % 4 == 2)
            {
                yield return _me.Walk(_me.Head + _me.Body * new Vector3(0.9f, 0f, 0.6f), 0.35f, null, 0.7f, 2.5f);
                _me.Yaw += Random.Range(25f, 60f);
                yield return _me.Wait(0.7f);
            }
            else
            {
                var radio = Object.FindFirstObjectByType<Radio>();
                _me.LookAt(radio.transform.position, -5f);
                yield return _me.Wait(0.5f);
                yield return _me.PointAt(R, () => radio.transform.position, 7f);
                yield return _me.Wait(0.5f);
                R.AimError = new Vector2(14f, 2f); // along to the extinguisher side
                yield return _me.Wait(0.6f);
                _me.Relax(R);
                _me.Yaw -= 70f;
                yield return _me.Wait(0.8f);
            }
        }

        private IEnumerator Startled()
        {
            var c = LabProgressiveScenarioController.Instance;
            Vector3 fire = ServerFireAt;
            yield return _me.Wait(0.9f); // what was that?
            yield return _me.Look(fire, 0.8f);
            while (c.CurrentPhase == ScenarioPhase.Phase1_PowerFlickerWarning)
            {
                // what is wrong with that cabinet? points at it, a step closer, looks round at the others
                yield return _me.PointAt(R, () => fire, 10f);
                yield return _me.Wait(0.6f);
                _me.Relax(R);
                if (c.CurrentPhase != ScenarioPhase.Phase1_PowerFlickerWarning) break;
                _me.LookAt(fire, Random.Range(30f, 50f), 4f);
                yield return _me.Wait(0.9f);
                _me.LookAt(fire, Random.Range(-5f, 5f));
                yield return _me.Wait(0.8f);
            }
            // flinches: hands up, half a step back
            _me.LookAt(fire);
            R.Target = _me.Carry(new Vector3(0.2f, -0.16f, 0.36f), new Vector3(-35f, -12f, -10f));
            L.Target = _me.Carry(new Vector3(-0.19f, -0.2f, 0.34f), new Vector3(-30f, 14f, 14f));
            _me.Stick = new Vector2(0f, -0.8f);
            yield return _me.Wait(0.6f);
            _me.Stick = Vector2.zero;
            yield return _me.Wait(0.7f);
            _me.Relax(L); _me.Relax(R);
            yield return _me.Wait(0.4f);
        }

        // ------------------------------------------------------------------ alarm and 114

        private static Vector3 IntoWall(Collider c)
        {
            Vector3 d = c.bounds.center - Camera.main.transform.position;
            return c.bounds.size.z <= c.bounds.size.x ? new Vector3(0f, 0f, Mathf.Sign(d.z)) : new Vector3(Mathf.Sign(d.x), 0f, 0f);
        }

        private IEnumerator RaiseAlarm()
        {
            var alarm = Object.FindFirstObjectByType<FireAlarmButton>();
            var face = alarm.GetComponent<Collider>();
            // where was it... looks the wrong way first
            _me.LookAt(alarm.transform.position, 55f, 4f);
            yield return _me.Wait(0.9f);
            Vector3 into = IntoWall(face);
            yield return _me.Walk(face.bounds.center - into * 1.5f + Vector3.right * 0.35f, 0.35f);
            yield return _me.Look(face.bounds.center, 0.1f);
            into = IntoWall(face);
            // points at it, then goes up to it
            yield return _me.PointAt(R, () => face.bounds.center, 9f);
            yield return _me.Walk(face.bounds.center - into * 0.62f + Vector3.right * 0.08f, 0.16f, () => face.bounds.center, 0.6f, 5f);
            Vector3 handle = face.bounds.center - into * (Mathf.Min(face.bounds.extents.x, face.bounds.extents.z) + 0.012f);
            Vector3 side = Vector3.Cross(Vector3.up, into);
            Quaternion rot = Quaternion.LookRotation(into) * Quaternion.Euler(-4f, 0f, -14f);

            // first go: grabs the air beside and above the handle and pulls
            Vector3 miss = handle + side * 0.16f + Vector3.up * 0.12f - into * 0.06f;
            _me.Reach(R, () => _me.TipAt(R, miss, rot));
            yield return _me.Arrive(R);
            yield return _me.Grip(R, true);
            miss += Vector3.down * 0.1f + into * -0.02f;
            yield return _me.Wait(0.5f);
            yield return _me.Grip(R, false);
            miss = handle - into * 0.14f + Vector3.up * 0.04f;
            yield return _me.Wait(0.5f);
            Note(alarm.IsActivated ? "alarm: at once" : "alarm: missed the handle");
            for (int go = 0; go < 4 && !alarm.IsActivated; go++)
            {
                Vector3 at = handle + Vector3.up * 0.015f + side * Random.Range(-0.008f, 0.008f);
                _me.Reach(R, () => _me.TipAt(R, at, rot));
                _me.LookAt(handle, Random.Range(-2f, 2f), 2f);
                yield return _me.Arrive(R, 0.012f);
                yield return _me.Grip(R, true);
                yield return _me.Wait(0.15f);
                at += Vector3.down * 0.13f;
                rot *= Quaternion.Euler(14f, 0f, 0f); // the wrist tips down with the pull
                yield return _me.Wait(0.55f);
                yield return _me.Grip(R, false);
                rot = Quaternion.LookRotation(into) * Quaternion.Euler(-4f, 0f, -14f);
                at = handle - into * 0.12f;
                yield return _me.Wait(0.3f);
            }
            Note("alarm activated=" + alarm.IsActivated);
            _me.Relax(R);
            yield return _me.Wait(0.5f);
        }

        private IEnumerator Call114()
        {
            var radio = GameObject.Find("[RESCUE_V3]").transform.Find("RadioDock/Radio").GetComponent<Radio>();
            var grab = radio.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            var call = Call114Dialogue.Instance;
            Vector3 dock = radio.transform.position;
            Vector3 back = -IntoWall(Object.FindFirstObjectByType<FireAlarmButton>().GetComponent<Collider>());
            // forgot to call! lets Hoa sit by the wall for a moment
            yield return _me.Look(_hoa.transform.position + Vector3.up * 0.8f, 0.1f);
            yield return _me.Grip(R, false);
            _me.Relax(R);
            yield return _me.Wait(0.4f);
            yield return _me.Walk(dock + back * 1.15f, 0.25f, () => dock, 0.8f, 6f);
            yield return _me.Look(dock, 0.1f);
            // takes it with the ray: squeezes too early, the ray is beside it; then again
            R.AimError = new Vector2(11f, 3f);
            R.Target = _me.Aim(R, () => radio.transform.position, new Vector3(0.17f, -0.27f, 0.42f));
            yield return _me.Wait(0.6f);
            yield return _me.Grip(R, true);
            yield return _me.Wait(0.25f);
            yield return _me.Grip(R, false);
            for (int go = 0; go < 4 && !grab.isSelected; go++)
            {
                yield return _me.PointAt(R, () => radio.transform.position, 5f);
                yield return _me.Grip(R, true);
                yield return _me.Wait(0.15f);
                if (!grab.isSelected) yield return _me.Grip(R, false);
            }
            Note("radio held=" + grab.isSelected);
            if (!grab.isSelected) yield break;
            // the radio hangs on the ray: swings it about with the wrist, then pulls it in with the stick
            R.Target = _me.Carry(new Vector3(0.16f, -0.24f, 0.42f), new Vector3(-2f, -14f, -10f));
            yield return _me.Wait(0.6f);
            R.Target = _me.Carry(new Vector3(0.16f, -0.24f, 0.42f), new Vector3(2f, 7f, 14f));
            yield return _me.Wait(0.5f);
            _me.RightStick = new Vector2(0f, -1f);
            for (float t = 0f; t < 2.5f && Vector3.Distance(radio.transform.position, _me.HandPose(R).position) > 0.12f; t += Time.deltaTime) yield return null;
            yield return _me.Wait(0.15f);
            _me.RightStick = Vector2.zero;
            Note($"radio in hand, {Vector3.Distance(radio.transform.position, _me.HandPose(R).position):F2} m");

            // turns it over to see where the button is
            _me.Pitch = 24f;
            R.Tremble = 0.6f;
            R.Target = _me.Carry(new Vector3(0.1f, -0.2f, 0.42f), new Vector3(-12f, -10f, 62f));
            yield return _me.Wait(0.8f);
            R.Target = _me.Carry(new Vector3(0.08f, -0.2f, 0.42f), new Vector3(-6f, -18f, -28f));
            yield return _me.Wait(0.7f);
            R.Target = _me.Carry(new Vector3(0.07f, -0.18f, 0.42f), new Vector3(-4f, -6f, 0f));
            yield return _me.Wait(0.6f);

            var button = radio.transform.Find("PTT");
            float away = 0.14f;
            Func<Pose> finger = () =>
            {
                Vector3 outward = button.position - radio.transform.position;
                outward = (outward - Vector3.Project(outward, radio.transform.up)).normalized;
                Quaternion q = Quaternion.LookRotation(-outward + _me.Body * Vector3.forward * 0.35f) * Quaternion.Euler(0f, 0f, 10f);
                return _me.TipAt(L, button.position + outward * away, q);
            };
            for (int press = 0; press < 12 && !call.IsComplete && !Over; press++)
            {
                _me.LookAt(radio.transform.position, 0f, -6f);
                bool byFinger = press < 3;
                if (byFinger)
                {
                    _me.Reach(L, finger);
                    L.Tremble = 0.35f;
                    away = 0.09f;
                    yield return _me.Wait(press == 0 ? 0.8f : 0.4f);
                    away = 0.002f;
                }
                else { _me.Relax(L); R.TriggerWanted = 1f; }
                // the first time lets go too soon: nothing was said
                float hold = press == 0 ? 0.45f : Random.Range(1.15f, 1.6f), tx = 0f;
                for (float t = 0f; t < hold + 0.8f && tx < hold; t += Time.deltaTime) { if (radio.IsTransmitting) tx += Time.deltaTime; yield return null; }
                Note($"radio press {press} finger={byFinger} on air {tx:F2}s missing {call.Checker.Missing.Count()}");
                away = 0.1f;
                R.TriggerWanted = 0f;
                yield return _me.Wait(press == 0 ? 0.5f : Call114Dialogue.AnswerDelay + Random.Range(0.5f, 1f));
                if (press == 2) { _me.LookAt(_hoa.transform.position + Vector3.up * 0.8f); yield return _me.Wait(0.7f); }
            }
            Note("114 complete=" + call.IsComplete);
            _me.Relax(L);
            yield return _me.Wait(0.6f);
            R.Target = _me.Carry(new Vector3(0.3f, -0.45f, 0.3f), new Vector3(25f, 10f, -20f));
            _me.Pitch = 10f;
            yield return _me.Wait(0.4f);
            yield return _me.Grip(R, false); // just drops it
            _me.Relax(R);
        }

        // ------------------------------------------------------------------ extinguisher

        private FireExtinguisher _co2;

        private static Transform Handle(FireExtinguisher e) => e.transform.Find("CarryHandle") != null ? e.transform.Find("CarryHandle") : e.transform;
        private static bool Held(FireExtinguisher e) => e.GetComponent<ExtinguisherXRBinding>().IsHeld;

        private IEnumerator TakeExtinguisher()
        {
            var all = Object.FindObjectsByType<FireExtinguisher>(FindObjectsSortMode.None).OrderBy(e => Vector3.Distance(e.transform.position, _me.Head)).ToArray();
            foreach (var e in all) Debug.Log($"[Exam] extinguisher {e.name} {e.Type} at {e.transform.position:F2} handle {Handle(e).position:F2} rot {Handle(e).eulerAngles:F0}");
            _co2 = all.First(e => e.Type == ExtinguisherType.CO2);
            var wrong = all.FirstOrDefault(e => e.Type != ExtinguisherType.CO2 && Vector3.Distance(e.transform.position, _co2.transform.position) < 2.5f);
            if (wrong != null)
            {
                yield return Take(wrong, false);
                if (Held(wrong))
                {
                    // reads the label, turning it in the wrist: not this one
                    _me.Pitch = 34f;
                    R.Target = _me.Carry(new Vector3(0.1f, -0.2f, 0.5f), new Vector3(-6f, 35f, 12f));
                    yield return _me.Wait(1.0f);
                    R.Target = _me.Carry(new Vector3(0.1f, -0.2f, 0.5f), new Vector3(4f, -30f, -10f));
                    yield return _me.Wait(1.1f);
                    Note("wrong one: " + wrong.Type);
                    R.Target = _me.Carry(new Vector3(0.38f, -0.65f, 0.35f), new Vector3(5f, 20f, 0f));
                    yield return _me.Wait(0.6f);
                    yield return _me.Grip(R, false);
                    _me.Relax(R);
                    yield return _me.Wait(0.3f);
                }
            }
            for (int go = 0; go < 4 && !Held(_co2) && !Over; go++) yield return Take(_co2, go == 0);
            Note("CO2 held=" + Held(_co2));
        }

        private IEnumerator Take(FireExtinguisher e, bool fumble)
        {
            Transform h = Handle(e);
            var mount = e.GetComponent<ExtinguisherMount>();
            Vector3 wall = WallDirection(h.position);
            yield return _me.Walk(h.position - wall * 0.62f + Vector3.Cross(Vector3.up, wall) * 0.08f, 0.17f, null, 0.9f, 12f);
            yield return _me.Look(h.position, 0f);
            _me.Height = 1.32f;
            yield return _me.Wait(0.35f);
            _me.LookAt(h.position, 2f, -3f);
            Vector3 off = fumble ? new Vector3(0.13f, 0.24f, 0f) : Vector3.zero;
            Quaternion grip = Quaternion.LookRotation(wall) * Quaternion.Euler(8f, -70f, -6f); // from the side, the wrist comfortable
            _me.Eyes = () => h.position + Vector3.up * 0.1f;
            _me.Reach(R, () => new Pose(h.position + off - wall * (off.x * 0.8f), grip));
            yield return _me.Arrive(R);
            if (fumble)
            {
                yield return _me.Grip(R, true); // closed on nothing
                yield return _me.Wait(0.2f);
                yield return _me.Grip(R, false);
                off = Vector3.zero;
                yield return _me.Arrive(R, 0.02f);
            }
            Vector3 hook = h.position;
            Vector3 at = hook;
            _me.Reach(R, () => new Pose(at, grip)); // a fixed place from here on: the bottle follows the hand, not the other way round
            yield return _me.Grip(R, true);
            yield return _me.Wait(0.15f);
            if (!Held(e)) { Note("grip missed " + e.name); _me.Eyes = null; yield return _me.Grip(R, false); _me.Relax(R); yield break; }
            // tugs it straight out first (it hangs on a hook), then lifts
            at = hook - wall * 0.07f;
            yield return _me.Wait(0.45f);
            at = hook + Vector3.up * 0.12f;
            yield return _me.Wait(0.5f);
            at = hook + Vector3.up * 0.13f - wall * 0.22f;
            yield return _me.Wait(0.45f);
            Debug.Log($"[Exam] {e.name} off the hook={mount == null || !mount.IsMounted}");
            _me.Eyes = null;
            R.Reaches = false;
            R.Target = _me.Carry(new Vector3(0.18f, -0.34f, 0.42f), new Vector3(0f, 0f, -6f));
            _me.Height = 1.6f;
            _me.Stick = new Vector2(0.15f, -0.7f);
            yield return _me.Wait(0.5f);
            _me.Stick = Vector2.zero;
            yield return _me.Wait(0.3f);
        }

        /// <summary>The way into the wall a thing hangs on.</summary>
        private static Vector3 WallDirection(Vector3 p)
        {
            Vector3 best = Vector3.back;
            float d = 1f;
            foreach (var dir in new[] { Vector3.back, Vector3.forward, Vector3.left, Vector3.right })
                foreach (var h in Physics.RaycastAll(p + Vector3.up * 0.35f, dir, 1f, ~0, QueryTriggerInteraction.Ignore))
                    if (h.distance < d && h.collider.bounds.size.y > 1.5f && h.collider.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() == null) { d = h.distance; best = dir; }
            return best;
        }

        private IEnumerator PullPin()
        {
            Transform pin = _co2.transform.Find("SafetyPin");
            // turns to the fire and squeezes: nothing comes out. Ah, the pin.
            _me.LookAt(ServerFireAt);
            yield return _me.Wait(0.5f);
            R.TriggerWanted = 1f;
            yield return _me.Wait(0.5f);
            R.TriggerWanted = 0f;
            yield return _me.Wait(0.35f);
            for (int go = 0; go < 6 && !_co2.IsPinPulled && !Over; go++)
            {
                R.Target = _me.Carry(new Vector3(0.12f, -0.27f, 0.44f), new Vector3(-4f, -8f, 0f));
                float outBy = 0f;
                _me.Pitch = 32f;
                Vector3 local = _co2.transform.InverseTransformPoint(pin.position + _co2.transform.right * 0.035f);
                _me.Reach(L, () => new Pose(_co2.transform.TransformPoint(local) + _co2.transform.right * outBy, _me.Body * Quaternion.Euler(18f, 42f, 22f)));
                yield return _me.Arrive(L, 0.02f);
                yield return _me.Grip(L, true);
                yield return _me.Wait(0.15f);
                outBy = go == 0 ? 0.035f : 0.13f; // the first pull is too timid
                yield return _me.Wait(0.5f);
                Note($"pin try {go}: pulled={_co2.IsPinPulled}");
                if (go > 0) outBy = 0.2f;
                yield return _me.Grip(L, false);
                yield return _me.Wait(0.15f);
            }
            _me.Relax(L);
            _me.Pitch = 8f;
            yield return _me.Wait(0.3f);
        }

        private IEnumerator CutPower()
        {
            var breaker = Object.FindFirstObjectByType<CircuitBreakerSwitch>();
            Vector3 bp = breaker.transform.position;
            R.Target = _me.Carry(new Vector3(0.2f, -0.42f, 0.36f), new Vector3(6f, 0f, -8f));
            yield return _me.Walk(new Vector3(1.5f, 0f, -5.6f), 0.5f);
            yield return _me.Walk(new Vector3(6.9f, 0f, -5.6f), 0.5f);
            yield return _me.Walk(new Vector3(7f, 0f, -1.4f), 0.45f);
            yield return _me.Walk(new Vector3(bp.x - 0.68f, 0f, bp.z - 0.2f), 0.18f, () => bp, 0.8f, 8f);
            yield return _me.Look(bp, 0.2f);
            var door = breaker.transform.Find("EF_PanelDoorHinge").GetComponent<HingeGrab>();
            var lever = breaker.transform.Find("EF_BreakerLever").GetComponent<HingeGrab>();
            Transform dg = door.transform.Find("GrabPoint"), lg = lever.transform.Find("Arm/GrabPoint");
            float max = (float)typeof(HingeGrab).GetField("maxAngle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(door);
            for (int go = 0; go < 4 && Mathf.Abs(door.Angle) < 75f; go++)
            {
                yield return Swing(door, dg, Vector3.up, (go == 0 ? 45f : 100f) * Mathf.Sign(max), go == 0 ? 0.7f : 1f);
                Note($"panel door {door.Angle:F0}");
            }
            for (int go = 0; go < 4 && breaker.IsPowerOn; go++)
            {
                yield return Swing(lever, lg, lever.transform.right, go == 0 ? 30f : 95f, 0.7f);
                Note("power on=" + breaker.IsPowerOn);
            }
            _me.Relax(L);
        }

        /// <summary>Takes hold of something on a hinge with the left hand and moves it round.</summary>
        private IEnumerator Swing(HingeGrab hinge, Transform at, Vector3 axis, float degrees, float seconds)
        {
            Vector3 p = at.position, pivot = hinge.transform.position;
            _me.LookAt(p, Random.Range(-3f, 3f));
            Quaternion rot = Quaternion.LookRotation(Flat(p - _me.Head)) * Quaternion.Euler(-3f, 0f, -24f);
            float angle = 0f;
            _me.Reach(L, () => { var q = Quaternion.AngleAxis(angle, axis); return new Pose(pivot + q * (p - pivot), Quaternion.Slerp(Quaternion.identity, q, 0.6f) * rot); });
            yield return _me.Arrive(L, 0.02f);
            yield return _me.Grip(L, true);
            for (float t = 0f; t < seconds; t += Time.deltaTime) { angle = degrees * 1.12f * Mathf.SmoothStep(0f, 1f, t / seconds); yield return null; }
            yield return _me.Wait(0.35f);
            yield return _me.Grip(L, false);
            yield return _me.Wait(0.1f);
        }

        private IEnumerator FightFire()
        {
            var fire = LabProgressiveScenarioController.Instance.ServerFire;
            Transform horn = _co2.transform.Find("Horn");
            var hold = horn.GetComponent<ExtinguisherHorn>();
            Vector3 b = fire.BasePoint;
            _me.Height = 1.45f;
            yield return _me.Walk(new Vector3(7f, 0f, 0.9f), 0.35f, null, 0.8f);
            yield return _me.Look(b, 0.1f);
            R.Target = _me.Carry(new Vector3(0.17f, -0.34f, 0.4f), new Vector3(0f, 0f, -4f));
            yield return _me.Wait(0.4f);
            for (int go = 0; go < 3 && !hold.IsHeld; go++)
            {
                _me.Pitch = 34f;
                _me.Reach(L, () => new Pose(horn.position - horn.forward * 0.05f, _me.Body * Quaternion.Euler(8f, 10f, 15f)));
                yield return _me.Arrive(L, 0.03f, 1.2f);
                yield return _me.Grip(L, true);
                if (!hold.IsHeld) yield return _me.Grip(L, false);
            }
            Note("horn held=" + hold.IsHeld);
            Vector3 aim = b + Vector3.up * 1.1f; // at the flames, as everybody does first
            L.Reaches = false;
            L.Tremble = 1.4f;
            L.Target = () => { Vector3 p = _me.Head + _me.Body * new Vector3(-0.13f, -0.3f, 0.45f); return new Pose(p, Quaternion.LookRotation(aim - p) * Quaternion.Euler(0f, 0f, 12f)); };
            yield return _me.Walk(new Vector3(7f, 0f, 1.5f), 0.2f, () => b + Vector3.up * 0.5f, 0.5f, 4f);
            yield return _me.Wait(0.2f);
            R.TriggerWanted = 1f;
            float sweep = 0f, wide = 0.35f, speed = 2.2f, next = 0f;
            Vector3 right = Vector3.Cross(Vector3.up, (b - _me.Head).normalized);
            for (float t = 0f; t < 30f && !fire.IsExtinguished && !_co2.IsEmpty && !Over; t += Time.deltaTime)
            {
                if (t > next) { next = t + Random.Range(0.6f, 1.4f); wide = Random.Range(0.22f, 0.55f); speed = Random.Range(1.8f, 3.6f); }
                sweep += speed * Time.deltaTime;
                float high = t < 1.3f ? 1.1f : Mathf.Max(0f, 1.1f - (t - 1.3f) * 2.2f); // remembers: the base
                if (t > 1.3f) _me.Height = 1.2f;
                aim = b + Vector3.up * high + right * (Mathf.Sin(sweep) * wide);
                _me.LookAt(b, 5f * Mathf.Sin(sweep - 0.6f), high > 0.3f ? -10f : -3f);
                yield return null;
            }
            Note($"fire out={fire.IsExtinguished} empty={_co2.IsEmpty}");
            yield return _me.Wait(0.5f); // keeps spraying a moment too long
            R.TriggerWanted = 0f;
            yield return _me.Wait(0.5f);
            yield return _me.Grip(L, false);
            _me.Relax(L);
            _me.LookAt(b, 8f);
            yield return _me.Wait(0.8f);
            R.Target = _me.Carry(new Vector3(0.38f, -0.6f, 0.25f), new Vector3(10f, 25f, 0f));
            yield return _me.Wait(0.6f);
            yield return _me.Grip(R, false);
            _me.Relax(R);
        }

        // ------------------------------------------------------------------ people

        private NPCSimulator _hoa;
        private EscortGrip _escort;

        private Func<Pose> SupportArm => _me.Carry(new Vector3(0.42f, -0.16f, 0.14f), new Vector3(-5f, 14f, -15f));

        private IEnumerator HelpHoa()
        {
            foreach (var n in Object.FindObjectsByType<NPCSimulator>(FindObjectsSortMode.None)) if (n.Role == NPCRole.HoaFaint) _hoa = n;
            _escort = _hoa.GetComponent<EscortGrip>();
            _me.Height = 1.25f;
            // looks round: is anybody still here?
            _me.Yaw += 100f;
            yield return _me.Wait(0.9f);
            yield return _me.Look(_hoa.transform.position + Vector3.up * 0.6f, 0.4f);
            for (float t = 0f; t < 15f && !_hoa.IsFainted; t += Time.deltaTime) yield return null;
            Vector3 g = _escort.GripPoint;
            yield return _me.Walk(new Vector3(7f, 0f, g.z - 0.25f), 0.25f, null, 1f, 12f);
            yield return _me.Look(g, 0.1f);
            for (int go = 0; go < 5 && !_escort.IsSupported && !Over; go++)
            {
                _me.Height = go == 0 ? 1.4f : 0.98f; // bends down too little the first time
                float off = go == 0 ? 0.12f : 0f;
                _me.Reach(R, () => new Pose(_escort.GripPoint + Vector3.up * (off - 0.02f), Quaternion.LookRotation(Flat(_escort.GripPoint - _me.Head)) * Quaternion.Euler(18f, 0f, -18f)));
                yield return _me.Wait(0.45f);
                _me.LookAt(_escort.GripPoint, 0f, -6f);
                yield return _me.Arrive(R, 0.05f);
                yield return _me.Grip(R, true);
                yield return _me.Wait(0.2f);
                Note($"Hoa try {go}: supported={_escort.IsSupported} distance {Vector3.Distance(_me.HandPose(R).position, _escort.GripPoint):F2}");
                if (!_escort.IsSupported) yield return _me.Grip(R, false);
            }
            // she comes up with the hand
            _me.Reach(R, () => new Pose(_escort.GripPoint + Vector3.down * 0.05f, Quaternion.LookRotation(Flat(_escort.GripPoint - _me.Head)) * Quaternion.Euler(0f, 0f, -18f)));
            _me.Height = 1.2f;
            yield return _me.Wait(2.6f);
            R.Reaches = false;
            R.Target = SupportArm;
            yield return _me.Wait(0.4f);
        }

        /// <summary>Leads Hoa somewhere at her pace: waits when she falls behind, glances at her, takes her again if she slipped away.</summary>
        private IEnumerator EscortWalk(Vector3 to, float stop = 0.3f)
        {
            for (int go = 0; go < 4; go++)
            {
                if (!_escort.IsSupported) yield return TakeHoaAgain();
                _me.Pace = () =>
                {
                    Vector3 gap = _hoa.transform.position - _me.HandPose(R).position; gap.y = 0f;
                    return !_escort.IsSupported ? 0f : Mathf.InverseLerp(1.15f, 0.7f, gap.magnitude);
                };
                var walk = _me.Walk(to, stop, null, 0.75f, 25f);
                float glance = Time.time + Random.Range(2f, 3.5f);
                while (_escort.IsSupported && walk.MoveNext())
                {
                    if (walk.Current is IEnumerator inner) { while (inner.MoveNext()) yield return null; continue; }
                    if (Time.time > glance && Time.time < glance + 0.7f) _me.LookAt(_hoa.transform.position + Vector3.up, 0f, 0f);
                    else if (Time.time > glance) glance = Time.time + Random.Range(3f, 5f);
                    yield return null;
                }
                _me.Pace = null;
                _me.Stick = Vector2.zero;
                if (_escort.IsSupported) yield break;
                Note("lost Hoa");
            }
        }

        private IEnumerator TakeHoaAgain()
        {
            yield return _me.Grip(R, false);
            for (int go = 0; go < 4 && !_escort.IsSupported; go++)
            {
                Vector3 g = _escort.GripPoint;
                _me.Height = 1.05f;
                yield return _me.Walk(g - Flat(g - _me.Head) * 0.5f, 0.25f, () => g, 0.8f, 6f);
                _me.Reach(R, () => new Pose(_escort.GripPoint, Quaternion.LookRotation(Flat(_escort.GripPoint - _me.Head)) * Quaternion.Euler(10f, 0f, -18f)));
                yield return _me.Arrive(R, 0.05f);
                yield return _me.Grip(R, true);
                if (!_escort.IsSupported) yield return _me.Grip(R, false);
            }
            Note("has Hoa again=" + _escort.IsSupported);
            _me.Height = 1.2f;
            yield return _me.Wait(2.2f); // she gets up slowly
            R.Reaches = false;
            R.Target = SupportArm;
            yield return _me.Wait(0.3f);
        }

        private IEnumerator BackToTheDoor()
        {
            yield return EscortWalk(new Vector3(7f, 0f, -5.5f), 0.45f);
            yield return EscortWalk(new Vector3(3.2f, 0f, -5.7f), 0.4f);
        }

        private IEnumerator ThroughTheDoor()
        {
            var checker = Object.FindFirstObjectByType<DoorHeatChecker>();
            var exit = checker.GetComponent<ExitDoor>();
            Vector3 d = exit.transform.position;
            yield return EscortWalk(new Vector3(d.x + 0.42f, 0f, d.z + 0.72f), 0.2f);
            yield return _me.Look(d + Vector3.up * 0.2f, 0.1f);
            var leaf = exit.transform.parent.Find("ExitDoor_HingeLeft");
            var hp = leaf.Find("EF_HandlePivotIn");
            Transform hg = hp.Find("GrabPoint");
            // starts for the handle, stops, remembers to feel the door first
            _me.Reach(L, () => new Pose(hg.position + Vector3.forward * 0.16f, Quaternion.LookRotation(Vector3.back) * Quaternion.Euler(0f, 0f, 20f)));
            yield return _me.Wait(0.7f);
            Vector3 surf = checker.GetComponent<Collider>().ClosestPoint(d + Vector3.forward + Vector3.up * 0.1f - Vector3.right * 0.3f);
            Quaternion backToDoor = Quaternion.LookRotation(Vector3.Cross(Vector3.forward, Vector3.up), Vector3.up);
            for (int go = 0; go < 4 && !checker.HasCheckedHeat && !Over; go++)
            {
                float gap = 0.1f;
                _me.Reach(L, () => new Pose(surf + Vector3.forward * gap, backToDoor));
                L.Tremble = 0.4f;
                yield return _me.Wait(0.5f);
                gap = 0.03f - go * 0.008f;
                yield return _me.Wait(go == 0 ? 0.7f : 1.8f); // takes the hand away too soon the first time
                Note("door felt=" + checker.HasCheckedHeat);
                gap = 0.12f;
                yield return _me.Wait(0.2f);
            }
            for (int go = 0; go < 5 && !exit.IsOpen && !Over; go++)
            {
                _me.LookAt(hg.position, 0f, -6f);
                Vector3 p = hg.position, pivot = hp.position, axis = hp.forward, hinge = leaf.position;
                float turn = 0f, push = 0f;
                Quaternion rot = Quaternion.LookRotation(Vector3.back) * Quaternion.Euler(0f, 0f, 18f);
                _me.Reach(L, () =>
                {
                    Quaternion q = Quaternion.AngleAxis(turn, axis), w = Quaternion.AngleAxis(push, Vector3.up);
                    Vector3 x = pivot + q * (p - pivot);
                    return new Pose(hinge + w * (x - hinge), w * q * rot);
                });
                yield return _me.Arrive(L, 0.02f);
                yield return _me.Grip(L, true);
                for (float t = 0f; t < 0.5f; t += Time.deltaTime) { turn = 48f * Mathf.SmoothStep(0f, 1f, t / 0.5f); yield return null; }
                yield return _me.Wait(0.3f);
                for (float t = 0f; t < 2.2f; t += Time.deltaTime)
                {
                    push = 98f * Mathf.SmoothStep(0f, 1f, t / 2.2f);
                    Vector3 reach = L.Target().position - _me.Head; reach.y = 0f;
                    if (reach.magnitude > 0.5f) _me.StepBy(reach.normalized * Mathf.Min(reach.magnitude - 0.5f, 1.2f * Time.deltaTime)); // steps in after the door
                    if (t > 0.3f) _me.LookAt(L.Target().position, 10f, -12f);
                    yield return null;
                }
                yield return _me.Grip(L, false);
                Note($"door open={exit.IsOpen}");
            }
            _me.Relax(L);
            yield return EscortWalk(new Vector3(0.3f, 0f, d.z - 0.2f), 0.35f);
            yield return EscortWalk(new Vector3(0.3f, 0f, -8.1f), 0.3f);
            _me.Height = 1.55f;
            _me.Yaw = 170f; // left, right: which way?
            yield return _me.Wait(0.35f);
            Note("in the corridor with Hoa at " + _hoa.transform.position.ToString("F1"));
        }

        private IEnumerator HoldMinh()
        {
            var minh = Object.FindFirstObjectByType<PanicRunner>();
            // sits Hoa down by the wall and goes after him
            _me.LookAt(_hoa.transform.position + Vector3.up);
            yield return _me.Wait(0.4f);
            yield return _me.Grip(R, false);
            _me.Relax(R);
            yield return _me.Wait(0.3f);
            for (int go = 0; go < 4 && !minh.Stopped && !minh.Trapped && !Over; go++)
            {
                Vector3 s = minh.ShoulderPoint;
                yield return _me.Walk(go == 0 ? new Vector3(-7.4f, 0f, -11.0f) : s - Flat(s - _me.Head) * 0.5f, 0.3f, null, 1f, 10f);
                _me.LookAt(minh.ShoulderPoint);
                float off = go == 0 ? 0.42f : 0f; // grabs past him at first
                _me.Reach(R, () => new Pose(minh.ShoulderPoint + Vector3.up * off - Flat(minh.ShoulderPoint - _me.Head) * 0.03f, Quaternion.LookRotation(Flat(minh.ShoulderPoint - _me.Head)) * Quaternion.Euler(10f, 0f, -20f)));
                yield return _me.Arrive(R, 0.05f, 1.2f);
                yield return _me.Grip(R, true);
                yield return _me.Wait(0.3f);
                if (!minh.Stopped)
                {
                    yield return _me.Grip(R, false);
                    off = 0f;
                    yield return _me.Arrive(R, 0.05f, 0.8f);
                    yield return _me.Grip(R, true);
                    yield return _me.Wait(0.25f);
                }
                Note($"Minh stopped={minh.Stopped} trapped={minh.Trapped}");
                yield return _me.Grip(R, false);
            }
            _me.Relax(R);
            yield return _me.Wait(1.0f);
        }

        private IEnumerator PushBarWith(PushBarDoor door, HumanBody.Arm a)
        {
            Collider bar = door.GetComponentsInChildren<Collider>(true).First(c => c.name == "PushBar");
            for (int go = 0; go < 4 && !door.IsOpen; go++)
            {
                Vector3 push = door.transform.forward, face = bar.bounds.center - push * 0.03f;
                _me.LookAt(face, 0f, -8f);
                float depth = -0.15f;
                _me.Reach(a, () => new Pose(face + push * depth, Quaternion.LookRotation(push) * Quaternion.Euler(-12f, 0f, a.Side * -10f)));
                yield return _me.Arrive(a, 0.03f);
                depth = 0.06f + go * 0.03f;
                yield return _me.Wait(0.9f);
            }
            Note($"{door.name} open={door.IsOpen}");
            _me.Relax(a);
        }

        private IEnumerator SaveNam()
        {
            var nam = GameObject.Find("[RESCUE_V3]").transform.Find("Victim_Nam").GetComponent<VictimBody>();
            yield return _me.Walk(new Vector3(0.75f, 0f, -11.9f), 0.3f);
            yield return _me.Look(nam.ChestPoint, 0.8f);
            var door = Door("StairwellA", "FireDoor_F3");
            yield return _me.Walk(new Vector3(0.7f, 0f, -12.9f), 0.2f);
            _me.Yaw = 185f;
            yield return _me.Wait(0.6f);
            yield return PushBarWith(door, R);
            yield return _me.Walk(new Vector3(0.3f, 0f, -13.15f), 0.2f);
            for (int go = 0; go < 4 && !nam.IsSafe && !Over; go++)
            {
                _me.Height = 0.85f;
                yield return _me.Look(nam.ChestPoint, 0.3f);
                // one hand, then the other
                foreach (var a in new[] { R, L })
                {
                    var arm = a;
                    _me.Reach(arm, () => new Pose(nam.Armpit(arm == L), Quaternion.LookRotation(Flat(nam.ChestPoint - _me.Head)) * Quaternion.Euler(15f, 0f, arm.Side * -20f)));
                    yield return _me.Arrive(arm, 0.04f);
                    yield return _me.Grip(arm, true);
                    yield return _me.Wait(0.25f);
                }
                Note($"Nam held={nam.IsDragged}");
                foreach (var a in new[] { L, R })
                {
                    var arm = a;
                    arm.Reaches = false;
                    arm.Tremble = 0.8f;
                    arm.Target = () =>
                    {
                        Vector3 look = Flat(nam.ChestPoint - _me.Head);
                        Vector3 p = _me.Head + look * 0.42f + Vector3.Cross(Vector3.up, look) * (arm.Side * 0.2f);
                        p.y = nam.Heels.y + 0.45f;
                        return new Pose(p, Quaternion.LookRotation(look) * Quaternion.Euler(10f, 0f, arm.Side * -18f));
                    };
                }
                yield return _me.Wait(0.6f);
                foreach (var wp in new[] { new Vector3(0.3f, 0f, -14.0f), new Vector3(0.5f, 0f, -14.6f), new Vector3(0.6f, 0f, -15.5f) })
                {
                    float jerk = 0f;
                    for (float t = 0f; t < 20f && nam.IsDragged && !nam.IsSafe; t += Time.deltaTime)
                    {
                        Vector3 d = wp - _me.Head; d.y = 0f;
                        if (d.magnitude < 0.2f) break;
                        _me.LookAt(nam.ChestPoint, 0f, -8f);
                        Vector3 l = Quaternion.Inverse(Quaternion.Euler(0f, _me.HeadYaw, 0f)) * d.normalized;
                        jerk += Time.deltaTime;
                        float pull = jerk % 1.9f < 1.45f ? 1f : 0.15f; // heaves, breathes, heaves
                        _me.Stick = new Vector2(l.x, l.z) * pull;
                        yield return null;
                    }
                }
                _me.Stick = Vector2.zero;
                Note($"Nam safe={nam.IsSafe} held={nam.IsDragged} dragged {nam.DragDistance:F1} m");
                yield return _me.Grip(L, false);
                yield return _me.Grip(R, false);
            }
            _me.Relax(L); _me.Relax(R);
            if (nam.IsSafe) yield return CareForNam(nam);
            _me.Ceiling = 3f;
            _me.Height = 1.6f;
            yield return _me.Wait(0.7f);
        }

        /// <summary>Does he breathe? A hand by his mouth, then the far shoulder drawn across: onto his side.</summary>
        private IEnumerator CareForNam(VictimBody nam)
        {
            _me.LookAt(nam.HeadPoint, 0f, 0f);
            yield return _me.Wait(0.9f);
            Quaternion down() => Quaternion.LookRotation(Flat(nam.ChestPoint - _me.Head)) * Quaternion.Euler(40f, 0f, -15f);
            for (int go = 0; go < 3 && !nam.BreathingChecked && !Over; go++)
            {
                _me.Reach(R, () => new Pose(nam.HeadPoint + Vector3.up * 0.14f, down()));
                yield return _me.Arrive(R, 0.06f);
                yield return _me.Wait(2.6f);
            }
            Note("Nam breathes=" + nam.BreathingChecked);
            for (int go = 0; go < 4 && !nam.OnHisSide && !Over; go++)
            {
                Vector3 from = nam.RollPoint(true), side = nam.transform.right;
                float pull = 0f;
                _me.Reach(R, () => new Pose(from - side * pull + Vector3.up * (pull * 0.35f), down()));
                yield return _me.Arrive(R, 0.05f);
                yield return _me.Grip(R, true);
                for (float t = 0f; t < 1.3f; t += Time.deltaTime) { pull = 0.38f * Mathf.SmoothStep(0f, 1f, t / 1.3f); yield return null; }
                yield return _me.Wait(0.4f);
                yield return _me.Grip(R, false);
            }
            Note("Nam on his side=" + nam.OnHisSide);
            _me.Relax(R);
            yield return _me.Wait(1f);
        }

        private static Vector3 W(float x, float z) => new Vector3(-x, 0f, -13.2f - z); // stairwell A

        private IEnumerator DownTheStairs()
        {
            foreach (var p in StairsDown(W, false))
            {
                if (Over) yield break;
                yield return Flight(p);
            }
            _me.Stick = Vector2.zero;
            Note($"down at {Xr.Origin.transform.position.y:F1}");
        }

        /// <summary>One flight or turn of the stairs: looks down at the steps, does not stop in between.</summary>
        private IEnumerator Flight(Vector3 to)
        {
            for (float t = 0f; t < 14f; t += Time.deltaTime)
            {
                Vector3 d = to - _me.Head; d.y = 0f;
                if (d.magnitude < 0.27f) break;
                float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                _me.Yaw = want + 5f * Mathf.Sin(Time.time * 1.1f);
                _me.Pitch = 24f + 5f * Mathf.Sin(Time.time * 0.7f);
                float rel = Mathf.DeltaAngle(_me.HeadYaw, want) * Mathf.Deg2Rad;
                _me.Stick = new Vector2(Mathf.Sin(rel), Mathf.Cos(rel)) * (Mathf.Abs(rel) > 1.2f ? 0.45f : 0.95f);
                yield return null;
            }
        }

        private IEnumerator Report()
        {
            var exit = GameObject.Find("[BUILDING_V2]").transform.Find("StairwellA/ExitDoor_Ground").GetComponent<PushBarDoor>();
            yield return PushBarWith(exit, R);
            yield return _me.Walk(W(2.4f, 0.7f), 0.35f);
            yield return _me.Walk(new Vector3(-6f, 0f, -18f), 0.5f);
            yield return _me.Walk(new Vector3(-7f, 0f, -22.5f), 0.35f);
            var ap = AssemblyPoint.Instance;
            _me.LookAt(new Vector3(-2f, -5f, -14f));
            yield return _me.Wait(1f);
            Note($"assembly arrived={ap.Arrived} expected={ap.Expected}");
            var c = ap.Commander;
            for (int asked = 0; asked < 3; asked++)
            {
                _me.LookAt(c.transform.position + Vector3.up * 1.6f);
                for (float t = 0f; t < 20f && !c.Waiting && c.Question != 4; t += Time.deltaTime) { _me.LookAt(c.transform.position + Vector3.up * 1.6f); yield return null; }
                if (c.Question == 4) break;
                yield return _me.Wait(1.4f); // reads the replies
                int q = c.Question;
                Transform b = c.Buttons[c.TrueReply].transform, other = c.Buttons[(c.TrueReply + 1) % 3].transform;
                _me.LookAt(b.position, 0f, 0f);
                // the finger wanders over another reply first
                float gap = 0.09f;
                Transform aim = asked == 0 ? other : b;
                _me.Reach(R, () => _me.TipAt(R, aim.position - aim.forward * gap, Quaternion.LookRotation(aim.forward) * Quaternion.Euler(6f, 0f, -12f)));
                yield return _me.Wait(0.8f);
                aim = b;
                for (int go = 0; go < 5 && c.Waiting && c.Question == q; go++)
                {
                    gap = 0.08f;
                    yield return _me.Wait(0.5f);
                    gap = -0.02f - go * 0.01f;
                    yield return _me.Wait(0.5f);
                }
                Note($"commander question {q} answered={!c.Waiting}: {c.Said}");
                _me.Relax(R);
            }
            Note($"reported answered={ap.Answered} right={ap.AnswerCorrect}");
        }

        // ------------------------------------------------------------------ result room

        private IEnumerator ResultRoom()
        {
            for (float t = 0f; t < 25f && SceneManager.GetActiveScene().name != SceneNames.AAR; t += Time.unscaledDeltaTime) yield return null;
            if (SceneManager.GetActiveScene().name != SceneNames.AAR) { Note("no result room"); yield break; }
            if (_me != null) Object.Destroy(_me.gameObject);
            yield return WaitForScene(SceneNames.AAR);
            _me = HumanBody.Begin(Xr);
            yield return _me.Wait(0.8f);
            _me.Measure();
            foreach (var b in Object.FindObjectsByType<UIButtonPoke>(FindObjectsSortMode.None)) Debug.Log($"[Exam] button {b.name} at {b.transform.position:F2}");
            var any = Object.FindFirstObjectByType<UIButtonPoke>();
            if (any == null) yield break;
            Vector3 board = any.GetComponentInParent<Canvas>().transform.position;
            yield return _me.Look(board, 1.4f);
            yield return Click("BƯỚC 3", 8f);
            yield return Click("BƯỚC 1", 5f);
            yield return Click("XEM KẾT QUẢ", 7f);
            _me.LookAt(board, -10f, -4f);
            yield return _me.Wait(1.8f);
            _me.LookAt(board, 12f, 2f);
            yield return _me.Wait(2f);
            _me.LookAt(board);
            yield return _me.Wait(3f);
        }

        /// <summary>Ray on the button, trigger.</summary>
        private IEnumerator Click(string label, float off)
        {
            var b = Object.FindObjectsByType<UIButtonPoke>(FindObjectsSortMode.None).FirstOrDefault(x => x.name.Contains(label));
            if (b == null) { Note("no button " + label); yield break; }
            Vector3 at = b.transform.position;
            _me.LookAt(at, Random.Range(-6f, 6f), -4f);
            yield return _me.PointAt(R, () => at, off);
            R.TriggerWanted = 1f;
            yield return _me.Wait(0.25f);
            R.TriggerWanted = 0f;
            yield return _me.Wait(0.35f);
            Note("clicked " + label);
            _me.Relax(R);
            yield return _me.Wait(0.4f);
        }
    }
}
