using System.Collections.Generic;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using EscapeFire.Interactions;
using EscapeFire.NPC;
using EscapeFire.Player;

namespace EscapeFire.EditorTools
{
    /// <summary>
    /// V0.1 "real-life" rig (plan Phần B.0 / B.2), idempotent:
    /// human hands with finger curl instead of controller models, posture-limited walking speed, tunneling
    /// vignette on all locomotion, and near-only (hand-at-object) interaction on every PCCC interactable.
    /// </summary>
    public static class RigRealismSetup
    {
        private const string LAB = "Assets/Scenes/BasicScene.unity";
        private const string HANDS = "Assets/Samples/XR Hands/1.7.3/HandVisualizer/Models/";
        private const string ACTIONS = "Assets/Samples/XR Interaction Toolkit/3.4.1/Starter Assets/XRI Default Input Actions.inputactions";
        private const string VIGNETTE = "Assets/Samples/XR Interaction Toolkit/3.4.1/Starter Assets/TunnelingVignette/TunnelingVignette.prefab";

        [MenuItem("EscapeFire/V0/Setup Realistic Rig (Lab)")]
        public static void RunOnLab()
        {
            var scene = EditorSceneManager.OpenScene(LAB, OpenSceneMode.Single);
            var log = new List<string>();
            Apply(log);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[EscapeFire] Realistic rig: " + (log.Count > 0 ? string.Join("; ", log) : "already set up"));
        }

        public static void Apply(List<string> log)
        {
            var origin = Object.FindFirstObjectByType<XROrigin>(FindObjectsInactive.Include);
            if (origin == null) { log.Add("no XR Origin"); return; }

            if (origin.GetComponent<PostureLocomotion>() == null)
            {
                origin.gameObject.AddComponent<PostureLocomotion>();
                log.Add("PostureLocomotion on XR Origin");
            }

            SetupHand(origin, "Left Controller", true, log);
            SetupHand(origin, "Right Controller", false, log);
            SetupVignette(origin, log);
            AddNearOnlyFilters(log);
            SetupCallPoints(log);
            SetupExtinguishers(log);
            SetupBreakerPanel(log);
            SetupExitDoor(log);
            SetupEscort(log);
        }

        /// <summary>B.1-10: a weak victim is helped up by the arm and supported out, not rescued with a laser.</summary>
        private static void SetupEscort(List<string> log)
        {
            foreach (var npc in Object.FindObjectsByType<NPCSimulator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (npc.Role != NPCRole.HoaFaint) continue;
                foreach (var si in npc.GetComponents<XRSimpleInteractable>()) si.enabled = false;
                if (npc.GetComponent<EscapeFire.NPC.EscortGrip>() == null) npc.gameObject.AddComponent<EscapeFire.NPC.EscortGrip>();
                log.Add($"escort grip on {npc.name} (ray rescue removed)");
            }
        }

        // ------------------------------------------------------------------ V0.7 exit door

