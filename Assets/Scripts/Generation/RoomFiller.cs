using System.Collections.Generic;
using UnityEngine;

namespace EscapeFire.Generation
{
    /// <summary>
    /// Set dressing of a generated room: things on the desks, windows and boards on the walls, plants and low cabinets
    /// along the edges, ceiling fittings. Purely visual (no colliders, never part of the layout or the scoring), kept
    /// away from the fire, the doors, the extinguishers and the people so nothing is mistaken for something to act on.
    /// </summary>
    public static class RoomFiller
    {
        private const float FireClear = 1.8f, DoorClear = 1.2f, GearClear = 0.9f;

        private sealed class Room
        {
            public ScenarioAssetLibrary Lib;
            public LayoutSolver.Layout Layout;
            public Transform Root;
            public System.Random Rng;
            public Vector2 Fire = new Vector2(999f, 999f);
            public readonly List<Bounds> Taken = new List<Bounds>();
            public readonly Dictionary<Color, Material> Mats = new Dictionary<Color, Material>();
        }

        public static Transform Dress(ScenarioAssetLibrary lib, LayoutSolver.Layout layout, Transform room,
            IReadOnlyList<GameObject> furniture, int seed)
        {
            if (lib == null) return null;
            var root = new GameObject("Filler").transform;
            root.SetParent(room, false);
            // its own random stream: dressing must not change where the layout put anything
            var r = new Room { Lib = lib, Layout = layout, Root = root, Rng = new System.Random(seed ^ 0x5f17) };
            for (int i = 0; i < layout.Items.Count && i < furniture.Count; i++)
            {
                if (layout.Items[i].IsFire) r.Fire = new Vector2(layout.Items[i].X, layout.Items[i].Z);
                if (furniture[i] != null) r.Taken.Add(BoundsOf(furniture[i]));
            }
            Desks(r, furniture);
            Walls(r);
            Floor(r);
            Ceiling(r);
            return root;
        }

        // ------------------------------------------------------------------ desks

        private static bool IsTable(string c) => c == "desk" || c == "computer_desk" || c == "table" ||
            c == "round_table" || c == "conference_table" || c == "drafting_table";

        private static void Desks(Room r, IReadOnlyList<GameObject> furniture)
        {
            if (r.Lib.fillerDesk.Length == 0) return;
            for (int i = 0; i < r.Layout.Items.Count && i < furniture.Count; i++)
            {
                var item = r.Layout.Items[i];
                var go = furniture[i];
                if (go == null || item.IsFire || !IsTable(item.Category) || Near(r.Fire, item.X, item.Z, FireClear)) continue;
                Quaternion q = Quaternion.Euler(0f, item.Yaw, 0f);
                var probes = AddProbes(go);
                var top = BoundsOf(go);
                int placed = 0;
                // the two ends of the top: the middle belongs to a computer
                foreach (float side in new[] { -0.33f, 0.33f })
                {
                    Vector3 at = new Vector3(item.X, top.max.y + 0.3f, item.Z) + q * Vector3.right * (item.W * side);
                    if (!Surface(probes, at, out var hit) || hit.y < 0.4f) continue;
                    var prop = Spawn(r, Pick(r, r.Lib.fillerDesk), q * Quaternion.Euler(0f, r.Rng.Next(-35, 36), 0f));
                    if (prop == null) continue;
                    // the pack draws mugs and books oversized
                    if (prop.name.Contains("Cup_") || prop.name.Contains("Book_")) prop.transform.localScale *= 0.6f;
                    SitOn(prop, hit);
                    if (!Resting(probes, prop, hit.y))
                    {
                        Object.Destroy(prop);
                        continue;
                    }
                    if (++placed == 2) break;
                }
                foreach (var p in probes) Object.Destroy(p);
            }
        }

