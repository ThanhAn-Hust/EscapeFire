using System;
using UnityEngine;
using EscapeFire.Core;

namespace EscapeFire.Player
{
    /// <summary>
    /// Monitors VR Headset height relative to floor to detect crouching.
    /// Used for smoke avoidance mechanics in PCCC training.
    /// </summary>
    public class VRHeightDetector : MonoBehaviour
    {
        [Header("Height Threshold Settings")]
        [Tooltip("Threshold height in meters. Below this height, the player is considered crouching.")]
        [SerializeField] private float crouchThresholdHeight = 1.2f;

        [Tooltip("Transform of the VR Headset (Main Camera).")]
        [SerializeField] private Transform headTransform;

        public float CrouchThresholdHeight 
        { 
            get => crouchThresholdHeight; 
            set => crouchThresholdHeight = value; 
        }

        /// <summary>0.7 × calibrated H₀ when calibrated, otherwise the Inspector fallback.</summary>
        public float EffectiveThreshold => CrouchRules.ComputeThreshold(GameSession.CalibratedHeight, crouchThresholdHeight);
        public Transform HeadTransform => headTransform;

        private Unity.XR.CoreUtils.XROrigin _origin;

        public bool IsCrouching { get; private set; }
        public float CurrentHeight { get; private set; }

        public event Action<bool> OnCrouchStateChanged;

        private void Start()
        {
            if (headTransform == null && Camera.main != null)
            {
                headTransform = Camera.main.transform;
            }
        }

        private void Update()
        {
            if (headTransform != null)
            {
                // height above the play-space floor. The camera's local height misses the rig's camera offset when the
                // device reports no floor (simulator): then a standing player counted as crouching all the time.
                if (_origin == null) _origin = headTransform.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
                UpdateHeight(_origin != null ? _origin.CameraInOriginSpaceHeight : headTransform.localPosition.y);
            }
        }

        public void UpdateHeight(float height)
        {
            CurrentHeight = height;
            bool newlyCrouching = height < EffectiveThreshold;

            if (newlyCrouching != IsCrouching)
            {
                IsCrouching = newlyCrouching;
                OnCrouchStateChanged?.Invoke(IsCrouching);
                EventBus<CrouchStateChangedEvent>.Publish(new CrouchStateChangedEvent(IsCrouching, height));
            }
        }
    }
}
