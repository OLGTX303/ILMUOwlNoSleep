# twin-agent: drive the digital twin with an AI agent

An MCP server that lets any MCP-capable agent (Claude Code, Claude Desktop, other MCP clients) control the
Unity digital twin from plain-language requests like "open the car park gate" or
"close the living room curtain halfway". The agent does the language understanding. This server gives
it the scene index and tools that follow the platform MQTT contract.

```
user: "it's too bright in the living room"
agent → find_devices("living room")       → curtain-living-01, light-living-01, ...
agent → get_device("curtain-living-01")   → actions: set_position {position 0-100}
agent → control_device("curtain-living-01", "set_position", {"position": 20})
      ← final_status: completed, state: {position: 20}
agent → focus_camera("smart-home", "curtain-living-01")   (camera flies to it in Unity)
```

## Tools

| Tool | Does |
|---|---|
| `list_scenes` | Lists the scenarios currently online, with device counts and kinds |
| `find_devices(query, scenario_id?)` | Searches by name, room, alias or kind; returns IDs, actions and live state |
| `get_device(device_id)` | Returns description, position, actions with JSON-Schema parameters, live state and readings with units |
| `control_device(device_id, action, parameters?, wait_seconds?)` | Validates against the schema, sends the command, waits for the ack. Only `completed` means the scene did it |
| `focus_camera(scenario_id, device_id?)` | Flies the Unity camera to a device, or back to the overview |

## Where the data comes from

When Unity connects, it publishes a retained **scene index** on `platform/v1/{scenario}/twin/index`. This topic
is proposed by C and is not in spec v0.1. The server also listens to the spec's `state`, `telemetry` and `acks`
topics. Each device's entry is built from its components, so it stays in step with the scene:

```json
{"device_id":"curtain-living-01","kind":"Curtain","name":"Living room curtain","location":"living room",
 "aliases":["blinds","drapes","window curtain"],"description":"Motorised window curtain; position 0 = closed, 100 = fully open.",
 "position":{"x":-4.5,"y":1.2,"z":-4.95},
 "actions":[{"name":"set_position","description":"move the curtain to a given opening",
             "parameters":{"type":"object","properties":{"position":{"type":"number","minimum":0,"maximum":100}},"required":["position"]}}],
 "readings":{"position":"%"},"state":{"position":0,"moving":false}}
```

## Setup

```powershell
cd twin-agent; python -m venv .venv; .venv\Scripts\pip install -r requirements.txt
```

Register with Claude Code (run from the repo root; use full paths):

```powershell
claude mcp add digital-twin -e TWIN_MQTT_HOST=localhost -- "$PWD\twin-agent\.venv\Scripts\python.exe" "$PWD\twin-agent\twin_mcp.py"
```

For Claude Desktop, add the same command to `claude_desktop_config.json` under `mcpServers`.

| Env var | Default | Meaning |
|---|---|---|
| `TWIN_MQTT_HOST` / `TWIN_MQTT_PORT` | localhost / 1883 | Broker shared with Member A |
| `TWIN_MQTT_USER` / `TWIN_MQTT_PASSWORD` | — | Broker credentials |
| `TWIN_BACKEND_URL` | — | If set, commands go through Member A's `POST /api/v1/devices/{id}/commands`, which records them. If not set, commands are published straight to the twin over MQTT (development only) |
| `TWIN_BACKEND_TOKEN` | — | Bearer token for that API |

## Check

```powershell
twin-agent\.venv\Scripts\python twin-agent\test_twin_mcp.py
```

This runs the real MCP tools against a fake scene that acks the way `TwinBridge` does. No broker or Unity is needed.
