"""Automated tests for the simulated traffic sign recognition API."""

import json
from pathlib import Path

from fastapi.testclient import TestClient

from app.core.config import get_settings
from app.main import app

client = TestClient(app)

ENDPOINT = "/v1/inference/traffic-sign-recognition"


def _base_payload(objects: list[dict] | None = None) -> dict:
    return {
        "camera_id": "road-camera-01",
        "frame_id": "frame-001",
        "image_width": 1280,
        "image_height": 720,
        "objects": objects if objects is not None else [],
    }


def _sign(object_id: str, label: str, x: int = 100, y: int = 100, size: int = 60) -> dict:
    return {
        "object_id": object_id,
        "label": label,
        "x": x,
        "y": y,
        "width": size,
        "height": size,
    }


def test_recognize_single_stop_sign_and_standardized_response() -> None:
    payload = _base_payload([_sign("sign-001", "stop")])
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200

    body = response.json()
    assert body["status_code"] == 200
    assert body["message"] == "Traffic sign recognition completed"
    assert body["target_count"] == 1
    assert body["execution_mode"] == "simulated"
    assert len(body["results"]) == 1

    item = body["results"][0]
    assert item["object_id"] == "sign-001"
    assert item["label"] == "stop"
    assert 0.0 <= item["confidence"] <= 1.0
    assert item["bbox"] == {"x": 100.0, "y": 100.0, "width": 60.0, "height": 60.0}

    # Determinism check: identical input yields identical confidence
    repeat_response = client.post(ENDPOINT, json=payload)
    assert repeat_response.status_code == 200
    assert repeat_response.json() == body


