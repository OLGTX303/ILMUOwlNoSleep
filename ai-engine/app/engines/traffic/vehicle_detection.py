"""Rule-based simulated vehicle detection engine."""

import asyncio
import hashlib
import json
from pathlib import Path

from pydantic import BaseModel, Field

from app.core.config import get_settings
from app.schemas.detection import (
    BoundingBox,
    SimulatedObjectInput,
    VehicleDetectionItem,
    VehicleDetectionRequest,
    VehicleDetectionResponse,
)


class VehicleDetectionRules(BaseModel):
    """Schema for vehicle detection JSON rule configuration."""

    algorithm: str = "vehicle_detection"
    enabled: bool = True
    confidence_threshold: float = Field(default=0.55, ge=0.0, le=1.0)
    simulated_latency_ms: int = Field(default=20, ge=0)
    rules: dict[str, bool] = Field(default_factory=dict)


def load_vehicle_rules(rules_path: Path | None = None) -> VehicleDetectionRules:
    """Load vehicle detection rules from JSON configuration."""
    if rules_path is None:
        settings = get_settings()
        rules_path = settings.rules_dir / "vehicle_detection.json"

    if not rules_path.exists():
        raise FileNotFoundError(f"Vehicle detection rule file not found: {rules_path}")

    with rules_path.open("r", encoding="utf-8") as f:
        data = json.load(f)
    return VehicleDetectionRules.model_validate(data)


def compute_simulated_confidence(
    camera_id: str,
    frame_id: str,
    obj: SimulatedObjectInput,
    image_width: int,
    image_height: int,
) -> float:
    """Generate a deterministic simulated confidence score in [0.0, 1.0].

    Uses a SHA-256 seed over object/frame metadata plus bounding-box visibility
    so identical inputs always produce the exact same confidence score.
    """
    seed = f"{camera_id}:{frame_id}:{obj.object_id}:{obj.label.strip().lower()}".encode("utf-8")
    digest = hashlib.sha256(seed).digest()
    # Deterministic jitter in [0.00, 0.19]
    hash_offset = (digest[0] / 255.0) * 0.19

    # Visibility factor penalizes extremely tiny boxes while keeping normal boxes high
    frame_area = image_width * image_height
    box_area = obj.width * obj.height
    area_ratio = box_area / frame_area if frame_area > 0 else 0.0

    if obj.width < 15 or obj.height < 15 or area_ratio < 0.0005:
        base_score = 0.35
    else:
        base_score = 0.78

    confidence = min(0.99, max(0.0, base_score + hash_offset))
    return round(confidence, 2)


async def run_vehicle_detection(
    request: VehicleDetectionRequest,
    rules: VehicleDetectionRules | None = None,
) -> VehicleDetectionResponse:
    """Execute simulated vehicle detection against virtual camera object metadata."""
    active_rules = rules or load_vehicle_rules()

    if active_rules.simulated_latency_ms > 0:
        await asyncio.sleep(active_rules.simulated_latency_ms / 1000.0)

    if not active_rules.enabled:
        return VehicleDetectionResponse(
            status_code=200,
            message="Vehicle detection is disabled by rule configuration",
            target_count=0,
            results=[],
            execution_mode="simulated",
        )

    threshold = (
        request.confidence_threshold
        if request.confidence_threshold is not None
        else active_rules.confidence_threshold
    )

    enabled_labels = {
        label.strip().lower()
        for label, is_enabled in active_rules.rules.items()
        if is_enabled
    }

    detections: list[VehicleDetectionItem] = []
    for obj in request.objects:
        normalized_label = obj.label.strip().lower()
        if normalized_label not in enabled_labels:
            continue

        confidence = compute_simulated_confidence(
            camera_id=request.camera_id,
            frame_id=request.frame_id,
            obj=obj,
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
                label=normalized_label,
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
        message="Vehicle detection completed",
        target_count=len(detections),
        results=detections,
        execution_mode="simulated",
    )
