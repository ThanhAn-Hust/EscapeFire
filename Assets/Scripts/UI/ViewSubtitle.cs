using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using EscapeFire.Core;

namespace EscapeFire.UI
{
    /// <summary>
    /// Playtest 18/11: the Mentor only wrote on the wrist HUD, which a frightened first-timer never looks at. Every
    /// Mentor line is now also a subtitle floating in front of the eyes (lower part of the view, follows the head
    /// smoothly), shown for a few seconds. The guided coach can pin its current step line here. Added to the camera
    /// of every scene automatically.
    /// </summary>
    public class ViewSubtitle : MonoBehaviour
    {
        public static ViewSubtitle Instance { get; private set; }

        private TextMeshPro _text;
        private Transform _panel;
        private Renderer _back, _icon;
        /// <summary>How far ahead the caption floats when nothing is in the way; nearer to a wall it comes closer (and smaller).</summary>
        public const float Distance = 0.9f, Nearest = 0.28f;
        private const float IconSize = 0.085f;
        private float _reach = 1f;
        private Vector2 _size = new Vector2(0.62f, 0.13f);
        private Quaternion _facing = Quaternion.identity;
        private Vector3 _offset;
        private bool _placed;
        private string _shownLine;

        public Transform Panel => _panel;
        private string _transient = "", _pinned = "";
        private float _transientUntil;

        public string Shown => _text != null ? _text.text : "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        private static void OnSceneLoaded(Scene s, LoadSceneMode m) => Attach();

        private static void Attach()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (cam.GetComponent<ViewSubtitle>() == null) cam.gameObject.AddComponent<ViewSubtitle>();
            // every scene gets the Mentor's voice (the lab has its own; the lesson, menu and generated rooms did not)
            if (FindFirstObjectByType<EscapeFire.Scenario.MentorVoice>() == null) cam.gameObject.AddComponent<EscapeFire.Scenario.MentorVoice>();
        }

        private void Awake()
        {
            Instance = this;
            _panel = new GameObject("ViewSubtitle").transform;
            _panel.SetParent(null, false);
            var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "Back";
            Destroy(back.GetComponent<Collider>());
            back.transform.SetParent(_panel, false);
            back.transform.localScale = new Vector3(0.62f, 0.13f, 1f);
            back.transform.localPosition = new Vector3(0f, 0f, 0.002f);
            var mat = OnTop(3990, new Color(0f, 0f, 0f, 0.82f));
            _back = back.GetComponent<Renderer>();
            _back.sharedMaterial = mat;
            _text = new GameObject("Text").AddComponent<TextMeshPro>();
            _text.transform.SetParent(_panel, false);
            _text.rectTransform.sizeDelta = new Vector2(0.6f, 0.12f);
            _text.fontSize = 0.32f;
            _text.enableAutoSizing = true;
            _text.fontSizeMin = 0.18f;
            _text.fontSizeMax = 0.32f;
            _text.alignment = TextAlignmentOptions.Center;
            _text.color = Color.white;
            var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/EF_Vietnamese SDF");
            if (font != null) _text.font = font;
            _text.fontMaterial.renderQueue = 4000; // over smoke / veil
            _text.fontMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            _icon = Pictogram.Quad(_panel, "Icon", "question", Color.white, Vector3.zero, Vector2.one * IconSize, 48);
            _icon.sharedMaterial = OnTop(3998, Color.white);
            Show();
        }

        /// <summary>
        /// Never hidden: signs and other dressing without a collider stick out of the walls and covered the caption even
        /// when it was on the right side of the wall (the 114 address plate). UI/Default takes its depth test per material.
        /// </summary>
        private static Material OnTop(int queue, Color color)
        {
            var m = new Material(Shader.Find("UI/Default")) { renderQueue = queue, color = color };
            m.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            return m;
        }

        private void OnEnable() => EventBus<MentorMessageEvent>.Subscribe(OnMentor);

