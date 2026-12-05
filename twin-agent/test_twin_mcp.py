"""Self-check without broker or Unity: python test_twin_mcp.py
A fake scene answers commands like TwinBridge does (accepted -> completed + state)."""
import asyncio
import json

from twin_mcp import Twin, build_server

INDEX = {"schema_version": "1.0", "scenario_id": "smart-home", "devices": [
    {"device_id": "light-living-01", "kind": "LightSwitch", "name": "living room light", "location": "living room",
     "aliases": ["lamp", "ceiling light"], "description": "Ceiling light with a smart switch.",
     "actions": [{"name": "on", "parameters": {}}, {"name": "off", "parameters": {}}], "state": {"power": "off"}},
    {"device_id": "curtain-living-01", "kind": "Curtain", "name": "Living room curtain", "location": "living room",
     "aliases": ["blinds", "drapes"], "description": "Motorised window curtain.",
     "actions": [{"name": "set_position", "parameters": {"type": "object", "required": ["position"],
                  "properties": {"position": {"type": "number", "minimum": 0, "maximum": 100}}}}], "state": {"position": 0}},
    {"device_id": "light-bedroom-01", "kind": "LightSwitch", "name": "bedroom light", "location": "bedroom",
     "aliases": ["lamp"], "description": "Ceiling light.", "actions": [{"name": "on"}, {"name": "off"}], "state": {}},
]}
sent = []


def fake_scene(topic, payload, retain):
    sent.append((topic, payload))
    if not topic.endswith("/commands"):
        return
    cmd = json.loads(payload)
    dev = topic.split("/")[4]
    for status in ("accepted", "completed"):
        twin.on_message(f"platform/v1/smart-home/devices/{dev}/acks", json.dumps({"command_id": cmd["command_id"], "status": status, "message": ""}))
    twin.on_message(f"platform/v1/smart-home/devices/{dev}/state", json.dumps({"online": True, "state": {"power": cmd["action"]}}))


twin = Twin(fake_scene)


def result(r):
    assert not r.is_error, r.content
    s = r.structured_content
    if s is not None:
        return s.get("result", s)
    text = r.content[0].text
    return json.loads(text) if text.startswith(("{", "[")) else text


def check(ok, what):
    assert ok, "FAIL: " + what
    print("ok  ", what)


async def main():
    tools = build_server(twin)

    async def call(name, args):
        return result(await tools.call_tool(name, args))

    check("No devices indexed" in await call("find_devices", {"query": "light"}), "empty index explains itself")

    twin.on_message("platform/v1/smart-home/twin/index", json.dumps(INDEX).encode())
    twin.on_message("platform/v1/smart-home/devices/curtain-living-01/telemetry", json.dumps({"readings": {"position": {"value": 0, "unit": "%"}}}))
    twin.on_message("platform/v1/smart-home/devices/x/acks", "not json")  # ignored, no crash

    scenes = await call("list_scenes", {})
    check(scenes[0]["scenario_id"] == "smart-home" and scenes[0]["devices"] == 3, "list_scenes")

    hits = await call("find_devices", {"query": "turn on the living room lights"})
    check(hits[0]["device_id"] == "light-living-01", "NL query ranks living room light first")
    check((await call("find_devices", {"query": "drapes"}))[0]["device_id"] == "curtain-living-01", "alias match")
    check(len(await call("find_devices", {"query": "", "scenario_id": "smart-home"})) == 3, "empty query lists all")

    d = await call("get_device", {"device_id": "curtain-living-01"})
    check(d["readings"]["position"]["unit"] == "%", "get_device includes readings")

    r = await call("control_device", {"device_id": "light-living-01", "action": "on"})
    check(r["final_status"] == "completed" and r["state"]["power"] == "on", "control_device waits for completed ack")
    topic, payload = sent[-1]
    cmd = json.loads(payload)
    check(topic == "platform/v1/smart-home/devices/light-living-01/commands" and cmd["expires_at"].endswith("Z"), "command matches spec 6.2")

    check("needs parameter" in await call("control_device", {"device_id": "curtain-living-01", "action": "set_position"}), "missing parameter rejected")
    check("within" in await call("control_device", {"device_id": "curtain-living-01", "action": "set_position", "parameters": {"position": 150}}), "out of range rejected")
    check("no action" in await call("control_device", {"device_id": "light-living-01", "action": "explode"}), "unknown action rejected")
    check("unknown device" in await call("control_device", {"device_id": "nope", "action": "on"}), "unknown device rejected")

    silent = Twin(lambda *a: None)
    silent.on_message("platform/v1/smart-home/twin/index", json.dumps(INDEX))
    r = result(await build_server(silent).call_tool("control_device", {"device_id": "light-living-01", "action": "on", "wait_seconds": 0.5}))
    check(r["final_status"] == "no_ack", "no ack is reported as no_ack, not success")

    await call("focus_camera", {"scenario_id": "smart-home", "device_id": "curtain-living-01"})
    check(json.loads(sent[-1][1]) == {"action": "focus", "device_id": "curtain-living-01"}, "focus_camera publishes view")

    print("all twin-mcp checks passed")


asyncio.run(main())
