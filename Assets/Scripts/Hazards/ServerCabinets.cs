using UnityEngine;
using EscapeFire.Core;
using EscapeFire.Scenario;

namespace EscapeFire.Hazards
{
    /// <summary>
    /// The server cabinets, there from the first second (the fire object is switched off until the fire breaks out, so
    /// it cannot be the cabinet). Lamps blink while there is power, the middle one spits sparks and smokes before the
    /// fire, and is charred by it.
    /// </summary>
    public class ServerCabinets : MonoBehaviour
    {
        [SerializeField] private Renderer burning;
        [SerializeField] private Renderer[] ledsA = new Renderer[0], ledsB = new Renderer[0];
        [SerializeField] private Vector3 sparkPoint;

        private ParticleSystem _sparks, _wisp;
        private Light _flash;
        private float _nextSpark, _flashUntil, _char;
        private bool _power = true;
        private MaterialPropertyBlock _block;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public bool LampsOn => _power;

        public void Configure(Renderer burningCabinet, Renderer[] a, Renderer[] b, Vector3 sparksAt)
        {
            burning = burningCabinet; ledsA = a; ledsB = b; sparkPoint = sparksAt;
        }

        private void OnEnable() => EventBus<PowerStateChangedEvent>.Subscribe(OnPower);
        private void OnDisable() => EventBus<PowerStateChangedEvent>.Unsubscribe(OnPower);
        private void OnPower(PowerStateChangedEvent e) => _power = e.IsPowerOn;

        private void Update()
        {
            Blink(ledsA, Mathf.Repeat(Time.time * 1.7f, 1f) < 0.7f);
            Blink(ledsB, Mathf.Repeat(Time.time * 0.9f + 0.4f, 1f) < 0.6f);
            if (_flash != null) _flash.enabled = Time.time < _flashUntil;
            var c = LabProgressiveScenarioController.Instance;
            if (c == null) return;
            bool warning = c.CurrentPhase == ScenarioPhase.Phase1_PowerFlickerWarning;
            if (warning)
            {
                if (_sparks == null) Build();
                SmokePuffs.SetRate(_wisp, 5f);
                if (_power && Time.time >= _nextSpark)
                {
                    _nextSpark = Time.time + Random.Range(0.5f, 1.3f);
                    _flashUntil = Time.time + 0.09f;
                    _sparks.Emit(Random.Range(14, 28));
                }
            }
            else if (_wisp != null) SmokePuffs.SetRate(_wisp, 0f);
            var fire = c.ServerFire;
            if (burning != null && fire != null && fire.isActiveAndEnabled && !fire.IsExtinguished && _char < 1f)
            {
                _char = Mathf.Min(1f, _char + Time.deltaTime / 25f);
                if (_block == null) _block = new MaterialPropertyBlock();
                _block.SetColor(BaseColor, Color.Lerp(Color.white, new Color(0.13f, 0.12f, 0.11f), _char));
                burning.SetPropertyBlock(_block);
            }
        }

        private void Blink(Renderer[] set, bool on)
        {
            foreach (var r in set) if (r != null && r.enabled != (on && _power)) r.enabled = on && _power;
        }

        private void Build()
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(sparkPoint, Quaternion.LookRotation(Vector3.back));
            _sparks = go.AddComponent<ParticleSystem>();
            _sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _sparks.main;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.45f), new Color(0.75f, 0.9f, 1f));
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            var em = _sparks.emission;
            em.rateOverTime = 0f;
            var shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f;
            shape.radius = 0.05f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 1.5f;
            r.sharedMaterial = RuntimeVisuals.ParticleMaterial(Color.white, true);
            _flash = go.AddComponent<Light>();
            _flash.type = LightType.Point;
            _flash.color = new Color(0.75f, 0.88f, 1f);
            _flash.intensity = 4f;
            _flash.range = 4f;
            _flash.shadows = LightShadows.None;
            _flash.enabled = false;
            _wisp = SmokePuffs.Make(transform, "SmoulderSmoke", sparkPoint + Vector3.up * 0.9f, Quaternion.Euler(-90f, 0f, 0f), ParticleSystemShapeType.Cone, Vector3.one,
                new ParticleSystem.MinMaxCurve(0.25f, 0.5f), new ParticleSystem.MinMaxCurve(2.5f, 4f), new ParticleSystem.MinMaxCurve(0.4f, 0.7f),
                new Color(0.35f, 0.35f, 0.36f, 0.4f), 4.4f);
            var ws = _wisp.shape;
            ws.angle = 12f;
            ws.radius = 0.2f;
        }
    }
}
