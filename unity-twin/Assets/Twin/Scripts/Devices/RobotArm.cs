using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Two-joint arm looping a pick-and-place cycle while running. E-stop latches until "reset".
    public class RobotArm : TwinDevice
    {
        public Transform basePivot, elbow;
        public float cycleSeconds = 4f;
        public bool running = true;
        bool estop;
        float phase;
        int cycles;

        public override string[] Actions => new[] { "start", "stop", "emergency_stop", "reset" };
        public override string Summary => "Pick-and-place robot arm sorting items from the conveyor into the bin.";
        public override (string what, JObject parameters) Describe(string action) => (action switch
        {
            "start" => "start the pick-and-place cycle",
            "stop" => "stop after the current motion",
            "emergency_stop" => "halt immediately; stays locked until reset",
            _ => "clear a latched emergency stop (does not restart)",
        }, null);

        public override string Reject(string action, JObject p) =>
            action == "start" && estop ? "emergency stop latched, send reset first" : base.Reject(action, p);

        public override IEnumerator Run(string action, JObject p)
        {
            switch (action)
            {
                case "start": running = true; break;
                case "stop": running = false; break;
                case "emergency_stop": running = false; estop = true; break;
                case "reset": estop = false; break;
            }
            yield break;
        }

        void Update()
        {
            if (!running) return;
            phase += Time.deltaTime / cycleSeconds;
            if (phase >= 1f) { phase -= 1f; cycles++; StateChanged(); }
            // 0-0.5 swing to the bin and back, dip the elbow at both ends (pick at 0, place at 0.5).
            float swing = Mathf.Sin(phase * Mathf.PI * 2f - Mathf.PI / 2f) * 0.5f + 0.5f;
            float dip = Mathf.Abs(Mathf.Cos(phase * Mathf.PI * 2f));
            if (basePivot != null) basePivot.localRotation = Quaternion.Euler(0, swing * 90f, 0);
            if (elbow != null) elbow.localRotation = Quaternion.Euler(20f + dip * 40f, 0, 0);
        }

        public override void Readings(JObject r)
        {
            r["running"] = Envelope.Reading(running ? 1 : 0, "bool");
            r["cycles"] = Envelope.Reading(cycles, "count");
        }

        public override JObject State() => new JObject { ["running"] = running, ["estop"] = estop, ["cycles"] = cycles };
    }
}