        /// <summary>
        /// B.1-8 / B.1-9: the heat check is done with the back of the hand (DoorHeatChecker), no ray select;
        /// each leaf has a lever handle that must be turned down before the leaf can be pushed open.
        /// </summary>
        private static void SetupExitDoor(List<string> log)
        {
            var door = Object.FindFirstObjectByType<ExitDoor>(FindObjectsInactive.Include);
            if (door == null) return;
            foreach (var si in door.GetComponents<XRSimpleInteractable>()) si.enabled = false;
            var root = door.transform.parent;
            var black = Mat("EF_ExitDoorHandle", new Color(0.8f, 0.8f, 0.78f), 0.8f, 1f);
            int n = 0;
            foreach (var hingeName in new[] { "ExitDoor_HingeLeft", "ExitDoor_HingeRight" })
            {
                var hinge = root != null ? root.Find(hingeName) : null;
                if (hinge == null) continue;
                bool left = hingeName.EndsWith("Left");
                var oldIn = hinge.Find("Handle_In");
                Vector3 handlePos = oldIn != null ? oldIn.position : hinge.position + Vector3.up;
                if (oldIn != null) oldIn.gameObject.SetActive(false);
                var pivot = Child(hinge, "EF_HandlePivotIn");
                pivot.position = handlePos;
                pivot.localRotation = Quaternion.identity;
                ClearChildren(pivot);
                float toHinge = left ? -1f : 1f; // lever points back towards the hinge, like a real lever handle
                Prim(PrimitiveType.Cube, "EF_HandleRose", pivot, Vector3.zero, Quaternion.identity, new Vector3(0.05f, 0.05f, 0.015f), black);
                Prim(PrimitiveType.Cube, "EF_HandleLever", pivot, new Vector3(toHinge * 0.06f, 0f, 0.025f), Quaternion.identity, new Vector3(0.12f, 0.022f, 0.022f), black);
                var grip = Child(pivot, "GrabPoint");
                grip.localPosition = new Vector3(toHinge * 0.08f, 0f, 0.03f);
                var handle = pivot.GetComponent<HingeGrab>();
                if (handle == null) handle = pivot.gameObject.AddComponent<HingeGrab>();
                // Pushing the lever down rotates it about the door normal; sign so that "down" is positive travel.
                handle.Configure(Vector3.forward, 0f, 45f * (left ? 1f : -1f), grip, true, 0f);
                EditorUtility.SetDirty(handle);

                var leaf = hinge.GetComponent<HingeGrab>();
                if (leaf == null) leaf = hinge.gameObject.AddComponent<HingeGrab>();
                leaf.Configure(Vector3.up, 0f, 100f * (left ? 1f : -1f), grip, false, 0f, handle, 25f);
                EditorUtility.SetDirty(leaf);
                n++;
            }
            log.Add($"exit door: back-of-hand heat check, {n} leaves with lever handles (turn, then push)");
        }

        // ------------------------------------------------------------------ V0.6 breaker panel

