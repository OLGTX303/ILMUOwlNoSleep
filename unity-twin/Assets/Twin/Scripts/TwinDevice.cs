using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin
{
    // One scene object = one canonical device from Member A's registry.
    public abstract class TwinDevice : MonoBehaviour
    {
        [Tooltip("Must match the device_id in Member A's registry.")]
        public string deviceId;

        // Actions this device accepts; also drives the click panel buttons.
        public virtual string[] Actions => Array.Empty<string>();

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
    }
}
