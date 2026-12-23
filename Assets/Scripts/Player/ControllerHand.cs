using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using EscapeFire.Interactions;

namespace EscapeFire.Player
{
    /// <summary>
    /// Shows a human hand instead of the controller model (plan Phần B.0-7/B.2). Fingers curl with the
    /// controller (Grip / Trigger) and wrap procedurally around held or touched objects by probing along each
    /// finger's curling arc so fingertips stop at the surface instead of penetrating.
    /// </summary>
    public class ControllerHand : MonoBehaviour
    {
        private sealed class FingerChain
        {
            public string Name;
            public bool IsIndex;
            public bool IsThumb;
            public readonly List<(Transform bone, Quaternion rest)> Bones = new List<(Transform, Quaternion)>();
            public Transform Tip;
            public float LastCurlDegrees;
        }

        private static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Little" };

        [SerializeField] private GameObject handModelPrefab;
        [SerializeField] private bool isLeft;
        [SerializeField] private InputActionProperty gripValue;
        [SerializeField] private InputActionProperty triggerValue;
        [Tooltip("Model offset so the palm sits around the controller grip.")]
        [SerializeField] private Vector3 localOffset = new Vector3(0f, -0.02f, -0.06f);
        [SerializeField] private Vector3 localEuler = new Vector3(0f, 0f, 0f);
        [SerializeField] private LayerMask blockingLayers = 1; // Default (walls, furniture, interactables)
        [SerializeField] private float maxCurlDegrees = 75f;
        [Tooltip("Flexion direction around the joint X axis (OpenXR hand joints).")]
        [SerializeField] private float curlSign = 1f;

        private Transform _visual;
        private Transform _pokePoint;
        private LineRenderer _pointerRay;
        private RayGrab _rayGrab;
        private Material _pointerRayMat;
        private Transform _pointerDot;
        private Renderer _pointerDotRenderer;
        private MaterialPropertyBlock _dotColor;
        private readonly FingerChain[] _chains = new FingerChain[5];
        private readonly HashSet<Collider> _ignoredColliders = new HashSet<Collider>();
        private readonly HashSet<Collider> _initialOverlaps = new HashSet<Collider>();
        private readonly Collider[] _probeHits = new Collider[12];

        public float Grip { get; private set; }
        public float Trigger { get; private set; }
        public PhysicsHand PhysicsHand { get; private set; }

        public void Configure(GameObject prefab, bool left, InputActionProperty grip, InputActionProperty trigger)
        {
            handModelPrefab = prefab;
            isLeft = left;
            gripValue = grip;
            triggerValue = trigger;
        }

        public float GetFingerCurlDegrees(int fingerIndex) =>
            fingerIndex >= 0 && fingerIndex < _chains.Length && _chains[fingerIndex] != null
                ? _chains[fingerIndex].LastCurlDegrees
                : 0f;

        /// <summary>Tip of the index finger as drawn; buttons are pressed with it.</summary>
        public Transform IndexTip => _chains[1]?.Tip;

        public Vector3[] GetFingertipWorldPositions()
        {
            var pts = new Vector3[_chains.Length];
            for (int i = 0; i < _chains.Length; i++)
            {
                var c = _chains[i];
                if (c != null && c.Tip != null) pts[i] = c.Tip.position;
                else if (c != null && c.Bones.Count > 0) pts[i] = c.Bones[c.Bones.Count - 1].bone.position;
            }
            return pts;
        }

        private void Start()
        {
            // Hide the stock controller model (the hand replaces it); keep interactors and their visuals for rays.
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name.ToLowerInvariant();
                if (n.Contains("controller") || n.Contains("thumbstick") || n.Contains("trigger") || n.Contains("button") || n.Contains("grip")
                    || n.Contains("bumper") || n.Contains("touchpad") || n.Contains("pinch_pointer"))
                    r.enabled = false;
            }
            if (handModelPrefab == null) return;
            _visual = Instantiate(handModelPrefab, transform).transform;
            _visual.name = isLeft ? "EF_LeftHand" : "EF_RightHand";
            _visual.SetLocalPositionAndRotation(localOffset, Quaternion.Euler(localEuler));