        /// <summary>Window glass, but hardly tinted: what is behind it must be recognised.</summary>
        private static Material ClearGlass()
        {
            const string path = "Assets/Settings/EF_ClearGlass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(BuildingBuilder.Mat("EF_WindowGlass", new Color(0.62f, 0.78f, 0.86f, 0.28f), 0.95f));
            m.SetColor("_BaseColor", new Color(0.85f, 0.93f, 0.96f, 0.08f));
            m.SetFloat("_Smoothness", 0.6f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>
        /// B.1-3: a hinged metal panel door in front of the breakers, and a real lever behind it: ON tilted up,
        /// OFF tilted down, 70 deg travel; pulled past 85 % it latches OFF. Released earlier it springs back.
        /// The old "select = toggle" shortcut is removed.
        /// </summary>
        internal static void SetupBreakerPanel(List<string> log)
        {
            var breaker = Object.FindFirstObjectByType<CircuitBreakerSwitch>(FindObjectsInactive.Include);
            if (breaker == null) return;
            Transform zone = breaker.transform;
            // the box itself is built by ElectricsBuilder on the same frame: wall, height, width, depth
            var (wall, intoWall, along) = ElectricsBuilder.BoxFrame(zone);
            Vector3 outOfWall = -intoWall;
            float width = ElectricsBuilder.BoxWidth, height = ElectricsBuilder.BoxHeight, depth = ElectricsBuilder.BoxDepth;
            var plate = zone.GetComponent<BoxCollider>(); // only the back of the box is solid: a hand has to get in
            if (plate != null)
            {
                Vector3 size = Vector3.Max(new Vector3(0.02f, height, 0.02f), new Vector3(Mathf.Abs(along.x), 0f, Mathf.Abs(along.z)) * width + new Vector3(Mathf.Abs(intoWall.x), 0f, Mathf.Abs(intoWall.z)) * 0.06f);
                Vector3 c = zone.InverseTransformVector(size);
                plate.size = new Vector3(Mathf.Abs(c.x), Mathf.Abs(c.y), Mathf.Abs(c.z));
                plate.center = zone.InverseTransformPoint(wall + outOfWall * 0.03f);
            }
            foreach (var si in zone.GetComponents<XRSimpleInteractable>()) si.enabled = false;

            var metal = Mat("EF_PanelDoor", new Color(0.62f, 0.64f, 0.66f), 0.5f, 0.6f);
            var black = Mat("EF_LeverBlack", new Color(0.05f, 0.05f, 0.05f), 0.4f);
            var red = Mat("EF_LeverRed", new Color(0.75f, 0.08f, 0.06f), 0.4f);

            // Glass door in a steel frame: the red lever behind it is seen from across the room. Hinged on one edge, swings out.
            var glass = ClearGlass();
            var doorHinge = Child(zone, "EF_PanelDoorHinge");
            doorHinge.position = wall + outOfWall * (depth + 0.008f) - along * (width * 0.5f);
            doorHinge.rotation = Quaternion.LookRotation(along, Vector3.up);
            ClearChildren(doorHinge);
            const float rim = 0.045f;
            Prim(PrimitiveType.Cube, "EF_PanelDoorLeaf", doorHinge, new Vector3(0f, 0f, width * 0.5f), Quaternion.identity, new Vector3(0.006f, height - rim, width - rim), glass);
            foreach (float s in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "EF_PanelDoorRim", doorHinge, new Vector3(0f, s * (height - rim) * 0.5f, width * 0.5f), Quaternion.identity, new Vector3(0.016f, rim, width), metal);
                Prim(PrimitiveType.Cube, "EF_PanelDoorRim", doorHinge, new Vector3(0f, 0f, width * 0.5f + s * (width - rim) * 0.5f), Quaternion.identity, new Vector3(0.016f, height, rim), metal);
            }
            Prim(PrimitiveType.Cube, "EF_PanelDoorKnob", doorHinge, new Vector3(-0.02f, 0f, width * 0.93f), Quaternion.identity, new Vector3(0.03f, 0.13f, 0.022f), black);
            var doorGrab = Child(doorHinge, "GrabPoint");
            doorGrab.localPosition = new Vector3(-0.03f, 0f, width * 0.93f);
            var door = doorHinge.GetComponent<HingeGrab>();
            if (door == null) door = doorHinge.gameObject.AddComponent<HingeGrab>();
            // Positive rotation about up turns the free edge (local +Z) out of the wall?
            float openSign = Mathf.Sign(Vector3.Dot(Quaternion.AngleAxis(90f, Vector3.up) * along, outOfWall));
            door.Configure(Vector3.up, 0f, 110f * openSign, doorGrab, false, 0f);
            EditorUtility.SetDirty(door);

            // Lever behind the door: arm sticks out of the panel, tilted up (ON); rotates about the along-wall axis.
            var leverPivot = Child(zone, "EF_BreakerLever");
            leverPivot.position = wall + outOfWall * 0.095f;
            leverPivot.rotation = Quaternion.LookRotation(outOfWall, Vector3.up);
            leverPivot.localRotation = leverPivot.localRotation * Quaternion.identity;
            ClearChildren(leverPivot);
            var arm = Child(leverPivot, "Arm");
            arm.localPosition = Vector3.zero;
            arm.localRotation = Quaternion.Euler(-35f, 0f, 0f); // tilted up = ON
            Prim(PrimitiveType.Cube, "EF_LeverHub", leverPivot, Vector3.zero, Quaternion.identity, new Vector3(0.09f, 0.05f, 0.04f), black);
            Prim(PrimitiveType.Cube, "EF_LeverBody", arm, new Vector3(0f, 0f, 0.065f), Quaternion.identity, new Vector3(0.034f, 0.022f, 0.13f), red);
            Prim(PrimitiveType.Cube, "EF_LeverTip", arm, new Vector3(0f, 0f, 0.125f), Quaternion.identity, new Vector3(0.13f, 0.034f, 0.03f), red); // cross bar for the whole hand
            var tip = Child(arm, "GrabPoint");
            tip.localPosition = new Vector3(0f, 0f, 0.12f);
            var lever = leverPivot.GetComponent<HingeGrab>();
            if (lever == null) lever = leverPivot.gameObject.AddComponent<HingeGrab>();
            // Pitching the pivot about its local X turns the arm from up (ON) to down (OFF): +70 deg.
            lever.Configure(Vector3.right, 0f, 70f, tip, true, 0.85f, door, 60f);
            UnityEditor.Events.UnityEventTools.RemovePersistentListener(lever.OnLatched, breaker.LeverPulledOff);
            UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(lever.OnLatched, breaker.LeverPulledOff);
            EditorUtility.SetDirty(lever);

            var so = new SerializedObject(breaker);
            so.FindProperty("lever").objectReferenceValue = lever;
            so.FindProperty("switchHandle").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
            log.Add("breaker panel: hinged door + 70 deg lever (latch OFF at 85 %), select shortcut removed");
        }

        // ------------------------------------------------------------------ V0.4 / V0.5 extinguishers

        /// <summary>
        /// B.1-4 / B.1-5: carry handle as grab point, wall bracket (lift to detach), one hand on the body only,
        /// a safety pin pulled by the other hand, a horn / hose nozzle held by the other hand to aim.
        /// </summary>
        public static void SetupExtinguishers(List<string> log)
        {
            foreach (var ext in Object.FindObjectsByType<FireExtinguisher>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var grab = ext.GetComponent<XRGrabInteractable>();
                if (grab == null) continue;
                Transform t = ext.transform;
                Bounds b = ModelBounds(t);

                FitBodyCollider(ext, b, log);
                var handle = Child(t, "CarryHandle");
                handle.position = new Vector3(b.center.x, b.max.y - 0.07f, b.center.z);
                handle.rotation = t.rotation;
                // The carry handle must be grabbable: a collider around it (the body collider stops lower).
                var handleCol = handle.GetComponent<BoxCollider>();
                if (handleCol == null) handleCol = handle.gameObject.AddComponent<BoxCollider>();
                Vector3 hs = handle.lossyScale;
                handleCol.size = new Vector3(0.14f / Mathf.Max(1e-4f, hs.x), 0.1f / Mathf.Max(1e-4f, hs.y), 0.1f / Mathf.Max(1e-4f, hs.z));
                handleCol.center = Vector3.zero;
                if (!grab.colliders.Contains(handleCol) && grab.colliders.Count > 0) grab.colliders.Add(handleCol);
                grab.attachTransform = handle;
                grab.useDynamicAttach = false;
                grab.attachEaseInTime = 0.2f; // heavy: follows the hand with a little lag
                grab.movementType = XRBaseInteractable.MovementType.Instantaneous; // no physics shove against the wall while hooked
                grab.throwOnDetach = false;
                EditorUtility.SetDirty(grab);

                // Order matters: the general transformer follows the hand, then the bracket constrains it.
                var general = ext.GetComponent<UnityEngine.XR.Interaction.Toolkit.Transformers.XRGeneralGrabTransformer>();
                if (general == null) general = ext.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.Transformers.XRGeneralGrabTransformer>();
                var mount = ext.GetComponent<ExtinguisherMount>();
                if (mount == null) mount = ext.gameObject.AddComponent<ExtinguisherMount>();
                var gso = new SerializedObject(grab);
                var list = gso.FindProperty("m_StartingSingleGrabTransformers");
                list.ClearArray();
                list.InsertArrayElementAtIndex(0); list.GetArrayElementAtIndex(0).objectReferenceValue = general;
                list.InsertArrayElementAtIndex(1); list.GetArrayElementAtIndex(1).objectReferenceValue = mount;
                gso.ApplyModifiedPropertiesWithoutUndo();
                var near = ext.GetComponent<NearOnlyFilter>();
                if (near != null) { near.Exclusive = true; near.Reach = 0.15f; EditorUtility.SetDirty(near); }

                Vector3 side = t.right; // the pin slides out sideways through the valve
                var pin = Child(t, "SafetyPin");
                pin.position = handle.position + side * 0.03f + t.up * 0.02f;
                pin.rotation = t.rotation;
                ClearChildren(pin);
                Prim(PrimitiveType.Cylinder, "Ring", pin, new Vector3(0.035f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.035f, 0.004f, 0.035f), Mat("EF_PinRing", new Color(0.95f, 0.8f, 0.1f)));
                Prim(PrimitiveType.Cylinder, "Rod", pin, Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.006f, 0.03f, 0.006f), Mat("EF_PinRod", new Color(0.75f, 0.75f, 0.78f), 0.8f, 1f));
                var pinComp = pin.GetComponent<ExtinguisherPin>();
                if (pinComp == null) pinComp = pin.gameObject.AddComponent<ExtinguisherPin>();
                pinComp.Configure(ext, grab, Vector3.right);
                EditorUtility.SetDirty(pinComp);

                bool co2 = ext.Type == ExtinguisherType.CO2;
                var hoseRoot = Child(t, "HoseRoot");
                hoseRoot.position = handle.position + t.up * 0.03f - side * 0.02f;
                var horn = Child(t, "Horn");
                // Hangs in its clip on the side of the bottle, pointing down.
                horn.position = new Vector3(b.center.x, b.center.y + 0.05f, b.center.z) - side * (b.extents.x + 0.035f);
                horn.rotation = Quaternion.LookRotation(Vector3.down, t.forward);
                ClearChildren(horn);
                var dark = Mat("EF_HornBlack", new Color(0.06f, 0.06f, 0.06f), 0.4f);
                Prim(PrimitiveType.Cylinder, "Grip", horn, new Vector3(0f, 0f, -0.05f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.03f, 0.04f, 0.03f), dark);
                if (co2)
                {
                    // CO2 discharge horn: a wide black cone
                    Prim(PrimitiveType.Cylinder, "Horn_Mid", horn, new Vector3(0f, 0f, 0.04f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.05f, 0.05f, 0.05f), dark);
                    Prim(PrimitiveType.Cylinder, "Horn_Mouth", horn, new Vector3(0f, 0f, 0.11f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.085f, 0.03f, 0.085f), dark);
                }
                else
                {
                    Prim(PrimitiveType.Cylinder, "Nozzle", horn, new Vector3(0f, 0f, 0.03f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.025f, 0.04f, 0.025f), dark);
                }
                var tip = Child(horn, "Tip");
                tip.localPosition = new Vector3(0f, 0f, co2 ? 0.15f : 0.08f);
                tip.localRotation = Quaternion.identity;
                var lr = horn.GetComponent<LineRenderer>();
                if (lr == null) lr = horn.gameObject.AddComponent<LineRenderer>();
                lr.sharedMaterial = Mat("EF_HoseBlack", new Color(0.04f, 0.04f, 0.04f), 0.3f);
                lr.widthMultiplier = 0.018f;
                var hornComp = horn.GetComponent<ExtinguisherHorn>();
                if (hornComp == null) hornComp = horn.gameObject.AddComponent<ExtinguisherHorn>();
                hornComp.Configure(ext, grab, hoseRoot);
                EditorUtility.SetDirty(hornComp);

                var so = new SerializedObject(ext);
                so.FindProperty("nozzle").objectReferenceValue = tip;
                so.FindProperty("fullChargeSeconds").floatValue = co2 ? 12f : 40f; // R05: CO2 MT5 >= 10 s; water ~ 40 s
                so.ApplyModifiedPropertiesWithoutUndo();
                log.Add("extinguisher '" + ext.name + "' (" + ext.Type + "): carry handle, wall bracket, pin, " + (co2 ? "CO2 horn" : "hose nozzle"));
            }
        }

