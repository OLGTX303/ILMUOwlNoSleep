using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Geomagnetic parking-space sensor. Occupied by any rigidbody (a car) entering its trigger,
    // or by random simulation when simulate is on.
    public class GeomagneticSensor : TwinDevice
    {
        public override string Summary => "Geomagnetic parking-space sensor; reports whether a vehicle occupies the space.";
        public bool occupied;
        public bool simulate = true;
        public Vector2 secondsBetweenChanges = new Vector2(8, 25);
        public Renderer indicator;
        float nextChange;

        void Start() { if (TryGetComponent<Collider>(out var col)) col.isTrigger = true; Schedule(); Paint(); }
        void Schedule() => nextChange = Time.time + Random.Range(secondsBetweenChanges.x, secondsBetweenChanges.y);

        void Update()
        {
            if (simulate && Time.time > nextChange) { Set(!occupied); Schedule(); }
        }

        void OnTriggerEnter(Collider c) { if (c.attachedRigidbody != null) Set(true); }
        void OnTriggerExit(Collider c) { if (c.attachedRigidbody != null) Set(false); }

        void Set(bool v)
        {
            if (v == occupied) return;
            occupied = v; Paint(); StateChanged();
        }

        void Paint() { if (indicator != null) indicator.material.color = occupied ? new Color(.85f, .2f, .2f) : new Color(.2f, .62f, .35f); }

        public override void Readings(JObject r) => r["occupied"] = Envelope.Reading(occupied ? 1 : 0, "bool");
        public override JObject State() => new JObject { ["occupied"] = occupied };
    }
}
