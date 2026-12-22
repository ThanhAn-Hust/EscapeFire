using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace EscapeFire.Interactions
{
    /// <summary>Something that answers the ray by itself, outside XRI's select: the ray turns yellow on it while it accepts.</summary>
    public interface IRayTarget
    {
        bool AcceptsRay { get; }
    }

    /// <summary>
    /// Working at a distance with the ray of the hand: point at a thing, grip to take it, turn the wrist or push the
    /// thumbstick left / right to turn it, up / down to bring it nearer or further (XRI's own far grab). Things you
    /// pick up can be taken this way with the headset too (headset playtest 16/12: reaching within 15 cm was too hard to
    /// guess). What you press or pull (call point, breaker, safety pin) still needs the hand: <see cref="NearOnlyFilter"/>.
    /// </summary>
    public class RayGrab : MonoBehaviour
    {
        /// <summary>The XR Interaction Simulator plays the game: its ray may press buttons too.</summary>
        public static bool SimulatorPlaying
        {
            get
            {
                var sim = XRInteractionSimulator.instance;
                return sim != null && sim.isActiveAndEnabled;
            }
        }

        private NearFarInteractor _hand;
        private XRGrabInteractable _changed;
        private bool _wasFar;

        /// <summary>May a ray work on this from afar? Things to pick up: always. The rest: only in the simulator.</summary>
        public static bool WorksOn(IXRInteractable interactable) => interactable is XRGrabInteractable || SimulatorPlaying;

        /// <summary>The thing this hand holds at the end of its ray, or null.</summary>
        public XRBaseInteractable Held =>
            _hand != null && _hand.hasSelection && _hand.selectionRegion.Value == NearFarInteractor.Region.Far
                ? _hand.firstInteractableSelected as XRBaseInteractable : null;

        /// <summary>Where the ray really ends, and whether the hand can use what is there.</summary>
        public bool TryGetRay(out Vector3 end, out bool onSomething, out bool usable)
        {
            end = default; onSomething = usable = false;
            if (_hand == null) return false;
            var held = Held;
            if (held != null)
            {
                end = held.GetAttachTransform(_hand).position;
                return onSomething = usable = true;
            }
            onSomething = _hand.TryGetCurveEndPoint(out end) != EndPointType.None;
            if (!onSomething) end = _hand.curveOrigin.position + _hand.curveOrigin.forward * 2.5f;
            usable = _hand.hasHover || (_hand.TryGetCurrentUIRaycastResult(out var ui) && ui.gameObject != null &&
                                        ui.gameObject.GetComponentInParent<Selectable>() != null) || OnRayTarget();
            return true;
        }

        private bool OnRayTarget()
        {
            var o = _hand.curveOrigin;
            return Physics.Raycast(o.position, o.forward, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore) &&
                   hit.collider.GetComponentInParent<IRayTarget>() is IRayTarget target && target.AcceptsRay;
        }

        // Pulled all the way into the hand: from here on it is held like a thing taken by hand (an extinguisher by its handle).
        private void Update()
        {
            // the ray swept over it first, then the hand got there: taken by hand, the usual grip
            if (_changed != null && !_changed.isSelected && Near(_changed)) Restore();
            if (Held != null) _wasFar = true; // XRI knows the region only a frame after the grip
            else if (_wasFar && _changed != null && ReferenceEquals(_hand.firstInteractableSelected, _changed))
            {
                var grab = _changed;
                Restore();
                // XRI measures the grip once, when the thing is taken: measure again, now from its handle
                foreach (var t in grab.GetComponents<XRGeneralGrabTransformer>()) t.OnGrab(grab);
            }
        }

        private void Awake()
        {
            _hand = GetComponent<NearFarInteractor>();
            // by default a 0.1 s push of the stick lets the thing drift on for ~40 cm: nobody can set it down exactly
            if (_hand.interactionAttachController is InteractionAttachController attach) attach.useMomentum = false;
        }

        private void OnEnable()
        {
            _hand.hoverEntered.AddListener(OnHover);
            _hand.hoverExited.AddListener(OnHoverEnd);
            _hand.selectExited.AddListener(OnRelease);
        }

        private void OnDisable()
        {
            _hand.hoverEntered.RemoveListener(OnHover);
            _hand.hoverExited.RemoveListener(OnHoverEnd);
            _hand.selectExited.RemoveListener(OnRelease);
        }

        // A thing taken with the ray keeps the way it stands instead of snapping to the hand's rotation.
        private void OnHover(HoverEnterEventArgs args)
        {
            if (!(args.interactableObject is XRGrabInteractable grab) || grab.useDynamicAttach || grab.isSelected) return;
            if (Near(grab)) return; // taken by hand: the usual grip
            Restore();
            _changed = grab;
            grab.useDynamicAttach = grab.matchAttachPosition = grab.matchAttachRotation = true;
        }

        private bool Near(XRGrabInteractable grab)
        {
            var filter = grab.GetComponent<NearOnlyFilter>();
            return filter == null || filter.InReach(_hand, grab);
        }

        private void OnHoverEnd(HoverExitEventArgs args)
        {
            if (_changed != null && ReferenceEquals(args.interactableObject, _changed) && !_changed.isSelected) Restore();
        }

        private void OnRelease(SelectExitEventArgs args)
        {
            if (_changed != null && ReferenceEquals(args.interactableObject, _changed)) Restore();
        }

        private void Restore()
        {
            if (_changed != null) _changed.useDynamicAttach = false;
            _changed = null;
            _wasFar = false;
        }
    }
}
