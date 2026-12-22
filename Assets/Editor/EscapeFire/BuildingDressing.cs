using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using EscapeFire.Interactions;

namespace EscapeFire.EditorTools
{
    /// <summary>
    /// V6 graphics — dresses the grey-box drill building with PolygonOffice pieces and the Vietnamese fire-safety signs
    /// (Tools/make_signs.py): suspended ceilings with light panels, sprinklers and smoke detectors; door frames,
    /// baseboards and a painted dado in the corridor; an escape plan and the "no lift in a fire" sign; stair balusters
    /// and floor finishes; facade windows and floor bands; trees, bushes, benches and lamp posts in the yard.
    /// Visual only: the gameplay colliders stay the grey-box ones (interior dressing has its colliders removed), and no
    /// decorative extinguisher or call point is added (the learner must not mistake a prop for the real one).
    /// Rebuilt by RescueBuilder.Build into "[DRESSING]".
    /// </summary>
    public static class BuildingDressing
    {
        private const string ROOT = "[DRESSING]";
        private const string PO = "Assets/PolygonOffice/Prefabs/";
        internal const string SIGNS = "Assets/Art/Signs/";
        private static Transform _root;
        private static int _pieces;

        public static void Build(List<string> log)
        {
            var old = GameObject.Find(ROOT);
            if (old != null) Object.DestroyImmediate(old);
            _root = new GameObject(ROOT).transform;
            _pieces = 0;

            Palette();
            // light bouncing off the pale floors: ceilings (faces looking down) were lit by a dark ground colour
            RenderSettings.ambientGroundColor = new Color(0.6f, 0.59f, 0.57f);
            // and light walls throw it back: inside, whatever faces away from the windows was nearly black
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.62f, 0.61f);
            Ceiling("Lab", -9f, 9f, -7f, 7f, 4.5f, new[] { new Vector2(-5f, -3.5f), new Vector2(0f, -3.5f), new Vector2(5f, -3.5f), new Vector2(-5f, 2.5f), new Vector2(0f, 2.5f), new Vector2(5f, 2.5f) });
            Ceiling("Corridor", -8.95f, 8.95f, -13.1f, -7f, 4.5f, new[] { new Vector2(-6.5f, -10.1f), new Vector2(-2.2f, -10.1f), new Vector2(2.2f, -10.1f), new Vector2(6.5f, -10.1f) });
            Corridor();
            foreach (var name in new[] { "StairwellA", "StairwellB" }) Stairwell(name);
            StairWindows("StairwellA", BuildingBuilder.StairDoorA, Vector3.back);
            StairWindows("StairwellB", BuildingBuilder.StairDoorB, Vector3.right);
            CorridorLight();
            Facade();
            Entrance();
            Yard();
            LabInterior();
            Campus();
            Sky();
            log.Add($"dressing: {_pieces} pieces (ceilings, lights, sprinklers, detectors, frames, signs, facade, yard)");
        }

        // ------------------------------------------------------------------ materials

        private static Material M(string name, Color c, float smooth = 0.3f, float metal = 0f) => BuildingBuilder.Mat(name, c, smooth, metal);

