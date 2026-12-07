# Member D — OWL AIoT Workspace

Phase 1 frontend foundation for the ILMUOwlNoSleep team. React, TypeScript, Vite, React Router and Lucide. Original CSS liquid-glass-inspired material; no external glass UI code or reference-image layout copied. OWL is a provisional name. Uses CSS blur/highlights rather than GPU refraction to keep future SCADA and Unity work lightweight.

## Run

```powershell
cd frontend
npm install
npm run dev
npm run build
```

Vite normally listens on http://127.0.0.1:5173. Copy .env.example to .env.local to change service targets. A is expected on port 8000 and B on port 8001. The dev proxy avoids browser CORS restrictions. For deployed builds, configure reverse proxies /backend and /ai-engine, or set VITE_* URLs and allow the frontend origin on the servers. Configure SPA history fallback.

## Current scope

- Shared responsive layout and nine navigation destinations, four scenario subroutes.
- Dashboard uses actual A/B health, devices, protocol, resource and MQTT requests; offline data is not fabricated.
- Typed REST clients and A task SSE helper. B coordinates are pixel-space; A task results are not normalized to B yet.
- Phase 2 implements Device Management; remaining modules are explicit placeholders. Settings reports build-time configuration.
- Unity integration, SCADA runtime, resource monitoring, persistence, authentication and camera streams are not implemented in Phase 1. React Flow/Recharts/Tailwind deferred until needed; current styles are plain CSS.
- No production deployment or branch merge.

## Development boundary

All new files belong to frontend/. A/B/C code is untouched. Do not treat sample or simulated data as actual hardware telemetry. The hackathon's ILMUcode requirement remains subject to official confirmation.

## Phase 2 — Dashboard & Devices

- Dashboard reads the actual device registry and type catalog, reports sensor/actuator totals, and links registry entries to their device details.
- Device Management loads the A registry, type definitions and MQTT status; refreshes every 5 seconds, filters by scenario/kind and searches names/IDs/types.
- Sensor simulation calls the backend and displays readings, publication status, raw telemetry JSON and a per-selection session trend. No database history is claimed.
- Actuator controls use the exact A action names and parameters (fan speed_pct, motor position_deg, RGB color, buzzer, relay, lock). Commands wait for completed/rejected/etc acknowledgments; no optimistic success. An unavailable service disables writes.

### Local integration environment (2026-12-07)

