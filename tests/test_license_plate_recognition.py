"""Automated tests for the simulated license plate recognition API."""

import json
from pathlib import Path

from fastapi.testclient import TestClient

from app.core.config import get_settings
from app.main import app

client = TestClient(app)

ENDPOINT = "/v1/inference/license-plate-recognition"


def _base_payload(objects: list[dict] | None = None) -> dict:
    return {
        "camera_id": "gate-camera-01",
        "frame_id": "frame-001",
        "image_width": 1280,
        "image_height": 720,
        "objects": objects if objects is not None else [],
    }


def _plate(
    object_id: str,
    plate_text: str,
    label: str = "license_plate",
    x: int = 400,
    y: int = 300,
) -> dict:
    return {
        "object_id": object_id,
        "label": label,
        "x": x,
        "y": y,
        "width": 120,
        "height": 40,
        "plate_text": plate_text,
    }


def test_recognize_single_plate_and_standardized_response() -> None:
    payload = _base_payload([_plate("plate-001", "B 1234 CD")])
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200

    body = response.json()
    assert body["status_code"] == 200
    assert body["message"] == "License plate recognition completed"
    assert body["target_count"] == 1
    assert body["execution_mode"] == "simulated"
    assert len(body["results"]) == 1

    item = body["results"][0]
    assert item["object_id"] == "plate-001"
    assert item["label"] == "B 1234 CD"
    assert 0.0 <= item["confidence"] <= 1.0
    assert item["bbox"] == {"x": 400.0, "y": 300.0, "width": 120.0, "height": 40.0}

    # Determinism check: identical input yields identical response
    repeat_response = client.post(ENDPOINT, json=payload)
    assert repeat_response.status_code == 200
    assert repeat_response.json() == body


