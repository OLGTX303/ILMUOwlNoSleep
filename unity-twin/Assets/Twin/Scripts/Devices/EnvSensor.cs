using System.Collections;
using System.Globalization;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Environmental sensor used by every scenario. Data sources (set_source):
    //   scene    - physics of the room: a running air conditioner pulls temperature toward 18 C and dries the air,
    //              a humidifier pushes humidity up, lights and daylight set the light level, all gradually.
    //   random   - bounded random walk.
    //   file     - plays back Resources/EnvPlayback.csv (temperature,humidity,illuminance), one row per second, looping.
    //   physical - automatic while a physical sensor publishes on devices/{id}/physical (twin mode).
    public class EnvSensor : TwinDevice
    {
        public override string Summary => "Environmental sensor reporting air temperature, relative humidity and light level.";
        public float temperature = 24f, humidity = 50f, illuminance = 300f;
        public float drift = 0.15f;
        [Tooltip("Room radius: appliances and lights within this distance affect the reading.")]
        public float roomRadius = 6f;
        public string source = "scene";

        static readonly string[] Sources = { "scene", "random", "file" };
        string[] rows;
        float fileClock;

        public override string[] Actions => new[] { "set_source" };
        public override (string what, JObject parameters) Describe(string action)
        {
            var p = Param("source", "string", "scene = respond to appliances and lights, random = random walk, file = play back recorded CSV");
            p["properties"]["source"]["enum"] = new JArray(Sources);
            return ("choose where the simulated readings come from", p);
        }
        public override string Reject(string action, JObject p) =>
            action == "set_source" && System.Array.IndexOf(Sources, (string)p["source"]) < 0 ? "source must be scene, random or file" : base.Reject(action, p);
        public override IEnumerator Run(string action, JObject p) { source = (string)p["source"]; yield break; }

        public override string DataSource => Synced ? "physical" : source;

        protected override void Physical(JObject r)
        {
            float V(string k, float old) => r[k] is JObject o ? (float?)o["value"] ?? old : (float?)r[k] ?? old;
            temperature = V("temperature", temperature); humidity = V("humidity", humidity); illuminance = V("illuminance", illuminance);
        }

        void Update()
        {
            if (Synced) return;
            float dt = Time.deltaTime;
            if (source == "random")
            {
                float k = drift * dt;
                temperature = Mathf.Clamp(temperature + Random.Range(-1f, 1f) * k, 15f, 35f);
                humidity = Mathf.Clamp(humidity + Random.Range(-1f, 1f) * k * 4f, 20f, 90f);
                illuminance = Mathf.Clamp(illuminance + Random.Range(-1f, 1f) * k * 50f, 0f, 2000f);
            }
            else if (source == "file") PlayFile(dt);
            else Scene(dt);
        }

        // ponytail: first-order lag toward a target set by what is running nearby; tune the rates per room if needed.
        void Scene(float dt)
        {
            float tTarget = 27f, hTarget = 55f, tRate = 0.02f, hRate = 0.02f;
            foreach (var a in FindObjectsByType<ParticleDevice>(FindObjectsSortMode.None))
            {
                if (!a.on || Vector3.Distance(a.transform.position, transform.position) > roomRadius) continue;
                if (a.deviceId.StartsWith("ac")) { tTarget = 18f; hTarget -= 10f; tRate = 0.06f; }
                else { hTarget = 75f; hRate = 0.05f; }
            }
            float lux = DayCycle.Daylight * 400f;
            foreach (var l in FindObjectsByType<LightSwitch>(FindObjectsSortMode.None))
                if (l.on && Vector3.Distance(l.transform.position, transform.position) < roomRadius) lux += 250f * l.brightness / 100f;
            temperature += (tTarget - temperature) * tRate * dt + Random.Range(-1f, 1f) * 0.02f * dt;
            humidity += (hTarget - humidity) * hRate * dt + Random.Range(-1f, 1f) * 0.05f * dt;
            illuminance += (lux - illuminance) * Mathf.Min(1f, 2f * dt);
        }

        void PlayFile(float dt)
        {
            rows ??= (Resources.Load<TextAsset>("EnvPlayback")?.text ?? "").Split('\n');
            if (rows.Length < 3) return; // header + at least one row
            fileClock += dt;
            var c = rows[1 + (int)fileClock % (rows.Length - 2)].Split(',');
            if (c.Length < 3) return;
            float.TryParse(c[0], NumberStyles.Float, CultureInfo.InvariantCulture, out temperature);
            float.TryParse(c[1], NumberStyles.Float, CultureInfo.InvariantCulture, out humidity);
            float.TryParse(c[2], NumberStyles.Float, CultureInfo.InvariantCulture, out illuminance);
        }

        public override void Readings(JObject r)
        {
            r["temperature"] = Envelope.Reading(temperature, "Cel");
            r["humidity"] = Envelope.Reading(humidity, "%");
            r["illuminance"] = Envelope.Reading(illuminance, "lx");
        }

        public override JObject State() => new JObject { ["source"] = DataSource };
    }
}
