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

        [Header("Network (simulated radio link to the scenario gateway)")]
        [Tooltip("Empty = default for this kind of device (see DefaultProtocol).")]
        public string protocol = "";

        // ponytail: one fixed protocol per device kind; set `protocol` on a device to override.
        static readonly System.Collections.Generic.Dictionary<string, string> DefaultProtocol = new System.Collections.Generic.Dictionary<string, string>
        {
            ["EnvSensor"] = "ZigBee", ["LightSwitch"] = "ZigBee", ["Curtain"] = "ZigBee", ["Alarm"] = "Z-Wave",
            ["ParticleDevice"] = "BLE", ["GeomagneticSensor"] = "LoRa", ["WaterTank"] = "LoRa", ["Barrier"] = "NB-IoT",
            ["TrafficIntersection"] = "NB-IoT", ["ParkingDisplay"] = "Wi-Fi", ["TwinCamera"] = "Wi-Fi", ["Conveyor"] = "Wi-Fi",
            ["Agv"] = "Wi-Fi", ["SoArm101"] = "BLE",
        };
        public string Protocol => !string.IsNullOrEmpty(protocol) ? protocol : DefaultProtocol.TryGetValue(GetType().Name, out var p) ? p : "Wi-Fi";

        // Stable EUI-64 from the device_id (FNV-1a), so the address survives rebuilds.
        public string IeeeAddress
        {
            get
            {
                ulong h = 14695981039346656037UL;
                foreach (var ch in deviceId ?? "") { h ^= ch; h *= 1099511628211UL; }
                var b = BitConverter.GetBytes(h);
                return $"00:12:4B:{b[0]:X2}:{b[1]:X2}:{b[2]:X2}:{b[3]:X2}:{b[4]:X2}";
            }
        }

        // Signal strength falls off with distance from the gateway (scene origin): -40 dBm next to it, floor -95.
        public int Rssi => Mathf.Clamp(-40 - Mathf.RoundToInt(transform.position.magnitude * 1.5f), -95, -40);

        // Twin mode: readings from the physical counterpart (devices/{id}/physical). While they keep arriving
        // (within 10 s) the device mirrors them and reports data_source "physical"; otherwise it simulates.
        float physicalUntil = -1f;
        public bool Synced => Time.time < physicalUntil;
        public void ReceivePhysical(JObject readings) { physicalUntil = Time.time + 10f; Physical(readings); }
        protected virtual void Physical(JObject readings) { }
        public virtual string DataSource => Synced ? "physical" : "scene";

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
                ["network"] = new JObject { ["protocol"] = Protocol, ["ieee_address"] = IeeeAddress, ["parent"] = "gateway-" + (TwinBridge.Instance != null ? TwinBridge.Instance.scenarioId : "twin"), ["rssi_dbm"] = Rssi },
                ["state"] = State(),
            };
        }
    }
}
