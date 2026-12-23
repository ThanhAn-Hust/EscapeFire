using Unity.XR.CoreUtils;
using UnityEngine;
using EscapeFire.Core;
using EscapeFire.Interactions;

namespace EscapeFire.Player
{
    /// <summary>
    /// Hand-over-hand crawling locomotion under smoke (section 2.5): when crouched low and a hand touches near
    /// the floor with grip held, pulling backward propels the XR Origin forward without using the thumbstick.
    /// </summary>
    public class HandCrawlLocomotion : MonoBehaviour
    {
        private XROrigin _origin;
        private CharacterController _cc;
        private Transform _head;
        private ControllerHand _left;
        private ControllerHand _right;

        private bool _leftPulling;
        private bool _rightPulling;
        private Vector3 _prevLeftLocal;
        private Vector3 _prevRightLocal;

        public bool IsCrawling { get; private set; }
        public float TotalCrawlDistance { get; private set; }

        private void Awake()
        {
            _origin = GetComponent<XROrigin>();
            _cc = GetComponent<CharacterController>();
            if (_origin != null && _origin.Camera != null) _head = _origin.Camera.transform;
        }

        private void FindHandsIfNeeded()
        {
            if (_left != null && _right != null) return;
            foreach (var h in GetComponentsInChildren<ControllerHand>(true))
            {
                if (h.PhysicsHand != null && h.PhysicsHand.IsLeft) _left = h;
                else if (h.PhysicsHand != null && !h.PhysicsHand.IsLeft) _right = h;
                else if (h.name.StartsWith("Left")) _left = h;
                else if (h.name.StartsWith("Right")) _right = h;
            }
        }

        private void Update()
        {
            FindHandsIfNeeded();
            if (_head == null) return;

            float floorY = transform.position.y;
            float headHeight = _head.position.y - floorY;

            Vector3 totalMove = Vector3.zero;
            bool leftActive = StepHand(_left, floorY, headHeight, ref _leftPulling, ref _prevLeftLocal, ref totalMove);
            bool rightActive = StepHand(_right, floorY, headHeight, ref _rightPulling, ref _prevRightLocal, ref totalMove);
            IsCrawling = leftActive || rightActive;

            if (totalMove.sqrMagnitude > 1e-8f)
            {
                Vector3 worldMove = transform.TransformDirection(totalMove);
                worldMove.y = 0f;
                if (_cc != null && _cc.enabled) _cc.Move(worldMove);
                else transform.position += worldMove;
                TotalCrawlDistance += worldMove.magnitude;
            }
        }

        /// <summary>
        /// A hand gripping something low is not pulling on the floor: an object held by XRI, an unconscious victim held
        /// under the arms or rolled onto his side, a weak victim supported by the arm.
        /// </summary>
        private static bool HandBusy(ControllerHand hand)
        {
            var interactor = hand.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>();
            if (interactor != null && interactor.hasSelection) return true;
            foreach (var v in EscapeFire.NPC.VictimBody.All) if (v.IsHandled) return true;
            foreach (var g in FindObjectsByType<EscapeFire.NPC.EscortGrip>(FindObjectsSortMode.None)) if (g.IsSupported) return true;
            return false;
        }

                private bool StepHand(ControllerHand hand, float floorY, float headHeight, ref bool pulling, ref Vector3 prevLocal, ref Vector3 totalMove)
        {
            if (hand == null) { pulling = false; return false; }
            // The tracked controller, not the physics hand: the physics hand is a world-space body that lags behind
            // the rig, so after each crawl step it would seem to move backwards and push the rig on by itself.
            Vector3 worldPos = hand.transform.position;
            float handHeight = worldPos.y - floorY;
            bool can = !HandBusy(hand) && HandCrawlMath.CanCrawl(headHeight, GameSession.CalibratedHeight, handHeight, hand.Grip >= 0.5f);
            Vector3 localPos = transform.InverseTransformPoint(worldPos);

            if (!can)
            {
                pulling = false;
                return false;
            }

            if (!pulling)
            {
                pulling = true;
                prevLocal = localPos;
                return true;
            }

            Vector3 delta = HandCrawlMath.ComputePullDelta(prevLocal, localPos);
            prevLocal = localPos;
            totalMove += delta;
            return true;
        }
    }
}
