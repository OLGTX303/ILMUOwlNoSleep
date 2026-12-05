"""Application configuration loaded from environment variables."""

from functools import lru_cache
from pathlib import Path
from typing import Literal

from pydantic import Field
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    """Typed runtime settings for Member B's AI Engine service."""

    app_name: str = "AI Engine Simulation Service"
    app_version: str = "0.1.0"
    environment: Literal["development", "staging", "production"] = "development"
    host: str = "0.0.0.0"
    port: int = Field(default=8001, ge=1, le=65535)
    log_level: str = "INFO"

    # Member A integration settings (proposed defaults pending team confirmation)
    backend_a_base_url: str = "http://localhost:8000"
    backend_a_event_callback_path: str = "/internal/v1/ai/events"
    internal_shared_token: str = "dev-internal-token-change-me"

    # Simulation engine defaults
    default_execution_mode: Literal["simulated"] = "simulated"
    max_concurrent_jobs: int = Field(default=6, ge=1)
    default_job_timeout_seconds: int = Field(default=30, ge=1)
    rules_dir: Path = Path("app/config/rules")

    model_config = SettingsConfigDict(
        env_file=".env",
        env_file_encoding="utf-8",
        extra="ignore",
    )


@lru_cache
def get_settings() -> Settings:
    """Return a cached Settings instance so env parsing runs once."""
    return Settings()
