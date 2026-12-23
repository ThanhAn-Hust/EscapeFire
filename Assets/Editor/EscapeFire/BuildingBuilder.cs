using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using EscapeFire.Core;
using EscapeFire.Hazards;
using EscapeFire.Interactions;

namespace EscapeFire.EditorTools
{
    /// <summary>
    /// V2 — the lab becomes floor 3 of a building (plan Phần D V2): two enclosed stairwells with switchback flights
    /// (ramp colliders under visible steps, 35 deg < the rig's 45 deg slope limit), landings, handrails, floor signs,
    /// emergency lights, push-bar fire doors with closers, an elevator decoy, smoke zones for the corridor and stairs,
    /// the building facade, a yard and the assembly point (new win zone). Idempotent: rebuilds "[BUILDING_V2]".
    /// </summary>
    public static class BuildingBuilder
    {
        private const string LAB = "Assets/Scenes/BasicScene.unity";
        private const string ROOT = "[BUILDING_V2]";
        private const string FONT = "Assets/TextMesh Pro/Resources/Fonts & Materials/EF_Vietnamese SDF.asset";
        public const float Storey = 4.0f;          // floor-to-floor height
        public const float GroundY = -2f * Storey; // lab = floor 3, two storeys above ground
        private const float FlightRun = 2.8f;      // 10 treads x 0.28 m
        private const int Risers = 11;             // 2.0 m / 11 = 0.18 m
        /// <summary>Deep enough for a person lying down, somebody kneeling beside them and a stretcher.</summary>
        public const float Landing = 2.6f;
        private const float HalfWidth = 1.3f;
        /// <summary>Depth of a stairwell: landing, flight, landing.</summary>
        public const float StairDepth = Landing + FlightRun + Landing;

        // ---- the floor-3 hall: along the whole south side of the lab, windows to the yard
        public const float HallHalf = 9f;       // x -9 .. 9
        public const float HallNorth = -7f, HallSouth = -13.2f;
        /// <summary>Centres of the hall windows (x), 2 m wide, from 0.95 to 2.75 m.</summary>
        public static readonly float[] HallWindows = { -7.1f, -4.2f, 4.2f, 7.1f };
        public static readonly Vector3 StairDoorA = new Vector3(0f, 0f, HallSouth);
        public static readonly Vector3 StairDoorB = new Vector3(HallHalf, 0f, -10.5f);
        public static readonly Vector3 LiftDoor = new Vector3(-HallHalf, 0f, -10.5f);

        private static Transform _root;
        private static TMP_FontAsset _font;
        private static readonly List<string> Log = new List<string>();

        [MenuItem("EscapeFire/V2/Build Building (stairs, fire doors, elevator, yard)")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(LAB, OpenSceneMode.Single);
            Build();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[EscapeFire] Building V2: " + string.Join("; ", Log));
        }

        public static void Build()
        {
            Log.Clear();
            var old = GameObject.Find(ROOT);
            if (old != null) Object.DestroyImmediate(old);
            _root = new GameObject(ROOT).transform;
            Surfaces.Apply();
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT);

