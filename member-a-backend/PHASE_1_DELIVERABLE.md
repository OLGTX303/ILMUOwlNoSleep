# Member A Backend — Phase 1 Deliverable

**Version:** v0.1 interim delivery  
**Status:** Phase result for teammate review; not the final acceptance delivery.

## Included in this phase

- FastAPI backend foundation, health endpoints, resource catalog, and simulated AI task lifecycle.
- Virtual sensors and actuators with simulated telemetry and controls.
- Six simulated wireless protocol profiles and seeded virtual network topologies.
- Local Mosquitto development broker configuration and Docker Compose file.
- MQTT telemetry publication and actuator command → virtual simulator → acknowledgment/state roundtrip.
- Team interface agreement draft and customer-scope mapping.

## Manual check completed

- API health returned `ready`.
- API and virtual-device simulator both connected to the local broker at `127.0.0.1:1883`.
- A simulated temperature/humidity telemetry event was published successfully.
- A virtual fan command completed through MQTT; the acknowledgment reported the fan state as on at 40% speed.

All checks used simulated devices and data; no physical equipment was controlled.

## Not included yet

- Database persistence and HTTP historical time-series queries.
- Full multi-user resource scheduling, quotas, and idle resource reclamation.
- Complete 30+ algorithm/model/application catalogs and upload/edit APIs.
- Authentication, production broker security, SCADA configuration persistence, and final Member B/C/D integration.
- Final UI framework or 3D engine choice; backend interfaces remain engine-neutral.

## Local start

1. Start Docker Desktop.
2. From this folder, run `docker compose up -d mqtt`.
3. Create/activate a Python 3.11+ virtual environment and install with `python -m pip install -e .`.
4. Start the API with `uvicorn app.main:app --reload`.
5. Open `http://127.0.0.1:8000/docs`.

The included Mosquitto configuration is for local development only and allows anonymous connections bound to localhost.
