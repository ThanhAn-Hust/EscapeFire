using System.Collections;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using EscapeFire.Analytics;
using EscapeFire.Core;

namespace EscapeFire.UI
{
    /// <summary>
    /// Scene 02_AAR_Evaluation: shows the scorecard of the last drill and offers Retry / Main Menu.
    /// </summary>
    public class AARController : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI headlineText;
        [SerializeField] private TextMeshProUGUI summaryText;
        [SerializeField] private TextMeshProUGUI logText;
        [SerializeField] private TextMeshProUGUI debriefText;
        [SerializeField] private int debriefTimeoutSeconds = 10;

        private void Start()
        {
            Render();
            if (SessionResult.HasResult) ShowCourseLevel();
            else if (nextLevelButton != null) nextLevelButton.SetActive(false);
            if (SessionResult.HasResult && SessionResult.Scorecard.Count > 0) AskSelfAssessment();
            else ShowResults(null);
            if (SessionResult.HasResult && !string.IsNullOrEmpty(GameSession.EdgeHttpBase))
            {
                StartCoroutine(FetchGenerativeDebrief());
            }
        }

        [SerializeField] private GameObject assessPanel;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private UnityEngine.UI.Button[] assessButtons = new UnityEngine.UI.Button[0];
        [SerializeField] private TextMeshProUGUI selfCheckText;

        private readonly System.Collections.Generic.HashSet<string> _flagged = new System.Collections.Generic.HashSet<string>();
        private readonly System.Collections.Generic.List<GameObject> _pictures = new System.Collections.Generic.List<GameObject>();

        /// <summary>True while the learner is still judging their own drill: nothing about the score is on screen.</summary>
        public bool Assessing => assessPanel != null && assessPanel.activeSelf;

        /// <summary>
        /// Kolb's reflection step: the whole result board (texts and buttons), the radar and the path map are switched
        /// off — not just covered, a fingertip would still press a covered button — until the learner has chosen.
        /// </summary>
        private void AskSelfAssessment()
        {
            if (assessPanel == null || resultPanel == null) return;
            _flagged.Clear();
            _pictures.Clear();
            foreach (var radar in FindObjectsByType<RadarChartView>(FindObjectsSortMode.None)) _pictures.Add(radar.gameObject);
            foreach (var map in FindObjectsByType<TrajectoryView>(FindObjectsSortMode.None)) _pictures.Add(map.gameObject);
            foreach (var p in _pictures) p.SetActive(false);
            resultPanel.SetActive(false);
            assessPanel.SetActive(true);
            var hint = assessPanel.transform.Find("AssessHint");
            if (hint != null) hint.GetComponent<TMP_Text>().text = "Bước nào bạn làm <b>CHƯA ĐÚNG</b>? Bấm để chọn.";
            for (int i = 0; i < assessButtons.Length; i++)
            {
                bool used = i < SessionResult.Scorecard.Count;
                assessButtons[i].gameObject.SetActive(used);
                if (used) Paint(i);
            }
        }

        public void Toggle0() => Toggle(0);
        public void Toggle1() => Toggle(1);
        public void Toggle2() => Toggle(2);
        public void Toggle3() => Toggle(3);
        public void Toggle4() => Toggle(4);
        public void Toggle5() => Toggle(5);
        public void Toggle6() => Toggle(6);
        public void Toggle7() => Toggle(7);

        private void Toggle(int i)
        {
            if (!Assessing || i >= SessionResult.Scorecard.Count) return;
            string key = SessionResult.Scorecard[i].Key;
            if (!_flagged.Remove(key)) _flagged.Add(key);
            Paint(i);
        }

        private void Paint(int i)
        {
            var item = SessionResult.Scorecard[i];
            bool flagged = _flagged.Contains(item.Key);
            var step = ResultBoard.Step(item);
            var label = assessButtons[i].transform.Find("Label").GetComponent<TMP_Text>();
            label.enableAutoSizing = true;
            label.fontSizeMax = 36f;
            label.fontSizeMin = 18f;
            label.text = step.Name;
            var mark = assessButtons[i].transform.Find("Wrong");
            if (mark == null)
            {
                Pictogram.Ui(assessButtons[i].transform, "Icon", step.Icon, Color.white, new Vector2(-260f, 0f), Vector2.one * 72f);
                mark = Pictogram.Ui(assessButtons[i].transform, "Wrong", "cross", Color.white, new Vector2(265f, 0f), Vector2.one * 56f).transform;
            }
            mark.gameObject.SetActive(flagged);
            assessButtons[i].GetComponent<UnityEngine.UI.Image>().color = flagged ? new Color(0.75f, 0.42f, 0.08f) : new Color(0.16f, 0.42f, 0.7f);
        }

