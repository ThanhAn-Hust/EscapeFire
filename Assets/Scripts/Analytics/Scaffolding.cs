using System;
using System.Collections.Generic;

namespace EscapeFire.Analytics
{
    /// <summary>Seconds a step stays undone before the coach tells the action, lights the object, leads the way.</summary>
    public struct HintDelays
    {
        public float Tell, Show, Lead;
    }

    /// <summary>
    /// Scaffolding fitted to the learner (Wood, Bruner &amp; Ross 1976: help fades as competence grows): a skill the
    /// learner just got wrong is helped sooner, a mastered one much later — never switched off, so nobody gets stuck.
    /// An action done after help is weaker evidence of knowing it. The numbers are design assumptions, not measured.
    /// </summary>
    public static class Scaffolding
    {
        public const float TellAfter = 8f, ShowAfter = 16f, LeadAfter = 24f;

        private static readonly Dictionary<string, string> StepSkill = new Dictionary<string, string>
        {
            { "alarm", "R01_ALARM_EARLY" }, { "call114", "R01_ALARM_EARLY" }, { "power", "R02_POWER_OFF_FIRST" },
            { "take", "R03_RIGHT_AGENT" }, { "pin", "R04_PASS" }, { "spray", "R04_PASS" }, { "hoa", "R09_RESCUE_KEEP_LOW" },
            { "door", "R08_DOOR_BACK_OF_HAND" }, { "minh", "R10_NO_ELEVATOR" }, { "nam", "R09_RESCUE_KEEP_LOW" },
            { "stairs", "R10_NO_ELEVATOR" }
        };

        /// <summary>The rule a coach step practises, null for steps that are not a scored skill.</summary>
        public static string SkillOf(string step) => step != null && StepSkill.TryGetValue(step, out var s) ? s : null;

        public static HintDelays DelaysFor(SkillState state)
        {
            if (state != null && state.Observed > 0 && !state.LastCorrect) return Scaled(0.5f); // 4 / 8 / 12
            if (state != null && state.PKnown >= SkillModel.Mastery) return Scaled(3f);         // 24 / 48 / 72
            return Scaled(1f);
        }

        private static HintDelays Scaled(float k) => new HintDelays { Tell = TellAfter * k, Show = ShowAfter * k, Lead = LeadAfter * k };

        /// <summary>BKT guess probability of a correct action after hint level 0 (only asked) … 3 (led there).</summary>
        public static float GuessWhenCorrect(int hint) =>
            hint <= 0 ? SkillModel.PGuess : hint == 1 ? 0.45f : hint == 2 ? 0.6f : 0.75f;

        /// <summary>Gives each observation the most help any step of its skill needed.</summary>
        public static void MarkHints(List<SkillObservation> observations, IReadOnlyDictionary<string, int> hintsByStep)
        {
            if (observations == null || hintsByStep == null) return;
            for (int i = 0; i < observations.Count; i++)
            {
                var o = observations[i];
                foreach (var kv in hintsByStep)
                    if (SkillOf(kv.Key) == o.Skill) o.Hint = Math.Max(o.Hint, kv.Value);
                observations[i] = o;
            }
        }

        /// <summary>For the after-action review; empty when the learner needed no help.</summary>
        public static string Label(int hint) =>
            hint <= 0 ? "" : hint == 1 ? "được nói việc cần làm" : hint == 2 ? "được chỉ vật cần dùng" : "được dẫn đường tới nơi";
    }
}
