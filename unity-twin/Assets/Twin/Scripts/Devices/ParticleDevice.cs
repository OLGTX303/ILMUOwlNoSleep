using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // On/off device with a particle effect: AC airflow, humidifier mist.
    public class ParticleDevice : TwinDevice
    {
        public ParticleSystem effect;
        public bool on;

        public override string[] Actions => new[] { "on", "off" };
        public override string Summary => "Powered appliance with a visible effect (air conditioner airflow or humidifier mist).";
        public override (string what, JObject parameters) Describe(string action) =>
            (action == "on" ? "switch the appliance on" : "switch the appliance off", null);

        void Start() { Apply(); }

        public override IEnumerator Run(string action, JObject p) { on = action == "on"; Apply(); yield break; }

        void Apply()
        {
            if (effect == null) return;
            if (on) effect.Play(); else effect.Stop();
        }

        // ponytail: the effect on the room is in EnvSensor (AC cools and dries, humidifier humidifies, by device_id prefix).
        public override void Readings(JObject r) => r["power"] = Envelope.Reading(on ? 1 : 0, "bool");
        public override JObject State() => new JObject { ["power"] = on ? "on" : "off" };
    }
}