        /// <summary>The learner is done judging: compare with the record, keep it, then show the results.</summary>
        public void Reveal()
        {
            if (!Assessing) return;
            var result = SelfAssessment.Compare(SessionResult.Scorecard, _flagged);
            SelfAssessmentStore.Add(result);
            ShowResults(result);
        }

        private void ShowResults(SelfAssessmentResult self)
        {
            if (assessPanel != null) assessPanel.SetActive(false);
            if (resultPanel != null) resultPanel.SetActive(true);
            foreach (var p in _pictures) if (p != null) p.SetActive(true);
            var sb = new StringBuilder();
            bool glance = SessionResult.HasResult && SessionResult.Scorecard.Count > 0 && resultPanel != null;
            if (self != null)
                sb.Append($"<b>TỰ ĐÁNH GIÁ</b>: khớp {self.Matched}/{self.Total} bước{(self.Unnoticed.Count > 0 ? ". Hình con mắt: bạn tưởng đã đúng" : "")}");
            var cur = Course.Current;
            int next = cur != null ? Course.IndexOf(cur) + 1 : 0;
            if (SessionResult.HasResult && next > 0 && next < Course.Levels.Count && Course.Passed(cur.Id) && !Course.Unlocked(next))
                sb.Append($"{(sb.Length > 0 ? " · " : "")}<color=#FFD27F>Màn {next + 1} chưa mở. {Course.LockReason(next)}</color>");
            if (selfCheckText != null)
            {
                selfCheckText.enableAutoSizing = true;
                selfCheckText.fontSizeMax = 22f;
                selfCheckText.fontSizeMin = 14f;
                selfCheckText.text = sb.ToString();
                if (glance)
                {
                    selfCheckText.alignment = TextAlignmentOptions.Center;
                    Place(selfCheckText, new Vector2(0f, -220f), new Vector2(1300f, 44f));
                }
            }
            if (glance) ShowGlance(self);
        }

        private GameObject _glance;
        private TMP_Text _detailLabel;

        /// <summary>Pictures first; the words are one press away.</summary>
        private void ShowGlance(SelfAssessmentResult self)
        {
            if (_glance != null) Destroy(_glance);
            _glance = ResultBoard.Build(resultPanel.transform, self);
            if (headlineText != null)
            {
                headlineText.enableAutoSizing = true;
                headlineText.fontSizeMax = 60f;
                headlineText.fontSizeMin = 30f;
                Place(headlineText, new Vector2(40f, 350f), new Vector2(1120f, 120f));
            }
            // the words: why points were lost on the left, skills and the Mentor's comment on the right
            Place(summaryText, new Vector2(-345f, 30f), new Vector2(640f, 480f));
            Place(logText, new Vector2(345f, 150f), new Vector2(640f, 240f));
            Place(debriefText, new Vector2(345f, -90f), new Vector2(640f, 220f));
            foreach (var t in new[] { summaryText, logText, debriefText })
            {
                if (t == null) continue;
                t.enableAutoSizing = true;
                t.fontSizeMax = 26f;
                t.fontSizeMin = 16f;
            }
            if (_detailLabel == null) AddDetailButton();
            Details(false);
        }

        private static void Place(TMP_Text t, Vector2 at, Vector2 size)
        {
            if (t == null) return;
            t.rectTransform.anchoredPosition = at;
            t.rectTransform.sizeDelta = size;
        }

