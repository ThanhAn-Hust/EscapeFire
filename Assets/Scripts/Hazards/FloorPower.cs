using System;
using System.Collections;
using UnityEngine;
using EscapeFire.Core;
using EscapeFire.Scenario;

namespace EscapeFire.Hazards
{
    /// <summary>
    /// What hangs on the breaker of this floor. Lever down: ceiling lights, computer and TV screens, the pilot lamps on
    /// the panel and the server cabinets go dark, and the battery emergency lights come on. EXIT signs, the fire alarm
    /// and the stairwell lights have batteries of their own and are not touched. While the server is sparking, before
    /// the fire, the lights dip now and then.
    /// </summary>
    public class FloorPower : MonoBehaviour
    {
        [Serializable]
        public struct Screen
        {
            public Renderer Renderer;
            public int Slot;
        }

        [SerializeField] private Light[] lights = new Light[0];
        [SerializeField] private LampFixture[] lamps = new LampFixture[0];
        [SerializeField] private Screen[] screens = new Screen[0];
        [SerializeField] private Renderer[] pilots = new Renderer[0];
        [SerializeField] private GameObject[] emergency = new GameObject[0];
        [SerializeField] private Material screenOff, pilotOn, pilotOff;
        [SerializeField] private Bounds floor;

        private Transform _head;
        private float _nextDip;
        private bool _dipping;

        public bool IsOn { get; private set; } = true;
        public Light[] Lights => lights;
        public LampFixture[] Lamps => lamps;
        public GameObject[] Emergency => emergency;
        public Screen[] Screens => screens;
        public Material ScreenOff => screenOff;

        public void Configure(Light[] lightSet, LampFixture[] lampSet, Screen[] screenSet, Renderer[] pilotSet, GameObject[] emergencySet,
            Material dead, Material on, Material off, Bounds space)
        {
            lights = lightSet; lamps = lampSet; screens = screenSet; pilots = pilotSet; emergency = emergencySet;
            screenOff = dead; pilotOn = on; pilotOff = off; floor = space;
        }

        private void OnEnable() => EventBus<PowerStateChangedEvent>.Subscribe(OnPower);
        private void OnDisable() => EventBus<PowerStateChangedEvent>.Unsubscribe(OnPower);

        private void Start()
        {
            foreach (var e in emergency) if (e != null) e.SetActive(false);
        }

        private void OnPower(PowerStateChangedEvent e)
        {
            if (e.IsPowerOn == IsOn) return;
            IsOn = e.IsPowerOn;
            StopAllCoroutines();
            _dipping = false;
            Lit(IsOn);
            if (!IsOn)
                foreach (var s in screens)
                {
                    if (s.Renderer == null) continue;
                    var m = s.Renderer.sharedMaterials;
                    if (s.Slot < m.Length) { m[s.Slot] = screenOff; s.Renderer.sharedMaterials = m; }
                }
            foreach (var p in pilots) if (p != null) p.sharedMaterial = IsOn ? pilotOn : pilotOff;
            if (IsOn) foreach (var g in emergency) { if (g != null) g.SetActive(false); }
            else StartCoroutine(BatteryLights());
        }

        /// <summary>The batteries cut in a moment after the mains is gone.</summary>
        private IEnumerator BatteryLights()
        {
            yield return new WaitForSeconds(0.5f);
            foreach (var g in emergency) if (g != null) g.SetActive(true);
        }

        private void Lit(bool on)
        {
            foreach (var l in lights) if (l != null) l.enabled = on;
            foreach (var l in lamps) if (l != null) l.SetOn(on);
        }

        private void Update()
        {
            if (_head == null && Camera.main != null) _head = Camera.main.transform;
            if (!IsOn)
            {
                // daylight still comes in at the windows: dim, not black
                if (_head != null && floor.Contains(_head.position)) SmokeFog.RequestDarkness(0.45f, 0.42f, 0.45f);
                return;
            }
            var c = LabProgressiveScenarioController.Instance;
            if (c == null || c.CurrentPhase != ScenarioPhase.Phase1_PowerFlickerWarning || _dipping || Time.time < _nextDip) return;
            StartCoroutine(Dip());
        }

        private IEnumerator Dip()
        {
            _dipping = true;
            Lit(false);
            yield return new WaitForSeconds(0.12f);
            Lit(true);
            _dipping = false;
            _nextDip = Time.time + UnityEngine.Random.Range(1.2f, 2.6f);
        }
    }
}
