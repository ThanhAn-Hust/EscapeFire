using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using EscapeFire.Analytics;

namespace EscapeFire.Core
{
    /// <summary>One level of the course (Resources/Course.json).</summary>
    public sealed class CourseLevel
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("title")] public string Title;
        [JsonProperty("place")] public string Place;
        [JsonProperty("goal")] public string Goal;
        [JsonProperty("skills")] public List<string> Skills = new List<string>();
        [JsonProperty("scene")] public string Scene;          // "lab" | "generated"
        [JsonProperty("scenario")] public string Scenario;    // Resources/Scenarios/<name>.json for generated rooms
        [JsonProperty("mode")] public string Mode = "Guided"; // Guided | Exam
        [JsonProperty("forced")] public JObject Forced;        // a challenge applied when the fire breaks out (lab)

        public TrainingMode TrainingMode => Mode == "Exam" ? TrainingMode.Exam : TrainingMode.Guided;
        public bool InLab => Scene == "lab";
    }

    /// <summary>
    /// The course (playtest 18/11: one 2-minute scenario was not enough depth): six levels from a small fire to the
    /// full exam, each with its goal and the PCCC skills it trains, unlocked in order once the previous level is passed
    /// and the skills it can measure are mastered (Bloom's mastery learning), scored in stars from the drill's
    /// score (≥ 90 → 3, ≥ 70 → 2, passed → 1). Progress is kept per device like the rest of the ladder.
    /// </summary>
    public static class Course
    {
        private sealed class Root { [JsonProperty("levels")] public List<CourseLevel> Levels = new List<CourseLevel>(); }

        private static List<CourseLevel> _levels;

        public static IReadOnlyList<CourseLevel> Levels
        {
            get
            {
                if (_levels == null)
                {
                    var asset = Resources.Load<TextAsset>("Course");
                    _levels = asset != null ? JsonConvert.DeserializeObject<Root>(asset.text).Levels : new List<CourseLevel>();
                }
                return _levels;
            }
        }

        /// <summary>The level being played (null for drills started outside the course).</summary>
        public static CourseLevel Current { get; set; }

        public static int IndexOf(CourseLevel l) => _levels == null ? -1 : _levels.IndexOf(l);

        private static string Key(string id, string what) => ProgressionStore.KeyPrefix + "course_" + id + "_" + what;

        public static int BestScore(string id) => PlayerPrefs.GetInt(Key(id, "best"), -1);
        public static bool Passed(string id) => PlayerPrefs.GetInt(Key(id, "passed"), 0) == 1;

        public static int Stars(string id)
        {
            if (!Passed(id)) return 0;
            int s = BestScore(id);
            return s >= 90 ? 3 : s >= 70 ? 2 : 1;
        }

        // What a drill really observes. A skill no drill measures must never be a condition: it could not be met.
        private static readonly string[] LabMeasures =
        {
            "R01_ALARM_EARLY", "R02_POWER_OFF_FIRST", "R03_RIGHT_AGENT", "R04_PASS", "R07_STAY_LOW", "R08_DOOR_BACK_OF_HAND",
            "R09_RESCUE_KEEP_LOW", "R10_NO_ELEVATOR"
        };
        private static readonly string[] RoomMeasures = { "R03_RIGHT_AGENT" };

        private static readonly Dictionary<string, string> LessonStations = new Dictionary<string, string>
        {
            { "R12_FIRE_TRIANGLE", "1. Tam giác cháy" }, { "R03_RIGHT_AGENT", "2. Chọn đúng bình" }, { "R04_PASS", "3. Kỹ thuật PASS" },
            { "R01_ALARM_EARLY", "4. Báo cháy và gọi 114" }, { "R07_STAY_LOW", "5. Thoát nạn trong khói" }
        };

        /// <summary>The skills of a level that its drill can measure — the ones that open the next level.</summary>
        public static List<string> GateSkills(CourseLevel level) =>
            level.Skills.Where((level.InLab ? LabMeasures : RoomMeasures).Contains).ToList();

        /// <summary>Skills of the level before <paramref name="index"/> that are not yet mastered.</summary>
        public static List<string> Missing(int index)
        {
            if (index <= 0 || index >= Levels.Count) return new List<string>();
            var model = SkillStore.Load();
            return GateSkills(Levels[index - 1]).Where(k => !model.IsMastered(k)).ToList();
        }

        /// <summary>
        /// Level 1 opens with the lesson; each next level once the previous one is passed and its measured skills are
        /// mastered. A level that has been open (or played) stays open, even if a skill drops again later.
        /// </summary>
        public static bool Unlocked(int index, bool requireProgression = true)
        {
            if (!requireProgression) return true;
            if (index <= 0) return ProgressionStore.LessonDone;
            if (index >= Levels.Count) return false;
            string id = Levels[index].Id;
            if (PlayerPrefs.GetInt(Key(id, "open"), 0) == 1 || BestScore(id) >= 0) return true;
            if (!Passed(Levels[index - 1].Id) || Missing(index).Count > 0) return false;
            PlayerPrefs.SetInt(Key(id, "open"), 1);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>Why a locked level is locked and what to do about it ("" when it is open).</summary>
        public static string LockReason(int index)
        {
            if (Unlocked(index)) return "";
            if (index <= 0) return "Học BÀI GIẢNG trước.";
            if (!Passed(Levels[index - 1].Id)) return $"Qua màn {index} trước.";
            var model = SkillStore.Load();
            var sb = new StringBuilder($"Cần làm đúng thêm ở màn {index} (chơi lại) các kỹ năng chưa thành thạo:");
            foreach (var k in Missing(index))
            {
                var rule = PcccRuleBook.Get(k);
                sb.Append($"\n• {(rule != null ? rule.Title : k)}: {model.Known(k) * 100f:F0}% / {SkillModel.Mastery * 100f:F0}%");
                if (LessonStations.TryGetValue(k, out var station)) sb.Append($" — ôn trạm \"{station}\" trong Bài giảng");
            }
            return sb.ToString();
        }

        public static int PassedCount()
        {
            int n = 0;
            foreach (var l in Levels) if (Passed(l.Id)) n++;
            return n;
        }

        /// <summary>The result of the drill just played (called by the debrief scene).</summary>
        public static void Record(int score, bool passed)
        {
            if (Current == null) return;
            if (score > BestScore(Current.Id)) PlayerPrefs.SetInt(Key(Current.Id, "best"), score);
            if (passed) PlayerPrefs.SetInt(Key(Current.Id, "passed"), 1);
            PlayerPrefs.Save();
            Unlocked(IndexOf(Current) + 1); // the skills of this drill are already recorded: remember an opening
        }

        public static void ResetAll()
        {
            foreach (var l in Levels)
            {
                PlayerPrefs.DeleteKey(Key(l.Id, "best"));
                PlayerPrefs.DeleteKey(Key(l.Id, "passed"));
                PlayerPrefs.DeleteKey(Key(l.Id, "open"));
            }
            PlayerPrefs.Save();
        }

        /// <summary>For tests: reload Course.json.</summary>
        public static void Reload() => _levels = null;
    }
}