        private void AddDetailButton()
        {
            var retry = resultPanel.transform.Find("Button_LÀM LẠI BÀI TẬP");
            var menu = resultPanel.transform.Find("Button_VỀ MENU CHÍNH");
            if (retry == null) return;
            var go = Instantiate(retry.gameObject, retry.parent);
            go.name = "Button_CHI TIẾT";
            Vector2[] at = { new Vector2(-460f, -300f), new Vector2(0f, -300f), new Vector2(460f, -300f) };
            var row = new[] { (retry, "retry"), (go.transform, "details"), (menu, "home") };
            for (int i = 0; i < row.Length; i++)
            {
                if (row[i].Item1 == null) continue;
                var rt = (RectTransform)row[i].Item1;
                rt.anchoredPosition = at[i];
                rt.sizeDelta = new Vector2(430f, rt.sizeDelta.y);
                if (rt.TryGetComponent<BoxCollider>(out var box)) box.size = new Vector3(430f, box.size.y, box.size.z);
                var label = rt.Find("Label").GetComponent<TMP_Text>();
                Place(label, new Vector2(34f, 0f), new Vector2(340f, 80f));
                Pictogram.Ui(rt, "Icon", row[i].Item2, Color.white, new Vector2(-170f, 0f), Vector2.one * 56f);
            }
            _detailLabel = go.transform.Find("Label").GetComponent<TMP_Text>();
            var button = go.GetComponent<UnityEngine.UI.Button>();
            // the original may be inert for a moment (it just appeared): the copy starts over, armed by UIButtonPoke
            go.SetActive(false);
            button.interactable = true;
            go.SetActive(true);
            button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            button.onClick.AddListener(() => Details(_glance.activeSelf));
        }

        private void Details(bool show)
        {
            _glance.SetActive(!show);
            foreach (var t in new[] { summaryText, logText, debriefText }) if (t != null) t.gameObject.SetActive(show);
            if (_detailLabel != null) _detailLabel.text = show ? "QUAY LẠI" : "CHI TIẾT";
        }

        /// <summary>Asks the edge server for an LLM-written debrief; keeps the template text on any failure.</summary>
        private IEnumerator FetchGenerativeDebrief()
        {
            var body = JsonConvert.SerializeObject(new
            {
                passed = SessionResult.Passed,
                fail_cause = SessionResult.FailCause,
                total_score = AfterActionReport.Total(SessionResult.Scorecard),
                scorecard = SessionResult.Scorecard.ConvertAll(i => new { label = i.Label, points = i.Points, max_points = i.MaxPoints, note = i.Note }),
                standing_in_smoke_seconds = SessionResult.Facts.StandingInSmokeSeconds,
                average_cognitive_friction = SessionResult.Facts.AverageCognitiveFriction,
                template_debrief = SessionResult.Debrief
            });

            using (var request = new UnityWebRequest(GameSession.EdgeHttpBase.TrimEnd('/') + "/aar/debrief", UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = debriefTimeoutSeconds;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success) yield break;
                string text;
                try
                {
                    text = (string)JObject.Parse(request.downloadHandler.text)["debrief"];
                }
                catch (JsonException)
                {
                    yield break;
                }
                if (string.IsNullOrWhiteSpace(text)) yield break;
                SessionResult.Debrief = text;
                SetText(debriefText, "[AI MENTOR] " + text);
            }
        }