            for (int i = 0; i < FingerNames.Length; i++)
            {
                _chains[i] = new FingerChain
                {
                    Name = FingerNames[i],
                    IsIndex = FingerNames[i] == "Index",
                    IsThumb = FingerNames[i] == "Thumb"
                };
            }

            foreach (var t in _visual.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                for (int i = 0; i < FingerNames.Length; i++)
                {
                    if (!n.Contains(FingerNames[i])) continue;
                    if (n.Contains("Tip")) _chains[i].Tip = t;
                    else if (n.Contains("Proximal") || n.Contains("Intermediate") || n.Contains("Distal"))
                        _chains[i].Bones.Add((t, t.localRotation));
                    break;
                }
            }

            foreach (var chain in _chains)
            {
                chain.Bones.Sort((a, b) => BoneOrder(a.bone.name).CompareTo(BoneOrder(b.bone.name)));
                if (chain.Tip == null && chain.Bones.Count > 0)
                    chain.Tip = chain.Bones[chain.Bones.Count - 1].bone;
            }

            // The press point must be the fingertip the learner sees: the rig's own point sits ~7 cm from it (measured
            // 16/12 after the first headset session), so touching a button with the visible finger did nothing.
            var poke = GetComponentInChildren<XRPokeInteractor>(true);
            if (poke != null && _chains[1].Tip != null) _pokePoint = poke.attachTransform;

            gripValue.action?.Enable();
            triggerValue.action?.Enable();

            PhysicsHand = GetComponent<PhysicsHand>();
            if (PhysicsHand == null) PhysicsHand = gameObject.AddComponent<PhysicsHand>();
            PhysicsHand.Initialize(_visual.gameObject, handModelPrefab, isLeft, localOffset, localEuler);

            var origin = GetComponentInParent<XROrigin>();
            if (origin != null)
            {
                foreach (var c in origin.GetComponentsInChildren<Collider>(true))
                    if (c != null) _ignoredColliders.Add(c);
            }
            if (PhysicsHand.Collider != null) _ignoredColliders.Add(PhysicsHand.Collider);
            SetupPointerRay();
        }

