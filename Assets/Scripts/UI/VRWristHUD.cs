using UnityEngine;
using TMPro;
using EscapeFire.Core;
using EscapeFire.Player;

namespace EscapeFire.UI
{
    /// <summary>
    /// Read-out on the left wrist, in pictures only (playtest 16/12: too many words on the hand): lungs + bar = oxygen,
    /// heart + bar = health, and a figure that stands (amber: your head is in the smoke layer) or stoops (green).
    /// The Mentor's lines are heard and captioned in front of the eyes (<see cref="ViewSubtitle"/>), not repeated here.
    /// </summary>
    public class VRWristHUD : MonoBehaviour
    {
        public const float PanelWidth = 0.13f;
        public const float PanelHeight = 0.06f;
        private const float BarWidth = 0.052f, BarHeight = 0.011f, BarLeft = -0.032f;

        [Header("Old text read-outs (kept in the scenes, not shown)")]
        [SerializeField] private TextMeshPro oxygenText;
        [SerializeField] private TextMeshPro healthText;
        [SerializeField] private TextMeshPro crouchStatusText;
        [SerializeField] private TextMeshPro aiMentorText;

        [Header("Player System References")]
        [SerializeField] private OxygenSystem oxygenSystem;
        [SerializeField] private HealthSystem healthSystem;
        [SerializeField] private VRHeightDetector heightDetector;

        private static readonly Color Oxygen = new Color(0.25f, 0.8f, 1f), Health = new Color(0.3f, 0.9f, 0.45f);
        private Renderer _oxygenIcon, _oxygenBar, _healthIcon, _healthBar, _stand, _crouch;

        private void Awake()
        {
            foreach (var t in new[] { oxygenText, healthText, crouchStatusText, aiMentorText }) if (t != null) t.gameObject.SetActive(false);
            Pictogram.Quad(transform, "Panel", null, new Color(0.02f, 0.04f, 0.07f, 0.8f), new Vector3(0f, 0f, 0.002f), new Vector2(PanelWidth, PanelHeight), 0);
            (_oxygenIcon, _oxygenBar) = Row("Oxygen", "lungs", Oxygen, 0.0145f);
            (_healthIcon, _healthBar) = Row("Health", "heart", Health, -0.0145f);
            _stand = Pictogram.Quad(transform, "Standing", "stand", Pictogram.Partly, new Vector3(0.043f, 0f, 0f), Vector2.one * 0.05f, 3);
            _crouch = Pictogram.Quad(transform, "Crouching", "crouch", Pictogram.Good, new Vector3(0.043f, 0f, 0f), Vector2.one * 0.05f, 3);
        }

        private (Renderer, Renderer) Row(string what, string icon, Color color, float y)
        {
            var i = Pictogram.Quad(transform, what + "Icon", icon, color, new Vector3(-0.049f, y, 0f), Vector2.one * 0.024f, 3);
            Pictogram.Quad(transform, what + "Track", null, new Color(1f, 1f, 1f, 0.18f), new Vector3(BarLeft + BarWidth / 2f, y, 0.001f), new Vector2(BarWidth, BarHeight), 1);
            return (i, Pictogram.Quad(transform, what + "Bar", null, color, new Vector3(0f, y, 0f), new Vector2(BarWidth, BarHeight), 2));
        }

        private void Start()
        {
            if (oxygenSystem == null) oxygenSystem = FindFirstObjectByType<OxygenSystem>();
            if (healthSystem == null) healthSystem = FindFirstObjectByType<HealthSystem>();
            if (heightDetector == null) heightDetector = FindFirstObjectByType<VRHeightDetector>();
        }

        private void Update()
        {
            if (oxygenSystem != null) Fill(_oxygenIcon, _oxygenBar, oxygenSystem.CurrentOxygen / 100f, Oxygen);
            if (healthSystem != null) Fill(_healthIcon, _healthBar, healthSystem.CurrentHealth / 100f, Health);
            bool low = heightDetector != null && heightDetector.IsCrouching;
            _crouch.enabled = low;
            _stand.enabled = heightDetector != null && !low;
        }

        private static void Fill(Renderer icon, Renderer bar, float share, Color color)
        {
            share = Mathf.Clamp01(share);
            if (share < 0.3f) color = Color.Lerp(Pictogram.Bad, Color.white, Mathf.PingPong(Time.time * 2f, 0.5f)); // running out: blinks red
            var t = bar.transform;
            t.localScale = new Vector3(BarWidth * Mathf.Max(share, 0.001f), BarHeight, 1f);
            t.localPosition = new Vector3(BarLeft + BarWidth * share / 2f, t.localPosition.y, 0f);
            bar.sharedMaterial.SetColor("_BaseColor", color);
            icon.sharedMaterial.SetColor("_BaseColor", color);
        }
    }
}
