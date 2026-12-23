using UnityEngine;
using EscapeFire.Analytics;
using EscapeFire.Core;
using EscapeFire.Scenario;

namespace EscapeFire.NPC
{
    public enum NPCRole { MinhPanic, HoaFaint }

    /// <summary>
    /// NPC behaviour during the drill (NPC_TIMELINE_STORYBOARD):
    /// - Before the fire both NPCs stay put (working at their desks).
    /// - Minh: when the fire erupts he panics, knocks his chair over and runs along the floor to the exit, then leaves.
    /// - Both flinch the moment the server explodes (forearms over the head, knees bent) instead of standing still.
    /// - Hoa: overcome by smoke (conscious but weak, NOT unconscious: the unconscious victim is Nam, who is dragged):
    ///   she coughs with a hand over her mouth, then sinks down and sits slumped on the floor. Helped up under the arm
    ///   she gets up in stages (one knee, a breath, then on her feet) and never walks normally again: bent over, knees
    ///   giving way, one leg dragging, she goes only where the supporting hand leads and stumbles now and then. Let go
    ///   and she sits down again and waits. Outside the lab another person can take her over (<see cref="HandOverTo"/>: Minh leads her
    ///   down the stairs), so she is never just left behind.
    /// Legs/arms move with <see cref="ProceduralWalk"/> (no walk clips in the project).
    /// Movement is purely horizontal so NPCs never float or sink; the root pivot must be at the feet.
    /// </summary>
    public class NPCSimulator : MonoBehaviour
    {
        private static readonly int PANIC_RUN = Animator.StringToHash("PanicRun");
        private static readonly int FAINT = Animator.StringToHash("Faint");
        private static readonly int RESCUED = Animator.StringToHash("Rescued");

        [Header("NPC Settings")]
        [SerializeField] private NPCRole role = NPCRole.MinhPanic;
        [SerializeField] private float runSpeed = 3.5f;
        [SerializeField] private float walkSpeed = 1.2f;
        [SerializeField] private float reactionDelaySeconds = 2f;
        [SerializeField] private float arriveDistance = 0.6f;

        [Header("References")]
        [SerializeField] private Transform exitDoorTarget;
        [SerializeField] private GameObject chairToKnockOver;
        [SerializeField] private Animator animator;
        [Tooltip("Visual root rotated when fainting. Defaults to this transform.")]
        [SerializeField] private Transform visualRoot;

        [Tooltip("Who Hoa follows after the rescue. Defaults to the main camera (the learner's head).")]
        [SerializeField] private Transform escortTarget;
        [SerializeField] private float escortDistance = 1.1f;

        private enum State { Idle, Waiting, Moving, Fainted, OnOneKnee, StandingUp, Following, Gone }
        private ProceduralWalk _walk;
        private NpcBodyPose _pose;
        private Transform _handoverDoor;
        [SerializeField] private float weakWalkSpeed = 0.6f;

        private State _state = State.Idle;
        private float _timer;
        private float _speed;
        private Quaternion _standingRotation;
        private Vector3 _standingLocalPosition;

        public NPCRole Role => role;
        public bool IsRescued { get; private set; }
        public bool IsFainted { get; private set; }
        /// <summary>Being helped up: not on her feet yet.</summary>
        public bool IsRising => _state == State.OnOneKnee || _state == State.StandingUp;
        /// <summary>Out of danger: led down the stairs by somebody, or brought to the yard by the learner.</summary>
        public bool IsOut => IsRescued && (!gameObject.activeInHierarchy || transform.position.y < -6f);

        private void Awake()
        {
            if (visualRoot == null) visualRoot = transform;
            NpcGround.Snap(transform, visualRoot); // before anything remembers the standing height
            _standingRotation = visualRoot.localRotation;
            _standingLocalPosition = visualRoot.localPosition;
            _walk = GetComponent<ProceduralWalk>();
            if (_walk == null) _walk = gameObject.AddComponent<ProceduralWalk>();
            _pose = GetComponent<NpcBodyPose>();
            if (_pose == null) _pose = gameObject.AddComponent<NpcBodyPose>();
        }

