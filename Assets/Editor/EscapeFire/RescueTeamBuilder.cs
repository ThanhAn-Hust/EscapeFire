using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using EscapeFire.Interactions;
using EscapeFire.NPC;
using EscapeFire.Scenario;

namespace EscapeFire.EditorTools
{
    /// <summary>
    /// The people and vehicles the 114 call brings: two rescuers with a stretcher for Nam, the commander one reports to,
    /// a fire engine and an ambulance. Built from office characters and simple shapes (the asset pack has neither
    /// firefighters nor cars): helmet, work suit with reflective bands.
    /// </summary>
    public static class RescueTeamBuilder
    {
        private static Material M(string name, Color c, float smooth = 0.3f, float metal = 0f) => BuildingBuilder.Mat(name, c, smooth, metal);
        private static GameObject Box(Transform p, string n, Vector3 at, Quaternion q, Vector3 size, Material m, bool col = false) => BuildingBuilder.Box(p, n, at, q, size, m, col);

        // ------------------------------------------------------------------ gear

        private static readonly string[] Jacket = { "Spine_01", "Spine_02", "Spine_03", "Clavicle_L", "Clavicle_R", "Shoulder_L", "Shoulder_R", "Elbow_L", "Elbow_R" };
        private static readonly string[] Trousers = { "Hips", "UpperLeg_L", "UpperLeg_R", "LowerLeg_L", "LowerLeg_R", "Leg_L", "Leg_R" };

        /// <summary>
        /// Puts a work suit and a helmet on a character that already stands in its final pose. The suit is the character's
        /// own skin over body, arms and legs, let out by a centimetre and painted by height, so it bends with the person.
        /// </summary>
        public static void Gear(GameObject person, string suit, Color helmet, string onBack)
        {
            float floor = person.transform.position.y;
            Transform head = null, spine = null;
            foreach (var t in person.GetComponentsInChildren<Transform>())
            {
                if (t.name == "Head") head = t;
                if (t.name == "Spine_03") spine = t;
            }
            float crown = float.MinValue, back = 0f;
            var paint = Surfaces.Textured("EF_" + suit, "EF_T_" + suit, 0.12f);
            foreach (var skin in person.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || skin.sharedMesh == null) continue;
                var posed = new Mesh();
                skin.BakeMesh(posed, true);
                var at = posed.vertices;
                for (int i = 0; i < at.Length; i++)
                {
                    at[i] = skin.transform.TransformPoint(at[i]);
                    crown = Mathf.Max(crown, at[i].y);
                }
                var src = skin.sharedMesh;
                var w = src.boneWeights;
                var v = src.vertices;
                var n = src.normals;
                var worn = new bool[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    string bone = skin.bones[w[i].boneIndex0].name;
                    worn[i] = System.Array.IndexOf(Jacket, bone) >= 0 || System.Array.IndexOf(Trousers, bone) >= 0;
                    if (worn[i] && spine != null) back = Mathf.Max(back, Vector3.Dot(at[i] - spine.position, -person.transform.forward));
                }
                var tris = new List<int>();
                foreach (var tri in Chunks(src.triangles)) if (worn[tri[0]] && worn[tri[1]] && worn[tri[2]]) tris.AddRange(tri);
                Object.DestroyImmediate(posed);
                if (tris.Count == 0) continue;
                float scale = Mathf.Max(1e-4f, skin.transform.lossyScale.y);
                var smooth = Smooth(v, n);
                var uv = new Vector2[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    v[i] += smooth[i] * (0.012f / scale);
                    uv[i] = new Vector2(0.5f, Mathf.Clamp01((at[i].y - floor) / 1.8f));
                }
                var mesh = new Mesh { name = person.name + "_" + suit, indexFormat = src.indexFormat, vertices = v, normals = n, uv = uv, boneWeights = w, bindposes = src.bindposes };
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                var go = new GameObject("Suit");
                go.transform.SetParent(skin.transform.parent, false);
                go.transform.localPosition = skin.transform.localPosition;
                go.transform.localRotation = skin.transform.localRotation;
                go.transform.localScale = skin.transform.localScale;
                var r = go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = mesh;
                r.bones = skin.bones;
                r.rootBone = skin.rootBone;
                r.localBounds = skin.localBounds;
                r.sharedMaterial = paint;
            }
            Quaternion q = person.transform.rotation;
            Vector3 f = person.transform.forward;
            if (head != null)
            {
                var hard = M("EF_Helmet_" + ColorUtility.ToHtmlStringRGB(helmet), helmet, 0.6f);
                Vector3 c = new Vector3(head.position.x, crown - 0.085f, head.position.z) + f * 0.01f;
                var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                shell.name = "Helmet";
                Object.DestroyImmediate(shell.GetComponent<Collider>());
                shell.transform.SetPositionAndRotation(c, q);
                shell.transform.localScale = new Vector3(0.29f, 0.26f, 0.34f);
                shell.GetComponent<MeshFilter>().sharedMesh = Dome(shell.GetComponent<MeshFilter>().sharedMesh);
                shell.GetComponent<Renderer>().sharedMaterial = hard;
                shell.transform.SetParent(head, true);
                Box(head, "HelmetBrim", c + new Vector3(0f, -0.01f, 0f) + f * 0.17f, q * Quaternion.Euler(12f, 0f, 0f), new Vector3(0.24f, 0.014f, 0.1f), hard);
                Box(head, "HelmetRidge", c + Vector3.up * 0.055f, q, new Vector3(0.03f, 0.165f, 0.25f), hard);
            }
            if (spine != null && !string.IsNullOrEmpty(onBack))
                BuildingBuilder.Label(spine, "SuitText", new Vector3(spine.position.x, floor + 1.32f, spine.position.z) - f * (back + 0.02f), Quaternion.LookRotation(f), new Vector2(0.34f, 0.1f), 0.5f, "<b>" + onBack + "</b>");
        }

