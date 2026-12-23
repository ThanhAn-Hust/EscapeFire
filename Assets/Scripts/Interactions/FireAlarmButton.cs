using System;
using UnityEngine;
using EscapeFire.Core;
using EscapeFire.Analytics;

namespace EscapeFire.Interactions
{
    /// <summary>
    /// Interactive Red Fire Alarm Push Button on wall near exit door.
    /// Awards +10 procedure score when activated by player.
    /// </summary>
    public class FireAlarmButton : MonoBehaviour
    {
        [Header("Visuals & Audio")]
        [SerializeField] private MeshRenderer buttonRenderer;
        [SerializeField] private Color activatedColor = Color.yellow;
        [SerializeField] private AudioSource alarmAudio;
        [Tooltip("Part that visibly stays pushed in after activation (optional).")]
        [SerializeField] private Transform pressedElement;
        [SerializeField] private Vector3 pressDepthLocal = new Vector3(0f, 0f, 0.006f);

        public bool IsActivated { get; private set; } = false;
        public bool IsCableCut { get; private set; } = false;
        /// <summary>Raised by shouting / radio: nobody touched the handle, it stays up.</summary>
        public bool RaisedByVoice { get; private set; }
        public event Action OnAlarmActivated;

        private void Awake()
        {
            if (GetComponent<CallPointHand>() == null) gameObject.AddComponent<CallPointHand>(); // pull it down, or point and press
        }

        /// <summary>Anomaly: signal cable cut, the bell stays silent. The learner must raise the alarm by voice.</summary>
        public void CutCable()
        {
            if (IsActivated) return;
            IsCableCut = true;
        }

        /// <summary>Voice command / walkie-talkie alternative (M4) — works even when the cable is cut.</summary>
        public void RaiseAlarmByVoice()
        {
            if (IsActivated) return;
            IsCableCut = false;
            RaisedByVoice = true;
            PushAlarmButton();
        }

        public void PushAlarmButton()
        {
            if (IsActivated) return;
            if (IsCableCut)
            {
                if (buttonRenderer != null) buttonRenderer.material.color = Color.gray;
                EventBus<MentorMessageEvent>.Publish(new MentorMessageEvent(
                    "Chuông không kêu — cáp tín hiệu có thể đã đứt! Còn cách nào khác để báo động cho cả tầng?"));
                return;
            }

            IsActivated = true;
            Debug.Log("[FireAlarmButton] Manual Fire Alarm Button Pressed!");
            // Real call points latch in: the pressed element stays pushed in until reset with a key.
            if (pressedElement != null) pressedElement.localPosition += pressDepthLocal;

            if (buttonRenderer != null)
            {
                buttonRenderer.material.color = activatedColor;
            }

            if (alarmAudio != null && !alarmAudio.isPlaying)
            {
                alarmAudio.Play();
            }

            if (ScoringManager.Instance != null)
            {
                ScoringManager.Instance.AddScore(10, "Gạt cần báo cháy khẩn cấp (+10đ quy trình)");
            }

            OnAlarmActivated?.Invoke();
            EventBus<AlarmActivatedEvent>.Publish(default);
        }

        private void OnTriggerEnter(Collider other)
        {
            // Triggered when VR Hand controller presses button
            if (other.CompareTag("Player") || other.name.Contains("Controller") || other.name.Contains("Hand"))
            {
                PushAlarmButton();
            }
        }
    }
}