        public void Render()
        {
            if (!SessionResult.HasResult)
            {
                SetText(headlineText, "CHƯA CÓ KẾT QUẢ");
                SetText(summaryText, "Hãy hoàn thành một buổi diễn tập trước.");
                SetText(logText, string.Empty);
                return;
            }

            SetText(headlineText, SessionResult.Passed ? "THOÁT HIỂM AN TOÀN" : "DIỄN TẬP THẤT BẠI");
            // V5.1: the 5-axis radar is measured only in the lab drill; a generated room would show a misleading 0 %
            bool labDrill = SessionResult.DrillScene != SceneNames.GENERATED;
            foreach (var radar in FindObjectsByType<RadarChartView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                radar.gameObject.SetActive(labDrill);

            bool hasScorecard = SessionResult.Scorecard.Count > 0;
            int score = hasScorecard ? AfterActionReport.Total(SessionResult.Scorecard) : SessionResult.Score;

            var summary = new StringBuilder();
            summary.AppendLine($"<b>{GradeRules.Classify(SessionResult.Passed, score)}</b>{(hasScorecard ? "" : $": {score}")}");
            if (hasScorecard)
            {
                // the score itself is on the first page (ResultBoard); here only why points were lost
                foreach (var item in SessionResult.Scorecard)
                {
                    if (item.Points >= item.MaxPoints) continue;
                    summary.AppendLine($"<b>{ResultBoard.Step(item).Name}</b>: {item.Note}");
                    // V1.6: say which PCCC rule and source it comes from.
                    var rule = PcccRuleBook.For("score:" + item.Key);
                    if (rule != null) summary.AppendLine($"<size=75%><color=#9fd3ff>Theo: {rule.Citation}</color></size>");
                }
            }
            else if (!string.IsNullOrEmpty(SessionResult.FailCause)) summary.AppendLine(SessionResult.FailCause);
            SetText(summaryText, summary.ToString());
            SetText(debriefText, string.IsNullOrEmpty(SessionResult.Debrief) ? string.Empty : "[AI MENTOR] " + SessionResult.Debrief);

            SetText(logText, SkillSummary(SessionResult.SkillObservations, SessionResult.SkillMastery).Trim());
        }

        /// <summary>
        /// VL.2: the AAR shows each PCCC skill this drill tested (shown / not yet) and the learner's mastery across
        /// sessions, so the debrief is about skills, not only a total score that can be gamed.
        /// </summary>
        public static string SkillSummary(System.Collections.Generic.IReadOnlyList<SkillObservation> observations,
                                          System.Collections.Generic.IReadOnlyDictionary<string, float> mastery)
        {
            if (observations == null || observations.Count == 0) return string.Empty;
            var sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine("<b>KỸ NĂNG PCCC</b> <size=70%>(mức thành thạo qua các buổi)</size>");
            foreach (var o in observations)
            {
                var rule = PcccRuleBook.Get(o.Skill);
                float p = mastery != null && mastery.TryGetValue(o.Skill, out var v) ? v : 0f;
                string title = rule != null ? rule.Title : o.Skill;
                string help = o.Hint > 0 ? $"; {Scaffolding.Label(o.Hint)}" : "";
                sb.AppendLine($"{(o.Correct ? "<color=#7CFC9A>ĐẠT</color>" : "<color=#FF8A80>CHƯA</color>")} {title}: {p * 100f:F0}%{help}");
            }
            return sb.ToString();
        }

        [SerializeField] private GameObject nextLevelButton;

        /// <summary>Course: the next level, once this one is passed.</summary>
        public void NextLevel()
        {
            var cur = Course.Current;
            if (cur == null) return;
            int i = Course.IndexOf(cur);
            if (i < 0 || i + 1 >= Course.Levels.Count || !Course.Passed(cur.Id) || !Course.Unlocked(i + 1)) return;
            CourseLauncher.Start(Course.Levels[i + 1], GameSession.StudentId);
        }

        private void ShowCourseLevel()
        {
            var cur = Course.Current;
            int i = cur != null ? Course.IndexOf(cur) : -1;
            bool next = i >= 0 && i + 1 < Course.Levels.Count && Course.Passed(cur.Id) && Course.Unlocked(i + 1);
            if (nextLevelButton != null) nextLevelButton.SetActive(next);
            if (cur != null && headlineText != null)
                headlineText.text = $"MÀN {i + 1}: {cur.Title.ToUpperInvariant()}\n<size=60%>{headlineText.text} · {Course.Stars(cur.Id)}/3 sao (cao nhất {Mathf.Max(0, Course.BestScore(cur.Id))}/100)</size>";
        }

        public void Retry()
        {
            string scene = string.IsNullOrEmpty(SessionResult.DrillScene) ? SceneNames.LAB : SessionResult.DrillScene;
            GameSession.Begin(GameSession.Mode, GameSession.StudentId);
            SessionResult.Reset();
            SessionResult.DrillScene = scene;
            SceneFlowManager.Load(scene);
        }

        public void BackToMenu()
        {
            SceneFlowManager.Load(SceneNames.MAIN_MENU);
        }

        private static void SetText(TextMeshProUGUI target, string value)
        {
            if (target != null) target.text = value;
        }
    }
}