        /// <summary>All four corners of the prop are over the top: nothing hangs in the air beside a table.</summary>
        private static bool Resting(List<MeshCollider> probes, GameObject prop, float y)
        {
            var b = BoundsOf(prop);
            foreach (float x in new[] { b.min.x, b.max.x })
                foreach (float z in new[] { b.min.z, b.max.z })
                    if (!Surface(probes, new Vector3(x, y + 0.3f, z), out var p) || Mathf.Abs(p.y - y) > 0.04f) return false;
            return true;
        }

        private static List<MeshCollider> AddProbes(GameObject go)
        {
            var added = new List<MeshCollider>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var c = mf.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = mf.sharedMesh;
                added.Add(c);
            }
            Physics.SyncTransforms();
            return added;
        }

        private static bool Surface(List<MeshCollider> probes, Vector3 from, out Vector3 point)
        {
            point = default;
            float best = float.MaxValue;
            foreach (var c in probes)
                if (c.Raycast(new Ray(from, Vector3.down), out var hit, 3f) && hit.distance < best)
                {
                    best = hit.distance;
                    point = hit.point;
                }
            return best < float.MaxValue;
        }

        // ------------------------------------------------------------------ walls

        private static void Walls(Room r)
        {
            float w = r.Layout.Width, d = r.Layout.Depth;
            foreach (var side in new[] { "north", "south", "east", "west" })
            {
                bool ns = side == "north" || side == "south";
                float len = ns ? w : d;
                Vector3 inward = side == "north" ? Vector3.back : side == "south" ? Vector3.forward : side == "east" ? Vector3.left : Vector3.right;
                float face = (ns ? d : w) / 2f;
                bool hasDoor = r.Layout.Exits.Exists(e => e.Kind == side);
                int slots = Mathf.Max(1, Mathf.FloorToInt((len - 1.2f) / 2.1f));
                for (int i = 0; i < slots; i++)
                {
                    float along = -len / 2f + 0.6f + (len - 1.2f) * (i + 0.5f) / slots;
                    Vector3 onWall = ns ? new Vector3(along, 0f, -inward.z * face) : new Vector3(-inward.x * face, 0f, along);
                    if (NearDoor(r, onWall.x, onWall.z, DoorClear) || Near(r.Fire, onWall.x, onWall.z, FireClear)) continue;
                    // the PCCC poster hangs in the middle of a wall without a door
                    if (!hasDoor && Mathf.Abs(along) < 1.4f) continue;
                    if (r.Layout.Extinguishers.Exists(x => Near(new Vector2(x.X, x.Z), onWall.x, onWall.z, GearClear))) continue;
                    if (i % 2 == 0) Window(r, onWall, inward);
                    else if (r.Lib.fillerWall.Length > 0) Hang(r, Pick(r, r.Lib.fillerWall), onWall + Vector3.up * 1.9f, inward);
                }
            }
        }

        /// <summary>A window with a sill and half-drawn blinds: bare walls read as a box, windows as a building.</summary>
        private static void Window(Room r, Vector3 onWall, Vector3 inward)
        {
            Quaternion q = Quaternion.LookRotation(inward);
            Vector3 c = onWall + Vector3.up * 1.85f + inward * 0.015f;
            var area = new Bounds(c, new Vector3(1.3f, 1.1f, 1.3f));
            if (Overlaps(r, area, 0f)) return;
            var frame = new Color(0.95f, 0.95f, 0.93f);
            Slab(r, "WindowGlass", c, q, new Vector3(1.2f, 1.0f, 0.01f), new Color(0.62f, 0.8f, 0.95f));
            foreach (float x in new[] { -0.62f, 0f, 0.62f })
                Slab(r, "WindowPost", c + q * new Vector3(x, 0f, 0.01f), q, new Vector3(0.05f, 1.06f, 0.025f), frame);
            Slab(r, "WindowHead", c + q * new Vector3(0f, 0.52f, 0.01f), q, new Vector3(1.3f, 0.06f, 0.03f), frame);
            Slab(r, "WindowSill", c + q * new Vector3(0f, -0.53f, 0.05f), q, new Vector3(1.38f, 0.05f, 0.11f), frame);
            int slats = 2 + r.Rng.Next(4);
            for (int i = 0; i < slats; i++)
                Slab(r, "Blind", c + q * new Vector3(0f, 0.44f - i * 0.09f, 0.025f), q, new Vector3(1.18f, 0.06f, 0.008f), new Color(0.85f, 0.82f, 0.72f));
        }

