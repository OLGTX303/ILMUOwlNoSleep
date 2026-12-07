using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // ETC barrier gate: arm rotates around local Z.
    public class Barrier : TwinDevice
    {
        public Transform arm;
        public float openAngle = 85f, degreesPerSecond = 60f;
        public float etcHoldSeconds = 4f;
        float angle, target;
        string lastPlate = "";

        public override string[] Actions => new[] { "open", "close", "etc_pass" };
        static readonly System.Text.RegularExpressions.Regex Plate = new System.Text.RegularExpressions.Regex("^[A-Z0-9][A-Z0-9 -]{1,9}$");
        public override string Summary => "ETC boom barrier gate controlling vehicle entry; the arm raises to let a vehicle through.";
        public override (string what, JObject parameters) Describe(string action) => action switch
        {
            "etc_pass" => ("ETC entry: read a licence plate, show it on the entrance display, raise the arm, then lower it after the car passes",
                Param("plate", "string", "licence plate, e.g. WXY 1234")),
            "open" => ("raise the barrier arm so a vehicle can pass", null),
            _ => ("lower the barrier arm to block the lane", null),
        };

        public override string Reject(string action, JObject p) =>
            action == "etc_pass" && !Plate.IsMatch(((string)p["plate"] ?? "").ToUpperInvariant()) ? "etc_pass needs parameters.plate (2-10 letters/digits)" : base.Reject(action, p);

        public override IEnumerator Run(string action, JObject p)
        {
            if (action == "etc_pass")
            {
                lastPlate = ((string)p["plate"]).ToUpperInvariant();
                var display = FindFirstObjectByType<ParkingDisplay>();
                if (display != null) display.Flash($"WELCOME {lastPlate}", etcHoldSeconds + 3f);
                yield return Move(openAngle);
                yield return new WaitForSeconds(etcHoldSeconds); // car drives through
                yield return Move(0f);
                yield break;
            }
            yield return Move(action == "open" ? openAngle : 0f);
        }

        IEnumerator Move(float to)
        {
            target = to;
            StateChanged(); // publish "moving"
            // ponytail: a newer command retargets the arm; the older one completes when the arm stops.
            while (!Mathf.Approximately(angle, target)) yield return null;
        }

        void Update()
        {
            angle = Mathf.MoveTowards(angle, target, degreesPerSecond * Time.deltaTime);
            if (arm != null) arm.localRotation = Quaternion.Euler(0, 0, angle);
        }

        public bool IsOpen => angle > openAngle - 5f;

        string Position => !Mathf.Approximately(angle, target) ? "moving" : target > 0 ? "open" : "closed";
        public override void Readings(JObject r) => r["arm_angle"] = Envelope.Reading(angle, "deg");
        public override JObject State() => new JObject { ["position"] = Position, ["arm_angle"] = Mathf.Round(angle), ["last_plate"] = lastPlate };
    }
}
