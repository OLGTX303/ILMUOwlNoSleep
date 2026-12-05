from contextlib import asynccontextmanager

from fastapi import FastAPI

from app.routers import devices, health, messaging, networks, resources, tasks
from app.services.mqtt_bridge import mqtt_bridge


@asynccontextmanager
async def lifespan(_: FastAPI):
    mqtt_bridge.start()
    yield
    mqtt_bridge.stop()

app = FastAPI(
    title="Member A Backend API",
    version="0.1.0",
    description="Proposed V0.1 backend contract starter; integration details remain subject to team confirmation.",
    lifespan=lifespan,
)

app.include_router(health.router)
app.include_router(resources.router, prefix="/api/v1")
app.include_router(tasks.router, prefix="/api/v1")
app.include_router(devices.router, prefix="/api/v1")
app.include_router(networks.router, prefix="/api/v1")
app.include_router(messaging.router, prefix="/api/v1")
