using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using EscapeFire.Core;

namespace EscapeFire.Interactions
{
    /// <summary>
    /// Handheld radio / phone for the 114 call (plan Phần B.1-2): pick it up and hold push-to-talk while speaking:
    /// the red button with a finger of the other hand, or the trigger of the hand that holds the radio. Headset playtest
    /// 16/12: the learner pressed the red button, which was only a picture, and the trigger counted only within 15 cm of
    /// the mouth, where the radio bumps into the headset. Now it works wherever the radio is held; far from the mouth
    /// there is one hint. While the button is down the microphone listens (speech-to-text through
    /// <see cref="SpeechServices.Input"/>) and what was said goes to <see cref="TranscriptHeard"/> (the 114 dialogue).
    /// Without speech recognition a press of <see cref="SpokenSeconds"/> counts as a sentence: <see cref="SpokeWithoutMic"/>.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Radio : MonoBehaviour
    {
        /// <summary>Further than this from the mouth: a hint to bring it closer (it still transmits).</summary>
        public const float HintDistance = 0.4f;
        /// <summary>No speech recognition: the button held this long is one sentence said.</summary>
        public const float SpokenSeconds = 0.8f;
        private const float PressReach = 0.015f, ReleaseReach = 0.03f, ButtonTravel = 0.003f;

        [Tooltip("Speech-to-text results arriving this long after PTT is released still count (STT latency).")]
        [SerializeField] private float lateTranscriptSeconds = 4f;
        [SerializeField] private Renderer txLight;

        private XRGrabInteractable _grab;
        private Transform _head;
        private ISpeechInput _input;
        private float _releasedAt = -100f;
        private bool _farHintShown;
        private float _keyedAt;
        private Transform _button;
        private Vector3 _buttonRest;
        private Player.ControllerHand[] _hands;
        private Player.ControllerHand _finger;

        /// <summary>The red button is held down by a finger of the free hand.</summary>
        public bool ButtonPressed => _finger != null;
        private bool HearsSpeech => _input != null && _input.IsReady;

        public bool IsTransmitting { get; private set; }
        public int Transmissions { get; private set; }
        public event Action<string> TranscriptHeard;
        public event Action SpokeWithoutMic;

        private void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
            _button = transform.Find("PTT");
            if (_button != null) _buttonRest = _button.localPosition;
            // the other hand comes to press the button: closing its fingers there must not take the radio away
            var near = GetComponent<NearOnlyFilter>();
            if (near != null) near.Exclusive = true;
        }

        private void OnDisable() => Bind(null);

        private void Bind(ISpeechInput input)
        {
            if (ReferenceEquals(_input, input)) return;
            if (_input != null) _input.TranscriptReady -= OnTranscript;
            _input = input;
            if (_input != null) _input.TranscriptReady += OnTranscript;
        }

        private void Update()
        {
            Bind(SpeechServices.Input);
            if (_head == null)
            {
                var origin = FindFirstObjectByType<XROrigin>();
                if (origin != null && origin.Camera != null) _head = origin.Camera.transform;
            }

            var holder = _grab.isSelected ? _grab.firstInteractorSelecting as XRBaseInputInteractor : null;
            _finger = holder != null ? FingerOnButton(holder) : null;
            bool tx = holder != null && (_finger != null || holder.activateInput.ReadIsPerformed());

            if (tx && !IsTransmitting)
            {
                Transmissions++;
                _keyedAt = Time.time;
                HandHaptics.Pulse(holder, 0.4f, 0.05f);
                if (!_farHintShown && _head != null && Vector3.Distance(transform.position, WetTowel.Mouth(_head)) > HintDistance)
                {
                    _farHintShown = true;
                    EventBus<MentorMessageEvent>.Publish(new MentorMessageEvent("Đưa bộ đàm lại gần miệng hơn cho 114 nghe rõ."));
                }
                if (HearsSpeech) _input.BeginListening();
            }
            else if (!tx && IsTransmitting)
            {
                _releasedAt = Time.time;
                if (HearsSpeech) _input.EndListening();
                else if (Time.time - _keyedAt >= SpokenSeconds) SpokeWithoutMic?.Invoke();
            }
            IsTransmitting = tx;
            if (_button != null) // the button sinks into the case while it is pressed
                _button.localPosition = _buttonRest - (tx ? _buttonRest.x > 0f ? Vector3.right : Vector3.left : Vector3.zero) * ButtonTravel;
            if (txLight != null) txLight.enabled = tx;
        }

        /// <summary>The free hand whose index or thumb tip is on the red button (kept until it clearly leaves).</summary>
        private Player.ControllerHand FingerOnButton(XRBaseInputInteractor holder)
        {
            if (_button == null) return null;
            if (_hands == null || _hands.Length < 2 || _hands[0] == null)
                _hands = FindObjectsByType<Player.ControllerHand>(FindObjectsSortMode.None);
            foreach (var h in _hands)
            {
                if (h == null || !h.isActiveAndEnabled || h.IndexTip == null || holder.transform.IsChildOf(h.transform)) continue;
                var tips = h.GetFingertipWorldPositions();
                float d = Mathf.Min(ToButton(tips[1]), ToButton(tips[0]));
                if (d <= (_finger == h ? ReleaseReach : PressReach)) return h;
            }
            return null;
        }

        private float ToButton(Vector3 p) // the button is a unit cube mesh scaled to size
        {
            Vector3 l = _button.InverseTransformPoint(p);
            var onFace = new Vector3(Mathf.Clamp(l.x, -0.5f, 0.5f), Mathf.Clamp(l.y, -0.5f, 0.5f), Mathf.Clamp(l.z, -0.5f, 0.5f));
            return Vector3.Distance(p, _button.TransformPoint(onFace));
        }

        private void OnTranscript(string text)
        {
            if (!IsTransmitting && Time.time - _releasedAt > lateTranscriptSeconds) return; // not keyed: nobody heard it
            TranscriptHeard?.Invoke(text);
        }
    }
}
