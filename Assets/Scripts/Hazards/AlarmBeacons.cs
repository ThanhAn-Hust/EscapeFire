using UnityEngine;
using EscapeFire.Core;

namespace EscapeFire.Hazards
{
    /// <summary>
    /// The red flashing lamps on the walls that go with the fire bell: how everybody (also somebody who cannot hear it)
    /// sees that the alarm has been raised. One slow flash a second, well under the 3 Hz that can trigger a seizure.
    /// Battery backed: they keep flashing when the breaker is off.
    /// </summary>
    public class AlarmBeacons : MonoBehaviour
    {
        public const float FlashesPerSecond = 1f;

        [SerializeField] private Renderer[] domes = new Renderer[0];
        [SerializeField] private Light[] lights = new Light[0];
        [SerializeField] private Material lit;
        [SerializeField] private Material dark;

        private float _since;
        private bool _wasOn;

        public bool Flashing { get; private set; }

        public void Configure(Renderer[] domeSet, Light[] lightSet, Material litMaterial, Material darkMaterial)
        {
            domes = domeSet; lights = lightSet; lit = litMaterial; dark = darkMaterial;
        }

        private void OnEnable() => EventBus<AlarmActivatedEvent>.Subscribe(OnAlarm);
        private void OnDisable() => EventBus<AlarmActivatedEvent>.Unsubscribe(OnAlarm);

        private void Start() => Show(false);

        private void OnAlarm(AlarmActivatedEvent _)
        {
            Flashing = true;
            _since = 0f;
        }

        private void Update()
        {
            if (!Flashing) return;
            _since += Time.deltaTime;
            bool on = Mathf.Repeat(_since * FlashesPerSecond, 1f) < 0.45f;
            if (on != _wasOn) Show(on);
        }

        private void Show(bool on)
        {
            _wasOn = on;
            foreach (var d in domes) if (d != null) d.sharedMaterial = on ? lit : dark;
            foreach (var l in lights) if (l != null) l.enabled = on;
        }
    }
}
