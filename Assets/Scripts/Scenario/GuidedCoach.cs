using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using EscapeFire.Analytics;
using EscapeFire.Core;
using EscapeFire.Interactions;
using EscapeFire.NPC;
using EscapeFire.UI;

namespace EscapeFire.Scenario
{
    /// <summary>
    /// Guided mode, step by step (playtest 18/11: one long instruction at the start of the fire, then silence while a
    /// first-timer stood still). Once the fire breaks out the coach follows the drill one action at a time and, the
    /// longer the current action is not done, the more it helps (hint ladder):
    /// 0 s ask (retrieval: "what must you do first?"), 8 s tell the action, 16 s light up the object to use (bobbing
    /// yellow arrow + glow), 24 s an arrow in front of the learner pointing the way and how to do it. The seconds are
    /// those of a skill with no history; <see cref="Scaffolding"/> halves or triples them from the skill model.
    /// The current step is pinned as a subtitle in front of the eyes. Steps that no longer matter are skipped (no
    /// "cut the power" once the fire is out, no fire-fighting once the learner is out in the corridor).
    /// Not active in Exam mode. Hints used per step are kept for the debrief.
    /// </summary>
    public class GuidedCoach : MonoBehaviour
    {
        public const float TellAfter = Scaffolding.TellAfter, ShowAfter = Scaffolding.ShowAfter, LeadAfter = Scaffolding.LeadAfter;

        private sealed class Step
        {
            public string Id, Ask, Tell, How;
            public Func<bool> Done, Relevant;
            public Func<Transform> Target;
        }

        private readonly List<Step> _steps = new List<Step>();
        private Step _current;
        private float _since;
        private int _level = -1;
        private Transform _beacon, _guide;
        private Light _glow;
        private Transform _head;
        private bool _built;
        private SkillModel _skills;

        public string CurrentStep => _current?.Id;
        public int HintLevel => _level;
        /// <summary>When the hints of the current step come, fitted to this learner.</summary>
        public HintDelays CurrentDelays { get; private set; }
        /// <summary>Highest hint level each step needed (0 ask … 3 lead), for the debrief.</summary>
        public readonly Dictionary<string, int> HintsUsed = new Dictionary<string, int>();

        private const string SeeArrow = " (vật cần dùng đang sáng mũi tên vàng)";

        private static bool Guided => GameSession.Mode == TrainingMode.Guided;

        private void Update()
        {
            var c = LabProgressiveScenarioController.Instance;
            bool emergency = c != null && c.CurrentPhase >= ScenarioPhase.Phase2_ServerExplosionFire && c.CurrentPhase < ScenarioPhase.Phase4_CompletedWin;
            if (!Guided || !emergency) { Clear(); return; }
            // talking to the commander: no hints or arrows between the two of them
            if (AssemblyPoint.Instance != null && AssemblyPoint.Instance.Arrived)
            {
                if (_current != null) { _current = null; HideCues(); }
                ViewSubtitle.Instance?.Quiet();
                return;
            }
            if (!_built) Build(c);
            if (_head == null && Camera.main != null) _head = Camera.main.transform;

            Step next = null;
            foreach (var s in _steps) if (Safe(s.Relevant) && !Safe(s.Done)) { next = s; break; }
            if (next != _current)
            {
                _current = next;
                _since = 0f;
                _level = -1;
                HideCues();
                if (_current == null) { ViewSubtitle.Instance?.Pin(null); return; }
                var skill = Scaffolding.SkillOf(_current.Id);
                CurrentDelays = Scaffolding.DelaysFor(skill != null && _skills.Skills.TryGetValue(skill, out var state) ? state : null);
            }
            if (_current == null) return;
            _since += Time.deltaTime;
            int level = _since >= CurrentDelays.Lead ? 3 : _since >= CurrentDelays.Show ? 2 : _since >= CurrentDelays.Tell ? 1 : 0;
            if (level != _level)
            {
                _level = level;
                HintsUsed[_current.Id] = Math.Max(level, HintsUsed.TryGetValue(_current.Id, out var h) ? h : 0);
                string line = level == 0 ? _current.Ask : level == 1 ? _current.Tell : level == 2 ? _current.Tell + SeeArrow : _current.How;
                EventBus<MentorMessageEvent>.Publish(new MentorMessageEvent(line));
                ViewSubtitle.Instance?.Pin(level == 0 ? _current.Ask : _current.Tell);
            }
            UpdateCues();
        }

