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
        float angle, target;

        public override string[] Actions => new[] { "open", "close" };
        public override string Summary => "ETC boom barrier gate controlling vehicle entry; the arm raises to let a vehicle through.";
        public override (string what, JObject parameters) Describe(string action) =>
            (action == "open" ? "raise the barrier arm so a vehicle can pass" : "lower the barrier arm to block the lane", null);

        public override IEnumerator Run(string action, JObject p)
        {
            target = action == "open" ? openAngle : 0f;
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
        public override JObject State() => new JObject { ["position"] = Position, ["arm_angle"] = Mathf.Round(angle) };
    }
}