        private void OnDisable() => EventBus<MentorMessageEvent>.Unsubscribe(OnMentor);

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_panel != null) Destroy(_panel.gameObject);
        }

        private void OnMentor(MentorMessageEvent e)
        {
            _transient = e.Message;
            _transientUntil = Time.time + Mathf.Clamp(2.5f + e.Message.Length * 0.06f, 4f, 9f);
            Show();
        }

        /// <summary>A line that stays while it is relevant (the guided coach's current step); null clears it.</summary>
        public void Pin(string line)
        {
            _pinned = line ?? "";
            Show();
        }

        /// <summary>Takes away whatever is shown.</summary>
        public void Quiet()
        {
            if (_pinned.Length == 0 && _transientUntil <= 0f) return;
            _pinned = "";
            _transient = "";
            _transientUntil = 0f;
            Show();
        }

        private void Show()
        {
            if (_text == null) return;
            bool transient = Time.time < _transientUntil && _transient.Length > 0;
            string s = transient ? _transient : _pinned;
            _panel.gameObject.SetActive(s.Length > 0);
            if (s == _shownLine) return;
            _shownLine = s;
            var c = Captions.For(s);
            _text.text = c.Text ?? "";
            Layout(c.Icon);
        }

        /// <summary>Pictogram on the left, words beside it; the plate is only as wide as the words need.</summary>
        private void Layout(string icon)
        {
            bool pic = icon != null;
            bool few = _text.text.Length <= 40;
            float size = few ? 0.42f : 0.32f;
            _text.enableAutoSizing = false;
            _text.fontSize = size;
            float words = Mathf.Clamp(_text.GetPreferredValues(_text.text, 10f, 1f).x + 0.015f, 0.12f, 0.5f);
            _text.enableAutoSizing = true; // long lines shrink to fit
            _text.fontSizeMax = size;
            _text.alignment = pic ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            float left = pic ? IconSize + 0.03f : 0.015f;
            _size = new Vector2(left + words + 0.02f, few ? 0.105f : 0.13f);
            _back.transform.localScale = new Vector3(_size.x, _size.y, 1f);
            _text.rectTransform.sizeDelta = new Vector2(words, _size.y - 0.01f);
            _text.transform.localPosition = new Vector3(-_size.x / 2f + left + words / 2f, 0f, 0f);
            _icon.gameObject.SetActive(pic);
            if (!pic) return;
            _icon.sharedMaterial.SetTexture("_MainTex", Pictogram.Get(icon));
            _icon.transform.localPosition = new Vector3(-_size.x / 2f + 0.01f + IconSize / 2f, 0f, 0f);
        }

        private void LateUpdate()
        {
            if (Time.time >= _transientUntil && _transient.Length > 0) { _transient = ""; Show(); }
            if (!_panel.gameObject.activeSelf) return;
            // lower part of the view, 0.9 m ahead; follows the head's yaw smoothly (no jitter with head bobbing)
            Vector3 fwd = transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.02f) { fwd = transform.up * -Mathf.Sign(transform.forward.y); fwd.y = 0f; } // straight down / up
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            // 17 degrees below the horizon, but always in sight: someone looking down at what their hands do (the radio)
            // gets it just above the middle of the view, not somewhere over their head
            float gaze = Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            float elevation = Mathf.Clamp(Mathf.Clamp(-17f, gaze - 17f, gaze + 13f), -75f, 60f);
            Vector3 ahead = Quaternion.AngleAxis(-elevation, Vector3.Cross(Vector3.up, fwd)) * fwd;
            Vector3 wanted = ahead * Distance;
            float k = _placed ? 1f - Mathf.Exp(-8f * Time.deltaTime) : 1f;
            _placed = true;
            _offset = Vector3.Slerp(_offset, wanted, k);
            _facing = Quaternion.Slerp(_facing, Quaternion.LookRotation(ahead, Vector3.up), k);
            // a wall or desk closer than that: the caption comes to this side of it at once, and goes back out smoothly.
            // It shrinks with the distance, so it looks the same size and nothing needs to be read through a wall.
            float clear = Mathf.Max(Nearest / Distance, ViewSpace.Clear(transform, transform.position + _offset, _facing, _size / 2f));
            _reach = clear < _reach ? clear : Mathf.Lerp(_reach, clear, k);
            _panel.SetPositionAndRotation(transform.position + _offset * _reach, _facing);
            _panel.localScale = Vector3.one * _reach;
        }
    }
}