            // ---- openings in the floor-3 corridor
            var green = GameObject.Find("Emergency_Stairs_Final_Exit_Door");
            if (green != null)
            {
                foreach (var r in green.GetComponentsInChildren<Renderer>()) r.enabled = false;
                foreach (var c in green.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
            Hall();

            var labSmoke = Object.FindFirstObjectByType<SmokeDensityController>(FindObjectsInactive.Include);
            var labExit = Object.FindFirstObjectByType<ExitDoor>(FindObjectsInactive.Include);
            var corridor = Zone("Smoke_Corridor", new Bounds(new Vector3(0f, 2.25f, -10.1f), new Vector3(HallHalf * 2f, 4.5f, 6.2f)));
            corridor.Configure(corridor.Space, labSmoke, null, labExit != null ? new[] { labExit } : new ExitDoor[0], new PushBarDoor[0], corridor.transform.Find("Layer"));

            var a = Stairwell("StairwellA", StairDoorA, Vector3.back, +1, corridor);
            var b = Stairwell("StairwellB", StairDoorB, Vector3.right, +1, corridor);
            Elevator(LiftDoor);
            ExitSign(new Vector3(0f, 2.55f, -13.0f), Quaternion.Euler(0f, 180f, 0f), "EXIT  ↓  CẦU THANG A");
            ExitSign(StairDoorB + new Vector3(-0.15f, 2.55f, 0f), Quaternion.Euler(0f, 90f, 0f), "EXIT  →  CẦU THANG B");
            Facade();
            AssemblyPoint(new Vector3(-7f, GroundY, -23f));
            ApplyFont();
            RescueBuilder.Build(Log); // V3 props (sink + towel, radio, victim, Minh at the lift, roll call)
            Log.Add($"stairwells A/B down to y={GroundY}, fire doors {a.Count + b.Count}, elevator decoy, smoke zones, yard + assembly point");
        }

        // ------------------------------------------------------------------ stairwell

        /// <summary>The ground exit door's distance from the stairwell's door wall.</summary>
        public const float ExitDoorAlong = 0.7f;

        /// <summary>Builds a stairwell whose top doorway is at <paramref name="door"/>; it extends along <paramref name="fwd"/>.</summary>
        private static List<PushBarDoor> Stairwell(string name, Vector3 door, Vector3 fwd, int exitSide, SmokeZone corridor)
        {
            var root = new GameObject(name).transform;
            root.SetParent(_root, false);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 L(float x, float y, float z) => door + right * x + Vector3.up * y + fwd * z;
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            float far = StairDepth;
            var concrete = Mat("EF_Concrete", new Color(0.66f, 0.66f, 0.64f));
            var stairMat = Mat("EF_StairTread", new Color(0.5f, 0.5f, 0.5f));
            var nosing = Mat("EF_StairNosing", new Color(0.95f, 0.8f, 0.1f));
            var railMat = Mat("EF_Rail", new Color(0.75f, 0.75f, 0.78f), 0.7f, 0.9f);
            var doors = new List<PushBarDoor>();

            // landings: floor landings near the door end, mid landings at the far end
            for (int f = 0; f <= 2; f++)
            {
                float y = -f * Storey;
                // landings start 0.4 m back so they close the gap under the doorway / wall thickness
                var land = Box(root, $"Landing_F{3 - f}", L(0f, y - 0.1f, (Landing - 0.4f) * 0.5f), rot, new Vector3(HalfWidth * 2f, 0.2f, Landing + 0.4f), concrete, true);
                TeleportOnly(land);
                if (f < 2)
                {
                    var mid = Box(root, $"MidLanding_{3 - f}", L(0f, y - Storey * 0.5f - 0.1f, far - Landing * 0.5f), rot, new Vector3(HalfWidth * 2f, 0.2f, Landing), concrete, true);
                    TeleportOnly(mid);
                }
                // on the inside of the near wall, readable for someone in the stairwell looking back at it
                FloorSign(root, L(0f, y + 2.62f, 0.03f), rot * Quaternion.Euler(0f, 180f, 0f), f == 2 ? "TẦNG 1 — LỐI RA" : $"TẦNG {3 - f}", f == 2);
                var lamp = new GameObject($"EmergencyLight_F{3 - f}").AddComponent<Light>();
                lamp.transform.SetParent(root, false);
                lamp.type = LightType.Point;
                lamp.range = 8f;
                lamp.intensity = 2.0f;
                lamp.color = new Color(1f, 0.95f, 0.85f);
                lamp.transform.position = L(0f, y + 2.8f, far * 0.5f);
            }

            // four flights: down-away on the left, down-back on the right, twice
            for (int k = 0; k < 4; k++)
            {
                float yTop = -k * Storey * 0.5f;
                bool away = k % 2 == 0;
                float x = away ? -HalfWidth * 0.5f : HalfWidth * 0.5f;
                float zStart = away ? Landing : Landing + FlightRun;
                float dz = away ? 1f : -1f;
                float h = Storey * 0.5f;
                for (int i = 0; i < Risers; i++)
                {
                    float stepTop = yTop - (i + 1) * h / Risers;
                    float zc = zStart + dz * (i + 0.5f) * (FlightRun / Risers);
                    float height = (stepTop - (yTop - h)) + 0.2f;
                    Box(root, $"Flight{k}_Step{i:00}", L(x, stepTop - height * 0.5f, zc), rot, new Vector3(HalfWidth - 0.05f, height, FlightRun / Risers), stairMat, false);
                    Box(root, $"Flight{k}_Nosing{i:00}", L(x, stepTop + 0.002f, zc - dz * (FlightRun / Risers) * 0.45f), rot, new Vector3(HalfWidth - 0.05f, 0.006f, 0.03f), nosing, false);
                }
                // walking surface: an invisible ramp along the step nosings
                Vector3 top = L(x, yTop, zStart), bottom = L(x, yTop - h, zStart + dz * FlightRun);
                var ramp = new GameObject($"Flight{k}_Ramp");
                ramp.transform.SetParent(root, false);
                ramp.transform.SetPositionAndRotation((top + bottom) * 0.5f + Vector3.down * 0.03f, Quaternion.LookRotation(bottom - top, Vector3.up));
                var rc = ramp.AddComponent<BoxCollider>();
                rc.size = new Vector3(HalfWidth - 0.05f, 0.06f, (bottom - top).magnitude + 0.1f);
                TeleportOnly(ramp);
                // handrail on the wall side, 0.9 m above the nosings
                float rx = away ? -HalfWidth + 0.05f : HalfWidth - 0.05f;
                Vector3 r0 = L(rx, yTop + 0.9f, zStart), r1 = L(rx, yTop - h + 0.9f, zStart + dz * FlightRun);
                var rail = Cylinder(root, $"Handrail_{k}", r0, r1, 0.045f, railMat);
                rail.AddComponent<Handrail>().Configure(r0, r1);
            }

            // the open side of the top landing (the flight below comes up under it) and the inner edge of the flights
            void Bar(string n, Vector3 a, Vector3 b, float d) => Cylinder(root, n, a, b, d, railMat);
            foreach (float h in new[] { 0.35f, 0.65f, 1.0f }) Bar("LandingGuard", L(0.02f, h, Landing), L(HalfWidth, h, Landing), h > 0.9f ? 0.045f : 0.025f);
            foreach (float gx in new[] { 0.02f, HalfWidth * 0.5f, HalfWidth - 0.03f }) Bar("LandingGuardPost", L(gx, 0f, Landing), L(gx, 1.0f, Landing), 0.04f);
            var guard = new GameObject("LandingGuardStop");
            guard.transform.SetParent(root, false);
            guard.transform.SetPositionAndRotation(L(HalfWidth * 0.5f, 0.55f, Landing), rot);
            guard.AddComponent<BoxCollider>().size = new Vector3(HalfWidth, 1.1f, 0.05f);
            for (int k = 0; k < 4; k++)
            {
                float yTop = -k * Storey * 0.5f, z0 = k % 2 == 0 ? Landing : Landing + FlightRun, z1 = k % 2 == 0 ? Landing + FlightRun : Landing;
                float ix = k % 2 == 0 ? -0.05f : 0.05f;
                Bar("InnerRail", L(ix, yTop + 0.9f, z0), L(ix, yTop - Storey * 0.5f + 0.9f, z1), 0.04f);
                for (int i = 0; i <= 4; i++)
                {
                    Vector3 p = Vector3.Lerp(L(ix, yTop, z0), L(ix, yTop - Storey * 0.5f, z1), i / 4f);
                    Bar("InnerPost", p, p + Vector3.up * 0.9f, 0.025f);
                }
            }

            // a painted band on the walls, down the flights and round the landings
            var paint = Mat("EF_HallDado", new Color(0.36f, 0.55f, 0.52f), 0.35f);
            for (int k = 0; k < 4; k++)
            {
                float yTop = -k * Storey * 0.5f, s = k % 2 == 0 ? -1f : 1f;
                Vector3 p0 = L(s * 1.294f, yTop, k % 2 == 0 ? Landing : Landing + FlightRun), p1 = L(s * 1.294f, yTop - Storey * 0.5f, k % 2 == 0 ? Landing + FlightRun : Landing);
                Sheared(root, "Band", p0, p1, -0.1f, 0.9f, rot * Vector3.right * -s, paint);
            }
            for (int f = 0; f <= 4; f++)
            {
                float y = -f * Storey * 0.5f, zc = f % 2 == 0 ? Landing * 0.5f : far - Landing * 0.5f;
                foreach (float s in new[] { -1f, 1f })
                {
                    if (f == 4 && s == exitSide) { Box(root, "Band", L(s * 1.294f, y + 0.45f, (Landing + 1.35f) * 0.5f), rot, new Vector3(0.01f, 0.9f, Landing - 1.35f), paint, false); continue; }
                    Box(root, "Band", L(s * 1.294f, y + 0.45f, zc), rot, new Vector3(0.01f, 0.9f, Landing), paint, false);
                }
                if (f % 2 == 1) Box(root, "Band", L(0f, y + 0.45f, far - 0.006f), rot, new Vector3(HalfWidth * 2f, 0.9f, 0.01f), paint, false);
            }

            // shaft walls (skip the top doorway, keep a gap for the ground exit)
            float bottomY = GroundY - 0.2f, topY = 4.5f, wallH = topY - bottomY;
            // a real window on every mid landing: daylight in, and a look at the yard on the way down
            var openings = new List<Rect>();
            for (int m = 0; m < 2; m++) openings.Add(new Rect(HalfWidth + 0.2f - 0.8f, -Storey * (m + 0.5f) + 1.0f - bottomY, 1.6f, 1.5f));
            WallWithWindows(root, "Wall_Far", L(-HalfWidth - 0.2f, bottomY, far + 0.1f), right, fwd, HalfWidth * 2f + 0.4f, wallH, 0.2f, openings, concrete);
            Box(root, "Wall_Near_Below", L(0f, (0f + bottomY) * 0.5f - 0.1f, -0.1f), rot, new Vector3(HalfWidth * 2f + 0.4f, -bottomY - 0.2f, 0.2f), concrete, true);
            Box(root, "Roof", L(0f, topY + 0.1f, far * 0.5f), rot, new Vector3(HalfWidth * 2f + 0.4f, 0.2f, far + 0.4f), concrete, true);
            for (int s = -1; s <= 1; s += 2)
            {
                float wx = s * (HalfWidth + 0.1f);
                if (s == exitSide)
                {
                    // ground exit opening 1.2 x 2.3 at the ground landing
                    float exitTop = GroundY + 2.3f;
                    Box(root, "Wall_Side_ExitTop", L(wx, (exitTop + topY) * 0.5f, far * 0.5f), rot, new Vector3(0.2f, topY - exitTop, far), concrete, true);
                    Box(root, "Wall_Side_ExitFar", L(wx, (bottomY + exitTop) * 0.5f, (1.3f + far) * 0.5f), rot, new Vector3(0.2f, exitTop - bottomY, far - 1.3f), concrete, true);
                    Box(root, "Wall_Side_ExitNear", L(wx, (bottomY + exitTop) * 0.5f, 0.05f), rot, new Vector3(0.2f, exitTop - bottomY, 0.1f), concrete, true);
                    doors.Add(FireDoor(root, "ExitDoor_Ground", L(wx, GroundY, ExitDoorAlong), Quaternion.LookRotation(right * s, Vector3.up), 1.2f, true));
                    ExitSign(L(wx - s * 0.12f, GroundY + 2.5f, ExitDoorAlong), Quaternion.LookRotation(right * s, Vector3.up), "EXIT — RA SÂN");
                }
                else Box(root, "Wall_Side_" + s, L(wx, (topY + bottomY) * 0.5f, far * 0.5f), rot, new Vector3(0.2f, wallH, far), concrete, true);
            }

            // doors: floor 3 (from the corridor, push into the stairs), floor 2 (closed)
            doors.Add(FireDoor(root, "FireDoor_F3", door + fwd * 0.0f, rot, 1.2f, true));
            FireDoor(root, "FireDoor_F2", L(0f, -Storey, -0.0f), rot, 1.2f, false);

            var zone = Zone(name + "_Smoke", new Bounds(L(0f, (topY + GroundY) * 0.5f, far * 0.5f), Abs(rot * new Vector3(HalfWidth * 2f, topY - GroundY, far))));
            zone.transform.SetParent(root, true);
            zone.Configure(zone.Space, null, corridor, new ExitDoor[0], new[] { doors[doors.Count - 1] }, zone.transform.Find("Layer"));
            return doors;
        }

        private static PushBarDoor FireDoor(Transform parent, string name, Vector3 sill, Quaternion facing, float width, bool working)
        {
            // facing: the door's forward is the push / egress direction.
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(sill, facing);
            var leafMat = Mat("EF_FireDoor", new Color(0.55f, 0.12f, 0.1f), 0.4f, 0.3f);
            var barMat = Mat("EF_Rail", new Color(0.75f, 0.75f, 0.78f), 0.7f, 0.9f);
            var pivot = new GameObject("LeafPivot").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(-width * 0.5f, 0f, 0f);
            var leaf = Box(pivot, "Leaf", pivot.TransformPoint(new Vector3(width * 0.5f, 1.1f, 0f)), facing, new Vector3(width - 0.04f, 2.2f, 0.05f), leafMat, false);
            var window = Box(pivot, "Window", pivot.TransformPoint(new Vector3(width * 0.5f, 1.55f, 0f)), facing, new Vector3(0.25f, 0.5f, 0.06f), Mat("EF_WindowGlass", new Color(0.62f, 0.78f, 0.86f, 0.28f), 0.95f), false);
            var bar = Box(pivot, "PushBar", pivot.TransformPoint(new Vector3(width * 0.55f, 1.0f, -0.07f)), facing, new Vector3(width * 0.75f, 0.06f, 0.06f), barMat, false);
            var barCol = bar.AddComponent<BoxCollider>();
            barCol.isTrigger = true;
            var blocker = root.gameObject.AddComponent<BoxCollider>();
            blocker.center = new Vector3(0f, 1.1f, 0f);
            blocker.size = new Vector3(width, 2.2f, 0.08f);
            if (!working) return null;
            var d = root.gameObject.AddComponent<PushBarDoor>();
            // opening = pushing the free edge (local +x side) forward: positive rotation about up moves +x towards -z,
            // so the leaf swings forward with a negative angle.
            d.Configure(pivot, barCol, blocker, facing * Vector3.forward, -1f);
            return d;
        }

        // ------------------------------------------------------------------ elevator

        private static void Elevator(Vector3 opening)
        {
            var root = new GameObject("Elevator").transform;
            root.SetParent(_root, false);
            var steel = Mat("EF_ElevatorSteel", new Color(0.7f, 0.72f, 0.75f), 0.8f, 0.9f);
            var car = Mat("EF_ElevatorCar", new Color(0.55f, 0.5f, 0.45f));
            Vector3 inward = Vector3.left; // the car is behind the corridor's west wall
            Vector3 c = opening + inward * 1.1f;
            Box(root, "CarFloor", c + Vector3.down * 0.05f, Quaternion.identity, new Vector3(2.0f, 0.1f, 1.6f), car, true);
            Box(root, "CarBack", c + inward * 1.0f + Vector3.up * 1.3f, Quaternion.identity, new Vector3(0.1f, 2.6f, 1.6f), car, true);
            Box(root, "CarSideN", c + new Vector3(0f, 1.3f, 0.8f), Quaternion.identity, new Vector3(2.0f, 2.6f, 0.1f), car, true);
            Box(root, "CarSideS", c + new Vector3(0f, 1.3f, -0.8f), Quaternion.identity, new Vector3(2.0f, 2.6f, 0.1f), car, true);
            Box(root, "CarCeiling", c + Vector3.up * 2.65f, Quaternion.identity, new Vector3(2.0f, 0.1f, 1.6f), car, false);
            var l = Box(root, "DoorLeft", opening + new Vector3(0.02f, 1.15f, -0.35f), Quaternion.identity, new Vector3(0.05f, 2.3f, 0.7f), steel, true);
            var r = Box(root, "DoorRight", opening + new Vector3(0.02f, 1.15f, 0.35f), Quaternion.identity, new Vector3(0.05f, 2.3f, 0.7f), steel, true);
            var trap = root.gameObject.AddComponent<ElevatorTrap>();
            trap.Configure(l.transform, r.transform, new Vector3(0f, 0f, 0.65f), new Bounds(c + Vector3.up * 1.3f, new Vector3(1.9f, 2.6f, 1.5f)));
            var btn = Box(root, "CallButton", opening + new Vector3(0.12f, 1.1f, -1.0f), Quaternion.identity, new Vector3(0.04f, 0.09f, 0.07f), Mat("EF_ElevatorButton", new Color(0.9f, 0.9f, 0.85f)), true);
            var si = btn.AddComponent<XRSimpleInteractable>();
            UnityEventTools.AddVoidPersistentListener(si.selectEntered, trap.CallPressed);
            RigRealismSetup.MakePokeable(si, Vector3.left, 0.009f);
            Box(root, "ElevatorPlate", opening + new Vector3(0.108f, 2.6f, 0f), Quaternion.identity, new Vector3(0.015f, 0.42f, 1.66f), Mat("EF_BoardDark", new Color(0.12f, 0.14f, 0.18f)), false);
            Label(root, "ElevatorSign", opening + new Vector3(0.12f, 2.6f, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector2(1.6f, 0.35f), 0.9f,
                "<b>THANG MÁY</b>\n<color=#ff5040>KHÔNG SỬ DỤNG KHI CÓ CHÁY</color>");
            Box(root, "ShaftBelow", c + Vector3.down * (-GroundY * 0.5f + 0.1f), Quaternion.identity, new Vector3(2.2f, -GroundY, 1.8f), Mat("EF_Concrete", new Color(0.66f, 0.66f, 0.64f)), true);
        }

        // ------------------------------------------------------------------ floor-3 hall

        /// <summary>
        /// The hall used to be a 6 x 6 m box without a window. Now it runs along the whole lab: 18 m, stairs A in the
        /// middle of the window wall, stairs B at the east end, the lift at the west end.
        /// </summary>
        private static void Hall()
        {
            var old = GameObject.Find("[EVACUATION_HALLWAY]");
            if (old != null)
                foreach (var t in old.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("Hallway_")) continue;
                    if (t.TryGetComponent<Renderer>(out var r)) r.enabled = false;
                    if (t.TryGetComponent<Collider>(out var c)) c.enabled = false;
                }
            var hall = new GameObject("Hall").transform;
            hall.SetParent(_root, false);
            var wall = Mat("EF_HallWall", new Color(0.93f, 0.91f, 0.86f));
            var floor = Box(hall, "Hall_Floor", new Vector3(0f, -0.1f, (HallNorth + HallSouth) * 0.5f - 0.05f), Quaternion.identity,
                new Vector3(HallHalf * 2f, 0.2f, HallNorth - HallSouth + 0.1f), Mat("EF_HallFloor", Color.white, 0.55f), true);
            TeleportOnly(floor);
            Box(hall, "Hall_Ceiling", new Vector3(0f, 4.6f, (HallNorth + HallSouth) * 0.5f), Quaternion.identity, new Vector3(HallHalf * 2f + 0.4f, 0.2f, 6.6f), wall, true);
            const float h = 4.5f;
            var south = new List<Rect> { new Rect(HallHalf - 0.65f, 0f, 1.3f, 2.3f) };
            foreach (float x in HallWindows) south.Add(new Rect(HallHalf + x - 1f, 0.95f, 2f, 1.8f));
            WallWithWindows(hall, "Hall_South", new Vector3(-HallHalf, 0f, HallSouth), Vector3.right, Vector3.back, HallHalf * 2f, h, 0.2f, south, wall, 1);
            float len = HallNorth - HallSouth;
            WallWithWindows(hall, "Hall_West", new Vector3(-HallHalf, 0f, HallSouth), Vector3.forward, Vector3.left, len, h, 0.2f, new List<Rect> { new Rect(-10.5f - HallSouth - 0.7f, 0f, 1.4f, 2.3f) }, wall, 1);
            WallWithWindows(hall, "Hall_East", new Vector3(HallHalf, 0f, HallSouth), Vector3.forward, Vector3.right, len, h, 0.2f, new List<Rect> { new Rect(-10.5f - HallSouth - 0.65f, 0f, 1.3f, 2.3f) }, wall, 1);
        }

        /// <summary>
        /// A wall from <paramref name="corner"/> (bottom, middle of the thickness) along <paramref name="along"/>, with
        /// rectangular openings (metres from the corner). The first <paramref name="doors"/> openings stay open, the
        /// others get a frame, a mullion and glass one cannot walk or reach through.
        /// </summary>
        internal static void WallWithWindows(Transform parent, string name, Vector3 corner, Vector3 along, Vector3 outward, float length, float height, float thick, List<Rect> openings, Material mat, int doors = 0)
        {
            Quaternion rot = Quaternion.LookRotation(outward, Vector3.up);
            Vector3 P(float a, float y) => corner + along * a + Vector3.up * y;
            var xs = new SortedSet<float> { 0f, length };
            foreach (var o in openings) { xs.Add(o.xMin); xs.Add(o.xMax); }
            var cuts = new List<float>(xs);
            int n = 0;
            for (int i = 1; i < cuts.Count; i++)
            {
                float a0 = cuts[i - 1], a1 = cuts[i], mid = (a0 + a1) * 0.5f;
                if (a1 - a0 < 0.01f) continue;
                var gaps = new List<Rect>();
                foreach (var o in openings) if (o.xMin < mid && o.xMax > mid) gaps.Add(o);
                gaps.Sort((p, q) => p.yMin.CompareTo(q.yMin));
                float y = 0f;
                foreach (var g in gaps)
                {
                    if (g.yMin - y > 0.01f) Box(parent, $"{name}_{n++}", P(mid, (y + g.yMin) * 0.5f), rot, new Vector3(a1 - a0, g.yMin - y, thick), mat, true);
                    y = g.yMax;
                }
                if (height - y > 0.01f) Box(parent, $"{name}_{n++}", P(mid, (y + height) * 0.5f), rot, new Vector3(a1 - a0, height - y, thick), mat, true);
            }
            var frame = Mat("EF_WindowFrameWhite", new Color(0.93f, 0.94f, 0.95f), 0.5f);
            var glass = Mat("EF_WindowGlass", new Color(0.62f, 0.78f, 0.86f, 0.28f), 0.95f);
            for (int i = doors; i < openings.Count; i++)
            {
                var o = openings[i];
                Vector3 c = P(o.center.x, o.center.y);
                Box(parent, name + "_Glass", c, rot, new Vector3(o.width, o.height, 0.03f), glass, true);
                foreach (float s in new[] { -1f, 1f })
                {
                    Box(parent, name + "_Frame", c + along * s * (o.width * 0.5f - 0.03f), rot, new Vector3(0.06f, o.height, 0.12f), frame, false);
                    Box(parent, name + "_Frame", c + Vector3.up * s * (o.height * 0.5f - 0.03f), rot, new Vector3(o.width, 0.06f, 0.12f), frame, false);
                }
                Box(parent, name + "_Frame", c, rot, new Vector3(0.05f, o.height, 0.08f), frame, false);
                Box(parent, name + "_Frame", c + Vector3.up * o.height * 0.22f, rot, new Vector3(o.width, 0.05f, 0.08f), frame, false);
                Box(parent, name + "_Sill", c + Vector3.down * (o.height * 0.5f + 0.02f), rot, new Vector3(o.width + 0.16f, 0.04f, thick + 0.16f), frame, false);
            }
        }

        // ------------------------------------------------------------------ outside

        private static void Facade()
        {
            var concrete = Mat("EF_Facade", new Color(0.72f, 0.7f, 0.66f));
            float h = -GroundY;
            Box(_root, "Facade_Lab", new Vector3(0f, GroundY + h * 0.5f - 0.2f, 0f), Quaternion.identity, new Vector3(18.4f, h, 14.4f), concrete, true);
            Box(_root, "Facade_Corridor", new Vector3(0f, GroundY + h * 0.5f - 0.2f, -10.2f), Quaternion.identity, new Vector3(HallHalf * 2f + 0.2f, h, 6.2f), concrete, true);
            var yard = Box(_root, "Yard", new Vector3(0f, GroundY - 0.1f, -10f), Quaternion.identity, new Vector3(140f, 0.2f, 140f), Mat("EF_Grass", new Color(0.32f, 0.5f, 0.28f)), true);
            TeleportOnly(yard);
            // paved forecourt in front of the building, down to the drive
            Box(_root, "Plaza", new Vector3(-1f, GroundY + 0.005f, -20.6f), Quaternion.identity, new Vector3(26f, 0.01f, 14.6f), Mat("EF_Path", new Color(0.6f, 0.58f, 0.55f)), false);
        }

        private static void AssemblyPoint(Vector3 p)
        {
            var root = new GameObject("AssemblyPoint").transform;
            root.SetParent(_root, false);
            root.position = p;
            var green = Mat("EF_AssemblyGreen", new Color(0.1f, 0.65f, 0.25f));
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Marking";
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(root, false);
            disc.transform.SetPositionAndRotation(p + Vector3.up * 0.01f, Quaternion.identity);
            disc.transform.localScale = new Vector3(5f, 0.01f, 5f);
            disc.GetComponent<Renderer>().sharedMaterial = green;
            Box(root, "SignPost", p + new Vector3(-2.3f, 0.95f, 1.7f), Quaternion.identity, new Vector3(0.08f, 1.9f, 0.08f), Mat("EF_Rail", new Color(0.75f, 0.75f, 0.78f), 0.7f, 0.9f), true);
            BuildingDressing.Sign(root, "SignBoard", "EF_Sign_Assembly", p + new Vector3(-2.3f, 2.4f, 1.7f), Vector3.forward, 0.8f, 1.0f, false, true);
            var zone = Object.FindFirstObjectByType<EvacuationExitZone>(FindObjectsInactive.Include);
            if (zone != null)
            {
                zone.transform.SetPositionAndRotation(p + Vector3.up * 1.5f, Quaternion.identity);
                zone.transform.localScale = Vector3.one;
                var box = zone.GetComponent<BoxCollider>();
                if (box != null) { box.isTrigger = true; box.center = Vector3.zero; box.size = new Vector3(5f, 3.5f, 5f); }
                EditorUtility.SetDirty(zone.transform);
                Log.Add("win zone moved to the assembly point");
            }
        }

        // ------------------------------------------------------------------ helpers

        private static SmokeZone Zone(string name, Bounds b)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.position = b.center;
            var layer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            layer.name = "Layer";
            Object.DestroyImmediate(layer.GetComponent<Collider>());
            layer.transform.SetParent(go.transform, true);
            layer.transform.position = new Vector3(b.center.x, b.max.y - 0.1f, b.center.z);
            layer.transform.localScale = new Vector3(b.size.x, 0.1f, b.size.z);
            layer.GetComponent<Renderer>().enabled = false;
            var z = go.AddComponent<SmokeZone>();
            z.Configure(b, null, null, new ExitDoor[0], new PushBarDoor[0], layer.transform);
            return z;
        }

