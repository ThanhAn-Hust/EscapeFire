using Unity.XR.CoreUtils;
using UnityEngine;
using EscapeFire.Core;
using EscapeFire.Interactions;

namespace EscapeFire.NPC
{
    /// <summary>
    /// The rescue goes on after the learner has dragged Nam into the stairwell: two rescuers come up the stairs with a
    /// stretcher, lift him onto it, turn, and carry him down the stairs and out to the ambulance, where they stay with
    /// him. They wait a little for the learner to turn him onto his side, and then take him in any case.
    /// Both bearers walk along one path (polyline); the stretcher hangs between their hands.
    /// </summary>
    public class StretcherTeam : MonoBehaviour
    {
        [SerializeField] private VictimBody victim;
        [SerializeField] private Transform front;         // carries the foot end, goes first
        [SerializeField] private Transform back;
        [SerializeField] private Transform stretcher;     // origin at the middle, on the floor side; +z = towards the front bearer
        [SerializeField] private Vector3[] up = new Vector3[0];     // from the storey below to the landing
        [SerializeField] private Vector3[] down = new Vector3[0];   // from the landing to the ambulance
        [SerializeField] private PushBarDoor exitDoor;
        [SerializeField] private float startAfter = 2f;
        [Tooltip("Standing on the landing, they give the learner this long to finish the recovery position.")]
        [SerializeField] private float patience = 14f;
        [SerializeField] private float climbSpeed = 1.3f, carrySpeed = 0.95f;

        private enum State { Waiting, Climbing, Kneeling, Lifting, Rising, Turning, Carrying, Arrived }
        private State _state = State.Waiting;
        private float _t, _s, _safeAt = -1f, _standing, _height, _wait;
        private Transform _head;
        private Vector3 _from;
        private Quaternion _fromRot, _turnFrom;
        private NpcBodyPose _poseF, _poseB;
        private ProceduralWalk _walkF, _walkB;

        private const float Half = 0.95f;        // a bearer stands this far from the middle of the stretcher, between its handles
        private const float CarryHeight = 0.62f;

        public bool OnTheWay => _state != State.Waiting;
        public bool Carrying => _state >= State.Carrying;
        public bool Arrived => _state == State.Arrived;

        public void Configure(VictimBody v, Transform f, Transform b, Transform s, Vector3[] upPath, Vector3[] downPath, PushBarDoor exit)
        {
            victim = v; front = f; back = b; stretcher = s; up = upPath; down = downPath; exitDoor = exit;
        }

        private void Awake()
        {
            foreach (var t in new[] { front, back })
            {
                var w = t.GetComponent<ProceduralWalk>(); if (w == null) w = t.gameObject.AddComponent<ProceduralWalk>();
                var p = t.GetComponent<NpcBodyPose>(); if (p == null) p = t.gameObject.AddComponent<NpcBodyPose>();
                w.LeftHold = new ArmHold(-6f, -10f, -14f); // both hands on the handles
                w.RightHold = new ArmHold(-6f, 10f, -14f);
                if (t == front) { _walkF = w; _poseF = p; } else { _walkB = w; _poseB = p; }
            }
            Show(false);
        }

        private void Show(bool on)
        {
            front.gameObject.SetActive(on);
            back.gameObject.SetActive(on);
            stretcher.gameObject.SetActive(on);
        }

