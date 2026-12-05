from fastapi import APIRouter

from app.services.mqtt_bridge import mqtt_bridge

router = APIRouter(prefix="/mqtt", tags=["messaging"])


@router.get("/status")
async def mqtt_status() -> dict:
    return mqtt_bridge.status()
