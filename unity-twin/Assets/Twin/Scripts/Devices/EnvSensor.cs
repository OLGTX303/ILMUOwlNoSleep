using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Environmental sensor used by every scenario: random-walk temperature / humidity / light.
    public class EnvSensor : TwinDevice
    {
        public override string Summary => "Environmental sensor reporting air temperature, relative humidity and light level.";
        public float temperature = 24f, humidity = 50f, illuminance = 300f;
        public float drift = 0.15f;

        void Update()
        {
            float k = drift * Time.deltaTime;
            temperature = Mathf.Clamp(temperature + Random.Range(-1f, 1f) * k, 15f, 35f);
            humidity = Mathf.Clamp(humidity + Random.Range(-1f, 1f) * k * 4f, 20f, 90f);
            illuminance = Mathf.Clamp(illuminance + Random.Range(-1f, 1f) * k * 50f, 0f, 2000f);
        }

        public override void Readings(JObject r)
        {
            r["temperature"] = Envelope.Reading(temperature, "Cel");
            r["humidity"] = Envelope.Reading(humidity, "%");
            r["illuminance"] = Envelope.Reading(illuminance, "lx");
        }
    }
}
