using Unity.XR.CoreUtils;
using UnityEngine;

namespace EscapeFire.Lesson
{
    /// <summary>
    /// Station 0 (playtest 18/11: nobody taught the controllers, yet station 3 needs a two-handed extinguisher): four
    /// small tasks, in order — pick up the block (grip), press the green button with the fingertip (poke), get down
    /// low (real crouch), walk onto the circle with the left thumbstick. Each is checked from what really happened.
    /// </summary>
    public class ControlsCheck : MonoBehaviour, IPracticeCheck
    {
        [SerializeField] private Transform block;
        [SerializeField] private float blockRestY;
        [SerializeField] private PokeAction button;
        [SerializeField] private Transform circle;
        [SerializeField] private float circleRadius = 0.45f;

        private Transform _head, _origin;
        private GameObject _buttonLabel;
        private int _step;
        private float _lowFor;

        public int StepsDone => _step;

        public void Configure(Transform grabBlock, PokeAction pokeButton, Transform floorCircle)
        {
            block = grabBlock; blockRestY = grabBlock.position.y; button = pokeButton; circle = floorCircle;
        }

        public bool Done => _step >= 4;

        public string Instruction
        {
            get
            {
                string[] tasks =
                {
                    "Chĩa tia vào khối hộp vàng tới khi tia chuyển VÀNG, giữ nút HÔNG (ngón giữa) để cầm, nhấc nó lên.",
                    "Chạm đầu NGÓN TRỎ vào nút xanh trên bàn (không cần bóp nút nào).",
                    "Khom người hoặc ngồi xuống thật thấp (đầu thấp hơn mặt bàn) trong 1 giây.",
                    "Gạt cần analog TRÁI để đi tới vòng tròn xanh trên sàn.",
                };
                var sb = new System.Text.StringBuilder();
                // one task at a time: the next one shows up when this one is done
                if (_step < tasks.Length) sb.Append("<b>Bước ").Append(_step + 1).Append('/').Append(tasks.Length).Append("</b>\n").Append(tasks[_step]).Append('\n');
                return sb.ToString();
            }
        }

        public string Feedback => "";

        private void Start()
        {
            if (button != null && button.transform.parent != null)
            {
                var label = button.transform.parent.Find(button.name + "_Label");
                if (label != null) _buttonLabel = label.gameObject;
            }
            Reveal();
        }

        /// <summary>The button and the circle appear when their task comes up.</summary>
        private void Reveal()
        {
            bool press = _step >= 1, walk = _step >= 3;
            if (button != null && button.gameObject.activeSelf != press) button.gameObject.SetActive(press);
            if (_buttonLabel != null && _buttonLabel.activeSelf != press) _buttonLabel.SetActive(press);
            if (circle != null && circle.gameObject.activeSelf != walk) circle.gameObject.SetActive(walk);
        }

        private void Update()
        {
            Reveal();
            if (_head == null)
            {
                var o = FindFirstObjectByType<XROrigin>();
                if (o != null && o.Camera != null) { _head = o.Camera.transform; _origin = o.transform; }
                if (_head == null) return;
            }
            switch (_step)
            {
                case 0: if (block != null && block.position.y > blockRestY + 0.2f) _step++; break;
                case 1: if (button != null && button.Presses > 0) _step++; break;
                case 2:
                    _lowFor = _head.position.y - _origin.position.y < 0.95f ? _lowFor + Time.deltaTime : 0f;
                    if (_lowFor > 1f) _step++;
                    break;
                case 3:
                    Vector3 d = _head.position - circle.position; d.y = 0f;
                    if (d.magnitude < circleRadius) _step++;
                    break;
            }
        }
    }
}
