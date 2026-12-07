using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Protocol;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin
{
    // MQTT link to Member A's broker: subscribes to commands, publishes telemetry / state / acks.
    // Needs Assets/Plugins/MQTTnet.dll (4.3.x, netstandard2.1). Standalone builds only: WebGL has no raw TCP.
    public class TwinBridge : MonoBehaviour
    {
        public static TwinBridge Instance { get; private set; }

        [Header("Broker")]
        public string host = "localhost";
        public int port = 1883;
        public string username = "";
        public string password = ""; // set in the inspector locally, never commit real credentials
        public string clientId = "";

        [Header("Scenario")]
        public string scenarioId = "smart-parking";
        public float telemetryInterval = 2f;

        public bool Connected => client != null && client.IsConnected;
        // Simulation = offline, every reading generated in the scene. Twin = online over MQTT; devices with a live
        // physical feed mirror it. Switches automatically when the broker comes and goes.
        public string Mode => Connected ? "twin" : "simulation";
        public float LastLatencyMs { get; private set; } = -1f;

        // Packet debug log (L key): last 40 MQTT messages in and out.
        public readonly LinkedList<string> Packets = new LinkedList<string>();
        void LogPacket(string dir, string topic, int bytes)
        {
            Packets.AddFirst($"{DateTime.Now:HH:mm:ss.fff} {dir} {topic.Substring(Math.Min(topic.Length, topic.IndexOf('/', 12) + 1))} {bytes} B");
            if (Packets.Count > 40) Packets.RemoveLast();
        }
        public IReadOnlyDictionary<string, TwinDevice> Devices => devices;

        IMqttClient client;
        MqttClientOptions options;
        bool quitting;
        volatile bool reconnect;
        readonly Dictionary<string, TwinDevice> devices = new Dictionary<string, TwinDevice>();
        readonly Dictionary<string, long> sequence = new Dictionary<string, long>();
        readonly Dictionary<string, string> lastSource = new Dictionary<string, string>(); // republish state when a device switches simulated <-> physical
        readonly ConcurrentQueue<(string topic, string payload)> inbox = new ConcurrentQueue<(string, string)>(); // MQTT thread -> main thread
        readonly SeenSet seen = new SeenSet();

        void Awake() { Instance = this; }

        void Start()
        {
            foreach (var d in FindObjectsByType<TwinDevice>(FindObjectsSortMode.None))
            {
                if (!Topics.ValidId(d.deviceId)) { Debug.LogError($"[Twin] invalid device_id on {d.name}", d); continue; }
                if (devices.ContainsKey(d.deviceId)) { Debug.LogError($"[Twin] duplicate device_id {d.deviceId}", d); continue; }
                devices[d.deviceId] = d;
            }
            Debug.Log($"[Twin] {devices.Count} devices in {scenarioId}");

            // Local override, never committed (UserSettings/ is gitignored): one line "host" or "host:port",
            // e.g. the deployed server's broker so the live twin is visible at ilmu.olgtx.com.
            var overrideFile = System.IO.Path.Combine(Application.dataPath, "..", "UserSettings", "TwinBroker.txt");
            if (System.IO.File.Exists(overrideFile))
            {
                var hp = System.IO.File.ReadAllText(overrideFile).Trim().Split(':');
                if (hp[0].Length > 0) host = hp[0];
                if (hp.Length > 1 && int.TryParse(hp[1], out var p)) port = p;
                Debug.Log($"[Twin] broker {host}:{port} (UserSettings/TwinBroker.txt)");
            }

            client = new MqttFactory().CreateMqttClient();
            var b = new MqttClientOptionsBuilder()
                .WithTcpServer(host, port)
                .WithClientId(string.IsNullOrEmpty(clientId) ? $"twin-{scenarioId}-{Guid.NewGuid():N}".Substring(0, 32) : clientId)
                .WithCleanSession();
            if (!string.IsNullOrEmpty(username)) b = b.WithCredentials(username, password);
            options = b.Build();

            client.ApplicationMessageReceivedAsync += e =>
            {
                inbox.Enqueue((e.ApplicationMessage.Topic, e.ApplicationMessage.ConvertPayloadToString()));
                return Task.CompletedTask;
            };
            client.ConnectedAsync += async _ =>
            {
                await client.SubscribeAsync(new MqttClientSubscribeOptionsBuilder()
                    .WithTopicFilter(f => f.WithTopic(Topics.AllCommands(scenarioId))
                        .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce))
                    .WithTopicFilter(f => f.WithTopic(Topics.View(scenarioId))
                        .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce))
                    .WithTopicFilter(f => f.WithTopic(Topics.AllJointStates(scenarioId))
                        .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce))
                    .WithTopicFilter(f => f.WithTopic(Topics.AllPhysical(scenarioId))
                        .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce))
                    .Build());
                Debug.Log("[Twin] MQTT connected");
            };
            // Fires on the MQTT thread; reconnect from the main thread so state publishing can touch Unity objects.
            client.DisconnectedAsync += e =>
            {
                if (e.ClientWasConnected) reconnect = true;
                return Task.CompletedTask;
            };
            _ = ConnectLoop();

            InvokeRepeating(nameof(PublishAll), 1f, telemetryInterval);
        }

        async Task ConnectLoop()
        {
            while (!quitting && !client.IsConnected)
            {
                try { await client.ConnectAsync(options); }
                catch (Exception ex) { if (quitting) return; Debug.LogWarning($"[Twin] broker {host}:{port} unreachable ({ex.Message}), retrying"); await Task.Delay(3000); }
            }
            foreach (var d in devices.Values) PublishState(d);
            PublishIndex();
        }

        // Retained catalogue of every device (names, locations, aliases, actions + parameter schemas, units)
        // so AI agents can resolve "open the gate" to device_id + action without reading the scene.
        public void PublishIndex()
        {
            var list = new JArray();
            foreach (var d in devices.Values) list.Add(d.Index());
            Publish(Topics.Index(scenarioId), Envelope.Index(scenarioId, list), true);
        }

        // {"action":"focus","device_id":"..."}, {"action":"overview"},
        // {"action":"time","hour":20.5} or {"action":"time","mode":"auto"}, {"action":"autopilot","on":true}
        void HandleView(string json)
        {
            JObject o;
            try { o = JObject.Parse(json); } catch (JsonException) { return; }
            var day = FindFirstObjectByType<DayCycle>();
            if ((string)o["action"] == "time" && day != null)
            {
                day.hourOverride = (string)o["mode"] == "auto" || o["hour"] == null ? -1 : Mathf.Repeat((float)o["hour"], 24f);
                return;
            }
            if ((string)o["action"] == "style") { HomeStyle.Instance?.SetStyle((string)o["name"] ?? "auto"); return; }
            if ((string)o["action"] == "autopilot") { FindFirstObjectByType<TwinStyle>()?.Apply((bool?)o["on"] ?? true); return; }
            var roam = FindFirstObjectByType<RoamCamera>();
            if (roam == null) return;
            if ((string)o["action"] == "focus" && devices.TryGetValue((string)o["device_id"] ?? "", out var d)) roam.Focus(d.transform);
            else if ((string)o["action"] == "overview") roam.Home();
        }

        void Update()
        {
            while (inbox.TryDequeue(out var m))
            {
                LogPacket("IN ", m.topic, m.payload.Length);
                if (m.topic == Topics.View(scenarioId)) HandleView(m.payload);
                else if (m.topic.EndsWith("/physical")) PhysicalFeed(m.topic, m.payload);
                else if (m.topic.EndsWith("/joints/state")) JointState(m.topic, m.payload);
                else Handle(Command.Parse(m.payload));
            }
            if (reconnect) { reconnect = false; _ = ConnectLoop(); }
        }

        // Readings from a physical device (or its gateway): {"readings":{"temperature":{"value":22.1,"unit":"Cel"}}} or flat {"temperature":22.1}.
        void PhysicalFeed(string topic, string payload)
        {
            var id = topic.Split('/')[4];
            if (!devices.TryGetValue(id, out var d)) return;
            try { var o = JObject.Parse(payload); d.ReceivePhysical(o["readings"] as JObject ?? o); } catch (JsonException) { }
        }

        // Measured joints from a real robot (soarm-bridge) -> the matching twin arm.
        void JointState(string topic, string payload)
        {
            var id = topic.Split('/')[4];
            if (!devices.TryGetValue(id, out var d) || d is not global::Twin.Devices.SoArm101 arm) return;
            try { arm.OnRealJoints(JObject.Parse(payload)); } catch (JsonException) { }
        }

        // Also used by the click panel when no backend URL is set (offline development).
        public void ExecuteLocal(TwinDevice d, string action, JObject p)
        {
            Handle(new Command { CommandId = Guid.NewGuid().ToString(), DeviceId = d.deviceId, Action = action, Parameters = p ?? new JObject() });
        }

        void Handle(Command c)
        {
            if (c == null) { Debug.LogWarning("[Twin] dropped command without command_id"); return; }
            if (!seen.Add(c.CommandId)) return; // QoS 1 redelivery: never execute twice

            if (c.DeviceId == null || !devices.TryGetValue(c.DeviceId, out var d)) { Ack(c, "rejected", "unknown device"); return; }
            if (c.Expired(DateTime.UtcNow)) { Ack(c, "expired", "expires_at passed before execution"); return; }
            var why = d.Reject(c.Action, c.Parameters);
            if (why != null) { Ack(c, "rejected", why); return; }

            if (c.IssuedAt.HasValue) LastLatencyMs = (float)(DateTime.UtcNow - c.IssuedAt.Value).TotalMilliseconds;
            Ack(c, "accepted", c.IssuedAt.HasValue ? $"Command queued in scene, {Mathf.Max(0, LastLatencyMs):F0} ms after issue" : "Command queued in scene");
            StartCoroutine(RunAndComplete(d, c));
        }

        IEnumerator RunAndComplete(TwinDevice d, Command c)
        {
            yield return d.StartCoroutine(d.Run(c.Action, c.Parameters));
            Ack(c, "completed", $"{c.Action} done");
            PublishState(d);
        }

        void Ack(Command c, string status, string msg)
        {
            Debug.Log($"[Twin] {c.DeviceId} {c.Action}: {status} {msg}");
            Publish(Topics.Acks(scenarioId, c.DeviceId ?? "unknown"), Envelope.Ack(c.CommandId, c.DeviceId, status, msg), false);
        }

        void PublishAll()
        {
            foreach (var d in devices.Values)
            {
                var r = new JObject();
                if (!lastSource.TryGetValue(d.deviceId, out var src) || src != d.DataSource) { lastSource[d.deviceId] = d.DataSource; PublishState(d); }
                d.Readings(r); // actuators send empty readings: a heartbeat, so consumers see them as live (D's bridge needs fresh telemetry before it sends commands)
                sequence.TryGetValue(d.deviceId, out var s);
                sequence[d.deviceId] = ++s;
                Publish(Topics.Telemetry(scenarioId, d.deviceId), Envelope.Telemetry(scenarioId, d.deviceId, s, r), false);
            }
        }

        public void PublishState(TwinDevice d)
        {
            var st = d.State();
            st["data_source"] = d.DataSource;
            Publish(Topics.State(scenarioId, d.deviceId), Envelope.State(scenarioId, d.deviceId, true, st), true);
        }

        public void Publish(string topic, JObject payload, bool retain)
        {
            if (!Connected) return; // ponytail: dropped while offline; add an outbox if A needs gap-free telemetry
            var body = payload.ToString(Formatting.None);
            LogPacket("OUT", topic, body.Length);
            var msg = new MqttApplicationMessageBuilder()
                .WithTopic(topic)
                .WithPayload(body)
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
                .WithRetainFlag(retain)
                .Build();
            _ = client.PublishAsync(msg);
        }

        void OnApplicationQuit()
        {
            quitting = true;
            if (Connected)
            {
                foreach (var d in devices.Values)
                    Publish(Topics.State(scenarioId, d.deviceId), Envelope.State(scenarioId, d.deviceId, false, d.State()), true);
                client.DisconnectAsync().Wait(1000);
            }
        }
    }
}
