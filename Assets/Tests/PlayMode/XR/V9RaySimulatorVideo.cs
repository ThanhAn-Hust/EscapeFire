using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using EscapeFire.Core;
using EscapeFire.Interactions;
using EscapeFire.Lesson;
using Object = UnityEngine.Object;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// The lesson room played through Unity's XR Interaction Simulator, with nothing but its own keys and mouse:
    /// WASD / Q / E + mouse to move and look, ] to take the right hand, mouse to aim its ray, G to grip what the ray
    /// points at, J / L to turn it, I / K to push or pull it. Records Logs/Video/&lt;time&gt;_ray/gameplay.mp4:
    /// bash Tools/run_playmode.sh "EscapeFire.Tests.PlayMode.XR.V9RaySimulatorVideo" rayvideo
    /// </summary>
    [Category("Demo")]
    public class V9RaySimulatorVideo
    {
        private const float MouseDegrees = 0.2f; // simulator: degrees per mouse count

        private Keyboard _kb;
        private Mouse _mouse;
        private readonly HashSet<Key> _down = new HashSet<Key>();
        private Vector2 _move;
        private bool _mouseLook;
        private XRInteractionSimulator _sim;
        private XROrigin _origin;
        private NearFarInteractor _right;
        private RayGrab _ray;
        private XRVideoRecorder _rec;
        private InputSettings.BackgroundBehavior _bg;
        private InputSettings.EditorInputBehaviorInPlayMode _ed;

        private Transform Head => _origin.Camera.transform;
        private Transform Aim => _right.curveOrigin;

        // ------------------------------------------------------------------ keyboard and mouse

        private IEnumerator Frame()
        {
            var keys = new Key[_down.Count];
            _down.CopyTo(keys);
            InputSystem.QueueStateEvent(_kb, new KeyboardState(keys));
            InputSystem.QueueStateEvent(_mouse, new MouseState { delta = _move }.WithButton(MouseButton.Right, _mouseLook));
            _move = Vector2.zero;
            yield return null;
        }

        private IEnumerator Wait(float s) { for (float t = 0f; t < s; t += Time.deltaTime) yield return Frame(); }

        private IEnumerator Tap(Key k)
        {
            _down.Add(k); yield return Wait(0.08f);
            _down.Remove(k); yield return Wait(0.08f);
        }

        private void Hold(Key k, bool on) { if (on) _down.Add(k); else _down.Remove(k); }

        private void MouseTurn(float yawErr, float pitchErr, float speed)
        {
            float max = speed * Time.deltaTime, k = Mathf.Min(1f, 5f * Time.deltaTime);
            _mouseLook = true;
            _move = new Vector2(Mathf.Clamp(yawErr * k, -max, max), -Mathf.Clamp(pitchErr * k, -max, max)) / MouseDegrees;
        }

        private static (float yaw, float pitch) Error(Transform t, Vector3 from, Vector3 target)
        {
            Vector3 want = Quaternion.LookRotation(target - from).eulerAngles, now = Quaternion.LookRotation(t.forward).eulerAngles;
            return (Mathf.DeltaAngle(now.y, want.y), Mathf.DeltaAngle(now.x, want.x));
        }

        /// <summary>Whole body (head and both hands) or only the right hand, as the simulator's ] and Tab keys choose.</summary>
        private IEnumerator Control(bool hand)
        {
            for (int i = 0; i < 6; i++)
            {
                bool only = _sim.manipulatingRightController && !_sim.manipulatingLeftController && !_sim.manipulatingFPS;
                if (hand ? only : _sim.manipulatingFPS) yield break;
                yield return Tap(!hand ? Key.Tab : _sim.manipulatingLeftController && !_sim.manipulatingFPS ? Key.LeftBracket : Key.RightBracket);
            }
            Assert.Fail("the simulator did not switch to " + (hand ? "the right hand" : "the body") + ": " + _sim.targetedDeviceInput);
        }

        private IEnumerator Look(Vector3 target, float speed = 70f)
        {
            yield return Control(false);
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                var (y, p) = Error(Head, Head.position, target);
                if (Mathf.Abs(y) < 0.7f && Mathf.Abs(p) < 0.7f) break;
                MouseTurn(y, p, speed);
                yield return Frame();
            }
            _mouseLook = false;
            yield return Frame();
        }

        private IEnumerator Walk(Vector3 spot, Vector3 lookAt)
        {
            yield return PointAt(() => Aim.position + Quaternion.Euler(12f, Head.eulerAngles.y - 6f, 0f) * Vector3.forward * 3f, 90f);
            yield return Control(false);
            for (float t = 0f; t < 15f; t += Time.deltaTime)
            {
                Vector3 d = spot - Head.position; d.y = 0f;
                var (y, p) = Error(Head, Head.position, lookAt);
                if (d.magnitude < 0.06f) break;
                Vector3 l = Quaternion.Inverse(Quaternion.Euler(0f, Head.eulerAngles.y, 0f)) * d;
                Hold(Key.D, l.x > 0.04f); Hold(Key.A, l.x < -0.04f);
                Hold(Key.W, l.z > 0.04f); Hold(Key.S, l.z < -0.04f);
                MouseTurn(y, p, 60f);
                yield return Frame();
            }
            foreach (var k in new[] { Key.W, Key.A, Key.S, Key.D }) Hold(k, false);
            yield return Look(lookAt);
        }

        private IEnumerator Height(float y)
        {
            yield return Control(false);
            for (float t = 0f; t < 6f && Mathf.Abs(Head.position.y - y) > 0.03f; t += Time.deltaTime)
            {
                Hold(Key.E, Head.position.y < y); Hold(Key.Q, Head.position.y > y);
                yield return Frame();
            }
            Hold(Key.E, false); Hold(Key.Q, false);
            yield return Frame();
        }

        // ------------------------------------------------------------------ the ray

        private IEnumerator PointAt(Func<Vector3> target, float speed = 40f, float seconds = 5f)
        {
            yield return Control(true);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                var (y, p) = Error(Aim, Aim.position, target());
                if (Mathf.Abs(y) < 0.4f && Mathf.Abs(p) < 0.4f) break;
                MouseTurn(y, p, speed);
                yield return Frame();
            }
            _mouseLook = false;
            yield return Wait(0.5f);
        }

        private IEnumerator Take(Transform thing)
        {
            yield return PointAt(() => Centre(thing));
            yield return Wait(0.5f);
            Physics.Raycast(Aim.position, Aim.forward, out var seen, 10f);
            Debug.Log($"[Ray] take {thing.name}: error {Error(Aim, Aim.position, Centre(thing))} hand {Aim.position} aim {Aim.forward} thing {Centre(thing)} hit {(seen.collider != null ? seen.collider.name : "-")} hover {_right.hasHover} on {_sim.targetedDeviceInput}");
            Hold(Key.G, true);
            yield return Wait(0.5f);
            Assert.IsNotNull(_ray.Held, "nothing taken with the ray, aiming at " + thing.name);
            Assert.IsTrue(_ray.Held.transform == thing, "took " + _ray.Held.name + " instead of " + thing.name);
        }

        private IEnumerator Drop() { Hold(Key.G, false); yield return Wait(0.6f); }

        /// <summary>Grip on a button the ray points at.</summary>
        private IEnumerator Press(Transform button)
        {
            yield return PointAt(() => Centre(button));
            yield return Wait(0.3f);
            Hold(Key.G, true); yield return Wait(0.3f);
            Hold(Key.G, false); yield return Wait(0.5f);
        }

        private static Vector3 Centre(Transform t) => t.GetComponent<Collider>().bounds.center;

        /// <summary>Turns the held thing once around at the end of the ray with the thumbstick (L key).</summary>
        private IEnumerator TurnAround(Transform thing, Key key = Key.L, float degrees = 360f)
        {
            float turned = 0f;
            Quaternion was = thing.rotation;
            Vector3 at = thing.position;
            for (float t = 0f; t < 10f && turned < degrees - 2f; t += Time.deltaTime)
            {
                Hold(key, Time.frameCount % 2 == 0); // half the stick: 90 degrees a second, easy to watch
                yield return Frame();
                turned += Quaternion.Angle(was, thing.rotation);
                was = thing.rotation;
            }
            Hold(key, false);
            yield return Wait(0.4f);
            Debug.Log($"[Ray] {thing.name} turned {turned:0} deg, moved {Vector3.Distance(at, thing.position) * 100f:0.0} cm, hand {Vector3.Distance(Aim.position, thing.position):0.00} m away");
            Assert.Greater(turned, degrees - 10f, thing.name + " turned at the end of the ray");
            Assert.Greater(Vector3.Distance(Aim.position, thing.position), 0.35f, thing.name + " stayed away from the hand");
        }

        /// <summary>Rolls the wrist (Z + mouse): the thing at the end of the ray rolls with it.</summary>
        private IEnumerator Roll(float degrees)
        {
            Hold(Key.Z, true);
            _mouseLook = true;
            foreach (float way in new[] { 1f, -2f, 1f })
                for (float left = Mathf.Abs(way) * degrees; left > 0f;)
                {
                    float d = Mathf.Min(left, 70f * Time.deltaTime);
                    left -= d;
                    _move = new Vector2(-Mathf.Sign(way) * d / MouseDegrees, 0f);
                    yield return Frame();
                }
            _mouseLook = false;
            Hold(Key.Z, false);
            yield return Wait(0.3f);
        }

        /// <summary>Carries the held thing to a place with the ray: the mouse aims, I / K push it out or pull it in.</summary>
        private IEnumerator Carry(Transform thing, Func<Vector3> grabbed, Vector3 to, float tolerance = 0.025f)
        {
            float settled = 0f, press = 0f, rest = 0f;
            Key key = Key.I;
            for (float t = 0f; t < 15f && settled < 0.35f; t += Time.deltaTime)
            {
                Vector3 at = grabbed(), from = Aim.position;
                settled = Vector3.Distance(to, at) < tolerance ? settled + Time.deltaTime : 0f;
                Vector3 a = Quaternion.LookRotation(at - from).eulerAngles, b = Quaternion.LookRotation(to - from).eulerAngles;
                // the thing trails the ray a little: steer gently and wait until it has come to rest
                float max = 32f * Time.deltaTime, k = 2f * Time.deltaTime;
                _mouseLook = true;
                _move = new Vector2(Mathf.Clamp(Mathf.DeltaAngle(a.y, b.y) * k, -max, max), -Mathf.Clamp(Mathf.DeltaAngle(a.x, b.x) * k, -max, max)) / MouseDegrees;
                float range = Vector3.Distance(to, from) - Vector3.Distance(at, from);
                if (press > 0f) { press -= Time.deltaTime; if (press <= 0f) rest = 0.3f; }
                else if (rest > 0f) rest -= Time.deltaTime;
                else if (Mathf.Abs(range) > tolerance * 0.7f) { key = range > 0f ? Key.I : Key.K; press = Mathf.Clamp(Mathf.Abs(range) * 0.5f, 0.005f, 0.6f); }
                Hold(key, press > 0f);
                yield return Frame();
            }
            Hold(Key.I, false); Hold(Key.K, false);
            _mouseLook = false;
            yield return Wait(0.2f);
            Debug.Log($"[Ray] {thing.name} carried to {Vector3.Distance(Aim.position, grabbed()):0.00} m, {Vector3.Distance(grabbed(), to) * 100f:0.0} cm off");
        }

        /// <summary>A spot in front of the eyes where a thing held by the ray is easy to look at.</summary>
        private Vector3 InView(float distance = 1.1f) =>
            Head.position + Quaternion.Euler(0f, Head.eulerAngles.y, 0f) * new Vector3(-0.05f, -0.2f, distance);

        /// <summary>Simulator start: both hands sit close together in front of the face. Lower them and move them apart.</summary>
        private IEnumerator SpreadHands()
        {
            yield return Control(true);
            Hold(Key.D, true); yield return Wait(0.14f);
            Hold(Key.D, false); Hold(Key.Q, true); yield return Wait(0.16f);
            Hold(Key.Q, false); Hold(Key.W, true); yield return Wait(0.12f);
            Hold(Key.W, false);
            yield return Tap(Key.LeftBracket); // both hands
            if (!_sim.manipulatingLeftController) yield return Tap(Key.LeftBracket);
            if (_sim.manipulatingRightController) yield return Tap(Key.RightBracket);
            Assert.IsTrue(_sim.manipulatingLeftController && !_sim.manipulatingRightController, "left hand only: " + _sim.targetedDeviceInput);
            Hold(Key.A, true); yield return Wait(0.14f);
            Hold(Key.A, false); Hold(Key.Q, true); yield return Wait(0.16f);
            Hold(Key.Q, false); Hold(Key.W, true); yield return Wait(0.12f);
            Hold(Key.W, false);
            yield return Control(false);
        }

        private void Say(string s) => _rec.Caption(s);

        // ------------------------------------------------------------------

        [UnityTest, Timeout(1200000)]
        public IEnumerator PlayLesson_WithTheRay()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Recording needs a GPU.");
            _bg = InputSystem.settings.backgroundBehavior;
            _ed = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _kb = InputSystem.AddDevice<Keyboard>("EF Sim Keyboard");
            _mouse = InputSystem.AddDevice<Mouse>("EF Sim Mouse");
            Application.targetFrameRate = 72;
            ProgressionStore.KeyPrefix = "EF_test_progress_";
            ProgressionStore.ResetAll();
            GameSession.Reset();
            GameSession.Begin(TrainingMode.Guided, "XRTEST");
            yield return SceneManager.LoadSceneAsync(SceneNames.LESSON, LoadSceneMode.Single);
            yield return null;
            // the package does not start its simulator during tests: bring in the same prefab a normal Play uses
            if (XRInteractionSimulator.instance == null)
                Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.4.1/XR Interaction Simulator/XR Interaction Simulator.prefab"));
            _sim = XRInteractionSimulator.instance;
            Assert.IsNotNull(_sim, "the XR Interaction Simulator is not in the scene");
            _sim.gameObject.SetActive(true);
            _origin = Object.FindFirstObjectByType<XROrigin>();
            yield return Wait(1.5f);
            foreach (var h in Object.FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
                for (var t = h.transform; t != null; t = t.parent)
                    if (t.name.StartsWith("Right")) { _right = h; break; }
            Assert.IsNotNull(_right, "right hand tracked");
            _ray = _right.GetComponent<RayGrab>();
            Assert.IsTrue(RayGrab.SimulatorPlaying && _ray != null, "ray work is on with the simulator");

            yield return SpreadHands();

            var lesson = Object.FindFirstObjectByType<LessonController>();
            _rec = XRVideoRecorder.Begin(Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Video", DateTime.Now.ToString("yyyyMMdd_HHmm") + "_ray"));
            _rec.FieldOfView = 70f;
            _rec.Title("<b>EscapeFire</b> · Phòng bài giảng · XR Interaction Simulator");
            try
            {
                yield return Station0(lesson.Stations[0]);
                yield return Station1(lesson.Stations[1]);
                yield return Station2(lesson.Stations[2]);
                yield return Wait(2.5f);
            }
            finally
            {
                Debug.Log($"[Video] {_rec.VideoPath} frames={_rec.Frames}");
                StopRecording();
            }
        }

        private IEnumerator Station0(LessonStation s)
        {
            Transform table = s.transform.Find("Table"), block = s.transform.Find("GrabBlock"), button = s.transform.Find("TryButton");
            Say("Trạm 0 — Làm quen: đi tới bàn");
            yield return Height(1.6f);
            Vector3 stand = new Vector3(table.position.x + 1.35f, 0f, table.position.z);
            yield return Walk(stand, new Vector3(table.position.x, 1.1f, table.position.z));
            Say("Chĩa tia từ tay phải vào khối hộp vàng: tia đổi sang vàng");
            yield return PointAt(() => Centre(block));
            yield return Wait(0.8f);
            Say("Bóp nút hông: bắt khối hộp bằng tia");
            yield return Take(block);
            Vector3 was = block.position;
            Say("Tia giữ khối hộp: nhấc lên, kéo lại gần");
            yield return Carry(block, () => block.position, InView(), 0.05f);
            Say("Gạt cần analog: khối hộp xoay ở đầu tia");
            yield return TurnAround(block);
            yield return TurnAround(block, Key.J);
            Say("Nghiêng cổ tay: khối hộp nghiêng theo");
            yield return Roll(50f);
            Say("Đặt khối hộp xuống bàn");
            yield return Carry(block, () => block.position, was + Vector3.up * 0.15f, 0.04f);
            yield return Carry(block, () => block.position, was + Vector3.up * 0.02f, 0.04f);
            yield return Drop();
            Say("Chĩa tia vào nút xanh và bấm");
            yield return Press(button);
            Assert.Greater(button.GetComponent<PokeAction>().Presses, 0, "button pressed with the ray");
            Say("Khom người xuống thấp");
            yield return Height(0.85f);
            yield return Wait(1.3f);
            yield return Height(1.6f);
            Vector3 circle = s.transform.Find("WalkCircle").position;
            Say("Đi tới vòng tròn xanh trên sàn");
            yield return Walk(circle, circle + (circle - stand).normalized * 2f + Vector3.up);
            yield return Wait(0.3f);
            Assert.IsTrue(s.PracticeDone, "station 0 practised");
            yield return Walk(stand, new Vector3(table.position.x, 1.1f, table.position.z));
            Say("Trả lời câu hỏi bằng tia");
            yield return Press(s.transform.Find("Answer_A"));
            Assert.IsTrue(s.IsComplete, "station 0 complete");
        }

        private IEnumerator Station1(LessonStation s)
        {
            Transform lid = s.transform.Find("Lid"), tray = s.transform.Find("Tray");
            Say("Trạm 1 — Tam giác lửa: khay đang cháy");
            yield return Walk(new Vector3(tray.position.x + 0.15f, 0f, tray.position.z - 1.25f), tray.position + Vector3.up * 0.15f);
            Say("Chĩa tia vào nắp kim loại, bóp để bắt lấy");
            yield return Take(lid);
            yield return Carry(lid, () => lid.position, InView(), 0.05f);
            Say("Xoay nắp để xem");
            yield return TurnAround(lid);
            Say("Đưa nắp lên trên khay rồi hạ xuống: lửa mất ôxy và tắt");
            yield return Carry(lid, () => lid.position, tray.position + Vector3.up * 0.25f, 0.035f);
            yield return Carry(lid, () => lid.position, tray.position + Vector3.up * 0.06f, 0.02f);
            yield return Drop();
            Assert.IsTrue(s.PracticeDone, "lid smothered the fire");
            Say("Trả lời câu hỏi bằng tia");
            yield return Wait(0.6f);
            yield return Press(s.transform.Find("Answer_B"));
            Assert.IsTrue(s.IsComplete, "station 1 complete");
        }

        private IEnumerator Station2(LessonStation s)
        {
            Transform co2 = s.transform.Find("Mini_CO2"), water = s.transform.Find("Mini_WaterFoam"), socket = s.transform.Find("Socket");
            Transform table = s.transform.Find("Table");
            Say("Trạm 2 — Chọn bình cho đám cháy điện");
            yield return Walk(new Vector3(table.position.x, 0f, socket.position.z - 1.2f), new Vector3(table.position.x, 1.0f, socket.position.z));
            Say("Bắt bình NƯỚC bằng tia, xoay để xem nhãn");
            yield return Take(water);
            Vector3 home = water.position;
            yield return Carry(water, () => Centre(water), InView(), 0.05f);
            yield return TurnAround(water);
            Say("Nước dẫn điện, không dùng được: đặt lại");
            yield return Carry(water, () => water.position, home + Vector3.up * 0.15f, 0.04f);
            yield return Carry(water, () => water.position, home + Vector3.up * 0.02f, 0.03f);
            yield return Drop();
            Say("Bắt bình CO2 bằng tia, xoay để xem nhãn");
            yield return Take(co2);
            yield return Carry(co2, () => Centre(co2), InView(), 0.05f);
            yield return TurnAround(co2);
            Say("Đặt bình CO2 lên bệ \"tủ điện đang cháy\"");
            yield return Carry(co2, () => Centre(co2), socket.position + Vector3.up * 0.2f, 0.05f);
            yield return Carry(co2, () => Centre(co2), socket.position);
            yield return Drop();
            yield return Wait(0.5f);
            Assert.IsTrue(s.PracticeDone, "CO2 on the stand");
            Say("Trả lời câu hỏi bằng tia");
            yield return Press(s.transform.Find("Answer_B"));
            Assert.IsTrue(s.IsComplete, "station 2 complete");
            Say("Đúng: ngắt điện trước, rồi dùng CO2");
        }

        private void StopRecording() { if (_rec != null) _rec.Stop(); _rec = null; }

        [TearDown]
        public void Clean()
        {
            StopRecording(); // a failed step leaves a video to look at
            if (_kb != null && _kb.added) InputSystem.RemoveDevice(_kb);
            if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
            InputSystem.settings.backgroundBehavior = _bg;
            InputSystem.settings.editorInputBehaviorInPlayMode = _ed;
            ProgressionStore.ResetAll();
            ProgressionStore.KeyPrefix = "EF_progress_";
        }
    }
}
