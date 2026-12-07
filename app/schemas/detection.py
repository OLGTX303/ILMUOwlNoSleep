"""Pydantic schemas for simulated vision detection requests and responses.

Coordinate convention:
    All bounding boxes use 2D pixel coordinates relative to the top-left corner
    of the virtual camera frame: (x, y) is the top-left corner of the box,
    x increases rightward, y increases downward, and width/height are in pixels.
"""

from typing import Literal

from pydantic import BaseModel, Field, model_validator


class BoundingBox(BaseModel):
    """2D pixel-space bounding box anchored at top-left (x, y)."""

    x: float = Field(..., ge=0, description="Top-left X coordinate in pixels")
    y: float = Field(..., ge=0, description="Top-left Y coordinate in pixels")
    width: float = Field(..., gt=0, description="Bounding box width in pixels")
    height: float = Field(..., gt=0, description="Bounding box height in pixels")


class SimulatedObjectInput(BaseModel):
    """Single virtual object metadata item sent by a camera or digital twin."""

    object_id: str = Field(..., min_length=1, description="Unique object identifier")
    label: str = Field(..., min_length=1, description="Object class label (e.g. car, person)")
    x: float = Field(..., ge=0, description="Top-left X coordinate in pixels")
    y: float = Field(..., ge=0, description="Top-left Y coordinate in pixels")
    width: float = Field(..., gt=0, description="Bounding box width in pixels")
    height: float = Field(..., gt=0, description="Bounding box height in pixels")


class VehicleDetectionRequest(BaseModel):
    """Input payload for simulated vehicle detection on a single camera frame."""

    camera_id: str = Field(..., min_length=1, description="Virtual camera identifier")
    frame_id: str = Field(..., min_length=1, description="Frame identifier")
    image_width: int = Field(..., gt=0, description="Frame width in pixels")
    image_height: int = Field(..., gt=0, description="Frame height in pixels")
    objects: list[SimulatedObjectInput] = Field(
        default_factory=list,
        description="Simulated scene objects present in the frame",
    )
    confidence_threshold: float | None = Field(
        default=None,
        ge=0.0,
        le=1.0,
        description="Optional confidence threshold override (defaults to rule config)",
    )

    @model_validator(mode="after")
    def validate_objects_within_frame(self) -> "VehicleDetectionRequest":
        """Ensure every object anchor starts inside the declared frame dimensions."""
        for idx, obj in enumerate(self.objects):
            if obj.x >= self.image_width:
                raise ValueError(
                    f"objects[{idx}].x ({obj.x}) must be less than image_width ({self.image_width})"
                )
            if obj.y >= self.image_height:
                raise ValueError(
                    f"objects[{idx}].y ({obj.y}) must be less than image_height ({self.image_height})"
                )
        return self


class VehicleDetectionItem(BaseModel):
    """Single detected vehicle result."""

    object_id: str
    label: str
    confidence: float = Field(..., ge=0.0, le=1.0)
    bbox: BoundingBox


class VehicleDetectionResponse(BaseModel):
    """Standardized Member B response envelope for vehicle detection."""

    status_code: int = 200
    message: str
    target_count: int = Field(..., ge=0)
    results: list[VehicleDetectionItem]
    execution_mode: Literal["simulated"] = "simulated"


class LicensePlateObjectInput(BaseModel):
    """Single virtual license plate object with candidate plate text.

    Extends the simulated object metadata with the raw (pre-normalization)
    plate text supplied by the virtual camera or digital twin.
    """

    model_config = {"extra": "forbid"}

    object_id: str = Field(..., min_length=1, description="Unique object identifier")
    label: str = Field(
        ...,
        min_length=1,
        description="Object class label (expected: license_plate)",
    )
    x: float = Field(..., ge=0, description="Top-left X coordinate in pixels")
    y: float = Field(..., ge=0, description="Top-left Y coordinate in pixels")
    width: float = Field(..., gt=0, description="Bounding box width in pixels")
    height: float = Field(..., gt=0, description="Bounding box height in pixels")
    plate_text: str = Field(
        ...,
        min_length=1,
        description="Raw license plate text to recognize",
    )


class LicensePlateRecognitionRequest(BaseModel):
    """Input payload for simulated license plate recognition on a single camera frame."""

    camera_id: str = Field(..., min_length=1, description="Virtual camera identifier")
    frame_id: str = Field(..., min_length=1, description="Frame identifier")
    image_width: int = Field(..., gt=0, description="Frame width in pixels")
    image_height: int = Field(..., gt=0, description="Frame height in pixels")
    objects: list[LicensePlateObjectInput] = Field(
        default_factory=list,
        description="Simulated license plate objects present in the frame",
    )
    confidence_threshold: float | None = Field(
        default=None,
        ge=0.0,
        le=1.0,
        description="Optional confidence threshold override (defaults to rule config)",
    )

    @model_validator(mode="after")
    def validate_objects_within_frame(self) -> "LicensePlateRecognitionRequest":
        """Ensure every object anchor starts inside the declared frame dimensions."""
        for idx, obj in enumerate(self.objects):
            if obj.x >= self.image_width:
                raise ValueError(
                    f"objects[{idx}].x ({obj.x}) must be less than image_width ({self.image_width})"
                )
            if obj.y >= self.image_height:
                raise ValueError(
                    f"objects[{idx}].y ({obj.y}) must be less than image_height ({self.image_height})"
                )
        return self
