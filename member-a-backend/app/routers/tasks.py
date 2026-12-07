import asyncio
import json
from datetime import datetime, timezone
from typing import Any
from uuid import uuid4

from fastapi import APIRouter, HTTPException
from fastapi.responses import StreamingResponse
from pydantic import BaseModel, Field

router = APIRouter(prefix="/ai/tasks", tags=["AI tasks"])
TASKS: dict[str, dict[str, Any]] = {}


def utc_now() -> str:
    return datetime.now(timezone.utc).isoformat(timespec="milliseconds").replace("+00:00", "Z")


class TaskRequest(BaseModel):
    # Customer-facing lightweight form is algorithm_name + camera_id.
    # resource_id + input stays available for generic/single-shot calls.
    algorithm_name: str | None = None
    camera_id: str | None = None
    resource_id: str | None = None
    scenario_id: str | None = None
    input: dict[str, Any] = Field(default_factory=dict)
    requested_by: str | None = None
    priority: int = Field(default=5, ge=0, le=9)


async def simulate_task(task_id: str, resource_id: str) -> None:
    task = TASKS[task_id]
    await asyncio.sleep(0.25)
    task["state"] = "running"
    task["started_at"] = utc_now()
    task["events"].append({"event": "task.progress", "state": "running", "progress": 0.5})
    await asyncio.sleep(0.25)
    task["state"] = "succeeded"
    task["finished_at"] = utc_now()
    task["result"] = {
        "kind": "detections",
        "items": [
            {
                "label": "simulated-object",
                "score": 0.91,
                "bbox": {"x": 0.1, "y": 0.2, "width": 0.3, "height": 0.25},
            }
        ],
    }
    task["execution_mode"] = "simulated"
    task["events"].append({"event": "task.result", "state": "succeeded"})


@router.post("", status_code=202)
async def create_task(body: TaskRequest) -> dict[str, str]:
    algorithm_aliases = {
        "object_detection": "algo.vision.object-detection.v1",
        "algo.vision.object-detection.v1": "algo.vision.object-detection.v1",
    }
    requested_algorithm = body.algorithm_name or body.resource_id
    if requested_algorithm is None:
        raise HTTPException(
            status_code=400,
            detail={"code": "VALIDATION_ERROR", "message": "Provide algorithm_name and camera_id, or resource_id and input"},
        )
    resolved_resource_id = algorithm_aliases.get(requested_algorithm)
    if resolved_resource_id is None:
        raise HTTPException(status_code=404, detail={"code": "RESOURCE_NOT_FOUND", "message": "Unknown resource_id"})
    if body.algorithm_name and not body.camera_id:
        raise HTTPException(
            status_code=400,
            detail={"code": "VALIDATION_ERROR", "message": "camera_id is required with algorithm_name"},
        )
    if body.camera_id and body.camera_id != "camera-demo-01":
        raise HTTPException(status_code=404, detail={"code": "RESOURCE_NOT_FOUND", "message": "Unknown camera_id"})

    task_id = str(uuid4())
    TASKS[task_id] = {
        "task_id": task_id,
        "resource_id": resolved_resource_id,
        "algorithm_name": "object_detection",
        "camera_id": body.camera_id,
        "scenario_id": body.scenario_id,
        "state": "queued",
        "created_at": utc_now(),
        "started_at": None,
        "finished_at": None,
        "result": None,
        "execution_mode": "simulated",
        "events": [{"event": "task.queued", "state": "queued"}],
    }
    asyncio.create_task(simulate_task(task_id, resolved_resource_id))
    return {
        "task_id": task_id,
        "state": "queued",
        "created_at": TASKS[task_id]["created_at"],
        "events_url": f"/api/v1/ai/tasks/{task_id}/events",
    }


@router.get("/{task_id}")
async def get_task(task_id: str) -> dict[str, Any]:
    task = TASKS.get(task_id)
    if task is None:
        raise HTTPException(status_code=404, detail={"code": "RESOURCE_NOT_FOUND", "message": "Task not found"})
    return {key: value for key, value in task.items() if key != "events"}


@router.get("/{task_id}/events")
async def task_events(task_id: str) -> StreamingResponse:
    task = TASKS.get(task_id)
    if task is None:
        raise HTTPException(status_code=404, detail={"code": "RESOURCE_NOT_FOUND", "message": "Task not found"})

    async def stream():
        sent = 0
        while True:
            current = TASKS.get(task_id)
            if current is None:
                break
            events = current["events"]
            while sent < len(events):
                event = events[sent]
                sent += 1
                payload = {"schema_version": "1.0", "event_id": str(uuid4()), "task_id": task_id,
                           "occurred_at": utc_now(), **event}
                yield f"event: {event['event']}\ndata: {json.dumps(payload)}\n\n"
            if current["state"] in {"succeeded", "failed", "cancelled", "timed_out"} and sent >= len(events):
                break
            yield ": heartbeat\n\n"
            await asyncio.sleep(0.2)

    return StreamingResponse(stream(), media_type="text/event-stream", headers={"Cache-Control": "no-cache", "X-Accel-Buffering": "no"})
