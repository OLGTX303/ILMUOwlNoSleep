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

        void Start() { Apply(); }

        public override IEnumerator Run(string action, JObject p) { on = action == "on"; Apply(); yield break; }

        void Apply()
        {
            if (effect == null) return;
            if (on) effect.Play(); else effect.Stop();
        }

        public override void Readings(JObject r) => r["power"] = Envelope.Reading(on ? 1 : 0, "bool");
        public override JObject State() => new JObject { ["power"] = on ? "on" : "off" };
    }
}
