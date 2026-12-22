using UnityEngine;

namespace EscapeFire.NPC
{
    /// <summary>
    /// Puts a character's shoes on the floor. The models were placed by their import bounds, which reach lower than the
    /// shoes, so Hoa and Minh hovered 26 cm above the floor (headset playtest 16/12).
    /// </summary>
    public static class NpcGround
    {
        /// <summary>Height of the lowest visible point of the character's skin, in world space.</summary>
        public static bool LowestPoint(Transform character, out float y)
        {
            y = float.MaxValue;
            var mesh = new Mesh();
            foreach (var r in character.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || r.sharedMesh == null) continue;
                r.BakeMesh(mesh, true);
                foreach (var v in mesh.vertices) y = Mathf.Min(y, r.transform.TransformPoint(v).y);
            }
            Object.Destroy(mesh);
            return y < float.MaxValue;
        }

        /// <summary>Moves <paramref name="visual"/> up or down so it stands at the height of <paramref name="root"/> (the floor).</summary>
        public static void Snap(Transform root, Transform visual)
        {
            if (visual == null || visual == root || !LowestPoint(visual, out float y)) return;
            visual.position += Vector3.up * (root.position.y - y);
        }
    }
}
