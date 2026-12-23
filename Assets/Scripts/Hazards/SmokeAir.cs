using System.Collections.Generic;
using UnityEngine;

namespace EscapeFire.Hazards
{
    /// <summary>
    /// The one answer to "is this head in smoke?": the smoke of the space the head is really in (the lab's layer inside
    /// the lab, the corridor's / stairwell's own layer there). What is said, what costs oxygen and what is scored all
    /// ask here, so nobody is told about smoke at head height that is only in the room next door.
    /// </summary>
    public static class SmokeAir
    {
        /// <summary>Thinner than this a layer is haze: seen, but nobody has to duck.</summary>
        public const float MinThickness = 0.3f;

        private static SmokeDensityController _lab;
        private static readonly List<SmokeZone> Zones = new List<SmokeZone>();

        internal static void Add(SmokeZone z) { if (!Zones.Contains(z)) Zones.Add(z); }
        internal static void Remove(SmokeZone z) => Zones.Remove(z);

        /// <summary>World height of the smoke's underside where <paramref name="head"/> is; +infinity in clean air.</summary>
        public static float LayerAt(Vector3 head)
        {
            foreach (var z in Zones)
                if (z != null && z.Space.Contains(head)) return z.Thickness > MinThickness ? z.LayerBottom : float.PositiveInfinity;
            if (_lab == null) _lab = Object.FindFirstObjectByType<SmokeDensityController>();
            if (_lab != null && head.y > -0.5f && _lab.ContainsXZ(head)) return _lab.CurrentSmokeHeight;
            return float.PositiveInfinity;
        }

        public static bool AtHead(Vector3 head) => head.y >= LayerAt(head);
    }
}
