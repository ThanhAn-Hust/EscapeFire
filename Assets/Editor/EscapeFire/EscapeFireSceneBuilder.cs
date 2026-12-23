using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;
using EscapeFire.Analytics;
using EscapeFire.Core;
using EscapeFire.Hazards;
using EscapeFire.Interactions;
using EscapeFire.Scenario;
using EscapeFire.UI;

namespace EscapeFire.EditorTools
{
    /// <summary>
    /// One-click scene setup for milestone M1 (menu: EscapeFire/...).
    /// Generates 00_MainMenu and 02_AAR_Evaluation, wires the lab scene, and fixes Build Settings order.
    /// Safe to re-run: generated scenes are overwritten, lab wiring only adds what is missing.
    /// </summary>
    public static class EscapeFireSceneBuilder
    {
        private const string SCENES_DIR = "Assets/Scenes";
        private const string XR_ORIGIN_PREFAB = "Assets/VRTemplateAssets/Prefabs/Setup/Complete XR Origin Set Up Variant.prefab";
        internal static string MenuPath => $"{SCENES_DIR}/{SceneNames.MAIN_MENU}.unity";
        private static string LabPath => $"{SCENES_DIR}/{SceneNames.LAB}.unity";
        internal static string AARPath => $"{SCENES_DIR}/{SceneNames.AAR}.unity";

        [MenuItem("EscapeFire/M1/Build Everything (Menu + AAR + Wire Lab + Build Settings)")]
        public static void BuildEverything()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildMainMenuScene();
            BuildAARScene();
            WireLabScene();
            ApplyBuildSettings();
            EditorSceneManager.OpenScene(MenuPath);
            Debug.Log("[EscapeFire] M1 scenes built. Press Play in 00_MainMenu to run the full loop.");
        }

        [MenuItem("EscapeFire/M1/Build Main Menu Scene")]
        public static void BuildMainMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateEnvironment("Lobby (5m x 5m)", new Color(0.82f, 0.80f, 0.76f));
            var canvas = CreateWorldCanvas("MainMenuCanvas", new Vector3(0f, 1.45f, 1.2f), new Vector2(1000f, 980f));

            var controllerGo = new GameObject("[MainMenu]");
            var menu = controllerGo.AddComponent<MainMenuController>();

            // V6: the menu and the final quiz share the board; one panel is shown at a time
            var menuPanel = CreatePanel(canvas, "MenuPanel", new Color(0f, 0f, 0f, 0f));
            CreateText(menuPanel, "Title", "DIỄN TẬP PCCC THỰC TẾ ẢO\nPhòng Lab Máy tính", 54, new Vector2(0f, 395f), new Vector2(950f, 150f));
            var status = CreateText(menuPanel, "Status", "", 25, new Vector2(0f, 255f), new Vector2(980f, 120f));
            SetPrivateField(menu, "statusText", status);

            CreateButton(menuPanel, "XÁC NHẬN CHIỀU CAO (đứng thẳng)", new Vector2(0f, 135f), menu.CalibrateHeight);
            CreateButton(menuPanel, "1. BÀI GIẢNG (bắt đầu từ đây)", new Vector2(0f, 35f), menu.StartLesson, 700f, new Color(0.15f, 0.45f, 0.75f));
            var courseGo = new GameObject("[Course]");
            var course = courseGo.AddComponent<CourseMenuController>();
            CreateButton(menuPanel, "2. KHOÁ HỌC: 6 MÀN DIỄN TẬP", new Vector2(0f, -65f), course.Show, 700f, new Color(0.75f, 0.15f, 0.12f));
            var quizGo = new GameObject("[FinalQuiz]");
            var quiz = quizGo.AddComponent<FinalQuizController>();
            CreateButton(menuPanel, "3. TRẮC NGHIỆM TỔNG (12 câu)", new Vector2(0f, -165f), quiz.Begin, 700f, new Color(0.1f, 0.5f, 0.45f));
            CreateButton(menuPanel, "4. THỬ THÁCH PHÒNG LẠ", new Vector2(0f, -265f), menu.StartGeneratedRoom, 700f, new Color(0.45f, 0.25f, 0.65f));
            // CC BY 4.0 attribution of the Mentor's voice (Piper vi_VN-vais1000, VAIS-1000 corpus)
            CreateText(menuPanel, "Credits", "Giọng Mentor: Piper (MIT) · dữ liệu giọng VAIS-1000 (CC BY 4.0)", 16, new Vector2(0f, -460f), new Vector2(960f, 30f)).color = new Color(0.6f, 0.65f, 0.72f);