        private static void Hang(Room r, GameObject prefab, Vector3 at, Vector3 inward)
        {
            var go = Spawn(r, prefab, Quaternion.LookRotation(inward));
            if (go == null) return;
            if (go.name.Contains("CorkBoard")) go.transform.localScale *= 0.65f;
            go.transform.position = at;
            var b = BoundsOf(go);
            // pivots differ between models: centre it on the spot with its back just off the wall
            float depth = Mathf.Abs(Vector3.Dot(b.size, inward));
            Vector3 want = at + inward * (depth / 2f + 0.008f);
            go.transform.position += want - b.center;
            if (Overlaps(r, BoundsOf(go), 0f)) Object.Destroy(go);
        }

        // ------------------------------------------------------------------ floor and ceiling

        private static void Floor(Room r)
        {
            float w = r.Layout.Width, d = r.Layout.Depth;
            foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                if (r.Lib.fillerCorner.Length > 0)
                    Stand(r, Pick(r, r.Lib.fillerCorner), new Vector2(corner.x * (w / 2f - 0.35f), corner.y * (d / 2f - 0.35f)), Quaternion.Euler(0f, r.Rng.Next(360), 0f));
            Rugs(r);
            var edge = new List<GameObject>(r.Lib.fillerEdge);
            int placed = 0, want = Mathf.Clamp(Mathf.RoundToInt(w * d / 22f), 2, 7);
            for (int tries = 0; tries < 32 && placed < want && edge.Count > 0; tries++)
            {
                int side = r.Rng.Next(4);
                bool ns = side < 2;
                float len = ns ? w : d;
                float along = (float)(r.Rng.NextDouble() - 0.5) * (len - 2f);
                float sign = side % 2 == 0 ? 1f : -1f;
                // not in front of the poster in the middle of a wall without a door
                string wall = ns ? (sign > 0 ? "north" : "south") : (sign > 0 ? "east" : "west");
                if (Mathf.Abs(along) < 1.0f && !r.Layout.Exits.Exists(e => e.Kind == wall)) continue;
                var at = ns ? new Vector2(along, sign * (d / 2f - 0.28f)) : new Vector2(sign * (w / 2f - 0.28f), along);
                float yaw = ns ? (sign > 0 ? 180f : 0f) : (sign > 0 ? 270f : 90f);
                var model = Pick(r, edge.ToArray());
                if (!Stand(r, model, at, Quaternion.Euler(0f, yaw, 0f))) continue;
                placed++;
                if (model.name.Contains("WaterCooler")) edge.Remove(model); // one per room
            }
        }

        /// <summary>A flat rug or two keeps the floor of a large room from reading as empty.</summary>
        private static void Rugs(Room r)
        {
            float w = r.Layout.Width, d = r.Layout.Depth;
            if (r.Lib.fillerRug.Length == 0 || w * d < 60f) return;
            int placed = 0;
            for (int tries = 0; tries < 12 && placed < 2; tries++)
            {
                var at = new Vector2((float)(r.Rng.NextDouble() - 0.5) * (w - 3f), (float)(r.Rng.NextDouble() - 0.5) * (d - 3f));
                if (Near(r.Fire, at.x, at.y, 2.5f) || (placed > 0 && tries < 6)) continue;
                var go = Spawn(r, Pick(r, r.Lib.fillerRug), Quaternion.Euler(0f, 90f * r.Rng.Next(2), 0f));
                if (go == null) return;
                SitOn(go, new Vector3(at.x, 0.012f, at.y));
                placed++;
            }
        }

