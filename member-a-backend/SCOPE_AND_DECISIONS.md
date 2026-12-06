# ILMU Platform Scope and Decisions

Status: working agreement between MeDocker Desktop - WSL not installed
Windows Subsystem for Linux (WSL) is not installed. Install it by running wsl --install in an administrative PowerShell, then select Restart (or restart your computer if the WSL installer asks you to). For more information, visit the Microsoft documentation.mber A and the project owner. It is not a customer-approved change request. Customer wording is retained as a requirement source; implementation interpretations are marked separately.

## Confirmed project direction

| Topic | Current decision | Effect on implementation |
|---|---|---|
| 3D engine | Unity3D vs Three.js is undecided. | Member A APIs use scenario, device, and camera IDs and do not depend on a rendering engine. |
| AI execution | Simulated inference is the current target. Real model training, conversion, and multi-framework inference are not in the planned Member A scope. | Use deterministic/rule-based adapters and label every result `execution_mode: simulated`. |
| Teaching platform hardware scope | Virtual hardware, sensor/actuator simulation, wireless protocol simulation, MQTT messaging, and digital-twin integration are core online-teaching deliverables. Physical boards, real sensors, and on-site equipment demonstration are excluded. | Implement functional software simulations and end-to-end simulated device messaging. Clearly label simulated data; do not imply physical device control. |

## Customer requirements mapped to owners

| Customer requirement | Primary owner | Member A work |
|---|---|---|
| FastAPI web microservice backend and JavaScript-based platform integration | A | Build versioned HTTP APIs and service boundaries. |
| 30+ algorithm entries, 30+ model entries, 10+ hardware modules, 30+ application cases; source code availability | Shared / A for backend catalog | Build catalog and metadata/upload interfaces. Current interpretation: simulated catalog entries and runnable examples, not 30 real trained model weights. Confirm that interpretation before claiming acceptance. |
| Multi-user access and concurrent scheduling of at least 6 algorithms and 6 models | A | Implement async task queue, concurrency limits, per-resource tracking, and user/session isolation. Exact meaning of simultaneous algorithm/model counts needs acceptance clarification. |
| Online upload/editing and domain/routing assignment | A + D | A owns APIs, metadata, validation, and persistence; D owns user-facing screens. |
| Simulated CPU/NPU load metrics and idle-time resource reclamation | A | Generate clearly labeled synthetic metrics and reclaim simulated slots after configured idle timeout. No claim of physical GPU/NPU slicing. |
| Lightweight invocation by algorithm name and camera ID | A + B | Resolve a registered algorithm and camera, enqueue a simulated task, return task ID and stream URL. |
| Virtual device simulation with rules, file playback, and custom functions | A + C | A provides device registry, simulation adapters, ingestion, and persistence; C owns scene-coupled behavior. Avoid duplicate sensor value generation. |
| At least 6 simulated wireless protocols, device types, IEEE addresses, and topologies | A | Represent protocols and network links as simulation metadata and events. |
| MQTT bidirectional telemetry and control; HTTP historical query | A + C | A owns broker integration, canonical topics, telemetry persistence, command lifecycle and history APIs; C owns scene-side publish/subscribe behavior. |
| Zero-dependency AI simulation, unified JSON, SSE and Ajax APIs, rule/parameter editor | B for simulation logic; A for API/gateway; D for editor UI | A owns task orchestration, public result schema, SSE relay, and persistence. B owns rule outputs; D owns editing UI. |
| Unity virtual cameras and four 3D domains | C | A accepts engine-neutral camera metadata/frame references and device IDs. Engine remains a team decision. |
| Admin portal, drag-and-drop configuration, topology view, dashboards and scenario pages | D | A exposes catalog, telemetry, task, command, topology, and SCADA configuration APIs. |
| Virtual hardware simulation, sensors/actuators, simulated wireless protocols, MQTT, and online teaching interaction | A + C | Core software deliverable; A implements virtual device services, protocol/network simulation, MQTT messaging, and persistence; C implements the digital-twin scene and scene-coupled behavior. |
| Physical Cortex-M4/RT-Thread board and equipment demonstration | Customer document / procurement scope | Excluded from the online software teaching platform scope. |

## Important conflicts and acceptance questions

1. The customer document both describes zero-dependency simulated AI and lists real inference frameworks, model training, quantization, and conversion. Current project direction is simulation. Do not claim real model lifecycle support.
2. The customer document specifies Unity3D repeatedly, while the team has discussed Three.js. Backend work remains engine-neutral; C/team must resolve the scene engine and whether any customer approval is needed.
3. Library counts include models and source code. Current interpretation treats model entries as simulated catalog entries, not trained weights. Confirm before final acceptance.
4. Response-time targets under 1 second need a defined environment, payload, concurrency, and measurement method before they can be treated as an acceptance test.
5. Base64 video over EventSource needs a concrete frame/event protocol, frame rate, and payload limit. The backend should initially stream metadata/results and use frame references until agreed otherwise.
6. “At least 6 algorithms and 6 models simultaneously” needs clarification: whether that means six of each active at once, six total jobs, or six algorithm/model pairs.

## Member A implementation sequence

1. Foundation: API configuration, health, common schemas, resource registry, in-memory development mode.
2. AI orchestration: algorithm/camera invocation, task queue, task status, SSE and deterministic simulation adapter.
3. Resource scheduler: per-resource concurrency, simulated CPU/NPU metrics, timeout and idle reclamation.
4. Virtual hardware: device/capability registry, protocol/network simulation, sensor rules/file playback/custom functions. The first in-memory catalog, sample telemetry/control endpoints, six protocol profiles, and seeded star topologies are present; file playback, richer network behavior, and persistence remain to be implemented.
5. MQTT and telemetry: telemetry ingestion, command dispatch, acknowledgments, time-series persistence, HTTP history query.
6. Catalog and SCADA APIs: algorithm/model/hardware/application metadata, upload/editing metadata, configuration persistence.
7. Integration: B AI adapter, C scene adapter, D dashboard/SCADA contracts; replace development adapters only when owners confirm their interfaces.

## Implementation guardrails

- Label synthetic values and outputs as simulated.
- Keep engine-specific and vendor-specific code behind adapters.
- Virtual hardware and network simulation are required teaching features; only physical boards and real equipment are excluded.
- Do not describe simulated resource slicing as physical GPU/NPU slicing.
- Keep client-facing API schemas stable while internal adapters change.
- Treat counts and performance targets as acceptance requirements to demonstrate, not as completed capabilities until implemented and measured.
