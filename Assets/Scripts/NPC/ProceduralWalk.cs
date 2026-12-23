using UnityEngine;

namespace EscapeFire.NPC
{
    /// <summary>An arm kept in one place while walking: degrees about the character's right / forward axis (upper arm), right axis (forearm).</summary>
    public struct ArmHold
    {
        public float Right, Forward, Elbow;
        public ArmHold(float right, float forward, float elbow) { Right = right; Forward = forward; Elbow = elbow; }
    }

    /// <summary>
    /// Bone-driven walk cycle for the PolygonOffice humanoids (the project ships no walk/run clips).
    /// Swings thighs, bends knees and swings arms in proportion to how fast the character root moves,
    /// and can hunch the spine (low under smoke). Runs in LateUpdate after any Animator.
    /// <see cref="Weak"/> is the gait of somebody who cannot stand on their own: knees giving way, one leg dragged,
    /// bent over, head hanging, swaying from side to side (Hoa on somebody's shoulder).
    /// </summary>
    public class ProceduralWalk : MonoBehaviour
    {
        [SerializeField] private float strideDegrees = 28f;
        [SerializeField] private float kneeDegrees = 45f;
        [SerializeField] private float armDegrees = 22f;
        [SerializeField] private float stepsPerMeter = 1.35f;

        /// <summary>0 = upright, 1 = strongly bent forward (escorted through smoke).</summary>
        public float Hunch { get; set; }
        /// <summary>0 = healthy, 1 = barely on her feet, above 1 = her knees give way.</summary>
        public float Weak { get; set; }
        /// <summary>Arms that do something else than swing: round somebody's shoulders, on a stretcher handle.</summary>
        public ArmHold? LeftHold { get; set; }
        public ArmHold? RightHold { get; set; }

        // how a weak body hangs (shared with NpcBodyPose.WeakStand, so that getting up runs into walking without a jump)
        public const float WeakSpine = 30f, WeakNeck = 24f, WeakThigh = -24f, WeakKnee = 44f;

        private Transform _upperLegL, _upperLegR, _legL, _legR, _shoulderL, _shoulderR, _elbowL, _elbowR, _spine, _spineLow, _neck, _footL, _footR, _model;
        private Quaternion _rUpperLegL, _rUpperLegR, _rLegL, _rLegR, _rShoulderL, _rShoulderR, _rElbowL, _rElbowR, _rSpine, _rSpineLow, _rNeck;
        private Vector3 _lastPos;
        private float _phase, _amount, _modelY, _restFoot, _coughAt, _cough;
        private bool _ready, _started, _sunk, _wasWeak;

        private void Start() => Init();

        private void Init()
        {
            if (_started) return;
            _started = true;
            _upperLegL = Find("UpperLeg_L"); _upperLegR = Find("UpperLeg_R");
            _legL = Find("LowerLeg_L"); _legR = Find("LowerLeg_R");
            _shoulderL = Find("Shoulder_L"); _shoulderR = Find("Shoulder_R");
            _elbowL = Find("Elbow_L"); _elbowR = Find("Elbow_R");
            _spine = Find("Spine_02"); _spineLow = Find("Spine_01"); _neck = Find("Neck");
            _footL = Find("Ankle_L"); _footR = Find("Ankle_R");
            var anim = GetComponentInChildren<Animator>();
            _model = anim != null && anim.transform != transform ? anim.transform : null;
            _ready = _upperLegL != null && _upperLegR != null;
            if (!_ready) return;
            _rUpperLegL = _upperLegL.localRotation; _rUpperLegR = _upperLegR.localRotation;
            _rLegL = Rest(_legL); _rLegR = Rest(_legR);
            _rShoulderL = Rest(_shoulderL); _rShoulderR = Rest(_shoulderR);
            _rElbowL = Rest(_elbowL); _rElbowR = Rest(_elbowR);
            _rSpine = Rest(_spine); _rSpineLow = Rest(_spineLow); _rNeck = Rest(_neck);
            if (_model != null) _modelY = _model.localPosition.y;
            _restFoot = Foot();
            _lastPos = transform.position;
        }

        private void OnEnable() => _lastPos = transform.position; // moved while another pose held the body: no leap in the stride

        private float Foot() => _footL != null && _footR != null ? Mathf.Min(_footL.position.y, _footR.position.y) - transform.position.y : 0f;

        private static Quaternion Rest(Transform t) => t != null ? t.localRotation : Quaternion.identity;