        private static bool Safe(Func<bool> f)
        {
            try { return f == null || f(); } catch { return false; }
        }

        // ------------------------------------------------------------------ the lab drill, step by step

        private void Build(LabProgressiveScenarioController c)
        {
            _built = true;
            _skills = SkillStore.Load(); // how this learner did before decides how soon help comes
            var alarm = FindFirstObjectByType<FireAlarmButton>();
            var breaker = FindFirstObjectByType<CircuitBreakerSwitch>();
            var checker = FindFirstObjectByType<DoorHeatChecker>();
            var exit = checker != null ? checker.GetComponent<ExitDoor>() : FindFirstObjectByType<ExitDoor>();
            FireExtinguisher co2 = null;
            foreach (var e in FindObjectsByType<FireExtinguisher>(FindObjectsSortMode.None)) if (e.Type == ExtinguisherType.CO2) co2 = e;
            NPCSimulator hoa = null;
            foreach (var n in FindObjectsByType<NPCSimulator>(FindObjectsSortMode.None)) if (n.Role == NPCRole.HoaFaint) hoa = n;
            var minh = FindFirstObjectByType<PanicRunner>();
            var rescue = GameObject.Find("[RESCUE_V3]");
            Transform radio = rescue != null ? rescue.transform.Find("RadioDock/Radio") : null;
            var building = GameObject.Find("[BUILDING_V2]");
            Transform stairsA = building != null ? building.transform.Find("StairwellA/FireDoor_F3") : null;
            var fire = c.ServerFire;
            var grab = co2 != null ? co2.GetComponent<XRGrabInteractable>() : null;

            bool InLab() => _head == null || _head.position.z > -7f;
            bool FireBurning() => fire != null && fire.gameObject.activeInHierarchy && !fire.IsExtinguished;
            bool FightingFire() => InLab() && FireBurning() && c.CurrentPhase == ScenarioPhase.Phase2_ServerExplosionFire;

            Add("alarm", alarm != null ? alarm.transform : null,
                "Có cháy! Việc ĐẦU TIÊN bạn phải làm là gì?",
                "Báo động cho mọi người: kéo cần hộp báo cháy màu đỏ cạnh cửa ra vào xuống.",
                "Đặt tay vào cần chữ T rồi kéo xuống, hoặc chĩa tia vào hộp đỏ và bóp cò.",
                () => alarm == null || alarm.IsActivated, () => true);
            Add("call114", radio,
                "Đã báo động. Ai cần biết tin có cháy ngay bây giờ?",
                "Gọi 114: cầm bộ đàm trên giá cạnh cửa, giữ nút đỏ bằng tay kia hoặc bóp cò để nói.",
                "Giữ nút đỏ khi nói, thả ra để nghe 114. Nói rõ 4 ý: địa chỉ, tầng, cái gì đang cháy, có người mắc kẹt không.",
                () => radio == null || Call114Dialogue.Instance == null || Call114Dialogue.Instance.IsComplete, FightingFire);
            Add("power", breaker != null ? breaker.transform : null,
                "Tủ server đang cháy — cháy thiết bị điện. Trước khi phun, phải làm gì?",
                "Ngắt điện: mở cửa tủ điện trên tường, gạt cầu dao xuống hết.",
                "Nắm tay cửa tủ điện kéo mở, rồi nắm cần gạt kéo xuống đến hết hành trình.",
                () => breaker == null || !breaker.IsPowerOn, FightingFire);
            Add("take", co2 != null ? co2.transform : null,
                "Điện đã ngắt. Dùng bình nào cho cháy điện?",
                "Lấy bình CO2 (bình đỏ có loa đen) khỏi giá treo.",
                "Khom người, nắm quai xách trên đầu bình, nhấc lên rồi kéo ra khỏi giá.",
                () => co2 == null || co2.IsPinPulled || (grab != null && grab.isSelected), FightingFire);
            Add("pin", co2 != null ? co2.transform.Find("SafetyPin") ?? co2.transform : null,
                "Bình đã trong tay. Bước P của PASS là gì?",
                "Rút chốt an toàn: tay kia nắm vòng chốt và kéo ra.",
                "Một tay giữ bình, tay còn lại móc vào vòng chốt kim loại rồi kéo mạnh sang bên.",
                () => co2 == null || co2.IsPinPulled, FightingFire);
            Add("spray", fire != null ? fire.transform : null,
                "Chốt đã rút. Chĩa loa vào đâu của đám cháy?",
                "PASS: cầm loa, tiến lại khoảng 2 m, khom thấp, chĩa vào GỐC lửa, bóp cò và quét qua lại.",
                "Tay kia cầm loa đen, hướng xuống chân ngọn lửa, bóp cò hết cỡ, quét trái phải đến khi tắt hẳn.",
                () => !FireBurning(), FightingFire);
            Add("hoa", hoa != null ? hoa.transform : null,
                "Hoa đang choáng vì khói. Bạn ấy còn tỉnh — giúp thế nào?",
                "Dìu Hoa: khom xuống ngang tầm, nắm dưới nách bạn ấy, đỡ dậy rồi đi chậm ra cửa.",
                "Hạ người thấp, đưa tay vào nách Hoa, bóp nút cầm và giữ; đi chậm, Hoa sẽ đi theo tay bạn.",
                () => hoa == null || !hoa.gameObject.activeInHierarchy || !hoa.IsFainted || hoa.IsRescued, InLab);
            Add("door", checker != null ? checker.transform : null,
                "Trước khi mở một cánh cửa trong đám cháy, cần kiểm tra gì?",
                "Thử nóng cửa: áp MU bàn tay lên cánh cửa khoảng 1 giây.",
                "Xoay mu bàn tay (không phải lòng bàn tay) áp lên cửa, giữ yên một giây.",
                () => checker == null || checker.HasCheckedHeat, InLab);
            Add("open", exit != null ? exit.transform : null,
                "Cửa không nóng. Ra ngoài thế nào?",
                "Mở cửa: xoay tay nắm rồi đẩy cửa ra hành lang.",
                "Nắm tay nắm, xoay xuống, rồi đẩy cánh cửa và bước ra theo nó.",
                () => exit == null || exit.IsOpen, InLab);
            Add("minh", minh != null ? minh.transform : null,
                "Minh đang bấm thang máy! Đi thang máy khi cháy có an toàn không?",
                "Ngăn Minh: lại gần, nắm tay hoặc vai Minh trước khi cửa thang máy mở.",
                "Đi nhanh tới cửa thang máy, bóp nút cầm vào vai Minh.",
                () => minh == null || !minh.Active || minh.Stopped || minh.Trapped, () => !InLab());
            Add("nam", VictimBody.All.Count > 0 ? VictimBody.All[0].transform : null,
                "Có người nằm bất tỉnh trước cửa cầu thang A. Đưa bạn ấy đi thế nào?",
                "Kéo bạn ấy vào buồng thang: mở cửa, quỳ phía đầu, luồn CẢ HAI tay dưới nách, kéo lùi.",
                "Đẩy thanh cửa buồng thang, quỳ ở phía đầu Nam, hai tay bóp cầm dưới nách, lùi chậm vào trong.",
                () => VictimBody.All.Count == 0 || VictimBody.All[0].IsSafe, () => !InLab());
            VictimBody nam = VictimBody.All.Count > 0 ? VictimBody.All[0] : null;
            Add("breath", nam != null ? nam.transform.Find("Tilt/Chest") : null,
                "Nam đã ở nơi an toàn nhưng vẫn bất tỉnh. Bây giờ cần kiểm tra gì?",
                "Kiểm tra xem Nam còn thở không: cúi sát mặt bạn ấy, hoặc đặt tay lên ngực.",
                "Quỳ xuống, đặt bàn tay lên ngực Nam và giữ yên hai giây.",
                () => nam == null || nam.BreathingChecked || nam.WithRescuers, () => nam != null && nam.IsSafe);
            Add("side", nam != null ? nam.transform.Find("Tilt/Chest") : null,
                "Nam còn thở. Đặt bạn ấy nằm thế nào để không bị sặc?",
                "Đặt Nam nằm nghiêng: nắm vai bên kia của bạn ấy, kéo về phía mình.",
                "Với tay qua người Nam, bóp nút cầm ở vai bên kia rồi kéo về phía mình.",
                () => nam == null || nam.OnHisSide || nam.WithRescuers, () => nam != null && nam.IsSafe);
            Add("stairs", stairsA,
                "Thoát xuống bằng gì: thang máy hay thang bộ?",
                "Đi thang BỘ xuống tầng 1, bám lan can, theo biển LỐI THOÁT.",
                "Vào buồng thang A, đi xuống 2 tầng, đẩy thanh cửa thoát hiểm ở tầng 1 ra sân.",
                () => _head != null && _head.position.y < -5f, () => !InLab());
            Add("report", AssemblyPoint.Instance != null ? AssemblyPoint.Instance.transform : null,
                "Đã tới điểm tập kết. Chỉ huy cứu hộ cần biết điều gì?",
                "Tới gặp chỉ huy cứu hộ, báo còn ai trong tòa nhà và ở đâu.",
                "Đi tới vòng tròn xanh, chỉ huy sẽ ra hỏi; chạm vào câu trả lời của bạn.",
                () => AssemblyPoint.Instance == null || AssemblyPoint.Instance.Arrived, () => _head != null && _head.position.y < -5f);
        }

