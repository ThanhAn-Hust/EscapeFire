using UnityEngine;

namespace EscapeFire.Scenario
{
    /// <summary>
    /// The fire engine and the ambulance the 114 call brings: they come in through the gate a while after the fire has
    /// started, along a few waypoints, beacons flashing, and stay parked for the assembly point.
    /// </summary>
    public class ArrivingVehicle : MonoBehaviour
    {
        [SerializeField] private Vector3[] path = new Vector3[0];
        [SerializeField] private Transform[] wheels = new Transform[0];
        [SerializeField] private Renderer[] beaconsA = new Renderer[0], beaconsB = new Renderer[0];
        [SerializeField] private float delay = 45f, speed = 6f;
        [SerializeField] private float wheelRadius = 0.45f;

        private float _t, _s, _v, _length;
        private Transform _head;

        public bool Parked => _s >= _length && _length > 0f;

        public void Configure(Vector3[] waypoints, float startDelay, Transform[] wheelSet, Renderer[] a, Renderer[] b, float radius)
        {
            path = waypoints; delay = startDelay; wheels = wheelSet; beaconsA = a; beaconsB = b; wheelRadius = radius;
        }

        private void Start()
        {
            for (int i = 1; i < path.Length; i++) _length += Vector3.Distance(path[i - 1], path[i]);
            if (path.Length > 1) Pose();
        }

        private void Update()
        {
            bool on = Mathf.Repeat(Time.time * 2.2f, 1f) < 0.5f;
            foreach (var r in beaconsA) r.enabled = on;
            foreach (var r in beaconsB) r.enabled = !on;
            if (path.Length < 2 || Parked) return;
            var c = LabProgressiveScenarioController.Instance;
            if (c == null || c.CurrentPhase < ScenarioPhase.Phase2_ServerExplosionFire) return;
            // nobody rang 114: the engine still comes in the end (somebody outside sees the smoke), but much later
            bool called = Call114Dialogue.Instance == null || Call114Dialogue.Instance.IsComplete;
            _t += Time.deltaTime * (called ? 1f : 0.35f);
            if (_head == null && Camera.main != null) _head = Camera.main.transform;
            // a learner who is quick on the stairs still finds them there
            bool late = _head != null && _head.position.y < -3f;
            if (_t < delay && !late) return;
            float left = _length - _s;
            _v = Mathf.MoveTowards(_v, Mathf.Min(speed, 0.4f + left * 0.7f), 3f * Time.deltaTime);
            // never into somebody standing on the drive
            if (_head != null && _head.position.y < -5f && InFront(_head.position)) _v = 0f;
            _s = Mathf.Min(_length, _s + _v * Time.deltaTime);
            Pose();
            foreach (var w in wheels) w.Rotate(Vector3.right, _v * Time.deltaTime / wheelRadius * Mathf.Rad2Deg, Space.Self);
        }

        private bool InFront(Vector3 p)
        {
            Vector3 l = transform.InverseTransformPoint(p);
            return Mathf.Abs(l.x) < 2f && l.z > 0f && l.z < 8f;
        }

        private void Pose()
        {
            transform.position = Point(_s);
            Vector3 d = Point(_s + 1.6f) - Point(_s - 1.6f);
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
        }

        private Vector3 Point(float s)
        {
            if (s <= 0f) return path[0] + (path[0] - path[1]).normalized * -s;
            for (int i = 1; i < path.Length; i++)
            {
                float l = Vector3.Distance(path[i - 1], path[i]);
                if (s <= l) return Vector3.Lerp(path[i - 1], path[i], s / l);
                s -= l;
            }
            int n = path.Length - 1;
            return path[n] + (path[n] - path[n - 1]).normalized * s;
        }
    }
}
