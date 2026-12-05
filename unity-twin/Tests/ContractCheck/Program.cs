using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Twin;

static void Check(bool ok, string what) { if (!ok) throw new Exception("FAIL: " + what); Console.WriteLine("ok   " + what); }

// Topics (spec section 6)
Check(Topics.Commands("smart-parking", "actuator-gate-01") == "platform/v1/smart-parking/devices/actuator-gate-01/commands", "command topic");
Check(Topics.AllCommands("smart-home") == "platform/v1/smart-home/devices/+/commands", "wildcard topic");
Check(Topics.CameraMetadata("smart-traffic", "cam-1") == "platform/v1/smart-traffic/cameras/cam-1/metadata", "camera topic");
Check(Topics.Index("smart-home") == "platform/v1/smart-home/twin/index" && Topics.View("smart-home") == "platform/v1/smart-home/twin/view", "index/view topics");
var idx = Envelope.Index("smart-home", new JArray(new JObject { ["device_id"] = "light-living-01" }));
Check((string)idx["scenario_id"] == "smart-home" && idx["devices"].Count() == 1 && (string)idx["schema_version"] == "1.0", "index envelope");
Check(!Topics.ValidId("a/b") && !Topics.ValidId("a+") && !Topics.ValidId("#") && !Topics.ValidId("") && Topics.ValidId("geomag-space-01"), "id validation");

// Command parsing: spec 6.2 example
var c = Command.Parse("""{"schema_version":"1.0","command_id":"c1","device_id":"actuator-gate-01","issued_at":"2026-12-04T04:21:10Z","expires_at":"2026-12-04T04:21:40Z","action":"open","parameters":{"x":1},"requested_by":"user-17","simulation":true}""");
Check(c.CommandId == "c1" && c.Action == "open" && (int)c.Parameters["x"] == 1, "parse command");
Check(c.ExpiresAt == new DateTime(2026, 12, 4, 4, 21, 40, DateTimeKind.Utc) && c.ExpiresAt.Value.Kind == DateTimeKind.Utc, "expires_at parsed as UTC");
Check(!c.Expired(new DateTime(2026, 12, 4, 4, 21, 39, DateTimeKind.Utc)) && c.Expired(new DateTime(2026, 12, 4, 4, 21, 41, DateTimeKind.Utc)), "expiry check");
Check(Command.Parse("""{"command_id":"c2","device_id":"d"}""").ExpiresAt == null, "no expires_at = never expires");
Check(Command.Parse("""{"device_id":"d","action":"open"}""") == null, "missing command_id dropped");
Check(Command.Parse("not json") == null, "garbage dropped");
Check(Command.Parse("""{"command_id":"c3","parameters":"bad"}""").Parameters.Count == 0, "non-object parameters -> empty");

// Dedup for QoS 1 redelivery
var seen = new SeenSet(2);
Check(seen.Add("a") && !seen.Add("a"), "duplicate rejected");
seen.Add("b"); seen.Add("c");
Check(seen.Add("a"), "evicted id forgotten after capacity");

// Envelopes
var r = new JObject { ["temperature"] = Envelope.Reading(23.6123, "Cel") };
var t = Envelope.Telemetry("smart-home", "sensor-room-01", 7, r);
foreach (var k in new[] { "schema_version", "event_id", "scenario_id", "device_id", "occurred_at", "sequence", "simulation", "readings", "quality" })
    Check(t[k] != null, "telemetry has " + k);
Check((double)t["readings"]["temperature"]["value"] == 23.612 && (string)t["schema_version"] == "1.0", "reading rounded, schema 1.0");
var ts = (string)t["occurred_at"];
Check(ts.EndsWith("Z") && ts.Length == 24 && ts[10] == 'T', "RFC 3339 UTC timestamp: " + ts);

var a = Envelope.Ack("c1", "actuator-gate-01", "accepted", null);
Check((string)a["command_id"] == "c1" && (string)a["status"] == "accepted" && (string)a["message"] == "", "ack envelope");

var m = Envelope.CameraMetadata("smart-traffic", "cam-1", 813, 1280, 720, 2.1, 4, -3, 0, 15, 0, 47.3);
Check((string)m["frame_id"] == "frame-00813" && (string)m["image_ref"] == "sim://camera/cam-1/frame-00813", "camera frame ref");
Check(Math.Abs((double)m["intrinsics"]["fy"] - 820) < 5 && (double)m["intrinsics"]["cx"] == 640, "camera intrinsics from FOV");

Console.WriteLine("all contract checks passed");
