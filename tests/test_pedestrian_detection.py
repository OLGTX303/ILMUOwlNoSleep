"""Automated tests for the simulated pedestrian detection API."""

import json
from pathlib import Path

from fastapi.testclient import TestClient

from app.core.config import get_settings
from app.main import app

client = TestClient(app)

ENDPOINT = "/v1/inference/pedestrian-detection"


def _base_payload(objects: list[dict] | None = None) -> dict:
    return {
        "camera_id": "parking-camera-01",
        "frame_id": "frame-001",
        "image_width": 1280,
        "image_height": 720,
        "objects": objects if objects is not None else [],
    }


def test_detect_single_person_and_standardized_response() -> None:
    payload = _base_payload(
        [
            {
                "object_id": "person-001",
                "label": "person",
                "x": 700,
                "y": 200,
                "width": 60,
                "height": 150,
            }
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200

    body = response.json()
    assert body["status_code"] == 200
    assert body["message"] == "Pedestrian detection completed"
    assert body["target_count"] == 1
    assert body["execution_mode"] == "simulated"
    assert len(body["results"]) == 1

    item = body["results"][0]
    assert item["object_id"] == "person-001"
    assert item["label"] == "person"
    assert 0.0 <= item["confidence"] <= 1.0
    assert item["bbox"] == {"x": 700.0, "y": 200.0, "width": 60.0, "height": 150.0}

    # Determinism check: identical input yields identical confidence
    repeat_response = client.post(ENDPOINT, json=payload)
    assert repeat_response.status_code == 200
    assert repeat_response.json() == body


def test_detect_multiple_pedestrians() -> None:
    payload = _base_payload(
        [
            {"object_id": "p1", "label": "person", "x": 200, "y": 300, "width": 50, "height": 160},
            {"object_id": "p2", "label": "pedestrian", "x": 500, "y": 250, "width": 55, "height": 170},
            {"object_id": "p3", "label": "person", "x": 900, "y": 400, "width": 48, "height": 155},
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 3
    assert [item["label"] for item in body["results"]] == ["person", "pedestrian", "person"]


def test_excludes_vehicles() -> None:
    payload = _base_payload(
        [
            {"object_id": "p1", "label": "person", "x": 700, "y": 200, "width": 60, "height": 150},
            {"object_id": "v1", "label": "car", "x": 100, "y": 150, "width": 200, "height": 120},
            {"object_id": "v2", "label": "bus", "x": 400, "y": 100, "width": 300, "height": 180},
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert body["results"][0]["object_id"] == "p1"


def test_excludes_unrelated_objects() -> None:
    payload = _base_payload(
        [
            {"object_id": "p1", "label": "person", "x": 700, "y": 200, "width": 60, "height": 150},
            {"object_id": "d1", "label": "dog", "x": 300, "y": 500, "width": 80, "height": 60},
            {"object_id": "t1", "label": "traffic_light", "x": 50, "y": 20, "width": 30, "height": 80},
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert body["results"][0]["object_id"] == "p1"


def test_empty_object_list() -> None:
    response = client.post(ENDPOINT, json=_base_payload([]))
    assert response.status_code == 200
    body = response.json()
    assert body["status_code"] == 200
    assert body["target_count"] == 0
    assert body["results"] == []
    assert body["execution_mode"] == "simulated"


def test_confidence_threshold_filtering() -> None:
    # A tiny 10x10 box receives a low simulated score (~0.35-0.54) and fails threshold 0.55,
    # while a normal pedestrian passes.
    payload = _base_payload(
        [
            {"object_id": "tiny-person", "label": "person", "x": 10, "y": 10, "width": 10, "height": 10},
            {"object_id": "normal-person", "label": "person", "x": 700, "y": 200, "width": 60, "height": 150},
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert body["results"][0]["object_id"] == "normal-person"

    # Raising threshold via request override to 1.0 filters out all detections
    payload["confidence_threshold"] = 1.0
    strict_response = client.post(ENDPOINT, json=payload)
    assert strict_response.status_code == 200
    assert strict_response.json()["target_count"] == 0
    assert strict_response.json()["results"] == []


def test_target_count_matches_results_length() -> None:
    payload = _base_payload(
        [
            {"object_id": "p1", "label": "person", "x": 200, "y": 300, "width": 50, "height": 160},
            {"object_id": "v1", "label": "car", "x": 100, "y": 150, "width": 200, "height": 120},
            {"object_id": "p2", "label": "person", "x": 500, "y": 250, "width": 55, "height": 170},
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == len(body["results"]) == 2


def test_invalid_bounding_box_dimensions() -> None:
    invalid_width = _base_payload(
        [{"object_id": "p1", "label": "person", "x": 700, "y": 200, "width": 0, "height": 150}]
    )
    assert client.post(ENDPOINT, json=invalid_width).status_code == 422

    negative_y = _base_payload(
        [{"object_id": "p1", "label": "person", "x": 700, "y": -10, "width": 60, "height": 150}]
    )
    assert client.post(ENDPOINT, json=negative_y).status_code == 422

    outside_frame = _base_payload(
        [{"object_id": "p1", "label": "person", "x": 1500, "y": 200, "width": 60, "height": 150}]
    )
    assert client.post(ENDPOINT, json=outside_frame).status_code == 422


def test_rule_configuration_used_by_engine(tmp_path: Path, monkeypatch) -> None:
    # Disabling the "person" label in the rules file must remove it from detections.
    custom_rules = {
        "algorithm": "pedestrian_detection",
        "enabled": True,
        "confidence_threshold": 0.55,
        "simulated_latency_ms": 0,
        "rules": {
            "person": False,
            "pedestrian": True,
        },
    }
    rules_file = tmp_path / "pedestrian_detection.json"
    rules_file.write_text(json.dumps(custom_rules), encoding="utf-8")

    settings = get_settings()
    monkeypatch.setattr(settings, "rules_dir", tmp_path)

    payload = _base_payload(
        [
            {"object_id": "p1", "label": "person", "x": 200, "y": 300, "width": 50, "height": 160},
            {"object_id": "p2", "label": "pedestrian", "x": 500, "y": 250, "width": 55, "height": 170},
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert [item["label"] for item in body["results"]] == ["pedestrian"]
