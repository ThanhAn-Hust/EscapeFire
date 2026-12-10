using UnityEngine;

namespace EscapeFire.Interactions
{
    /// <summary>
    /// One Euro filter for a tracked 3D point (Casiez, Roussel &amp; Vogel, CHI 2012): strong smoothing when the hand is
    /// almost still (removes controller tracking jitter), little lag when it moves fast. Used where a held body follows
    /// the controllers, so the body does not shake with the hand. Pure logic, testable outside Unity's player loop.
    /// </summary>
    public sealed class OneEuroFilter3
    {
        private readonly float _minCutoff, _beta, _dCutoff;
        private Vector3 _x, _dx;
        private bool _init;

        /// <param name="minCutoff">Hz at rest: lower = smoother, more lag.</param>
        /// <param name="beta">How fast the cutoff rises with speed: higher = less lag when moving.</param>
        public OneEuroFilter3(float minCutoff = 1.2f, float beta = 0.6f, float dCutoff = 1f)
        {
            _minCutoff = minCutoff; _beta = beta; _dCutoff = dCutoff;
        }

        public Vector3 Value => _x;

        public void Reset(Vector3 x)
        {
            _x = x; _dx = Vector3.zero; _init = true;
        }

        public Vector3 Filter(Vector3 x, float dt)
        {
            if (!_init || dt <= 0f) { Reset(x); return x; }
            Vector3 dxRaw = (x - _x) / dt;
            _dx = Vector3.Lerp(_dx, dxRaw, Alpha(_dCutoff, dt));
            float cutoff = _minCutoff + _beta * _dx.magnitude;
            _x = Vector3.Lerp(_x, x, Alpha(cutoff, dt));
            return _x;
        }

        private static float Alpha(float cutoff, float dt)
        {
            float tau = 1f / (2f * Mathf.PI * cutoff);
            return 1f / (1f + tau / dt);
        }
    }

    public enum HapticEvent
    {
        Grab,
        WallTouch,
        PinPull,
        Spray,
        HotDoor,
        PersonTouch,
        GripLost,
        HeavyLift,
        EmptyExtinguisher,
        ElectricShock
    }

    public readonly struct HapticPattern
    {
        public readonly float Amplitude;
        public readonly float Duration;

        public HapticPattern(float amplitude, float duration)
        {
            Amplitude = amplitude;
            Duration = duration;
        }
    }

    /// <summary>Unified controller vibration table for all VR interactions (grab, wall contact, pin pull, spray, hot door, rescue).</summary>
    public static class HandHaptics
    {
        public static System.Action<HapticEvent, float, float> OnRecorded;

        public static HapticPattern GetPattern(HapticEvent ev, float scale = 1f)
        {
            float s = Mathf.Clamp01(scale);
            switch (ev)
            {
                case HapticEvent.Grab: return new HapticPattern(0.22f * s, 0.04f);
                case HapticEvent.WallTouch: return new HapticPattern(0.18f * s, 0.03f);
                case HapticEvent.PinPull: return new HapticPattern(0.55f * s, 0.12f);
                case HapticEvent.Spray: return new HapticPattern(0.25f * s, 0.10f);
                case HapticEvent.HotDoor: return new HapticPattern(0.65f * s, 0.25f);
                case HapticEvent.PersonTouch: return new HapticPattern(0.20f * s, 0.05f);
                case HapticEvent.GripLost: return new HapticPattern(0.45f * s, 0.14f);
                case HapticEvent.HeavyLift: return new HapticPattern(0.30f * s, 0.08f);
                case HapticEvent.EmptyExtinguisher: return new HapticPattern(0.40f * s, 0.18f);
                case HapticEvent.ElectricShock: return new HapticPattern(1.00f * s, 0.60f);
                default: return new HapticPattern(0.20f * s, 0.05f);
            }
        }

        public static HapticPattern Record(HapticEvent ev, float scale = 1f)
        {
            var p = GetPattern(ev, scale);
            OnRecorded?.Invoke(ev, p.Amplitude, p.Duration);
            return p;
        }

        public static void Trigger(UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor hand, HapticEvent ev, float scale = 1f)
        {
            var p = Record(ev, scale);
            Pulse(hand, p.Amplitude, p.Duration);
        }

        public static void Pulse(UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor hand, float amplitude, float seconds)
        {
            if (hand == null) return;
            try { hand.SendHapticImpulse(Mathf.Clamp01(amplitude), seconds); }
            catch (System.Exception) { } // simulated controllers have no haptics
        }
    }
}