        /// <summary>
        /// The bottle's own solid collider: the scene builder gave each extinguisher a default 1 x 1 x 1 m box on its
        /// root, an invisible block around it (the physics hands stop half a metre away, a dropped bottle rests on
        /// air). Fit it to the bottle body below the carry handle (the handle has its own collider).
        /// </summary>
        private static void FitBodyCollider(FireExtinguisher ext, Bounds worldModel, List<string> log)
        {
            var box = ext.GetComponent<BoxCollider>();
            if (box == null) return;
            Transform t = ext.transform;
            Vector3 min = worldModel.min, max = worldModel.max;
            max.y -= 0.12f; // stop below the carry handle
            // world AABB corners into the root's local space (the bottle stands upright, roots only turn about y)
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                Vector3 l = t.InverseTransformPoint(c);
                lo = Vector3.Min(lo, l); hi = Vector3.Max(hi, l);
            }
            Vector3 size = hi - lo;
            if (size.x > 0.6f / Mathf.Max(1e-4f, t.lossyScale.x) || size.y <= 0f) return; // not a bottle-sized model
            Vector3 oldSize = Vector3.Scale(box.size, t.lossyScale);
            box.center = (lo + hi) * 0.5f;
            box.size = size;
            EditorUtility.SetDirty(box);
            Vector3 newSize = Vector3.Scale(box.size, t.lossyScale);
            log.Add($"'{ext.name}': body collider {oldSize.x:F2}x{oldSize.y:F2}x{oldSize.z:F2} m -> {newSize.x:F2}x{newSize.y:F2}x{newSize.z:F2} m");
        }