            // V6 course board: six level cards, the briefing of the chosen level, start / back
            var coursePanel = CreatePanel(canvas, "CoursePanel", new Color(0.05f, 0.08f, 0.12f, 0.95f));
            CreateText(coursePanel, "CourseTitle", "KHOÁ HỌC PCCC — 6 MÀN", 34, new Vector2(0f, 430f), new Vector2(960f, 60f)).color = new Color(1f, 0.82f, 0.5f);
            var levelButtons = new Button[6];
            UnityAction[] select = { course.Select0, course.Select1, course.Select2, course.Select3, course.Select4, course.Select5 };
            for (int i = 0; i < 6; i++)
                levelButtons[i] = CreateButton(coursePanel, "MÀN " + (i + 1), new Vector2(i % 2 == 0 ? -240f : 240f, 335f - (i / 2) * 100f), select[i], 460f);
            var brief = CreateText(coursePanel, "Brief", "", 25, new Vector2(0f, -110f), new Vector2(960f, 330f), TextAlignmentOptions.TopLeft);
            CreateButton(coursePanel, "BẮT ĐẦU MÀN NÀY", new Vector2(220f, -390f), course.StartSelected, 440f, new Color(0.75f, 0.15f, 0.12f));
            var startBtn = coursePanel.Find("Button_BẮT ĐẦU MÀN NÀY").gameObject;
            CreateButton(coursePanel, "VỀ MENU (khoá học)", new Vector2(-250f, -390f), course.Back, 440f, new Color(0.3f, 0.32f, 0.36f));
            SetPrivateField(course, "menuPanel", menuPanel.gameObject);
            SetPrivateField(course, "coursePanel", coursePanel.gameObject);
            SetPrivateField(course, "briefText", brief);
            SetPrivateField(course, "startButton", startBtn);
            SetPrivateField(course, "menu", menu);
            var cso = new SerializedObject(course);
            var carr = cso.FindProperty("levelButtons");
            carr.arraySize = 6;
            for (int i = 0; i < 6; i++) carr.GetArrayElementAtIndex(i).objectReferenceValue = levelButtons[i];
            cso.ApplyModifiedPropertiesWithoutUndo();
            coursePanel.gameObject.SetActive(false);

