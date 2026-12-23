using System.Collections.Generic;
using NUnit.Framework;
using EscapeFire.Analytics;

namespace EscapeFire.Tests.EditMode
{
    /// <summary>Scaffolding fitted to the learner and the self-assessment before the score (pure logic).</summary>
    public class LearningTheoryTests
    {
        private static ScorecardItem Item(string key, int points, int max) =>
            new ScorecardItem { Key = key, Label = key, Points = points, MaxPoints = max };

        [Test]
        public void Hints_SoonerAfterAMistake_LaterWhenMastered_NeverOff()
        {
            Assert.AreEqual(8f, Scaffolding.DelaysFor(null).Tell);
            var wrong = new SkillModel();
            wrong.Observe("R01_ALARM_EARLY", false);
            var d = Scaffolding.DelaysFor(wrong.Get("R01_ALARM_EARLY"));
            Assert.AreEqual(new[] { 4f, 8f, 12f }, new[] { d.Tell, d.Show, d.Lead });
            var known = new SkillModel();
            known.Observe("R01_ALARM_EARLY", true);
            known.Observe("R01_ALARM_EARLY", true);
            Assert.IsTrue(known.IsMastered("R01_ALARM_EARLY"));
            d = Scaffolding.DelaysFor(known.Get("R01_ALARM_EARLY"));
            Assert.AreEqual(new[] { 24f, 48f, 72f }, new[] { d.Tell, d.Show, d.Lead });
        }

        [Test]
        public void DoneAfterHelp_IsWeakerEvidence()
        {
            float previous = 1f;
            for (int hint = 0; hint <= 3; hint++)
            {
                var m = new SkillModel();
                m.Observe("R04_PASS", true, Scaffolding.GuessWhenCorrect(hint));
                Assert.Less(m.Known("R04_PASS"), previous, "hint " + hint);
                Assert.Greater(m.Known("R04_PASS"), SkillModel.PInit, "still counts for something");
                previous = m.Known("R04_PASS");
            }
        }

        [Test]
        public void Hints_AreAttachedToTheSkillTheirStepPractises()
        {
            var observations = new List<SkillObservation>
            {
                new SkillObservation { Skill = "R04_PASS", Correct = true },
                new SkillObservation { Skill = "R07_STAY_LOW", Correct = true }
            };
            Scaffolding.MarkHints(observations, new Dictionary<string, int> { { "pin", 1 }, { "spray", 3 }, { "open", 2 } });
            Assert.AreEqual(3, observations[0].Hint);
            Assert.AreEqual(0, observations[1].Hint);
        }

        [Test]
        public void SelfAssessment_ComparesTheGuessWithTheRecord()
        {
            var items = new List<ScorecardItem> { Item("alarm", 10, 10), Item("agent", 0, 15), Item("crouch", 14, 15), Item("rescue", 15, 15) };
            var r = SelfAssessment.Compare(items, new HashSet<string> { "agent", "rescue" });
            Assert.AreEqual(4, r.Total);
            Assert.AreEqual(2, r.Matched);
            CollectionAssert.AreEqual(new[] { "crouch" }, r.Unnoticed);
            CollectionAssert.AreEqual(new[] { "rescue" }, r.Underrated);
            StringAssert.Contains("khớp 2/4", SelfAssessment.Summary(r));
        }
    }
}
