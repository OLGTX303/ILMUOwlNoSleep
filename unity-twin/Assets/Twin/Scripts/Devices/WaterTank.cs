using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Tank with an inlet pump: pumping raises the water level, the outlet drains it slowly.
    // `water` is a box scaled on Y with the level; the pump stops itself at the high mark (overflow protection).
    public class WaterTank : TwinDevice
    {
        public Transform water;
        public float height = 1.6f;          // m, inner height of the tank
        public float pumpRate = 0.08f;       // m/s while pumping
        public float drainRate = 0.01f;      // m/s always
        public float level = 0.5f;           // m
        public bool pump;
        [Tooltip("Local Y scale of `water` per metre of level: 0.5 for a Unity cylinder (2 units tall), 1 for a cube.")]
        public float scalePerMetre = 0.5f;

        public override string[] Actions => new[] { "pump_on", "pump_off" };
        public override string Summary => "Water tank with an inlet pump; the level rises while the pump runs and drains slowly otherwise.";
        public override (string what, JObject parameters) Describe(string action) =>
            (action == "pump_on" ? "start the inlet pump (level rises)" : "stop the inlet pump", null);

        public override IEnumerator Run(string action, JObject p) { pump = action == "pump_on"; yield break; }

        protected override void Physical(JObject r)
        {
            if (r["level"] is JObject o) level = (float?)o["value"] ?? level; else level = (float?)r["level"] ?? level;
        }

        void Update()
        {
            if (!Synced) level = Mathf.Clamp(level + ((pump ? pumpRate : 0f) - drainRate) * Time.deltaTime, 0.05f, height);
            if (pump && level >= height * 0.95f) { pump = false; StateChanged(); }
            if (water != null)
            {
                var s = water.localScale; s.y = level * scalePerMetre; water.localScale = s;
                var pos = water.localPosition; pos.y = level / 2f; water.localPosition = pos;
            }
        }

        public override void Readings(JObject r)
        {
            r["level"] = Envelope.Reading(level, "m");
            r["level_percent"] = Envelope.Reading(level / height * 100f, "%");
            r["pump"] = Envelope.Reading(pump ? 1 : 0, "bool");
        }
        public override JObject State() => new JObject { ["pump"] = pump ? "on" : "off", ["level_m"] = System.Math.Round(level, 2) };
    }
}