            var quizPanel = CreatePanel(canvas, "QuizPanel", new Color(0.05f, 0.08f, 0.12f, 0.92f));
            var progress = CreateText(quizPanel, "Progress", "TRẮC NGHIỆM TỔNG", 30, new Vector2(0f, 420f), new Vector2(960f, 60f));
            progress.color = new Color(0.65f, 0.85f, 1f);
            var question = CreateText(quizPanel, "Question", "", 36, new Vector2(0f, 300f), new Vector2(960f, 170f));
            var options = new Button[3];
            UnityAction[] choose = { quiz.Choose0, quiz.Choose1, quiz.Choose2 };
            for (int i = 0; i < 3; i++)
                options[i] = CreateButton(quizPanel, "PHƯƠNG ÁN " + (char)('A' + i), new Vector2(0f, 150f - i * 105f), choose[i], 940f);
            var feedback = CreateText(quizPanel, "Feedback", "", 25, new Vector2(0f, -205f), new Vector2(960f, 200f), TextAlignmentOptions.TopLeft);
            CreateButton(quizPanel, "CÂU TIẾP THEO", new Vector2(220f, -390f), quiz.Next, 440f, new Color(0.1f, 0.5f, 0.45f));
            var next = quizPanel.Find("Button_CÂU TIẾP THEO").gameObject;
            CreateButton(quizPanel, "VỀ MENU (thoát trắc nghiệm)", new Vector2(-250f, -390f), quiz.BackToMenu, 440f, new Color(0.3f, 0.32f, 0.36f));
            SetPrivateField(quiz, "menuPanel", menuPanel.gameObject);
            SetPrivateField(quiz, "quizPanel", quizPanel.gameObject);
            SetPrivateField(quiz, "progressText", progress);
            SetPrivateField(quiz, "questionText", question);
            SetPrivateField(quiz, "feedbackText", feedback);
            SetPrivateField(quiz, "nextButton", next);
            SetPrivateField(quiz, "menu", menu);
            var so = new SerializedObject(quiz);
            var arr = so.FindProperty("optionButtons");
            arr.arraySize = 3;
            for (int i = 0; i < 3; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = options[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            quizPanel.gameObject.SetActive(false);

            SaveScene(scene, MenuPath);
        }

        [MenuItem("EscapeFire/M1/Build AAR Scene")]
        public static void BuildAARScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateEnvironment("Hologram Command Room", new Color(0.12f, 0.16f, 0.22f));
            var canvas = CreateWorldCanvas("AARCanvas", new Vector3(0f, 1.6f, 1.4f), new Vector2(1400f, 900f));

            var controllerGo = new GameObject("[AAR]");
            var aar = controllerGo.AddComponent<AARController>();

            // everything that tells the score lives on one panel, hidden while the learner judges the drill (Kolb)
            var results = CreatePanel(canvas, "ResultPanel", new Color(0f, 0f, 0f, 0f));
            var headline = CreateText(results, "Headline", "KẾT QUẢ DIỄN TẬP", 60, new Vector2(0f, 360f), new Vector2(1300f, 100f));
            var summary = CreateText(results, "Summary", "", 28, new Vector2(-330f, 35f), new Vector2(660f, 540f), TextAlignmentOptions.TopLeft);
            var selfCheck = CreateText(results, "SelfCheck", "", 22, new Vector2(350f, 215f), new Vector2(640f, 190f), TextAlignmentOptions.TopLeft);
            var log = CreateText(results, "ComplianceLog", "", 20, new Vector2(350f, 25f), new Vector2(640f, 170f), TextAlignmentOptions.TopLeft);
            log.overflowMode = TextOverflowModes.Truncate;
            var debrief = CreateText(results, "AIDebrief", "", 24, new Vector2(350f, -155f), new Vector2(640f, 170f), TextAlignmentOptions.TopLeft);
            debrief.color = new Color(0.6f, 0.9f, 1f);
            FitInBox(summary, 12f); // long texts shrink instead of running over the buttons
            FitInBox(debrief, 14f);
            SetPrivateField(aar, "headlineText", headline);
            SetPrivateField(aar, "summaryText", summary);
            SetPrivateField(aar, "logText", log);
            SetPrivateField(aar, "debriefText", debrief);
            SetPrivateField(aar, "selfCheckText", selfCheck);
            SetPrivateField(aar, "resultPanel", results.gameObject);

            // Holographic mini-map table with the replayed path (red = standing in smoke).
            var table = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            table.name = "HoloTable";
            // V5.1: beside the learner, not between them and the result board (it blocked the buttons)
            table.transform.position = new Vector3(-1.4f, 0.4f, 0.5f);
            table.transform.localScale = new Vector3(1.4f, 0.4f, 1.4f);
            var map = new GameObject("TrajectoryMiniMap");
            map.transform.position = new Vector3(-1.4f, 0.81f, 0.5f);
            map.AddComponent<TrajectoryView>();

            var radar = new GameObject("SkillRadar");
            radar.transform.position = new Vector3(1.6f, 1.5f, 1.2f);
            radar.transform.rotation = Quaternion.Euler(0f, 40f, 0f);
            radar.AddComponent<RadarChartView>();

            CreateButton(results, "LÀM LẠI BÀI TẬP", new Vector2(-260f, -300f), aar.Retry, 480f);
            CreateButton(results, "VỀ MENU CHÍNH", new Vector2(260f, -300f), aar.BackToMenu, 480f);
            CreateButton(results, "MÀN TIẾP THEO", new Vector2(0f, -395f), aar.NextLevel, 480f, new Color(0.12f, 0.5f, 0.3f));
            SetPrivateField(aar, "nextLevelButton", results.Find("Button_MÀN TIẾP THEO").gameObject);

            var assess = CreatePanel(canvas, "AssessPanel", new Color(0f, 0f, 0f, 0f));
            CreateText(assess, "AssessTitle", "TRƯỚC KHI XEM ĐIỂM", 52, new Vector2(0f, 365f), new Vector2(1300f, 80f));
            CreateText(assess, "AssessHint", "Bạn nghĩ mình làm CHƯA ĐÚNG bước nào? Bấm để chọn (bấm lại để bỏ). Không chọn gì nghĩa là bạn cho rằng bước nào cũng đúng.",
                28, new Vector2(0f, 270f), new Vector2(1250f, 90f));
            var toggles = new Button[8];
            UnityAction[] toggle = { aar.Toggle0, aar.Toggle1, aar.Toggle2, aar.Toggle3, aar.Toggle4, aar.Toggle5, aar.Toggle6, aar.Toggle7 };
            for (int i = 0; i < toggles.Length; i++)
                toggles[i] = CreateButton(assess, "BƯỚC " + (i + 1), new Vector2(i % 2 == 0 ? -330f : 330f, 160f - (i / 2) * 105f), toggle[i], 640f);
            CreateButton(assess, "XEM KẾT QUẢ", new Vector2(0f, -300f), aar.Reveal, 480f, new Color(0.12f, 0.5f, 0.3f));
            SetPrivateField(aar, "assessPanel", assess.gameObject);
            var aarSo = new SerializedObject(aar);
            var toggleArray = aarSo.FindProperty("assessButtons");
            toggleArray.arraySize = toggles.Length;
            for (int i = 0; i < toggles.Length; i++) toggleArray.GetArrayElementAtIndex(i).objectReferenceValue = toggles[i];
            aarSo.ApplyModifiedPropertiesWithoutUndo();
            assess.gameObject.SetActive(false);

            SaveScene(scene, AARPath);
        }