        private Transform Find(string bone)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == bone) return t;
            return null;
        }

        private void LateUpdate() => Apply();

        /// <summary>Puts the body in its walking pose for this frame.</summary>
        public void Apply()
        {
            if (!_ready || Time.deltaTime <= 0f) return;
            Vector3 delta = transform.position - _lastPos;
            delta.y = 0f;
            _lastPos = transform.position;
            float speed = delta.magnitude / Time.deltaTime;
            _amount = Mathf.MoveTowards(_amount, Mathf.Clamp01(speed / (Weak > 0f ? 0.6f : 1.2f)), 4f * Time.deltaTime);
            _phase += delta.magnitude * stepsPerMeter * (1f + 0.45f * Mathf.Clamp01(Weak)) * Mathf.PI; // shorter steps

            Vector3 right = transform.right, fwd = transform.forward;
            float s = Mathf.Sin(_phase) * _amount, w = Mathf.Clamp(Weak, 0f, 1.6f), w1 = Mathf.Clamp01(w);
            // the knee bends while the leg swings forward and is straight again when the heel lands
            float stride = strideDegrees * (1f - 0.45f * w1), knee = kneeDegrees * (1f - 0.35f * w1);
            Pose(_upperLegL, _rUpperLegL, right, -stride * s + WeakThigh * w);
            Pose(_upperLegR, _rUpperLegR, right, stride * (1f - 0.4f * w1) * s + WeakThigh * w); // the right leg drags
            Pose(_legL, _rLegL, right, WeakKnee * w + knee * _amount * Mathf.Max(0f, Mathf.Sin(_phase + 2f)));
            Pose(_legR, _rLegR, right, WeakKnee * w + knee * (1f - 0.7f * w1) * _amount * Mathf.Max(0f, -Mathf.Sin(_phase + 2f)));
            Arm(_shoulderL, _rShoulderL, _elbowL, _rElbowL, LeftHold, armDegrees * s * (1f - 0.6f * w1) - 12f * w1);
            Arm(_shoulderR, _rShoulderR, _elbowR, _rElbowR, RightHold, -armDegrees * s * (1f - 0.6f * w1) - 12f * w1);
            Pose(_spine, _rSpine, right, 35f * Hunch);
            if (w > 0f)
            {
                _wasWeak = true;
                if (Time.time > _coughAt) { _coughAt = Time.time + Random.Range(3.5f, 6.5f); _cough = 1f; }
                _cough = Mathf.MoveTowards(_cough, 0f, Time.deltaTime / 1.1f);
                float cough = _cough > 0f ? Mathf.Abs(Mathf.Sin(_cough * Mathf.PI * 3f)) * _cough * 9f : 0f;
                float sway = Mathf.Sin(_phase) * 5f * _amount + Mathf.Sin(Time.time * 0.9f) * 1.5f;
                Pose(_spineLow, _rSpineLow, right, WeakSpine * w + cough);
                if (_spineLow != null) _spineLow.Rotate(fwd, sway * w1, Space.World);
                Pose(_neck, _rNeck, right, WeakNeck * w1 + cough);
                Sink();
            }
            else if (_amount > 0.01f)
            {
                Straighten(right);
                Sink(); // legs apart are shorter: without this the body floats at every step
            }
            else if (_sunk)
            {
                Straighten(right);
                _model.localPosition = new Vector3(_model.localPosition.x, _modelY, _model.localPosition.z);
                _sunk = false;
            }
        }

        private void Straighten(Vector3 right)
        {
            if (!_wasWeak) return;
            _wasWeak = false;
            Pose(_spineLow, _rSpineLow, right, 0f);
            Pose(_neck, _rNeck, right, 0f);
        }

        /// <summary>Bent knees lower the body: the standing foot stays on the floor.</summary>
        private void Sink()
        {
            if (_model == null || _footL == null || _footR == null) return;
            _model.localPosition = new Vector3(_model.localPosition.x, _modelY, _model.localPosition.z);
            _model.position += Vector3.up * (_restFoot - Foot());
            _sunk = true;
        }

        private void Arm(Transform upper, Quaternion upperRest, Transform lower, Quaternion lowerRest, ArmHold? hold, float swing)
        {
            Pose(upper, upperRest, transform.right, hold.HasValue ? hold.Value.Right : swing);
            if (hold.HasValue && upper != null) upper.Rotate(transform.forward, hold.Value.Forward, Space.World);
            if (hold.HasValue || Weak > 0f) Pose(lower, lowerRest, transform.right, hold.HasValue ? hold.Value.Elbow : -25f * Mathf.Clamp01(Weak));
        }

        private static void Pose(Transform bone, Quaternion rest, Vector3 axis, float degrees)
        {
            if (bone == null) return;
            bone.localRotation = rest;
            if (Mathf.Abs(degrees) > 0.01f) bone.Rotate(axis, degrees, Space.World);
        }
    }
}
