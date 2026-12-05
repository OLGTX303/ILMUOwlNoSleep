"""FastAPI application entrypoint for Member B's AI Engine."""

from contextlib import asynccontextmanager
import logging
from typing import Any

from fastapi import FastAPI

from app.api.inference import router as inference_router
from app.core.config import Settings, get_settings


def configure_logging(log_level: str) -> None:
    """Configure consistent application-wide logging."""
    logging.basicConfig(
        level=getattr(logging, log_level.upper(), logging.INFO),
        format="%(asctime)s | %(levelname)s | %(name)s | %(message)s",
    )


@asynccontextmanager
async def lifespan(app: FastAPI):
    """Manage startup and shutdown lifecycle events."""
    settings = get_settings()
    configure_logging(settings.log_level)
    logger = logging.getLogger("ai_engine")
    logger.info(
        "Starting %s v%s (environment=%s, port=%s, execution_mode=%s)",
        settings.app_name,
        settings.app_version,
        settings.environment,
        settings.port,
        settings.default_execution_mode,
    )
    yield
    logger.info("Shutting down %s", settings.app_name)


def create_app(settings: Settings | None = None) -> FastAPI:
    """Create and configure the FastAPI application instance."""
    resolved_settings = settings or get_settings()

    application = FastAPI(
        title=resolved_settings.app_name,
        version=resolved_settings.app_version,
        description=(
            "Member B Simulated AI Engine, Event Streaming, and Rule Library service "
            "for the AI Vision, Voice & Edge Computing Teaching Platform."
        ),
        lifespan=lifespan,
    )

    application.include_router(inference_router)

    @application.get("/", tags=["meta"])
    async def root() -> dict[str, Any]:
        """Return basic service identity and execution mode metadata."""
        return {
            "service": resolved_settings.app_name,
            "version": resolved_settings.app_version,
            "owner": "member-b",
            "execution_mode": resolved_settings.default_execution_mode,
            "docs_url": "/docs",
        }

    @application.get("/health/live", tags=["health"])
    async def health_live() -> dict[str, str]:
        """Liveness probe indicating the FastAPI process is responsive."""
        return {"status": "alive"}

    @application.get("/health/ready", tags=["health"])
    async def health_ready() -> dict[str, Any]:
        """Readiness probe verifying engine configuration is loaded."""
        return {
            "status": "ready",
            "execution_mode": resolved_settings.default_execution_mode,
            "environment": resolved_settings.environment,
        }

    return application


app = create_app()
