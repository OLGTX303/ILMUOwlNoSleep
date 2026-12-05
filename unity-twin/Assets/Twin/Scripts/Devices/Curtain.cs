using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Curtain: scales a panel along local X. position 0 = closed, 100 = fully open.
    public class Curtain : TwinDevice
    {
        public Transform panel;
        public float percentPerSecond = 25f;
        [Range(0, 100)] public float position;
        float target;

        public override string[] Actions => new[] { "open", "close", "set_position" };
        public override string Summary => "Motorised window curtain; position 0 = closed, 100 = fully open.";
        public override (string what, JObject parameters) Describe(string action) => action == "set_position"
            ? ("move the curtain to a given opening", Param("position", "number", "percent open, 0 closed to 100 fully open", 0, 100))
            : ($"{action} the curtain fully", null);

        public override string Reject(string action, JObject p)
        {
            if (action != "set_position") return base.Reject(action, p);
            var v = p["position"];
            return v == null || v.Type is not (JTokenType.Integer or JTokenType.Float) || (float)v < 0 || (float)v > 100
                ? "set_position needs parameters.position 0-100" : null;
        }

        void Start() { target = position; }

        public override IEnumerator Run(string action, JObject p)
        {
            target = action == "open" ? 100 : action == "close" ? 0 : (float)p["position"];
            StateChanged();
            while (!Mathf.Approximately(position, target)) yield return null;
        }

        void Update()
        {
            position = Mathf.MoveTowards(position, target, percentPerSecond * Time.deltaTime);
            if (panel != null) panel.localScale = new Vector3(Mathf.Lerp(1f, 0.1f, position / 100f), panel.localScale.y, panel.localScale.z);
        }

        public override void Readings(JObject r) => r["position"] = Envelope.Reading(position, "%");
        public override JObject State() => new JObject { ["position"] = Mathf.Round(position), ["moving"] = !Mathf.Approximately(position, target) };
    }
}