        /// <summary>What the eyes get while the voice says the line: pictogram, the question in a few words, the action in a few words.</summary>
        private static readonly Dictionary<string, (string Icon, string Ask, string Do)> Short = new Dictionary<string, (string, string, string)>
        {
            { "alarm", ("bell", "Việc ĐẦU TIÊN?", "Kéo cần báo cháy") },
            { "call114", ("radio", "Ai cần biết tin?", "Gọi 114: giữ nút đỏ để nói") },
            { "power", ("bolt", "Trước khi phun phải làm gì?", "Gạt cầu dao xuống") },
            { "take", ("extinguisher", "Cháy điện: dùng bình nào?", "Lấy bình CO2") },
            { "pin", ("pin", "Bước P là gì?", "Rút chốt") },
            { "spray", ("spray", "Chĩa loa vào đâu?", "Phun vào GỐC lửa") },
            { "hoa", ("rescue", "Giúp Hoa thế nào?", "Đỡ Hoa dậy, đi chậm") },
            { "door", ("hand", "Kiểm tra gì trước khi mở?", "Áp MU bàn tay lên cửa") },
            { "open", ("exit", "Ra ngoài thế nào?", "Mở cửa, ra hành lang") },
            { "minh", ("lift_no", "Thang máy có an toàn không?", "Giữ Minh lại") },
            { "nam", ("drag", "Đưa bạn ấy đi thế nào?", "Hai tay dưới nách, kéo lùi") },
            { "breath", ("lungs", "Cần kiểm tra gì?", "Tay lên ngực: còn thở không?") },
            { "side", ("rescue", "Đặt nằm thế nào?", "Kéo vai, cho nằm nghiêng") },
            { "stairs", ("stairs", "Thang máy hay thang bộ?", "Đi thang BỘ") },
            { "report", ("report", "Cần báo điều gì?", "Gặp chỉ huy, báo còn ai") },
        };