        /// <summary>
        /// Batchmode: refit the extinguisher body colliders in the lab and lesson scenes and in the generated prefabs,
        /// without rebuilding anything else (-executeMethod EscapeFire.EditorTools.RigRealismSetup.FixExtinguisherColliders).
        /// </summary>
        public static void FixExtinguisherColliders()
        {
            var log = new List<string>();
            foreach (var path in new[] { LAB, "Assets/Scenes/01_Lesson.unity" })
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var ext in Object.FindObjectsByType<FireExtinguisher>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    FitBodyCollider(ext, ModelBounds(ext.transform), log);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            foreach (var path in new[] { "Assets/Generated/Prefabs/Extinguisher_CO2.prefab", "Assets/Generated/Prefabs/Extinguisher_WaterFoam.prefab" })
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;
                var ext = root.GetComponent<FireExtinguisher>();
                if (ext != null) FitBodyCollider(ext, ModelBounds(root.transform), log);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[EscapeFire] extinguisher colliders: " + string.Join("; ", log));
        }

        private static Bounds ModelBounds(Transform root)
        {
            bool any = false;
            Bounds b = new Bounds(root.position, Vector3.one * 0.3f);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer) continue;
                string n = r.name;
                if (n == "Ring" || n == "Rod" || n.StartsWith("Horn") || n == "Grip" || n == "Nozzle") continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static Transform Child(Transform parent, string name)
        {
            var c = parent.Find(name);
            if (c != null) return c;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                if (t.GetChild(i).name != "Tip") Object.DestroyImmediate(t.GetChild(i).gameObject);
        }

