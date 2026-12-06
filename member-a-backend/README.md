# Member A Backend Foundation

Starter service for the Member A backend of an online teaching platform. It provides a FastAPI application with versioned resource discovery, an explicitly simulated AI task lifecycle, virtual devices, network simulation, and a local MQTT message loop. Physical boards are out of scope; virtual devices are core teaching features.

The HTTP paths and payload conventions follow the V0.1 interface proposal. They remain proposals until teammates confirm them. The customer requirements attachment has been reviewed; see `SCOPE_AND_DECISIONS.md` for the requirement mapping, current interpretations, and open acceptance questions.

## Run locally

Requires Python 3.11 or newer.

```powershell
py -3.11 -m venv .venv
.venv\Scripts\Activate.ps1
python -m pip install -e .
uvicorn app.main:app --reload
```

Open `http://127.0.0.1:8000/docs` for the interactive API reference.

Start the local MQTT broker in a separate terminal before starting the API:

```powershell
docker compose up -d mqtt
```

The development broker listens on `127.0.0.1:1883` without a username or password. Do not expose this configuration to a shared or public network. For deployment, configure broker authentication, topic ACLs, and TLS.

MQTT messages use `platform/v1/{scenario_id}/devices/{device_id}/{message_type}`. The API publishes `telemetry` and `commands`; the virtual-device simulator subscribes to `commands` and publishes `acks` and retained `state`. Telemetry, acknowledgments, and state use QoS 1. This is an in-process development simulator; a real broker-connected device service can replace it behind the same topic contract.

## Included endpoints

| Method | Path | Purpose |
|---|---|---|
| GET | `/health/live` | Process liveness |
| GET | `/health/ready` | Starter readiness status |
| GET | `/api/v1/resources` | Small seeded algorithm catalog |
| POST | `/api/v1/ai/tasks` | Create a simulated task |
| GET | `/api/v1/ai/tasks/{task_id}` | Read task state/result |
| GET | `/api/v1/ai/tasks/{task_id}/events` | Stream task events over SSE |
| GET | `/api/v1/devices/types` | List virtual sensor/actuator driver types |
| GET | `/api/v1/devices` | List seeded virtual devices, optionally by scenario/type |
| GET | `/api/v1/devices/{device_id}` | Read virtual device state |
| POST | `/api/v1/devices/{device_id}/simulate` | Generate one simulated sensor telemetry event |
| POST | `/api/v1/devices/{device_id}/commands` | Publish a virtual actuator command over MQTT |
| GET | `/api/v1/devices/commands/{command_id}` | Read command status and acknowledgment |
| GET | `/api/v1/mqtt/status` | Read API and virtual simulator broker connection state |
| GET | `/api/v1/networks/protocols` | List six simulated wireless protocol profiles |
| GET | `/api/v1/networks/{scenario_id}/topology` | Read a seeded scenario's virtual network graph |
| POST | `/api/v1/networks/{scenario_id}/simulate` | Generate simulated packet/latency/RSSI events |

The lightweight invocation form accepts an algorithm name and camera ID:

```json
{
  "algorithm_name": "object_detection",
  "camera_id": "camera-demo-01",
  "scenario_id": "smart-parking"
}
```

The current demo catalog contains one simulated algorithm and one simulated camera. These are integration placeholders, not the customer-requested final library counts.

## Current limits

- Tasks and resources are held in memory and disappear when the process restarts.
- The simulated inference adapter returns deterministic sample detections; it is not real model inference.
- Devices, task/resource records, and command history are in memory and disappear on restart. MQTT delivery is QoS 1; command IDs are deduplicated in process only.
- MQTT credentials/TLS, authentication, persistent storage, SCADA configuration APIs, and external Member B/C integrations are not wired yet.
- The public SSE endpoint belongs to A in this proposal. The B-to-A callback/polling contract still needs Member B's confirmation.

## Proposed next increments

1. Confirm this contract with B, C, and D and reconcile the source requirements.
2. Add database-backed task/resource persistence and idempotency.
3. Add Member B's adapter behind the same task interface.
4. Confirm the MQTT topic and payload contract with C/D; then replace the in-memory simulator with the agreed deployment adapter.
5. Add authentication and SCADA configuration persistence after the deployment and user model are confirmed.
