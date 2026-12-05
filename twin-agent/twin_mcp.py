"""MCP server that lets any MCP-capable AI agent (Claude Desktop/Code, etc.) find, inspect and
control the Unity digital twin in natural language.

The agent does the language understanding; this server gives it the scene index (names, locations,
aliases, actions with JSON-Schema parameters) and tools that speak the platform MQTT contract.

Env: TWIN_MQTT_HOST (localhost), TWIN_MQTT_PORT (1883), TWIN_MQTT_USER, TWIN_MQTT_PASSWORD,
     TWIN_BACKEND_URL (optional: send commands through Member A's REST API instead of MQTT),
     TWIN_BACKEND_TOKEN (bearer token for that API).
"""
import asyncio
import json
import logging
import os
import re
import threading
import urllib.request
import uuid
from datetime import datetime, timedelta, timezone

ROOT = "platform/v1"
TERMINAL = {"completed", "rejected", "failed", "expired"}
STOP = {"the", "a", "an", "in", "of", "at", "on", "off", "to", "please", "turn", "switch", "set", "my", "all", "and"}
log = logging.getLogger("twin-mcp")  # stderr only: stdout is the MCP channel


def iso(dt):
    return dt.astimezone(timezone.utc).strftime("%Y-%m-%dT%H:%M:%S.") + f"{dt.microsecond // 1000:03d}Z"


def words(text):
    return set(re.findall(r"[a-z0-9]+", str(text).lower()))


