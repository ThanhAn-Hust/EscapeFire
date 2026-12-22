using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using EscapeFire.Core;
using EscapeFire.Interactions;

namespace EscapeFire.NPC
{
    /// <summary>
    /// An unconscious victim dragged backwards by the armpits (plan Phần B.1-11): get down at the head end, slide BOTH hands
    /// under the armpits and grip; the upper body comes up only as high as the hands lift it, the heels drag on the
    /// floor, and the body trails behind the rescuer like a trailer as they walk backwards. One hand is not enough
    /// (too heavy); letting go lowers the body; pulling away too fast loses the grip. Lifting the head high (carrying
    /// upright in smoke) gets a reminder. Safe once heels and chest are inside the protected stairwell.
    /// He is not left there: put down, the rescuer checks that he breathes (face or hand close to his face), then takes
    /// him by the shoulder or hip and rolls him onto his side (recovery position). Meanwhile a stretcher team is on its
    /// way up (<see cref="StretcherTeam"/>) and carries him down to the ambulance.
    /// Rig: this transform = heels on the floor, yaw = heels → head; <see cref="tiltPivot"/> rotates about its local X.
    /// </summary>
    public class VictimBody : MonoBehaviour
    {
        [SerializeField] private Transform tiltPivot;
        [SerializeField] private Transform chest;            // child of tiltPivot at the armpits
        [SerializeField] private float armpitLength = 1.38f;  // heels → armpits along the body
        [SerializeField] private float headLength = 1.62f;
        [SerializeField] private float lyingLift = 0.12f;     // body half-thickness above the floor
        [SerializeField] private float reach = 0.2f;
        [SerializeField] private float maxRescuerHeadHeight = 1.4f;
        [SerializeField] private float maxTilt = 55f;
        [SerializeField] private float maxDragSpeed = 0.8f;
        [SerializeField] private float loseGripDistance = 0.5f;
        [SerializeField] private Bounds safeZone = new Bounds(Vector3.zero, Vector3.zero);
        [SerializeField] private string victimName = "Nam";

        private static readonly List<VictimBody> _all = new List<VictimBody>();
        public static IReadOnlyList<VictimBody> All => _all;

        private readonly List<NearFarInteractor> _hands = new List<NearFarInteractor>();
        private XRBaseInputInteractor _a, _b;
        private Transform _head;
        private float _tilt;
        private float _oneHandSince = -1f;
        private bool _oneHandHint, _headHint, _tooFastHint;

        public bool IsDragged => _a != null;
        /// <summary>A hand is on him: dragging, or rolling him onto his side.</summary>
        public bool IsHandled => _a != null || _rollHand != null;
        /// <summary>The rescuer has checked that he breathes.</summary>
        public bool BreathingChecked { get; private set; }
        /// <summary>Lies on his side (recovery position).</summary>
        public bool OnHisSide { get; private set; }
        /// <summary>The stretcher team has him: he is no longer inside waiting for help.</summary>
        public bool WithRescuers { get; private set; }
        public bool IsSafe { get; private set; }
        public float DragDistance { get; private set; }
        public float MaxHeadHeight { get; private set; }
        public float Tilt => _tilt;
        public Vector3 Heels => transform.position;
        public Vector3 ChestPoint => tiltPivot.TransformPoint(new Vector3(0f, lyingLift, armpitLength));
        public Vector3 HeadPoint => tiltPivot.TransformPoint(new Vector3(0f, lyingLift, headLength));
        /// <summary>Where a rescuer's hands go: under the left and right armpit.</summary>
        public Vector3 Armpit(bool left) => tiltPivot.TransformPoint(new Vector3(left ? 0.2f : -0.2f, lyingLift, armpitLength));
        public Bounds SafeZone => safeZone;

        public void Configure(Transform pivot, Transform chestMarker, Bounds safe, string displayName)
        {
            tiltPivot = pivot; chest = chestMarker; safeZone = safe; victimName = displayName;
        }

        // controller feel: jitter-free hands, a body with weight (it starts, stops and turns smoothly), vibrations
        [SerializeField] private float followTime = 0.15f;    // s, how long the body takes to catch up with the hands
        [SerializeField] private float tiltTime = 0.18f;
        [SerializeField] private float turnSharpness = 6f;    // 1/s, how fast the body lines up behind the hands
        private readonly OneEuroFilter3 _handFilter = new OneEuroFilter3(1.0f, 0.5f);
        private Vector3 _heelVel;
        private float _tiltVel, _yVel, _nextRumble, _nextSnagPulse;

        /// <summary>The hands' midpoint the body follows (filtered), for tests.</summary>
        public Vector3 HeldPoint => _handFilter.Value;
        public LimpBody Limbs { get; private set; }

