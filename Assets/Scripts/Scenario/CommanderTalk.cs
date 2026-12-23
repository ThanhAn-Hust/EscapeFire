using System.Collections;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.UI;
using EscapeFire.Interactions;
using EscapeFire.NPC;

namespace EscapeFire.Scenario
{
    /// <summary>
    /// The report at the assembly point is a talk with a person: the commander walks up to the learner, looks at them and
    /// asks; what he says hangs beside his head and is spoken from where he stands. The learner's possible replies float
    /// within arm's reach and are touched with a finger or picked with the ray. Three short questions: who is still
    /// inside, how is Nam, what about the fire and the power. He corrects a wrong answer. Only the first one is the roll
    /// call that counts (<see cref="AssemblyPoint"/>).
    /// </summary>
    public class CommanderTalk : MonoBehaviour
    {
        [SerializeField] private RectTransform bubble;
        [SerializeField] private TMP_Text words;
        [SerializeField] private RectTransform replies;
        [SerializeField] private Button[] buttons = new Button[0];
        [SerializeField] private AudioSource voice;
        [SerializeField] private float talkDistance = 1.7f;
        [SerializeField] private float replyTimeout = 45f;

        private Transform _head;
        private int _choice = -1;
        private bool _walkingUp;

        /// <summary>The replies are up and he waits for one.</summary>
        public bool Waiting { get; private set; }
        /// <summary>Which question is being asked (1-3), 0 before the talk, 4 once it is over.</summary>
        public int Question { get; private set; }
        /// <summary>The reply that tells the truth right now.</summary>
        public int TrueReply { get; private set; } = -1;
        public string Said => words != null ? words.text : "";
        public Button[] Buttons => buttons;

        public void Configure(RectTransform bubbleCanvas, TMP_Text text, RectTransform replyCanvas, Button[] replyButtons, AudioSource source)
        {
            bubble = bubbleCanvas; words = text; replies = replyCanvas; buttons = replyButtons; voice = source;
        }

        private void Awake()
        {
            bubble.gameObject.SetActive(false);
            replies.gameObject.SetActive(false);
            if (GetComponent<ProceduralWalk>() == null) gameObject.AddComponent<ProceduralWalk>();
        }

        public void Reply0() => _choice = 0;
        public void Reply1() => _choice = 1;
        public void Reply2() => _choice = 2;

        public void Begin(AssemblyPoint point)
        {
            if (Question == 0) StartCoroutine(Talk(point));
        }

        private IEnumerator Talk(AssemblyPoint point)
        {
            Question = 1;
            while (Head() == null) yield return null;
            _walkingUp = true;
            for (float t = 0f; t < 6f && _walkingUp; t += Time.deltaTime) yield return null;
            _walkingUp = false;

            // 1. who is still inside: the roll call
            yield return Ask("Bạn ra rồi, tốt lắm! Trong nhà còn ai không, ở đâu?", (int)point.Expected,
                "Đủ cả, không còn ai", "Còn người ở buồng thang A", "Còn người ở hành lang, thang máy");
            if (_choice < 0) { point.NoAnswer(); yield return Tell("Lần sau nhớ báo ngay còn ai trong nhà nhé.", 2.5f); End(point); yield break; }
            var said = (AssemblyPoint.Report)_choice;
            var truth = point.Expected;
            point.Answer(said);
            if (!point.AnswerCorrect)
                yield return Tell(truth == AssemblyPoint.Report.AllOut ? "Mọi người ra hết rồi mà. Báo sai là đội tôi mất thời gian tìm."
                    : said == AssemblyPoint.Report.AllOut ? "Chưa đủ đâu, trong nhà vẫn còn người! Đội tìm kiếm vào ngay!"
                    : "Không phải chỗ đó. Báo sai chỗ là đội tôi mất thời gian tìm.", 3.5f);
            else if (truth != AssemblyPoint.Report.AllOut) yield return Tell("Rõ! Đội tìm kiếm lên tầng 3 ngay!", 2.5f);

            // 2. the casualty the learner has seen last
            VictimBody nam = null;
            foreach (var v in VictimBody.All) if (v.IsSafe) nam = v;
            if (nam != null)
            {
                Question = 2;
                int state = nam.BreathingChecked ? 0 : 1;
                yield return Ask("Nam bây giờ thế nào?", state, "Bất tỉnh, còn thở", "Bất tỉnh, chưa rõ còn thở", "Tỉnh, tự đi được");
                if (_choice >= 0 && _choice != state)
                    yield return Tell(_choice == 2 ? "Bạn ấy chưa tỉnh đâu. Cứu thương đang lo rồi." : "Chưa chắc thì cứ nói là chưa rõ nhé.", 3f);
            }

            // 3. what the crew walks into
            var c = LabProgressiveScenarioController.Instance;
            var breaker = FindFirstObjectByType<CircuitBreakerSwitch>();
            var fire = c != null ? c.ServerFire : null;
            bool burning = fire != null && fire.gameObject.activeInHierarchy && !fire.IsExtinguished;
            bool power = breaker != null && breaker.IsPowerOn;
            int now = burning ? 2 : power ? 1 : 0;
            Question = 3;
            yield return Ask("Lửa và điện trên đó ra sao?", now, "Lửa đã tắt, điện đã ngắt", "Lửa đã tắt, điện chưa ngắt", "Lửa vẫn còn cháy");
            if (_choice >= 0 && _choice != now)
                yield return Tell(now == 2 ? "Lửa vẫn còn đấy! Anh em mang vòi lên!" : now == 1 ? "Điện chưa ngắt đâu, để tôi cho cắt điện." : "Lửa tắt, điện ngắt rồi, tôi vừa nhận tin.", 3f);
            yield return Tell("Rõ. Cảm ơn bạn, phần còn lại để chúng tôi lo!", 2.2f);
            End(point);
        }