class Twin:
    """Cache of what the twin publishes + command dispatch. No MQTT/MCP imports: testable alone."""

    def __init__(self, publish, backend_url=None, token=None):
        self.publish = publish  # (topic, payload_str, retain) -> None
        self.backend_url = (backend_url or "").rstrip("/")
        self.token = token
        self.lock = threading.Lock()
        self.devices, self.state, self.telemetry, self.acks = {}, {}, {}, {}

    # ---- inbound ----
    def on_message(self, topic, payload):
        try:
            data = json.loads(payload)
        except (ValueError, TypeError):
            return
        p = topic.split("/")
        with self.lock:
            if len(p) == 5 and p[3:] == ["twin", "index"]:
                scenario = p[2]
                self.devices = {k: v for k, v in self.devices.items() if v["scenario_id"] != scenario}
                for d in data.get("devices", []):
                    self.devices[d["device_id"]] = {**d, "scenario_id": scenario}
            elif len(p) == 6 and p[3] == "devices":
                device, kind = p[4], p[5]
                if kind == "state":
                    self.state[device] = data
                elif kind == "telemetry":
                    self.telemetry[device] = data
                elif kind == "acks" and data.get("command_id"):
                    self.acks.setdefault(data["command_id"], []).append(data)

    # ---- queries ----
    def _live_state(self, d):
        s = self.state.get(d["device_id"])
        return {**(s or {}).get("state", d.get("state", {})), "online": (s or {}).get("online", True)}

    def summary(self, d):
        return {
            "device_id": d["device_id"], "name": d.get("name"), "kind": d.get("kind"),
            "location": d.get("location"), "scenario_id": d["scenario_id"],
            "actions": [a["name"] for a in d.get("actions", [])], "state": self._live_state(d),
        }

    def search(self, query="", scenario=None, limit=20):
        # ponytail: keyword overlap ranking; the calling LLM resolves the rest. Add embeddings if catalogues get big.
        q = {w for w in words(query) if w not in STOP}
        q |= {w[:-1] for w in q if w.endswith("s") and len(w) > 3}  # "lights" -> "light"
        scored = []
        with self.lock:
            for d in self.devices.values():
                if scenario and d["scenario_id"] != scenario:
                    continue
                name = words(d.get("name", "")) | words(" ".join(d.get("aliases", [])))
                place = words(d.get("location", ""))
                rest = words(d.get("description", "")) | words(d.get("kind", "")) | words(d["device_id"].replace("-", " "))
                score = sum(3 * (w in name) + 2 * (w in place) + (w in rest) for w in q)
                if score or not q:
                    scored.append((score, self.summary(d)))
        scored.sort(key=lambda x: -x[0])
        return [s for _, s in scored[:limit]]

    def describe(self, device_id):
        with self.lock:
            d = self.devices.get(device_id)
            if not d:
                return None
            t = self.telemetry.get(device_id, {})
            return {**d, "state": self._live_state(d), "readings": t.get("readings", {}), "readings_at": t.get("occurred_at")}

    def scenes(self):
        with self.lock:
            out = {}
            for d in self.devices.values():
                s = out.setdefault(d["scenario_id"], {"scenario_id": d["scenario_id"], "devices": 0, "kinds": set()})
                s["devices"] += 1
                s["kinds"].add(d.get("kind"))
        return [{**s, "kinds": sorted(s["kinds"])} for s in out.values()]

    # ---- commands ----
    def validate(self, device_id, action, params):
        d = self.devices.get(device_id)
        if not d:
            return f"unknown device '{device_id}'. Use find_devices first."
        spec = next((a for a in d.get("actions", []) if a["name"] == action), None)
        if not spec:
            return f"'{device_id}' has no action '{action}'. Valid: {[a['name'] for a in d.get('actions', [])]}"
        schema = spec.get("parameters") or {}
        for name in schema.get("required", []):
            if name not in params:
                return f"action '{action}' needs parameter '{name}': {schema['properties'][name]}"
        for name, prop in schema.get("properties", {}).items():
            if name not in params:
                continue
            v = params[name]
            if prop.get("type") == "number":
                if isinstance(v, bool) or not isinstance(v, (int, float)):
                    return f"parameter '{name}' must be a number"
                if ("minimum" in prop and v < prop["minimum"]) or ("maximum" in prop and v > prop["maximum"]):
                    return f"parameter '{name}' must be within {prop.get('minimum')}..{prop.get('maximum')}"
            if prop.get("type") == "string" and not isinstance(v, str):
                return f"parameter '{name}' must be a string"
        return None

    def dispatch(self, device_id, action, params):
        """Send a command; returns the command_id whose acks to watch."""
        d = self.devices[device_id]
        if self.backend_url:  # canonical path: Member A records, validates and publishes the command
            body = json.dumps({"action": action, "parameters": params, "requested_by": "ai-agent"}).encode()
            req = urllib.request.Request(f"{self.backend_url}/api/v1/devices/{device_id}/commands", body, method="POST",
                                         headers={"Content-Type": "application/json", "Idempotency-Key": str(uuid.uuid4())})
            if self.token:
                req.add_header("Authorization", f"Bearer {self.token}")
            with urllib.request.urlopen(req, timeout=10) as r:
                return json.loads(r.read())["command_id"]
        # Dev path: publish straight to the twin, bypassing Member A.
        now = datetime.now(timezone.utc)
        cid = str(uuid.uuid4())
        cmd = {"schema_version": "1.0", "command_id": cid, "device_id": device_id, "issued_at": iso(now),
               "expires_at": iso(now + timedelta(seconds=30)), "action": action, "parameters": params,
               "requested_by": "ai-agent", "simulation": True}
        self.publish(f"{ROOT}/{d['scenario_id']}/devices/{device_id}/commands", json.dumps(cmd), False)
        return cid

    def acks_for(self, cid):
        with self.lock:
            return list(self.acks.get(cid, []))

    def view(self, scenario, device_id=None):
        msg = {"action": "focus", "device_id": device_id} if device_id else {"action": "overview"}
        self.publish(f"{ROOT}/{scenario}/twin/view", json.dumps(msg), False)


