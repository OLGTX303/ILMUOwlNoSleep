using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // One intersection, four directions. North/South share a phase, East/West share the opposite phase.
    public class TrafficIntersection : TwinDevice
    {
        [Serializable]
        public class Head { public Renderer red, yellow, green; }

        public Head north, south, east, west;
        public float greenSeconds = 10f, yellowSeconds = 3f;

        enum Mode { Auto, NsGreen, EwGreen, AllRed }
        Mode mode = Mode.Auto;
        string ns = "green", ew = "red";
        float timer;
        int step; // auto cycle: 0 NS green, 1 NS yellow, 2 EW green, 3 EW yellow

        public override string[] Actions => new[] { "auto", "ns_green", "ew_green", "all_red" };
        public override string Summary => "Four-way intersection traffic signal; north/south and east/west approaches alternate.";
        public override (string what, JObject parameters) Describe(string action) => (action switch
        {
            "ns_green" => "hold green for north/south traffic, red for east/west",
            "ew_green" => "hold green for east/west traffic, red for north/south",
            "all_red" => "stop traffic in every direction (all red)",
            _ => "return to the normal automatic signal cycle",
        }, null);

        public override IEnumerator Run(string action, JObject p)
        {
            mode = action switch { "ns_green" => Mode.NsGreen, "ew_green" => Mode.EwGreen, "all_red" => Mode.AllRed, _ => Mode.Auto };
            timer = 0; step = 0;
            Tick(true);
            yield break;
        }

        void Start() { Tick(true); }
        void Update() { Tick(false); }

        void Tick(bool force)
        {
            string newNs, newEw;
            switch (mode)
            {
                case Mode.NsGreen: newNs = "green"; newEw = "red"; break;
                case Mode.EwGreen: newNs = "red"; newEw = "green"; break;
                case Mode.AllRed: newNs = "red"; newEw = "red"; break;
                default:
                    timer += Time.deltaTime;
                    if (timer > (step % 2 == 0 ? greenSeconds : yellowSeconds)) { timer = 0; step = (step + 1) % 4; }
                    newNs = step == 0 ? "green" : step == 1 ? "yellow" : "red";
                    newEw = step == 2 ? "green" : step == 3 ? "yellow" : "red";
                    break;
            }
            if (!force && newNs == ns && newEw == ew) return;
            ns = newNs; ew = newEw;
            Paint(north, ns); Paint(south, ns); Paint(east, ew); Paint(west, ew);
            StateChanged();
        }

        static void Paint(Head h, string lit)
        {
            if (h == null) return;
            Set(h.red, lit == "red", Color.red);
            Set(h.yellow, lit == "yellow", Color.yellow);
            Set(h.green, lit == "green", Color.green);
        }

        static void Set(Renderer r, bool on, Color c)
        {
            if (r == null) return;
            r.material.color = on ? c : c * 0.15f;
            r.material.EnableKeyword("_EMISSION"); // lit bulb glows (bloom), most visible at night
            r.material.SetColor("_EmissionColor", on ? c * 4f : Color.black);
        }

        public string NorthSouth => ns;
        public string EastWest => ew;

        static int Code(string s) => s == "red" ? 0 : s == "yellow" ? 1 : 2;

        public override void Readings(JObject r)
        {
            r["ns_phase"] = Envelope.Reading(Code(ns), "0=red,1=yellow,2=green");
            r["ew_phase"] = Envelope.Reading(Code(ew), "0=red,1=yellow,2=green");
            r["vehicles_waiting"] = Envelope.Reading(TrafficFlow.Waiting, "count");
            r["vehicles_passed"] = Envelope.Reading(TrafficFlow.Passed, "count");
        }

        public override JObject State() => new JObject
        {
            ["mode"] = mode.ToString(), ["north"] = ns, ["south"] = ns, ["east"] = ew, ["west"] = ew,
        };
    }
}