        private void Update()
        {
            if (victim == null) return;
            if (_head == null)
            {
                var origin = FindFirstObjectByType<XROrigin>();
                if (origin != null && origin.Camera != null) _head = origin.Camera.transform;
            }
            _t += Time.deltaTime;
            switch (_state)
            {
                case State.Waiting:
                    if (!victim.IsSafe) return;
                    if (_safeAt < 0f) _safeAt = Time.time;
                    bool called = EscapeFire.Scenario.Call114Dialogue.Instance == null || EscapeFire.Scenario.Call114Dialogue.Instance.IsComplete;
                    if (Time.time - _safeAt < (called ? startAfter : startAfter + 25f)) return; // rescuers who were never called take longer
                    Show(true);
                    _s = Half * 2f;
                    _height = CarryHeight;
                    Go(State.Climbing);
                    break;

                case State.Climbing:
                    if (!Blocked()) _s += climbSpeed * Time.deltaTime;
                    float end = Length(up);
                    Along(up, Mathf.Min(_s, end));
                    if (_s < end || victim.IsHandled) return;
                    _standing += Time.deltaTime;
                    if (_standing < (victim.OnHisSide ? 0.8f : patience)) return;
                    Say(victim.OnHisSide ? "[Cứu hộ] Bạn làm tốt lắm! Để chúng tôi khiêng bạn ấy xuống." : "[Cứu hộ] Để chúng tôi! Bạn xuống sân trước đi.");
                    victim.HandOver();
                    _poseF.Set(BodyPose.KneelTending, 0.7f);
                    _poseB.Set(BodyPose.KneelTending, 0.7f);
                    _from = victim.transform.position;
                    _fromRot = victim.transform.rotation;
                    Go(State.Kneeling);
                    break;

                case State.Kneeling:
                    _height = Mathf.MoveTowards(_height, 0.03f, Time.deltaTime);
                    Hang();
                    if (_t > 1.1f) Go(State.Lifting);
                    break;

                case State.Lifting:
                {
                    float k = Mathf.SmoothStep(0f, 1f, _t / 1.6f);
                    LieOnStretcher(out var p, out var q);
                    victim.transform.SetPositionAndRotation(Vector3.Lerp(_from, p, k) + Vector3.up * (0.22f * Mathf.Sin(k * Mathf.PI)), Quaternion.Slerp(_fromRot, q, k));
                    if (_t < 1.7f) return;
                    _poseF.Set(BodyPose.None, 0.8f);
                    _poseB.Set(BodyPose.None, 0.8f);
                    Go(State.Rising);
                    break;
                }

                case State.Rising:
                    _height = Mathf.MoveTowards(_height, CarryHeight, 0.8f * Time.deltaTime);
                    Hang();
                    KeepOnStretcher();
                    if (_t < 1f) return;
                    _turnFrom = stretcher.rotation;
                    Go(State.Turning);
                    break;

                case State.Turning: // his feet go down the stairs first
                {
                    Vector3 middle = stretcher.position - Vector3.up * _height;
                    Vector3 start = Point(down, Half), ahead = Flat(Point(down, Half * 2f) - down[0]);
                    float k = Mathf.SmoothStep(0f, 1f, _t / 2.6f);
                    float angle = Vector3.SignedAngle(_turnFrom * Vector3.forward, ahead, Vector3.up);
                    if (angle < 0f) angle += 360f; // always the same way round
                    if (angle > 359f) angle -= 360f;
                    Vector3 dir = Quaternion.AngleAxis(angle * k, Vector3.up) * (_turnFrom * Vector3.forward);
                    middle = Vector3.MoveTowards(middle, start, 0.5f * Time.deltaTime);
                    Stand(front, middle + dir * Half, k < 1f ? dir : ahead);
                    Stand(back, middle - dir * Half, dir);
                    Hang();
                    KeepOnStretcher();
                    if (_t < 2.8f) return;
                    _s = Half * 2f;
                    Go(State.Carrying);
                    break;
                }

                case State.Carrying:
                {
                    if (Blocked()) return;
                    _s += carrySpeed * Time.deltaTime;
                    float len = Length(down);
                    Along(down, Mathf.Min(_s, len));
                    KeepOnStretcher();
                    if (exitDoor != null && ((front.position - exitDoor.transform.position).magnitude < 2f || (back.position - exitDoor.transform.position).magnitude < 1.6f)) exitDoor.OpenFor(1.2f);
                    if (_s < len) return;
                    _poseF.Set(BodyPose.KneelTending, 0.9f);
                    _poseB.Set(BodyPose.KneelTending, 0.9f);
                    Go(State.Arrived);
                    break;
                }

                case State.Arrived:
                    if (_t > 6f) return;
                    _height = Mathf.MoveTowards(_height, 0.03f, 0.8f * Time.deltaTime);
                    Hang();
                    KeepOnStretcher();
                    break;
            }
        }

        /// <summary>Somebody stands in the way on the stairs: they wait a moment, then squeeze past.</summary>
        private bool Blocked()
        {
            Vector3 ahead = front.position + front.forward * 0.6f + Vector3.up;
            bool there = _head != null && Vector3.Distance(ahead, _head.position + Vector3.down * 0.5f) < 0.75f;
            _wait = there ? _wait + Time.deltaTime : 0f;
            return there && _wait < 4f;
        }

        private void Go(State s) { _state = s; _t = 0f; }

        /// <summary>The front bearer at <paramref name="s"/> metres along the path, the other one a stretcher behind.</summary>
        private void Along(Vector3[] path, float s)
        {
            Vector3 f = Point(path, s), b = Point(path, s - Half * 2f);
            Stand(front, f, Flat(Point(path, s + 0.25f) - Point(path, s - 0.25f)));
            Stand(back, b, Flat(f - b));
            Hang();
        }

        private static void Stand(Transform who, Vector3 at, Vector3 facing)
        {
            who.position = at;
            if (facing.sqrMagnitude > 1e-4f) who.rotation = Quaternion.Slerp(who.rotation, Quaternion.LookRotation(facing), 1f - Mathf.Exp(-7f * Time.deltaTime));
        }

        /// <summary>The stretcher between the two pairs of hands (it slopes on the stairs).</summary>
        private void Hang()
        {
            Vector3 d = front.position - back.position;
            stretcher.position = (front.position + back.position) * 0.5f + Vector3.up * _height;
            if (d.sqrMagnitude > 1e-3f) stretcher.rotation = Quaternion.Slerp(Quaternion.LookRotation(Flat(d)), Quaternion.LookRotation(d), 0.85f);
        }

        /// <summary>Nam's own origin is his heels, his head along +z: heels towards the front bearer.</summary>
        private void LieOnStretcher(out Vector3 position, out Quaternion rotation)
        {
            rotation = Quaternion.LookRotation(-stretcher.forward, stretcher.up);
            position = stretcher.position + stretcher.forward * 0.85f + stretcher.up * 0.05f;
        }

        private void KeepOnStretcher()
        {
            LieOnStretcher(out var p, out var q);
            victim.transform.SetPositionAndRotation(p, q);
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.normalized; }

        private static float Length(Vector3[] path)
        {
            float l = 0f;
            for (int i = 1; i < path.Length; i++) l += Vector3.Distance(path[i - 1], path[i]);
            return l;
        }

        private static Vector3 Point(Vector3[] path, float s)
        {
            if (s <= 0f) return path[0];
            for (int i = 1; i < path.Length; i++)
            {
                float l = Vector3.Distance(path[i - 1], path[i]);
                if (s <= l) return Vector3.Lerp(path[i - 1], path[i], s / Mathf.Max(1e-4f, l));
                s -= l;
            }
            return path[path.Length - 1];
        }

        private static void Say(string m) => EventBus<MentorMessageEvent>.Publish(new MentorMessageEvent(m));
    }
}
