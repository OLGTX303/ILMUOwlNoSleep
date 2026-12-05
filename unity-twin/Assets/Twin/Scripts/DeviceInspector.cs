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

        TwinDevice selected;
        string paramsJson = "{}", lastResult = "";
        Rect window = new Rect(10, 10, 320, 0);

        void Update()
        {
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
            GUI.Label(new Rect(10, Screen.height - 24, 600, 20),
                $"MQTT: {(b != null && b.Connected ? "connected" : "offline")}   Click a device | RMB look | WASD/QE move | Tab overview");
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

        // ponytail: body shape is our guess at A's command request; align with Member A's OpenAPI once published.
        IEnumerator Post(string deviceId, string action, JObject p)
        {
            var body = new JObject { ["action"] = action, ["parameters"] = p, ["requested_by"] = "unity-twin" };
            using var req = new UnityWebRequest($"{backendUrl.TrimEnd('/')}/api/v1/devices/{Uri.EscapeDataString(deviceId)}/commands", "POST")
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
