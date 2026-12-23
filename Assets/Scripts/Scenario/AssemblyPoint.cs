using Unity.XR.CoreUtils;
using UnityEngine;
using EscapeFire.Core;
using EscapeFire.NPC;

namespace EscapeFire.Scenario
{
    /// <summary>
    /// Assembly point roll call (plan Phần B.1-15, rule R12): reaching the assembly point does not end the drill by
    /// itself — the commander comes up and asks who is still inside (<see cref="CommanderTalk"/>). The right answer
    /// depends on what really happened: somebody left in the corridor, somebody trapped in the lift, a casualty the
    /// stretcher team has not reached yet. The drill is complete when the talk is over.
    /// </summary>
    public class AssemblyPoint : MonoBehaviour
    {
        public enum Report { AllOut = 0, StillInsideStairwell = 1, StillInsideCorridorOrLift = 2 }

        [SerializeField] private CommanderTalk commander;
        [SerializeField] private GameObject hoaHere;          // Hoa on the grass, looked after, if she got out
        [SerializeField] private GameObject minhHere;

        private bool _finished;
        private Transform _head;

        public static AssemblyPoint Instance { get; private set; }
        public CommanderTalk Commander => commander;
        public bool Arrived { get; private set; }
        public bool Answered { get; private set; }
        public bool AnswerCorrect { get; private set; }
        public Report Expected => ExpectedReport();

        public void Configure(CommanderTalk talk, GameObject hoa, GameObject minh)
        {
            commander = talk; hoaHere = hoa; minhHere = minh;
        }

        private void Awake()
        {
            Instance = this;
            if (hoaHere != null) hoaHere.SetActive(false);
            if (minhHere != null) minhHere.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>The learner reached the assembly point (called by the exit zone).</summary>
        public void LearnerArrived()
        {
            if (Arrived) return;
            Arrived = true;
            WhoIsHere();
            if (commander != null) commander.Begin(this);
            else TalkOver();
        }

        private void Update()
        {
            if (Arrived) return;
            if (_head == null)
            {
                var origin = FindFirstObjectByType<XROrigin>();
                if (origin != null && origin.Camera != null) _head = origin.Camera.transform;
                if (_head == null) return;
            }
            // nobody appears out of thin air: they are down there before the learner can see the yard from the ground
            if (_head.position.y > -6.2f && Time.frameCount % 15 == 0) WhoIsHere();
        }

        /// <summary>Only people who really got out are here (Hoa: helped up AND out).</summary>
        private void WhoIsHere()
        {
            bool hoaOut = false, minhOut = false;
            foreach (var n in FindObjectsByType<NPCSimulator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (n.Role == NPCRole.HoaFaint) hoaOut = n.IsOut && !n.gameObject.activeInHierarchy; // brought down by the learner: she is here herself
            var minh = FindFirstObjectByType<PanicRunner>();
            if (minh != null) minhOut = !minh.Trapped && (minh.Gone || Arrived);
            if (hoaHere != null && hoaHere.activeSelf != hoaOut) hoaHere.SetActive(hoaOut);
            if (minhHere != null && minhHere.activeSelf != minhOut) minhHere.SetActive(minhOut);
        }

        public void Answer(Report r)
        {
            if (!Arrived || Answered) return;
            Answered = true;
            AnswerCorrect = r == ExpectedReport() || (r == Report.StillInsideStairwell && AnyVictimInStairwell());
            EventBus<RollCallAnsweredEvent>.Publish(new RollCallAnsweredEvent(AnswerCorrect));
        }

        /// <summary>The learner never said anything.</summary>
        public void NoAnswer()
        {
            if (Answered) return;
            Answered = true;
            AnswerCorrect = false;
        }

        public void TalkOver()
        {
            if (_finished) return;
            _finished = true;
            var c = LabProgressiveScenarioController.Instance;
            if (c != null) c.TriggerHallwayEvacuationWin();
        }

        private static Report ExpectedReport()
        {
            var minh = FindFirstObjectByType<PanicRunner>();
            if (minh != null && minh.Trapped) return Report.StillInsideCorridorOrLift;
            foreach (var n in FindObjectsByType<NPCSimulator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (n.Role == NPCRole.HoaFaint && n.IsFainted && !n.IsOut) return Report.StillInsideCorridorOrLift;
            var r = Report.AllOut;
            foreach (var v in VictimBody.All)
            {
                if (!v.IsSafe) return Report.StillInsideCorridorOrLift;
                if (!v.WithRescuers) r = Report.StillInsideStairwell;
            }
            return r;
        }

        /// <summary>Also true while the stretcher is still on the stairs: saying so is not wrong.</summary>
        private static bool AnyVictimInStairwell()
        {
            foreach (var v in VictimBody.All) if (v.IsSafe && (!v.WithRescuers || v.transform.position.y > -7f)) return true;
            return false;
        }
    }
}