def test_recognize_all_supported_sign_categories() -> None:
    labels = [
        "stop",
        "yield",
        "speed_limit",
        "no_entry",
        "pedestrian_crossing",
        "traffic_light",
    ]
    payload = _base_payload(
        [_sign(f"sign-{label}", label, x=100 + idx * 150) for idx, label in enumerate(labels)]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 6
    assert [item["label"] for item in body["results"]] == labels


def test_recognize_multiple_mixed_signs() -> None:
    payload = _base_payload(
        [
            _sign("sign-001", "stop", x=100, y=100),
            _sign("sign-002", "speed_limit", x=300, y=150),
            _sign("sign-003", "yield", x=500, y=120),
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 3
    assert [item["label"] for item in body["results"]] == ["stop", "speed_limit", "yield"]


def test_unknown_sign_rejected() -> None:
    payload = _base_payload(
        [
            _sign("sign-001", "stop"),
            _sign("sign-999", "u_turn"),
            _sign("sign-998", "animal_crossing"),
            _sign("sign-997", "random_billboard"),
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert body["results"][0]["object_id"] == "sign-001"


def test_excludes_vehicle_and_pedestrian_objects() -> None:
    payload = _base_payload(
        [
            _sign("sign-001", "stop"),
            {"object_id": "v1", "label": "car", "x": 100, "y": 150, "width": 200, "height": 120},
            {"object_id": "p1", "label": "person", "x": 700, "y": 200, "width": 60, "height": 150},
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert body["results"][0]["object_id"] == "sign-001"


def test_confidence_threshold_filtering() -> None:
    # A tiny 10x10 box receives a low simulated score (~0.35-0.54) and fails threshold 0.55,
    # while a normal sign passes.
    payload = _base_payload(
        [
            _sign("tiny-sign", "stop", size=10),
            _sign("normal-sign", "stop", size=60),
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert body["results"][0]["object_id"] == "normal-sign"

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
    assert body["message"] == "Traffic sign recognition completed"
    assert body["target_count"] == 0
    assert body["results"] == []
    assert body["execution_mode"] == "simulated"


def test_target_count_matches_results_length() -> None:
    payload = _base_payload(
        [
            _sign("sign-001", "stop"),
            _sign("sign-002", "yield"),
            _sign("sign-999", "unknown_sign_type"),
            _sign("sign-003", "no_entry"),
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == len(body["results"]) == 3


def test_response_structure_keys() -> None:
    payload = _base_payload([_sign("sign-001", "traffic_light")])
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200

    body = response.json()
    assert set(body.keys()) == {
        "status_code",
        "message",
        "target_count",
        "results",
        "execution_mode",
    }
    item = body["results"][0]
    assert set(item.keys()) == {"object_id", "label", "confidence", "bbox"}
    assert set(item["bbox"].keys()) == {"x", "y", "width", "height"}


def test_invalid_request_validation() -> None:
    # Missing required field: camera_id
    missing_camera = _base_payload([_sign("sign-001", "stop")])
    del missing_camera["camera_id"]
    assert client.post(ENDPOINT, json=missing_camera).status_code == 422

    # Invalid image dimensions
    bad_dimensions = _base_payload([_sign("sign-001", "stop")])
    bad_dimensions["image_width"] = 0
    assert client.post(ENDPOINT, json=bad_dimensions).status_code == 422

    # Invalid bounding box dimensions
    invalid_width = _base_payload(
        [{"object_id": "sign-001", "label": "stop", "x": 100, "y": 100, "width": 0, "height": 60}]
    )
    assert client.post(ENDPOINT, json=invalid_width).status_code == 422

    negative_y = _base_payload(
        [{"object_id": "sign-001", "label": "stop", "x": 100, "y": -10, "width": 60, "height": 60}]
    )
    assert client.post(ENDPOINT, json=negative_y).status_code == 422

    # Object anchored outside the declared frame
    outside_frame = _base_payload(
        [{"object_id": "sign-001", "label": "stop", "x": 1500, "y": 100, "width": 60, "height": 60}]
    )
    assert client.post(ENDPOINT, json=outside_frame).status_code == 422

    # Confidence threshold out of range
    bad_threshold = _base_payload([_sign("sign-001", "stop")])
    bad_threshold["confidence_threshold"] = 1.5
    assert client.post(ENDPOINT, json=bad_threshold).status_code == 422


def test_rule_configuration_used_by_engine(tmp_path: Path, monkeypatch) -> None:
    # Disabling the "speed_limit" category in the rules file must remove it from detections.
    custom_rules = {
        "algorithm": "traffic_sign_recognition",
        "enabled": True,
        "confidence_threshold": 0.55,
        "simulated_latency_ms": 0,
        "rules": {
            "stop": True,
            "yield": True,
            "speed_limit": False,
            "no_entry": True,
            "pedestrian_crossing": True,
            "traffic_light": True,
        },
    }
    rules_file = tmp_path / "traffic_sign_recognition.json"
    rules_file.write_text(json.dumps(custom_rules), encoding="utf-8")

    settings = get_settings()
    monkeypatch.setattr(settings, "rules_dir", tmp_path)

    payload = _base_payload(
        [
            _sign("sign-001", "stop"),
            _sign("sign-002", "speed_limit"),
            _sign("sign-003", "yield"),
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 2
    assert [item["label"] for item in body["results"]] == ["stop", "yield"]


def test_disabled_engine_returns_empty_results(tmp_path: Path, monkeypatch) -> None:
    custom_rules = {
        "algorithm": "traffic_sign_recognition",
        "enabled": False,
        "confidence_threshold": 0.55,
        "simulated_latency_ms": 0,
        "rules": {
            "stop": True,
            "yield": True,
            "speed_limit": True,
            "no_entry": True,
            "pedestrian_crossing": True,
            "traffic_light": True,
        },
    }
    rules_file = tmp_path / "traffic_sign_recognition.json"
    rules_file.write_text(json.dumps(custom_rules), encoding="utf-8")

    settings = get_settings()
    monkeypatch.setattr(settings, "rules_dir", tmp_path)

    payload = _base_payload([_sign("sign-001", "stop")])
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["message"] == "Traffic sign recognition is disabled by rule configuration"
    assert body["target_count"] == 0
    assert body["results"] == []
    assert body["execution_mode"] == "simulated"
