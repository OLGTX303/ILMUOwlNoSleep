using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    public class LightSwitch : TwinDevice
    {
        public Light lamp;
        public Renderer bulb;
        public bool on;

        public override string[] Actions => new[] { "on", "off", "toggle" };
        public override string Summary => "Ceiling light with a smart switch.";
        public override (string what, JObject parameters) Describe(string action) =>
            ($"turn the light {(action == "toggle" ? "to the opposite state" : action)}", null);

        void Start() { Apply(); }

        public void SetOn(bool value) { on = value; Apply(); }

        public override IEnumerator Run(string action, JObject p)
        {
            on = action == "toggle" ? !on : action == "on";
            Apply();
            yield break;
        }

        void Apply()
        {
            if (lamp != null) lamp.enabled = on;
            if (bulb == null) return;
            var m = bulb.material;
            m.color = on ? new Color(1f, .9f, .7f) : Color.gray;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", on ? new Color(1f, .78f, .5f) * 6f : Color.black); // blooms like a real bulb
        }

        public override void Readings(JObject r) => r["power"] = Envelope.Reading(on ? 1 : 0, "bool");
        public override JObject State() => new JObject { ["power"] = on ? "on" : "off" };
    }
}