        private static void Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 worldSize, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, localRot);
            Vector3 ps = parent.lossyScale;
            go.transform.localScale = new Vector3(worldSize.x / Mathf.Max(1e-4f, ps.x), worldSize.y / Mathf.Max(1e-4f, ps.y), worldSize.z / Mathf.Max(1e-4f, ps.z));
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Material Mat(string name, Color c, float smooth = 0.4f, float metal = 0f)
        {
            string path = "Assets/Settings/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// B.1-1: a manual call point is pressed with a fingertip, ≥ 8 mm into the face, towards the wall.
        /// Grabbing it with a fist or pointing from afar does nothing.
        /// </summary>
        private static void SetupCallPoints(List<string> log)
        {
            foreach (var alarm in Object.FindObjectsByType<FireAlarmButton>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var interactable = alarm.GetComponent<XRBaseInteractable>();
                if (interactable == null) continue;
                MakePokeable(interactable, IntoWall(alarm.transform.position), CallPointTravel);
                log.Add($"call point '{alarm.name}': fingertip poke {LocalAxis(alarm.transform, IntoWall(alarm.transform.position))}");
            }
        }

        /// <summary>
        /// Makes an interactable a real push button: only the index fingertip (poke) triggers it, pressing
        /// <paramref name="travel"/> metres along <paramref name="pressDirWorld"/> past its front face.
        /// </summary>
        public static void MakePokeable(XRBaseInteractable interactable, Vector3 pressDirWorld, float travel)
        {
            var go = interactable.gameObject;
            var near = go.GetComponent<NearOnlyFilter>();
            if (near == null) { EnsureNearOnly(interactable, 0.12f); near = go.GetComponent<NearOnlyFilter>(); }
            near.PokeOnly = true;
            near.Reach = 0.12f;
            EditorUtility.SetDirty(near);

            Vector3 dir = pressDirWorld.normalized;
            PokeAxis axis = LocalAxis(go.transform, dir);
            var box = go.GetComponent<BoxCollider>();
            float faceToPivot = 0f;
            if (box != null)
            {
                Vector3 e = box.bounds.extents;
                float ext = Mathf.Abs(dir.x) * e.x + Mathf.Abs(dir.y) * e.y + Mathf.Abs(dir.z) * e.z;
                Vector3 front = box.bounds.center - dir * ext;
                // XRI selects when the fingertip reaches the interactable's pivot: shift the trigger to "face + travel".
                faceToPivot = Vector3.Dot(go.transform.position - front, dir);
                MakeFacePlate(box, axis, travel);
            }
            var poke = go.GetComponent<XRPokeFilter>();
            if (poke == null) poke = go.AddComponent<XRPokeFilter>();
            poke.pokeConfiguration = new UnityEngine.XR.Interaction.Toolkit.Filtering.PokeThresholdDatumProperty(new PokeThresholdData
            {
                pokeDirection = axis,
                interactionDepthOffset = Mathf.Max(0f, faceToPivot - travel),
                enablePokeAngleThreshold = true,
                pokeAngleThreshold = 60f
            });
            EditorUtility.SetDirty(poke);
        }

        /// <summary>
        /// XRI fires a poke when the fingertip has travelled through the whole collider along the poke axis, so the
        /// collider becomes a thin plate at the front face: its thickness is the real button travel (~9 mm).
        /// </summary>
        public const float CallPointTravel = 0.009f;

        public static void MakeFacePlate(BoxCollider box, PokeAxis axis, float travelMeters)
        {
            if (box == null) return;
            int i = axis == PokeAxis.X || axis == PokeAxis.NegativeX ? 0 : axis == PokeAxis.Y || axis == PokeAxis.NegativeY ? 1 : 2;
            float sign = axis == PokeAxis.X || axis == PokeAxis.Y || axis == PokeAxis.Z ? -1f : 1f; // front face is opposite the poke direction
            float scale = Mathf.Abs(box.transform.lossyScale[i]);
            if (scale < 1e-5f) return;
            Vector3 size = box.size, center = box.center;
            float front = center[i] + sign * size[i] * 0.5f;
            size[i] = travelMeters / scale;
            center[i] = front - sign * size[i] * 0.5f;
            box.size = size;
            box.center = center;
            EditorUtility.SetDirty(box);
        }

        /// <summary>Walls are axis-aligned: the direction from the room centre towards the wall the object hangs on.</summary>
        public static Vector3 IntoWall(Vector3 p)
        {
            Vector3 d = new Vector3(p.x, 0f, p.z);
            return Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
        }

        public static PokeAxis LocalAxis(Transform t, Vector3 worldDir)
        {
            var axes = new (Vector3 dir, PokeAxis axis)[]
            {
                (t.right, PokeAxis.X), (-t.right, PokeAxis.NegativeX), (t.up, PokeAxis.Y), (-t.up, PokeAxis.NegativeY),
                (t.forward, PokeAxis.Z), (-t.forward, PokeAxis.NegativeZ)
            };
            return axes.OrderByDescending(a => Vector3.Dot(a.dir.normalized, worldDir)).First().axis;
        }

        private static void SetupHand(XROrigin origin, string controllerName, bool left, List<string> log)
        {
            var controller = origin.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == controllerName);
            if (controller == null) { log.Add($"{controllerName} missing"); return; }
            var hand = controller.GetComponent<ControllerHand>();
            bool added = hand == null;
            if (added) hand = controller.gameObject.AddComponent<ControllerHand>();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(HANDS + (left ? "LeftHand.fbx" : "RightHand.fbx"));
            string map = left ? "XRI Left Interaction" : "XRI Right Interaction";
            hand.Configure(model, left, new InputActionProperty(Action(map, "Select Value")), new InputActionProperty(Action(map, "Activate Value")));
            EditorUtility.SetDirty(hand);
            if (added) log.Add($"hand model on {controllerName}");
        }

        private static InputActionReference Action(string map, string action) =>
            AssetDatabase.LoadAllAssetsAtPath(ACTIONS).OfType<InputActionReference>()
                .FirstOrDefault(r => r.action != null && r.action.actionMap != null && r.action.actionMap.name == map && r.action.name == action);

        private static void SetupVignette(XROrigin origin, List<string> log)
        {
            if (origin.Camera == null) return;
            var controller = origin.GetComponentInChildren<TunnelingVignetteController>(true);
            if (controller == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VIGNETTE);
                if (prefab == null) { log.Add("vignette prefab missing"); return; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, origin.Camera.transform);
                go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                controller = go.GetComponent<TunnelingVignetteController>();
                log.Add("tunneling vignette under Main Camera");
            }
            var providers = new List<LocomotionVignetteProvider>();
            foreach (var p in origin.GetComponentsInChildren<LocomotionProvider>(true))
                providers.Add(new LocomotionVignetteProvider { locomotionProvider = p, enabled = true });
            controller.locomotionVignetteProviders = providers;
            EditorUtility.SetDirty(controller);
        }

        /// <summary>Everything the learner presses, pulls or grabs in real life must be reached with the hand.</summary>
        private static void AddNearOnlyFilters(List<string> log)
        {
            int n = 0;
            var targets = new List<GameObject>();
            foreach (var c in Object.FindObjectsByType<FireAlarmButton>(FindObjectsInactive.Include, FindObjectsSortMode.None)) targets.Add(c.gameObject);
            foreach (var c in Object.FindObjectsByType<CircuitBreakerSwitch>(FindObjectsInactive.Include, FindObjectsSortMode.None)) targets.Add(c.gameObject);
            foreach (var c in Object.FindObjectsByType<DoorHeatChecker>(FindObjectsInactive.Include, FindObjectsSortMode.None)) targets.Add(c.gameObject);
            foreach (var c in Object.FindObjectsByType<FireExtinguisher>(FindObjectsInactive.Include, FindObjectsSortMode.None)) targets.Add(c.gameObject);
            foreach (var c in Object.FindObjectsByType<NPCSimulator>(FindObjectsInactive.Include, FindObjectsSortMode.None)) targets.Add(c.gameObject);
            foreach (var go in targets)
                foreach (var interactable in go.GetComponentsInChildren<XRBaseInteractable>(true))
                    if (EnsureNearOnly(interactable, go.GetComponent<NPCSimulator>() != null ? 0.35f : 0.15f)) n++;
            if (n > 0) log.Add($"near-only filter on {n} interactable(s)");
        }

        public static bool EnsureNearOnly(XRBaseInteractable interactable, float reach)
        {
            var filter = interactable.GetComponent<NearOnlyFilter>();
            bool added = filter == null;
            if (added) filter = interactable.gameObject.AddComponent<NearOnlyFilter>();
            filter.Reach = reach;
            EditorUtility.SetDirty(filter);
            var so = new SerializedObject(interactable);
            bool changed = AddToList(so.FindProperty("m_StartingHoverFilters"), filter) | AddToList(so.FindProperty("m_StartingSelectFilters"), filter);
            so.ApplyModifiedPropertiesWithoutUndo();
            return added || changed;
        }

        private static bool AddToList(SerializedProperty list, Object item)
        {
            if (list == null) return false;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == item) return false;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
            return true;
        }
    }
}
