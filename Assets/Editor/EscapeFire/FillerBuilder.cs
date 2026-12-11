using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using EscapeFire.Generation;
using EscapeFire.Hazards;

namespace EscapeFire.EditorTools
{
    /// <summary>
    /// Set dressing that has no job in the game: it only makes the places look used. Rebuilt into "[FILLER]" (so it can
    /// be run again on its own), without colliders, and without anything that looks like an extinguisher, a call point,
    /// or something that could be burning.
    /// </summary>
    public static class FillerBuilder
    {
        private const string ROOT = "[FILLER]";
        private const string LAB = "Assets/Scenes/BasicScene.unity";
        private const string LESSON = "Assets/Scenes/01_Lesson.unity";
        private const string LIBRARY = "Assets/Resources/ScenarioAssetLibrary.asset";
        private const string DESK = "Props/Desk Props/SM_Prop_";
        private const string WALL = "Props/Wall Props/SM_Prop_";
        private const string MISC = "Props/Misc/SM_Prop_";
        private const string FURN = "Props/Furniture/SM_Prop_";

        [MenuItem("EscapeFire/V8/Add Filler (lab building, lesson room, generated rooms)")]
        public static void Run()
        {
            var log = new List<string>();
            FillLibrary(log);

            var lab = EditorSceneManager.OpenScene(LAB, OpenSceneMode.Single);
            Building(log);
            EditorSceneManager.MarkSceneDirty(lab);
            EditorSceneManager.SaveScene(lab);
            FlowScenesBuilder.BakeOcclusion();

            DressLesson(log);
            Debug.Log("[EscapeFire] V8 filler: " + string.Join("; ", log));
        }

        /// <summary>The lesson room is rebuilt from an empty scene, so the flow builder calls this again.</summary>
        public static void DressLesson(List<string> log)
        {
            var lesson = EditorSceneManager.OpenScene(LESSON, OpenSceneMode.Single);
            Lesson(log);
            EditorSceneManager.MarkSceneDirty(lesson);
            EditorSceneManager.SaveScene(lesson);
        }

        // ------------------------------------------------------------------ generated rooms

        private static void FillLibrary(List<string> log)
        {
            var lib = AssetDatabase.LoadAssetAtPath<ScenarioAssetLibrary>(LIBRARY);
            if (lib == null) { log.Add("no scenario library"); return; }
            lib.fillerDesk = Load(DESK + "Book_Group_01", DESK + "Book_Group_02", DESK + "Cup_Pens_01", DESK + "Cup_Boss_01",
                DESK + "Cup_Coffee_Disposable_Closed_01", DESK + "Book_Magazine_01", DESK + "Cellphone_01");
            lib.fillerWall = Load(WALL + "CorkBoard_01", WALL + "Certificate_01",
                WALL + "Calender_01", WALL + "Clock_01");
            lib.fillerCorner = Load(MISC + "Plant_06", MISC + "Plant_08", MISC + "Plant_14", MISC + "CoatRack_01");
            lib.fillerEdge = Load(FURN + "Cabinets_01", FURN + "Cabinets_02", MISC + "WaterCooler_01", MISC + "Plant_12");
            lib.fillerRug = Load(MISC + "Rug_01", MISC + "Rug_02");
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            log.Add($"room filler: {lib.fillerDesk.Length} desk, {lib.fillerWall.Length} wall, {lib.fillerCorner.Length} corner, {lib.fillerEdge.Length} edge models");
        }

        private static GameObject[] Load(params string[] names) => names
            .Select(n => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PolygonOffice/Prefabs/" + n + ".prefab"))
            .Where(g => g != null).ToArray();

        // ------------------------------------------------------------------ drill building

        private static void Building(List<string> log)
        {
            var root = NewRoot();
            LabDesks(root);
            LabWalls(root);
            Corridor(root);
            Stairs(root, "StairwellA", new Vector3(0f, 0f, -13.2f), Vector3.back, 1);
            Stairs(root, "StairwellB", new Vector3(3.0f, 0f, -10.5f), Vector3.right, 1);
            Yard(root);
            int n = 0;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                n++;
            }
            log.Add($"building filler: {n} renderers");
        }

