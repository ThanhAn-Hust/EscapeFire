using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using EscapeFire.Core;
using EscapeFire.Hazards;
using EscapeFire.Interactions;
using EscapeFire.Lesson;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>V1.4 / V6 — the lesson stations (0: controllers, 1–5: PCCC), each practised with the VR hands and answered with a fingertip.</summary>
    public class V1LessonTests : XRSceneTest
    {
        private LessonController _lesson;

        private IEnumerator LoadLesson()
        {
            ProgressionStore.KeyPrefix = "EF_test_progress_";
            ProgressionStore.ResetAll();
            GameSession.Reset();
            GameSession.Begin(TrainingMode.Guided, "XRTEST");
            yield return SceneManager.LoadSceneAsync(SceneNames.LESSON, LoadSceneMode.Single);
            yield return null;
            Xr = XRInputDriver.Create();
            _lesson = Object.FindFirstObjectByType<LessonController>();
            Assert.IsNotNull(_lesson, "Run EscapeFire > V1 > Build Lesson Room");
            SceneReady();
            yield return null;
        }

        [TearDown]
        public void ResetProgressKeys()
        {
            ProgressionStore.ResetAll();
            ProgressionStore.KeyPrefix = "EF_progress_";
        }

        // hooks for the lesson video (V6LessonVideo): what is being done, and a look at the board
        protected virtual void Note(string caption) { }
        protected virtual IEnumerator ReadBoard(LessonStation s) { yield break; }
        protected virtual void SceneReady() { }

        private LessonStation St(int i) => _lesson.Stations[i];

        private IEnumerator Answer(LessonStation s, char letter)
        {
            var btn = s.transform.Find("Answer_" + letter);
            Vector3 face = btn.GetComponent<Collider>().ClosestPoint(btn.position + Vector3.up);
            yield return Poke(Hand.Right, face, Vector3.down, 0.015f);
            yield return Xr.Wait(0.2f);
        }

        private IEnumerator Visit(Vector3 tableCentre, float eyeY = 1.6f)
        {
            Vector3 eye = new Vector3(tableCentre.x, eyeY, tableCentre.z - 0.75f);
            yield return StandAt(eye, tableCentre + Vector3.up * 0.9f);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator AllStations_ThroughVRInputOnly()
        {
            yield return LoadLesson();
            Shot("00_lesson_room");

            // ---- Station 0: the controllers — grip the block, poke the button, crouch, walk onto the circle; answer A
            var s0 = St(0);
            Transform t0 = s0.transform.Find("Table"), block = s0.transform.Find("GrabBlock"), tryBtn = s0.transform.Find("TryButton");
            Note("Trạm 0 — Làm quen tay cầm: đọc bảng, làm từng bước");
            yield return StandAt(new Vector3(t0.position.x + 0.75f, 1.6f, t0.position.z), t0.position + Vector3.up * 0.9f);
            Shot("00b_controls_station");
            yield return ReadBoard(s0);
            Note("Bước 1/4 — Bóp nút HÔNG để nắm khối hộp vàng, nhấc lên");
            yield return GripAt(Hand.Right, block.position, 0.5f);
            yield return Xr.MoveHand(Hand.Right, block.position + Vector3.up * 0.3f, Quaternion.identity, 0.5f);
            yield return Xr.Wait(0.2f);
            yield return Release(Hand.Right);
            Note("Bước 2/4 — Nút xanh vừa hiện ra: chạm đầu ngón trỏ để ấn");
            yield return ReadBoard(s0);
            yield return Poke(Hand.Right, tryBtn.GetComponent<Collider>().ClosestPoint(tryBtn.position + Vector3.up), Vector3.down, 0.015f);
            yield return Xr.Wait(0.2f);
            Note("Bước 3/4 — Khom người xuống thấp");
            yield return ReadBoard(s0);
            Vector3 here = new Vector3(t0.position.x + 0.75f, 0.85f, t0.position.z);
            yield return StandAt(here, here + Vector3.left); // crouch down low
            yield return Xr.Wait(1.3f);
            var circle = s0.transform.Find("WalkCircle").position;
            Note("Bước 4/4 — Đi tới vòng tròn vừa hiện trên sàn");
            yield return HeadTo(new Vector3(here.x, 1.6f, here.z), new Vector3(circle.x, 0f, circle.z)); // up again
            yield return Glide(new Vector3(circle.x, 1.6f, circle.z), new Vector3(circle.x + 1f, 1.2f, circle.z)); // walking over (the thumbstick walk is V0RigTests)
            yield return Xr.Wait(0.3f);
            Assert.IsTrue(s0.PracticeDone, "controllers practised: grip, poke, crouch, walk");
            yield return StandAt(new Vector3(t0.position.x + 0.75f, 1.6f, t0.position.z), t0.position + Vector3.up * 0.9f);
            Note("Xong thực hành — câu hỏi và nút trả lời mới hiện ra");
            yield return ReadBoard(s0);
            var a0 = s0.transform.Find("Answer_A");
            yield return Poke(Hand.Right, a0.GetComponent<Collider>().ClosestPoint(a0.position + Vector3.up), Vector3.down, 0.015f);
            yield return Xr.Wait(0.3f);
            Assert.IsTrue(s0.IsComplete, "station 0 complete");

            // ---- Station 1: put the lid on the burning tray, then answer B (oxygen)
            var s1 = St(1);
            Transform lid = s1.transform.Find("Lid"), tray = s1.transform.Find("Tray");
            Note("Trạm 1 — Tam giác lửa: đậy nắp lên khay đang cháy để cắt ôxy");
            yield return Visit(new Vector3(tray.position.x + 0.15f, 0f, tray.position.z));
            Shot("01_tray_fire");
            yield return ReadBoard(s1);
            yield return GripAt(Hand.Right, lid.position, 0.5f);
            yield return Xr.MoveHand(Hand.Right, tray.position + Vector3.up * 0.15f, Quaternion.identity, 0.5f);
            yield return Xr.MoveHand(Hand.Right, tray.position + Vector3.up * 0.04f, Quaternion.identity, 0.3f);
            yield return Xr.Wait(0.3f);
            Shot("02_lid_on_tray");
            yield return Release(Hand.Right);
            yield return Xr.Wait(0.2f);
            Assert.IsTrue(s1.PracticeDone, "lid smothered the tray fire");
            Note("Câu hỏi trạm 1 — thử chọn sai trước");
            yield return ReadBoard(s1);
            yield return Answer(s1, 'A');
            Assert.IsFalse(s1.QuizDone, "wrong answer does not pass");
            Note("Trả lời sai thì được giải thích và chọn lại");
            yield return ReadBoard(s1);
            yield return Answer(s1, 'B');
            Assert.IsTrue(s1.IsComplete, "station 1 complete");
            yield return ReadBoard(s1);

            // ---- Station 2: put the CO2 extinguisher on the electrical-fire stand, answer B
            var s2 = St(2);
            Transform co2Mini = s2.transform.Find("Mini_CO2"), water = s2.transform.Find("Mini_WaterFoam"), socket = s2.transform.Find("Socket");
            Note("Trạm 2 — Chọn bình cho đám cháy điện: thử đặt bình NƯỚC");
            yield return Visit(new Vector3(s2.transform.Find("Table").position.x, 0f, socket.position.z));
            yield return ReadBoard(s2);
            yield return GripAt(Hand.Right, water.GetComponent<Collider>().bounds.center, 0.5f);
            yield return Xr.MoveHand(Hand.Right, socket.position, Quaternion.identity, 0.6f);
            yield return Release(Hand.Right);
            yield return Xr.Wait(0.4f);
            Shot("03_water_on_electrical_stand");
            Assert.IsFalse(s2.PracticeDone, "water is wrong for a live electrical fire");
            Note("Nước dẫn điện: không được. Đổi sang bình CO2");
            yield return ReadBoard(s2);
            yield return GripAt(Hand.Right, water.GetComponent<Collider>().bounds.center, 0.4f);
            yield return Xr.MoveHand(Hand.Right, socket.position + new Vector3(-0.5f, 0.1f, 0f), Quaternion.identity, 0.5f);
            yield return Release(Hand.Right);
            yield return GripAt(Hand.Right, co2Mini.GetComponent<Collider>().bounds.center, 0.5f);
            yield return Xr.MoveHand(Hand.Right, socket.position, Quaternion.identity, 0.6f);
            yield return Release(Hand.Right);
            yield return Xr.Wait(0.4f);
            Shot("04_co2_on_electrical_stand");
            Assert.IsTrue(s2.PracticeDone, "CO2 is the right agent");
            Note("Đúng bình CO2 — trả lời câu hỏi");
            yield return ReadBoard(s2);
            yield return Answer(s2, 'B');
            Assert.IsTrue(s2.IsComplete);

            // ---- Station 3: PASS on the training fire
            var s3 = St(3);
            var ext = s3.GetComponentInChildren<FireExtinguisher>();
            var fire = s3.transform.Find("TrainingFire").GetComponent<FireHazard>();
            Transform handle = ext.transform.Find("CarryHandle"), pin = ext.transform.Find("SafetyPin"), horn = ext.transform.Find("Horn");
            Note("Trạm 3 — Dùng bình chữa cháy: nắm quai xách, nhấc bình");
            yield return StandAt(new Vector3(handle.position.x - 0.1f, 1.4f, handle.position.z - 0.55f), handle.position);
            yield return Xr.MoveHand(Hand.Right, handle.position, handle.rotation, 0.5f);
            Xr.Grip(Hand.Right, true);
            yield return Xr.Wait(0.2f);
            yield return Xr.MoveHand(Hand.Right, handle.position + Vector3.up * 0.07f, handle.rotation, 0.4f);
            Vector3 basePt = fire.BasePoint;
            Vector3 eye = new Vector3(basePt.x, 1.25f, basePt.z + 2.0f);
            Quaternion toFire = Quaternion.LookRotation(Flat(basePt - eye));
            yield return HeadTo(eye, basePt);
            yield return Xr.MoveHand(Hand.Right, eye + toFire * (HumanPace ? new Vector3(0.17f, -0.34f, 0.42f) : new Vector3(0.12f, -0.5f, 0.3f)), toFire, 0.6f);
            yield return Xr.Wait(0.4f);
            Note("Tay trái rút chốt an toàn");
            if (HumanPace) yield return HeadTo(eye, pin.position);
            Vector3 ring = pin.position + ext.transform.right * 0.035f;
            yield return GripAt(Hand.Left, ring, 0.4f);
            for (float d = 0f; d <= 0.09f; d += 0.01f) { Xr.SetHand(Hand.Left, ring + ext.transform.right * d, Xr.HandRotation(Hand.Left)); yield return Xr.Wait(0.03f); }
            yield return Release(Hand.Left);
            Assert.IsTrue(ext.IsPinPulled, "pin pulled");
            Note("Cầm loa phun, hướng vào GỐC lửa, bóp cò, quét qua lại");
            yield return GripAt(Hand.Left, horn.position - horn.forward * 0.05f, 0.4f);
            if (HumanPace) yield return HeadTo(eye, basePt + Vector3.up * 0.3f);
            Vector3 hornHand = eye + toFire * new Vector3(-0.15f, -0.35f, 0.4f);
            Quaternion aim = Quaternion.LookRotation(basePt - hornHand);
            yield return Xr.MoveHand(Hand.Left, hornHand, aim, 0.4f);
            Xr.Trigger(Hand.Right, 1f);
            bool shot = false;
            for (float t = 0f; t < 10f && !fire.IsExtinguished; t += Time.deltaTime)
            {
                Xr.SetHand(Hand.Left, hornHand, Quaternion.AngleAxis(Mathf.Sin(t * Mathf.PI) * 18f, Vector3.up) * aim);
                if (!shot && t > 1f) { Shot("05_pass_training_fire"); shot = true; }
                yield return null;
            }
            Xr.Trigger(Hand.Right, 0f);
            yield return Release(Hand.Left);
            yield return Xr.Wait(0.3f);
            Assert.IsTrue(s3.PracticeDone, "training fire out with PASS");
            yield return Xr.MoveHand(Hand.Right, eye + Vector3.down * 0.8f, toFire, 0.3f);
            yield return Release(Hand.Right); // put the extinguisher down
            Note("Lửa tắt — trả lời câu hỏi trạm 3");
            yield return Visit(s3.transform.Find("Table").position);
            yield return ReadBoard(s3);
            yield return Answer(s3, 'B');
            Assert.IsTrue(s3.IsComplete);

            // ---- Station 4: press the call point, answer B
            var s4 = St(4);
            var cp = s4.transform.Find("CallPoint");
            Note("Trạm 4 — Ấn nút báo cháy bằng đầu ngón trỏ");
            yield return StandAt(new Vector3(cp.position.x, 1.6f, cp.position.z - 0.6f), cp.position);
            Vector3 cpFace = cp.GetComponent<Collider>().ClosestPoint(cp.position + Vector3.back);
            yield return Poke(Hand.Right, cpFace, Vector3.forward, 0.015f);
            Shot("06_call_point");
            Assert.IsTrue(s4.PracticeDone, "call point pressed");
            yield return Visit(s4.transform.Find("Table").position);
            Note("Trả lời câu hỏi trạm 4");
            yield return ReadBoard(s4);
            yield return Answer(s4, 'B');
            Assert.IsTrue(s4.IsComplete);

            // ---- Station 5: through the smoke corridor keeping the head under 1.2 m, answer B
            var s5 = St(5);
            Note("Trạm 5 — Khom thấp dưới lớp khói, đi hết hành lang");
            Vector3 start = new Vector3(-4.5f, 1.0f, -0.4f);
            yield return StandAt(start, start + Vector3.back);
            yield return ReadBoard(s5);
            Shot("07_smoke_corridor_crouched");
            yield return Glide(new Vector3(-4.3f, 1.0f, -4.1f), new Vector3(-4.1f, 1.0f, -5.6f));
            yield return Xr.Wait(0.2f);
            Assert.IsTrue(s5.PracticeDone, "walked through the smoke staying low");
            Transform t5 = s5.transform.Find("Table");
            yield return StandAt(new Vector3(t5.position.x - 0.75f, 1.6f, t5.position.z), t5.position + Vector3.up * 0.9f);
            Note("Trả lời câu hỏi cuối");
            yield return ReadBoard(s5);
            var btnB = s5.transform.Find("Answer_B");
            yield return Poke(Hand.Right, btnB.GetComponent<Collider>().ClosestPoint(btnB.position + Vector3.up), Vector3.down, 0.015f);
            yield return Xr.Wait(0.3f);
            Assert.IsTrue(s5.IsComplete);
            yield return ReadBoard(s5);

            yield return Xr.Wait(0.3f);
            Assert.IsTrue(_lesson.AllDone && ProgressionStore.LessonDone, "lesson finished and recorded");
            Note("Hoàn thành bài giảng — nút sang phòng Lab mở ra");
            yield return StandAt(new Vector3(0f, 1.6f, -3.2f), new Vector3(0f, 1.5f, -5f));
            Shot("08_lesson_complete");
        }

        [UnityTest]
        public IEnumerator SmokeCorridor_StandingUp_DoesNotCount()
        {
            yield return LoadLesson();
            _lesson.RevealStepByStep = false; // straight to the last station
            yield return Xr.Wait(0.1f);
            var s5 = St(5);
            for (float z = -0.4f; z >= -4.6f; z -= 0.02f)
            {
                Xr.LookAt(new Vector3(-4.5f, 1.65f, z), new Vector3(-4.5f, 1.65f, z - 1f));
                yield return null;
            }
            yield return Xr.Wait(0.2f);
            Shot("standing_in_smoke_corridor");
            Assert.IsFalse(s5.PracticeDone, "walking upright through the smoke does not pass");
        }

        [UnityTest]
        public IEnumerator OnlyTheCurrentStep_IsShown()
        {
            yield return LoadLesson();
            yield return Xr.Wait(0.2f);
            var s0 = St(0);
            Assert.IsFalse(s0.transform.Find("Answer_A").gameObject.activeSelf, "no answer buttons before the practice");
            Assert.IsFalse(s0.transform.Find("TryButton").gameObject.activeSelf, "the button comes with its own task");
            for (int i = 1; i < _lesson.Stations.Length; i++) Assert.IsFalse(St(i).gameObject.activeSelf, "station " + i + " still hidden");
        }

        /// <summary>Headset session 16/12: the two side-wall panels stood edge-on in the room, with the text on the wall.</summary>
        [UnityTest]
        public IEnumerator Boards_LieFlatBehindTheirText()
        {
            yield return LoadLesson();
            foreach (var s in _lesson.Stations)
            {
                Transform panel = s.transform.Find("BoardPanel"), text = s.transform.Find("BoardText");
                Vector3 d = panel.InverseTransformPoint(text.position); // panel is a unit cube in its own space
                Assert.Less(Mathf.Abs(panel.localScale.z), 0.05f, s.name + ": thin along its normal");
                Assert.Less(Vector3.Angle(panel.forward, text.forward), 1f, s.name + ": facing the same way as its text");
                Assert.Less(Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)), 0.1f, s.name + ": text centred on the panel");
            }
        }

        /// <summary>Hands must stay with the controllers while walking: a lagging hand shows a second, ghost hand.</summary>
        [UnityTest]
        public IEnumerator Hands_KeepUp_WhileWalking()
        {
            yield return LoadLesson();
            yield return StandAt(new Vector3(-2f, 1.6f, 0f), new Vector3(2f, 1.5f, 0f), 0.6f);
            float worst = 0f;
            var walk = Glide(new Vector3(2f, 1.6f, 0f), new Vector3(6f, 1.5f, 0f));
            while (walk.MoveNext())
            {
                foreach (var h in Object.FindObjectsByType<EscapeFire.Player.PhysicsHand>(FindObjectsSortMode.None))
                {
                    worst = Mathf.Max(worst, h.Separation);
                    Assert.IsFalse(h.IsGhostVisible, "no ghost hand in free air");
                }
                yield return walk.Current;
            }
            Debug.Log($"[Hands] worst separation while walking {worst * 100f:F1} cm");
            Assert.Less(worst, 0.05f, "hands keep up with the controllers");
        }

        /// <summary>Headset session 16/12: buttons must answer to the finger the learner sees, at any natural wrist angle.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator VisibleFingertip_PressesTableButton([Values(0f, 30f, 60f)] float pitch, [Values(Hand.Left, Hand.Right)] Hand hand)
        {
            yield return LoadLesson();
            var btn = GameObject.Find("BackToMenuButton").transform; // any table button: this one is always there
            var poke = btn.GetComponent<PokeAction>();
            poke.OnPressed.SetPersistentListenerState(0, UnityEngine.Events.UnityEventCallState.Off);
            yield return StandAt(btn.position + new Vector3(0f, 0.7f, 0.5f), btn.position);
            Vector3 top = btn.GetComponent<Collider>().ClosestPoint(btn.position + Vector3.up);
            Quaternion rot = Quaternion.Euler(pitch, 180f, 0f);
            Xr.SetHand(hand, top + new Vector3(0f, 0.25f, 0.1f), rot);
            yield return Xr.Wait(0.6f);
            Vector3 off = PokeTip(hand).position - Xr.HandPosition(hand);
            yield return Xr.MoveHand(hand, top + Vector3.up * 0.06f - off, rot, 0.3f);
            Assert.AreEqual(0, poke.Presses, "not touching yet");
            yield return Xr.MoveHand(hand, top + Vector3.down * 0.015f - off, rot, 0.25f);
            yield return Xr.Wait(0.3f);
            Assert.AreEqual(1, poke.Presses, "visible fingertip on the button presses it once");
        }
    }
}
