using System.Collections.Generic;
using UnityEngine;

namespace EscapeFire.NPC
{
    /// <summary>
    /// Limp limbs for an unconscious person (the "ragdoll" look of Nam while he is dragged): head, arms and legs hang
    /// from the body like pendulums. Each bone's tip has inertia, a weak spring back to its pose and gravity, is kept
    /// within an angle of its pose and is kept above the floor. So when the rescuer starts or stops, turns or lifts the
    /// chest, the head lolls back, the arms swing and drag on the floor and the heels trail.
    /// Procedural (position-based, per bone), not physics joints: joint ragdolls under a body that the hands move
    /// kinematically jitter and can explode in VR, and the body's collision is already checked by
    /// <see cref="VictimBody"/>. Visual only: scoring uses the body's own points, never these bones.
    /// </summary>
    public class LimpBody : MonoBehaviour
    {
        private sealed class Link
        {
            public Transform Bone, Child;
            public Quaternion Rest, First, Goal;
            public float Length, MaxAngle, Stiffness, Gravity;
            public Vector3 Tip, Vel;
            public bool Init;
        }

        [SerializeField] private float damping = 5f;
        [SerializeField] private float floorClearance = 0.04f;

        private readonly List<Link> _links = new List<Link>();
        private Transform _floor;

        /// <summary>Largest swing of any limb from its pose this frame (degrees), for tests and tuning.</summary>
        public float MaxSwing { get; private set; }
        public int LinkCount => _links.Count;

        /// <summary><paramref name="floorReference"/>: a transform on the floor under the body (its y is the floor).</summary>
        public void Configure(Transform floorReference) => _floor = floorReference;

        private void Awake()
        {
            var anim = GetComponentInChildren<Animator>();
            if (anim == null || anim.avatar == null || !anim.avatar.isHuman) return;
            // parents before children; (bone, child, max angle, stiffness, gravity)
            Add(anim, HumanBodyBones.Neck, HumanBodyBones.Head, 35f, 40f, 5f);
            Add(anim, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 60f, 18f, 7f);
            Add(anim, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 60f, 18f, 7f);
            Add(anim, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 45f, 22f, 6f);
            Add(anim, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 45f, 22f, 6f);
            Add(anim, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 22f, 45f, 3f);
            Add(anim, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 22f, 45f, 3f);
            Add(anim, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 18f, 50f, 3f);
            Add(anim, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 18f, 50f, 3f);
        }

        private void Add(Animator anim, HumanBodyBones bone, HumanBodyBones child, float maxAngle, float stiffness, float gravity)
        {
            var b = anim.GetBoneTransform(bone);
            if (b == null) return;
            Transform c = child == HumanBodyBones.LastBone ? null : anim.GetBoneTransform(child);
            float length = c != null ? Vector3.Distance(b.position, c.position) : 0.18f; // head: about its own height
            if (length < 0.02f) return;
            _links.Add(new Link { Bone = b, Child = c, Rest = b.localRotation, First = b.localRotation, Goal = b.localRotation, Length = length, MaxAngle = maxAngle, Stiffness = stiffness, Gravity = gravity });
        }

        /// <summary>
        /// Lying on the side (recovery position): the upper knee drawn up so he cannot roll back, the upper arm bent in
        /// front of the face, the lower arm out. <paramref name="onLeft"/>: he lies on his left side.
        /// </summary>
        public void RecoveryPosition(bool onLeft)
        {
            var anim = GetComponentInChildren<Animator>();
            if (anim == null) return;
            Vector3 right = anim.transform.right;
            Turn(anim, onLeft ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg, right, -72f);
            Turn(anim, onLeft ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg, right, 80f);
            Turn(anim, onLeft ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm, right, -78f);
            Turn(anim, onLeft ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm, right, -95f);
            Turn(anim, onLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, right, -80f);
            Turn(anim, HumanBodyBones.Neck, right, -10f); // head tilted back: the airway stays open
        }

        /// <summary>Straight on the back again, arms along the body (on the stretcher).</summary>
        public void Straighten()
        {
            foreach (var l in _links) l.Goal = l.First;
        }

        private void Turn(Animator anim, HumanBodyBones bone, Vector3 axis, float degrees)
        {
            var b = anim.GetBoneTransform(bone);
            foreach (var l in _links)
                if (l.Bone == b)
                    l.Goal = Quaternion.Inverse(b.parent.rotation) * (Quaternion.AngleAxis(degrees, axis) * (b.parent.rotation * l.First));
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (dt <= 0f) return;
            float floorY = _floor != null ? _floor.position.y : float.NegativeInfinity;
            float maxSwing = 0f;
            foreach (var l in _links)
            {
                l.Rest = Quaternion.RotateTowards(l.Rest, l.Goal, 110f * dt);
                l.Bone.localRotation = l.Rest; // the pose under wherever the body is now
                Vector3 origin = l.Bone.position;
                Vector3 restDir = l.Child != null ? (l.Child.position - origin).normalized : l.Bone.up;
                Vector3 restTip = origin + restDir * l.Length;
                if (!l.Init) { l.Tip = restTip; l.Vel = Vector3.zero; l.Init = true; }

                Vector3 before = l.Tip;
                Vector3 acc = (restTip - l.Tip) * l.Stiffness + Vector3.down * l.Gravity - l.Vel * damping;
                l.Vel += acc * dt;
                Vector3 tip = l.Tip + l.Vel * dt;

                Vector3 dir = tip - origin;
                dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : restDir;
                float angle = Vector3.Angle(restDir, dir);
                if (angle > l.MaxAngle) dir = Vector3.Slerp(restDir, dir, l.MaxAngle / angle);
                tip = origin + dir * l.Length;
                float floor = Mathf.Min(floorY + floorClearance, origin.y);
                if (tip.y < floor)
                {
                    tip.y = floor;
                    dir = (tip - origin).normalized;
                    tip = origin + dir * l.Length;
                }
                l.Tip = tip;
                l.Vel = (tip - before) / dt; // position-based: the constraints also take the velocity they removed
                l.Bone.rotation = Quaternion.FromToRotation(restDir, dir) * l.Bone.rotation;
                maxSwing = Mathf.Max(maxSwing, Vector3.Angle(restDir, dir));
            }
            MaxSwing = maxSwing;
        }
    }
}