        private static bool Stand(Room r, GameObject prefab, Vector2 at, Quaternion rot)
        {
            if (Near(r.Fire, at.x, at.y, FireClear) || NearDoor(r, at.x, at.y, 1.5f)) return false;
            if (r.Layout.Extinguishers.Exists(x => Near(new Vector2(x.X, x.Z), at.x, at.y, GearClear))) return false;
            if (r.Layout.Npcs.Exists(n => Near(new Vector2(n.X, n.Z), at.x, at.y, 1.2f))) return false;
            if (Near(new Vector2(r.Layout.Start.X, r.Layout.Start.Z), at.x, at.y, 1.2f)) return false;
            var go = Spawn(r, prefab, rot);
            if (go == null) return false;
            SitOn(go, new Vector3(at.x, 0f, at.y));
            var b = BoundsOf(go);
            // too deep for the edge of a room (it would reach into the walkway), or on top of the furniture
            bool inside = b.min.x > -r.Layout.Width / 2f && b.max.x < r.Layout.Width / 2f && b.min.z > -r.Layout.Depth / 2f && b.max.z < r.Layout.Depth / 2f;
            if (!inside || Mathf.Min(b.size.x, b.size.z) > 0.8f || Overlaps(r, b, 0.1f))
            {
                Object.Destroy(go);
                return false;
            }
            r.Taken.Add(b);
            return true;
        }

        private static void Ceiling(Room r)
        {
            float w = r.Layout.Width, d = r.Layout.Depth, y = ScenarioBuilder.WallHeight - 0.06f;
            var white = new Color(0.9f, 0.9f, 0.88f);
            var dark = new Color(0.45f, 0.46f, 0.48f);
            foreach (float s in new[] { -1f, 1f })
            {
                Slab(r, "AirVent", new Vector3(s * w * 0.08f, y, -s * d * 0.3f), Quaternion.identity, new Vector3(0.6f, 0.04f, 0.6f), white);
                for (int i = -2; i <= 2; i++)
                    Slab(r, "AirVentSlat", new Vector3(s * w * 0.08f, y - 0.025f, -s * d * 0.3f + i * 0.1f), Quaternion.identity, new Vector3(0.5f, 0.012f, 0.03f), dark);
                Slab(r, "CableTray", new Vector3(s * (w / 2f - 0.5f), y - 0.06f, 0f), Quaternion.identity, new Vector3(0.18f, 0.06f, d - 0.6f), dark);
            }
        }

        // ------------------------------------------------------------------ helpers

        private static GameObject Pick(Room r, GameObject[] list) => list[r.Rng.Next(list.Length)];

        private static GameObject Spawn(Room r, GameObject prefab, Quaternion rot)
        {
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, Vector3.zero, rot, r.Root);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            return go;
        }

        private static void SitOn(GameObject go, Vector3 point)
        {
            go.transform.position = point;
            var b = BoundsOf(go);
            go.transform.position += new Vector3(point.x - b.center.x, point.y - b.min.y, point.z - b.center.z);
        }

        private static void Slab(Room r, string name, Vector3 pos, Quaternion rot, Vector3 size, Color colour)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(r.Root, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = size;
            var renderer = go.GetComponent<Renderer>();
            if (!r.Mats.TryGetValue(colour, out var m))
            {
                m = new Material(renderer.sharedMaterial) { color = colour };
                r.Mats[colour] = m;
            }
            renderer.sharedMaterial = m;
        }

        private static bool Near(Vector2 p, float x, float z, float radius) => (p - new Vector2(x, z)).sqrMagnitude < radius * radius;

        private static bool NearDoor(Room r, float x, float z, float radius) =>
            r.Layout.Exits.Exists(e => Near(new Vector2(e.X, e.Z), x, z, radius));

        private static bool Overlaps(Room r, Bounds b, float margin)
        {
            b.Expand(margin);
            return r.Taken.Exists(t => t.Intersects(b));
        }

        private static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var x in rs) b.Encapsulate(x.bounds);
            return b;
        }
    }
}
