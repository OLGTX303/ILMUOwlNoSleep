using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Virtual camera. Every second: metadata (pose, intrinsics, sim:// frame reference) plus `objects`, the targets
    // inside the view frustum and not hidden behind something (raycast), as pixel boxes in Member B's input format
    // ({object_id, label, x, y, width, height}, top-left origin) with world position, distance and device state.
    // Every `frameInterval` s: a JPEG frame, base64, with the same objects at frame size on cameras/{id}/frame.
    [RequireComponent(typeof(Camera))]
    public class TwinCamera : TwinDevice
    {
        public int width = 1280, height = 720;
        public float metadataInterval = 1f;
        [Header("Live frames")]
        public int frameWidth = 640, frameHeight = 360;
        public float frameInterval = 0.5f;
        [Range(10, 95)] public int jpegQuality = 65;
        long frame;
        RenderTexture rt;
        Texture2D readback;

        // Scene object names that are detection targets, and the label B understands.
        static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            ["Car"] = "car", ["Roadster"] = "car", ["Cybertruck"] = "truck", ["Bus"] = "bus", ["EgoCar"] = "car",
        };
        readonly List<(Transform t, string label, TwinDevice device)> targets = new List<(Transform, string, TwinDevice)>();

        public override string[] Actions => new[] { "capture" };
        public override string Summary => "Virtual surveillance camera; publishes frames, pose and detected targets for AI recognition.";
        public override (string what, JObject parameters) Describe(string action) => ("publish a frame and its detections now", null);

        void Start()
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                var key = t.name.Split(' ', '(')[0];
                if (key.StartsWith("Item") && int.TryParse(key.Substring(4), out _)) targets.Add((t, "parcel", null)); // sorting-line parcels
                else if (key.StartsWith("Signal") && t.parent != null && t.parent.name == "Intersection") targets.Add((t, "traffic_light", null));
                else if (Labels.TryGetValue(key, out var l) && t.GetComponentInParent<TwinCamera>() == null && (t.parent == null || !Labels.ContainsKey(t.parent.name.Split(' ', '(')[0])))
                    targets.Add((t, l, null));
            }
            foreach (var d in FindObjectsByType<TwinDevice>(FindObjectsSortMode.None))
                if (d is not TwinCamera) targets.Add((d.transform, Lower(d.GetType().Name), d));
            InvokeRepeating(nameof(Publish), 1f, metadataInterval);
            InvokeRepeating(nameof(PublishFrame), 1.3f, frameInterval);
        }

        static string Lower(string s) => System.Text.RegularExpressions.Regex.Replace(s, "(?<!^)([A-Z])", "_$1").ToLowerInvariant();

        public override IEnumerator Run(string action, JObject p) { Publish(); PublishFrame(); yield break; }

        // Frustum + occlusion test; boxes in pixels of a w x h image.
        public JArray Detect(int w, int h)
        {
            var cam = GetComponent<Camera>();
            cam.aspect = (float)w / h;
            var list = new JArray();
            var corners = new Vector3[8];
            foreach (var (t, label, device) in targets)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var r in rs) if (r is not ParticleSystemRenderer) b.Encapsulate(r.bounds);
                var vc = cam.WorldToViewportPoint(b.center);
                if (vc.z <= cam.nearClipPlane || vc.z > 120f) continue;
                for (int i = 0; i < 8; i++) corners[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2f - 1));
                float x0 = 1, y0 = 1, x1 = 0, y1 = 0;
                foreach (var c in corners)
                {
                    var v = cam.WorldToViewportPoint(c);
                    if (v.z <= 0) continue;
                    x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x); y0 = Mathf.Min(y0, v.y); y1 = Mathf.Max(y1, v.y);
                }
                x0 = Mathf.Clamp01(x0); x1 = Mathf.Clamp01(x1); y0 = Mathf.Clamp01(y0); y1 = Mathf.Clamp01(y1);
                if ((x1 - x0) * w < 4 || (y1 - y0) * h < 4) continue; // outside the frustum or too small
                // Occlusion: something else is clearly in front of the target's centre.
                var dir = b.center - transform.position; float dist = dir.magnitude;
                if (Physics.Raycast(transform.position, dir / dist, out var hit, dist) && hit.distance < dist - b.extents.magnitude
                    && !hit.transform.IsChildOf(t) && !t.IsChildOf(hit.transform)) continue;
                var o = new JObject
                {
                    ["object_id"] = device != null ? device.deviceId : $"{label}-{t.GetInstanceID() & 0xffff:x4}",
                    ["label"] = label,
                    ["x"] = Mathf.Round(x0 * w), ["y"] = Mathf.Round((1 - y1) * h),
                    ["width"] = Mathf.Max(1, Mathf.Round((x1 - x0) * w)), ["height"] = Mathf.Max(1, Mathf.Round((y1 - y0) * h)),
                    ["world"] = new JObject { ["x"] = Math.Round(b.center.x, 2), ["y"] = Math.Round(b.center.y, 2), ["z"] = Math.Round(b.center.z, 2) },
                    ["distance_m"] = Math.Round(dist, 1),
                };
                if (device != null) o["state"] = device.State();
                if (label == "parcel") o["category"] = Category(t);
                list.Add(o);
            }
            return list;
        }

        // Sort category = colour of the parcel's shipping label.
        static string Category(Transform parcel)
        {
            var l = parcel.Find("Label");
            if (l == null || !l.TryGetComponent<Renderer>(out var r)) return "unknown";
            var c = r.sharedMaterial != null ? r.sharedMaterial.color : Color.gray;
            return c.r > .6f && c.g > .6f ? "yellow" : c.r > .6f ? "red" : c.g > .6f ? "green" : c.b > .5f ? "blue" : "unknown";
        }

        void Publish()
        {
            var b = TwinBridge.Instance;
            if (b == null || !b.Connected) return;
            var t = transform; var e = t.eulerAngles;
            var m = Envelope.CameraMetadata(b.scenarioId, deviceId, ++frame, width, height,
                t.position.x, t.position.y, t.position.z, e.x, e.y, e.z, GetComponent<Camera>().fieldOfView);
            m["objects"] = Detect(width, height);
            m["target_count"] = ((JArray)m["objects"]).Count;
            b.Publish(Topics.CameraMetadata(b.scenarioId, deviceId), m, false);
        }

        // ponytail: Camera.Render + ReadPixels on the main thread, ~2 fps at 640x360; use AsyncGPUReadback if it stutters.
        void PublishFrame()
        {
            var b = TwinBridge.Instance;
            if (b == null || !b.Connected) return;
            var cam = GetComponent<Camera>();
            if (rt == null) { rt = new RenderTexture(frameWidth, frameHeight, 24); readback = new Texture2D(frameWidth, frameHeight, TextureFormat.RGB24, false); }
            var prev = RenderTexture.active;
            cam.targetTexture = rt; cam.aspect = (float)frameWidth / frameHeight;
            cam.Render();
            RenderTexture.active = rt;
            readback.ReadPixels(new Rect(0, 0, frameWidth, frameHeight), 0, 0);
            readback.Apply(false);
            RenderTexture.active = prev; cam.targetTexture = null;
            var e = new JObject
            {
                ["schema_version"] = Envelope.SchemaVersion, ["device_id"] = deviceId, ["scenario_id"] = b.scenarioId,
                ["occurred_at"] = Envelope.Now(), ["frame_id"] = $"frame-{frame:D5}", ["simulation"] = true,
                ["encoding"] = "image/jpeg", ["width"] = frameWidth, ["height"] = frameHeight,
                ["objects"] = Detect(frameWidth, frameHeight),
                ["data"] = Convert.ToBase64String(readback.EncodeToJPG(jpegQuality)),
            };
            b.Publish(Topics.CameraFrame(b.scenarioId, deviceId), e, false);
        }

        void OnDestroy() { if (rt != null) rt.Release(); }

        public override JObject State() => new JObject { ["last_frame"] = frame, ["width"] = width, ["height"] = height };
    }
}