        private void Start()
        {
            // the head, arms and legs hang limp (procedural ragdoll), on the shown character model
            var anim = tiltPivot != null ? tiltPivot.GetComponentInChildren<Animator>() : null;
            if (anim != null && anim.avatar != null && anim.avatar.isHuman)
            {
                Limbs = anim.GetComponent<LimpBody>();
                if (Limbs == null) Limbs = anim.gameObject.AddComponent<LimpBody>();
                Limbs.Configure(transform);
            }
        }

        private void OnEnable()
        {
            _all.Add(this);
            PushBarDoor.DoorwayOccupants.Add(transform);
            if (chest != null) PushBarDoor.DoorwayOccupants.Add(chest);
        }

        private void OnDisable()
        {
            _all.Remove(this);
            PushBarDoor.DoorwayOccupants.Remove(transform);
            if (chest != null) PushBarDoor.DoorwayOccupants.Remove(chest);
        }

        private void Update()
        {
            if (_head == null)
            {
                var origin = FindFirstObjectByType<XROrigin>();
                if (origin != null && origin.Camera != null) _head = origin.Camera.transform;
            }
            _hands.Clear();
            foreach (var i in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
                if (i.isActiveAndEnabled) _hands.Add(i);

            if (WithRescuers) { UpdateRoll(); return; }
            if (IsSafe && !IsDragged) Care();
            if (IsDragged) Drag();
            else TryTakeHold();

            if (!IsDragged) _tilt = Mathf.MoveTowards(_tilt, 0f, 60f * Time.deltaTime);
            UpdateRoll();

            CheckSafe();
        }

        // ------------------------------------------------------------------ after the drag: breathing, recovery position

        [SerializeField] private float bodyHalfWidth = 0.2f;
        private float _roll, _rollGoal, _breathSeconds, _nextBreath;
        private int _rollSide = 1;
        private XRBaseInputInteractor _rollHand;
        private Vector3 _rollFrom;

        /// <summary>His shoulder (or hip) on one side: what a hand takes hold of to roll him.</summary>
        public Vector3 RollPoint(bool left, bool hip = false) =>
            tiltPivot.position + transform.rotation * new Vector3(left ? bodyHalfWidth : -bodyHalfWidth, lyingLift + 0.03f, hip ? 0.92f : armpitLength - 0.02f);

        private void UpdateRoll()
        {
            _roll = Mathf.MoveTowards(_roll, _rollGoal, 150f * Time.deltaTime);
            // rolled up on the edge of the shoulder: the middle of the body is higher than when lying flat
            tiltPivot.localPosition = Vector3.up * (0.1f * Mathf.Sin(Mathf.Abs(_roll) * Mathf.Deg2Rad));
            tiltPivot.localRotation = Quaternion.Euler(-_tilt, 0f, 0f) * Quaternion.Euler(0f, 0f, _roll);
        }

        private void Care()
        {
            if (!BreathingChecked)
            {
                bool close = _head != null && Vector3.Distance(_head.position, HeadPoint) < 0.8f;
                foreach (var h in _hands)
                {
                    if (Vector3.Distance(h.transform.position, HeadPoint) > 0.25f && Vector3.Distance(h.transform.position, ChestPoint) > 0.2f) continue;
                    close = true;
                    if (Time.time >= _nextBreath) { _nextBreath = Time.time + 1.6f; HandHaptics.Pulse(h, 0.18f, 0.35f); } // feels him breathe
                }
                _breathSeconds = close ? _breathSeconds + Time.deltaTime : 0f;
                if (_breathSeconds < 2f) return;
                BreathingChecked = true;
                Say($"{victimName} còn thở.");
                return;
            }
            if (OnHisSide) return;
            if (_rollHand == null)
            {
                foreach (var h in _hands)
                {
                    if (h.hasSelection || !h.selectInput.ReadIsPerformed()) continue;
                    foreach (bool left in new[] { true, false })
                        foreach (bool hip in new[] { false, true })
                            if (_rollHand == null && Vector3.Distance(h.transform.position, RollPoint(left, hip)) < 0.24f) _rollHand = h;
                }
                if (_rollHand == null) return;
                _rollFrom = _rollHand.transform.position;
                HandHaptics.Pulse(_rollHand, 0.35f, 0.12f);
                return;
            }
            if (!_rollHand.selectInput.ReadIsPerformed()) { _rollHand = null; _rollGoal = 0f; return; } // let go half way: he rolls back
            // the shoulder comes up and over towards the puller: 30 cm across his body puts him on his side
            float across = Vector3.Dot(_rollHand.transform.position - _rollFrom, transform.right);
            _rollSide = across >= 0f ? 1 : -1;
            _rollGoal = -Mathf.Clamp(across / 0.3f, -1f, 1f) * 80f;
            if (Mathf.Abs(_roll) < 58f) return;
            _rollHand = null;
            _rollGoal = -_rollSide * 80f;
            OnHisSide = true;
            // lying on his back his own left is on the +x side of the body
            if (Limbs != null) Limbs.RecoveryPosition(_rollSide > 0);
            Say($"Tốt! {victimName} nằm nghiêng, đường thở thông." + (HelpIsComing ? " Đội cứu hộ đang mang cáng lên." : ""));
        }

        /// <summary>Nobody carries a stretcher up unless 114 was called.</summary>
        private static bool HelpIsComing => EscapeFire.Scenario.Call114Dialogue.Instance == null || EscapeFire.Scenario.Call114Dialogue.Instance.IsComplete;

        /// <summary>The stretcher team takes over; from now on they move him.</summary>
        public void HandOver()
        {
            if (WithRescuers) return;
            _a = _b = null;
            _rollHand = null;
            WithRescuers = true;
            _tilt = 0f;
            _rollGoal = 0f;
            if (Limbs != null) Limbs.Straighten();
        }

        private void TryTakeHold()
        {
            XRBaseInputInteractor first = null, second = null;
            foreach (var h in _hands)
            {
                if (h.hasSelection || !h.selectInput.ReadIsPerformed()) continue;
                Vector3 p = h.transform.position;
                if (Vector3.Distance(p, Armpit(true)) > reach && Vector3.Distance(p, Armpit(false)) > reach) continue;
                if (first == null) first = h; else if (second == null) second = h;
            }
            if (first == null) { _oneHandSince = -1f; return; }
            bool low = _head == null || _head.position.y - transform.position.y <= maxRescuerHeadHeight;
            if (second == null || !low)
            {
                if (_oneHandSince < 0f) _oneHandSince = Time.time;
                if (!_oneHandHint && Time.time - _oneHandSince > 0.5f)
                {
                    _oneHandHint = true;
                    Say(EscapeFire.Core.GameSession.Mode == EscapeFire.Core.TrainingMode.Exam ? $"{victimName} bất tỉnh và rất nặng." // what is the matter, not how to do it
                        : !low
                        ? $"Ngồi thấp xuống phía đầu {victimName} rồi mới luồn tay dưới nách."
                        : $"{victimName} bất tỉnh và rất nặng: luồn CẢ HAI tay dưới nách, rồi kéo lùi.");
                }
                return;
            }
            _a = first; _b = second;
            _oneHandSince = -1f;
            _handFilter.Reset((_a.transform.position + _b.transform.position) * 0.5f);
            _heelVel = Vector3.zero;
            _tiltVel = _yVel = 0f;
            HandHaptics.Pulse(_a, 0.5f, 0.15f); // the weight comes onto both hands
            HandHaptics.Pulse(_b, 0.5f, 0.15f);
            if (!IsSafe) Say(EscapeFire.Core.GameSession.Mode == EscapeFire.Core.TrainingMode.Exam ? $"Đã đỡ {victimName}." : $"Đã đỡ {victimName}. Kéo lùi chậm, giữ đầu bạn ấy thấp, đi vào buồng thang bộ.");
        }

        private void Drag()
        {
            if (!_a.selectInput.ReadIsPerformed() || !_b.selectInput.ReadIsPerformed())
            {
                _a = _b = null; // let go: the body is lowered where it is
                return;
            }
            float dt = Time.deltaTime;
            // controllers shake a little even when held still: the body follows the filtered midpoint of the hands
            Vector3 m = _handFilter.Filter((_a.transform.position + _b.transform.position) * 0.5f, dt);
            float floor = transform.position.y;
            float tiltGoal = Mathf.Clamp(Mathf.Asin(Mathf.Clamp01((m.y - floor - lyingLift) / armpitLength)) * Mathf.Rad2Deg, 0f, maxTilt);
            _tilt = Mathf.SmoothDamp(_tilt, tiltGoal, ref _tiltVel, tiltTime, 120f, dt);

            // trailer: the heels follow the hands at the body's horizontal length
            Vector3 heels = transform.position;
            Vector3 d = m - heels; d.y = 0f;
            float reachH = armpitLength * Mathf.Cos(_tilt * Mathf.Deg2Rad);
            float gap = d.magnitude - reachH;
            if (gap > loseGripDistance)
            {
                HandHaptics.Pulse(_a, 0.9f, 0.3f); // he slipped out of the hands
                HandHaptics.Pulse(_b, 0.9f, 0.3f);
                _a = _b = null;
                if (!_tooFastHint) { _tooFastHint = true; Say($"Tuột tay! Lùi chậm lại và giữ chặt {victimName}."); }
                return;
            }
            if (d.sqrMagnitude > 1e-4f)
            {
                Vector3 dir = d.normalized;
                // the body has weight: it accelerates towards where the hands pull it (a rope: it is pulled, never
                // pushed), no faster than a drag can go, and slows down smoothly when the rescuer stops
                Vector3 goal = gap > 0f ? heels + dir * gap : heels;
                Vector3 newHeels = Vector3.SmoothDamp(heels, goal, ref _heelVel, followTime, maxDragSpeed, dt);
                newHeels.y = heels.y;
                // and swings round behind the hands instead of snapping to their direction
                Quaternion newRot = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-turnSharpness * dt));
                // the body is solid: it does not pass through walls or door frames (it snags and the rescuer must
                // line it up with the doorway)
                if (BodyFits(newHeels, newRot))
                {
                    float step = (newHeels - heels).magnitude;
                    DragDistance += step;
                    transform.SetPositionAndRotation(newHeels, newRot);
                    // friction of the body on the floor, felt in both hands
                    if (step > 1e-4f && Time.time >= _nextRumble)
                    {
                        _nextRumble = Time.time + 0.1f;
                        float a = 0.08f + 0.22f * Mathf.Clamp01(step / dt / maxDragSpeed);
                        HandHaptics.Pulse(_a, a, 0.08f);
                        HandHaptics.Pulse(_b, a, 0.08f);
                    }
                }
                else
                {
                    _heelVel = Vector3.zero; // snagged: the body stops dead
                    if (BodyFits(heels, newRot)) transform.rotation = newRot;
                    if (Time.time >= _nextSnagPulse)
                    {
                        _nextSnagPulse = Time.time + 0.4f;
                        HandHaptics.Pulse(_a, 0.6f, 0.12f);
                        HandHaptics.Pulse(_b, 0.6f, 0.12f);
                    }
                    if (!_snagHint)
                    {
                        _snagHint = true;
                        Say($"{victimName} bị vướng vào tường / khung cửa. Lùi thẳng hướng cửa để thân bạn ấy đi qua khung cửa.");
                    }
                }
            }
            SnapToGround(dt);

