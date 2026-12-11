using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using EscapeFire.Core;

namespace EscapeFire.Interactions
{
    /// <summary>
    /// Bridges XRI 3.x grab/activate input to <see cref="FireExtinguisher"/>:
    /// Grip = hold, Trigger (activate) = spray, deactivate = stop.
    /// The safety pin is pulled via <see cref="PullPin"/> (wire it to the pin's XRSimpleInteractable selectEntered),
    /// or automatically on first trigger when <see cref="autoPullPinOnFirstTrigger"/> is set (Guided mode helper).
    /// </summary>
    [RequireComponent(typeof(FireExtinguisher))]
    [RequireComponent(typeof(XRGrabInteractable))]
    public class ExtinguisherXRBinding : MonoBehaviour
    {
        [SerializeField] private CircuitBreakerSwitch circuitBreaker;
        [SerializeField] private bool autoPullPinOnFirstTrigger = false;
        [Tooltip("Hangs on its wall bracket (kinematic) until first grabbed; physics only after the learner lets go.")]
        [SerializeField] private bool mountedOnWall = true;

        [Header("Haptics & Weight")]
        [SerializeField] private float massKg = 6.0f;
        [SerializeField] private float sprayHapticAmplitude = 0.25f;
        [SerializeField] private float shockHapticAmplitude = 1.0f;
        [SerializeField] private float shockHapticDuration = 0.6f;

        private FireExtinguisher _extinguisher;
        private XRGrabInteractable _grab;
        private XRBaseInputInteractor _holder;
        private Rigidbody _body;

        public bool IsHeld => _grab != null && _grab.isSelected;
        public FireExtinguisher Extinguisher => _extinguisher;
        public float MassKg => massKg;

        private void Awake()
        {
            _extinguisher = GetComponent<FireExtinguisher>();
            _grab = GetComponent<XRGrabInteractable>();
            _body = GetComponent<Rigidbody>();
            if (_body != null && mountedOnWall)
            {
                _body.isKinematic = true; // stay on the bracket instead of dropping to the floor at Play
                _body.interpolation = RigidbodyInterpolation.Interpolate;
            }
            if (circuitBreaker == null) circuitBreaker = FindFirstObjectByType<CircuitBreakerSwitch>();
        }

        private void OnEnable()
        {
            _grab.selectEntered.AddListener(OnGrabbed);
            _grab.selectExited.AddListener(OnReleased);
            _grab.activated.AddListener(OnTriggerPressed);
            _grab.deactivated.AddListener(OnTriggerReleased);
        }

        private void OnDisable()
        {
            _grab.selectEntered.RemoveListener(OnGrabbed);
            _grab.selectExited.RemoveListener(OnReleased);
            _grab.activated.RemoveListener(OnTriggerPressed);
            _grab.deactivated.RemoveListener(OnTriggerReleased);
            _extinguisher.StopSpray();
        }

        /// <summary>Hook for the safety pin interactable (UnityEvent friendly).</summary>
        public void PullPin()
        {
            _extinguisher.PullSafetyPin();
        }

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            _holder = args.interactorObject as XRBaseInputInteractor;
            if (massKg >= 3f)
                HandHaptics.Trigger(_holder, HapticEvent.HeavyLift);
            ApplyWeight();
        }

        private void OnReleased(SelectExitEventArgs args)
        {
            _extinguisher.StopSpray();
            _holder = null;
            RestoreWeight();
            // XRI restores the pre-grab kinematic state on release; once taken off the wall it obeys gravity.
            // Still on its hook (never lifted): it keeps hanging there.
            var mount = GetComponent<ExtinguisherMount>();
            if (mount != null && mount.IsMounted) return;
            if (_body != null && mountedOnWall)
            {
                _body.isKinematic = false;
                _body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }
        }

        // weight: a heavy bottle trails the hand and turns slowly (XRI target smoothing scaled by 1/sqrt(mass))
        private bool _weightApplied, _prevSmoothPos, _prevSmoothRot;
        private float _prevSmoothPosAmount, _prevSmoothRotAmount;

        /// <summary>XRI smoothing amount (1/s) the held bottle follows the hand with: lower = heavier, more lag.</summary>
        public float FollowSharpness => LightFollowSharpness * HeavyObjectMath.MassFollowFactor(massKg);
        public const float LightFollowSharpness = 20f;

        private void ApplyWeight()
        {
            if (_weightApplied) return;
            _weightApplied = true;
            _prevSmoothPos = _grab.smoothPosition; _prevSmoothPosAmount = _grab.smoothPositionAmount;
            _prevSmoothRot = _grab.smoothRotation; _prevSmoothRotAmount = _grab.smoothRotationAmount;
            _grab.smoothPosition = true; _grab.smoothPositionAmount = FollowSharpness;
            _grab.smoothRotation = true; _grab.smoothRotationAmount = FollowSharpness;
        }

        private void RestoreWeight()
        {
            if (!_weightApplied) return;
            _weightApplied = false;
            _grab.smoothPosition = _prevSmoothPos; _grab.smoothPositionAmount = _prevSmoothPosAmount;
            _grab.smoothRotation = _prevSmoothRot; _grab.smoothRotationAmount = _prevSmoothRotAmount;
        }

                private void OnTriggerPressed(ActivateEventArgs args)
        {
            if (!_extinguisher.IsPinPulled && autoPullPinOnFirstTrigger && GameSession.Mode == TrainingMode.Guided)
            {
                _extinguisher.PullSafetyPin();
            }
        }

        private void OnTriggerReleased(DeactivateEventArgs args)
        {
            _extinguisher.StopSpray();
        }

        private float _nextHaptic;
        private float _nextEmptyHaptic;

        /// <summary>
        /// Squeeze (PASS): the lever is analog. Below the valve threshold nothing comes out; above it the flow follows
        /// how hard the learner squeezes. Releasing stops the discharge at once.
        /// </summary>
        private void Update()
        {
            if (_holder == null || !_grab.isSelected) return;
            float squeeze = _holder.activateInput.ReadValue();
            if (squeeze < Hazards.FireSuppressionModel.MinSqueeze)
            {
                if (_extinguisher.IsSpraying) _extinguisher.StopSpray();
                return;
            }
            if (_extinguisher.IsEmpty)
            {
                if (Time.time >= _nextEmptyHaptic)
                {
                    _nextEmptyHaptic = Time.time + 0.4f;
                    HandHaptics.Trigger(_holder, HapticEvent.EmptyExtinguisher);
                }
                return;
            }
            _extinguisher.Flow = squeeze;
            bool powerLive = circuitBreaker != null && circuitBreaker.IsPowerOn;
            bool wasSpraying = _extinguisher.IsSpraying;
            bool spraying = _extinguisher.TrySpray(powerLive);
            if (!spraying && !wasSpraying && _extinguisher.Type == ExtinguisherType.WaterFoam && powerLive)
                HandHaptics.Trigger(_holder, HapticEvent.ElectricShock);
            if (spraying && Time.time >= _nextHaptic)
            {
                _nextHaptic = Time.time + 0.1f;
                HandHaptics.Trigger(_holder, HapticEvent.Spray, squeeze);
            }
        }
    }
}