        private static Transform NewRoot()
        {
            var old = GameObject.Find(ROOT);
            if (old != null) Object.DestroyImmediate(old);
            return new GameObject(ROOT).transform;
        }

        private static Transform Group(Transform root, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        private static Material M(string name, Color c, float smooth = 0.3f, float metal = 0f) => BuildingBuilder.Mat(name, c, smooth, metal);

        private static void LabDesks(Transform root)
        {
            var g = Group(root, "LabDesks");
            var hot = new List<Vector3>();
            foreach (var f in Object.FindObjectsByType<FireHazard>(FindObjectsInactive.Include, FindObjectsSortMode.None)) hot.Add(f.transform.position);
            foreach (var f in Object.FindObjectsByType<SecondaryFireSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None)) hot.Add(f.transform.position);
            var rng = new System.Random(17);
            // books in a row stand as tall as a monitor: on a work desk only flat or small things
            var small = new[] { "Cup_Pens_01", "Cup_Boss_01", "Cup_Coffee_Disposable_Closed_01", "Cellphone_01" };
            var paper = new[] { "Book_Magazine_01", "Paper_Pile_01" };
            for (int i = 1; i <= 12; i++)
            {
                var desk = GameObject.Find("Desk_" + i);
                if (desk == null) continue;
                // only the desk model: the grey-box cube is hidden and the computer is not something to put things on
                var model = desk.transform.Find("Desk_Visual");
                if (model == null) continue;
                var meshes = model.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null).ToArray();
                if (meshes.Length == 0) continue;
                var probes = meshes.Select(m => { var c = m.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = m.sharedMesh; return c; }).ToList();
                Physics.SyncTransforms();
                var b = meshes[0].GetComponent<Renderer>().bounds;
                foreach (var m in meshes) b.Encapsulate(m.GetComponent<Renderer>().bounds);
                bool nearFire = hot.Any(h => Vector2.Distance(new Vector2(h.x, h.z), new Vector2(b.center.x, b.center.z)) < 2.0f);
                bool alongX = b.size.x >= b.size.z;
                Vector3 side = alongX ? Vector3.right : Vector3.forward;
                float half = (alongX ? b.extents.x : b.extents.z) * 0.7f;
                foreach (float s in new[] { 1f, -1f })
                {
                    if (s < 0f && nearFire) continue; // no paper by anything that catches fire in a drill
                    Vector3 from = new Vector3(b.center.x, b.max.y + 0.5f, b.center.z) + side * (half * s);
                    var hits = probes.Select(c => c.Raycast(new Ray(from, Vector3.down), out var h, 3f) ? h.point.y : -999f);
                    float y = hits.Max();
                    if (y < 0.4f) continue;
                    var names = s > 0f ? small : paper;
                    Item(g, DESK + names[rng.Next(names.Length)], new Vector3(from.x, y, from.z), rng.Next(-35, 36));
                }
                foreach (var c in probes) Object.DestroyImmediate(c);
            }
        }