            float headH = HeadPoint.y - transform.position.y;
            MaxHeadHeight = Mathf.Max(MaxHeadHeight, headH);
            if (headH > 1.25f && !_headHint && EscapeFire.Core.GameSession.Mode == EscapeFire.Core.TrainingMode.Guided)
            {
                _headHint = true;
                Say($"Giữ đầu {victimName} thấp — khói và khí nóng ở trên cao. Kéo lê sát sàn, đừng bế đứng.");
            }
        }

        private bool _snagHint;
        private static readonly Collider[] _overlap = new Collider[16];

        /// <summary>True if the lying body (heels → head) at this place does not cut into a wall or a solid object.</summary>
        private bool BodyFits(Vector3 heels, Quaternion rot)
        {
            Vector3 along = rot * Vector3.forward;
            for (float s = 0.15f; s <= headLength - 0.1f; s += 0.35f)
            {
                Vector3 p = heels + along * s + Vector3.up * 0.25f;
                int n = Physics.OverlapSphereNonAlloc(p, 0.13f, _overlap, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = _overlap[i];
                    if (c.transform.IsChildOf(transform) || c is CharacterController) continue;
                    if (c.GetComponentInParent<XROrigin>() != null || c.GetComponentInParent<NPCSimulator>() != null || c.GetComponentInParent<PanicRunner>() != null) continue;
                    if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue; // loose objects get pushed
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Keeps the heels on the floor / steps. Up a step: at once (never inside the step); down a step: the body slides
        /// down smoothly instead of dropping a step height in one frame.
        /// </summary>
        private void SnapToGround(float dt)
        {
            Vector3 p = transform.position;
            float best = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * 0.6f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<XROrigin>() != null) continue;
                if (hit.point.y > best) best = hit.point.y;
            }
            if (float.IsNegativeInfinity(best)) return;
            float y = best >= p.y ? best : Mathf.SmoothDamp(p.y, best, ref _yVel, 0.07f, 1.5f, dt);
            if (best >= p.y) _yVel = 0f;
            transform.position = new Vector3(p.x, y, p.z);
        }

        private void CheckSafe()
        {
            if (IsSafe || safeZone.size == Vector3.zero) return;
            if (!safeZone.Contains(Heels + Vector3.up * 0.1f) || !safeZone.Contains(new Vector3(ChestPoint.x, Heels.y + 0.1f, ChestPoint.z))) return;
            IsSafe = true;
            EventBus<VictimSafeEvent>.Publish(new VictimSafeEvent());
            Say($"{victimName} đã vào buồng thang an toàn.");
        }

        private static void Say(string m) => EventBus<MentorMessageEvent>.Publish(new MentorMessageEvent(m));
    }
}