        [MenuItem("EscapeFire/M1/Wire Lab Scene")]
        public static void WireLabScene()
        {
            var scene = EditorSceneManager.OpenScene(LabPath, OpenSceneMode.Single);
            var report = new List<string>();

            var controller = Object.FindFirstObjectByType<LabProgressiveScenarioController>(FindObjectsInactive.Include);
            if (controller == null)
            {
                report.Add("MISSING LabProgressiveScenarioController — add it to [SYSTEM] object manually.");
            }
            else if (controller.GetComponent<SessionOutcomeReporter>() == null)
            {
                controller.gameObject.AddComponent<SessionOutcomeReporter>();
                report.Add($"Added SessionOutcomeReporter to '{controller.name}'.");
            }

            foreach (var ext in Object.FindObjectsByType<FireExtinguisher>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (ext.GetComponent<Rigidbody>() == null) ext.gameObject.AddComponent<Rigidbody>();
                if (ext.GetComponent<Collider>() == null) ext.gameObject.AddComponent<BoxCollider>();
                if (ext.GetComponent<XRGrabInteractable>() == null) ext.gameObject.AddComponent<XRGrabInteractable>();
                if (ext.GetComponent<ExtinguisherXRBinding>() == null)
                {
                    ext.gameObject.AddComponent<ExtinguisherXRBinding>();
                    report.Add($"Made '{ext.name}' grabbable (grip) and sprayable (trigger).");
                }
            }

            WireSimpleInteractable<CircuitBreakerSwitch>(c => c.TogglePower, report);
            WireSimpleInteractable<FireAlarmButton>(c => c.PushAlarmButton, report);
            WireSimpleInteractable<DoorHeatChecker>(c => c.CheckDoorHeatWithHand, report);

            if (Object.FindFirstObjectByType<EvacuationExitZone>(FindObjectsInactive.Include) == null)
            {
                var hallway = GameObject.Find("Hallway_Floor");
                var zone = new GameObject("EvacuationExitZone");
                var box = zone.AddComponent<BoxCollider>();
                box.isTrigger = true;
                if (hallway != null && hallway.TryGetComponent<Renderer>(out var r))
                {
                    zone.transform.position = r.bounds.center + Vector3.up * 1.25f;
                    box.size = new Vector3(r.bounds.size.x, 2.5f, r.bounds.size.z);
                    report.Add("Created EvacuationExitZone over 'Hallway_Floor'.");
                }
                else
                {
                    box.size = new Vector3(2f, 2.5f, 2f);
                    report.Add("Created EvacuationExitZone at origin — MOVE IT past the exit door (no 'Hallway_Floor' found).");
                }
                zone.AddComponent<EvacuationExitZone>();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[EscapeFire] Lab wiring:\n- " + string.Join("\n- ", report));
        }

        [MenuItem("EscapeFire/M2/Add Adaptive AI Director To Lab")]
        public static void AddAdaptiveDirector()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(LabPath, OpenSceneMode.Single);
            var report = new List<string>();

            var director = FindOrCreate("[AI_DIRECTOR_SYSTEM]");
            AddIfMissing<PerformanceBudgetGovernor>(director, report);
            AddIfMissing<CognitiveFrictionTracker>(director, report);
            AddIfMissing<FM200System>(director, report);
            AddIfMissing<MicroAIGovernor>(director, report);
            AddIfMissing<EdgeDirectorClient>(director, report);
            AddIfMissing<SessionFactsCollector>(director, report);
            report.Add("SET EdgeDirectorClient.serverUrl to ws://<laptop LAN IP>:8765/session (M3 edge server).");

            if (Object.FindFirstObjectByType<SecondaryFireSlot>(FindObjectsInactive.Include) == null)
            {
                var controller = Object.FindFirstObjectByType<LabProgressiveScenarioController>(FindObjectsInactive.Include);
                Vector3 origin = controller != null && controller.ServerFire != null
                    ? controller.ServerFire.transform.position
                    : Vector3.zero;
                CreateSlot("SecondaryFireSlot_ChemicalTray", origin + new Vector3(2.5f, 0f, 0f), "khay hóa chất tẩy mạch", report);
                CreateSlot("SecondaryFireSlot_CableDesk", origin + new Vector3(-2.5f, 0f, 1.5f), "bàn kỹ thuật đầy dây cáp", report);
                report.Add("CHECK: move the two SecondaryFireSlot objects onto real desks/trays (orange gizmos); never next to the exit door.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[EscapeFire] M2 director:\n- " + string.Join("\n- ", report));
        }

        private static void AddIfMissing<T>(GameObject go, List<string> report) where T : Component
        {
            if (Object.FindFirstObjectByType<T>(FindObjectsInactive.Include) != null) return;
            go.AddComponent<T>();
            report.Add($"Added {typeof(T).Name} to {go.name}.");
        }

        private static void CreateSlot(string name, Vector3 position, string description, List<string> report)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            var slot = go.AddComponent<SecondaryFireSlot>();
            var so = new SerializedObject(slot);
            so.FindProperty("description").stringValue = description;
            so.ApplyModifiedPropertiesWithoutUndo();
            report.Add($"Created {name} at {position}.");
        }

