"""Single-shot inference API endpoints."""

from fastapi import APIRouter, HTTPException

from app.engines.traffic.pedestrian_detection import run_pedestrian_detection
from app.engines.traffic.traffic_sign_recognition import run_traffic_sign_recognition
from app.engines.traffic.vehicle_detection import run_vehicle_detection
from app.schemas.detection import VehicleDetectionRequest, VehicleDetectionResponse

router = APIRouter(prefix="/v1/inference", tags=["inference"])


@router.post(
    "/vehicle-detection",
    response_model=VehicleDetectionResponse,
    summary="Run simulated vehicle detection",
)
async def detect_vehicles(request: VehicleDetectionRequest) -> VehicleDetectionResponse:
    """Simulate vehicle detection from virtual camera object metadata."""
    try:
        return await run_vehicle_detection(request)
    except FileNotFoundError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc


@router.post(
    "/pedestrian-detection",
    response_model=VehicleDetectionResponse,
    summary="Run simulated pedestrian detection",
)
async def detect_pedestrians(request: VehicleDetectionRequest) -> VehicleDetectionResponse:
    """Simulate pedestrian detection from virtual camera object metadata."""
    try:
        return await run_pedestrian_detection(request)
    except FileNotFoundError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc


@router.post(
    "/traffic-sign-recognition",
    response_model=VehicleDetectionResponse,
    summary="Run simulated traffic sign recognition",
)
async def recognize_traffic_signs(request: VehicleDetectionRequest) -> VehicleDetectionResponse:
    """Simulate traffic sign recognition from virtual camera object metadata."""
    try:
        return await run_traffic_sign_recognition(request)
    except FileNotFoundError as exc:
        raise HTTPException(status_code=500, detail=str(exc)) from exc