        private void Add(string id, Transform target, string ask, string tell, string how, Func<bool> done, Func<bool> relevant)
        {
            var c = Short[id];
            Captions.Add(ask, "question", c.Ask); // the question must not give the answer away
            foreach (var line in new[] { tell, tell + SeeArrow, how }) Captions.Add(line, c.Icon, c.Do);
            _steps.Add(new Step { Id = id, Ask = ask, Tell = tell, How = how, Done = done, Relevant = relevant, Target = () => target });
        }

        // ------------------------------------------------------------------ cues: beacon over the object, guide arrow

        private void UpdateCues()
        {
            Transform target = _current.Target();
            if (target == null || !target.gameObject.activeInHierarchy) { HideCues(); return; }
            Vector3 top = Top(target);
            if (_level >= 2)
            {
                if (_beacon == null) _beacon = MakeArrowQuad("CoachBeacon", 0.32f);
                _beacon.gameObject.SetActive(true);
                _beacon.position = top + Vector3.up * (0.35f + 0.08f * Mathf.Sin(Time.time * 4f));
                if (_head != null) // billboard around the vertical axis, arrow pointing down
                {
                    Vector3 to = _head.position - _beacon.position; to.y = 0f;
                    if (to.sqrMagnitude > 1e-4f) _beacon.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, 180f);
                }
                if (_glow == null)
                {
                    _glow = new GameObject("CoachGlow").AddComponent<Light>();
                    _glow.type = LightType.Point;
                    _glow.color = new Color(1f, 0.8f, 0.2f);
                    _glow.range = 1.6f;
                    _glow.shadows = LightShadows.None;
                }
                _glow.gameObject.SetActive(true);
                _glow.transform.position = top + Vector3.up * 0.2f;
                _glow.intensity = 1.2f + 0.8f * Mathf.Sin(Time.time * 5f);
            }
            if (_level >= 3 && _head != null)
            {
                if (_guide == null) _guide = MakeArrowQuad("CoachGuideArrow", 0.25f);
                _guide.gameObject.SetActive(true);
                Vector3 fwd = _head.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
                Vector3 to = top - _head.position; to.y = 0f;
                to = to.sqrMagnitude > 1e-4f ? to.normalized : fwd;
                // lying flat 0.7 m ahead at chest height, its tip turned towards the target
                // (closer when a wall is in the way, so it is never behind it)
                _guide.rotation = Quaternion.LookRotation(Vector3.down, to);
                Vector3 offset = fwd * 0.7f + Vector3.down * 0.45f;
                float clear = Mathf.Max(0.35f, ViewSpace.Clear(_head, _head.position + offset, _guide.rotation, Vector2.one * 0.12f));
                _guide.position = _head.position + offset * clear;
                _guide.localScale = Vector3.one * 0.25f * clear;
            }
        }

        private static Vector3 Top(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return t.position + Vector3.up * 0.3f;
            var b = rs[0].bounds;
            foreach (var r in rs) if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }

        private static Transform MakeArrowQuad(string name, float size)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.localScale = Vector3.one * size;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetTexture("_BaseMap", Resources.Load<Texture2D>("UI/EF_GuideArrow"));
            // transparent (the arrow's surroundings are see-through), drawn from both sides
            mat.SetFloat("_Surface", 1f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetFloat("_Cull", 0f);
            mat.renderQueue = 3100;
            q.GetComponent<Renderer>().sharedMaterial = mat;
            return q.transform;
        }

        private void HideCues()
        {
            if (_beacon != null) _beacon.gameObject.SetActive(false);
            if (_guide != null) _guide.gameObject.SetActive(false);
            if (_glow != null) _glow.gameObject.SetActive(false);
        }

        private void Clear()
        {
            if (_current != null) { _current = null; ViewSubtitle.Instance?.Pin(null); }
            HideCues();
        }

        private void OnDestroy()
        {
            if (_beacon != null) Destroy(_beacon.gameObject);
            if (_guide != null) Destroy(_guide.gameObject);
            if (_glow != null) Destroy(_glow.gameObject);
        }
    }
}
