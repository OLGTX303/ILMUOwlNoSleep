using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Moves the items lying on this belt along its local +Z (the belt box spans local -0.5..0.5). At the end an item
    // hands over to `next` (a return/transfer belt) or, with no next, stops; items queue behind each other (accumulation).
    // Belts share one items array, so a loop of belts circulates parcels for ever.
    public class Conveyor : TwinDevice
    {
        public Transform[] items;
        public Conveyor next;
        public float speed = 0.5f; // m/s
        public float gap = 0.3f;   // min centre distance between queued items
        public bool running = true;
        public string summary = "Sorting-line conveyor belt carrying items to the robot arm.";
        public static readonly System.Collections.Generic.HashSet<Transform> Held = new System.Collections.Generic.HashSet<Transform>(); // claimed by the robot arm
        // Which belt carries an item, so overlapping belt ends (transfers) never both push it. Unowned items are adopted by the belt under them.
        public static readonly System.Collections.Generic.Dictionary<Transform, Conveyor> Owner = new System.Collections.Generic.Dictionary<Transform, Conveyor>();

        public override string[] Actions => new[] { "start", "stop", "set_speed" };
        public override string Summary => summary;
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
                if (it == null || Held.Contains(it)) continue;
                if (!Owner.TryGetValue(it, out var owner) || owner == null) { if (!OnBelt(it.position)) continue; Owner[it] = this; }
                else if (owner != this) continue;
                var local = transform.InverseTransformPoint(it.position);
                local.z += speed * Time.deltaTime / transform.lossyScale.z;
                var to = transform.TransformPoint(local);
                Quaternion rot = it.rotation;
                if (next == null && local.z > 0.5f - 0.12f / transform.lossyScale.z) continue; // end stop: parcel waits for the arm
                if (local.z > 0.5f)
                {
                    if (next == null) continue;
                    var n = next.transform.InverseTransformPoint(to);
                    n.x = 0; n.z = Mathf.Clamp(n.z, -0.5f, 0.5f); // onto the next belt's centreline
                    to = next.transform.TransformPoint(n);
                    rot = next.transform.rotation;
                }
                to.y = it.position.y;
                if (Blocked(it, to)) continue;
                it.SetPositionAndRotation(to, rot);
                if (local.z > 0.5f) Owner[it] = next;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Held.Clear(); Owner.Clear(); }

        bool OnBelt(Vector3 world)
        {
            var l = transform.InverseTransformPoint(world);
            float above = world.y - transform.position.y;
            return Mathf.Abs(l.x) <= 0.5f && l.z >= -0.5f && l.z <= 0.5f + 0.01f && above > 0 && above < 0.4f;
        }

        // ponytail: O(n^2) over all items; fine for a dozen parcels.
        bool Blocked(Transform it, Vector3 to)
        {
            var dir = to - it.position;
            foreach (var o in items)
                if (o != null && o != it && Vector3.Dot(o.position - it.position, dir) > 0 && Vector3.Distance(o.position, to) < gap) return true;
            return false;
        }

        public override void Readings(JObject r)
        {
            r["speed"] = Envelope.Reading(running ? speed : 0, "m/s");
            r["running"] = Envelope.Reading(running ? 1 : 0, "bool");
        }

        public override JObject State() => new JObject { ["running"] = running, ["speed"] = speed };
    }
}
