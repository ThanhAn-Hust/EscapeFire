using UnityEngine;

namespace EscapeFire.NPC
{
    /// <summary>Somebody who stays in one pose: sitting on the grass getting their breath back, kneeling beside a casualty.</summary>
    public class HoldsPose : MonoBehaviour
    {
        [SerializeField] private BodyPose pose = BodyPose.SitSlumped;

        public void Configure(BodyPose p) => pose = p;

        private void OnEnable()
        {
            var body = GetComponent<NpcBodyPose>();
            if (body == null) body = gameObject.AddComponent<NpcBodyPose>();
            body.Set(pose, 0.01f);
        }
    }
}
