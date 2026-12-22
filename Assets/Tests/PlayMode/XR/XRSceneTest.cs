using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using EscapeFire.Analytics;
using EscapeFire.Core;
using EscapeFire.Scenario;
using Object = UnityEngine.Object;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// Base for VR interaction tests: loads a scene, takes over the rig with <see cref="XRInputDriver"/>, and can
    /// save screenshots from the rig camera (what the learner sees) to Logs/Demo/&lt;date&gt;_xr/.
    /// Tests built on this must act only through the driver (poses, grip, trigger) — never call game code.
    /// </summary>
    public abstract class XRSceneTest
    {
        protected XRInputDriver Xr;

        /// <summary>Recordings: the head walks and turns at a human pace instead of jumping to the next spot.</summary>
        protected virtual bool HumanPace => false;
        private static string _shotDir;

        [TearDown]
        public void TearDownXr()
        {
            Xr?.Dispose();
            Xr = null;
            Time.timeScale = 1f;
            Application.targetFrameRate = -1;
        }

        protected IEnumerator LoadLab(TrainingMode mode = TrainingMode.Guided, bool stayInLab = true)
        {
            // Run at a Quest-like frame rate: in batchmode the editor renders hundreds of frames per second, and a slow
            // (crouched) thumbstick step per frame then falls under CharacterController.minMoveDistance (1 mm).
            Application.targetFrameRate = 72;
            GameSession.Reset();
            GameSession.Begin(mode, "XRTEST");
            ProgressionStore.KeyPrefix = "EF_test_progress_";
            EscapeFire.Analytics.SkillStore.Clear(); // every test starts as a new learner (VL skill model)
            SessionResult.Reset();
            LmsSync.OutboxFolder = "lms_outbox_tests";
            ProgressionStore.KeyPrefix = "EF_test_progress_";
            TelemetryLogger.FolderOverride = "TelemetryReports_tests";
            yield return SceneManager.LoadSceneAsync(SceneNames.LAB, LoadSceneMode.Single);
            yield return null;
            if (stayInLab)
            {
                var reporter = Object.FindFirstObjectByType<SessionOutcomeReporter>();
                if (reporter != null) typeof(SessionOutcomeReporter).GetField("loadAARScene", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(reporter, false);
            }
            var edge = Object.FindFirstObjectByType<EdgeDirectorClient>();
            if (edge != null) typeof(EdgeDirectorClient).GetField("reconnectDelaySeconds", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(edge, 999f);
            Xr = XRInputDriver.Create();
            yield return null;
        }

        /// <summary>Stands the learner at <paramref name="eye"/> looking at <paramref name="target"/>, hands relaxed.</summary>
        protected IEnumerator StandAt(Vector3 eye, Vector3 target, float settle = 0.2f)
        {
            Quaternion look = Quaternion.LookRotation(Flat(target - eye));
            Vector3 left = eye + look * new Vector3(-0.22f, -0.22f, 0.40f), right = eye + look * new Vector3(0.22f, -0.22f, 0.40f);
            if (HumanPace)
            {
                yield return Glide(eye, target);
                yield return Xr.MoveHand(Hand.Left, left, look, 0.25f);
                yield return Xr.MoveHand(Hand.Right, right, look, 0.25f);
                Xr.Relax(Hand.Left);
                Xr.Relax(Hand.Right);
            }
            else
            {
                Xr.LookAt(eye, target);
                Xr.SetHand(Hand.Left, left, look);
                Xr.SetHand(Hand.Right, right, look);
            }
            yield return Xr.Wait(settle);
        }

        /// <summary>Head to a new spot in one go; at a human pace while recording, hands (and what they hold) coming along.</summary>
        protected IEnumerator HeadTo(Vector3 eye, Vector3 target)
        {
            if (HumanPace) yield return Glide(eye, target);
            else Xr.LookAt(eye, target);
        }

        /// <summary>Walks and turns the head to <paramref name="eye"/> / <paramref name="target"/>, the hands moving with the body.</summary>
        protected IEnumerator Glide(Vector3 eye, Vector3 target, float speed = 1.1f, float turn = 80f)
        {
            Vector3 from = Xr.HeadPosition;
            Quaternion fromRot = Xr.HeadRotation, toRot = Quaternion.LookRotation(target - eye);
            Quaternion body = Quaternion.LookRotation(Flat(fromRot * Vector3.forward)), toBody = Quaternion.LookRotation(Flat(target - eye));
            Vector3[] pos = { Quaternion.Inverse(body) * (Xr.HandPosition(Hand.Left) - from), Quaternion.Inverse(body) * (Xr.HandPosition(Hand.Right) - from) };
            Quaternion[] rot = { Quaternion.Inverse(body) * Xr.HandRotation(Hand.Left), Quaternion.Inverse(body) * Xr.HandRotation(Hand.Right) };
            float seconds = Mathf.Max(Vector3.Distance(from, eye) / speed, Quaternion.Angle(fromRot, toRot) / turn, 0.1f);
            for (float t = 0f; ; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                Vector3 p = Vector3.Lerp(from, eye, k);
                Quaternion b = Quaternion.Slerp(body, toBody, k);
                Xr.SetHead(p, LevelSlerp(fromRot, toRot, k));
                Xr.SetHand(Hand.Left, p + b * pos[0], b * rot[0]);
                Xr.SetHand(Hand.Right, p + b * pos[1], b * rot[1]);
                if (t >= seconds) yield break;
                yield return null;
            }
        }

        /// <summary>Between two looks without tilting the head sideways (a plain slerp rolls the picture).</summary>
        protected static Quaternion LevelSlerp(Quaternion a, Quaternion b, float k) =>
            Quaternion.LookRotation(Quaternion.Slerp(a, b, k) * Vector3.forward, Vector3.up);

        /// <summary>The index fingertip the learner sees — what a person aims with (not XRI's hidden poke point).</summary>
        protected Transform PokeTip(Hand hand)
        {
            foreach (var h in Object.FindObjectsByType<EscapeFire.Player.ControllerHand>(FindObjectsSortMode.None))
                if (h.name.StartsWith(hand == Hand.Left ? "Left" : "Right") && h.IndexTip != null) return h.IndexTip;
            string side = hand == Hand.Left ? "Left" : "Right";
            foreach (var p in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRPokeInteractor>(FindObjectsSortMode.None))
                for (var t = p.transform; t != null; t = t.parent)
                    if (t.name.StartsWith(side)) return p.GetAttachTransform(null);
            return null;
        }

        /// <summary>
        /// Presses a surface with the index fingertip: approach 6 cm in front, push <paramref name="depth"/> past the
        /// surface along <paramref name="intoSurface"/>, hold, pull back — like pressing a real button.
        /// </summary>
        protected IEnumerator Poke(Hand hand, Vector3 surfacePoint, Vector3 intoSurface, float depth, float hold = 0.3f)
        {
            // a table button is pressed with the controller tilted about 45 degrees, not with the wrist pointing straight down
            Vector3 flat = surfacePoint - Xr.HeadPosition; flat.y = 0f;
            Vector3 aim = intoSurface.y < -0.9f && flat.sqrMagnitude > 1e-4f ? (flat.normalized + Vector3.down).normalized : intoSurface;
            Quaternion rot = Quaternion.LookRotation(aim, Vector3.up);
            if (HumanPace) yield return Xr.MoveHand(hand, surfacePoint - intoSurface * 0.18f, rot, 0.5f);
            else Xr.SetHand(hand, surfacePoint - intoSurface * 0.25f, rot);
            yield return Xr.Wait(0.4f); // the physical hand catches up
            var tip = PokeTip(hand);
            Vector3 tipOffset = tip != null ? tip.position - Xr.HandPosition(hand) : Vector3.zero;
            Vector3 start = surfacePoint - intoSurface * 0.06f - tipOffset;
            yield return Xr.MoveHand(hand, start, rot, 0.3f);
            yield return Xr.MoveHand(hand, surfacePoint + intoSurface * depth - tipOffset, rot, 0.25f);
            yield return Xr.Wait(hold);
            yield return Xr.MoveHand(hand, start, rot, 0.2f);
            Xr.Relax(hand);
        }

        /// <summary>Moves a gripping hand along an arc around a hinge (opening a door, pulling a lever).</summary>
        protected IEnumerator ArcMove(Hand hand, Vector3 pivot, Vector3 axis, float degrees, float seconds)
        {
            Vector3 start = Xr.HandPosition(hand);
            Quaternion rot = Xr.HandRotation(hand);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Quaternion q = Quaternion.AngleAxis(degrees * Mathf.SmoothStep(0f, 1f, t / seconds), axis);
                Xr.SetHand(hand, pivot + q * (start - pivot), q * rot);
                yield return null;
            }
            Quaternion end = Quaternion.AngleAxis(degrees, axis);
            Xr.SetHand(hand, pivot + end * (start - pivot), end * rot);
            yield return Xr.Wait(0.1f);
        }

        protected IEnumerator GripAt(Hand hand, Vector3 point, float seconds = 0.4f)
        {
            yield return Xr.MoveHand(hand, point, Xr.HandRotation(hand), seconds);
            Xr.Grip(hand, true);
            yield return Xr.Wait(0.15f);
        }

        protected IEnumerator Release(Hand hand)
        {
            Xr.Grip(hand, false);
            yield return Xr.Wait(0.15f);
        }

        protected static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized; }

        /// <summary>Saves what the learner sees right now (rig camera) as a PNG.</summary>
        /// <summary>Raised at every step screenshot (the gameplay video uses it for its captions).</summary>
        public static System.Action<string> ShotTaken;

        protected void Shot(string name)
        {
            ShotTaken?.Invoke(name);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || Xr == null) return;
            if (_shotDir == null)
            {
                _shotDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Demo", DateTime.Now.ToString("yyyyMMdd_HHmm") + "_xr");
                Directory.CreateDirectory(_shotDir);
            }
            var cam = Xr.Camera;
            var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
            var prevTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prevTarget;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_shotDir, GetType().Name + "_" + name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
        }
    }
}
