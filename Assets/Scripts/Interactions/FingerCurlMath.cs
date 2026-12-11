using UnityEngine;

namespace EscapeFire.Interactions
{
    /// <summary>
    /// Pure-logic finger curl mapping and contact-clamping math for procedural VR hand poses.
    /// </summary>
    public static class FingerCurlMath
    {
        public static float ComputeDesiredCurl(bool isIndex, bool isThumb, float grip, float trigger)
        {
            float g = Mathf.Clamp01(grip);
            float t = Mathf.Clamp01(trigger);
            if (isIndex) return t;
            if (isThumb) return Mathf.Max(g, t) * 0.6f;
            return g;
        }

        public static float ResolveContactCurl(float desiredCurl01, float contactFraction01, float maxCurlDeg)
        {
            float clamped = Mathf.Min(Mathf.Clamp01(desiredCurl01), Mathf.Clamp01(contactFraction01));
            return clamped * maxCurlDeg;
        }
    }
}