        private static void LabWalls(Transform root)
        {
            var g = Group(root, "LabWalls");
            // inner faces: north z 6.9, east x 8.9 (clock at z 0, whiteboard), south z -6.9; the west wall is glass
            foreach (float z in new[] { -4.6f, 4.6f })
            {
                Hang(g, WALL + "Shelf_Wall_01", new Vector3(8.89f, 2.25f, z), Vector3.left);
                Item(g, DESK + "Book_Group_03", new Vector3(8.72f, 2.28f, z - 0.25f), -90f);
                Item(g, DESK + "Book_Group_06", new Vector3(8.72f, 2.28f, z + 0.3f), -90f);
            }
            Hang(g, WALL + "Certificate_01", new Vector3(8.89f, 2.2f, 2.3f), Vector3.left);
            Hang(g, WALL + "CorkBoard_01", new Vector3(8.89f, 2.45f, -2.3f), Vector3.left);
            foreach (float x in new[] { -6.5f, 6.5f })
            {
                Hang(g, WALL + "CorkBoard_02", new Vector3(x, 1.9f, 6.89f), Vector3.back);
                Poster(g, "EF_Poster_Triangle", new Vector3(x * 0.6f, 2.9f, 6.89f), Vector3.back);
            }
            Hang(g, WALL + "TV_Wall_01", new Vector3(-6.2f, 2.5f, -6.89f), Vector3.forward);
            Hang(g, WALL + "Calender_01", new Vector3(6.2f, 1.8f, -6.89f), Vector3.forward);
            Projector(g, new Vector3(0f, 3.9f, 1.5f), 4.45f);
            var tray = M("EF_CableTray", new Color(0.5f, 0.52f, 0.55f), 0.4f, 0.5f);
            foreach (float x in new[] { -8.4f, 8.4f })
                Box(g, "CableTray", new Vector3(x, 4.3f, 0f), new Vector3(0.25f, 0.08f, 13.6f), tray);
            Item(g, MISC + "CoatRack_01", new Vector3(8.45f, 0f, -6.45f), 0f);
        }

        private static void Corridor(Transform root)
        {
            var g = Group(root, "Corridor");
            // inner faces x +-2.9, z -7.1 .. -13.1; doors at z -10.5 (x walls) and x 0 (end wall)
            Hang(g, WALL + "CorkBoard_03", new Vector3(-2.89f, 1.8f, -8.5f), Vector3.right);
            Poster(g, "EF_Poster_PASS", new Vector3(-2.89f, 1.8f, -12.5f), Vector3.right);
            Hang(g, WALL + "CorkBoard_01", new Vector3(2.89f, 1.8f, -9.2f), Vector3.left);
            Poster(g, "EF_Poster_4TaiCho", new Vector3(2.89f, 1.8f, -12.5f), Vector3.left);
            Poster(g, "EF_Poster_114", new Vector3(-1.9f, 1.8f, -13.09f), Vector3.forward);
            var tray = M("EF_CableTray", new Color(0.5f, 0.52f, 0.55f), 0.4f, 0.5f);
            var pipe = M("EF_PipeGrey", new Color(0.72f, 0.73f, 0.75f), 0.5f, 0.4f);
            Box(g, "CableTray", new Vector3(-2.65f, 4.1f, -10.1f), new Vector3(0.22f, 0.07f, 5.9f), tray);
            foreach (float x in new[] { 2.55f, 2.75f })
                BuildingBuilder.Cylinder(g, "Pipe", new Vector3(x, 4.2f, -7.15f), new Vector3(x, 4.2f, -13.05f), 0.09f, pipe);
            Item(g, MISC + "Plant_08", new Vector3(2.5f, 0f, -12.7f), 0f);
            Item(g, MISC + "Plant_06", new Vector3(-2.5f, 0f, -12.7f), 140f, true, 0.7f);
        }

