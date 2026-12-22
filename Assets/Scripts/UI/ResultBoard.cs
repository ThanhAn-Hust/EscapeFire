using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using EscapeFire.Analytics;
using EscapeFire.Core;

namespace EscapeFire.UI
{
    /// <summary>
    /// The result of a drill at a glance (playtest 16/12: the old board was a wall of small print): the score, one
    /// picture per step coloured by how well it went, and at most three things to do better next time. Everything in
    /// words (why points were lost, the rule it comes from, the Mentor's comment) is behind the CHI TIẾT button.
    /// </summary>
    public static class ResultBoard
    {
        public const int MaxAdvice = 3;

        /// <summary>Pictogram, name in two or three words, and what to do next time for one scorecard step.</summary>
        public static (string Icon, string Name, string Advice) Step(ScorecardItem item)
        {
            bool room = SessionResult.DrillScene == SceneNames.GENERATED;
            switch (item.Key)
            {
                case "alarm": return ("bell", "Báo cháy", "Báo cháy ngay, gọi 114");
                case "power_cut": return ("bolt", "Ngắt điện", "Ngắt điện trước khi phun");
                case "agent": return ("extinguisher", "Chọn bình", room ? "Chọn bình đúng loại cháy" : "Cháy điện: dùng bình CO2");
                case "technique": return ("spray", "Dập lửa", "Phun vào gốc lửa, quét");
                case "crouch": return ("crouch", "Khom thấp", "Có khói thì khom thấp");
                case "rescue": return ("rescue", "Cứu người", "Đưa người bị nạn ra cùng");
                case "evacuation": return ("exit", "Thoát nạn", room ? "Ra bằng lối EXIT" : "Thoát bằng thang bộ");
                default: return ("report", item.Label, item.Label);
            }
        }

        public static Color Colour(ScorecardItem i) => i.Points >= i.MaxPoints ? Pictogram.Good : i.Points > 0 ? Pictogram.Partly : Pictogram.Bad;

        /// <summary>The steps that lost the most points, biggest loss first.</summary>
        public static List<ScorecardItem> ToImprove(IEnumerable<ScorecardItem> items) =>
            items.Where(i => i.Points < i.MaxPoints).OrderByDescending(i => i.MaxPoints - i.Points).Take(MaxAdvice).ToList();

        public static GameObject Build(Transform panel, SelfAssessmentResult self)
        {
            var go = new GameObject("Glance", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            go.transform.SetAsFirstSibling(); // behind the buttons
            Transform b = go.transform;
            var items = SessionResult.Scorecard;
            int score = AfterActionReport.Total(items);

            // how it ended
            Color end = SessionResult.Passed ? Pictogram.Good : Pictogram.Bad;
            Pictogram.Ui(b, "EndIcon", SessionResult.Passed ? "check" : "cross", end, new Vector2(-600f, 350f), Vector2.one * 110f);
            Pictogram.UiText(b, "Score", $"<b>{score}</b><size=45%> / 100</size>", 96f, new Vector2(-500f, 225f), new Vector2(330f, 120f));
            Pictogram.Ui(b, "ClockIcon", "clock", Color.white, new Vector2(-265f, 225f), Vector2.one * 60f);
            int t = Mathf.RoundToInt(SessionResult.DurationSeconds);
            Pictogram.UiText(b, "Time", $"{t / 60}:{t % 60:00}", 44f, new Vector2(-160f, 225f), new Vector2(130f, 70f), TextAlignmentOptions.Left);
            if (!SessionResult.Passed && !string.IsNullOrEmpty(SessionResult.FailCause))
            {
                Pictogram.Ui(b, "CauseIcon", "warn", Pictogram.Partly, new Vector2(-10f, 225f), Vector2.one * 70f);
                Pictogram.UiText(b, "Cause", SessionResult.FailCause, 30f, new Vector2(355f, 225f), new Vector2(630f, 80f), TextAlignmentOptions.Left);
            }

            // one tile per step
            float gap = 12f, width = Mathf.Min(220f, (1340f - gap * (items.Count - 1)) / items.Count);
            float x = -(items.Count * width + gap * (items.Count - 1)) / 2f + width / 2f;
            foreach (var item in items)
            {
                var s = Step(item);
                Color c = Colour(item);
                var tile = Pictogram.Ui(b, "Step_" + item.Key, null, new Color(1f, 1f, 1f, 0.07f), new Vector2(x, 35f), new Vector2(width, 240f)).transform;
                Pictogram.Ui(tile, "Icon", s.Icon, c, new Vector2(0f, 55f), Vector2.one * 104f);
                Pictogram.UiText(tile, "Name", s.Name, 30f, new Vector2(0f, -25f), new Vector2(width - 8f, 42f));
                float bar = width - 36f, share = Mathf.Clamp01((float)item.Points / Mathf.Max(1, item.MaxPoints));
                Pictogram.Ui(tile, "Track", null, new Color(1f, 1f, 1f, 0.16f), new Vector2(0f, -60f), new Vector2(bar, 14f));
                if (share > 0f) Pictogram.Ui(tile, "Bar", null, c, new Vector2(-bar * (1f - share) / 2f, -60f), new Vector2(bar * share, 14f));
                Pictogram.UiText(tile, "Points", $"{item.Points}/{item.MaxPoints}", 30f, new Vector2(0f, -93f), new Vector2(width - 8f, 40f));
                if (self != null && self.Unnoticed.Contains(item.Label)) // the learner thought this one was fine
                    Pictogram.Ui(tile, "Unnoticed", "eye", Pictogram.Partly, new Vector2(width / 2f - 26f, 96f), Vector2.one * 40f);
                x += width + gap;
            }

            // next time
            var improve = ToImprove(items);
            if (improve.Count == 0)
                Pictogram.UiText(b, "Advice", "Không sai bước nào!", 40f, new Vector2(0f, -150f), new Vector2(900f, 70f));
            for (int i = 0; i < improve.Count; i++)
            {
                var s = Step(improve[i]);
                float ax = (i - (improve.Count - 1) / 2f) * 450f;
                Pictogram.Ui(b, "AdviceIcon_" + i, s.Icon, Pictogram.Partly, new Vector2(ax - 180f, -150f), Vector2.one * 70f);
                Pictogram.UiText(b, "Advice_" + i, s.Advice, 30f, new Vector2(ax + 37f, -150f), new Vector2(340f, 80f), TextAlignmentOptions.Left);
            }
            return go;
        }
    }
}
