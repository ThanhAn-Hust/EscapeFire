using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using EscapeFire.Player;

namespace EscapeFire.UI
{
    /// <summary>Keeps things that float in front of the eyes on this side of walls and furniture.</summary>
    public static class ViewSpace
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>
        /// Share (0..1) of the way from the head to <paramref name="target"/> that a flat panel of half size
        /// <paramref name="half"/> can go before any part of it touches something solid. Hands and things one can carry
        /// do not count.
        /// </summary>
        public static float Clear(Transform head, Vector3 target, Quaternion facing, Vector2 half, float gap = 0.08f)
        {
            float best = 1f;
            for (int ix = -2; ix <= 2; ix++)
            for (int iy = -1; iy <= 1; iy++)
            {
                Vector3 to = target + facing * new Vector3(half.x * ix / 2f, half.y * iy, 0f) - head.position;
                float length = to.magnitude;
                if (length < 1e-3f) continue;
                int n = Physics.RaycastNonAlloc(head.position, to / length, Hits, length + gap, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (Solid(Hits[i].collider)) best = Mathf.Min(best, Mathf.Max(0f, Hits[i].distance - gap) / length);
            }
            return best;
        }

        private static bool Solid(Collider c)
        {
            if (c.GetComponentInParent<XROrigin>() != null || c.GetComponentInParent<XRGrabInteractable>() != null) return false;
            return !c.name.StartsWith("EF_PhysicsHand");
        }
    }
}
