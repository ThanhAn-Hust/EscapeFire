using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using EscapeFire.Player;

namespace EscapeFire.Interactions
{
    /// <summary>
    /// The ways a person tries a wall call point besides pressing it with a fingertip (headset playtest 16/12: the
    /// switch shows a T handle, the learner pulled it down again and again and nothing happened):
    /// - pull: fingers at the handle, hand moves down <see cref="PullDown"/> m, with or without squeezing a button;
    /// - point: the hand's ray on the switch, then a fresh press of the grip or the trigger.
    /// Added by <see cref="FireAlarmButton"/>. The handle goes down with the hand; that the alarm was raised is seen by the
    /// handle staying down and the red lamps flashing (<see cref="EscapeFire.Hazards.AlarmBeacons"/>).
    /// </summary>
    public class CallPointHand : MonoBehaviour, IRayTarget
    {
        public const float PullDown = 0.035f;
        private const float OpenReach = 0.03f, ClosedReach = 0.07f, RayLength = 4.5f, Pressed = 0.6f, Released = 0.4f;

        private sealed class HandState
        {
            public ControllerHand Hand;
            public NearFarInteractor Ray;
            public bool AtHandle, WasPressed = true;
            public float Top;
        }

        /// <summary>Degrees the T handle tips out and down.</summary>
        public const float HandleTravel = 72f;

        [Tooltip("Pivot at the foot of the T handle, its forward pointing out of the wall.")]
        [SerializeField] private Transform handle;

        private FireAlarmButton _alarm;
        private float _follow, _showUntil;
        private Collider _face;
        private HandState[] _hands;
        private float _nextScan;
        /// <summary>0 = up, 1 = pulled all the way down.</summary>
        public float HandleDown { get; private set; }
        public Transform HandlePivot => handle;
        public void SetHandle(Transform pivot) => handle = pivot;

        private readonly RaycastHit[] _hits = new RaycastHit[16];

        /// <summary>The ray shows gold on the switch only while a press would really raise the alarm.</summary>
        public bool AcceptsRay
        {
            get
            {
                if (_alarm == null || _alarm.IsActivated || _hands == null) return false;
                foreach (var h in _hands)
                    if (h.Hand != null && h.Hand.isActiveAndEnabled && (h.Ray == null || !h.Ray.hasSelection) && PointsAtMe(h)) return true;
                return false;
            }
        }

        private void Awake()
        {
            _alarm = GetComponent<FireAlarmButton>();
            _face = GetComponent<Collider>();
        }

        private void Update()
        {
            _follow = 0f;
            Hands();
            MoveHandle();
        }

        private void Hands()
        {
            if (_alarm.IsActivated || _face == null) return;
            if (_hands == null || _hands.Length < 2 || _hands[0].Hand == null)
            {
                if (Time.time < _nextScan) return;
                _nextScan = Time.time + 0.5f;
                var found = FindObjectsByType<ControllerHand>(FindObjectsSortMode.None);
                _hands = new HandState[found.Length];
                for (int i = 0; i < found.Length; i++)
                    _hands[i] = new HandState { Hand = found[i], Ray = found[i].GetComponentInChildren<NearFarInteractor>(true) };
                if (_hands.Length == 0) return;
            }
            foreach (var h in _hands)
            {
                if (h.Hand == null || !h.Hand.isActiveAndEnabled || h.Hand.IndexTip == null) continue;
                float squeeze = Mathf.Max(h.Hand.Grip, h.Hand.Trigger);
                bool fresh = !h.WasPressed && squeeze >= Pressed;
                h.WasPressed = h.WasPressed ? squeeze > Released : squeeze >= Pressed;
                if (h.Ray != null && h.Ray.hasSelection) { h.AtHandle = false; continue; } // carrying something
                if (Pulled(h, squeeze) || (fresh && PointsAtMe(h)))
                {
                    if (h.Ray != null) HandHaptics.Pulse(h.Ray, 0.8f, 0.15f);
                    _showUntil = Time.time + 0.6f; // also with the cable cut: the handle goes down, the bell stays silent
                    _alarm.PushAlarmButton();
                    return;
                }
            }
        }

        private bool Pulled(HandState h, float squeeze)
        {
            float reach = squeeze > 0.3f ? ClosedReach : OpenReach;
            if (h.AtHandle) reach += 0.05f; // the hand leaves the plate while it pulls down
            if (Distance(h.Hand) > reach) { h.AtHandle = false; return false; }
            float y = h.Hand.transform.position.y; // the tracked hand: the drawn one may be held back by the wall
            if (!h.AtHandle) { h.AtHandle = true; h.Top = y; return false; }
            h.Top = Mathf.Max(h.Top, y);
            _follow = Mathf.Max(_follow, Mathf.Clamp01((h.Top - y) / PullDown));
            return h.Top - y >= PullDown;
        }

        private float Distance(ControllerHand hand)
        {
            if ((hand.transform.position - transform.position).sqrMagnitude > 0.25f) return float.MaxValue;
            float best = float.MaxValue;
            foreach (var tip in hand.GetFingertipWorldPositions())
                best = Mathf.Min(best, Vector3.Distance(tip, _face.ClosestPoint(tip)));
            return best;
        }

        private bool PointsAtMe(HandState h)
        {
            if ((h.Hand.transform.position - transform.position).sqrMagnitude < 0.09f) return false; // at the switch: pull it
            Transform from = h.Ray != null && h.Ray.curveOrigin != null ? h.Ray.curveOrigin : h.Hand.transform;
            int n = Physics.RaycastNonAlloc(from.position, from.forward, _hits, RayLength, ~0, QueryTriggerInteraction.Ignore);
            float mine = float.MaxValue, other = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (c == _face || c.transform.IsChildOf(transform)) mine = Mathf.Min(mine, _hits[i].distance);
                else if (!OfPlayer(c, h.Hand)) other = Mathf.Min(other, _hits[i].distance);
            }
            return mine < float.MaxValue && mine <= other + 0.02f; // the wall right behind the plate does not hide it
        }

        private bool OfPlayer(Collider c, ControllerHand hand)
        {
            foreach (var h in _hands) if (h.Hand != null && h.Hand.PhysicsHand != null && c == h.Hand.PhysicsHand.Collider) return true;
            return c.transform.IsChildOf(hand.transform.root);
        }

        /// <summary>
        /// The T handle tips out and down with the hand and stays down once the alarm rings (as a real one does, until
        /// it is reset with a key). Let go too early, or with the cable cut, it springs back.
        /// </summary>
        private void MoveHandle()
        {
            if (handle == null) return;
            bool latched = _alarm.IsActivated && !_alarm.RaisedByVoice;
            float want = latched ? 1f : Mathf.Max(_follow, Time.time < _showUntil ? 1f : 0f);
            float speed = latched || want > HandleDown ? 9f : 4f;
            HandleDown = Mathf.MoveTowards(HandleDown, want, speed * Time.deltaTime);
            handle.localRotation = Quaternion.AngleAxis(HandleTravel * HandleDown, Vector3.right);
        }
    }
}
