using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Moves item transforms along the belt's local +Z and wraps them back to the start.
    public class Conveyor : TwinDevice
    {
        public Transform[] items;
        public float speed = 0.5f; // m/s
        public bool running = true;
        [System.NonSerialized] public readonly System.Collections.Generic.HashSet<Transform> held = new System.Collections.Generic.HashSet<Transform>(); // claimed by the robot arm

        public override string[] Actions => new[] { "start", "stop", "set_speed" };
        public override string Summary => "Sorting-line conveyor belt carrying items to the robot arm.";
        public override (string what, JObject parameters) Describe(string action) => action == "set_speed"
            ? ("change belt speed", Param("speed", "number", "belt speed in m/s", 0, 3))
            : ($"{action} the belt", null);

        public override string Reject(string action, JObject p)
        {
            if (action != "set_speed") return base.Reject(action, p);
            var v = p["speed"];
            return v == null || v.Type is not (JTokenType.Integer or JTokenType.Float) || (float)v < 0 || (float)v > 3
                ? "set_speed needs parameters.speed 0-3 (m/s)" : null;
        }

        public override IEnumerator Run(string action, JObject p)
        {
            if (action == "set_speed") speed = (float)p["speed"]; else running = action == "start";
            yield break;
        }

        void Update()
        {
            if (!running) return;
            foreach (var it in items)
            {
                if (it == null || held.Contains(it)) continue;
                var local = transform.InverseTransformPoint(it.position);
                local.z += speed * Time.deltaTime / transform.lossyScale.z;
                if (local.z > 0.5f) local.z -= 1f; // belt mesh spans local z -0.5..0.5
                it.position = transform.TransformPoint(local);
            }
        }

        public override void Readings(JObject r)
        {
            r["speed"] = Envelope.Reading(running ? speed : 0, "m/s");
            r["running"] = Envelope.Reading(running ? 1 : 0, "bool");
        }

        public override JObject State() => new JObject { ["running"] = running, ["speed"] = speed };
    }
}