        private void OnEnable() => EventBus<PhaseChangedEvent>.Subscribe(OnPhaseChanged);

        private void OnDisable() => EventBus<PhaseChangedEvent>.Unsubscribe(OnPhaseChanged);

        private void OnPhaseChanged(PhaseChangedEvent e)
        {
            if (e.Phase == ScenarioPhase.Phase2_ServerExplosionFire && _state == State.Idle)
            {
                _state = State.Waiting;
                _timer = reactionDelaySeconds;
                // startled by the explosion: forearms over the head, crouch; Hoa then starts coughing in the smoke
                _pose.Set(BodyPose.CoverHeadCrouch, 0.25f);
                _coughAt = role == NPCRole.HoaFaint ? Time.time + 1.0f : -1f;
            }
        }

        public void TriggerEmergencyReaction()
        {
            if (role == NPCRole.MinhPanic)
            {
                if (chairToKnockOver != null) chairToKnockOver.transform.Rotate(Vector3.right, 75f, Space.Self);
                if (animator != null) animator.SetTrigger(PANIC_RUN);
                _pose.Set(BodyPose.None, 0.3f);
                _walk.Hunch = 0.45f; // runs bent low under the smoke
                StartMoving(runSpeed);
                Debug.Log("[NPC] Minh panicked and ran towards the exit door!");
            }
            else
            {
                IsFainted = true;
                _state = State.Fainted;
                if (animator != null) animator.SetTrigger(FAINT);
                _pose.Set(BodyPose.SitSlumped, 1.6f); // sinks down and sits slumped, head down
                EventBus<MentorMessageEvent>.Publish(new MentorMessageEvent("Hoa bị choáng vì khói, ngồi gục xuống sàn: bạn ấy còn tỉnh nhưng không tự đi được."));
                Debug.Log("[NPC] Hoa is overcome by smoke and sits slumped on the floor.");
            }
        }

        public void RescueNPC()
        {
            if (role != NPCRole.HoaFaint || !IsFainted || IsRescued) return;

            IsRescued = true;
            EventBus<NpcRescuedEvent>.Publish(new NpcRescuedEvent(role));
            if (ScoringManager.Instance != null)
            {
                ScoringManager.Instance.AddScore(15, "Cứu hộ thành công bạn học Hoa khỏi khói độc");
            }
            visualRoot.SetLocalPositionAndRotation(_standingLocalPosition, _standingRotation);
            if (animator != null) animator.SetTrigger(RESCUED);
            if (escortTarget == null && Camera.main != null) escortTarget = Camera.main.transform;
            if (escortTarget != null)
            {
                StandUp();
                Debug.Log("[NPC] Hoa is helped up and is led out, supported.");
            }
            else
            {
                StartMoving(walkSpeed);
                Debug.Log("[NPC] Hoa was rescued and is walking to the exit.");
            }
        }

        private void Update()
        {
            switch (_state)
            {
                case State.Waiting:
                    _timer -= Time.deltaTime;
                    if (_coughAt > 0f && Time.time >= _coughAt) { _coughAt = -1f; _pose.Set(BodyPose.CoughHunch, 0.5f); }
                    if (_timer <= 0f) TriggerEmergencyReaction();
                    break;

                case State.OnOneKnee:
                    if (_pose.Blending) { _timer = 0.7f; break; } // catches her breath on one knee
                    _timer -= Time.deltaTime;
                    if (_timer > 0f) break;
                    _state = State.StandingUp;
                    _pose.Set(BodyPose.WeakStand, 1.5f);
                    break;

                case State.StandingUp:
                    if (!_pose.Blending) _state = State.Following;
                    break;

                case State.Moving:
                    MoveTowardsExit();
                    break;

                case State.Following:
                    FollowEscort();
                    break;
            }
        }

        private void StartMoving(float speed)
        {
            _speed = speed;
            _state = exitDoorTarget != null ? State.Moving : State.Idle;
            if (exitDoorTarget == null) Debug.LogWarning($"[NPC] {name}: exitDoorTarget not set, cannot leave the room.");
        }

