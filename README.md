# Member B — Simulated AI Engine, Event Streaming & Rule Libraries

Internal FastAPI service for **Member B** of the *AI Vision, Voice & Edge Computing Teaching Platform*.

> **Simulation Notice:** All inference outputs produced by this service are lightweight, deterministic, rule-based simulations (`"execution_mode": "simulated"`), designed for teaching and demo purposes—not real deep-learning or computer-vision inference.

## Ownership Boundary

- **Member B (this repo):** Simulated AI algorithms, standardized JSON outputs, and JSON-backed rule configurations.
- **Member A:** Public REST/SSE gateway (`http://localhost:8000`), MQTT broker, database persistence, resource registry, and scheduler.
- **Member C:** Unity3D digital twin scenes, virtual cameras, and virtual sensors/actuators.
- **Member D:** Frontend, SCADA configuration UI, dashboards, and bounding-box viewport overlays.

## Local Setup (Windows PowerShell)

```powershell
# 1. Create and activate virtual environment
python -m venv .venv
.venv\Scripts\Activate.ps1

# 2. Install dependencies
pip install -r requirements.txt

# 3. Copy environment template
Copy-Item .env.example .env

# 4. Run the development server on port 8001
uvicorn app.main:app --host 0.0.0.0 --port 8001 --reload
```

Open Swagger/OpenAPI docs at: `http://localhost:8001/docs`

## Vehicle Detection Simulation

`POST /v1/inference/vehicle-detection` simulates vehicle detection using virtual camera object metadata and rules configured in `app/config/rules/vehicle_detection.json`.

- **Supported categories (configurable):** `car`, `motorcycle`, `bus`, `truck`
- **Coordinate convention:** 2D pixel coordinates relative to the top-left corner `(0, 0)` of the camera frame (`x` rightward, `y` downward, `width` and `height` in pixels).

### Example Request

```json
{
  "camera_id": "parking-camera-01",
  "frame_id": "frame-001",
  "image_width": 1280,
  "image_height": 720,
  "objects": [
    {
      "object_id": "vehicle-001",
      "label": "car",
      "x": 100,
      "y": 150,
      "width": 200,
      "height": 120
    },
    {
      "object_id": "vehicle-002",
      "label": "motorcycle",
      "x": 400,
      "y": 200,
      "width": 100,
      "height": 80
    },
    {
      "object_id": "person-001",
      "label": "person",
      "x": 700,
      "y": 200,
      "width": 60,
      "height": 150
    }
  ]
}
```

### Example Response

```json
{
  "status_code": 200,
  "message": "Vehicle detection completed",
  "target_count": 2,
  "results": [
    {
      "object_id": "vehicle-001",
      "label": "car",
      "confidence": 0.91,
      "bbox": {
        "x": 100.0,
        "y": 150.0,
        "width": 200.0,
        "height": 120.0
      }
    },
    {
      "object_id": "vehicle-002",
      "label": "motorcycle",
      "confidence": 0.85,
      "bbox": {
        "x": 400.0,
        "y": 200.0,
        "width": 100.0,
        "height": 80.0
      }
    }
  ],
  "execution_mode": "simulated"
}
```

## Pedestrian Detection Simulation

`POST /v1/inference/pedestrian-detection` simulates pedestrian detection using virtual camera object metadata and rules configured in `app/config/rules/pedestrian_detection.json`.

- **Supported labels (configurable):** `person`, `pedestrian`
- **Excluded:** vehicles and all other unrelated objects
- Uses the same request/response structure, deterministic confidence simulation, and configurable confidence threshold as vehicle detection.

### Example Request

```json
{
  "camera_id": "parking-camera-01",
  "frame_id": "frame-001",
  "image_width": 1280,
  "image_height": 720,
  "objects": [
    {
      "object_id": "person-001",
      "label": "person",
      "x": 700,
      "y": 200,
      "width": 60,
      "height": 150
    },
    {
      "object_id": "vehicle-001",
      "label": "car",
      "x": 100,
      "y": 150,
      "width": 200,
      "height": 120
    }
  ]
}
```

The vehicle is excluded; only the person is returned, with `target_count` set to the number of detections and `execution_mode` set to `"simulated"`.

## Running Tests

```powershell
pytest -v
```

## Endpoints

| Method | Path | Purpose |
| --- | --- | --- |
| `GET` | `/` | Service metadata and default `execution_mode` |
| `GET` | `/health/live` | Process liveness check |
| `GET` | `/health/ready` | Service readiness check |
| `POST` | `/v1/inference/vehicle-detection` | Simulated vehicle detection |
| `POST` | `/v1/inference/pedestrian-detection` | Simulated pedestrian detection |
| `GET` | `/docs` | Interactive Swagger UI |