def test_recognize_multiple_plates() -> None:
    payload = _base_payload(
        [
            _plate("plate-001", "B 1234 CD"),
            _plate("plate-002", "AB-567-EF", x=200, y=100),
            _plate("plate-003", "GH 89 JK", x=800, y=500),
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 3
    assert [item["label"] for item in body["results"]] == [
        "B 1234 CD",
        "AB-567-EF",
        "GH 89 JK",
    ]


def test_text_normalization_uppercase_and_whitespace() -> None:
    payload = _base_payload([_plate("plate-001", "  b   1234  cd ")])
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    # Lowercase input is uppercased and whitespace runs collapse to single spaces
    assert body["results"][0]["label"] == "B 1234 CD"


def test_confidence_threshold_filtering() -> None:
    # A tiny 10x10 box receives a low simulated score (~0.35-0.54) and fails threshold 0.55,
    # while a normal plate passes.
    tiny_plate = _plate("tiny-plate", "B 1234 CD")
    tiny_plate["width"] = 10
    tiny_plate["height"] = 10
    payload = _base_payload([tiny_plate, _plate("normal-plate", "B 1234 CD")])
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert body["results"][0]["object_id"] == "normal-plate"

    # Raising threshold via request override to 1.0 filters out all detections
    payload["confidence_threshold"] = 1.0
    strict_response = client.post(ENDPOINT, json=payload)
    assert strict_response.status_code == 200
    assert strict_response.json()["target_count"] == 0
    assert strict_response.json()["results"] == []


def test_invalid_plate_text_excluded() -> None:
    payload = _base_payload(
        [
            _plate("plate-001", "B 1234 CD"),
            _plate("plate-100", "AB"),  # too short (below min_length)
            _plate("plate-101", "TOOLONGPLATETEXT123"),  # too long (above max_length)
            _plate("plate-102", "B 12?4 CD"),  # unsupported character
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert body["results"][0]["object_id"] == "plate-001"


def test_non_plate_label_excluded() -> None:
    payload = _base_payload(
        [
            _plate("plate-001", "B 1234 CD"),
            _plate("obj-999", "B 1234 CD", label="car"),
            _plate("obj-998", "B 1234 CD", label="person"),
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 1
    assert body["results"][0]["object_id"] == "plate-001"


def test_empty_object_list() -> None:
    response = client.post(ENDPOINT, json=_base_payload([]))
    assert response.status_code == 200
    body = response.json()
    assert body["status_code"] == 200
    assert body["message"] == "License plate recognition completed"
    assert body["target_count"] == 0
    assert body["results"] == []
    assert body["execution_mode"] == "simulated"


def test_target_count_matches_results_length() -> None:
    payload = _base_payload(
        [
            _plate("plate-001", "B 1234 CD"),
            _plate("plate-002", "AB-567-EF", x=200, y=100),
            _plate("plate-100", "AB"),  # invalid, excluded
            _plate("obj-999", "B 1234 CD", label="car"),  # wrong label, excluded
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == len(body["results"]) == 2


def test_response_structure_keys() -> None:
    payload = _base_payload([_plate("plate-001", "B 1234 CD")])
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
    missing_camera = _base_payload([_plate("plate-001", "B 1234 CD")])
    del missing_camera["camera_id"]
    assert client.post(ENDPOINT, json=missing_camera).status_code == 422

    # Missing plate_text on the object
    missing_text = _base_payload(
        [
            {
                "object_id": "plate-001",
                "label": "license_plate",
                "x": 400,
                "y": 300,
                "width": 120,
                "height": 40,
            }
        ]
    )
    assert client.post(ENDPOINT, json=missing_text).status_code == 422

    # Empty plate text
    assert client.post(ENDPOINT, json=_base_payload([_plate("plate-001", "")])).status_code == 422

    # Invalid bounding box dimensions
    invalid_width = _base_payload(
        [
            {
                "object_id": "plate-001",
                "label": "license_plate",
                "x": 400,
                "y": 300,
                "width": 0,
                "height": 40,
                "plate_text": "B 1234 CD",
            }
        ]
    )
    assert client.post(ENDPOINT, json=invalid_width).status_code == 422

    # Object anchored outside the declared frame
    outside_frame = _plate("plate-001", "B 1234 CD")
    outside_frame["x"] = 1500
    assert client.post(ENDPOINT, json=_base_payload([outside_frame])).status_code == 422

    # Confidence threshold out of range
    bad_threshold = _base_payload([_plate("plate-001", "B 1234 CD")])
    bad_threshold["confidence_threshold"] = 1.5
    assert client.post(ENDPOINT, json=bad_threshold).status_code == 422

    # Unknown extra field is rejected (schema strictness)
    extra_field = _plate("plate-001", "B 1234 CD")
    extra_field["ocr_score"] = 0.9
    assert client.post(ENDPOINT, json=_base_payload([extra_field])).status_code == 422


def test_engine_disabled_behavior(tmp_path: Path, monkeypatch) -> None:
    custom_rules = {
        "algorithm": "license_plate_recognition",
        "enabled": False,
        "confidence_threshold": 0.55,
        "simulated_latency_ms": 0,
        "plate_text": {
            "required_label": "license_plate",
            "min_length": 4,
            "max_length": 15,
            "allowed_characters_regex": "A-Z0-9- ",
        },
    }
    rules_file = tmp_path / "license_plate_recognition.json"
    rules_file.write_text(json.dumps(custom_rules), encoding="utf-8")

    settings = get_settings()
    monkeypatch.setattr(settings, "rules_dir", tmp_path)

    payload = _base_payload([_plate("plate-001", "B 1234 CD")])
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["message"] == "License plate recognition is disabled by rule configuration"
    assert body["target_count"] == 0
    assert body["results"] == []
    assert body["execution_mode"] == "simulated"


def test_configuration_behavior(tmp_path: Path, monkeypatch) -> None:
    # Relaxing plate rules (min_length 2, extra allowed chars) lets previously
    # invalid plates through; strict required_label filters wrong labels.
    custom_rules = {
        "algorithm": "license_plate_recognition",
        "enabled": True,
        "confidence_threshold": 0.55,
        "simulated_latency_ms": 0,
        "plate_text": {
            "required_label": "licence_plate",
            "min_length": 2,
            "max_length": 20,
            "allowed_characters_regex": "A-Z0-9- .",
        },
    }
    rules_file = tmp_path / "license_plate_recognition.json"
    rules_file.write_text(json.dumps(custom_rules), encoding="utf-8")

    settings = get_settings()
    monkeypatch.setattr(settings, "rules_dir", tmp_path)

    payload = _base_payload(
        [
            _plate("plate-001", "AB", label="licence_plate"),  # now valid: min_length 2
            _plate("plate-002", "AB.CD 12", label="licence_plate"),  # now valid: dot allowed
            _plate("plate-003", "AB?CD", label="licence_plate"),  # still invalid: '?' not allowed
            _plate(
                "plate-004", "B 1234 CD", label="license_plate"
            ),  # filtered: label mismatch vs required_label
        ]
    )
    response = client.post(ENDPOINT, json=payload)
    assert response.status_code == 200
    body = response.json()
    assert body["target_count"] == 2
    assert [item["object_id"] for item in body["results"]] == ["plate-001", "plate-002"]
    assert [item["label"] for item in body["results"]] == ["AB", "AB.CD 12"]