        private void SetupPointerRay()
        {
            var interactor = GetComponentInChildren<NearFarInteractor>(true);
            if (interactor != null) _rayGrab = interactor.gameObject.AddComponent<RayGrab>();
            var rayGo = new GameObject(isLeft ? "EF_LeftRay" : "EF_RightRay");
            rayGo.transform.SetParent(_visual, false);
            _pointerRay = rayGo.AddComponent<LineRenderer>();
            _pointerRay.useWorldSpace = true;
            _pointerRay.positionCount = 2;
            _pointerRay.startWidth = 0.006f;
            _pointerRay.endWidth = 0.004f;
            _pointerRay.numCapVertices = 4;
            _pointerRay.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _pointerRay.receiveShadows = false;
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                _pointerRayMat = new Material(shader);
                _pointerRay.sharedMaterial = _pointerRayMat;
            }
            // a dot where the ray lands, so the learner sees what it points at
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "EF_RayDot";
            Destroy(dot.GetComponent<Collider>());
            _pointerDot = dot.transform;
            _pointerDot.SetParent(rayGo.transform, false);
            _pointerDotRenderer = dot.GetComponent<Renderer>();
            _pointerDotRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _pointerDotRenderer.receiveShadows = false;
            if (_pointerRayMat != null) _pointerDotRenderer.sharedMaterial = _pointerRayMat;
            _dotColor = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            if (_pointerRayMat != null) Destroy(_pointerRayMat);
        }

        private static int BoneOrder(string name)
        {
            if (name.Contains("Proximal")) return 0;
            if (name.Contains("Intermediate")) return 1;
            if (name.Contains("Distal")) return 2;
            return 3;
        }

        private void LateUpdate()
        {
            Grip = gripValue.action != null ? gripValue.action.ReadValue<float>() : 0f;
            Trigger = triggerValue.action != null ? triggerValue.action.ReadValue<float>() : 0f;
            if (_visual == null) return;

            for (int i = 0; i < _chains.Length; i++)
            {
                var chain = _chains[i];
                if (chain == null || chain.Bones.Count == 0) continue;

                float desired = FingerCurlMath.ComputeDesiredCurl(chain.IsIndex, chain.IsThumb, Grip, Trigger);
                float contactFrac = 1f;

                if (desired > 0.05f && chain.Tip != null)
                {
                    // Record any oversized grab-zone colliders the fingertip already starts inside at rest (0 deg),
                    // so fingers still curl instead of freezing at 0 deg.
                    ApplyChainCurl(chain, 0f);
                    _initialOverlaps.Clear();
                    int initCount = Physics.OverlapSphereNonAlloc(chain.Tip.position, 0.005f, _probeHits, blockingLayers, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < initCount; k++)
                    {
                        if (_probeHits[k] != null) _initialOverlaps.Add(_probeHits[k]);
                    }

                    float prevClear = 0f;
                    const int steps = 8;
                    for (int s = 1; s <= steps; s++)
                    {
                        float frac = desired * (s / (float)steps);
                        ApplyChainCurl(chain, frac * maxCurlDegrees);
                        if (HitsSolidSurface(chain.Tip.position))
                        {
                            contactFrac = prevClear;
                            break;
                        }
                        prevClear = frac;
                    }
                }

                float finalDeg = FingerCurlMath.ResolveContactCurl(desired, contactFrac, maxCurlDegrees);
                chain.LastCurlDegrees = finalDeg;
                ApplyChainCurl(chain, finalDeg);
            }
            if (_pokePoint != null) _pokePoint.position = _chains[1].Tip.position;
            UpdatePointerRay();
        }

        private void UpdatePointerRay()
        {
            if (_pointerRay == null || _visual == null) return;
            // draw the ray that really selects (yellow = grip takes it / trigger clicks it), also while it holds and turns a thing
            if (_rayGrab != null && (Grip <= 0.5f || _rayGrab.Held != null) && _rayGrab.TryGetRay(out Vector3 end, out bool onSomething, out bool usable))
            {
                DrawRay(_visual.position + _visual.forward * 0.08f, end, onSomething, usable);
                return;
            }
            _pointerRay.enabled = false;
            _pointerDotRenderer.enabled = false;
        }

        private void DrawRay(Vector3 from, Vector3 to, bool hitObj, bool isInteractable)
        {
            if (IndexTip != null) from = IndexTip.position; // out of the finger the learner sees, not the air above it
            _pointerRay.enabled = true;
            _pointerRay.SetPosition(0, from);
            _pointerRay.SetPosition(1, to);
            Color c0 = isInteractable ? new Color(1f, 0.72f, 0.1f, 1f) : new Color(0.25f, 0.7f, 1f, 0.95f);
            Color c1 = isInteractable ? new Color(1f, 0.72f, 0.1f, 0.8f) : new Color(0.25f, 0.7f, 1f, 0.4f);
            _pointerRay.startColor = c0;
            _pointerRay.endColor = c1;
            _pointerDotRenderer.enabled = hitObj;
            if (!hitObj) return;
            _pointerDot.position = to;
            _pointerDot.localScale = Vector3.one * Mathf.Lerp(0.012f, 0.035f, Vector3.Distance(from, to) / 4.5f);
            _dotColor.SetColor("_Color", c0);
            _pointerDotRenderer.SetPropertyBlock(_dotColor);
        }

        private void ApplyChainCurl(FingerChain chain, float degrees)
        {
            Quaternion delta = Quaternion.Euler(curlSign * degrees, 0f, 0f);
            for (int j = 0; j < chain.Bones.Count; j++)
            {
                var (bone, rest) = chain.Bones[j];
                bone.localRotation = rest * delta;
            }
        }

        private bool HitsSolidSurface(Vector3 pos)
        {
            int count = Physics.OverlapSphereNonAlloc(pos, 0.005f, _probeHits, blockingLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = _probeHits[i];
                if (c != null && !_ignoredColliders.Contains(c) && !_initialOverlaps.Contains(c))
                    return true;
            }
            return false;
        }
    }
}
