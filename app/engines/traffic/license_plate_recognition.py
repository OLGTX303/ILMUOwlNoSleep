"""Rule-based simulated license plate recognition engine.

Reuses the shared deterministic confidence simulation from the vehicle
detection engine. Plate text is normalized (uppercase, whitespace collapse)
and validated against generic, configurable rules (length bounds and allowed
characters) with no country-specific format assumptions.
"""

import asyncio
import json
import re
from pathlib import Path

from pydantic import BaseModel, Field

from app.core.config import get_settings
from app.engines.traffic.vehicle_detection import compute_simulated_confidence
from app.schemas.detection import (
    BoundingBox,
    LicensePlateObjectInput,
    LicensePlateRecognitionRequest,
    SimulatedObjectInput,
    VehicleDetectionItem,
    VehicleDetectionResponse,
)


class LicensePlateTextRules(BaseModel):
    """Generic, configurable plate text validation rules."""

    required_label: str = "license_plate"
    min_length: int = Field(default=4, ge=1)
    max_length: int = Field(default=15, ge=1)
    allowed_characters_regex: str = "A-Z0-9- "


class LicensePlateRecognitionRules(BaseModel):
    """Schema for license plate recognition JSON rule configuration."""

    algorithm: str = "license_plate_recognition"
    enabled: bool = True
    confidence_threshold: float = Field(default=0.55, ge=0.0, le=1.0)
    simulated_latency_ms: int = Field(default=20, ge=0)
    plate_text: LicensePlateTextRules = Field(default_factory=LicensePlateTextRules)


def load_license_plate_rules(rules_path: Path | None = None) -> LicensePlateRecognitionRules:
    """Load license plate recognition rules from JSON configuration."""
    if rules_path is None:
        settings = get_settings()
        rules_path = settings.rules_dir / "license_plate_recognition.json"

    if not rules_path.exists():
        raise FileNotFoundError(f"License plate recognition rule file not found: {rules_path}")

    with rules_path.open("r", encoding="utf-8") as f:
        data = json.load(f)
    return LicensePlateRecognitionRules.model_validate(data)


def normalize_plate_text(raw_text: str) -> str:
    """Normalize raw plate text: uppercase, collapse internal whitespace runs."""
    return " ".join(raw_text.strip().upper().split())


def is_valid_plate_text(
    normalized_text: str,
    plate_rules: LicensePlateTextRules,
) -> bool:
    """Validate normalized plate text against the generic configurable rules."""
    if not plate_rules.min_length <= len(normalized_text) <= plate_rules.max_length:
        return False
    return re.fullmatch(f"[{plate_rules.allowed_characters_regex}]+", normalized_text) is not None


async def run_license_plate_recognition(
    request: LicensePlateRecognitionRequest,
    rules: LicensePlateRecognitionRules | None = None,
) -> VehicleDetectionResponse:
    """Execute simulated license plate recognition on virtual camera plate objects."""
    active_rules = rules or load_license_plate_rules()

    if active_rules.simulated_latency_ms > 0:
        await asyncio.sleep(active_rules.simulated_latency_ms / 1000.0)

    if not active_rules.enabled:
        return VehicleDetectionResponse(
            status_code=200,
            message="License plate recognition is disabled by rule configuration",
            target_count=0,
            results=[],
            execution_mode="simulated",
        )

    threshold = (
        request.confidence_threshold
        if request.confidence_threshold is not None
        else active_rules.confidence_threshold
    )

    plate_rules = active_rules.plate_text
    required_label = plate_rules.required_label.strip().lower()

    detections: list[VehicleDetectionItem] = []
    for obj in request.objects:
        if obj.label.strip().lower() != required_label:
            continue

        normalized_text = normalize_plate_text(obj.plate_text)
        if not is_valid_plate_text(normalized_text, plate_rules):
            continue

        confidence_obj = SimulatedObjectInput(
            object_id=obj.object_id,
            label=normalized_text,
            x=obj.x,
            y=obj.y,
            width=obj.width,
            height=obj.height,
        )
        confidence = compute_simulated_confidence(
            camera_id=request.camera_id,
            frame_id=request.frame_id,
            obj=confidence_obj,
            image_width=request.image_width,
            image_height=request.image_height,
        )
        if confidence < threshold:
            continue

        clamped_width = min(obj.width, request.image_width - obj.x)
        clamped_height = min(obj.height, request.image_height - obj.y)

        detections.append(
            VehicleDetectionItem(
                object_id=obj.object_id,
                label=normalized_text,
                confidence=confidence,
                bbox=BoundingBox(
                    x=obj.x,
                    y=obj.y,
                    width=clamped_width,
                    height=clamped_height,
                ),
            )
        )

    return VehicleDetectionResponse(
        status_code=200,
        message="License plate recognition completed",
        target_count=len(detections),
        results=detections,
        execution_mode="simulated",
    )
