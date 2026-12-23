using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace EscapeFire.Interactions
{
    /// <summary>
    /// Stairwell fire door with a push bar (plan Phần B.1-9, rule R10): push the bar with a hand (≥ 2 cm) and the door
    /// swings open the way you push; it stays open while someone is in the doorway, then the door closer shuts it
    /// again (a closed fire door keeps the smoke out of the stairs).
    /// </summary>
    public class PushBarDoor : MonoBehaviour
    {
        [SerializeField] private Transform leaf;           // hinge pivot of the door leaf
        [SerializeField] private Collider bar;             // the push bar (its collider defines where to push)
        [SerializeField] private Collider blocker;         // closed-door collider
        [Tooltip("World direction the door is pushed (away from the side the bar is on).")]
        [SerializeField] private Vector3 pushDirection = Vector3.forward;
        [SerializeField] private float openAngle = 95f;
        [SerializeField] private float openSign = 1f;
        [SerializeField] private float barTravel = 0.02f;
        [SerializeField] private float openSeconds = 0.9f;
        [SerializeField] private float closeSeconds = 3.5f;
        [SerializeField] private float holdOpenSeconds = 2.0f;
        [SerializeField] private Vector3 doorwayHalfSize = new Vector3(0.7f, 1.2f, 0.6f);

        private Quaternion _leafRest;
        private float _angle;
        private float _lastActivity = -100f;
        private float _physicalPushUntil = -100f;
        private Transform _head;

        /// <summary>Things that hold a door open while they are in the doorway (e.g. a victim being dragged through).</summary>
        public static readonly System.Collections.Generic.List<Transform> DoorwayOccupants = new System.Collections.Generic.List<Transform>();

        public bool IsOpen => _angle > 30f;
        /// <summary>Jammed / blocked (V4 BLOCK_ROUTE): pushing the bar does nothing but tells the learner why.</summary>
        public bool Locked { get; private set; }
        private string _lockedMessage = "";
        private float _lockedHintAt = -100f;

        public void Lock(string message)
        {
            Locked = true;
            _lockedMessage = message ?? "";
            _lastActivity = -100f;
        }
        public float Angle => _angle;
        /// <summary>Total seconds this door has stood open (smoke leak into the stairs).</summary>
        public float OpenSeconds { get; private set; }
        public int TimesOpened { get; private set; }

        public void Configure(Transform leafPivot, Collider pushBar, Collider closedBlocker, Vector3 pushDir, float sign)
        {
            leaf = leafPivot; bar = pushBar; blocker = closedBlocker; pushDirection = pushDir.normalized; openSign = sign;
        }

        private void Awake()
        {
            if (leaf != null) _leafRest = leaf.localRotation;
        }

        private void Update()
        {
            if (_head == null)
            {
                var origin = FindFirstObjectByType<XROrigin>();
                if (origin != null && origin.Camera != null) _head = origin.Camera.transform;
            }
            bool pushed = BarPushed() || BodyPushed() || Time.time < _openedByOthersUntil;
            if (Locked)
            {
                if (pushed && Time.time - _lockedHintAt > 4f && _lockedMessage.Length > 0)
                {
                    _lockedHintAt = Time.time;
                    EscapeFire.Core.EventBus<EscapeFire.Core.MentorMessageEvent>.Publish(new EscapeFire.Core.MentorMessageEvent(_lockedMessage));
                }
                pushed = false;
                _lastActivity = -100f;
            }
            bool someoneInDoorway = _head != null && InDoorway(_head.position);
            foreach (var o in DoorwayOccupants) if (o != null && InDoorway(o.position + Vector3.up * 0.3f)) someoneInDoorway = true;
            if (!Locked && (pushed || (someoneInDoorway && _angle > 5f))) _lastActivity = Time.time;
            bool wantOpen = pushed || Time.time - _lastActivity < holdOpenSeconds;
            float before = _angle;
            _angle = wantOpen
                ? Mathf.MoveTowards(_angle, openAngle, openAngle / openSeconds * Time.deltaTime)
                : Mathf.MoveTowards(_angle, 0f, openAngle / closeSeconds * Time.deltaTime);
            if (before <= 30f && _angle > 30f) TimesOpened++;
            if (IsOpen) OpenSeconds += Time.deltaTime;
            if (leaf != null) leaf.localRotation = _leafRest * Quaternion.AngleAxis(_angle * openSign, Vector3.up);
            if (blocker != null) blocker.enabled = _angle < 30f;
        }

        private float _openedByOthersUntil = -100f;

        /// <summary>Somebody else (a colleague, the rescue team) pushes the door open and passes through.</summary>
        public void OpenFor(float seconds)
        {
            if (!Locked) _openedByOthersUntil = Time.time + seconds;
        }

        public void ApplyPhysicalPush(Vector3 handPos, Vector3 targetPos)
        {
            if (bar == null) return;
            if (bar.bounds.SqrDistance(handPos) <= 0.25f * 0.25f && Vector3.Dot(targetPos - handPos, pushDirection) >= barTravel)
                _physicalPushUntil = Time.time + 0.15f;
        }

        private bool BarPushed()
        {
            if (Time.time <= _physicalPushUntil) return true;
            if (bar == null) return false;
            Bounds b = bar.bounds;
            Vector3 face = b.center - pushDirection * Vector3.Dot(b.extents, new Vector3(Mathf.Abs(pushDirection.x), Mathf.Abs(pushDirection.y), Mathf.Abs(pushDirection.z)));
            foreach (var i in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None))
            {
                if (!i.isActiveAndEnabled) continue;
                Vector3 h = i.transform.position;
                float depth = Vector3.Dot(h - face, pushDirection);
                Vector3 lateral = h - face - pushDirection * depth;
                Vector3 e = b.extents;
                bool overBar = Mathf.Abs(Vector3.Dot(lateral, Vector3.up)) <= e.y + 0.05f &&
                               Vector3.ProjectOnPlane(lateral, Vector3.up).magnitude <= Mathf.Max(e.x, e.z) + 0.05f;
                if (overBar && depth >= barTravel && depth <= 0.35f) return true;
            }
            return false;
        }

        /// <summary>
        /// Shoulder / body against an already open leaf keeps it open (hands busy, e.g. dragging someone through).
        /// It never opens a closed door: that still takes a hand on the bar.
        /// </summary>
        private bool BodyPushed()
        {
            if (_head == null || bar == null || _angle <= 5f) return false;
            Bounds b = bar.bounds;
            Vector3 face = b.center - pushDirection * Vector3.Dot(b.extents, new Vector3(Mathf.Abs(pushDirection.x), Mathf.Abs(pushDirection.y), Mathf.Abs(pushDirection.z)));
            float depth = Vector3.Dot(_head.position - face, pushDirection);
            if (depth < -0.35f || depth > 0.30f) return false;
            Vector3 lateral = _head.position - face - pushDirection * depth;
            Vector3 horiz = Vector3.ProjectOnPlane(lateral, Vector3.up);
            return horiz.magnitude <= Mathf.Max(b.extents.x, b.extents.z) + 0.25f;
        }

        private bool InDoorway(Vector3 p)
        {
            Vector3 local = transform.InverseTransformPoint(p);
            return Mathf.Abs(local.x) <= doorwayHalfSize.x && local.y >= -0.5f && local.y <= 2.6f && Mathf.Abs(local.z) <= doorwayHalfSize.z;
        }
    }
}
