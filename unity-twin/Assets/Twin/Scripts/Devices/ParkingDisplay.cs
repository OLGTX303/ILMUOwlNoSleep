using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Entry LED display: shows free spaces automatically, or custom text via "show_text".
    public class ParkingDisplay : TwinDevice
    {
        public TextMesh text;
        string custom, flash;
        float flashUntil;

        // Temporary message (ETC welcome); the display returns to what it showed before.
        public void Flash(string message, float seconds) { flash = message; flashUntil = Time.time + seconds; Update(); StateChanged(); }

        public override string[] Actions => new[] { "show_text", "auto" };
        public override string Summary => "LED display at the car-park entrance showing free spaces or a custom message.";
        public override (string what, JObject parameters) Describe(string action) => action == "show_text"
            ? ("show a custom message on the display", Param("text", "string", "message to display, short"))
            : ("go back to showing the free-space count", null);

        public override string Reject(string action, JObject p) =>
            action == "show_text" && string.IsNullOrEmpty((string)p["text"]) ? "show_text needs parameters.text" : base.Reject(action, p);

        public override IEnumerator Run(string action, JObject p)
        {
            custom = action == "show_text" ? (string)p["text"] : null;
            yield break;
        }

        int Free => FindObjectsByType<GeomagneticSensor>(FindObjectsSortMode.None).Count(s => !s.occupied);
        int Total => FindObjectsByType<GeomagneticSensor>(FindObjectsSortMode.None).Length;

        void Update() { if (text != null) text.text = Time.time < flashUntil ? flash : custom ?? $"FREE {Free}/{Total}"; }

        public override void Readings(JObject r)
        {
            r["free_spaces"] = Envelope.Reading(Free, "count");
            r["total_spaces"] = Envelope.Reading(Total, "count");
        }

        public override JObject State() => new JObject { ["mode"] = custom == null ? "auto" : "custom", ["text"] = text != null ? text.text : "" };
    }
}
