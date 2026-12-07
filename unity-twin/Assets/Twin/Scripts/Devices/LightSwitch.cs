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
        [Range(0, 100)] public float brightness = 100f;
        float fullIntensity = -1f;

        public override string[] Actions => new[] { "on", "off", "toggle", "set_brightness" };
        public override string Summary => "Ceiling light with a smart switch.";
        public override (string what, JObject parameters) Describe(string action) => action == "set_brightness"
            ? ("dim the light (0 = off, 100 = full)", Param("brightness", "number", "brightness in percent", 0, 100))
            : ($"turn the light {(action == "toggle" ? "to the opposite state" : action)}", null);

        public override string Reject(string action, JObject p)
        {
            if (action != "set_brightness") return base.Reject(action, p);
            var v = p["brightness"];
            return v == null || v.Type is not (JTokenType.Integer or JTokenType.Float) || (float)v < 0 || (float)v > 100
                ? "set_brightness needs parameters.brightness 0-100" : null;
        }

        void Start() { Apply(); }

        public void SetOn(bool value) { on = value; Apply(); }

        public override IEnumerator Run(string action, JObject p)
        {
            if (action == "set_brightness") { brightness = (float)p["brightness"]; on = brightness > 0; }
            else on = action == "toggle" ? !on : action == "on";
            Apply();
            yield break;
        }

        void Apply()
        {
            if (lamp != null)
            {
                if (fullIntensity < 0) fullIntensity = lamp.intensity;
                lamp.enabled = on; lamp.intensity = fullIntensity * brightness / 100f;
            }
            if (bulb == null) return;
            var m = bulb.material;
            m.color = on ? new Color(1f, .9f, .7f) : Color.gray;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", on ? new Color(1f, .78f, .5f) * 6f * Mathf.Max(0.1f, brightness / 100f) : Color.black); // blooms like a real bulb
        }

        public override void Readings(JObject r)
        {
            r["power"] = Envelope.Reading(on ? 1 : 0, "bool");
            r["brightness"] = Envelope.Reading(on ? brightness : 0, "%");
        }
        public override JObject State() => new JObject { ["power"] = on ? "on" : "off", ["brightness"] = Mathf.Round(brightness) };
    }
}
