"""Engine-neutral wireless protocol and topology simulation endpoints."""

import hashlib
import random
from datetime import datetime, timezone
from typing import Any
from uuid import uuid4

from fastapi import APIRouter, HTTPException

from app.routers.devices import DEVICES, TYPE_BY_ID

router = APIRouter(prefix="/networks", tags=["network simulation"])

PROTOCOLS: list[dict[str, Any]] = [
    {"protocol_id": "wifi", "display_name": "Wi-Fi", "frequency_band": "2.4/5 GHz", "topologies": ["star", "mesh"], "typical_range_m": [20, 100], "simulated": True},
    {"protocol_id": "ble", "display_name": "Bluetooth Low Energy", "frequency_band": "2.4 GHz", "topologies": ["star", "mesh"], "typical_range_m": [5, 50], "simulated": True},
    {"protocol_id": "lora", "display_name": "LoRa", "frequency_band": "sub-GHz ISM", "topologies": ["star-of-stars"], "typical_range_m": [500, 5000], "simulated": True},
    {"protocol_id": "zigbee", "display_name": "Zigbee", "frequency_band": "2.4 GHz / sub-GHz", "topologies": ["mesh", "star", "tree"], "typical_range_m": [10, 100], "simulated": True},
    {"protocol_id": "z-wave", "display_name": "Z-Wave", "frequency_band": "sub-GHz ISM", "topologies": ["mesh"], "typical_range_m": [30, 100], "simulated": True},
    {"protocol_id": "nb-iot", "display_name": "NB-IoT", "frequency_band": "licensed cellular band", "topologies": ["star"], "typical_range_m": [1000, 10000], "simulated": True},
]

PROTOCOL_BY_ID = {item["protocol_id"]: item for item in PROTOCOLS}
PROTOCOL_FOR_TYPE = {
    "temperature_humidity": "zigbee", "ambient_light": "zigbee", "barometric_pressure": "ble",
    "orientation_3axis": "ble", "air_quality": "wifi", "fan": "zigbee",
    "stepper_motor": "zigbee", "buzzer": "ble", "rgb_led": "zigbee", "relay": "z-wave",
    "electronic_lock": "z-wave", "flame_detector": "nb-iot", "gas_detector": "wifi",
    "light_barrier": "ble", "pir_presence": "zigbee", "vibration": "wifi", "magnetic_field": "lora",
}


def synthetic_ieee_address(device_id: str) -> str:
    """Return a stable, locally administered synthetic 64-bit address."""
    raw = bytearray(hashlib.sha256(device_id.encode("utf-8")).digest()[:8])
    raw[0] = (raw[0] | 0x02) & 0xFE  # local, unicast address bits
    return ":".join(f"{value:02X}" for value in raw)


def scenario_devices(scenario_id: str) -> list[dict[str, Any]]:
    return [device for device in DEVICES.values() if device["scenario_id"] == scenario_id]


@router.get("/protocols")
async def list_protocols() -> dict[str, Any]:
    return {"count": len(PROTOCOLS), "items": PROTOCOLS}


@router.get("/{scenario_id}/topology")
async def get_topology(scenario_id: str) -> dict[str, Any]:
    devices = scenario_devices(scenario_id)
    if not devices:
        raise HTTPException(status_code=404, detail={"code": "RESOURCE_NOT_FOUND", "message": "Scenario has no seeded virtual devices"})

    gateway_id = f"gateway-{scenario_id}"
    nodes: list[dict[str, Any]] = [{
        "node_id": gateway_id,
        "node_kind": "gateway",
        "scenario_id": scenario_id,
        "protocol_id": "wifi",
        "ieee_address": synthetic_ieee_address(gateway_id),
        "simulation": True,
    }]
    links: list[dict[str, Any]] = []
    for device in devices:
        protocol_id = device.get("protocol_id") or PROTOCOL_FOR_TYPE.get(device["type_id"], "wifi")
        nodes.append({
            "node_id": device["device_id"],
            "node_kind": "virtual_device",
            "device_type": device["type_id"],
            "scenario_id": scenario_id,
            "protocol_id": protocol_id,
            "ieee_address": device.get("ieee_address") or synthetic_ieee_address(device["device_id"]),
            "simulation": True,
        })
        links.append({
            "link_id": f"link-{scenario_id}-{device['device_id']}",
            "source": device["device_id"],
            "target": gateway_id,
            "protocol_id": protocol_id,
            "topology": "star",
            "status": "online",
        })
    return {"schema_version": "1.0", "scenario_id": scenario_id, "topology": "star", "simulation": True, "nodes": nodes, "links": links}


@router.post("/{scenario_id}/simulate")
async def simulate_network_step(scenario_id: str) -> dict[str, Any]:
    devices = scenario_devices(scenario_id)
    if not devices:
        raise HTTPException(status_code=404, detail={"code": "RESOURCE_NOT_FOUND", "message": "Scenario has no seeded virtual devices"})

    now = datetime.now(timezone.utc)
    rng = random.Random(f"{scenario_id}:{now.strftime('%Y%m%d%H%M%S')}")
    packets = []
    for device in devices:
        protocol_id = device.get("protocol_id") or PROTOCOL_FOR_TYPE.get(device["type_id"], "wifi")
        packets.append({
            "packet_id": str(uuid4()),
            "device_id": device["device_id"],
            "protocol_id": protocol_id,
            "ieee_address": device.get("ieee_address") or synthetic_ieee_address(device["device_id"]),
            "direction": "device_to_gateway" if TYPE_BY_ID[device["type_id"]]["kind"] == "sensor" else "gateway_to_device",
            "latency_ms": round(rng.uniform(8, 180), 1),
            "rssi_dbm": round(rng.uniform(-92, -35), 1),
            "delivery": "delivered" if rng.random() > 0.03 else "retry",
            "occurred_at": now.isoformat(timespec="milliseconds").replace("+00:00", "Z"),
        })
    return {"schema_version": "1.0", "scenario_id": scenario_id, "simulation": True, "packet_count": len(packets), "packets": packets}


