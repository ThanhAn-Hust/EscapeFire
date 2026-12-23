using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using EscapeFire.Interactions;

namespace EscapeFire.Player
{
    /// <summary>
    /// PD-controlled Rigidbody hand that follows the tracked controller, stops at walls/furniture/doors,
    /// renders a translucent ghost hand at the real controller pose when separated > 3 cm, and teleports
    /// back if snagged > 30 cm away. Compatible with XRI NearFarInteractor.
    /// </summary>
    public class PhysicsHand : MonoBehaviour
    {
        private sealed class CollisionRelay : MonoBehaviour
        {
            public PhysicsHand Owner;

            private void OnCollisionStay(Collision collision)
            {
                if (Owner != null) Owner.HandleCollision(collision);
            }

            private void OnCollisionEnter(Collision collision)
            {
                if (Owner != null)
                {
                    Owner.HandleCollision(collision);
                    Owner.TriggerWallTouchHaptic();
                }
            }
        }

        private PhysicsHandParams _params = PhysicsHandParams.Default;
        private PhysicsHandTracker _tracker;
        private GameObject _bodyGo;
        private Rigidbody _rb;
        private SphereCollider _collider;
        private GameObject _visualGo;
        private GameObject _ghostGo;
        private Renderer[] _ghostRenderers;
        private Material _ghostMat;
        private Vector3 _localOffset;
        private Vector3 _localEuler;
        private bool _initialized;

        private Vector3 _rawTarget;
        private Vector3 _filteredTarget;
        private Quaternion _targetRot;
        private float _nextWallHaptic = -100f;
        private float _lastContact = -100f;
        private const float ContactSpeed = 1.2f;

        private NearFarInteractor _interactor;
        private XRGrabInteractable _heldGrab;
        private XRBaseInteractable.MovementType _prevMovementType;
        private ExtinguisherMount _pendingMount;
        private readonly List<Collider> _ignoredGrabColliders = new List<Collider>();

        public Rigidbody Body => _rb;
        public SphereCollider Collider => _collider;
        public GameObject Visual => _visualGo;
        public GameObject GhostVisual => _ghostGo;
        public bool IsGhostVisible { get; private set; }
        public float Separation { get; private set; }
        public Vector3 RawTargetPosition => _rawTarget;
        public Vector3 FilteredTargetPosition => _filteredTarget;
        public bool IsLeft { get; private set; }

        private void Awake()
        {
            if (Time.fixedDeltaTime > (1f / 72f) + 1e-4f)
                Time.fixedDeltaTime = 1f / 72f;
        }

        public void Initialize(GameObject visualInstance, GameObject ghostPrefab, bool isLeft, Vector3 localOffset, Vector3 localEuler)
        {
            if (_initialized) return;
            _initialized = true;
            IsLeft = isLeft;
            _localOffset = localOffset;
            _localEuler = localEuler;
            _tracker = new PhysicsHandTracker(_params);

            _rawTarget = transform.TransformPoint(_localOffset);
            _targetRot = transform.rotation * Quaternion.Euler(_localEuler);
            _filteredTarget = _rawTarget;
            _tracker.Reset(_rawTarget);

            _bodyGo = new GameObject(isLeft ? "EF_PhysicsHand_Left" : "EF_PhysicsHand_Right");
            _bodyGo.transform.SetPositionAndRotation(_rawTarget, _targetRot);

            _rb = _bodyGo.AddComponent<Rigidbody>();
            _rb.useGravity = false;
            _rb.mass = 1.0f;
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0f;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;

            _collider = _bodyGo.AddComponent<SphereCollider>();
            _collider.radius = 0.035f;

            var relay = _bodyGo.AddComponent<CollisionRelay>();
            relay.Owner = this;

            _visualGo = visualInstance;
            if (_visualGo != null)
            {
                _visualGo.transform.SetParent(_bodyGo.transform, false);
                _visualGo.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            // Ignore collisions with XR Origin hierarchy (body/head/other rig colliders) and sibling PhysicsHands.
            var origin = GetComponentInParent<XROrigin>();
            if (origin != null)
            {
                foreach (var c in origin.GetComponentsInChildren<Collider>(true))
                    if (c != null && c != _collider) Physics.IgnoreCollision(_collider, c, true);
            }
            foreach (var other in FindObjectsByType<PhysicsHand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (other != this && other._collider != null)
                    Physics.IgnoreCollision(_collider, other._collider, true);
            }

            if (ghostPrefab != null)
            {
                _ghostGo = Instantiate(ghostPrefab, transform);
                _ghostGo.name = isLeft ? "EF_GhostHand_Left" : "EF_GhostHand_Right";
                _ghostGo.transform.SetLocalPositionAndRotation(_localOffset, Quaternion.Euler(_localEuler));
                foreach (var c in _ghostGo.GetComponentsInChildren<Collider>(true))
                    Destroy(c);

                _ghostMat = CreateGhostMaterial();
                _ghostRenderers = _ghostGo.GetComponentsInChildren<Renderer>(true);
                foreach (var r in _ghostRenderers)
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = _ghostMat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.enabled = false;
                }
            }

            _interactor = GetComponentInChildren<NearFarInteractor>(true);
            if (_interactor != null)
            {
                _interactor.selectEntered.AddListener(OnSelectEntered);
                _interactor.selectExited.AddListener(OnSelectExited);
            }
        }

