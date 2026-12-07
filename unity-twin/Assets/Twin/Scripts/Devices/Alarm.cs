using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Alarm beacon + siren. Raised by a command ("trigger"/"test") or automatically by the scene:
    // an over-temperature reading on `watch` (fire / overheat), or the robot arm's emergency stop in the same scene.
    // Visual: the beacon flashes and its light pulses; "clear" silences it until the cause comes back.
    public class Alarm : TwinDevice
    {
        public Renderer beacon;
        public Light flash;
        public EnvSensor watch;
        public float temperatureLimit = 40f;
        public string cause = "";
        bool manual, active, acknowledged;

        public override string[] Actions => new[] { "trigger", "clear", "test" };
        public override string Summary => "Alarm beacon with siren; raised on fire/overheat, emergency stop or by command.";
        public override (string what, JObject parameters) Describe(string action) => (action switch
        {
            "trigger" => "raise the alarm now",
            "clear" => "silence and reset the alarm",
            _ => "flash the alarm for 3 seconds to check it works",
        }, null);

        public override IEnumerator Run(string action, JObject p)
        {
            if (action == "clear") { manual = false; acknowledged = true; }
            else if (action == "trigger") manual = true;
            else { manual = true; yield return new WaitForSeconds(3f); manual = false; }
        }

        string AutoCause()
        {
            if (watch != null && watch.temperature > temperatureLimit) return $"temperature {watch.temperature:F1} C over {temperatureLimit} C";
            var arm = FindObjectsByType<SoArm101>(FindObjectsSortMode.None).FirstOrDefault(a => a.EmergencyStopped);
            return arm != null ? $"emergency stop on {arm.deviceId}" : "";
        }

        void Update()
        {
            var auto = AutoCause();
            if (auto == "") acknowledged = false; // cause gone: the next one raises the alarm again
            var now = manual || (auto != "" && !acknowledged);
            var why = manual ? "manual" : auto;
            if (now != active || why != cause) { active = now; cause = now ? why : ""; StateChanged(); }
            float k = active ? (Mathf.Sin(Time.time * 12f) > 0 ? 1f : 0.1f) : 0f;
            if (flash != null) { flash.enabled = active; flash.intensity = 6f * k; }
            if (beacon != null)
            {
                var m = beacon.material;
                m.EnableKeyword("_EMISSION");
                m.color = active ? Color.red : new Color(.45f, .1f, .1f);
                m.SetColor("_EmissionColor", Color.red * 5f * k);
            }
        }

        public override void Readings(JObject r) => r["alarm"] = Envelope.Reading(active ? 1 : 0, "bool");
        public override JObject State() => new JObject { ["active"] = active, ["cause"] = cause };
    }
}
