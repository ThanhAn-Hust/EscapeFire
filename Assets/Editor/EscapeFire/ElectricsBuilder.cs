using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using EscapeFire.Hazards;
using EscapeFire.Interactions;

namespace EscapeFire.EditorTools
{
    /// <summary>
    /// The electrical side of the drill, readable without a word: a row of server cabinets, an orange cable from them
    /// along the wall to a steel breaker box with a glass door and a big red lever, a pictogram (lightning - cable -
    /// server) above it; what goes dark with that lever (<see cref="FloorPower"/>), the battery emergency lights, the
    /// red flashing lamps of the fire alarm, and the T handle of the call points that really goes down.
    /// Called at the end of the building build; rebuilds itself.
    /// </summary>
    public static class ElectricsBuilder
    {
        private const string ROOT = "[ELECTRICS]";
        private const string MISC = "Props/Misc/SM_Prop_";
        private const string MESHES = "Assets/Art/Generated";

        public static void Build(List<string> log)
        {
            var old = GameObject.Find(ROOT);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(ROOT).transform;

            var rack = GameObject.Find("[ZONE_A_SERVER_RACK]");
            var breaker = Object.FindFirstObjectByType<CircuitBreakerSwitch>(FindObjectsInactive.Include);
            if (rack == null || breaker == null) { log.Add("electrics: server rack or breaker missing"); return; }

            var pilots = new List<Renderer>();
            Material on = Glow("EF_PilotGreen", new Color(0.25f, 1f, 0.35f)), off = BuildingBuilder.Mat("EF_PilotOff", new Color(0.05f, 0.1f, 0.06f), 0.7f);
            Vector3 rowTop = Cabinets(root, rack.transform, on, pilots);
            RigRealismSetup.SetupBreakerPanel(log);
            Vector3 boxTop = BreakerBox(root, breaker.transform, on, pilots);
            Cable(root, boxTop, rowTop);
            Beacons(root);
            Power(root, pilots, on, off);
            foreach (var alarm in Object.FindObjectsByType<FireAlarmButton>(FindObjectsInactive.Include, FindObjectsSortMode.None)) DressCallPoint(alarm, log);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
            log.Add("electrics: server cabinets, breaker box, cable, alarm lamps, floor power");
        }

        // ------------------------------------------------------------------ server cabinets