        private void FixedUpdate()
        {
            if (!_initialized || _rb == null) return;

            _rawTarget = transform.TransformPoint(_localOffset);
            _targetRot = transform.rotation * Quaternion.Euler(_localEuler);
            _filteredTarget = _tracker.FilterTarget(_rawTarget, Time.fixedDeltaTime);
            Separation = Vector3.Distance(_rb.position, _rawTarget);

            if (PhysicsHandMath.ShouldTeleport(_rb.position, _rawTarget, _params.TeleportDistance))
            {
                _rb.position = _rawTarget;
                _rb.rotation = _targetRot;
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                _tracker.Reset(_rawTarget);
                Separation = 0f;
            }
            else
            {
                // touching something: press on it gently instead of ramming it at full follow speed
                bool touching = Time.fixedTime - _lastContact < 0.05f;
                _rb.linearVelocity = PhysicsHandMath.FollowVelocity(_rb.position, _filteredTarget, Time.fixedDeltaTime, touching ? ContactSpeed : _params.MaxLinearSpeed);
                _rb.angularVelocity = PhysicsHandMath.FollowAngularVelocity(_rb.rotation, _targetRot, Time.fixedDeltaTime, _params.MaxAngularSpeed);
            }

            float alpha = PhysicsHandMath.GhostAlpha(_rb.position, _rawTarget, _params.GhostShowDistance, _params.GhostFullDistance, _params.GhostMaxAlpha);
            // the ghost says "your real hand is further in": only when something holds the hand back, not when it merely moves
            bool showGhost = alpha > 0.001f && Time.fixedTime - _lastContact < 0.25f;
            IsGhostVisible = showGhost;
            if (_ghostRenderers != null)
            {
                if (_ghostMat != null)
                {
                    var c = new Color(0.65f, 0.85f, 1f, alpha);
                    _ghostMat.SetColor("_BaseColor", c);
                }
                for (int i = 0; i < _ghostRenderers.Length; i++)
                {
                    if (_ghostRenderers[i] != null) _ghostRenderers[i].enabled = showGhost;
                }
            }
        }

        private void TriggerWallTouchHaptic()
        {
            if (Time.time < _nextWallHaptic) return;
            _nextWallHaptic = Time.time + 0.15f;
            HandHaptics.Trigger(_interactor, HapticEvent.WallTouch);
        }

        private void HandleCollision(Collision col)
        {
            if (col == null || col.collider == null || _rb == null) return;
            _lastContact = Time.fixedTime;
            Vector3 pushDir = _rawTarget - _rb.position;

            var pushBar = col.collider.GetComponentInParent<PushBarDoor>();
            if (pushBar != null)
                pushBar.ApplyPhysicalPush(_rb.position, _rawTarget);

            Vector3 contactPt = col.contactCount > 0 ? col.GetContact(0).point : col.collider.ClosestPoint(_rb.position);
            var hinge = col.collider.GetComponentInParent<HingeGrab>();
            if (hinge != null)
                hinge.ApplyPhysicalPush(contactPt, pushDir, Time.fixedDeltaTime);

            var exitDoor = col.collider.GetComponentInParent<ExitDoor>();
            if (exitDoor != null)
                exitDoor.ApplyPhysicalPush(contactPt, pushDir, Time.fixedDeltaTime);
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            HandHaptics.Trigger(_interactor, HapticEvent.Grab);
            if (!(args.interactableObject is XRBaseInteractable interactable) || _collider == null) return;

            _ignoredGrabColliders.Clear();
            foreach (var c in interactable.colliders)
            {
                if (c != null && c != _collider)
                {
                    Physics.IgnoreCollision(_collider, c, true);
                    _ignoredGrabColliders.Add(c);
                }
            }

            if (interactable is XRGrabInteractable grab)
            {
                var rb = grab.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    _heldGrab = grab;
                    _prevMovementType = grab.movementType;
                    var mount = grab.GetComponent<ExtinguisherMount>();
                    if (mount != null && mount.IsMounted)
                    {
                        _pendingMount = mount;
                        _pendingMount.OnDetached += EnableVelocityTrackingOnHeld;
                    }
                    else
                    {
                        EnableVelocityTrackingOnHeld();
                    }
                }
            }
        }

        private void EnableVelocityTrackingOnHeld()
        {
            if (_pendingMount != null)
            {
                _pendingMount.OnDetached -= EnableVelocityTrackingOnHeld;
                _pendingMount = null;
            }
            if (_heldGrab == null) return;
            _heldGrab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            var rb = _heldGrab.GetComponent<Rigidbody>();
            if (rb != null) rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            if (_pendingMount != null)
            {
                _pendingMount.OnDetached -= EnableVelocityTrackingOnHeld;
                _pendingMount = null;
            }
            if (_heldGrab != null && ReferenceEquals(args.interactableObject, _heldGrab))
            {
                _heldGrab.movementType = _prevMovementType;
                _heldGrab = null;
            }
            if (_collider != null)
            {
                for (int i = 0; i < _ignoredGrabColliders.Count; i++)
                {
                    var c = _ignoredGrabColliders[i];
                    if (c != null) Physics.IgnoreCollision(_collider, c, false);
                }
            }
            _ignoredGrabColliders.Clear();
        }

        private static Material CreateGhostMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader);
            m.SetFloat("_Surface", 1f); // Transparent
            m.SetFloat("_Blend", 0f);   // Alpha
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            m.SetColor("_BaseColor", new Color(0.65f, 0.85f, 1f, 0f));
            return m;
        }

        private void OnDestroy()
        {
            if (_interactor != null)
            {
                _interactor.selectEntered.RemoveListener(OnSelectEntered);
                _interactor.selectExited.RemoveListener(OnSelectExited);
            }
            if (_pendingMount != null)
                _pendingMount.OnDetached -= EnableVelocityTrackingOnHeld;
            if (_bodyGo != null)
                Destroy(_bodyGo);
            if (_ghostMat != null)
                Destroy(_ghostMat);
        }
    }
}