The original A branch ffc4b0d is checked out separately under D:/ILMUOwlNoSleep-runtime/member-a; the D branch does not merge or edit it. A portable Python 3.11 and venv live under D:/ILMUOwlNoSleep-runtime, not in system PATH. Because the existing Docker daemon was unavailable, a local-only Aedes MQTT development broker runs on 127.0.0.1:1883 (not the team's production broker). A runs at 127.0.0.1:8000; the frontend Vite proxy at 5173 forwards requests. B and C remain unconnected. To restart after closing services, use separate terminals:

```powershell
cd D:/ILMUOwlNoSleep-runtime/mqtt
node -e "const a=require('aedes')(); require('net').createServer(a.handle).listen(1883,'127.0.0.1')"
```

```powershell
cd D:/ILMUOwlNoSleep-runtime/member-a/member-a-backend
& D:/ILMUOwlNoSleep-runtime/a-venv/Scripts/python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8000
```

### Verified

- TypeScript and Vite production build passed.
- Actual A API: 17 devices, 11 sensors and 6 actuators; all 11 sensor telemetry publications reported success; commands for all 6 actuator types returned completed and expected states. Actuators restored to original state.
- Chrome headless UI smoke: dashboard counts, deep link, registry, sensor generation, trend chart, fan command/stop, search; 0 JS runtime exceptions.
- A currently uses in-memory data. Unity device IDs/metadata and A's registry are not reconciled. No physical hardware, Unity control or production deployment claimed.


## Phase 3 — Network Topology

- Typed A network protocol, topology, node, link and packet contracts. The interactive SVG graph uses the actual API topology; node inspection, protocol highlighting, zoom and device detail links are supported.
- Manual simulation and optional 2-second automatic simulation call the A network endpoint; packet direction, latency, RSSI, delivery state and synthetic IEEE address come from its response. Animations represent simulated packet direction only. Session trace retains up to 500 packets, trends up to 30 steps; CSV export supports current filters. Switching scenarios resets the session.
- All six wireless profiles are displayed from A's catalog. Actual seeded star topologies: smart-home 14 nodes/13 links, smart-parking 3/2, smart-sorting 3/2. Smart-traffic returns 404 because the current A registry has no seeded devices for it; the UI explicitly displays this limitation. Mesh/tree profiles are reference metadata only.
- Build and API contract checks passed. Chrome headless smoke verified topology, IEEE address, manual/automatic packet simulation, trend charts, protocol filtering, packet JSON, scenario switching and traffic empty state; zero JS runtime exceptions. Network simulation is not actual MQTT packet capture or real RF performance measurement.
- A/B/C source code unchanged; no branch merge or deployment.

## Phase 4 — AI Vision & Inference

- Independent Member B service checked out at commit 2633df9 in D:/ILMUOwlNoSleep-runtime/member-b; its Python environment is b-venv. Start it from that worktree with `& D:/ILMUOwlNoSleep-runtime/b-venv/Scripts/python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8001`. Vite forwards /ai-engine to port 8001. This supersedes the Phase 2 note that B was not connected.
- AI Vision page calls the three actual B endpoints for vehicle detection, pedestrian detection and traffic sign recognition. Supported labels and default threshold 0.55 correspond to B's rule files at this commit. Threshold overrides are sent in the request; the backend rule files are not modified.
- Three synthetic metadata fixtures (intersection, parking, empty), editable validated JSON metadata, original SVG camera preview, pixel-coordinate overlays using actual B results, selectable detection rows, confidence and browser round-trip measurements, request/response inspection, JSON export and 20-entry session history. Auto run repeats the selected frame every two seconds; it is not an SSE or video stream.
- Verified: B original pytest suite 32 passed (dependency deprecation warnings only); actual three inference endpoints, high threshold and empty frames through Vite proxy; Chrome UI smoke 12 checks including all three algorithms, bounding boxes, selection, threshold, validation, custom metadata, automatic inference, zero runtime exceptions; production build passed. Copy/export controls implemented but not independently tested.
- Limitations: only metadata-based simulated inference, no real camera footage, model training, real model accuracy, live Unity object adapter or B camera SSE endpoint. A task SSE is separate and reserved for task monitor integration. No A/B/C code modified, no merge, push or deployment.

## Phase 5 — Low-Code SCADA Studio

- React Flow (@xyflow/react) visual canvas with drag/drop or click-to-add palette, manual port connections, pan/zoom, minimap, fit view and node inspector. Five node kinds: sensor, AI, condition, actuator and display. Source → condition → true/false actuator; display nodes expose values in execution log. Each non-source node has one input; incompatible links, missing device bindings and invalid parameters are rejected. No arbitrary user code execution.
- Two editable templates (climate automation and vehicle detection alert), blank workflow, browser localStorage save/restore and JSON import/export. Workflow configurations are not yet persisted by a backend. Imported workflows require validation before execution.
- Browser runner reads A sensor state or generates A simulated telemetry, calls B inference using metadata fixtures, evaluates conditions, skips untaken branches, and optionally sends A commands after verifying the virtual MQTT simulator. Commands wait for completed acknowledgments. Dry run is default; it reads inputs but sends no actuator commands. Auto interval 5/10/30 seconds, non-overlapping runs, stops on error or page exit; a command already submitted can still complete. No server-side autonomous execution or physical/Unity control claimed.
- Verified production build with lazy-loaded SCADA chunk; Chrome smoke validated both branch outcomes, actual fan 40% and stop via A/MQTT, restoration to prior 43%, B vehicle count, dry run, local save/reload, invalid workflow rejection, add/delete, palette drop, manual mouse port connection and automatic repeated runs/stop. Zero JS runtime exceptions in successful runs. Import/export controls implemented but not separately tested. B fixtures are not live Unity camera metadata.
- A/B/C code unchanged; no branch merge, push or production deployment.

## Phase 6 — Digital Twin Dashboards

- Four independent scene dashboards and gallery, original static SVG schematics (not live Unity footage), device readings/controls, 2.5-second snapshot refresh, selectable numeric session trends (30 samples), camera metadata inspector and operation logs. A's middleware simulation mode uses actual registry data and MQTT acknowledgments; A and C device IDs and state are not silently mapped. A currently has 13 home devices, 2 parking, 2 sorting, and no traffic devices.
- Added `frontend/twin-bridge/`, a D-owned local FastAPI/Paho MQTT adapter for C's exact published scene index, telemetry, retained state, camera metadata and command acknowledgments. Development only: binds loopback, no browser CORS, checks origin on writes, requires fresh non-retained telemetry before commands, validates advertised parameter schema, uses unique command ID and expiry, tracks accepted/completed/rejected without fabricating success. Direct MQTT development route follows C's twin-agent README, not production A API. Not a replacement for A registry integration. Do not expose publicly without authentication/authorization and broker hardening.
- Start local bridge in a separate terminal: `cd D:/ILMUOwlNoSleep/frontend/twin-bridge`; `& D:/ILMUOwlNoSleep-runtime/a-venv/Scripts/python.exe -m uvicorn app:app --host 127.0.0.1 --port 8002`. Alternatively create an isolated venv and install requirements.txt. Default broker is 127.0.0.1:1883; configure TWIN_MQTT_HOST/PORT/USER/PASSWORD if needed. Vite proxies /twin-bridge; use same local origin on port 5173. Open C's matching Unity scene and connect it to the broker. Unity build and WebGL are not provided by D. Live camera metadata has no object boxes or image bytes; link to AI inference uses demo metadata only.
- Verified final production build, all four scenario routes, 13 home devices and sensor MQTT publication, trend from actual snapshots, virtual fan command and restore, C offline state, 0 JS runtime exceptions. Bridge is connected to the real local broker, all 4 scene endpoints respond; five isolated contract tests pass (mocked C messages and MQTT publish, not Unity runtime). No live C scene index received yet. No A/B/C source edited, no merge, push or deployment.

## Phase 7 — Resource Management

- Resource Library merges A's actual GET /api/v1/resources catalog (one simulated algorithm and one camera), 17 device-type profiles, B's three implemented rule-based inference endpoint definitions, and two local SCADA application templates. Sources are explicitly labeled; 24 entries at the current revision. Search, category filters, resource JSON inspection and navigation to associated modules are available. No trained model registry entries are exposed. No fake catalog entries, backend resource uploads, edits, deletions or JupyterLab integration.
- Task Monitor uses A's real asynchronous POST /api/v1/ai/tasks with either algorithm_name + camera_id or resource_id + JSON input; optional scenario and requested priority. A accepts priority but does not enforce resource scheduling. GET task snapshot and named SSE task.queued, task.progress, task.result listeners with cleanup, snapshot polling fallback, event replay and JSON export. LocalStorage remembers up to 30 tracked IDs, not a global queue or persistent server history. A's simulated detections are separate from B's inference. No cancellation endpoint.
- Service & Resource Monitor probes A, B, MQTT status through A, and local Unity bridge every 15 seconds; measures actual browser HTTP round-trip duration. This is not CPU/RAM/GPU/NPU utilization, real inference latency or a live Unity scene check. Missing utilization and scheduling metrics are explicitly marked unavailable.
- Verified: TypeScript and production build; Chrome smoke tests for 24 entries, hardware and algorithm filters, empty models, resource inspection, catalog-bound submission, both task request modes, actual three-event SSE sequence, invalid JSON rejection, reload persistence, event replay, four service probes and zero runtime exceptions. JSON download implemented but not separately tested. A/B/C source unchanged, no merge, push or deployment.