        /// <summary>
        /// Pipes, a floor number and an electrics box on every storey, on the side wall without the ground exit door.
        /// </summary>
        private static void Stairs(Transform root, string name, Vector3 door, Vector3 fwd, int exitSide)
        {
            var g = Group(root, name);
            Vector3 wall = Vector3.Cross(Vector3.up, fwd).normalized * -exitSide; // towards the plain side wall
            var pipe = M("EF_PipeGrey", new Color(0.72f, 0.73f, 0.75f), 0.5f, 0.4f);
            var blue = M("EF_SignBlue", new Color(0.1f, 0.25f, 0.6f));
            var box = M("EF_ElectricsBox", new Color(0.55f, 0.58f, 0.6f), 0.4f, 0.4f);
            float storey = BuildingBuilder.Storey;
            for (int i = 0; i < 2; i++)
            {
                Vector3 foot = door + wall * 1.23f + fwd * (0.12f + i * 0.14f);
                BuildingBuilder.Cylinder(g, "Pipe", foot + Vector3.up * (-2f * storey), foot + Vector3.up * 3.2f, 0.07f - i * 0.02f, pipe);
            }
            for (int f = 0; f < 3; f++)
            {
                Vector3 floor = door + Vector3.up * (-f * storey);
                Vector3 at = floor + wall * 1.285f + fwd * 0.85f + Vector3.up * 1.85f;
                BuildingBuilder.Box(g, "FloorPlate", at, Quaternion.LookRotation(-wall), new Vector3(0.55f, 0.35f, 0.02f), blue, false);
                BuildingBuilder.Label(g, "FloorPlateText", at - wall * 0.014f, Quaternion.LookRotation(wall), new Vector2(0.52f, 0.3f), 1.3f, $"<b>TẦNG {3 - f}</b>");
                Vector3 b = floor + wall * 1.25f + fwd * 0.65f + Vector3.up * 1.15f;
                Quaternion bq = Quaternion.LookRotation(-wall);
                BuildingBuilder.Box(g, "ElectricsBox", b, bq, new Vector3(0.45f, 0.6f, 0.1f), box, false);
                BuildingBuilder.Box(g, "ElectricsDoorLine", b - wall * 0.052f, bq, new Vector3(0.02f, 0.56f, 0.005f), pipe, false);
            }
        }

        private static void Yard(Transform root)
        {
            var g = Group(root, "Yard");
            float y = BuildingBuilder.GroundY;
            for (float z = -5.5f; z <= 5.5f; z += 1.6f)
                foreach (float x in new[] { -9.9f, 9.9f })
                    Item(g, "Props/Exterior/SM_Prop_Small_Hedge_01", new Vector3(x, y, z), 90f);
            var rng = new System.Random(23);
            int placed = 0;
            for (int tries = 0; tries < 400 && placed < 60; tries++)
            {
                var p = new Vector2(-16f + (float)rng.NextDouble() * 32f, -37f + (float)rng.NextDouble() * 28f);
                // off the path to the gate, and off the assembly point
                if (p.x > -5.5f && p.x < 0.5f) continue;
                if (Vector2.Distance(p, new Vector2(-7f, -23f)) < 4.5f) continue;
                if (Mathf.Abs(p.x) < 10f && p.y > -17f) continue;
                string model = placed % 10 == 0 ? "Props/Exterior/SM_Prop_Flowers_01" :
                    placed % 10 == 5 ? "Generic/SM_Generic_Small_Rocks_0" + (1 + rng.Next(5)) : "Generic/SM_Generic_Grass_Patch_0" + (1 + rng.Next(3));
                Item(g, model, new Vector3(p.x, y, p.y), rng.Next(360), true, model.Contains("Grass") ? 0.35f : 1f);
                placed++;
            }
            Item(g, "Props/Exterior/SM_Prop_Trashbin_01", new Vector3(-12f, y, -18.5f), 90f);
            Item(g, "Props/Exterior/SM_Prop_Outdoor_Seat_01", new Vector3(9f, y, -26f), -90f);
            Item(g, "Props/Exterior/SM_Prop_Outdoor_Seat_01", new Vector3(10.5f, y, -29f), -60f);
        }

        // ------------------------------------------------------------------ lesson room

