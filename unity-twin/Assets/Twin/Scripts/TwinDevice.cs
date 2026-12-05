using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin
{
    // One scene object = one canonical device from Member A's registry.
    // The "AI index" fields are published in the scene index so agents can find devices by plain language.
    public abstract class TwinDevice : MonoBehaviour
    {
        [Tooltip("Must match the device_id in Member A's registry.")]
        public string deviceId;

        [Header("AI index")]
        [Tooltip("Human name, e.g. 'Entrance barrier'. Defaults to the GameObject name.")]
        public string displayName;
        [Tooltip("Room / zone, e.g. 'living room', 'north-east corner'. Defaults to the parent's name.")]
        public string location;
        [Tooltip("Other words people use: 'gate', 'boom barrier'.")]
        public string[] aliases = Array.Empty<string>();
        [TextArea] public string description;

        // Actions this device accepts; also drives the click panel buttons.
        public virtual string[] Actions => Array.Empty<string>();

        // One-line default description of what this kind of device is.
        public virtual string Summary => GetType().Name;

        // Describe one action for agents: what it does + JSON Schema of its parameters (null = none).
        public virtual (string what, JObject parameters) Describe(string action) => (action.Replace('_', ' '), null);

        // Return a reason to reject, or null to accept. C may reject a well-formed but impossible command.
        public virtual string Reject(string action, JObject p) =>
            Array.IndexOf(Actions, action) < 0 ? $"unsupported action '{action}'" : null;

        // Runs the command in the scene; the bridge sends "completed" when this finishes.
        public virtual IEnumerator Run(string action, JObject p) { yield break; }

        // Numeric readings for the telemetry topic: r["temperature"] = Envelope.Reading(23.6, "Cel").
        public virtual void Readings(JObject r) { }

        // Snapshot for the retained state topic.
        public virtual JObject State() => new JObject();

        protected void StateChanged()
        {
            if (TwinBridge.Instance != null) TwinBridge.Instance.PublishState(this);
        }

        // Single required numeric/string parameter, the only shape our devices need.
        protected static JObject Param(string name, string type, string what, double? min = null, double? max = null)
        {
            var prop = new JObject { ["type"] = type, ["description"] = what };
            if (min.HasValue) prop["minimum"] = min.Value;
            if (max.HasValue) prop["maximum"] = max.Value;
            return new JObject
            {
                ["type"] = "object",
                ["properties"] = new JObject { [name] = prop },
                ["required"] = new JArray(name),
            };
        }

        // Entry for the scene index topic (platform/v1/{scenario}/twin/index).
        public JObject Index()
        {
            var actions = new JArray();
            foreach (var a in Actions)
            {
                var (what, parameters) = Describe(a);
                actions.Add(new JObject { ["name"] = a, ["description"] = what, ["parameters"] = parameters ?? new JObject { ["type"] = "object", ["properties"] = new JObject() } });
            }
            var readings = new JObject();
            var r = new JObject();
            Readings(r);
            foreach (var p in r.Properties()) readings[p.Name] = p.Value["unit"];

            var pos = transform.position;
            return new JObject
            {
                ["device_id"] = deviceId,
                ["kind"] = GetType().Name,
                ["name"] = string.IsNullOrEmpty(displayName) ? name : displayName,
                ["location"] = string.IsNullOrEmpty(location) ? (transform.parent != null ? transform.parent.name : "") : location,
                ["aliases"] = new JArray(aliases ?? Array.Empty<string>()),
                ["description"] = string.IsNullOrEmpty(description) ? Summary : description,
                ["position"] = new JObject { ["x"] = Math.Round(pos.x, 2), ["y"] = Math.Round(pos.y, 2), ["z"] = Math.Round(pos.z, 2) },
                ["actions"] = actions,
                ["readings"] = readings,
                ["state"] = State(),
            };
        }
    }
}
