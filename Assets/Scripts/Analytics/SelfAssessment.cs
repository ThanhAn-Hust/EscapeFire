using System.Collections.Generic;
using System.Text;

namespace EscapeFire.Analytics
{
    /// <summary>How the learner's own judgement matched what the drill measured.</summary>
    public sealed class SelfAssessmentResult
    {
        public int Total;
        public int Matched;
        /// <summary>Steps done wrong that the learner thought were fine.</summary>
        public List<string> Unnoticed = new List<string>();
        /// <summary>Steps the learner thought were wrong that were fine.</summary>
        public List<string> Underrated = new List<string>();
    }

    /// <summary>
    /// Kolb's reflective observation: before any score is shown the learner says which steps they think went wrong,
    /// then sees how that compares with the record of the drill.
    /// </summary>
    public static class SelfAssessment
    {
        /// <summary>A step counts as "not right" when it lost any points.</summary>
        public static bool Wrong(ScorecardItem item) => item.Points < item.MaxPoints;

        public static SelfAssessmentResult Compare(IReadOnlyList<ScorecardItem> items, ICollection<string> flaggedKeys)
        {
            var result = new SelfAssessmentResult { Total = items.Count };
            foreach (var item in items)
            {
                bool flagged = flaggedKeys.Contains(item.Key);
                if (flagged == Wrong(item)) result.Matched++;
                else if (flagged) result.Underrated.Add(item.Label);
                else result.Unnoticed.Add(item.Label);
            }
            return result;
        }

        public static string Summary(SelfAssessmentResult r)
        {
            var sb = new StringBuilder();
            sb.Append($"<b>TỰ ĐÁNH GIÁ</b>: khớp {r.Matched}/{r.Total} bước");
            if (r.Unnoticed.Count > 0) sb.Append($"\n<color=#FF8A80>Bạn tưởng đã đúng nhưng chưa:</color> {string.Join("; ", r.Unnoticed)}");
            if (r.Underrated.Count > 0) sb.Append($"\n<color=#7CFC9A>Bạn làm đúng hơn bạn nghĩ:</color> {string.Join("; ", r.Underrated)}");
            return sb.ToString();
        }
    }
}