def build_server(twin):
    from mcp.server.mcpserver import MCPServer
    from mcp.types import ToolAnnotations

    read = ToolAnnotations(read_only_hint=True, open_world_hint=False)
    mcp = MCPServer("digital-twin", instructions=(
        "Controls a Unity digital twin of smart parking, smart home, traffic and sorting scenes. "
        "Resolve what the user means with find_devices (search by name, room, alias, kind), read get_device "
        "for valid actions and parameter schemas, then call control_device. Report the final ack status: "
        "'completed' means the scene really did it; never claim success on 'accepted' or a timeout."))

    empty = "No devices indexed yet. Is the Unity twin running and connected to the MQTT broker?"

    @mcp.tool(annotations=read)
    def list_scenes() -> list | str:
        """List the digital-twin scenes (scenario_id) currently online, with device counts and kinds."""
        return twin.scenes() or empty

    @mcp.tool(annotations=read)
    def find_devices(query: str = "", scenario_id: str | None = None) -> list | str:
        """Search devices by plain words: name, room/location, alias or kind (e.g. 'living room light',
        'gate', 'traffic lights', 'robot'). Empty query lists everything. Returns ids, actions and live state."""
        if not twin.devices:
            return empty
        return twin.search(query, scenario_id) or f"No device matches '{query}'. Try fewer words or list all with an empty query."

    @mcp.tool(annotations=read)
    def get_device(device_id: str) -> dict | str:
        """Full details for one device: description, location, position, actions with JSON-Schema
        parameters, live state and latest sensor readings with units."""
        return twin.describe(device_id) or f"unknown device '{device_id}'"

    @mcp.tool(annotations=ToolAnnotations(destructive_hint=False, idempotent_hint=False, open_world_hint=False))
    async def control_device(device_id: str, action: str, parameters: dict | None = None, wait_seconds: float = 10) -> dict | str:
        """Send an action to a device (e.g. open a barrier, set curtain position) and wait for the twin's
        acknowledgement. final_status: completed | rejected | failed | expired | accepted (still running) | no_ack."""
        params = parameters or {}
        err = twin.validate(device_id, action, params)
        if err:
            return err
        try:
            cid = twin.dispatch(device_id, action, params)
        except Exception as e:  # REST/broker failure is useful information for the agent
            return f"dispatch failed: {e}"
        deadline = asyncio.get_running_loop().time() + max(0.5, min(wait_seconds, 60))
        acks = []
        while asyncio.get_running_loop().time() < deadline:
            acks = twin.acks_for(cid)
            if any(a.get("status") in TERMINAL for a in acks):
                break
            await asyncio.sleep(0.2)
        final = acks[-1]["status"] if acks else "no_ack"
        return {"command_id": cid, "final_status": final, "acks": [{"status": a.get("status"), "message": a.get("message")} for a in acks],
                "state": (twin.describe(device_id) or {}).get("state")}

    @mcp.tool()
    def focus_camera(scenario_id: str, device_id: str | None = None) -> str:
        """Move the twin's on-screen camera: close-up of device_id, or the scene overview if omitted."""
        if device_id and device_id not in twin.devices:
            return f"unknown device '{device_id}'"
        twin.view(scenario_id, device_id)
        return f"camera {'focused on ' + device_id if device_id else 'back to overview'} in {scenario_id}"

    return mcp


def main():
    import paho.mqtt.client as mqtt

    logging.basicConfig(level=logging.INFO)
    host, port = os.getenv("TWIN_MQTT_HOST", "localhost"), int(os.getenv("TWIN_MQTT_PORT", "1883"))
    client = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2, client_id=f"twin-agent-{uuid.uuid4().hex[:8]}")
    if os.getenv("TWIN_MQTT_USER"):
        client.username_pw_set(os.getenv("TWIN_MQTT_USER"), os.getenv("TWIN_MQTT_PASSWORD"))
    twin = Twin(lambda t, p, r: client.publish(t, p, qos=1, retain=r), os.getenv("TWIN_BACKEND_URL"), os.getenv("TWIN_BACKEND_TOKEN"))

    def on_connect(c, _u, _f, rc, _p):
        log.info("MQTT connected to %s:%s (%s)", host, port, rc)
        c.subscribe([(f"{ROOT}/+/twin/index", 1), (f"{ROOT}/+/devices/+/state", 1),
                     (f"{ROOT}/+/devices/+/telemetry", 1), (f"{ROOT}/+/devices/+/acks", 1)])

    client.on_connect = on_connect
    client.on_message = lambda _c, _u, m: twin.on_message(m.topic, m.payload)
    client.connect_async(host, port)
    client.loop_start()  # paho reconnects by itself
    build_server(twin).run()


if __name__ == "__main__":
    main()
