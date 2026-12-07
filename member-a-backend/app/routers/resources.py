from fastapi import APIRouter

router = APIRouter(prefix="/resources", tags=["resources"])

RESOURCES = [
    {
        "resource_id": "algo.vision.object-detection.v1",
        "kind": "algorithm",
        "algorithm_name": "object_detection",
        "display_name": "Object Detection (Simulated)",
        "owner": "member-a-demo-adapter",
        "enabled": True,
        "execution_mode": "simulated",
        "capabilities": ["image_ref"],
        "limits": {"max_concurrency": 1, "timeout_seconds": 30},
    },
    {
        "resource_id": "camera.demo.01",
        "kind": "camera",
        "camera_id": "camera-demo-01",
        "display_name": "Demo Camera 01",
        "source_type": "simulated",
        "enabled": True,
    },
]


@router.get("")
async def list_resources(kind: str | None = None) -> dict[str, list[dict]]:
    items = RESOURCES if kind is None else [item for item in RESOURCES if item["kind"] == kind]
    return {"items": items}