        /// <summary>The upper half of a sphere, closed below: a helmet leaves the face free.</summary>
        private static Mesh Dome(Mesh sphere)
        {
            var v = sphere.vertices;
            for (int i = 0; i < v.Length; i++) if (v[i].y < -0.06f) v[i] = new Vector3(v[i].x * 1.02f, -0.06f, v[i].z * 1.02f);
            var m = new Mesh { name = "Helmet", vertices = v, normals = sphere.normals, uv = sphere.uv, triangles = sphere.triangles };
            m.RecalculateBounds();
            return m;
        }

        private static IEnumerable<int[]> Chunks(int[] t)
        {
            for (int i = 0; i < t.Length; i += 3) yield return new[] { t[i], t[i + 1], t[i + 2] };
        }

        /// <summary>One outward direction per place: a hard-edged mesh would otherwise split open at its edges.</summary>
        private static Vector3[] Smooth(Vector3[] v, Vector3[] n)
        {
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 20000f);
            for (int i = 0; i < v.Length; i++) { var k = Key(v[i]); sum.TryGetValue(k, out var a); sum[k] = a + n[i]; }
            var r = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) r[i] = sum[Key(v[i])].normalized;
            return r;
        }

        // ------------------------------------------------------------------ stretcher team

        /// <summary>Local -> world in stairwell A: x to the right going in, y up, z away from the door.</summary>
        private static Vector3 A(float x, float y, float z) => BuildingBuilder.StairDoorA + new Vector3(-x, y, -z);

        public static void Stretcher(Transform root, VictimBody nam)
        {
            var team = new GameObject("StretcherTeam").transform;
            team.SetParent(root, false);
            float L = BuildingBuilder.Landing, m = BuildingBuilder.StairDepth - L * 0.5f, s = BuildingBuilder.Storey;
            const float w = 0.65f;
            float far = BuildingBuilder.StairDepth - L;
            var up = new[]
            {
                A(-w, -1.5f * s, m), A(-w, -1.5f * s, far), A(-w, -s, L), A(-w, -s, L * 0.5f), A(w, -s, L * 0.5f), A(w, -s, L), A(w, -0.5f * s, far),
                A(w, -0.5f * s, m), A(-w, -0.5f * s, m), A(-w, -0.5f * s, far), A(-w, 0f, L), A(-0.3f, 0f, L - 0.2f), A(0.72f, 0f, L - 0.45f), A(0.78f, 0f, 0.3f),
            };
            var down = new[]
            {
                A(0.15f, 0f, 0.4f), A(-0.1f, 0f, L * 0.75f), A(-w, 0f, L), A(-w, -0.5f * s, far), A(-w, -0.5f * s, m), A(w, -0.5f * s, m), A(w, -0.5f * s, far), A(w, -s, L),
                A(w, -s, L * 0.5f), A(-w, -s, L * 0.5f), A(-w, -s, L), A(-w, -1.5f * s, far), A(-w, -1.5f * s, m), A(w, -1.5f * s, m), A(w, -1.5f * s, far), A(w, -2f * s, L),
                A(w, -2f * s, 1.1f), A(1.0f, -2f * s, BuildingBuilder.ExitDoorAlong), A(2.4f, -2f * s, BuildingBuilder.ExitDoorAlong),
                new Vector3(-3.1f, -2f * s, -15.5f), new Vector3(-3.1f, -2f * s, -21f), new Vector3(-2.6f, -2f * s, -26.6f), new Vector3(-1.4f, -2f * s, -29f), new Vector3(1.0f, -2f * s, -29f),
            };
            var red = new Color(0.85f, 0.1f, 0.08f);
            var front = Member(team, "SM_Chr_Developer_Male_02.prefab", "Rescuer_Front", up[1], "SuitRescue", red);
            var back = Member(team, "SM_Chr_Cleaner_Male_01.prefab", "Rescuer_Back", up[0], "SuitRescue", red);
            var st = StretcherModel(team, up[0] + Vector3.up * 0.62f);
            var exit = GameObject.Find("[BUILDING_V2]").transform.Find("StairwellA/ExitDoor_Ground");
            team.gameObject.AddComponent<StretcherTeam>().Configure(nam, front.transform, back.transform, st, up, down, exit != null ? exit.GetComponent<PushBarDoor>() : null);
        }

        internal static GameObject Member(Transform parent, string prefab, string name, Vector3 at, string suit, Color helmet, string onBack = "CỨU HỘ")
        {
            // an empty parent moves; the model inside keeps its own height above the floor
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.position = at;
            var p = RescueBuilder.Person(prefab, "Person_Visual", holder);
            if (p == null) return holder.gameObject;
            LabSceneDresser.PlaceOnSurface(p, at);
            RescueBuilder.Pose(p);
            Gear(p, suit, helmet, onBack);
            return holder.gameObject;
        }

        private static Transform StretcherModel(Transform parent, Vector3 at)
        {
            var t = new GameObject("Stretcher").transform;
            t.SetParent(parent, false);
            t.position = at;
            var steel = M("EF_Rail", new Color(0.75f, 0.75f, 0.78f), 0.7f, 0.9f);
            var mat = M("EF_StretcherOrange", new Color(0.95f, 0.45f, 0.1f), 0.2f);
            var white = M("EF_Ceramic", new Color(0.92f, 0.93f, 0.95f), 0.8f);
            foreach (float x in new[] { -0.27f, 0.27f })
            {
                BuildingBuilder.Cylinder(t, "Pole", at + new Vector3(x, 0f, -1.12f), at + new Vector3(x, 0f, 1.12f), 0.035f, steel);
                foreach (float z in new[] { -1.05f, 1.05f }) BuildingBuilder.Cylinder(t, "Grip", at + new Vector3(x, 0f, z - 0.08f), at + new Vector3(x, 0f, z + 0.08f), 0.045f, M("EF_HoseBlack", new Color(0.08f, 0.08f, 0.09f)));
            }
            foreach (float z in new[] { -0.85f, 0f, 0.85f }) BuildingBuilder.Cylinder(t, "Bar", at + new Vector3(-0.27f, 0f, z), at + new Vector3(0.27f, 0f, z), 0.025f, steel);
            Box(t, "Sheet", at + Vector3.up * 0.02f, Quaternion.identity, new Vector3(0.52f, 0.03f, 1.84f), mat);
            Box(t, "Pillow", at + new Vector3(0f, 0.045f, -0.78f), Quaternion.identity, new Vector3(0.36f, 0.04f, 0.24f), white);
            return t;
        }

        // ------------------------------------------------------------------ the commander

        public static CommanderTalk Commander(Transform group, Vector3 at)
        {
            var holder = Member(group, "SM_Chr_Business_Male_03.prefab", "Commander", at, "SuitCommand", new Color(0.96f, 0.96f, 0.94f), "CHỈ HUY");
            var voice = holder.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0.85f;
            voice.minDistance = 2f;
            voice.maxDistance = 25f;
            voice.pitch = 0.92f;
            var talk = holder.AddComponent<CommanderTalk>();

            // built at the origin, facing +z; the component moves them at run time
            var bubble = EscapeFireSceneBuilder.CreateWorldCanvas("CommanderSays", Vector3.zero, new Vector2(620f, 190f));
            bubble.SetParent(group, false);
            bubble.localScale = Vector3.one * 0.001f;
            bubble.Find("Background").GetComponent<Image>().color = new Color(0.98f, 0.98f, 0.96f, 0.96f);
            bubble.Find("Background").GetComponent<Image>().raycastTarget = false;
            var tail = new GameObject("Tail", typeof(Image)).GetComponent<Image>();
            tail.transform.SetParent(bubble, false);
            tail.rectTransform.sizeDelta = new Vector2(44f, 44f);
            tail.rectTransform.anchoredPosition = new Vector2(-306f, -30f);
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tail.color = new Color(0.98f, 0.98f, 0.96f, 0.96f);
            tail.raycastTarget = false;
            var text = EscapeFireSceneBuilder.CreateText(bubble, "Words", "", 46f, Vector2.zero, new Vector2(570f, 165f));
            text.color = new Color(0.08f, 0.1f, 0.14f);
            text.enableAutoSizing = true;
            text.fontSizeMin = 30f;
            text.fontSizeMax = 46f;
            text.raycastTarget = false;

            var replies = EscapeFireSceneBuilder.CreateWorldCanvas("Replies", Vector3.zero, new Vector2(470f, 320f));
            replies.SetParent(group, false);
            replies.localScale = Vector3.one * 0.001f;
            Object.DestroyImmediate(replies.Find("Background").gameObject);
            var buttons = new List<Button>();
            var calls = new UnityEngine.Events.UnityAction[] { talk.Reply0, talk.Reply1, talk.Reply2 };
            for (int i = 0; i < 3; i++)
            {
                var b = EscapeFireSceneBuilder.CreateButton(replies, "Reply" + i, new Vector2(0f, 105f - i * 105f), calls[i], 460f, new Color(0.10f, 0.16f, 0.24f, 1f));
                b.name = "Reply_" + i;
                // solid in every state (the default "disabled" tint is half transparent), a little lighter under the ray
                b.colors = new ColorBlock { normalColor = new Color(0.8f, 0.8f, 0.8f), highlightedColor = Color.white, selectedColor = new Color(0.8f, 0.8f, 0.8f),
                    pressedColor = new Color(0.65f, 0.65f, 0.65f), disabledColor = new Color(0.8f, 0.8f, 0.8f), colorMultiplier = 1f, fadeDuration = 0.05f };
                var t = b.GetComponentInChildren<TMPro.TMP_Text>();
                t.enableAutoSizing = true;
                t.fontSizeMin = 22f;
                t.fontSizeMax = 34f;
                buttons.Add(b);
            }
            var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/EF_Vietnamese SDF.asset");
            if (font != null) foreach (var c in new[] { bubble, replies }) foreach (var t in c.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.font = font;
            talk.Configure(bubble, text, replies, buttons.ToArray(), voice);
            return talk;
        }

        // ------------------------------------------------------------------ vehicles

        public static void Vehicles(Transform root)
        {
            float y = BuildingBuilder.GroundY;
            var g = new GameObject("Vehicles").transform;
            g.SetParent(root, false);
            var amb = Ambulance(g);
            amb.Configure(new[] { new Vector3(34f, y, -45f), new Vector3(1.5f, y, -45f), new Vector3(-2.4f, y, -43.6f), new Vector3(-3.5f, y, -40f), new Vector3(-3.5f, y, -34f), new Vector3(-2.2f, y, -30.2f), new Vector3(0.6f, y, -29f), new Vector3(5.1f, y, -29f) },
                25f, Named(amb, "Wheel"), Lamps(amb, "BeaconA"), Lamps(amb, "BeaconB"), 0.38f);
            var truck = Truck(g);
            truck.Configure(new[] { new Vector3(48f, y, -45f), new Vector3(3f, y, -45f), new Vector3(-1.8f, y, -43.8f), new Vector3(-3.5f, y, -40f), new Vector3(-3.5f, y, -36.2f) },
                32f, Named(truck, "Wheel"), Lamps(truck, "BeaconA"), Lamps(truck, "BeaconB"), 0.5f);
        }

        private static Transform[] Named(Component c, string name)
        {
            var l = new List<Transform>();
            foreach (var t in c.GetComponentsInChildren<Transform>()) if (t.name == name) l.Add(t);
            return l.ToArray();
        }

        private static Renderer[] Lamps(Component c, string name)
        {
            var l = new List<Renderer>();
            foreach (var t in c.GetComponentsInChildren<Renderer>()) if (t.name == name) l.Add(t);
            return l.ToArray();
        }

        private static Material Glow(string name, Color c)
        {
            var m = M(name, c);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 2.5f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void Wheel(Transform t, float x, float z, float r)
        {
            var pivot = new GameObject("Wheel").transform;
            pivot.SetParent(t, false);
            pivot.localPosition = new Vector3(x, r, z);
            BuildingBuilder.Cylinder(pivot, "Tyre", pivot.position + Vector3.left * 0.14f, pivot.position + Vector3.right * 0.14f, r * 2f, M("EF_Tyre", new Color(0.09f, 0.09f, 0.1f), 0.2f));
            BuildingBuilder.Cylinder(pivot, "Rim", pivot.position + Vector3.left * 0.15f, pivot.position + Vector3.right * 0.15f, r * 1.1f, M("EF_Rim", new Color(0.8f, 0.81f, 0.83f), 0.6f, 0.4f));
            Box(pivot, "Hub", pivot.position, Quaternion.identity, new Vector3(0.312f, r * 0.9f, r * 0.16f), M("EF_FenceRail", new Color(0.2f, 0.22f, 0.25f), 0.5f, 0.6f));
        }

        private static void Text(Transform t, string text, Vector3 at, Vector3 outward, Vector2 size, float font, Color c)
        {
            BuildingBuilder.Label(t, "Text", at, Quaternion.LookRotation(-outward), size, font, "<b>" + text + "</b>");
            t.GetChild(t.childCount - 1).GetComponent<TMPro.TMP_Text>().color = c;
        }

        /// <summary>Built standing at the origin and facing +z.</summary>
        private static ArrivingVehicle Ambulance(Transform parent)
        {
            var t = new GameObject("Ambulance").transform;
            t.SetParent(parent, false);
            Quaternion q = Quaternion.identity;
            var white = M("EF_VanWhite", new Color(0.95f, 0.96f, 0.97f), 0.6f);
            var red = M("EF_VanRed", new Color(0.82f, 0.09f, 0.1f), 0.6f);
            var glass = M("EF_VanGlass", new Color(0.12f, 0.17f, 0.21f), 0.9f, 0.2f);
            var dark = M("EF_FenceRail", new Color(0.2f, 0.22f, 0.25f), 0.5f, 0.6f);
            Box(t, "Chassis", new Vector3(0f, 0.45f, 0.1f), q, new Vector3(1.9f, 0.3f, 5.2f), dark);
            // the back is open: floor, sides, roof
            Box(t, "Floor", new Vector3(0f, 0.63f, -0.75f), q, new Vector3(1.98f, 0.08f, 3.5f), M("EF_VanFloor", new Color(0.6f, 0.62f, 0.64f)));
            foreach (float x in new[] { -0.99f, 0.99f })
            {
                Box(t, "Side", new Vector3(x, 1.6f, -0.75f), q, new Vector3(0.06f, 2.0f, 3.5f), white);
                Box(t, "Stripe", new Vector3(x * 1.035f, 1.25f, -0.2f), q, new Vector3(0.02f, 0.24f, 4.6f), red);
                Box(t, "Window", new Vector3(x * 1.035f, 2.0f, 0.2f), q, new Vector3(0.02f, 0.5f, 1.0f), glass);
                Box(t, "RearDoor", new Vector3(x * 1.42f, 1.6f, -2.5f), Quaternion.Euler(0f, x > 0f ? -8f : 8f, 0f), new Vector3(0.92f, 1.95f, 0.06f), white);
                Box(t, "RearGlass", new Vector3(x * 1.42f, 2.0f, -2.545f), Quaternion.Euler(0f, x > 0f ? -8f : 8f, 0f), new Vector3(0.55f, 0.5f, 0.02f), glass);
                Text(t, "CẤP CỨU 115", new Vector3(x * 1.05f, 1.58f, -1.0f), Vector3.right * Mathf.Sign(x), new Vector2(2.2f, 0.4f), 2.6f, new Color(0.82f, 0.09f, 0.1f));
                Box(t, "Headlight", new Vector3(x * 0.78f, 0.85f, 2.71f), q, new Vector3(0.3f, 0.18f, 0.04f), M("EF_Lamp", new Color(1f, 0.98f, 0.88f), 0.8f));
                Box(t, "Bench", new Vector3(x * 0.72f, 0.9f, -0.75f), q, new Vector3(0.42f, 0.45f, 2.6f), M("EF_SignBlue", new Color(0.1f, 0.25f, 0.6f)));
            }
            Box(t, "Roof", new Vector3(0f, 2.62f, -0.75f), q, new Vector3(2.04f, 0.08f, 3.5f), white);
            Box(t, "Bulkhead", new Vector3(0f, 1.6f, 1.0f), q, new Vector3(1.98f, 2.0f, 0.06f), white);
            Box(t, "Inside", new Vector3(0f, 2.55f, -0.75f), q, new Vector3(1.2f, 0.03f, 2.4f), Glow("EF_VanLamp", new Color(1f, 0.98f, 0.92f)));
            Box(t, "Cab", new Vector3(0f, 1.2f, 1.75f), q, new Vector3(1.94f, 1.2f, 1.45f), white);
            Box(t, "CabTop", new Vector3(0f, 2.0f, 1.5f), q, new Vector3(1.86f, 0.6f, 0.95f), white);
            Box(t, "Windscreen", new Vector3(0f, 1.98f, 2.06f), Quaternion.Euler(-32f, 0f, 0f), new Vector3(1.7f, 0.72f, 0.05f), glass);
            foreach (float x in new[] { -0.95f, 0.95f }) Box(t, "CabWindow", new Vector3(x, 1.95f, 1.55f), q, new Vector3(0.02f, 0.45f, 0.75f), glass);
            Box(t, "Bonnet", new Vector3(0f, 1.0f, 2.55f), q, new Vector3(1.9f, 0.6f, 0.3f), white);
            Box(t, "Bumper", new Vector3(0f, 0.55f, 2.72f), q, new Vector3(1.96f, 0.24f, 0.12f), dark);
            Box(t, "BeaconA", new Vector3(-0.45f, 2.78f, 0.75f), q, new Vector3(0.6f, 0.16f, 0.24f), Glow("EF_BeaconBlue", new Color(0.1f, 0.35f, 1f)));
            Box(t, "BeaconB", new Vector3(0.45f, 2.78f, 0.75f), q, new Vector3(0.6f, 0.16f, 0.24f), Glow("EF_BeaconRed", new Color(1f, 0.08f, 0.05f)));
            Box(t, "BeaconBar", new Vector3(0f, 2.71f, 0.75f), q, new Vector3(1.6f, 0.06f, 0.28f), dark);
            foreach (float x in new[] { -0.9f, 0.9f }) foreach (float z in new[] { -1.5f, 1.85f }) Wheel(t, x, z, 0.38f);
            var stop = t.gameObject.AddComponent<BoxCollider>();
            stop.center = new Vector3(0f, 1.4f, 0.1f);
            stop.size = new Vector3(2f, 2.6f, 5.2f);
            return t.gameObject.AddComponent<ArrivingVehicle>();
        }

        private static ArrivingVehicle Truck(Transform parent)
        {
            var t = new GameObject("FireEngine").transform;
            t.SetParent(parent, false);
            Quaternion q = Quaternion.identity;
            var red = M("EF_TruckRed", new Color(0.78f, 0.06f, 0.05f), 0.65f);
            var white = M("EF_VanWhite", new Color(0.95f, 0.96f, 0.97f), 0.6f);
            var glass = M("EF_VanGlass", new Color(0.12f, 0.17f, 0.21f), 0.9f, 0.2f);
            var dark = M("EF_FenceRail", new Color(0.2f, 0.22f, 0.25f), 0.5f, 0.6f);
            var steel = M("EF_Rail", new Color(0.75f, 0.75f, 0.78f), 0.7f, 0.9f);
            var shutter = M("EF_Shutter", new Color(0.78f, 0.8f, 0.82f), 0.5f, 0.5f);
            var yellow = M("EF_TruckYellow", new Color(0.98f, 0.82f, 0.1f), 0.5f);
            Box(t, "Chassis", new Vector3(0f, 0.62f, 0f), q, new Vector3(2.3f, 0.35f, 7.6f), dark);
            Box(t, "Body", new Vector3(0f, 1.9f, -1.35f), q, new Vector3(2.45f, 2.3f, 4.9f), red);
            Box(t, "Cab", new Vector3(0f, 1.75f, 2.5f), q, new Vector3(2.4f, 2.0f, 2.5f), red);
            Box(t, "CabRoof", new Vector3(0f, 2.82f, 2.4f), q, new Vector3(2.3f, 0.16f, 2.3f), white);
            Box(t, "Windscreen", new Vector3(0f, 2.15f, 3.77f), q, new Vector3(2.1f, 0.85f, 0.04f), glass);
            Box(t, "Bumper", new Vector3(0f, 0.7f, 3.86f), q, new Vector3(2.45f, 0.36f, 0.24f), white);
            Box(t, "Grille", new Vector3(0f, 1.25f, 3.77f), q, new Vector3(1.2f, 0.42f, 0.04f), dark);
            Text(t, "CHỮA CHÁY", new Vector3(0f, 1.6f, 3.8f), Vector3.forward, new Vector2(1.8f, 0.3f), 2.0f, Color.white);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 o = Vector3.right * s;
                Box(t, "CabWindow", new Vector3(s * 1.205f, 2.15f, 2.95f), q, new Vector3(0.02f, 0.75f, 0.85f), glass);
                Box(t, "CabWindow", new Vector3(s * 1.205f, 2.15f, 1.9f), q, new Vector3(0.02f, 0.75f, 0.85f), glass);
                Box(t, "Stripe", new Vector3(s * 1.235f, 1.05f, 0f), q, new Vector3(0.02f, 0.16f, 7.4f), yellow);
                for (int i = 0; i < 3; i++)
                {
                    Box(t, "Shutter", new Vector3(s * 1.235f, 1.95f, 0.4f - i * 1.55f), q, new Vector3(0.03f, 1.25f, 1.3f), shutter);
                    for (int k = 0; k < 5; k++) Box(t, "ShutterLine", new Vector3(s * 1.252f, 1.5f + k * 0.22f, 0.4f - i * 1.55f), q, new Vector3(0.01f, 0.02f, 1.3f), dark);
                }
                Text(t, "CỨU HỎA 114", new Vector3(s * 1.245f, 2.82f, -1.3f), o, new Vector2(3.2f, 0.4f), 2.6f, Color.white);
                Box(t, "Headlight", new Vector3(s * 0.95f, 1.25f, 3.78f), q, new Vector3(0.34f, 0.24f, 0.04f), M("EF_Lamp", new Color(1f, 0.98f, 0.88f), 0.8f));
                BuildingBuilder.Cylinder(t, "LadderSide", new Vector3(s * 0.3f, 3.3f, -3.6f), new Vector3(s * 0.3f, 3.3f, 1.4f), 0.06f, steel);
                foreach (float z in new[] { -2.4f, 2.6f }) Wheel(t, s * 1.08f, z, 0.5f);
            }
            for (float z = -3.4f; z <= 1.3f; z += 0.35f) BuildingBuilder.Cylinder(t, "LadderRung", new Vector3(-0.3f, 3.3f, z), new Vector3(0.3f, 3.3f, z), 0.035f, steel);
            foreach (float z in new[] { -3f, 0.7f }) Box(t, "LadderRest", new Vector3(0f, 3.16f, z), q, new Vector3(0.8f, 0.22f, 0.08f), dark);
            Box(t, "BeaconA", new Vector3(-0.6f, 3.0f, 3.0f), q, new Vector3(0.7f, 0.2f, 0.28f), Glow("EF_BeaconRed", new Color(1f, 0.08f, 0.05f)));
            Box(t, "BeaconB", new Vector3(0.6f, 3.0f, 3.0f), q, new Vector3(0.7f, 0.2f, 0.28f), Glow("EF_BeaconBlue", new Color(0.1f, 0.35f, 1f)));
            var stop = t.gameObject.AddComponent<BoxCollider>();
            stop.center = new Vector3(0f, 1.7f, 0f);
            stop.size = new Vector3(2.5f, 3f, 7.7f);
            return t.gameObject.AddComponent<ArrivingVehicle>();
        }
    }
}