        private static Vector3 Cabinets(Transform root, Transform rack, Material led, List<Renderer> pilots)
        {
            // the fire object keeps its old white rack (its bounds place the flames), unseen: it is off until the fire
            var plain = rack.Find("3D_Server_Full");
            if (plain != null && plain.TryGetComponent<Renderer>(out var r)) r.enabled = false;

            var row = new GameObject("ServerCabinets").transform;
            row.SetParent(root, false);
            row.position = rack.position;
            var names = new[] { "Server_Cabinet_01_Full", "Server_Cabinet_02_Full", "Server_Cabinet_02_Full" };
            Renderer middle = null;
            List<CombineInstance> a = new List<CombineInstance>(), b = new List<CombineInstance>();
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            for (int i = 0; i < 3; i++)
            {
                Vector3 at = rack.position + Vector3.right * (i - 1) * 0.95f;
                var cab = BuildingDressing.Place(MISC + names[i], at, Quaternion.identity, row);
                if (cab == null) continue;
                cab.name = "Cabinet_" + (i + 1);
                if (i == 1) middle = cab.GetComponentInChildren<Renderer>();
                // lamps down the front, in two groups that blink out of step
                for (int k = 0; k < 12; k++)
                    for (int s = 0; s < 3; s++)
                    {
                        var p = at + new Vector3(0.12f + s * 0.06f, 0.22f + k * 0.143f, -0.475f) - row.position;
                        ((k + s + i) % 2 == 0 ? a : b).Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(p, Quaternion.identity, new Vector3(0.028f, 0.018f, 0.01f)) });
                    }
            }
            var ledA = Lamps(row, "LampsA", a, led);
            var ledB = Lamps(row, "LampsB", b, led);
            var box = row.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.02f, 0f);
            box.size = new Vector3(2.85f, 2.04f, 1.0f);
            // the same warning triangle as on the breaker box
            BuildingDressing.Sign(row, "ElectricSign", "EF_Sign_Electric", rack.position + new Vector3(0.95f, 1.86f, -0.53f), Vector3.back, 0.2f, 0.2f, false);
            row.gameObject.AddComponent<ServerCabinets>().Configure(middle, new[] { ledA }, new[] { ledB }, rack.position + new Vector3(-0.1f, 1.15f, -0.52f));
            return rack.position + new Vector3(0.95f, 2.04f, 0.1f);
        }

        private static Renderer Lamps(Transform row, string name, List<CombineInstance> parts, Material mat)
        {
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(row, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        // ------------------------------------------------------------------ breaker box

        public const float BoxWidth = 0.56f, BoxHeight = 0.74f, BoxDepth = 0.26f;

        /// <summary>Steel box, open to the front; the glass door and the lever come from <see cref="RigRealismSetup"/>.</summary>
        private static Vector3 BreakerBox(Transform root, Transform zone, Material on, List<Renderer> pilots)
        {
            foreach (var n in new[] { "3D_Electrical_Panel", "Aptomat_Switch_Handle" })
            {
                var t = zone.Find(n);
                if (t == null) continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foreach (var c in t.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
            var g = new GameObject("BreakerBox").transform;
            g.SetParent(root, false);
            var (wall, into, along) = BoxFrame(zone);
            Vector3 o = -into;
            var steel = BuildingBuilder.Mat("EF_BreakerSteel", new Color(0.42f, 0.46f, 0.5f), 0.45f, 0.4f);
            var board = BuildingBuilder.Mat("EF_BreakerBoard", new Color(0.13f, 0.14f, 0.15f), 0.3f);
            var white = BuildingBuilder.Mat("EF_BreakerWhite", new Color(0.88f, 0.88f, 0.86f), 0.4f);
            var black = BuildingBuilder.Mat("EF_LeverBlack", new Color(0.05f, 0.05f, 0.05f), 0.4f);
            Quaternion q = Quaternion.LookRotation(o);
            const float t0 = 0.012f;
            BuildingBuilder.Box(g, "Back", wall + o * 0.01f, q, new Vector3(BoxWidth, BoxHeight, 0.02f), steel, false);
            foreach (float s in new[] { -1f, 1f })
            {
                BuildingBuilder.Box(g, "Side", wall + along * s * (BoxWidth - t0) * 0.5f + o * BoxDepth * 0.5f, q, new Vector3(t0, BoxHeight, BoxDepth), steel, false);
                BuildingBuilder.Box(g, "Lid", wall + Vector3.up * s * (BoxHeight - t0) * 0.5f + o * BoxDepth * 0.5f, q, new Vector3(BoxWidth, t0, BoxDepth), steel, false);
            }
            Vector3 face = wall + o * 0.08f;
            BuildingBuilder.Box(g, "Board", wall + o * 0.05f, q, new Vector3(BoxWidth - 0.03f, BoxHeight - 0.03f, 0.06f), board, false);
            // a row of small breakers above the main lever
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = face + Vector3.up * 0.235f + along * (i - 2.5f) * 0.074f;
                BuildingBuilder.Box(g, "Breaker", p + o * 0.018f, q, new Vector3(0.064f, 0.11f, 0.036f), white, false);
                BuildingBuilder.Box(g, "Toggle", p + o * 0.044f + Vector3.up * 0.012f, q, new Vector3(0.022f, 0.036f, 0.02f), black, false);
            }
            // white plate behind the red main lever; red strip = live (lever up), green strip = safe (lever down)
            BuildingBuilder.Box(g, "SwitchPlate", face + o * 0.004f - Vector3.up * 0.03f, q, new Vector3(0.26f, 0.34f, 0.008f), white, false);
            BuildingBuilder.Box(g, "StripOn", face + o * 0.009f + Vector3.up * 0.115f, q, new Vector3(0.2f, 0.022f, 0.006f), BuildingBuilder.Mat("EF_BreakerOn", new Color(0.75f, 0.12f, 0.08f), 0.4f), false);
            BuildingBuilder.Box(g, "StripOff", face + o * 0.009f - Vector3.up * 0.175f, q, new Vector3(0.2f, 0.022f, 0.006f), BuildingBuilder.Mat("EF_BreakerOff", new Color(0.1f, 0.5f, 0.2f), 0.4f), false);
            // pilot lamps on the lid: lit while there is power
            foreach (float s in new[] { -1f, 0f, 1f })
            {
                Vector3 p = wall + o * (BoxDepth - 0.05f) + Vector3.up * (BoxHeight * 0.5f) + along * s * 0.09f;
                pilots.Add(BuildingBuilder.Cylinder(g, "Pilot", p, p + Vector3.up * 0.045f, 0.045f, on).GetComponent<Renderer>());
            }
            BuildingDressing.Sign(g, "ServerPowerSign", "EF_Sign_ServerPower", wall + Vector3.up * 0.66f - along * 0.09f + o * 0.016f, o, 0.56f, 0.26f, false);
            return wall + Vector3.up * BoxHeight * 0.5f + o * 0.07f + along * 0.245f;
        }

        /// <summary>Middle of the box on the wall's inner face, the direction into the wall, and along it.</summary>
        internal static (Vector3 wall, Vector3 into, Vector3 along) BoxFrame(Transform zone)
        {
            Vector3 into = RigRealismSetup.IntoWall(zone.position);
            Vector3 wall = zone.position;
            if (Mathf.Abs(into.x) > 0.5f) wall.x = into.x * 8.9f; else wall.z = into.z * 6.9f;
            return (wall, into, Vector3.Cross(Vector3.up, into).normalized);
        }

        // ------------------------------------------------------------------ cable

        /// <summary>One thick orange cable, box - wall - ceiling height - down into the cabinets: the eye follows it.</summary>
        private static void Cable(Transform root, Vector3 from, Vector3 to)
        {
            var g = new GameObject("ServerCable").transform;
            g.SetParent(root, false);
            var orange = BuildingBuilder.Mat("EF_CableOrange", new Color(0.95f, 0.42f, 0.05f), 0.4f);
            var clip = BuildingBuilder.Mat("EF_CableTray", new Color(0.5f, 0.52f, 0.55f), 0.4f, 0.5f);
            float y = 3.15f;
            var path = new List<Vector3> { from };
            path.Add(new Vector3(from.x, from.y + 0.06f, from.z));
            float z1 = from.z;
            path.Add(new Vector3(from.x + 0.03f, y, z1));
            path.Add(new Vector3(from.x + 0.03f, y, to.z));
            path.Add(new Vector3(to.x, y, to.z));
            path.Add(to);
            for (int i = 1; i < path.Count; i++)
            {
                BuildingBuilder.Cylinder(g, "Cable", path[i - 1], path[i], 0.05f, orange);
                if (i < path.Count - 1) Ball(g, path[i], 0.05f, orange);
                float len = Vector3.Distance(path[i - 1], path[i]);
                for (float s = 0.35f; s < len - 0.2f; s += 0.7f)
                {
                    Vector3 d = (path[i] - path[i - 1]) / len, p = path[i - 1] + d * s;
                    BuildingBuilder.Cylinder(g, "Clip", p - d * 0.012f, p + d * 0.012f, 0.066f, clip);
                }
            }
        }

        private static void Ball(Transform g, Vector3 at, float diameter, Material mat)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            b.name = "CableBend";
            Object.DestroyImmediate(b.GetComponent<Collider>());
            b.transform.SetParent(g, false);
            b.transform.position = at;
            b.transform.localScale = Vector3.one * diameter;
            b.GetComponent<Renderer>().sharedMaterial = mat;
        }

        // ------------------------------------------------------------------ alarm lamps

        private static void Beacons(Transform root)
        {
            var g = new GameObject("AlarmBeacons").transform;
            g.SetParent(root, false);
            var domes = new List<Renderer>();
            var lights = new List<Light>();
            Beacon(g, new Vector3(1.35f, 2.35f, -6.9f), Vector3.forward, 9f, domes, lights);
            Beacon(g, new Vector3(0f, 3.6f, 6.9f), Vector3.back, 11f, domes, lights);
            Beacon(g, new Vector3(-2.0f, 2.9f, -7.11f), Vector3.back, 9f, domes, lights);
            Beacon(g, new Vector3(5.65f, 2.9f, -13.0f), Vector3.forward, 9f, domes, lights);
            g.gameObject.AddComponent<AlarmBeacons>().Configure(domes.ToArray(), lights.ToArray(), Glow("EF_BeaconLit", new Color(1f, 0.12f, 0.06f)), BuildingBuilder.Mat("EF_BeaconDark", new Color(0.42f, 0.03f, 0.03f), 0.85f));
        }

        /// <summary>White base on the wall, red dome, a red point light in front of it.</summary>
        internal static void Beacon(Transform g, Vector3 at, Vector3 outward, float range, List<Renderer> domes, List<Light> lights)
        {
            var dark = BuildingBuilder.Mat("EF_BeaconDark", new Color(0.42f, 0.03f, 0.03f), 0.85f);
            BuildingBuilder.Box(g, "BeaconBase", at + outward * 0.03f, Quaternion.LookRotation(outward), new Vector3(0.2f, 0.2f, 0.06f), BuildingBuilder.Mat("EF_BreakerWhite", new Color(0.88f, 0.88f, 0.86f), 0.4f), false);
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "BeaconDome";
            Object.DestroyImmediate(dome.GetComponent<Collider>());
            dome.transform.SetParent(g, false);
            dome.transform.position = at + outward * 0.07f;
            dome.transform.localScale = Vector3.one * 0.15f;
            dome.GetComponent<Renderer>().sharedMaterial = dark;
            domes.Add(dome.GetComponent<Renderer>());
            var l = new GameObject("EmergencyBeaconLight").AddComponent<Light>();
            l.transform.SetParent(g, false);
            l.transform.position = at + outward * 0.35f;
            l.type = LightType.Point;
            l.color = new Color(1f, 0.12f, 0.06f);
            l.intensity = 5f;
            l.range = range;
            l.shadows = LightShadows.None;
            l.enabled = false;
            lights.Add(l);
        }

        // ------------------------------------------------------------------ what the breaker switches

        private static void Power(Transform root, List<Renderer> pilots, Material on, Material off)
        {
            var floor = new Bounds(new Vector3(0f, 2.25f, -3.1f), new Vector3(18.4f, 4.7f, 20.3f)); // lab + hall of storey 3
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(l => l.name.Contains("CeilingLight") && floor.Contains(l.transform.position)).ToArray();
            var lamps = Object.FindObjectsByType<LampFixture>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(l => floor.Contains(l.transform.position)).ToArray();
            var screens = new List<FloorPower.Screen>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!floor.Contains(r.bounds.center)) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name.Contains("Material_Screen")) screens.Add(new FloorPower.Screen { Renderer = r, Slot = i });
            }
            // battery lights: a white box with two lamps, over the lab door and in the hall
            var emergency = new List<GameObject>();
            foreach (var (at, o) in new[] { (new Vector3(-1.6f, 3.0f, -6.9f), Vector3.forward), (new Vector3(-6.5f, 3.0f, -7.11f), Vector3.back), (new Vector3(5.0f, 3.0f, -7.11f), Vector3.back) })
                emergency.Add(BatteryLight(root, at, o));
            var fp = root.gameObject.AddComponent<FloorPower>();
            fp.Configure(lights, lamps, screens.ToArray(), pilots.ToArray(), emergency.ToArray(), BuildingBuilder.Mat("EF_ScreenOff", new Color(0.02f, 0.02f, 0.025f), 0.85f), on, off, floor);
        }

        private static GameObject BatteryLight(Transform root, Vector3 at, Vector3 o)
        {
            var g = new GameObject("BatteryLight").transform;
            g.SetParent(root, false);
            Quaternion q = Quaternion.LookRotation(o);
            BuildingBuilder.Box(g, "Case", at + o * 0.04f, q, new Vector3(0.34f, 0.16f, 0.08f), BuildingBuilder.Mat("EF_BreakerWhite", new Color(0.88f, 0.88f, 0.86f), 0.4f), false);
            var lit = new GameObject("EmergencyLight_Battery").transform;
            lit.SetParent(g, false);
            lit.position = at + o * 0.5f;
            Vector3 along = Vector3.Cross(Vector3.up, o);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 p = at + along * s * 0.1f + Vector3.up * 0.1f + o * 0.05f;
                BuildingBuilder.Cylinder(g, "Head", p, p + o * 0.07f, 0.09f, BuildingBuilder.Mat("EF_LeverBlack", new Color(0.05f, 0.05f, 0.05f), 0.4f));
                BuildingBuilder.Cylinder(lit, "Lens", p + o * 0.071f, p + o * 0.075f, 0.08f, Glow("EF_BatteryLens", new Color(1f, 0.98f, 0.88f)));
            }
            var l = lit.gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.95f, 0.97f, 1f);
            l.intensity = 1.1f;
            l.range = 7f;
            l.shadows = LightShadows.None;
            lit.gameObject.SetActive(false);
            return lit.gameObject;
        }

        // ------------------------------------------------------------------ call point

        /// <summary>
        /// The call point model is one mesh. Its T is cut out into a handle of its own on a pivot at its foot, so that it
        /// can be pulled down. A plain box (lesson room) gets the model first.
        /// </summary>
        public static void DressCallPoint(FireAlarmButton alarm, List<string> log)
        {
            var hand = alarm.GetComponent<CallPointHand>();
            if (hand == null) hand = alarm.gameObject.AddComponent<CallPointHand>();
            var pivotOld = alarm.transform.Find("EF_Handle");
            if (pivotOld != null) Object.DestroyImmediate(pivotOld.gameObject);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PolygonOffice/Prefabs/Props/Wall Props/SM_Prop_FireAlarm_Switch_01.prefab");
            var source = prefab.GetComponentInChildren<MeshFilter>();
            var (body, foot) = WithoutTee(source.sharedMesh);

            var visual = alarm.transform.Find("Alarm_Visual");
            if (visual == null)
            {
                visual = new GameObject("Alarm_Visual", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                visual.SetParent(alarm.transform, false);
                Vector3 s = alarm.transform.lossyScale;
                visual.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
                Vector3 o = -RigRealismSetup.IntoWall(alarm.transform.position);
                visual.rotation = Quaternion.LookRotation(o); // model faces +z
                visual.GetComponent<MeshRenderer>().sharedMaterial = source.GetComponent<Renderer>().sharedMaterial;
                if (alarm.TryGetComponent<Renderer>(out var plain))
                {
                    visual.position = plain.bounds.center - o * 0.03f - visual.rotation * new Vector3(body.bounds.center.x, body.bounds.center.y, 0f);
                    plain.enabled = false;
                }
            }
            var mf = visual.GetComponentInChildren<MeshFilter>();
            mf.sharedMesh = body;
            foreach (var c in visual.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var t in visual.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;

            // unscaled pivot under the squashed button object, so that turning it does not shear the handle
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            var pivot = new GameObject("EF_Handle").transform;
            pivot.SetParent(alarm.transform, false);
            Vector3 ls = alarm.transform.lossyScale;
            pivot.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
            pivot.SetPositionAndRotation(m.MultiplyPoint3x4(foot), mf.transform.rotation);
            var turn = new GameObject("Turn").transform;
            turn.SetParent(pivot, false);
            var white = BuildingBuilder.Mat("EF_BreakerWhite", new Color(0.88f, 0.88f, 0.86f), 0.4f);
            var dark = BuildingBuilder.Mat("EF_BreakerBoard", new Color(0.13f, 0.14f, 0.15f), 0.3f);
            Vector3 k = m.lossyScale;
            Piece(turn, "Stem", new Vector3(0f, 0.036f * k.y, 0.009f), new Vector3(0.026f * k.x, 0.072f * k.y, 0.014f), white);
            Piece(turn, "Bar", new Vector3(0f, 0.077f * k.y, 0.011f), new Vector3(0.112f * k.x, 0.026f * k.y, 0.018f), white);
            Piece(pivot, "Window", new Vector3(0f, 0.045f * k.y, -0.002f), new Vector3(0.12f * k.x, 0.096f * k.y, 0.003f), dark); // where the T was cut out
            Piece(pivot, "Hinge", new Vector3(0f, 0f, 0.005f), new Vector3(0.05f * k.x, 0.01f, 0.01f), dark);
            hand.SetHandle(turn);

            var so = new SerializedObject(alarm);
            so.FindProperty("pressedElement").objectReferenceValue = null; // the handle moves, not the box
            so.FindProperty("buttonRenderer").objectReferenceValue = null; // and the box stays red
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hand);
            log.Add($"call point '{alarm.name}': T handle on a pivot");
        }

        private static void Piece(Transform parent, string name, Vector3 at, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        /// <summary>Lesson station 4: the same call point, handle and flashing lamp as in the drill.</summary>
        public static void LessonCallPoint(List<string> log)
        {
            var alarm = Object.FindFirstObjectByType<FireAlarmButton>(FindObjectsInactive.Include);
            if (alarm == null) return;
            DressCallPoint(alarm, log);
            var label = alarm.transform.parent != null ? alarm.transform.parent.Find("CallPointLabel") : null;
            if (label != null && label.TryGetComponent<TMPro.TMP_Text>(out var text)) { text.text = "KÉO XUỐNG KHI CÓ CHÁY"; EditorUtility.SetDirty(text); }
            var old = GameObject.Find("LessonBeacon");
            if (old != null) Object.DestroyImmediate(old);
            var g = new GameObject("LessonBeacon").transform;
            var domes = new List<Renderer>();
            var lights = new List<Light>();
            Vector3 into = RigRealismSetup.IntoWall(alarm.transform.position), p = alarm.transform.position;
            Beacon(g, new Vector3(p.x, 2.35f, p.z) + into * 0.05f, -into, 6f, domes, lights);
            g.gameObject.AddComponent<AlarmBeacons>().Configure(domes.ToArray(), lights.ToArray(), Glow("EF_BeaconLit", new Color(1f, 0.12f, 0.06f)), BuildingBuilder.Mat("EF_BeaconDark", new Color(0.42f, 0.03f, 0.03f), 0.85f));
        }

        /// <summary>
        /// The model without its T (a hollow relief on the bottom of the dark window; a solid handle replaces it).
        /// Returns also where the foot of the T is.
        /// </summary>
        private static (Mesh body, Vector3 foot) WithoutTee(Mesh mesh)
        {
            Vector3[] v = mesh.vertices;
            int[] tri = mesh.triangles;
            bool InTee(Vector3 p) => Mathf.Abs(p.x) < 0.058f && p.y > -0.06f && p.y < 0.031f && p.z > 0.043f;
            Directory.CreateDirectory(MESHES);
            var body = Part(mesh, tri, t => !(InTee(v[tri[t]]) && InTee(v[tri[t + 1]]) && InTee(v[tri[t + 2]])), MESHES + "/EF_CallPointBox.asset");
            return (body, new Vector3(0f, -0.059f, 0.044f));
        }

        private static Mesh Part(Mesh mesh, int[] tri, System.Func<int, bool> keep, string path)
        {
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = m == null;
            if (fresh) m = new Mesh();
            m.Clear();
            m.name = Path.GetFileNameWithoutExtension(path);
            m.vertices = mesh.vertices; m.normals = mesh.normals; m.tangents = mesh.tangents; m.uv = mesh.uv;
            var list = new List<int>();
            for (int t = 0; t < tri.Length; t += 3) if (keep(t)) { list.Add(tri[t]); list.Add(tri[t + 1]); list.Add(tri[t + 2]); }
            m.triangles = list.ToArray();
            m.Optimize();
            var used = new Bounds(mesh.vertices[list[0]], Vector3.zero);
            foreach (int i in list) used.Encapsulate(mesh.vertices[i]);
            m.bounds = used;
            if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Unlit colour: a lamp that is on.</summary>
        internal static Material Glow(string name, Color c)
        {
            string path = "Assets/Settings/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", c);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