        /// <summary>Who to follow after being rescued (e.g. the learner's head or a demo camera).</summary>
        public void SetEscortTarget(Transform target) => escortTarget = target;

        /// <summary>Supporting hand (EscortGrip): null = let go, she stops where she is.</summary>
        public void SetEscortTarget(Transform target, float distance)
        {
            escortTarget = target;
            escortDistance = distance;
            _heldByHand = true;
        }

        private bool _heldByHand;
        private float _escortSpeed;
        /// <summary>m/s² — how fast a supported victim picks up or drops her pace.</summary>
        public const float EscortAcceleration = 1.6f;
        private EscapeFire.Interactions.ExitDoor _exitDoor;

        private float _coughAt = -1f;
        private bool _seated;

        private void StandUp()
        {
            _seated = false;
            _state = State.OnOneKnee;
            _walk.Hunch = 0f;
            _walk.Weak = 1f;
            _escortSpeed = 0f;
            _nextStumble = 4f;
            _pose.Set(BodyPose.OneKnee, 1.2f); // one knee first; she cannot simply stand up
        }

        private float _nextStumble, _stumbling;
        private bool _toldToWait;

        /// <summary>Every few metres her knees give way: she stops, sags, coughs, and goes on.</summary>
        private bool Stumbles(float walked)
        {
            if (_stumbling > 0f)
            {
                _stumbling -= Time.deltaTime;
                _walk.Weak = 1f + 0.5f * Mathf.Sin(Mathf.Clamp01(_stumbling / StumbleSeconds) * Mathf.PI);
                if (_stumbling <= 0f) _walk.Weak = 1f;
                return true;
            }
            _nextStumble -= walked;
            if (_nextStumble > 0f) return false;
            _nextStumble = Random.Range(4.5f, 6.5f);
            _stumbling = StumbleSeconds;
            _escortSpeed = 0f;
            if (_heldByHand && escortTarget != null && !_toldToWait)
            {
                _toldToWait = true;
                EventBus<MentorMessageEvent>.Publish(new MentorMessageEvent("Hoa khuỵu chân. Dừng lại chờ bạn ấy một chút."));
            }
            return true;
        }

        private const float StumbleSeconds = 1.0f;

        /// <summary>
        /// Someone else (Minh) takes over: Hoa gets up and goes with <paramref name="helper"/> to
        /// <paramref name="stairsDoor"/>, then down the stairs (leaves the floor).
        /// </summary>
        public void HandOverTo(Transform helper, Transform stairsDoor)
        {
            if (role != NPCRole.HoaFaint || !IsRescued || _state == State.Gone) return;
            escortTarget = helper;
            _heldByHand = false;
            _handoverDoor = stairsDoor;
            StandUp();
            _walk.LeftHold = new ArmHold(-10f, -88f, -35f); // her arm goes over the helper's shoulders
        }

        /// <summary>The helper has taken her through the stairs door.</summary>
        public void LeaveFloor()
        {
            _state = State.Gone;
            EventBus<MentorMessageEvent>.Publish(new MentorMessageEvent("Minh đang dìu Hoa xuống thang bộ B."));
            gameObject.SetActive(false);
        }

        /// <summary>On the helper's right, hip to hip, going where the helper goes.</summary>
        private void LeanOnHelper()
        {
            Vector3 beside = escortTarget.position + escortTarget.right * 0.44f - escortTarget.forward * 0.04f;
            Vector3 to = beside - transform.position;
            to.y = 0f;
            Vector3 before = transform.position;
            transform.position = Vector3.MoveTowards(transform.position, transform.position + to, 1.1f * Time.deltaTime);
            SnapToGround();
            Vector3 walked = transform.position - before;
            walked.y = 0f;
            Stumbles(walked.magnitude);
            transform.rotation = Quaternion.Slerp(transform.rotation, escortTarget.rotation, 6f * Time.deltaTime);
        }

        /// <summary>The helper waits while she is getting up or her knees give way.</summary>
        public bool NeedsAMoment => IsRising || _stumbling > 0f;

