// Pure C# (no UnityEngine) so it can be checked outside Unity: see Tests/ContractCheck.
// Mirrors section 6 of the Backend Interface Specification v0.1 (MQTT contract A <-> C).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Twin
{
    public static class Topics
    {
        const string Root = "platform/v1";
        public static string Telemetry(string s, string d) => $"{Root}/{s}/devices/{d}/telemetry";
        public static string State(string s, string d) => $"{Root}/{s}/devices/{d}/state";
        public static string Commands(string s, string d) => $"{Root}/{s}/devices/{d}/commands";
        public static string Acks(string s, string d) => $"{Root}/{s}/devices/{d}/acks";
        public static string CameraMetadata(string s, string d) => $"{Root}/{s}/cameras/{d}/metadata";
        public static string AllCommands(string s) => $"{Root}/{s}/devices/+/commands";

        // Additions proposed by C (not in spec v0.1): scene index for AI agents, and camera/view control.
        public static string Index(string s) => $"{Root}/{s}/twin/index"; // retained
        public static string View(string s) => $"{Root}/{s}/twin/view";
        // Real-robot joint link (proposed by C): twin -> real arm targets, real arm -> twin measured joints.
        public static string JointTarget(string s, string d) => $"{Root}/{s}/devices/{d}/joints/target";
        public static string JointState(string s, string d) => $"{Root}/{s}/devices/{d}/joints/state";
        public static string AllJointStates(string s) => $"{Root}/{s}/devices/+/joints/state";
        // Twin mode (proposed by C): a physical device, or a gateway relaying one, publishes its readings here and the
        // twin device mirrors them instead of simulating. JPEG frames of the virtual cameras, base64, for live preview + AI.
        public static string Physical(string s, string d) => $"{Root}/{s}/devices/{d}/physical";
        public static string AllPhysical(string s) => $"{Root}/{s}/devices/+/physical";
        public static string CameraFrame(string s, string d) => $"{Root}/{s}/cameras/{d}/frame";

        // Topic components must not contain '/', '+' or '#' (spec section 6).
        public static bool ValidId(string id) =>
            !string.IsNullOrEmpty(id) && id.IndexOfAny(new[] { '/', '+', '#' }) < 0;
    }

    public static class Envelope
    {
        public const string SchemaVersion = "1.0";

        public static string Now() => Iso(DateTime.UtcNow);
        public static string Iso(DateTime utc) =>
            utc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

        public static JObject Reading(double value, string unit) =>
            new JObject { ["value"] = Math.Round(value, 3), ["unit"] = unit };

        static JObject Base(string deviceId) => new JObject
        {
            ["schema_version"] = SchemaVersion,
            ["event_id"] = Guid.NewGuid().ToString(),
            ["device_id"] = deviceId,
            ["occurred_at"] = Now(),
        };

        public static JObject Telemetry(string scenario, string deviceId, long sequence, JObject readings)
        {
            var e = Base(deviceId);
            e["scenario_id"] = scenario;
            e["sequence"] = sequence;
            e["simulation"] = true;
            e["readings"] = readings;
            e["quality"] = "good";
            return e;
        }

        public static JObject State(string scenario, string deviceId, bool online, JObject state)
        {
            var e = Base(deviceId);
            e["scenario_id"] = scenario;
            e["simulation"] = true;
            e["online"] = online;
            e["state"] = state;
            return e;
        }

        // status: accepted | rejected | completed | failed | expired
        public static JObject Ack(string commandId, string deviceId, string status, string message)
        {
            var e = Base(deviceId);
            e["command_id"] = commandId;
            e["status"] = status;
            e["message"] = message ?? "";
            return e;
        }

        public static JObject Index(string scenario, JArray devices) => new JObject
        {
            ["schema_version"] = SchemaVersion,
            ["scenario_id"] = scenario,
            ["generated_at"] = Now(),
            ["simulation"] = true,
            ["devices"] = devices,
        };

        public static JObject CameraMetadata(string scenario, string deviceId, long frame, int width, int height,
            double px, double py, double pz, double rx, double ry, double rz, double verticalFovDeg)
        {
            var frameId = $"frame-{frame:D5}";
            var fy = height / 2.0 / Math.Tan(verticalFovDeg * Math.PI / 360.0);
            var e = Base(deviceId);
            e["scenario_id"] = scenario;
            e["frame_id"] = frameId;
            e["simulation"] = true;
            e["image_ref"] = $"sim://camera/{deviceId}/{frameId}";
            e["width"] = width;
            e["height"] = height;
            e["encoding"] = "image/jpeg";
            e["camera_pose"] = new JObject
            {
                ["position"] = new JObject { ["x"] = Math.Round(px, 3), ["y"] = Math.Round(py, 3), ["z"] = Math.Round(pz, 3) },
                ["rotation_deg"] = new JObject { ["x"] = Math.Round(rx, 2), ["y"] = Math.Round(ry, 2), ["z"] = Math.Round(rz, 2) },
            };
            e["intrinsics"] = new JObject
            {
                ["fx"] = Math.Round(fy, 1), ["fy"] = Math.Round(fy, 1), ["cx"] = width / 2.0, ["cy"] = height / 2.0,
            };
            return e;
        }
    }

    public sealed class Command
    {
        public string CommandId, DeviceId, Action, RequestedBy;
        public DateTime? IssuedAt;
        public JObject Parameters = new JObject();
        public DateTime? ExpiresAt;

        public bool Expired(DateTime nowUtc) => ExpiresAt.HasValue && nowUtc > ExpiresAt.Value;

        // Returns null when there is no command_id (nothing to ack against).
        // A missing action is kept so the bridge can reject it with an ack.
        public static Command Parse(string json)
        {
            JObject o;
            try
            {
                // DateParseHandling.None: keep timestamps as strings, parse them ourselves as UTC.
                using var r = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
                o = JObject.Load(r);
            }
            catch (JsonException) { return null; }

            var id = (string)o["command_id"];
            if (string.IsNullOrEmpty(id)) return null;

            var c = new Command
            {
                CommandId = id,
                DeviceId = (string)o["device_id"],
                Action = (string)o["action"],
                RequestedBy = (string)o["requested_by"],
                Parameters = o["parameters"] as JObject ?? new JObject(),
            };
            var iss = (string)o["issued_at"];
            if (!string.IsNullOrEmpty(iss) && DateTime.TryParse(iss, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var ti))
                c.IssuedAt = ti;
            var exp = (string)o["expires_at"];
            if (!string.IsNullOrEmpty(exp) && DateTime.TryParse(exp, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t))
                c.ExpiresAt = t;
            return c;
        }
    }

    // QoS 1 means duplicates: remember recent command_ids so a command never executes twice.
    // ponytail: bounded in-memory set, lost on restart; persist if the twin restarts mid-command often.
    public sealed class SeenSet
    {
        readonly int capacity;
        readonly HashSet<string> set = new HashSet<string>();
        readonly Queue<string> order = new Queue<string>();
        public SeenSet(int capacity = 1000) { this.capacity = capacity; }

        public bool Add(string id)
        {
            if (!set.Add(id)) return false;
            order.Enqueue(id);
            if (order.Count > capacity) set.Remove(order.Dequeue());
            return true;
        }
    }
}
