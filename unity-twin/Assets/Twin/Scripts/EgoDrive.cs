using System.Collections.Generic;
using Twin.Devices;
using UnityEngine;

namespace Twin
{
    // Simulated self-driving car for the autopilot view. It follows a polyline, loops, and obeys the twin:
    // it waits at a closed barrier or a red north/south signal, so commands to those devices visibly move traffic.
    public class EgoDrive : MonoBehaviour
    {
        public Vector3[] path;
        public float maxSpeed = 6f, accel = 2.5f, decel = 4f;
        [Tooltip("Shown on the HUD.")] public string destination = "Destination";
        public int speedLimitMph = 25;

        [Header("Obey the twin")]
        public Barrier gate; public int gateStopIndex = -1;
        public TrafficIntersection signal; public int signalStopIndex = -1;
        public Light brakeGlow;

        public float Speed { get; private set; }
        public float Remaining => total - s;
        public string Status { get; private set; } = "";

        float s, total, pause, gateS, signalS;
        float[] cum;
        LineRenderer ribbon;
        readonly List<LineRenderer> chevrons = new List<LineRenderer>();
        bool tinted;

        void Awake() => Init();

        void Init()
        {
            if (cum != null || path == null || path.Length < 2) return;
            cum = new float[path.Length];
            for (int i = 1; i < path.Length; i++) cum[i] = cum[i - 1] + Vector3.Distance(path[i - 1], path[i]);
            total = cum[^1];
            gateS = gateStopIndex >= 0 ? cum[gateStopIndex] : -1;
            signalS = signalStopIndex >= 0 ? cum[signalStopIndex] : -1;
        }

        // Jump to a point along the route (used for screenshots and resets).
        public void Place(float distance) { Init(); s = Mathf.Clamp(distance, 0, total); Pose(); }

        void Update()
        {
            if (cum == null) return;
            if (!tinted) // ponytail: darken the Kenney texture at runtime instead of shipping a recoloured model
            {
                foreach (var r in GetComponentsInChildren<Renderer>()) if (r.GetComponent<Light>() == null && r.name != "Lightbar" && r.name != "Taillight") r.material.color *= 0.45f;
                tinted = true;
            }

            if (pause > 0) { pause -= Time.deltaTime; if (pause <= 0) s = 0; }
            else
            {
                float target = maxSpeed;
                Status = "";
                if (gate != null && gateS > s && !gate.IsOpen) { target = Mathf.Min(target, Stop(gateS)); Status = "Waiting for barrier"; }
                if (signal != null && signalS > s && signal.NorthSouth != "green") { target = Mathf.Min(target, Stop(signalS)); Status = "Stopping for signal"; }
                target = Mathf.Min(target, Stop(total)); // ease into the end
                Speed = Mathf.MoveTowards(Speed, target, (target < Speed ? decel : accel) * Time.deltaTime);
                s += Speed * Time.deltaTime;
                if (s >= total - 0.05f) { Speed = 0; pause = 3f; Status = "Arrived"; }
            }
            Pose();
            bool braking = Speed < 0.3f || Status != "";
            if (brakeGlow != null) brakeGlow.intensity = (braking ? 4f : 1.2f) * (DayCycle.LampsOn ? 1f : 0.35f);
            Visuals();
        }

        float Stop(float at) => Mathf.Sqrt(2f * decel * Mathf.Max(0, at - s - 0.5f));

        Vector3 At(float d, out Vector3 dir)
        {
            d = Mathf.Clamp(d, 0, total);
            int i = 1;
            while (i < cum.Length - 1 && cum[i] < d) i++;
            dir = (path[i] - path[i - 1]).normalized;
            return Vector3.Lerp(path[i - 1], path[i], Mathf.InverseLerp(cum[i - 1], cum[i], d));
        }

        void Pose()
        {
            var p = At(s, out _);
            var ahead = At(s + 2.5f, out var dirAhead); // look ahead so corners are smooth
            transform.position = new Vector3(p.x, transform.position.y, p.z);
            var look = ahead - p; look.y = 0;
            if (look.sqrMagnitude < 0.01f) look = dirAhead;
            transform.rotation = Quaternion.LookRotation(look.normalized);
        }

        // Planned path: translucent blue ribbon plus glowing chevrons, only in the autopilot view.
        public void Visuals()
        {
            if (cum == null) return;
            bool show = TwinStyle.Autopilot;
            if (ribbon == null)
            {
                if (!show) return;
                ribbon = Line("PathRibbon", new Color(.2f, .5f, 1f, .28f), 1.7f, 1f);
                for (int i = 0; i < 8; i++) chevrons.Add(Line("Chevron", new Color(.75f, .9f, 1f, .9f), 0.22f, 3f));
            }
            ribbon.gameObject.SetActive(show);
            foreach (var c in chevrons) c.gameObject.SetActive(show);
            if (!show) return;

            const int n = 24; const float len = 22f;
            ribbon.positionCount = n;
            for (int i = 0; i < n; i++) ribbon.SetPosition(i, At(s + 2.5f + len * i / (n - 1), out _) + Vector3.up * 0.04f);
            for (int i = 0; i < chevrons.Count; i++)
            {
                float d = s + 5f + i * 3f - (Time.time * 3f % 3f);
                bool on = d < total;
                chevrons[i].gameObject.SetActive(on);
                if (!on) continue;
                var c = At(d, out var dir);
                var side = Vector3.Cross(Vector3.up, dir) * 0.6f;
                var up = Vector3.up * 0.06f;
                chevrons[i].positionCount = 3;
                chevrons[i].SetPosition(0, c - side - dir * 0.5f + up);
                chevrons[i].SetPosition(1, c + up);
                chevrons[i].SetPosition(2, c + side - dir * 0.5f + up);
            }
        }

        static Material lineMat;

        // c = LDR colour with alpha, glow = HDR multiplier on the material tint (>1 blooms).
        static LineRenderer Line(string name, Color c, float width, float glow)
        {
            var go = new GameObject(name);
            go.transform.rotation = Quaternion.Euler(90, 0, 0); // TransformZ alignment: lies flat on the road
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true; lr.alignment = LineAlignment.TransformZ;
            lr.widthMultiplier = width; lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (lineMat == null) lineMat = new Material(Shader.Find("Sprites/Default")); // Unity null: survives scene rebuilds
            lr.material = new Material(lineMat) { color = Color.white * glow };
            lr.startColor = lr.endColor = c;
            return lr;
        }
    }
}