        /// <summary>Real finishes instead of flat grey: painted walls, terrazzo stairs, grass and paving.</summary>
        private static void Palette()
        {
            Surfaces.Repaint("Floor_HighRise", "EF_LabFloor");
            foreach (var w in new[] { "Wall_North", "Wall_East", "Wall_South_Left", "Wall_South_Right", "Wall_South_Lintel" }) Surfaces.Repaint(w, "EF_LabWall");
            // a flat picture of a city stood 3 m behind the lab's glass wall: now one looks out at the real campus
            foreach (var name in new[] { "City_Skyline_Horizon" })
            {
                var card = GameObject.Find(name);
                if (card == null) continue;
                if (card.TryGetComponent<Renderer>(out var cr)) cr.enabled = false;
                if (card.TryGetComponent<Collider>(out var cc)) cc.enabled = false;
            }
            var city = GameObject.Find("[3D_CITY_SKYLINE]");
            if (city != null)
                foreach (var t in city.GetComponentsInChildren<Transform>(true))
                {
                    if (t.TryGetComponent<Renderer>(out var cr)) cr.enabled = false;
                    if (t.TryGetComponent<Collider>(out var cc)) cc.enabled = false;
                }
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.name.StartsWith("Landing_F") || r.name.StartsWith("MidLanding_"))
                {
                    r.sharedMaterial = M("EF_StairTread", Color.gray);
                    Surfaces.MetreUvs(r.gameObject, r.transform.lossyScale, r.sharedMaterial);
                }
        }

        internal static void Recolor(string name, Color c)
        {
            var m = M(name, c);
            m.SetColor("_BaseColor", c);
            EditorUtility.SetDirty(m);
        }

        internal static Material SignMaterial(string texture, bool glowing)
        {
            string path = SIGNS + "Materials/" + texture + (glowing ? "_Lit" : "") + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            string tex = SIGNS + texture + ".png";
            if (AssetImporter.GetAtPath(tex) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize != 1024))
            {
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 1024;
                ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }
            System.IO.Directory.CreateDirectory(SIGNS + "Materials");
            // a backlit sign is unlit (reads in the smoke and the dark); a printed one takes the room's light
            m = new Material(Shader.Find(glowing ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
            m.SetColor("_BaseColor", Color.white);
            if (!glowing) m.SetFloat("_Smoothness", 0.2f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>
        /// A sign: frame plus a printed / backlit face. <paramref name="outward"/> is the side it is read from.
        /// </summary>
        internal static GameObject Sign(Transform parent, string name, string texture, Vector3 centre, Vector3 outward, float width, float height, bool glowing, bool twoSided = false)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(centre, Quaternion.LookRotation(outward, Vector3.up));
            float depth = glowing ? 0.06f : 0.015f;
            var frame = BuildingBuilder.Box(root, "Frame", centre - outward * depth * 0.5f, root.rotation, new Vector3(width + 0.04f, height + 0.04f, depth),
                M("EF_SignFrame", new Color(0.92f, 0.92f, 0.9f), 0.5f, 0.2f), false);
            Face(root, texture, glowing, centre + outward * 0.002f, outward, width, height);
            if (twoSided) Face(root, texture, glowing, centre - outward * (depth + 0.002f), -outward, width, height);
            _pieces++;
            return root.gameObject;
        }

        private static void Face(Transform root, string texture, bool glowing, Vector3 pos, Vector3 outward, float width, float height)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Face";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(root, false);
            // a quad is seen from its -z side
            q.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-outward, Vector3.up));
            q.transform.localScale = new Vector3(width, height, 1f);
            q.GetComponent<Renderer>().sharedMaterial = SignMaterial(texture, glowing);
        }

        // ------------------------------------------------------------------ prefab placement

        internal static GameObject Place(string prefab, Vector3 pos, Quaternion rot, Transform parent, Vector3? scale = null, bool keepColliders = false)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PO + prefab + ".prefab");
            if (asset == null) { Debug.LogWarning("[Dressing] missing " + prefab); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.transform.SetPositionAndRotation(pos, rot);
            if (scale.HasValue) go.transform.localScale = scale.Value;
            if (!keepColliders)
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            _pieces++;
            return go;
        }

        private static Transform Group(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_root, false);
            return t;
        }

        // ------------------------------------------------------------------ ceilings

        /// <summary>Suspended ceiling tiles just under the structural ceiling, light panels, sprinklers and detectors.</summary>
        /// <summary>Suspended ceiling with light panels, sprinklers and detectors under <paramref name="parent"/>.</summary>
        internal static void CeilingInto(Transform parent, string room, float x0, float x1, float z0, float z1, float y, Vector2[] lights)
        {
            var keep = _root;
            _root = parent;
            Ceiling(room, x0, x1, z0, z1, y, lights);
            _root = keep;
        }

        private static void Ceiling(string room, float x0, float x1, float z0, float z1, float y, Vector2[] lights)
        {
            var g = Group("Ceiling_" + room);
            float top = y - 0.01f;
            int nx = Mathf.CeilToInt((x1 - x0) / 2.5f), nz = Mathf.CeilToInt((z1 - z0) / 2.5f);
            float sx = (x1 - x0) / (nx * 2.5f), sz = (z1 - z0) / (nz * 2.5f);
            // the atlas colour of the Synty tile is a dark grey: paint the tiles off-white (their bevels keep the grid)
            var tileMat = M("EF_CeilingTile", new Color(0.95f, 0.95f, 0.93f), 0.15f);
            tileMat.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.93f));
            tileMat.EnableKeyword("_EMISSION"); // light bounced up from the floor
            tileMat.SetColor("_EmissionColor", new Color(0.17f, 0.17f, 0.165f));
            tileMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(tileMat);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++) // tile pivot: max-x / min-z corner, top face
                {
                    var tile = Place((i + j) % 3 == 0 ? "Buildings/SM_Bld_Ceiling_Panel_02" : "Buildings/SM_Bld_Ceiling_Panel_01",
                        new Vector3(x0 + (i + 1) * 2.5f * sx, top, z0 + j * 2.5f * sz), Quaternion.identity, g, new Vector3(sx, 1f, sz));
                    if (tile != null) foreach (var r in tile.GetComponentsInChildren<Renderer>()) r.sharedMaterial = tileMat;
                }
            var glow = DiffuserMaterial();
            foreach (var l in lights)
            {
                Place("Buildings/SM_Bld_Ceiling_Panel_Light_02", new Vector3(l.x, top - 0.045f, l.y), Quaternion.identity, g);
                var diffuser = BuildingBuilder.Box(g, "Diffuser", new Vector3(l.x, top - 0.08f, l.y), Quaternion.identity, new Vector3(0.95f, 0.01f, 2.0f), glow, false);
                // goes dark in a blackout like the room lights (it is drawn unlit)
                diffuser.AddComponent<EscapeFire.Hazards.LampFixture>().Configure(glow, M("EF_LightDiffuserOff", new Color(0.55f, 0.55f, 0.53f), 0.6f));
            }
            // sprinklers on a ~3 m grid, smoke detectors one per ~30 m2
            for (float x = x0 + 1.5f; x < x1 - 0.5f; x += 3f)
                for (float z = z0 + 1.5f; z < z1 - 0.5f; z += 3f)
                    Place("Props/Roof Props/SM_Prop_Sprinkler", new Vector3(x, top - 0.04f, z), Quaternion.identity, g);
            for (float x = x0 + 3f; x < x1 - 1f; x += 6f)
                for (float z = z0 + 3f; z < z1 - 1f; z += 5f)
                    Place("Props/Wall Props/SM_Prop_Fire_Detector_01", new Vector3(x + 0.7f, top - 0.04f, z + 0.4f), Quaternion.Euler(90f, 0f, 0f), g);
        }

        /// <summary>The lit face of a light panel: unlit warm white, so it reads as a lamp whatever the room light.</summary>
        private static Material DiffuserMaterial()
        {
            const string path = "Assets/Settings/EF_LightDiffuser.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", new Color(1f, 0.97f, 0.9f));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ------------------------------------------------------------------ corridor

        private struct WallRun { public Vector3 A, B, Out; public float[] Gaps; public float GapHalf; }

        private static void Corridor()
        {
            var g = Group("Corridor");
            var paint = M("EF_HallDado", new Color(0.36f, 0.55f, 0.52f), 0.35f);
            var rail = M("EF_DadoRail", new Color(0.95f, 0.95f, 0.93f));
            var skirting = M("EF_Skirting", new Color(0.25f, 0.25f, 0.27f));
            var frame = M("EF_DoorFrame", new Color(0.3f, 0.31f, 0.33f), 0.5f, 0.6f);
            // inner wall faces of the floor-3 corridor and the doorways in them (centre, half width)
            var runs = new[]
            {
                (a: new Vector3(-8.9f, 0f, -7.1f), b: new Vector3(-8.9f, 0f, -13.1f), o: Vector3.right, gap: -10.5f, half: 0.7f),
                (a: new Vector3(8.9f, 0f, -7.1f), b: new Vector3(8.9f, 0f, -13.1f), o: Vector3.left, gap: -10.5f, half: 0.65f),
                (a: new Vector3(-8.9f, 0f, -13.1f), b: new Vector3(8.9f, 0f, -13.1f), o: Vector3.forward, gap: 0f, half: 0.65f),
                (a: new Vector3(-8.9f, 0f, -7.1f), b: new Vector3(8.9f, 0f, -7.1f), o: Vector3.back, gap: 0f, half: 1.0f),
            };
            foreach (var r in runs)
            {
                Vector3 dir = (r.b - r.a).normalized;
                float len = (r.b - r.a).magnitude;
                bool alongZ = Mathf.Abs(dir.z) > 0.5f;
                float gapAt = alongZ ? Mathf.Abs(r.gap - r.a.z) : Mathf.Abs(r.gap - r.a.x);
                var pieces = new[] { (s: 0f, e: gapAt - r.half), (s: gapAt + r.half, e: len) };
                foreach (var p in pieces)
                {
                    if (p.e - p.s < 0.05f) continue;
                    Vector3 mid = r.a + dir * (p.s + p.e) * 0.5f;
                    Quaternion q = Quaternion.LookRotation(r.o, Vector3.up);
                    float l = p.e - p.s;
                    BuildingBuilder.Box(g, "Dado", mid + r.o * 0.006f + Vector3.up * 0.425f, q, new Vector3(l, 0.85f, 0.01f), paint, false);
                    BuildingBuilder.Box(g, "DadoRail", mid + r.o * 0.015f + Vector3.up * 0.85f, q, new Vector3(l, 0.05f, 0.025f), rail, false);
                    BuildingBuilder.Box(g, "Skirting", mid + r.o * 0.015f + Vector3.up * 0.05f, q, new Vector3(l, 0.1f, 0.025f), skirting, false);
                    _pieces += 3;
                }
                // steel door frame around the doorway
                Vector3 c = r.a + dir * gapAt;
                float h = r.half >= 1f ? 2.52f : 2.3f;
                Quaternion fq = Quaternion.LookRotation(r.o, Vector3.up);
                foreach (float s in new[] { -1f, 1f })
                    BuildingBuilder.Box(g, "DoorJamb", c + dir * s * (r.half + 0.04f) + Vector3.up * h * 0.5f, fq, new Vector3(0.08f, h, 0.3f), frame, false);
                BuildingBuilder.Box(g, "DoorHead", c + Vector3.up * (h + 0.04f), fq, new Vector3(r.half * 2f + 0.16f, 0.08f, 0.3f), frame, false);
                _pieces += 3;
            }
            // escape plan by the lab door, "no lift" sign beside the lift, the stair names beside the stair doors
            Sign(g, "EscapePlan", "EF_Sign_EscapePlan", new Vector3(1.9f, 1.68f, -7.115f), Vector3.back, 0.8f, 0.6f, false);
            Sign(g, "NoLiftInFire", "EF_Sign_NoElevator", new Vector3(-8.885f, 1.58f, -11.75f), Vector3.right, 0.4f, 0.5f, false);
            DoorPlate(g, "CẦU THANG A", new Vector3(0.95f, 1.55f, -13.085f), Vector3.forward);
            DoorPlate(g, "CẦU THANG B", new Vector3(8.885f, 1.55f, -11.45f), Vector3.left);
            DoorPlate(g, "PHÒNG LAB 302", new Vector3(-1.35f, 1.75f, -7.115f), Vector3.back);
            // an exit sign hanging across the hall points on to the second staircase
            HangingSign(g, new Vector3(4.6f, 3.05f, -10.1f));
            HallFurniture(g);
        }

        /// <summary>Lightbox hanging from the ceiling, read by somebody walking east.</summary>
        private static void HangingSign(Transform g, Vector3 at)
        {
            Sign(g, "HangingExit", "EF_Sign_Exit_Down", at, Vector3.left, 0.8f, 0.3f, true, true);
            var rod = M("EF_Rail", new Color(0.75f, 0.75f, 0.78f), 0.7f, 0.9f);
            foreach (float z in new[] { -0.3f, 0.3f })
                BuildingBuilder.Cylinder(g, "SignRod", at + new Vector3(0.03f, 0.16f, z), at + new Vector3(0.03f, 1.42f, z), 0.012f, rod);
        }

        /// <summary>What a university hall has: benches under the windows and along the wall, plants, lockers, noticeboards, AC.</summary>
        private static void HallFurniture(Transform g)
        {
            foreach (float x in new[] { -7.1f, -4.2f, 4.2f, 7.1f }) Bench(g, new Vector3(x, 0f, -12.72f), 0f, 1.8f);
            foreach (float x in new[] { -5.6f, 5.6f }) Bench(g, new Vector3(x, 0f, -7.45f), 0f, 2.0f);
            foreach (var p in new[] { new Vector2(-8.5f, -7.5f), new Vector2(8.5f, -7.5f), new Vector2(-8.5f, -12.7f), new Vector2(8.5f, -12.7f), new Vector2(-2.6f, -7.5f) })
                Place("Props/Misc/SM_Prop_Plant_14", new Vector3(p.x, 0f, p.y), Quaternion.Euler(0f, p.x * 40f, 0f), g);
            Place("Props/Misc/SM_Prop_WaterCooler_01", new Vector3(3.3f, 0f, -7.4f), Quaternion.Euler(0f, 180f, 0f), g);
            foreach (float x in new[] { -7.1f, 7.1f }) Place("Props/Wall Props/SM_Prop_AirVent_Wall_01", new Vector3(x, 3.6f, -7.11f), Quaternion.LookRotation(Vector3.back), g);
            // pilasters break up the long walls
            var trim = M("EF_DadoRail", new Color(0.95f, 0.95f, 0.93f));
            foreach (float x in new[] { -8.75f, -5.65f, -2.0f, 2.0f, 5.65f, 8.75f })
            {
                BuildingBuilder.Box(g, "Pilaster", new Vector3(x, 2.25f, -13.06f), Quaternion.identity, new Vector3(0.3f, 4.5f, 0.1f), trim, false);
                if (Mathf.Abs(x) > 2.5f) BuildingBuilder.Box(g, "Pilaster", new Vector3(x, 2.25f, -7.14f), Quaternion.identity, new Vector3(0.3f, 4.5f, 0.1f), trim, false);
                BuildingBuilder.Box(g, "Beam", new Vector3(x, 4.32f, -10.1f), Quaternion.identity, new Vector3(0.3f, 0.3f, 6.0f), trim, false);
            }
            // a darker band in the terrazzo along the walls
            var band = M("EF_FloorBand", new Color(0.36f, 0.42f, 0.42f), 0.55f);
            foreach (float z in new[] { -7.35f, -12.85f }) BuildingBuilder.Box(g, "FloorBand", new Vector3(0f, 0.002f, z), Quaternion.identity, new Vector3(17.2f, 0.004f, 0.12f), band, false);
            foreach (float x in new[] { -8.6f, 8.6f }) BuildingBuilder.Box(g, "FloorBand", new Vector3(x, 0.002f, -10.1f), Quaternion.identity, new Vector3(0.12f, 0.004f, 5.4f), band, false);
        }

        /// <summary>A slatted wooden bench on steel legs, along x (turned by yaw).</summary>
        private static void Bench(Transform g, Vector3 at, float yaw, float length)
        {
            var wood = M("EF_Bench", Color.white, 0.3f);
            var steel = M("EF_DoorFrame", new Color(0.3f, 0.31f, 0.33f), 0.5f, 0.6f);
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < 4; i++)
                BuildingBuilder.Box(g, "BenchSlat", at + q * new Vector3(0f, 0.44f, -0.165f + i * 0.11f), q, new Vector3(length, 0.035f, 0.09f), wood, false);
            foreach (float s in new[] { -1f, 1f })
            {
                BuildingBuilder.Box(g, "BenchLeg", at + q * new Vector3(s * (length * 0.5f - 0.2f), 0.21f, -0.15f), q, new Vector3(0.05f, 0.42f, 0.05f), steel, false);
                BuildingBuilder.Box(g, "BenchLeg", at + q * new Vector3(s * (length * 0.5f - 0.2f), 0.21f, 0.15f), q, new Vector3(0.05f, 0.42f, 0.05f), steel, false);
                BuildingBuilder.Box(g, "BenchRail", at + q * new Vector3(s * (length * 0.5f - 0.2f), 0.41f, 0f), q, new Vector3(0.05f, 0.04f, 0.4f), steel, false);
            }
            _pieces++;
        }

        private static void DoorPlate(Transform g, string text, Vector3 pos, Vector3 outward)
        {
            BuildingBuilder.Box(g, "DoorPlate_" + text, pos - outward * 0.005f, Quaternion.LookRotation(outward), new Vector3(0.42f, 0.13f, 0.01f), M("EF_SignBlue", new Color(0.1f, 0.25f, 0.6f)), false);
            BuildingBuilder.Label(g, "DoorPlateText_" + text, pos + outward * 0.002f, Quaternion.LookRotation(-outward), new Vector2(0.4f, 0.11f), 0.5f, "<b>" + text + "</b>");
            _pieces++;
        }

        // ------------------------------------------------------------------ stairs

        /// <summary>Balusters under the handrails and a light fitting on each landing.</summary>
        private static void Stairwell(string name)
        {
            var well = GameObject.Find("[BUILDING_V2]/" + name);
            if (well == null) return;
            var g = Group("Stairs_" + name);
            var steel = M("EF_Rail", new Color(0.75f, 0.75f, 0.78f), 0.7f, 0.9f);
            foreach (var rail in well.GetComponentsInChildren<Handrail>(true))
            {
                var t = rail.transform;
                Vector3 a = t.position - t.up * t.localScale.y, b = t.position + t.up * t.localScale.y;
                int n = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.9f));
                for (int i = 0; i <= n; i++)
                {
                    Vector3 top = Vector3.Lerp(a, b, i / (float)n);
                    BuildingBuilder.Cylinder(g, "Baluster", top, top + Vector3.down * 0.88f, 0.03f, steel);
                    _pieces++;
                }
            }
            foreach (var lamp in well.GetComponentsInChildren<Light>(true))
            {
                var fitting = Place("Props/Roof Props/SM_Prop_Light_06", lamp.transform.position + Vector3.up * 0.15f, Quaternion.identity, g);
                if (fitting == null) continue;
            }
        }

        /// <summary>The corridor had no lamp of its own: one warm ceiling light over the light panels.</summary>
        private static void CorridorLight()
        {
            CeilingLight("CorridorCeilingLight", new Vector3(0f, 3.6f, -10.1f), 8f, 1.5f);
            foreach (float x in new[] { -6.3f, 6.3f }) CeilingLight($"CorridorCeilingLight_{x:+0;-0}", new Vector3(x, 3.6f, -10.1f), 8f, 1.5f);
            // the lab ceiling was only lit from the window: one lamp under each pair of light panels
            foreach (var p in new[] { new Vector2(-5f, -3.5f), new Vector2(5f, -3.5f), new Vector2(-5f, 2.5f), new Vector2(5f, 2.5f) })
                CeilingLight($"LabCeilingLight_{p.x:+0;-0}_{p.y:+0.0;-0.0}", new Vector3(p.x, 3.5f, p.y), 8.5f, 1.5f);
        }

        private static void CeilingLight(string name, Vector3 pos, float range, float intensity)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(_root, false);
            l.transform.position = pos;
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.color = new Color(1f, 0.96f, 0.88f);
            l.shadows = LightShadows.None;
        }

        /// <summary>Narrow windows in the outside walls of a stairwell (seen from the yard), one per half storey.</summary>
        private static void StairWindows(string name, Vector3 door, Vector3 fwd)
        {
            var g = Group("StairWindows_" + name);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            var glass = M("EF_FacadeGlass", new Color(0.22f, 0.3f, 0.36f), 0.9f, 0.3f);
            var frame = M("EF_WindowFrame", new Color(0.35f, 0.36f, 0.38f), 0.5f, 0.5f);
            for (int f = 0; f < 3; f++)
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 outward = right * side;
                    Vector3 c = door + outward * 1.52f + fwd * (BuildingBuilder.StairDepth * 0.5f + 0.4f) + Vector3.up * (-f * BuildingBuilder.Storey + 1.6f);
                    Quaternion q = Quaternion.LookRotation(outward, Vector3.up);
                    BuildingBuilder.Box(g, "StairWindowFrame", c, q, new Vector3(0.8f, 1.2f, 0.04f), frame, false);
                    BuildingBuilder.Box(g, "StairWindowGlass", c + outward * 0.015f, q, new Vector3(0.68f, 1.08f, 0.02f), glass, false);
                    _pieces += 2;
                }
        }

        // ------------------------------------------------------------------ outside

        private static void Facade()
        {
            var g = Group("Facade");
            var glass = M("EF_FacadeGlass", new Color(0.22f, 0.3f, 0.36f), 0.9f, 0.3f);
            var frame = M("EF_WindowFrameWhite", new Color(0.93f, 0.94f, 0.95f), 0.5f);
            var band = M("EF_FacadeBand", new Color(0.95f, 0.94f, 0.91f));
            var wall = M("EF_Facade", Color.white);
            var brick = M("EF_FacadeBrick", Color.white);
            float g0 = BuildingBuilder.GroundY, storey = BuildingBuilder.Storey;
            const float south = -13.3f, north = 7.2f, west = -9.2f, east = 27f, top = 12.7f;

            // the building goes on: two more storeys over the lab and the hall, a wing to the east
            BuildingBuilder.Box(g, "Upper", new Vector3(0f, (4.75f + top) / 2f, (south + north) / 2f), Quaternion.identity, new Vector3(18.4f, top - 4.75f, north - south), wall, true);
            // the hall's outside, in the colour of the front
            var openings = new List<Rect> { new Rect(9.1f - 0.65f, 0f, 1.3f, 2.3f) };
            foreach (float x in BuildingBuilder.HallWindows) openings.Add(new Rect(9.1f + x - 1f, 0.95f, 2f, 1.8f));
            BuildingBuilder.WallWithWindows(g, "HallFaceS", new Vector3(-9.1f, 0f, south - 0.015f), Vector3.right, Vector3.back, 18.2f, 4.6f, 0.03f, openings, wall, openings.Count);
            BuildingBuilder.Box(g, "Wing", new Vector3((9.2f + east) / 2f, (g0 + top) / 2f, 0f), Quaternion.identity, new Vector3(east - 9.2f, top - g0, 14.4f), wall, true);
            // stair towers and the lift shaft rise above the roof, in brick
            Vector3 a = BuildingBuilder.StairDoorA, b = BuildingBuilder.StairDoorB, l = BuildingBuilder.LiftDoor;
            float d = BuildingBuilder.StairDepth;
            BuildingBuilder.Box(g, "TowerA", new Vector3(a.x, (4.75f + top + 1.5f) / 2f, a.z - d / 2f - 0.05f), Quaternion.identity, new Vector3(3.0f, top + 1.5f - 4.75f, d + 0.3f), brick, true);
            BuildingBuilder.Box(g, "TowerB", new Vector3(b.x + d / 2f + 0.05f, (4.75f + top + 1.5f) / 2f, b.z), Quaternion.identity, new Vector3(d + 0.3f, top + 1.5f - 4.75f, 3.0f), brick, true);
            BuildingBuilder.Box(g, "TowerLift", new Vector3(l.x - 1.2f, (2.75f + top + 1.5f) / 2f, l.z), Quaternion.identity, new Vector3(2.3f, top + 1.5f - 2.75f, 1.9f), brick, true);
            foreach (var n in new[] { "StairwellA", "StairwellB" })
            {
                // brick skin outside the painted shaft walls (3 cm, visual only)
                bool isA = n == "StairwellA";
                Vector3 c = isA ? a + Vector3.back * (d / 2f) : b + Vector3.right * (d / 2f);
                float h = 4.75f - g0;
                foreach (float s in new[] { -1f, 1f })
                {
                    // the ground exit is on one side: stop above it there
                    bool exit = isA ? s < 0f : s < 0f;
                    float y0 = exit ? g0 + 2.42f : g0;
                    Vector3 off = isA ? new Vector3(s * 1.515f, 0f, 0f) : new Vector3(0f, 0f, s * 1.515f);
                    Vector3 size = isA ? new Vector3(0.03f, 4.75f - y0, d + 0.2f) : new Vector3(d + 0.2f, 4.75f - y0, 0.03f);
                    BuildingBuilder.Box(g, "TowerSkin", new Vector3(c.x, (y0 + 4.75f) / 2f, c.z) + off, Quaternion.identity, size, brick, false);
                    if (!exit) continue;
                    float len = d + 0.1f - 1.35f; // past the exit door
                    Vector3 mid = (isA ? a + Vector3.back * (1.35f + len / 2f) : b + Vector3.right * (1.35f + len / 2f)) + off;
                    BuildingBuilder.Box(g, "TowerSkin", new Vector3(mid.x, (g0 + y0) / 2f, mid.z), Quaternion.identity, isA ? new Vector3(0.03f, y0 - g0, len) : new Vector3(len, y0 - g0, 0.03f), brick, false);
                }
                _pieces += 3;
            }
            // the ends of the towers, round the stair windows, and the lift shaft below the roof
            float w0 = g0 - 0.2f, wh = 4.75f - w0;
            var holes = new List<Rect>();
            for (int m = 0; m < 2; m++) holes.Add(new Rect(1.53f - 0.8f, -storey * (m + 0.5f) + 1.0f - w0, 1.6f, 1.5f));
            BuildingBuilder.WallWithWindows(g, "TowerEndA", a + new Vector3(-1.53f, w0, -(d + 0.215f)), Vector3.right, Vector3.back, 3.06f, wh, 0.03f, holes, brick, holes.Count);
            BuildingBuilder.WallWithWindows(g, "TowerEndB", b + new Vector3(d + 0.215f, w0, -1.53f), Vector3.forward, Vector3.right, 3.06f, wh, 0.03f, holes, brick, holes.Count);
            BuildingBuilder.Box(g, "LiftSkin", new Vector3(l.x - 1.22f, (g0 - 0.05f) / 2f, l.z), Quaternion.identity, new Vector3(2.3f, -g0 - 0.05f, 1.9f), brick, false);
            BuildingBuilder.Box(g, "LiftSkin", new Vector3(l.x - 2.36f, 1.35f, l.z), Quaternion.identity, new Vector3(0.03f, 2.9f, 1.9f), brick, false);
            foreach (float s in new[] { -1f, 1f }) BuildingBuilder.Box(g, "LiftSkin", new Vector3(l.x - 1.22f, 1.35f, l.z + s * 0.94f), Quaternion.identity, new Vector3(2.3f, 2.9f, 0.03f), brick, false);
            // brick plinth along the ground floor
            BuildingBuilder.Box(g, "Plinth_S", new Vector3(0f, g0 + 0.45f, south - 0.02f), Quaternion.identity, new Vector3(18.5f, 0.9f, 0.05f), brick, false);
            BuildingBuilder.Box(g, "Plinth_W", new Vector3(west - 0.02f, g0 + 0.45f, (south + north) / 2f), Quaternion.identity, new Vector3(0.05f, 0.9f, north - south), brick, false);
            BuildingBuilder.Box(g, "Plinth_Wing", new Vector3((9.2f + east) / 2f, g0 + 0.45f, -7.22f), Quaternion.identity, new Vector3(east - 9.2f, 0.9f, 0.05f), brick, false);

            for (int f = 0; f < 5; f++)
            {
                float floor = g0 + f * storey + (f >= 3 ? 0.35f : 0f);
                // south front under and over the hall (the hall's own windows are real)
                if (f != 2)
                    foreach (float x in BuildingBuilder.HallWindows)
                        if (f > 0 || x > 0f) Window(g, new Vector3(x, floor, south), Vector3.back, glass, frame);
                for (float x = 11.2f; x < east - 1f; x += 2.9f)
                    if (x > b.x + d + 0.8f || f >= 5) Window(g, new Vector3(x, floor, -7.2f), Vector3.back, glass, frame);
                foreach (float z in new[] { -5f, -2f, 1f, 4f })
                {
                    if (f != 2) Window(g, new Vector3(west, floor, z), Vector3.left, glass, frame);
                    Window(g, new Vector3(east, floor, z), Vector3.right, glass, frame);
                }
                float by = f < 3 ? g0 + (f + 1) * storey - 0.12f : floor + storey - 0.2f;
                if (by > top) continue;
                if (f == 2) by = 4.72f;
                BuildingBuilder.Box(g, "Band_S", new Vector3(0f, by, south - 0.05f), Quaternion.identity, new Vector3(18.6f, 0.28f, 0.14f), band, false);
                BuildingBuilder.Box(g, "Band_W", new Vector3(west - 0.05f, by, (south + north) / 2f), Quaternion.identity, new Vector3(0.14f, 0.28f, north - south), band, false);
                BuildingBuilder.Box(g, "Band_Wing", new Vector3((9.2f + east) / 2f, by, -7.25f), Quaternion.identity, new Vector3(east - 9.2f, 0.28f, 0.14f), band, false);
                BuildingBuilder.Box(g, "Band_E", new Vector3(east + 0.05f, by, 0f), Quaternion.identity, new Vector3(0.14f, 0.28f, 14.5f), band, false);
                _pieces += 4;
            }
            // parapet and roof things
            BuildingBuilder.Box(g, "Parapet", new Vector3(0f, top + 0.35f, (south + north) / 2f), Quaternion.identity, new Vector3(18.8f, 0.7f, north - south + 0.4f), band, false);
            BuildingBuilder.Box(g, "Parapet", new Vector3((9.2f + east) / 2f, top + 0.35f, 0f), Quaternion.identity, new Vector3(east - 9.2f + 0.4f, 0.7f, 14.8f), band, false);
            var unit = M("EF_AcUnit", new Color(0.88f, 0.89f, 0.9f), 0.4f);
            var fan = M("EF_WindowFrame", new Color(0.35f, 0.36f, 0.38f), 0.5f, 0.5f);
            foreach (var p in new[] { new Vector2(20.4f, -4.6f), new Vector2(23.3f, -0.6f), new Vector2(20.4f, 3.4f), new Vector2(26.2f, 3.4f) }) // outdoor units under some windows
            {
                Vector3 c = new Vector3(p.x, p.y - 0.4f, -7.45f);
                BuildingBuilder.Box(g, "AcUnit", c, Quaternion.identity, new Vector3(0.85f, 0.6f, 0.34f), unit, false);
                BuildingBuilder.Cylinder(g, "AcFan", c + new Vector3(-0.12f, 0f, -0.17f), c + new Vector3(-0.12f, 0f, -0.18f), 0.46f, fan);
            }
        }

        /// <summary>The main entrance on the ground floor: glass doors, a canopy on two columns, the building's name.</summary>
        private static void Entrance()
        {
            var g = Group("Entrance");
            float y = BuildingBuilder.GroundY;
            var c = new Vector3(-5.6f, y, -13.3f);
            var band = M("EF_FacadeBand", new Color(0.95f, 0.94f, 0.91f));
            var frame = M("EF_WindowFrameWhite", new Color(0.93f, 0.94f, 0.95f), 0.5f);
            var glass = M("EF_FacadeGlass", new Color(0.22f, 0.3f, 0.36f), 0.9f, 0.3f);
            var steel = M("EF_Rail", new Color(0.75f, 0.75f, 0.78f), 0.7f, 0.9f);
            BuildingBuilder.Box(g, "DoorGlass", c + new Vector3(0f, 1.3f, -0.04f), Quaternion.identity, new Vector3(4.2f, 2.6f, 0.04f), glass, false);
            for (int i = 0; i <= 4; i++) BuildingBuilder.Box(g, "DoorPost", c + new Vector3(-2.1f + i * 1.05f, 1.3f, -0.07f), Quaternion.identity, new Vector3(0.08f, 2.6f, 0.06f), frame, false);
            foreach (float h in new[] { 2.15f, 2.62f }) BuildingBuilder.Box(g, "DoorHead", c + new Vector3(0f, h, -0.07f), Quaternion.identity, new Vector3(4.3f, 0.08f, 0.06f), frame, false);
            foreach (float x in new[] { -0.15f, 0.15f }) BuildingBuilder.Cylinder(g, "DoorPull", c + new Vector3(x, 0.9f, -0.13f), c + new Vector3(x, 1.4f, -0.13f), 0.035f, steel);
            BuildingBuilder.Box(g, "Canopy", c + new Vector3(0f, 3.05f, -1.35f), Quaternion.identity, new Vector3(5.6f, 0.26f, 2.7f), band, false);
            BuildingBuilder.Box(g, "Step", c + new Vector3(0f, 0.05f, -1.3f), Quaternion.identity, new Vector3(5.2f, 0.1f, 2.6f), M("EF_Path", Color.gray), false);
            foreach (float x in new[] { -2.4f, 2.4f }) BuildingBuilder.Cylinder(g, "Column", c + new Vector3(x, 0f, -2.4f), c + new Vector3(x, 2.95f, -2.4f), 0.26f, band);
            BuildingBuilder.Box(g, "NameBoard", c + new Vector3(0f, 3.5f, -2.55f), Quaternion.identity, new Vector3(4.4f, 0.62f, 0.08f), M("EF_NameRed", new Color(0.62f, 0.07f, 0.09f), 0.3f), false);
            BuildingBuilder.Label(g, "NameText", c + new Vector3(0f, 3.5f, -2.6f), Quaternion.identity, new Vector2(4.3f, 0.6f), 3.4f, "<b>TÒA NHÀ B1</b>");
            _pieces += 12;
        }

        private static void Sky()
        {
            const string path = "Assets/Settings/EF_Sky.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_SunSize", 0.045f);
            m.SetFloat("_AtmosphereThickness", 0.85f);
            m.SetColor("_SkyTint", new Color(0.42f, 0.52f, 0.62f));
            m.SetColor("_GroundColor", new Color(0.55f, 0.6f, 0.58f));
            m.SetFloat("_Exposure", 1.25f);
            EditorUtility.SetDirty(m);
            RenderSettings.skybox = m;
            var g = Group("Clouds");
            var white = M("EF_Cloud", Color.white, 0f);
            white.EnableKeyword("_EMISSION");
            white.SetColor("_EmissionColor", new Color(0.6f, 0.62f, 0.66f)); // no grey bellies
            EditorUtility.SetDirty(white);
            var rng = new System.Random(4);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f + (float)rng.NextDouble() * 0.3f, dist = 170f + (float)rng.NextDouble() * 90f;
                var c = Place($"Generic/SM_Generic_Cloud_0{1 + rng.Next(3)}", new Vector3(Mathf.Sin(a) * dist, 55f + (float)rng.NextDouble() * 45f, Mathf.Cos(a) * dist),
                    Quaternion.Euler(0f, a * Mathf.Rad2Deg + rng.Next(-25, 25), 0f), g, Vector3.one * (5f + (float)rng.NextDouble() * 5f));
                if (c == null) continue;
                foreach (var r in c.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = white; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            }
        }

        // ------------------------------------------------------------------ V6: lab interior, campus

        /// <summary>
        /// The lab was a bare box with a grey slab for a whiteboard: two-tone walls with skirting, a whiteboard with a
        /// lecture on it, the fire-safety rules and the escape plan by the door, a clock, ceiling air-conditioners.
        /// </summary>
        private static void LabInterior()
        {
            var g = Group("LabInterior");
            var dado = M("EF_LabDado", new Color(0.55f, 0.62f, 0.68f));
            var rail = M("EF_DadoRail", new Color(0.95f, 0.95f, 0.93f));
            var skirt = M("EF_Skirting", new Color(0.25f, 0.25f, 0.27f));
            // inner faces: north z 6.9, east x 8.9, south z -6.9 (door x -1..1); the west wall is glass
            var runs = new[]
            {
                (c: new Vector3(0f, 0f, 6.894f), len: 17.8f, o: Vector3.back, gap: 99f),
                (c: new Vector3(8.894f, 0f, 0f), len: 13.8f, o: Vector3.left, gap: 99f),
                (c: new Vector3(-5f, 0f, -6.894f), len: 7.8f, o: Vector3.forward, gap: 99f),
                (c: new Vector3(5f, 0f, -6.894f), len: 7.8f, o: Vector3.forward, gap: 99f),
            };
            foreach (var r in runs)
            {
                var q = Quaternion.LookRotation(r.o);
                BuildingBuilder.Box(g, "Dado", r.c + Vector3.up * 0.55f, q, new Vector3(r.len, 1.1f, 0.01f), dado, false);
                BuildingBuilder.Box(g, "Rail", r.c + Vector3.up * 1.1f + r.o * 0.01f, q, new Vector3(r.len, 0.05f, 0.025f), rail, false);
                BuildingBuilder.Box(g, "Skirting", r.c + Vector3.up * 0.05f + r.o * 0.01f, q, new Vector3(r.len, 0.1f, 0.025f), skirt, false);
                _pieces += 3;
            }
            var wb = GameObject.Find("Teacher_Whiteboard_Large");
            if (wb != null && wb.TryGetComponent<Renderer>(out var wr))
            {
                Bounds b = wr.bounds;
                bool thinX = b.size.x < b.size.z;
                Vector3 outward = thinX ? (b.center.x > 0 ? Vector3.left : Vector3.right) : (b.center.z > 0 ? Vector3.back : Vector3.forward);
                float w = thinX ? b.size.z : b.size.x;
                Sign(g, "Whiteboard", "EF_Whiteboard_Lecture", b.center + outward * ((thinX ? b.size.x : b.size.z) * 0.5f + 0.004f), outward, w * 0.97f, b.size.y * 0.95f, false);
            }
            Sign(g, "NoiQuyPCCC", "EF_Poster_NoiQuy", new Vector3(-3.2f, 1.6f, -6.89f), Vector3.forward, 0.6f, 0.8f, false);
            Sign(g, "EscapePlanLab", "EF_Sign_EscapePlan", new Vector3(3.7f, 1.6f, -6.89f), Vector3.forward, 0.8f, 0.6f, false);
            Sign(g, "Clock", "EF_ClockFace", new Vector3(8.89f, 3.3f, 0f), Vector3.left, 0.45f, 0.45f, false);
            Place("Props/Roof Props/SM_Bld_Ceiling_Aircon_01", new Vector3(-4f, 4.44f, 0.5f), Quaternion.identity, g);
            Place("Props/Roof Props/SM_Bld_Ceiling_Aircon_01", new Vector3(4f, 4.44f, 0.5f), Quaternion.identity, g);
        }

        /// <summary>
        /// The yard was a lawn with one building: neighbouring lecture blocks with window bands, the campus gate with its
        /// sign, a fence, the street outside, more trees and bike stands.
        /// </summary>
        private static void Campus()
        {
            var g = Group("Campus");
            float y = BuildingBuilder.GroundY;
            Block(g, "Block_West", new Vector3(-34f, y, -8f), new Vector3(14f, 17.5f, 35f), "EF_BlockCream");
            Block(g, "Block_East", new Vector3(46f, y, -14f), new Vector3(14f, 14f, 28f), "EF_BlockBrick");
            Block(g, "Block_North", new Vector3(0f, y, 34f), new Vector3(42f, 21f, 14f), "EF_BlockGrey");
            // the city around the campus: rows of houses and towers instead of the edge of the world
            BuildingBuilder.Box(g, "FarGround", new Vector3(0f, y - 0.35f, 0f), Quaternion.identity, new Vector3(700f, 0.2f, 700f), M("EF_FarGround", new Color(0.48f, 0.55f, 0.42f), 0f), false);
            var city = new System.Random(31);
            var looks = new[] { "EF_BlockCream", "EF_BlockGrey", "EF_BlockBrick" };
            foreach (var ring in new[] { (dist: 88f, n: 22, h0: 3, h1: 7), (dist: 130f, n: 26, h0: 5, h1: 13) })
                for (int i = 0; i < ring.n; i++)
                {
                    float a = (i + (float)city.NextDouble() * 0.5f) * Mathf.PI * 2f / ring.n;
                    float dist = ring.dist + (float)city.NextDouble() * 18f;
                    var size = new Vector3(3.5f * (3 + city.Next(4)), 3.5f * (ring.h0 + city.Next(ring.h1 - ring.h0)), 3.5f * (3 + city.Next(3)));
                    var at = new Vector3(Mathf.Sin(a) * dist, y, Mathf.Cos(a) * dist - 10f);
                    if (Mathf.Abs(at.z + 47f) < size.z / 2f + 7f && Mathf.Abs(at.x) < 80f) continue; // the street
                    Block(g, "City", at, size, looks[city.Next(3)], false);
                }
            // fence along the south edge, gate on the path, street beyond
            var wall = M("EF_FenceWall", new Color(0.85f, 0.82f, 0.76f));
            var rail = M("EF_FenceRail", new Color(0.2f, 0.22f, 0.25f), 0.5f, 0.6f);
            foreach (var seg in new[] { (x0: -40f, x1: -6f), (x0: -1f, x1: 40f) })
            {
                float len = seg.x1 - seg.x0, cx = (seg.x0 + seg.x1) / 2f;
                BuildingBuilder.Box(g, "FenceBase", new Vector3(cx, y + 0.3f, -40f), Quaternion.identity, new Vector3(len, 0.6f, 0.25f), wall, true);
                BuildingBuilder.Box(g, "FenceRail", new Vector3(cx, y + 1.35f, -40f), Quaternion.identity, new Vector3(len, 0.06f, 0.06f), rail, false);
                for (float x = seg.x0; x <= seg.x1; x += 2.5f)
                    BuildingBuilder.Box(g, "FencePost", new Vector3(x, y + 0.95f, -40f), Quaternion.identity, new Vector3(0.12f, 0.8f, 0.12f), rail, false);
                _pieces += 3;
            }
            var pillar = M("EF_GatePillar", new Color(0.7f, 0.66f, 0.6f));
            BuildingBuilder.Box(g, "GatePillar_W", new Vector3(-6.3f, y + 1.6f, -40f), Quaternion.identity, new Vector3(0.7f, 3.2f, 0.7f), pillar, true);
            BuildingBuilder.Box(g, "GatePillar_E", new Vector3(-0.7f, y + 1.6f, -40f), Quaternion.identity, new Vector3(0.7f, 3.2f, 0.7f), pillar, true);
            BuildingBuilder.Box(g, "GateBeam", new Vector3(-3.5f, y + 3.5f, -40f), Quaternion.identity, new Vector3(6.4f, 0.6f, 0.5f), pillar, false);
            Sign(g, "GateSign", "EF_Sign_Gate", new Vector3(-3.5f, y + 3.5f, -39.73f), Vector3.forward, 5.6f, 0.5f, false);
            BuildingBuilder.Box(g, "PathToGate", new Vector3(-3.5f, y + 0.006f, -36.4f), Quaternion.identity, new Vector3(4.6f, 0.01f, 12.4f), M("EF_Asphalt", Color.gray), false);
            BuildingBuilder.Box(g, "Drive", new Vector3(1.2f, y + 0.006f, -29.1f), Quaternion.identity, new Vector3(16f, 0.01f, 5.2f), M("EF_Asphalt", Color.gray), false);
            Kerbs(g, y);
            BuildingBuilder.Box(g, "Street", new Vector3(0f, y + 0.003f, -47f), Quaternion.identity, new Vector3(300f, 0.01f, 9f), M("EF_Asphalt", new Color(0.22f, 0.22f, 0.24f), 0.2f), false);
            var lane = M("EF_LaneMark", new Color(0.95f, 0.95f, 0.9f));
            for (float x = -120f; x <= 120f; x += 6f)
                BuildingBuilder.Box(g, "LaneMark", new Vector3(x, y + 0.01f, -47f), Quaternion.identity, new Vector3(2.5f, 0.01f, 0.15f), lane, false);
            BuildingBuilder.Box(g, "Sidewalk", new Vector3(0f, y + 0.06f, -42.2f), Quaternion.identity, new Vector3(300f, 0.12f, 2.2f), M("EF_Path", Color.gray), false);
            var rng = new System.Random(11);
            foreach (var p in new[] { new Vector2(-24f, -36f), new Vector2(-18f, 0f), new Vector2(-22f, 14f), new Vector2(20f, -34f), new Vector2(31f, 6f), new Vector2(10f, -37f), new Vector2(-12f, -37f), new Vector2(31f, -9f) })
                Place($"Generic/SM_Generic_Tree_0{1 + rng.Next(4)}", new Vector3(p.x, y, p.y), Quaternion.Euler(0f, rng.Next(360), 0f), g, Vector3.one * (1.3f + (float)rng.NextDouble() * 0.5f), true);
            for (int i = 0; i < 3; i++)
                Place("Props/Exterior/SM_Prop_BikeStand_01", new Vector3(10.5f + i * 1.2f, y, -15.2f), Quaternion.identity, g, null, true);
        }

        /// <summary>Light kerbs along the drive and the forecourt.</summary>
        private static void Kerbs(Transform g, float y)
        {
            var kerb = M("EF_FacadeBand", new Color(0.95f, 0.94f, 0.91f));
            foreach (float x in new[] { -5.85f, -1.15f }) BuildingBuilder.Box(g, "Kerb", new Vector3(x, y + 0.05f, -36f), Quaternion.identity, new Vector3(0.14f, 0.1f, 8.4f), kerb, false);
            BuildingBuilder.Box(g, "Kerb", new Vector3(4.1f, y + 0.05f, -31.75f), Quaternion.identity, new Vector3(10.4f, 0.1f, 0.14f), kerb, false);
            BuildingBuilder.Box(g, "Kerb", new Vector3(9.25f, y + 0.05f, -29.1f), Quaternion.identity, new Vector3(0.14f, 0.1f, 5.3f), kerb, false);
            BuildingBuilder.Box(g, "Kerb", new Vector3(-10.2f, y + 0.05f, -27.95f), Quaternion.identity, new Vector3(7.6f, 0.1f, 0.14f), kerb, false);
            foreach (float x in new[] { -14.05f, 12.05f }) BuildingBuilder.Box(g, "Kerb", new Vector3(x, y + 0.05f, -20.6f), Quaternion.identity, new Vector3(0.14f, 0.1f, 14.6f), kerb, false);
        }

        /// <summary>A neighbouring lecture block or a house of the city: walls with rows of windows, a parapet, a roof hut.</summary>
        private static void Block(Transform g, string name, Vector3 baseCentre, Vector3 size, string look, bool near = true)
        {
            var band = M("EF_FacadeBand", new Color(0.95f, 0.94f, 0.91f));
            var wall = BuildingBuilder.Box(g, name, baseCentre + Vector3.up * size.y / 2f, Quaternion.identity, size, M(look, Color.white), near);
            var roof = BuildingBuilder.Box(g, name + "_Parapet", baseCentre + Vector3.up * (size.y + 0.35f), Quaternion.identity, new Vector3(size.x + 0.4f, 0.7f, size.z + 0.4f), band, false);
            var hut = BuildingBuilder.Box(g, name + "_Hut", baseCentre + Vector3.up * (size.y + 1.9f) + Vector3.right * size.x * 0.2f, Quaternion.identity, new Vector3(4f, 2.6f, 3.5f), band, false);
            if (!near)
                foreach (var o in new[] { wall, roof, hut }) o.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _pieces += 3;
        }

        private static void Window(Transform g, Vector3 sillCentre, Vector3 outward, Material glass, Material frame)
        {
            Quaternion q = Quaternion.LookRotation(outward, Vector3.up);
            Vector3 c = sillCentre + Vector3.up * (0.9f + 0.75f);
            BuildingBuilder.Box(g, "WindowFrame", c, q, new Vector3(1.7f, 1.6f, 0.05f), frame, false);
            BuildingBuilder.Box(g, "WindowGlass", c + outward * 0.02f, q, new Vector3(1.55f, 1.45f, 0.03f), glass, false);
            BuildingBuilder.Box(g, "WindowMullion", c + outward * 0.04f, q, new Vector3(0.04f, 1.45f, 0.02f), frame, false);
            BuildingBuilder.Box(g, "WindowSill", sillCentre + Vector3.up * 0.86f + outward * 0.06f, q, new Vector3(1.8f, 0.05f, 0.14f), frame, false);
            _pieces += 4;
        }

        private static void Yard()
        {
            var g = Group("Yard");
            float y = BuildingBuilder.GroundY;
            var rng = new System.Random(7);
            var trees = new[]
            {
                new Vector2(-15.5f, -14f), new Vector2(-16f, -20f), new Vector2(-14f, -30f), new Vector2(-8.5f, -34f), new Vector2(2f, -35.5f),
                new Vector2(14.5f, -21.5f), new Vector2(14f, -27f), new Vector2(21f, -15f), new Vector2(-15f, -7f), new Vector2(-16f, 2f),
                new Vector2(8f, -36f), new Vector2(-19.5f, -26f), new Vector2(20f, -25f), new Vector2(26f, -12f),
            };
            foreach (var p in trees)
                Place($"Generic/SM_Generic_Tree_0{1 + rng.Next(4)}", new Vector3(p.x, y, p.y), Quaternion.Euler(0f, rng.Next(360), 0f), g, Vector3.one * (1.2f + (float)rng.NextDouble() * 0.4f), true);
            // planters with hedges and flowers along the front
            var pot = M("EF_FacadeBand", new Color(0.95f, 0.94f, 0.91f));
            foreach (var p in new[] { new Vector3(4.2f, 3.2f, -13.95f), new Vector3(7.1f, 1.8f, -13.95f), new Vector3(-8.75f, 0.9f, -14.0f), new Vector3(7.5f, 5f, -27.2f), new Vector3(-10f, 5f, -27.2f) })
            {
                BuildingBuilder.Box(g, "Planter", new Vector3(p.x, y + 0.25f, p.z), Quaternion.identity, new Vector3(p.y, 0.5f, 0.75f), pot, false);
                BuildingBuilder.Box(g, "PlanterSoil", new Vector3(p.x, y + 0.505f, p.z), Quaternion.identity, new Vector3(p.y - 0.12f, 0.01f, 0.63f), M("EF_Soil", new Color(0.3f, 0.22f, 0.15f), 0f), false);
                for (float x = -p.y / 2f + 0.45f; x <= p.y / 2f - 0.4f; x += 0.75f)
                    Place(rng.Next(3) == 0 ? "Props/Exterior/SM_Prop_Flowers_01" : "Props/Exterior/SM_Prop_Flowers_02", new Vector3(p.x + x, y + 0.5f, p.z), Quaternion.Euler(0f, rng.Next(360), 0f), g, null, false);
            }
            foreach (var p in new[] { new Vector2(-12.8f, -15.5f), new Vector2(-12.8f, -26.5f), new Vector2(10.8f, -20f), new Vector2(10.8f, -26.5f) })
                Place("Props/Exterior/SM_Prop_LampPost_01", new Vector3(p.x, y, p.y), Quaternion.LookRotation(p.x < 0f ? Vector3.right : Vector3.left), g, null, true);
            Place("Props/Exterior/SM_Prop_Benchseat_01", new Vector3(-11.6f, y, -21f), Quaternion.LookRotation(Vector3.right), g, null, true);
            Place("Props/Exterior/SM_Prop_Benchseat_01", new Vector3(8.5f, y, -18.5f), Quaternion.LookRotation(Vector3.left), g, null, true);
        }
    }
}