        private void End(AssemblyPoint point)
        {
            Question = 4;
            point.TalkOver();
        }

        private IEnumerator Ask(string question, int truth, params string[] answers)
        {
            _choice = -1;
            TrueReply = truth;
            Say(question);
            yield return new WaitForSeconds(0.9f); // he speaks first, then the replies come up
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].GetComponentInChildren<TMP_Text>().text = answers[i];
                buttons[i].GetComponent<Image>().color = Idle;
            }
            PlaceReplies();
            replies.gameObject.SetActive(true);
            _choice = -1;
            Waiting = true;
            for (float t = 0f; t < replyTimeout && _choice < 0; t += Time.deltaTime)
            {
                // the learner has walked or turned away: the replies come along
                Vector3 to = replies.position - _head.position;
                if (to.magnitude > 1.1f || Vector3.Angle(Flat(to), Flat(transform.position - _head.position)) > 70f) PlaceReplies();
                yield return null;
            }
            Waiting = false;
            if (_choice >= 0)
            {
                buttons[_choice].GetComponent<Image>().color = Chosen;
                yield return new WaitForSeconds(0.45f);
            }
            replies.gameObject.SetActive(false);
        }

        private static readonly Color Idle = new Color(0.10f, 0.16f, 0.24f, 1f), Chosen = new Color(0.10f, 0.55f, 0.30f, 1f);

        private IEnumerator Tell(string line, float seconds)
        {
            Say(line);
            float clip = voice != null && voice.clip != null && voice.isPlaying ? voice.clip.length / voice.pitch + 0.3f : 0f;
            yield return new WaitForSeconds(Mathf.Max(seconds, clip));
        }

        private void Say(string line)
        {
            words.text = line;
            bubble.gameObject.SetActive(true);
            FaceBubble();
            if (voice == null) return;
            voice.Stop();
            voice.clip = Resources.Load<AudioClip>("Voice/" + MentorVoice.LineKey(line));
            if (voice.clip != null) voice.Play();
        }

        private Transform Head()
        {
            if (_head != null) return _head;
            var origin = FindFirstObjectByType<XROrigin>();
            if (origin != null && origin.Camera != null) _head = origin.Camera.transform;
            return _head;
        }

        private void Update()
        {
            if (Question == 0 || Head() == null) return;
            Vector3 to = _head.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 4f * Time.deltaTime);
            if (!_walkingUp) return;
            if (to.magnitude <= talkDistance) { _walkingUp = false; return; }
            transform.position += to.normalized * Mathf.Min(1.25f * Time.deltaTime, to.magnitude - talkDistance);
        }

        private void LateUpdate()
        {
            if (bubble.gameObject.activeSelf && _head != null) FaceBubble();
        }

        /// <summary>Beside his head, on the learner's right, turned to the learner.</summary>
        private void FaceBubble()
        {
            Vector3 dir = Flat(transform.position - _head.position);
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            Vector3 at = transform.position + right * 0.62f + Vector3.up * 1.78f - dir * 0.1f;
            bubble.SetPositionAndRotation(at, Quaternion.LookRotation(Flat(at - _head.position)));
        }

        /// <summary>Between the two of them, at the height of the chest, tilted up to the learner's eyes.</summary>
        private void PlaceReplies()
        {
            Vector3 dir = Flat(transform.position - _head.position);
            Vector3 at = _head.position + dir * 0.55f + Vector3.down * 0.27f;
            replies.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.Slerp(dir, (at - _head.position).normalized, 0.6f)));
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }
    }
}
