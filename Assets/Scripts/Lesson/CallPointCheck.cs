using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using EscapeFire.Hazards;
using EscapeFire.Interactions;

namespace EscapeFire.Lesson
{
    /// <summary>Station 4 (alarm): press the manual call point.</summary>
    public class CallPointCheck : MonoBehaviour, IPracticeCheck
    {
        [SerializeField] private FireAlarmButton alarm;

        public void Configure(FireAlarmButton a) => alarm = a;

        public bool Done => alarm != null && alarm.IsActivated;
        public string Instruction => "Nắm cần chữ T trên hộp báo cháy rồi kéo xuống, hoặc chĩa tia vào hộp rồi bóp cò.";
        public string Feedback => "";
    }
}
