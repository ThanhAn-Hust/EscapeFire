using UnityEngine;
using EscapeFire.Player;

namespace EscapeFire.Interactions
{
    /// <summary>
    /// Pure-logic hand-over-hand crawling rules (section 2.5): allowed only when crouched/crawling under smoke,
    /// hand is near the floor (<= 0.40 m), and grip is held; horizontal pull delta moves the player forward.
    /// </summary>
    public static class HandCrawlMath
    {
        public const float MaxFloorHandHeight = 0.40f;

        public static bool CanCrawl(float headHeightAboveFloor, float calibratedHeight, float handHeightAboveFloor, bool gripping)
        {
            if (!gripping || handHeightAboveFloor > MaxFloorHandHeight) return false;
            return PostureRules.Classify(headHeightAboveFloor, calibratedHeight) != Posture.Standing;
        }

        public static Vector3 ComputePullDelta(Vector3 prevHandLocal, Vector3 currHandLocal, float maxStep = 0.25f)
        {
            Vector3 d = prevHandLocal - currHandLocal;
            d.y = 0f;
            return Vector3.ClampMagnitude(d, maxStep);
        }
    }
}
