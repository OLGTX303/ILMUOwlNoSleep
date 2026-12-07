using System;
using System.Collections;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace Twin
{
    // Click a device in the scene -> panel with its state and action buttons.
    // With backendUrl set, commands go through Member A (POST /api/v1/devices/{id}/commands) so they are
    // recorded and come back over MQTT like any other command. Empty backendUrl = run locally (offline dev).
    public class DeviceInspector : MonoBehaviour
    {
        public string backendUrl = "http://localhost:8000";
        public string bearerToken = ""; // dev token, set locally, never commit
        public RoamCamera roam;
        [Tooltip("Member D's scenario page; O opens it. {0} = scenario_id.")]
        public string webAppUrl = "http://127.0.0.1:5173/twin/{0}";

        bool showLog, showTopology;
        System.Collections.Generic.List<(string zone, Bounds b)> zones;
        readonly System.Collections.Generic.List<LineRenderer> links = new System.Collections.Generic.List<LineRenderer>();
        static readonly System.Collections.Generic.Dictionary<string, Color> ProtocolColor = new System.Collections.Generic.Dictionary<string, Color>
        {
            ["ZigBee"] = new Color(1f, .6f, .1f), ["BLE"] = new Color(.3f, .5f, 1f), ["Wi-Fi"] = new Color(.2f, .9f, .4f),
            ["LoRa"] = new Color(.9f, .3f, .9f), ["NB-IoT"] = new Color(1f, .95f, .2f), ["Z-Wave"] = new Color(.2f, .9f, .9f),
        };
        static Vector3 Gateway => new Vector3(0, 4f, 0);

        // Number keys 1-9: one camera preset per functional zone (devices grouped by location).
        void Zones()
        {
            zones = new System.Collections.Generic.List<(string, Bounds)>();
            foreach (var d in FindObjectsByType<TwinDevice>(FindObjectsSortMode.None))
            {
                var key = string.IsNullOrEmpty(d.location) ? "scene" : d.location;
                int i = zones.FindIndex(z => z.zone == key);
                var b = new Bounds(d.transform.position, Vector3.one);
                if (i < 0) zones.Add((key, b)); else { var zb = zones[i].b; zb.Encapsulate(b); zones[i] = (key, zb); }
            }
            zones.Sort((a, b) => string.CompareOrdinal(a.zone, b.zone));
        }

        void Topology(bool on)
        {
            foreach (var l in links) if (l != null) Destroy(l.gameObject);
            links.Clear();
            if (!on) return;
            var mat = new Material(Shader.Find("Sprites/Default"));
            foreach (var d in FindObjectsByType<TwinDevice>(FindObjectsSortMode.None))
            {
                var lr = new GameObject("Link " + d.deviceId).AddComponent<LineRenderer>();
                lr.sharedMaterial = mat; lr.positionCount = 2; lr.widthMultiplier = 0.06f;
                lr.SetPosition(0, Gateway); lr.SetPosition(1, d.transform.position);
                lr.startColor = lr.endColor = ProtocolColor.TryGetValue(d.Protocol, out var c) ? c : Color.white;
                links.Add(lr);
            }
        }

        TwinDevice selected;
        string paramsJson = "{}", lastResult = "";
        Rect window = new Rect(10, 10, 320, 0);

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.L)) showLog = !showLog;
            if (Input.GetKeyDown(KeyCode.G)) { showTopology = !showTopology; Topology(showTopology); }
            if (Input.GetKeyDown(KeyCode.O) && TwinBridge.Instance != null) Application.OpenURL(string.Format(webAppUrl, TwinBridge.Instance.scenarioId));
            for (int k = 0; k < 9; k++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + k) && roam != null)
                {
                    if (zones == null) Zones();
                    if (k < zones.Count) roam.FocusBounds(zones[k].b);
                }
            if (!Input.GetMouseButtonDown(0)) return;
            var guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (selected != null && window.Contains(guiMouse)) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var hit, 500f))
            {
                selected = hit.collider.GetComponentInParent<TwinDevice>();
                lastResult = "";
            }
        }

        void OnGUI()
        {
            var b = TwinBridge.Instance;
            var lat = b != null && b.LastLatencyMs >= 0 ? $"  last command {b.LastLatencyMs:F0} ms" : "";
            GUI.Label(new Rect(10, Screen.height - 24, 1200, 20),
                $"{(b != null ? b.Mode.ToUpperInvariant() : "SIMULATION")} mode  MQTT: {(b != null && b.Connected ? "connected" : "offline")}{lat}   Click a device | RMB look | WASD/QE move | Tab overview | 1-9 zones | L packets | G network | O web app");
            if (zones == null) Zones();
            GUI.Label(new Rect(10, Screen.height - 44, 1200, 20), "Zones: " + string.Join("  ", zones.ConvertAll(z => $"{zones.IndexOf(z) + 1} {z.zone}")));
            if (showLog && b != null)
            {
                GUI.Box(new Rect(Screen.width - 470, 10, 460, 18 * 41), "");
                GUI.Label(new Rect(Screen.width - 462, 12, 450, 18), "MQTT packets (newest first)");
                int i = 1;
                foreach (var line in b.Packets) GUI.Label(new Rect(Screen.width - 462, 12 + 18 * i++, 450, 18), line);
            }
            if (showTopology && Camera.main != null)
            {
                var cam = Camera.main;
                var gp = cam.WorldToScreenPoint(Gateway);
                if (gp.z > 0) GUI.Label(new Rect(gp.x - 60, Screen.height - gp.y - 20, 200, 20), "GATEWAY " + (b != null ? b.scenarioId : ""));
                foreach (var d in FindObjectsByType<TwinDevice>(FindObjectsSortMode.None))
                {
                    var sp = cam.WorldToScreenPoint(d.transform.position);
                    if (sp.z > 0) GUI.Label(new Rect(sp.x + 6, Screen.height - sp.y, 260, 34), $"{d.deviceId}\n{d.Protocol} {d.IeeeAddress} {d.Rssi} dBm");
                }
            }
            if (selected == null) return;
            window = GUILayout.Window(1, window, Panel, selected.deviceId);
        }

        void Panel(int id)
        {
            GUILayout.Label(selected.GetType().Name);
            GUILayout.Label(selected.State().ToString(Formatting.Indented));
            GUILayout.Label("parameters (JSON):");
            paramsJson = GUILayout.TextField(paramsJson);
            foreach (var a in selected.Actions)
                if (GUILayout.Button(a)) Send(selected, a);
            GUILayout.BeginHorizontal();
            if (roam != null && GUILayout.Button("Focus")) roam.Focus(selected.transform);
            if (GUILayout.Button("Close")) selected = null;
            GUILayout.EndHorizontal();
            if (lastResult != "") GUILayout.Label(lastResult);
            GUI.DragWindow();
        }

        void Send(TwinDevice d, string action)
        {
            JObject p;
            try { p = JObject.Parse(string.IsNullOrWhiteSpace(paramsJson) ? "{}" : paramsJson); }
            catch (JsonException) { lastResult = "parameters is not valid JSON"; return; }

            if (string.IsNullOrEmpty(backendUrl))
            {
                if (TwinBridge.Instance != null) TwinBridge.Instance.ExecuteLocal(d, action, p);
                lastResult = $"{action}: executed locally";
                return;
            }
            StartCoroutine(Post(d.deviceId, action, p));
        }

        // Body matches Member A's DeviceCommand {action, parameters, requested_by}. A adopts the twin index, so it knows our device IDs.
        IEnumerator Post(string deviceId, string action, JObject p)
        {
            var body = new JObject { ["action"] = action, ["parameters"] = p, ["requested_by"] = "unity-twin" };
            // localhost may resolve to ::1 while A listens on 127.0.0.1 only.
            var url = backendUrl.TrimEnd('/').Replace("://localhost", "://127.0.0.1");
            using var req = new UnityWebRequest($"{url}/api/v1/devices/{Uri.EscapeDataString(deviceId)}/commands", "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString(Formatting.None))),
                downloadHandler = new DownloadHandlerBuffer(),
            };
            req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            req.SetRequestHeader("Idempotency-Key", Guid.NewGuid().ToString());
            if (!string.IsNullOrEmpty(bearerToken)) req.SetRequestHeader("Authorization", "Bearer " + bearerToken);
            lastResult = $"{action}: sending...";
            yield return req.SendWebRequest();
            lastResult = req.result == UnityWebRequest.Result.Success
                ? $"{action}: {req.responseCode} sent, waiting for MQTT command"
                : $"{action}: failed {req.responseCode} {req.downloadHandler.text}";
        }
    }
}
