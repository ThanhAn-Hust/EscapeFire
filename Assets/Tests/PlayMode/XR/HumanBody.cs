using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using EscapeFire.Player;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace EscapeFire.Tests.PlayMode.XR
{
    /// <summary>
    /// A person wearing the headset, for recordings: every frame the head and both controllers are pulled towards
    /// where they want to be by springs, so they start late, overshoot a little, tremble and never stop dead. The
    /// controllers turn in the wrists (position and rotation are separate springs), and everything the game shows — hand, held
    /// thing, ray — follows the controller because only the device poses are written (<see cref="XRInputDriver"/>).
    /// </summary>
    [DefaultExecutionOrder(-30000)]
    public sealed class HumanBody : MonoBehaviour
    {
        public sealed class Arm
        {
            public Hand Hand;
            public Func<Pose> Target;          // world pose wanted now; null = hanging at rest
            public bool Reaches;               // the body leans after it
            public Vector2 AimError;           // degrees the aim is off (yaw, pitch)
            public float Tremble = 1f;
            public float Grip, GripWanted, Trigger, TriggerWanted;
            public Vector3 Pos, Vel;           // tracking space
            public Quaternion Rot = Quaternion.identity;
            public Vector3 Omega;              // rad/s, tracking space
            public Vector3 TipLocal;           // index fingertip in the controller's frame
            public Quaternion RayLocal = Quaternion.identity; // ray direction in the controller's frame
            public Vector3 RayFrom;
            public NearFarInteractor Ray;
            public float Seed;
            public float Side => Hand == Hand.Left ? -1f : 1f;
        }

        public XRInputDriver Xr;
        public readonly Arm Left = new Arm { Hand = Hand.Left, Seed = 3.1f }, Right = new Arm { Hand = Hand.Right, Seed = 17.7f };
        public Arm Of(Hand h) => h == Hand.Left ? Left : Right;

        public float Yaw, Pitch = 6f, Height = 1.6f;       // where the person wants to look (world yaw)
        public Vector3 Spot;                                // feet in the play area (tracking x/z)
        public Vector2 Stick;                               // wanted left thumbstick
        public Vector2 RightStick;
        public float Ceiling = 3f;                          // keeps the head below this (smoke)
        public Func<Vector3> Eyes;                          // something being worked on: the eyes stay with it
        public Func<float> Pace;                             // slows the walk down (0..1), e.g. for someone led by the hand

        private float _yaw, _yawVel, _pitch, _pitchVel, _height, _heightVel, _bodyYaw, _bodyVel, _step;
        private Vector3 _lean, _leanVel;
        private Vector2 _stick;
        private bool _started;

        public Vector3 Head { get { if (Xr != null && Xr.Origin != null) _lastHead = Xr.HeadPosition; return _lastHead; } }
        private Vector3 _lastHead;
        public Vector3 Feet => new Vector3(Head.x, Xr.Origin.transform.position.y, Head.z);
        public Quaternion Body => Quaternion.Euler(0f, _bodyYaw, 0f);
        public float HeadYaw => _yaw;

        public static HumanBody Begin(XRInputDriver xr)
        {
            var b = new GameObject("_HumanBody").AddComponent<HumanBody>();
            b.Xr = xr;
            var cam = xr.Camera.transform;
            Vector3 f = cam.forward; f.y = 0f;
            b.Yaw = b._yaw = b._bodyYaw = f.sqrMagnitude < 0.01f ? xr.Origin.transform.eulerAngles.y : Quaternion.LookRotation(f).eulerAngles.y;
            b._pitch = b.Pitch;
            b._height = b.Height;
            b._started = true;
            foreach (var a in new[] { b.Left, b.Right })
            {
                Pose p = b.Rest(a);
                a.Pos = xr.TrackingSpace.InverseTransformPoint(p.position);
                a.Rot = Quaternion.Inverse(xr.TrackingSpace.rotation) * p.rotation;
            }
            return b;
        }

        /// <summary>Where the drawn fingertip and the ray are in each controller (once, with the hands open and still).</summary>
        public void Measure()
        {
            foreach (var h in Object.FindObjectsByType<ControllerHand>(FindObjectsSortMode.None))
            {
                var a = h.name.StartsWith("Left") ? Left : Right;
                Quaternion inv = Quaternion.Inverse(h.transform.rotation);
                a.Ray = h.GetComponentInChildren<NearFarInteractor>(true);
                if (a.Ray != null && a.Ray.curveOrigin != null)
                {
                    a.RayLocal = Quaternion.FromToRotation(Vector3.forward, inv * a.Ray.curveOrigin.forward);
                    a.RayFrom = inv * (a.Ray.curveOrigin.position - h.transform.position);
                }
                // the drawn hand is a body that trails the controller: measured from where it should be
                var body = h.PhysicsHand != null && h.PhysicsHand.Body != null ? h.PhysicsHand.Body.transform : h.transform;
                a.TipLocal = h.IndexTip != null ? inv * (h.IndexTip.position - body.position) + inv * (h.PhysicsHand.RawTargetPosition - h.transform.position) : Vector3.forward * 0.1f;
                Debug.Log($"[Human] {a.Hand} tip {a.TipLocal:F3} ray {a.RayLocal.eulerAngles:F1} from {a.RayFrom:F3}");
            }
        }

        private static float N(float t, float seed) => Mathf.PerlinNoise(t, seed) * 2f - 1f;

        /// <summary>Arms hanging with bent elbows, controllers pointing ahead; they swing with the steps and fidget.</summary>
        public Pose Rest(Arm a)
        {
            float t = Time.time;
            float walk = Mathf.Clamp01(_stick.magnitude);
            float swing = Mathf.Sin(_step * Mathf.PI + (a.Side > 0f ? 0f : Mathf.PI));
            Vector3 local = new Vector3(a.Side * (0.2f + 0.03f * N(t * 0.13f, a.Seed)), -0.4f + 0.04f * N(t * 0.11f, a.Seed + 5f) + 0.012f * Mathf.Abs(swing) * walk,
                0.33f + 0.04f * N(t * 0.17f, a.Seed + 9f) + 0.035f * swing * walk);
            Quaternion q = Body * Quaternion.Euler(-2f + 13f * N(t * 0.16f, a.Seed + 20f) + 4f * swing * walk, a.Side * -5f + 11f * N(t * 0.14f, a.Seed + 30f), a.Side * -12f + 16f * N(t * 0.1f, a.Seed + 40f));
            return new Pose(Head + Body * local, q);
        }

        private void Update()
        {
            if (!_started || Xr == null || Xr.Origin == null) return;
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (dt <= 0f) return;
            float t = Time.time;

            if (Eyes != null) LookAt(Eyes());
            // ---- head: turns late and eases in, never perfectly still
            _yaw = Mathf.SmoothDampAngle(_yaw, Yaw, ref _yawVel, 0.2f, 190f, dt);
            _pitch = Mathf.SmoothDampAngle(_pitch, Pitch, ref _pitchVel, 0.22f, 110f, dt);
            _height = Mathf.SmoothDamp(_height, Mathf.Min(Height, Ceiling), ref _heightVel, 0.28f, 1.1f, dt);
            // shoulders follow the head once it has turned some way, later than it
            _bodyYaw = Mathf.SmoothDampAngle(_bodyYaw, _yaw, ref _bodyVel, 0.3f, 170f, dt);
            _stick = Vector2.MoveTowards(_stick, Stick, 5f * dt);
            Xr.Thumbstick(Hand.Left, _stick);
            Xr.Thumbstick(Hand.Right, RightStick);
            _step += dt * 1.8f * Mathf.Clamp01(_stick.magnitude);

            Vector3 leanTo = Vector3.zero;
            foreach (var a in new[] { Left, Right })
            {
                if (!a.Reaches || a.Target == null) continue;
                Vector3 shoulder = Head - _lean + Body * new Vector3(a.Side * 0.18f, -0.25f, 0f);
                Vector3 d = a.Target().position - shoulder;
                float arm = Mathf.Sqrt(Mathf.Max(0.04f, 0.55f * 0.55f - d.y * d.y));
                d.y = 0f;
                if (d.magnitude > arm) leanTo += d.normalized * Mathf.Min(0.32f, d.magnitude - arm);
            }
            _lean = Vector3.SmoothDamp(_lean, leanTo, ref _leanVel, 0.3f, 1f, dt);

            float floor = Xr.TrackingSpace.position.y - Xr.Origin.transform.position.y;
            Vector3 head = new Vector3(Spot.x, _height - floor, Spot.z) + Xr.TrackingSpace.InverseTransformDirection(_lean)
                + new Vector3(0.012f * N(t * 0.5f, 1f), 0.005f * N(t * 0.7f, 2f), 0.012f * N(t * 0.45f, 3f));
            Xr.SetHeadTracking(head, _yaw + 0.9f * N(t * 0.6f, 60f), _pitch + 0.8f * N(t * 0.7f, 70f));

            StepArm(Left, dt, t);
            StepArm(Right, dt, t);
        }

        private void StepArm(Arm a, float dt, float t)
        {
            Pose want = a.Target != null ? a.Target() : Rest(a);
            Quaternion spaceInv = Quaternion.Inverse(Xr.TrackingSpace.rotation);
            Vector3 p = Xr.TrackingSpace.InverseTransformPoint(want.position);
            Quaternion r = spaceInv * want.rotation * Quaternion.Euler(a.AimError.y, a.AimError.x, 0f);
            // the hand itself is never quiet: slow sway + fine tremor
            p += a.Tremble * new Vector3(0.004f * N(t * 0.9f, a.Seed + 50f), 0.004f * N(t * 1.1f, a.Seed + 51f), 0.003f * N(t * 0.8f, a.Seed + 52f));
            r *= Quaternion.Euler(a.Tremble * (0.9f * N(t * 1.2f, a.Seed + 53f) + 0.2f * N(t * 8f, a.Seed + 54f)), a.Tremble * (0.9f * N(t * 1.0f, a.Seed + 55f) + 0.2f * N(t * 7f, a.Seed + 56f)), a.Tremble * 1.5f * N(t * 0.7f, a.Seed + 57f));

            const int sub = 2;
            float h = dt / sub;
            for (int i = 0; i < sub; i++)
            {
                const float w = 9.5f, z = 0.78f;
                a.Vel += (w * w * (p - a.Pos) - 2f * z * w * a.Vel) * h;
                a.Vel = Vector3.ClampMagnitude(a.Vel, 2.0f);
                a.Pos += a.Vel * h;

                Quaternion e = r * Quaternion.Inverse(a.Rot);
                if (e.w < 0f) e = new Quaternion(-e.x, -e.y, -e.z, -e.w);
                e.ToAngleAxis(out float deg, out Vector3 axis);
                if (float.IsNaN(axis.x) || float.IsInfinity(axis.x)) { deg = 0f; axis = Vector3.up; }
                const float wr = 11f, zr = 0.6f; // the wrist overshoots a little
                a.Omega += (wr * wr * deg * Mathf.Deg2Rad * axis - 2f * zr * wr * a.Omega) * h;
                a.Omega = Vector3.ClampMagnitude(a.Omega, 7f);
                if (a.Omega.sqrMagnitude > 1e-8f) a.Rot = Quaternion.AngleAxis(a.Omega.magnitude * h * Mathf.Rad2Deg, a.Omega.normalized) * a.Rot;
                a.Rot.Normalize();
            }
            Xr.SetHandTracking(a.Hand, a.Pos, Xr.TrackingSpace.rotation * a.Rot);

            a.Grip = Mathf.MoveTowards(a.Grip, a.GripWanted, 8f * dt);
            a.Trigger = Mathf.MoveTowards(a.Trigger, a.TriggerWanted, 6f * dt);
            Xr.GripValue(a.Hand, a.Grip);
            Xr.Trigger(a.Hand, a.Trigger);
        }

        // ------------------------------------------------------------------ small things a person does

        public IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }

        public void LookAt(Vector3 p, float yawOff = 0f, float pitchOff = 0f)
        {
            Vector3 d = p - Head;
            Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOff;
            Pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg + pitchOff, -40f, 62f);
        }

        /// <summary>Looks near the thing first, then at it.</summary>
        public IEnumerator Look(Vector3 p, float settle = 0.35f)
        {
            LookAt(p, Random.Range(-9f, 9f), Random.Range(-4f, 6f));
            yield return Wait(0.35f);
            LookAt(p, Random.Range(-2.5f, 2.5f), Random.Range(-2f, 2f));
            float t = 0f;
            while (t < 2f && Mathf.Abs(Mathf.DeltaAngle(_yaw, Yaw)) > 4f) { t += Time.deltaTime; yield return null; }
            yield return Wait(settle);
        }

        /// <summary>Steps inside the play area (real feet), e.g. half a step closer.</summary>
        public void StepBy(Vector3 world) { Vector3 l = Xr.TrackingSpace.InverseTransformDirection(world); Spot += new Vector3(l.x, 0f, l.z); }

        /// <summary>
        /// Walks with the thumbstick: pushes it roughly the right way, corrects the direction a few times a second,
        /// eases off near the end, side-steps when something is in the way.
        /// </summary>
        public IEnumerator Walk(Vector3 to, float stop = 0.3f, Func<Vector3> eyesOn = null, float push = 1f, float timeout = 22f)
        {
            float next = 0f, err = 0f, stuck = 0f, side = 0f;
            Vector3 last = Head;
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                Vector3 d = to - Head; d.y = 0f;
                if (d.magnitude < stop) break;
                float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                if (t >= next)
                {
                    next = t + Random.Range(0.25f, 0.5f);
                    err = Random.Range(-7f, 7f) * Mathf.Clamp01(d.magnitude / 1.5f);
                    if ((Head - last).magnitude < 0.05f && t > 0.8f && (Pace == null || Pace() > 0.5f)) { stuck += 1f; if (stuck >= 2f) side = side == 0f ? (Random.value < 0.5f ? -70f : 70f) : -side; }
                    else { stuck = 0f; side = 0f; }
                    last = Head;
                    if (eyesOn != null) LookAt(eyesOn());
                    else { Yaw = want + err * 0.7f; Pitch = Mathf.Lerp(Pitch, 9f + Random.Range(-4f, 5f), 0.5f); }
                }
                float rel = Mathf.DeltaAngle(_yaw, want + err + side);
                float speed = push * (eyesOn == null && Mathf.Abs(rel) > 70f ? 0.25f : 1f) * Mathf.Clamp(d.magnitude / 0.5f, 0.45f, 1f);
                Stick = new Vector2(Mathf.Sin(rel * Mathf.Deg2Rad), Mathf.Cos(rel * Mathf.Deg2Rad)) * speed * (Pace != null ? Pace() : 1f);
                yield return null;
            }
            Vector3 left = to - Head; left.y = 0f;
            if (left.magnitude > stop + 0.15f) Debug.Log($"[Human] did not reach {to}: head {Head}");
            Stick = Vector2.zero;
            yield return Wait(0.25f);
        }

        /// <summary>The controller held in front of the body with its ray through a point.</summary>
        public Func<Pose> Aim(Arm a, Func<Vector3> at, Vector3 hold, float roll = 0f) => () =>
        {
            Vector3 p = Head + Body * new Vector3(hold.x * a.Side, hold.y, hold.z);
            Quaternion look = Quaternion.LookRotation(at() - p);
            look = Quaternion.LookRotation(at() - (p + look * a.RayFrom));
            return new Pose(p, look * Quaternion.Euler(0f, 0f, roll - a.Side * 8f) * Quaternion.Inverse(a.RayLocal));
        };

        /// <summary>Brings the ray onto something the way people do: past it, back, nearly, on it.</summary>
        public IEnumerator PointAt(Arm a, Func<Vector3> at, float off = 8f)
        {
            float s = Random.value < 0.5f ? -1f : 1f;
            a.AimError = new Vector2(s * off, Random.Range(-0.6f, 0.6f) * off);
            a.Target = Aim(a, at, new Vector3(0.17f, -0.27f, 0.42f));
            a.Reaches = false;
            yield return Wait(0.55f);
            a.AimError = new Vector2(-s * off * 0.35f, Random.Range(-0.2f, 0.2f) * off);
            yield return Wait(0.3f);
            a.AimError = new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(-0.6f, 0.6f));
            a.Tremble = 0.5f;
            yield return Wait(0.4f);
        }

        /// <summary>The hand goes to a place in the world (controller pose).</summary>
        public void Reach(Arm a, Func<Pose> pose) { a.Target = pose; a.Reaches = true; a.AimError = Vector2.zero; a.Tremble = 0.5f; }

        /// <summary>Waits until the hand is where it wants to be.</summary>
        public IEnumerator Arrive(Arm a, float within = 0.015f, float timeout = 1.6f)
        {
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                yield return null;
                if (a.Target == null || t < 0.15f) continue;
                if (Vector3.Distance(Xr.TrackingSpace.TransformPoint(a.Pos), a.Target().position) < within) break;
            }
        }

        public void Relax(Arm a) { a.Target = null; a.Reaches = false; a.AimError = Vector2.zero; a.Tremble = 1f; }

        public Pose HandPose(Arm a) => new Pose(Xr.TrackingSpace.TransformPoint(a.Pos), Xr.TrackingSpace.rotation * a.Rot);

        public IEnumerator Grip(Arm a, bool on) { a.GripWanted = on ? 1f : 0f; yield return Wait(on ? 0.22f : 0.18f); }

        /// <summary>Controller pose that puts the index fingertip on a point.</summary>
        public Pose TipAt(Arm a, Vector3 point, Quaternion rot) => new Pose(point - rot * a.TipLocal, rot);

        /// <summary>A pose carried along with the body (head-relative position, body-relative rotation).</summary>
        public Func<Pose> Carry(Vector3 local, Vector3 euler) => () => new Pose(Head + Body * local, Body * Quaternion.Euler(euler));
    }
}
