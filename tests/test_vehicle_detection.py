"""Automated tests for the simulated vehicle detection API."""

import json
from pathlib import Path

from fastapi.testclient import TestClient

from app.core.config import get_settings
from app.main import app

client = TestClient(app)

ENDPOINT = "/v1/inference/vehicle-detection"


def _base_payload(objects: list[dict] | None = None) -> dict:
    return {
        "camera_id": "parking-camera-01",
        "frame_id": "frame-001",
        "image_width": 1280,
        "image_height": 720,
        "objects": objects if objects is not None else [],
    }


def test_detect_single_car_and_standardized_response() -> None:
    payload = _base_payload(
        [
            {
                "object_id": "vehicle-001",
                "label": "car",
                "x": 100,
                "y": 150,
                "width": 200,
                "height": 120,
            }
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200

    body = response.json()
    assert body["status_code"] == 200
    assert body["message"] == "Vehicle detection completed"
    assert body["target_count"] == 1
    assert body["execution_mode"] == "simulated"
    assert len(body["results"]) == 1

    item = body["results"][0]
    assert item["object_id"] == "vehicle-001"
    assert item["label"] == "car"
    assert 0.0 <= item["confidence"] <= 1.0
    assert item["bbox"] == {"x": 100.0, "y": 150.0, "width": 200.0, "height": 120.0}

    # Determinism check: identical input yields identical confidence
    repeat_response = client.post(ENDPOINT, json=payload)
    assert repeat_response.status_code == 200
    assert repeat_response.json() == body


def test_detect_multiple_vehicle_types() -> None:
    payload = _base_payload(
        [
            {"object_id": "v1", "label": "car", "x": 50, "y": 100, "width": 180, "height": 110},
            {"object_id": "v2", "label": "motorcycle", "x": 300, "y": 200, "width": 80, "height": 70},
            {"object_id": "v3", "label": "bus", "x": 500, "y": 120, "width": 320, "height": 180},
            {"object_id": "v4", "label": "truck", "x": 900, "y": 140, "width": 280, "height": 170},
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 4
    assert [item["label"] for item in body["results"]] == ["car", "motorcycle", "bus", "truck"]


def test_excludes_non_vehicle_objects() -> None:
    payload = _base_payload(
        [
            {"object_id": "v1", "label": "car", "x": 100, "y": 150, "width": 200, "height": 120},
            {"object_id": "p1", "label": "person", "x": 700, "y": 200, "width": 60, "height": 150},
            {"object_id": "t1", "label": "traffic_light", "x": 50, "y": 20, "width": 30, "height": 80},
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert len(body["results"]) == 1
    assert body["results"][0]["object_id"] == "v1"


def test_excludes_disabled_vehicle_category(tmp_path: Path, monkeypatch) -> None:
    custom_rules = {
        "algorithm": "vehicle_detection",
        "enabled": True,
        "confidence_threshold": 0.55,
        "simulated_latency_ms": 0,
        "rules": {
            "car": True,
            "motorcycle": False,
            "bus": True,
            "truck": True,
        },
    }
    rules_file = tmp_path / "vehicle_detection.json"
    rules_file.write_text(json.dumps(custom_rules), encoding="utf-8")

    settings = get_settings()
    monkeypatch.setattr(settings, "rules_dir", tmp_path)

    payload = _base_payload(
        [
            {"object_id": "v1", "label": "car", "x": 100, "y": 150, "width": 200, "height": 120},
            {"object_id": "v2", "label": "motorcycle", "x": 400, "y": 200, "width": 100, "height": 80},
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert [item["label"] for item in body["results"]] == ["car"]


def test_confidence_threshold_filtering() -> None:
    # A tiny 10x10 box receives a low simulated score (~0.35-0.54) and fails threshold 0.55,
    # while a high override threshold (0.99) filters normal detections unless score == 0.99.
    payload = _base_payload(
        [
            {"object_id": "tiny-car", "label": "car", "x": 10, "y": 10, "width": 10, "height": 10},
            {"object_id": "normal-car", "label": "car", "x": 100, "y": 150, "width": 200, "height": 120},
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert body["results"][0]["object_id"] == "normal-car"

    # Raising threshold via request override to 1.0 filters out all detections
    payload["confidence_threshold"] = 1.0
    strict_response = client.post(ENDPOINT, json=payload)
    assert strict_response.status_code == 200
    assert strict_response.json()["target_count"] == 0
    assert strict_response.json()["results"] == []


def test_empty_object_list() -> None:
    response = client.post(ENDPOINT, json=_base_payload([]))
    assert response.status_code == 200
    body = response.json()
    assert body["status_code"] == 200
    assert body["target_count"] == 0
    assert body["results"] == []
    assert body["execution_mode"] == "simulated"


def test_invalid_bounding_box_dimensions() -> None:
    invalid_width = _base_payload(
        [{"object_id": "v1", "label": "car", "x": 100, "y": 150, "width": 0, "height": 120}]
    )
    assert client.post(ENDPOINT, json=invalid_width).status_code == 422

    negative_x = _base_payload(
        [{"object_id": "v1", "label": "car", "x": -5, "y": 150, "width": 100, "height": 120}]
    )
    assert client.post(ENDPOINT, json=negative_x).status_code == 422

    outside_frame = _base_payload(
        [{"object_id": "v1", "label": "car", "x": 1300, "y": 150, "width": 100, "height": 120}]
    )
    assert client.post(ENDPOINT, json=outside_frame).status_code == 422


def test_invalid_image_dimensions() -> None:
    payload = {
        "camera_id": "parking-camera-01",
        "frame_id": "frame-001",
        "image_width": 0,
        "image_height": -720,
        "objects": [],
    }
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 422