        /// <summary>
        /// Teleport target reachable only by the teleport ray ("Teleport" interaction layer), so a hand gripping near
        /// the floor (e.g. under a victim's arms) does not grab the floor.
        /// </summary>
        private static void TeleportOnly(GameObject go)
        {
            var area = go.AddComponent<TeleportationArea>();
            area.interactionLayers = UnityEngine.XR.Interaction.Toolkit.InteractionLayerMask.GetMask("Teleport");
        }

        /// <summary>A strip on a wall whose top and bottom follow the slope from a to b (one face, seen from the normal's side).</summary>
        private static void Sheared(Transform parent, string name, Vector3 a, Vector3 b, float bottom, float top, Vector3 normal, Material mat)
        {
            var v = new[] { a + Vector3.up * bottom, a + Vector3.up * top, b + Vector3.up * top, b + Vector3.up * bottom };
            bool front = Vector3.Dot(Vector3.Cross(v[1] - v[0], v[2] - v[0]), normal) > 0f;
            var mesh = new Mesh { name = name, vertices = v, normals = new[] { normal, normal, normal, normal }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = front ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 } };
            mesh.RecalculateBounds();
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        internal static GameObject Box(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            Vector3 ps = parent != null ? parent.lossyScale : Vector3.one;
            go.transform.localScale = new Vector3(size.x / ps.x, size.y / ps.y, size.z / ps.z);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Surfaces.MetreUvs(go, size, mat);
            return go;
        }

