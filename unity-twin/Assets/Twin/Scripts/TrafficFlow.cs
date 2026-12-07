using System.Collections.Generic;
using Twin.Devices;
using UnityEngine;

namespace Twin
{
    // Simulated traffic flow for the intersection twin: every parked-looking vehicle on a road drives its lane,
    // stops at the stop line while its phase is not green, keeps a gap to the vehicle ahead (the ego car included)
    // and wraps around at the map edge. Lane and heading come from position (z < 0 eastbound, z > 0 westbound,
    // x < 0 southbound, x > 0 northbound), so it works whatever way a vehicle model faces.
    public class TrafficFlow : MonoBehaviour
    {
        public TrafficIntersection signal;
        public float speed = 7f, accel = 3f, decel = 5f, stopLine = 7.6f, half = 30f, gap = 2.5f;
        static readonly HashSet<string> Kinds = new HashSet<string> { "Car", "Roadster", "Cybertruck", "Bus" };

        class V { public Transform t; public Vector3 dir; public float v, len; public bool ns; }
        readonly List<V> cars = new List<V>();
        Transform ego;

        public static int Waiting { get; private set; }
        public static int Passed { get; private set; }

        void Start()
        {
            ego = FindFirstObjectByType<EgoDrive>()?.transform;
            foreach (Transform t in transform)
            {
                if (!Kinds.Contains(t.name)) continue;
                var p = t.position; Vector3 dir;
                if (Mathf.Abs(p.z) < 4.5f && Mathf.Abs(p.x) > 4.5f) dir = p.z < 0 ? Vector3.right : Vector3.left;
                else if (Mathf.Abs(p.x) < 4.5f) dir = p.x < 0 ? Vector3.back : Vector3.forward;
                else continue;
                var b = new Bounds(p, Vector3.zero);
                foreach (var r in t.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                float len = Mathf.Abs(Vector3.Dot(b.size, dir));
                cars.Add(new V { t = t, dir = dir, len = Mathf.Max(len, 3f), ns = dir.x == 0, v = speed * 0.5f });
            }
        }

        static float Lateral(Vector3 p, Vector3 dir) => dir.x != 0 ? p.z : p.x;

        void Update()
        {
            float dt = Time.deltaTime; int waiting = 0;
            foreach (var c in cars)
            {
                var p = c.t.position;
                float s = Vector3.Dot(p, c.dir), vmax = speed;
                // Stop line: front bumper stays behind it unless the phase is green (or the car is already across).
                string phase = signal == null ? "green" : c.ns ? signal.NorthSouth : signal.EastWest;
                float toLine = -stopLine - c.len / 2f - s;
                if (phase != "green" && toLine > -0.3f) vmax = Mathf.Min(vmax, Mathf.Sqrt(2f * decel * Mathf.Max(0f, toLine)));
                // Car following within the same lane.
                foreach (var o in cars)
                {
                    if (o == c || o.dir != c.dir || Mathf.Abs(Lateral(o.t.position, c.dir) - Lateral(p, c.dir)) > 1.5f) continue;
                    float d = Vector3.Dot(o.t.position, c.dir) - s - (o.len + c.len) / 2f;
                    if (d > -0.5f && d < 25f) vmax = Mathf.Min(vmax, Mathf.Sqrt(2f * decel * Mathf.Max(0f, d - gap)));
                }
                if (ego != null && Vector3.Dot(ego.forward, c.dir) > 0.7f && Mathf.Abs(Lateral(ego.position, c.dir) - Lateral(p, c.dir)) < 1.5f)
                {
                    float d = Vector3.Dot(ego.position, c.dir) - s - (5.2f + c.len) / 2f;
                    if (d > -0.5f && d < 25f) vmax = Mathf.Min(vmax, Mathf.Sqrt(2f * decel * Mathf.Max(0f, d - gap)));
                }
                c.v = Mathf.MoveTowards(c.v, vmax, (vmax < c.v ? decel * 2f : accel) * dt);
                if (c.v < 0.3f && s < 0) waiting++;
                var np = p + c.dir * c.v * dt;
                if (s < -stopLine && Vector3.Dot(np, c.dir) >= -stopLine) Passed++;
                if (Vector3.Dot(np, c.dir) > half) np -= c.dir * 2f * half; // leave the map, re-enter at the far edge
                c.t.position = np;
            }
            Waiting = waiting;
        }
    }
}
