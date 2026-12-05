"""Rule-based simulated traffic sign recognition engine.

Reuses the schemas and deterministic confidence simulation from the vehicle
detection engine; only the label rule set (traffic sign categories) differs.
"""

import asyncio
import json
from pathlib import Path

from app.core.config import get_settings
from app.engines.traffic.vehicle_detection import (
    VehicleDetectionRules,
    compute_simulated_confidence,
)
from app.schemas.detection import (
    BoundingBox,
    VehicleDetectionItem,
    VehicleDetectionRequest,
    VehicleDetectionResponse,
)


def load_traffic_sign_rules(rules_path: Path | None = None) -> VehicleDetectionRules:
    """Load traffic sign recognition rules from JSON configuration."""
    if rules_path is None:
        settings = get_settings()
        rules_path = settings.rules_dir / "traffic_sign_recognition.json"

    if not rules_path.exists():
        raise FileNotFoundError(f"Traffic sign recognition rule file not found: {rules_path}")

    with rules_path.open("r", encoding="utf-8") as f:
        data = json.load(f)
    return VehicleDetectionRules.model_validate(data)


async def run_traffic_sign_recognition(
    request: VehicleDetectionRequest,
    rules: VehicleDetectionRules | None = None,
) -> VehicleDetectionResponse:
    """Execute simulated traffic sign recognition against virtual camera object metadata."""
    active_rules = rules or load_traffic_sign_rules()

    if active_rules.simulated_latency_ms > 0:
        await asyncio.sleep(active_rules.simulated_latency_ms / 1000.0)

    if not active_rules.enabled:
        return VehicleDetectionResponse(
            status_code=200,
            message="Traffic sign recognition is disabled by rule configuration",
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
        message="Traffic sign recognition completed",
        target_count=len(detections),
        results=detections,
        execution_mode="simulated",
    )
