using System;
using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Smart carry car (AGV): drives a loop of stations, collecting a tote at "pick" stations and dropping it at
    // "drop" stations, and returns to charge when its battery runs low. Kinematic drive on the floor plane.
    public class Agv : TwinDevice
    {
        [Serializable] public class Station { public string name; public Transform at; public bool pick, drop, charger; }
        public Station[] stations;
        public GameObject cargo;          // tote shown while loaded
        public Renderer statusLight;
        public float speed = 1.2f, turnDegPerSec = 120f, dwell = 2f;
        public bool running = true;
        [Range(0, 100)] public float battery = 85f;

        int route;                         // index of the next station on the loop
        string state = "idle";
        float v;
        Coroutine loop;

        public override string[] Actions => new[] { "start", "stop", "go_to" };
        public override string Summary => "Smart carry car (AGV) shuttling totes between the racks and the dispatch dock; reports battery, speed and position.";

        public override (string what, JObject parameters) Describe(string action) => action switch
        {
            "start" => ("start the automatic carry loop", null),
            "stop" => ("stop and hold position", null),
            _ => ("drive to one station, then wait", new JObject
            {
                ["type"] = "object", ["required"] = new JArray("station"),
                ["properties"] = new JObject { ["station"] = new JObject { ["type"] = "string", ["enum"] = new JArray(stations.Select(s => s.name).Distinct().ToArray()) } },
            }),
        };

        public override string Reject(string action, JObject p)
        {
            var err = base.Reject(action, p);
            if (err != null || action != "go_to") return err;
            return stations.Any(s => s.name == (string)p["station"]) ? null : $"go_to needs parameters.station, one of: {string.Join(", ", stations.Select(s => s.name))}";
        }

        public override IEnumerator Run(string action, JObject p)
        {
            if (loop != null) StopCoroutine(loop);
            loop = null; v = 0; running = false;
            if (action == "start") { running = true; loop = StartCoroutine(Loop()); }
            else if (action == "go_to") { var st = stations.First(s => s.name == (string)p["station"]); yield return loop = StartCoroutine(Visit(st)); state = "idle"; }
            else state = "stopped";
            StateChanged();
        }

        void Start() { if (running) loop = StartCoroutine(Loop()); }

        IEnumerator Loop()
        {
            while (true)
            {
                var st = stations[route];
                route = (route + 1) % stations.Length;
                if (st.charger && battery >= 30f) continue; // charger is on the loop but only visited when low
                yield return Visit(st);
            }
        }

        IEnumerator Visit(Station st)
        {
            state = $"to {st.name}"; StateChanged();
            while (true)
            {
                var d = st.at.position - transform.position; d.y = 0;
                if (d.magnitude < 0.05f) break;
                var want = Quaternion.LookRotation(d);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnDegPerSec * Time.deltaTime);
                // turn in place first, then accelerate; ease in on arrival
                float aligned = Quaternion.Angle(transform.rotation, want) < 5f ? 1 : 0;
                v = Mathf.MoveTowards(v, aligned * Mathf.Min(speed, d.magnitude * 1.5f + 0.1f), 1.5f * Time.deltaTime);
                transform.position += transform.forward * Mathf.Min(v * Time.deltaTime, d.magnitude);
                battery = Mathf.Max(0, battery - (0.15f + v * 0.25f) * Time.deltaTime); // ponytail: linear drain, tune to a real pack
                yield return null;
            }
            v = 0;
            transform.rotation = Quaternion.Euler(0, st.at.eulerAngles.y, 0);
            if (st.charger)
            {
                state = "charging"; StateChanged();
                while (battery < 95f) { battery = Mathf.Min(100, battery + 8f * Time.deltaTime); yield return null; }
            }
            if (st.pick || st.drop)
            {
                state = st.pick ? "loading" : "unloading"; StateChanged();
                yield return new WaitForSeconds(dwell);
                if (cargo != null) cargo.SetActive(st.pick);
            }
            state = "arrived"; StateChanged();
        }

        void Update()
        {
            if (statusLight == null) return;
            var c = state == "charging" ? new Color(.2f, .5f, 1f) : v > 0.01f ? new Color(.2f, 1f, .4f) : state == "stopped" ? new Color(1f, .25f, .2f) : new Color(1f, .75f, .2f);
            statusLight.material.SetColor("_BaseColor", c);
            statusLight.material.SetColor("_EmissionColor", c * 3f);
        }

        public override void Readings(JObject r)
        {
            r["battery"] = Envelope.Reading(battery, "%");
            r["speed"] = Envelope.Reading(v, "m/s");
        }

        public override JObject State() => new JObject
        {
            ["state"] = state, ["running"] = running, ["loaded"] = cargo != null && cargo.activeSelf,
            ["battery"] = Mathf.Round(battery), ["speed"] = Math.Round(v, 2),
            ["position"] = new JArray(Math.Round(transform.position.x, 2), Math.Round(transform.position.z, 2)),
        };
    }
}