        /// <summary>True while Hoa, already helped, sits waiting for someone to lead her on.</summary>
        public bool WaitingForHelp => role == NPCRole.HoaFaint && IsRescued && _seated && gameObject.activeInHierarchy;

        private void FollowEscort()
        {
            if (escortTarget == null)
            {
                if (!_heldByHand) { StartMoving(walkSpeed); return; }
                // let go: too weak to go on alone, she sits down again and waits for someone to lead her
                if (!_seated) { _seated = true; _pose.Set(BodyPose.SitSlumped, 1.5f); }
                return;
            }
            if (_seated) { StandUp(); return; } // taken by the arm again
            if (_handoverDoor != null) { LeanOnHelper(); return; }
            // Led by a non-hand target (logic tests): walk out on her own once at the open exit.
            if (!_heldByHand)
            {
                if (_exitDoor == null) _exitDoor = FindFirstObjectByType<EscapeFire.Interactions.ExitDoor>();
                bool doorOpen = _exitDoor == null || _exitDoor.IsOpen;
                if (doorOpen && exitDoorTarget != null && HorizontalDistance(escortTarget.position, exitDoorTarget.position) < 1.5f)
                {
                    StartMoving(walkSpeed);
                    return;
                }
            }
            Vector3 target = escortTarget.position;
            target.y = transform.position.y;
            Vector3 toTarget = target - transform.position;
            float dist = toTarget.magnitude;
            // her knees never give way while she is already behind the hand: that would tear her off without a fault of the learner
            if (_heldByHand && (_stumbling > 0f || dist < escortDistance + 0.3f) && Stumbles(0f)) return;
            if (dist > escortDistance)
            {
                // weak: slow, bent low, never faster than a supported shuffle (a little quicker to close a gap)
                float speed = _heldByHand ? Mathf.Lerp(weakWalkSpeed, weakWalkSpeed * 1.35f, Mathf.InverseLerp(0.3f, 0.8f, dist - escortDistance)) : Mathf.Lerp(walkSpeed, walkSpeed * 1.6f, Mathf.Clamp01((dist - escortDistance) / 2f));
                // smooth start / stop: she speeds up and slows down instead of jumping with the hand, and eases in over
                // the last 30 cm before the supporting hand
                speed *= Mathf.Clamp01((dist - escortDistance) / 0.3f + 0.15f);
                _escortSpeed = Mathf.MoveTowards(_escortSpeed, speed, EscortAcceleration * Time.deltaTime);
                transform.position = Vector3.MoveTowards(transform.position, target - toTarget / dist * escortDistance, _escortSpeed * Time.deltaTime);
                _nextStumble -= _escortSpeed * Time.deltaTime;
                SnapToGround();
            }
            if (dist > 0.05f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toTarget / dist, Vector3.up), 8f * Time.deltaTime);
        }

        /// <summary>Keeps the feet on the floor / stairs below (corridor, landings, ramps) instead of walking on air.</summary>
        private void SnapToGround()
        {
            Vector3 p = transform.position;
            float best = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.point.y > best) best = hit.point.y;
            }
            if (!float.IsNegativeInfinity(best)) transform.position = new Vector3(p.x, best, p.z);
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f; b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private void MoveTowardsExit()
        {
            Vector3 target = exitDoorTarget.position;
            target.y = transform.position.y; // stay on the floor
            Vector3 toTarget = target - transform.position;
            if (toTarget.sqrMagnitude <= arriveDistance * arriveDistance)
            {
                _state = State.Gone;
                // V5.2: say where she went (she reappears with the group at the assembly point)
                if (role == NPCRole.HoaFaint && IsRescued)
                    EventBus<MentorMessageEvent>.Publish(new MentorMessageEvent("Hoa đã ra khỏi phòng, được mọi người dìu xuống cầu thang bộ."));
                gameObject.SetActive(false); // left the room through the door
                return;
            }
            transform.SetPositionAndRotation(
                Vector3.MoveTowards(transform.position, target, _speed * Time.deltaTime),
                Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toTarget.normalized, Vector3.up), 10f * Time.deltaTime));
        }

    }
}