        /// <summary>12 x 10 m; stations along the north wall and the sides, the exit table at the south.</summary>
        private static void Lesson(List<string> log)
        {
            var root = NewRoot();
            foreach (float x in new[] { -4.4f, -2.7f })
                Item(root, FURN + "Cabinets_02", new Vector3(x, 0f, -4.7f), 0f);
            Item(root, FURN + "Cabinets_01", new Vector3(4.6f, 0f, -4.7f), 0f);
            Item(root, DESK + "Book_Group_02", new Vector3(-4.4f, 0.92f, -4.75f), 0f);
            Item(root, MISC + "Plant_02", new Vector3(-2.7f, 0.92f, -4.75f), 0f);
            Item(root, MISC + "WaterCooler_01", new Vector3(-5.65f, 0f, -3.4f), 90f);
            Item(root, MISC + "CoatRack_01", new Vector3(-5.5f, 0f, -4.5f), 0f);
            Item(root, MISC + "Whiteboard_02", new Vector3(5.4f, 0f, -1.4f), -90f);
            Item(root, MISC + "Plant_08", new Vector3(-5.6f, 0f, 4.6f), 0f);
            Item(root, MISC + "Plant_12", new Vector3(5.6f, 0f, 1.5f), 0f);
            Hang(root, WALL + "CorkBoard_02", new Vector3(-5.97f, 1.8f, -1.6f), Vector3.right);
            Hang(root, WALL + "Clock_01", new Vector3(-5.97f, 2.5f, 0f), Vector3.right);
            Hang(root, WALL + "Certificate_01", new Vector3(-3.4f, 1.9f, -4.97f), Vector3.forward);
            Projector(root, new Vector3(0f, 2.75f, 0f), 3.2f);
            // between the station boards on the north wall: what the learner faces
            Poster(root, "EF_Poster_Triangle", new Vector3(-2.68f, 1.9f, 4.98f), Vector3.back);
            Poster(root, "EF_Poster_114", new Vector3(0f, 1.9f, 4.98f), Vector3.back);
            Poster(root, "EF_Poster_4TaiCho", new Vector3(2.68f, 1.9f, 4.98f), Vector3.back);
            log.Add($"lesson filler: {root.childCount} pieces");
        }

        // ------------------------------------------------------------------ pieces

        /// <summary>A model standing on a point (floor, desk top, shelf), whatever its pivot is.</summary>
        private static void Item(Transform parent, string prefab, Vector3 at, float yaw, bool sit = true, float scale = 1f)
        {
            var go = BuildingDressing.Place(prefab, at, Quaternion.Euler(0f, yaw, 0f), parent);
            if (go == null) return;
            go.transform.localScale *= scale;
            if (!sit) return;
            if (prefab.Contains("Cup_")) go.transform.localScale *= 0.7f; // the pack draws mugs oversized
            var b = BoundsOf(go);
            go.transform.position += new Vector3(at.x - b.center.x, at.y - b.min.y, at.z - b.center.z);
        }

        /// <summary>A model on a wall: centred on the point, its back just off the surface.</summary>
        private static void Hang(Transform parent, string prefab, Vector3 onWall, Vector3 outward)
        {
            var go = BuildingDressing.Place(prefab, onWall, Quaternion.LookRotation(outward), parent);
            if (go == null) return;
            var b = BoundsOf(go);
            float depth = Mathf.Abs(Vector3.Dot(b.size, outward));
            go.transform.position += onWall + outward * (depth / 2f + 0.006f) - b.center;
        }

        private static void Poster(Transform parent, string texture, Vector3 onWall, Vector3 outward) =>
            BuildingDressing.Sign(parent, texture, texture, onWall + outward * 0.008f, outward, 0.55f, 0.73f, false);

        /// <summary>A ceiling projector on its drop pole.</summary>
        private static void Projector(Transform parent, Vector3 at, float ceiling)
        {
            Item(parent, "Props/Roof Props/SM_Prop_Projector_01_Ceiling", at, 0f, false);
            Box(parent, "ProjectorPole", new Vector3(at.x, (at.y + ceiling) / 2f, at.z), new Vector3(0.05f, ceiling - at.y, 0.05f),
                M("EF_PipeGrey", new Color(0.72f, 0.73f, 0.75f), 0.5f, 0.4f));
        }

        private static void Box(Transform parent, string name, Vector3 centre, Vector3 size, Material m) =>
            BuildingBuilder.Box(parent, name, centre, Quaternion.identity, size, m, false);

        private static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