        [MenuItem("EscapeFire/M4/Add Socratic Voice Coach To Lab")]
        public static void AddVoiceCoach()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(LabPath, OpenSceneMode.Single);
            var report = new List<string>();

            var voice = FindOrCreate("[AI_MENTOR_VOICE]");
            if (voice.GetComponent<AudioSource>() == null) voice.AddComponent<AudioSource>();
            AddIfMissing<MentorVoice>(voice, report);
            AddIfMissing<DeterministicVoiceTriggerManager>(voice, report);
            AddIfMissing<VoiceCommandRouter>(voice, report);
            report.Add("Optional: add Overtone TTSPlayer + OvertoneSpeechOutput (Vietnamese voice) and the Frostweep " +
                       "GCSpeechRecognition prefab + GoogleCloudSpeechInput (API key) to [AI_MENTOR_VOICE].");
            report.Add("Optional: assign pre-recorded clips for the 5 Socratic lines in MentorVoice.recordedLines.");
            report.Add("Test without STT: in Play mode release key V (or left X button) → fallback transcript 'Cháy! Có cháy!'.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[EscapeFire] M4 voice coach:\n- " + string.Join("\n- ", report));
        }

        [MenuItem("EscapeFire/Setup All (Menu + AAR + Lab + AI + Voice + Real Assets)")]
        public static void SetupAll()
        {
            BuildEverything();
            AddAdaptiveDirector();
            AddVoiceCoach();
            SimulatorSetup.Configure(); // keyboard/mouse testing without a headset
            LabSceneDresser.DressLab(); // real assets, grounding, smoke, HUD + runs the scene audit
            EditorSceneManager.OpenScene(MenuPath);
        }

        [MenuItem("EscapeFire/M1/Apply Build Settings")]
        public static void ApplyBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            foreach (var path in new[] { MenuPath, LessonRoomBuilder.PATH, LabPath, AARPath })
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) scenes.Add(new EditorBuildSettingsScene(path, true));
                else Debug.LogWarning($"[EscapeFire] Scene not found, skipped in Build Settings: {path}");
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ helpers

        private static GameObject FindOrCreate(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go : new GameObject(name);
        }

        private static void WireSimpleInteractable<T>(System.Func<T, UnityAction> action, List<string> report) where T : Component
        {
            foreach (var target in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (target.GetComponent<XRBaseInteractable>() != null) continue; // already interactive, respect manual setup
                if (target.GetComponent<Collider>() == null) target.gameObject.AddComponent<BoxCollider>();
                var interactable = target.gameObject.AddComponent<XRSimpleInteractable>();
                UnityAction call = action(target);
                // Poke/ray select → parameterless method; persistent so it is saved in the scene.
                UnityEventTools.AddVoidPersistentListener(interactable.selectEntered, call);
                report.Add($"Added XRSimpleInteractable to '{target.name}' → {call.Method.Name}().");
            }
        }

        private static void CreateEnvironment(string floorName, Color floorColor)
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = floorName;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = floorColor };
            floor.GetComponent<Renderer>().sharedMaterial = mat;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(XR_ORIGIN_PREFAB);
            if (prefab != null)
            {
                // V5.1: the learner must start facing the board (the prefab came in turned 130 degrees away)
                var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            else
            {
                Debug.LogWarning($"[EscapeFire] XR Origin prefab not found at {XR_ORIGIN_PREFAB}; adding a plain camera.");
                var cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" };
                cam.transform.position = new Vector3(0f, 1.6f, 0f);
            }

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
            }
        }

        internal static RectTransform CreateWorldCanvas(string name, Vector3 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            rt.position = position;
            rt.localScale = Vector3.one * 0.0015f;

            var bg = new GameObject("Background", typeof(Image));
            bg.transform.SetParent(rt, false);
            var bgRt = (RectTransform)bg.transform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.12f, 0.88f);
            return rt;
        }

        internal static TextMeshProUGUI CreateText(RectTransform parent, string name, string text, float size,
            Vector2 pos, Vector2 dims, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name, typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.color = Color.white;
            return tmp;
        }

        /// <summary>A full-size panel on a canvas (to swap groups of controls).</summary>
        private static void FitInBox(TextMeshProUGUI text, float smallest)
        {
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = smallest;
            text.enableAutoSizing = true;
            text.overflowMode = TextOverflowModes.Truncate;
        }

        private static RectTransform CreatePanel(RectTransform canvas, string name, Color background)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = background;
            img.raycastTarget = background.a > 0f;
            return rt;
        }

        internal static Button CreateButton(RectTransform parent, string label, Vector2 pos, UnityAction onClick,
            float width = 700f, Color? color = null)
        {
            var go = new GameObject($"Button_{label}", typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(width, 90f);
            go.GetComponent<Image>().color = color ?? new Color(0.16f, 0.42f, 0.70f);

            var button = go.GetComponent<Button>();
            UnityEventTools.AddPersistentListener(button.onClick, onClick);
            // V5.1: pressable with the fingertip too (thin collider over the button, XRI poke into the canvas)
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(width, 90f, 20f);
            var poke = go.AddComponent<UIButtonPoke>();
            var si = go.AddComponent<XRSimpleInteractable>();
            UnityEventTools.AddVoidPersistentListener(si.selectEntered, poke.Press);
            RigRealismSetup.MakePokeable(si, parent.forward, 0.009f);

            var text = CreateText(rt, "Label", label, 30, Vector2.zero, new Vector2(width - 20f, 80f));
            text.raycastTarget = false;
            return button;
        }

        private static void SetPrivateField(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[EscapeFire] Field '{field}' not found on {target.GetType().Name}.");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SaveScene(Scene scene, string path)
        {
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log($"[EscapeFire] Saved {path}");
        }
    }
}