        internal static GameObject Cylinder(Transform parent, string name, Vector3 a, Vector3 b, float diameter, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, (b - a).normalized));
            go.transform.localScale = new Vector3(diameter, (b - a).magnitude * 0.5f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void FloorSign(Transform parent, Vector3 pos, Quaternion rot, string text, bool exit)
        {
            Box(parent, "FloorSignPlate_" + text, pos, rot, new Vector3(1.0f, 0.35f, 0.02f), Mat(exit ? "EF_AssemblyGreen" : "EF_SignBlue", exit ? new Color(0.1f, 0.65f, 0.25f) : new Color(0.1f, 0.25f, 0.6f)), false);
            Label(parent, "FloorSign_" + text, pos - rot * Vector3.forward * 0.02f, rot, new Vector2(0.95f, 0.3f), 1.0f, "<b>" + text + "</b>");
        }

        private static void ExitSign(Vector3 pos, Quaternion rot, string text)
        {
            // backlit LỐI THOÁT / EXIT lightbox (V6 graphics); the arrow follows the direction in the text
            string tex = text.Contains("→") ? "EF_Sign_Exit_Right" : text.Contains("←") ? "EF_Sign_Exit_Left" : "EF_Sign_Exit_Down";
            BuildingDressing.Sign(_root, "ExitSign_" + text, tex, pos, -(rot * Vector3.forward), 0.8f, 0.3f, true);
            var glow = new GameObject("ExitGlow").AddComponent<Light>();
            glow.transform.SetParent(_root, false);
            glow.type = LightType.Point;
            glow.color = new Color(0.2f, 1f, 0.4f);
            glow.range = 2.0f;
            glow.intensity = 0.25f;
            glow.transform.position = pos - rot * Vector3.forward * 0.3f;
        }

        internal static void Label(Transform parent, string name, Vector3 pos, Quaternion rot, Vector2 size, float fontSize, string text)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            rt.SetPositionAndRotation(pos, rot);
            var t = go.AddComponent<TextMeshPro>();
            rt.sizeDelta = size;
            rt.SetPositionAndRotation(pos, rot);
            t.fontSize = fontSize;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white;
            t.text = text;
            if (_font != null) t.font = _font;
        }

        private static void ApplyFont()
        {
            if (_font == null) return;
            foreach (var t in _root.GetComponentsInChildren<TMP_Text>(true)) t.font = _font;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        internal static Material Mat(string name, Color c, float smooth = 0.3f, float metal = 0f)
        {
            string path = "Assets/Settings/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }
    }
}
