"""In-memory virtual device catalog and simulation endpoints.

This module simulates devices for online teaching. It does not control physical equipment.
The store is intentionally in memory for the first implementation increment.
"""

import math
import random
from datetime import datetime, timezone
from typing import Any
from uuid import uuid4

from fastapi import APIRouter, HTTPException, Query
from pydantic import BaseModel, Field
from app.services.mqtt_bridge import mqtt_bridge

router = APIRouter(prefix="/devices", tags=["virtual devices"])

DEVICE_TYPES: list[dict[str, Any]] = [
    {"type_id": "temperature_humidity", "kind": "sensor", "display_name": "Temperature and Humidity Sensor", "unit": "Cel, %", "commands": []},
    {"type_id": "ambient_light", "kind": "sensor", "display_name": "Ambient Light Sensor", "unit": "lx", "commands": []},
    {"type_id": "barometric_pressure", "kind": "sensor", "display_name": "Barometric Pressure Sensor", "unit": "hPa", "commands": []},
    {"type_id": "orientation_3axis", "kind": "sensor", "display_name": "3-Axis Orientation Sensor", "unit": "deg", "commands": []},
    {"type_id": "air_quality", "kind": "sensor", "display_name": "Air Quality Sensor", "unit": "ppm", "commands": []},
    {"type_id": "fan", "kind": "actuator", "display_name": "Fan", "unit": "%", "commands": ["set_speed", "stop"]},
    {"type_id": "stepper_motor", "kind": "actuator", "display_name": "Stepper Motor", "unit": "deg", "commands": ["move_to", "stop"]},
    {"type_id": "buzzer", "kind": "actuator", "display_name": "Buzzer", "unit": "bool", "commands": ["beep", "stop"]},
    {"type_id": "rgb_led", "kind": "actuator", "display_name": "RGB LED", "unit": "hex", "commands": ["set_color", "off"]},
    {"type_id": "relay", "kind": "actuator", "display_name": "Relay", "unit": "bool", "commands": ["on", "off"]},
    {"type_id": "electronic_lock", "kind": "actuator", "display_name": "Electronic Lock", "unit": "state", "commands": ["lock", "unlock"]},
    {"type_id": "flame_detector", "kind": "sensor", "display_name": "Flame Detector", "unit": "bool", "commands": []},
    {"type_id": "gas_detector", "kind": "sensor", "display_name": "Gas Detector", "unit": "ppm", "commands": []},
    {"type_id": "light_barrier", "kind": "sensor", "display_name": "Light Barrier", "unit": "state", "commands": []},
    {"type_id": "pir_presence", "kind": "sensor", "display_name": "PIR Presence Sensor", "unit": "bool", "commands": []},
    {"type_id": "vibration", "kind": "sensor", "display_name": "Vibration Sensor", "unit": "m/s2", "commands": []},
    {"type_id": "magnetic_field", "kind": "sensor", "display_name": "Magnetic Field Sensor", "unit": "uT", "commands": []},
]

TYPE_BY_ID = {item["type_id"]: item for item in DEVICE_TYPES}
TWIN_SOURCE = "unity-twin"  # devices adopted from the Unity twin index; Unity, not A, executes their commands
TWIN_PROTOCOLS = {"ZigBee": "zigbee", "Z-Wave": "z-wave", "BLE": "ble", "LoRa": "lora", "NB-IoT": "nb-iot", "Wi-Fi": "wifi"}
COMMANDS: dict[str, dict[str, Any]] = {}
PROCESSED_COMMANDS: dict[str, tuple[dict[str, Any], dict[str, Any] | None]] = {}

DEVICES: dict[str, dict[str, Any]] = {
    "sensor-home-climate": {"device_id": "sensor-home-climate", "type_id": "temperature_humidity", "scenario_id": "smart-home", "name": "Living Room Climate", "state": {"temperature_c": 24.0, "humidity_pct": 48.0}},
    "sensor-home-light": {"device_id": "sensor-home-light", "type_id": "ambient_light", "scenario_id": "smart-home", "name": "Living Room Light Sensor", "state": {"illuminance_lx": 420.0}},
    "sensor-home-pressure": {"device_id": "sensor-home-pressure", "type_id": "barometric_pressure", "scenario_id": "smart-home", "name": "Room Pressure Sensor", "state": {"pressure_hpa": 1013.2}},
    "sensor-home-orientation": {"device_id": "sensor-home-orientation", "type_id": "orientation_3axis", "scenario_id": "smart-home", "name": "Motion Sensor", "state": {"x_deg": 0.0, "y_deg": 0.0, "z_deg": 0.0}},
    "sensor-home-air": {"device_id": "sensor-home-air", "type_id": "air_quality", "scenario_id": "smart-home", "name": "Air Quality Sensor", "state": {"co2_ppm": 420.0}},
    "actuator-home-fan": {"device_id": "actuator-home-fan", "type_id": "fan", "scenario_id": "smart-home", "name": "Bedroom Fan", "state": {"power": "off", "speed_pct": 0}},
    "actuator-home-curtain": {"device_id": "actuator-home-curtain", "type_id": "stepper_motor", "scenario_id": "smart-home", "name": "Curtain Motor", "state": {"position_deg": 0.0, "running": False}},
    "actuator-home-buzzer": {"device_id": "actuator-home-buzzer", "type_id": "buzzer", "scenario_id": "smart-home", "name": "Door Buzzer", "state": {"active": False}},
    "actuator-home-led": {"device_id": "actuator-home-led", "type_id": "rgb_led", "scenario_id": "smart-home", "name": "Ambient RGB Light", "state": {"color": "#000000", "on": False}},
    "actuator-home-relay": {"device_id": "actuator-home-relay", "type_id": "relay", "scenario_id": "smart-home", "name": "Appliance Relay", "state": {"on": False}},
    "actuator-home-lock": {"device_id": "actuator-home-lock", "type_id": "electronic_lock", "scenario_id": "smart-home", "name": "Front Door Lock", "state": {"locked": True}},
    "sensor-traffic-flame": {"device_id": "sensor-traffic-flame", "type_id": "flame_detector", "scenario_id": "smart-sorting", "name": "Workshop Flame Detector", "state": {"flame_detected": False}},
    "sensor-home-gas": {"device_id": "sensor-home-gas", "type_id": "gas_detector", "scenario_id": "smart-home", "name": "Kitchen Gas Detector", "state": {"gas_ppm": 18.0}},
    "sensor-parking-barrier": {"device_id": "sensor-parking-barrier", "type_id": "light_barrier", "scenario_id": "smart-parking", "name": "Entry Light Barrier", "state": {"beam_state": "clear"}},
    "sensor-home-presence": {"device_id": "sensor-home-presence", "type_id": "pir_presence", "scenario_id": "smart-home", "name": "Hallway Presence Sensor", "state": {"motion_detected": False}},
    "sensor-sorting-vibration": {"device_id": "sensor-sorting-vibration", "type_id": "vibration", "scenario_id": "smart-sorting", "name": "Conveyor Vibration Sensor", "state": {"rms_m_s2": 0.03}},
    "sensor-parking-magnetic": {"device_id": "sensor-parking-magnetic", "type_id": "magnetic_field", "scenario_id": "smart-parking", "name": "Parking Bay Magnetometer", "state": {"field_uT": 46.0}},
}


def utc_now() -> str:
    return datetime.now(timezone.utc).isoformat(timespec="milliseconds").replace("+00:00", "Z")


class DeviceCommand(BaseModel):
    action: str
    parameters: dict[str, Any] = Field(default_factory=dict)
    requested_by: str | None = None


@router.get("/types")
async def list_device_types(kind: str | None = Query(default=None, pattern="^(sensor|actuator)$")) -> dict[str, Any]:
    items = DEVICE_TYPES if kind is None else [item for item in DEVICE_TYPES if item["kind"] == kind]
    return {"count": len(items), "items": items}


@router.get("")
async def list_devices(scenario_id: str | None = None, type_id: str | None = None) -> dict[str, Any]:
    items = list(DEVICES.values())
    if scenario_id:
        items = [item for item in items if item["scenario_id"] == scenario_id]
    if type_id:
        items = [item for item in items if item["type_id"] == type_id]
    return {"count": len(items), "items": items}


@router.get("/{device_id}")
async def get_device(device_id: str) -> dict[str, Any]:
    device = DEVICES.get(device_id)
    if device is None:
        raise HTTPException(status_code=404, detail={"code": "RESOURCE_NOT_FOUND", "message": "Device not found"})
    return device


@router.post("/{device_id}/simulate")
async def simulate_telemetry(device_id: str) -> dict[str, Any]:
    device = DEVICES.get(device_id)
    if device is None:
        raise HTTPException(status_code=404, detail={"code": "RESOURCE_NOT_FOUND", "message": "Device not found"})
    if device.get("source") == TWIN_SOURCE:
        raise HTTPException(status_code=422, detail={"code": "UNSUPPORTED_OPERATION", "message": "Unity twin device: its telemetry comes from the twin, not this simulator"})
    if TYPE_BY_ID[device["type_id"]]["kind"] != "sensor":
        raise HTTPException(status_code=422, detail={"code": "UNSUPPORTED_OPERATION", "message": "Telemetry simulation is only available for sensors"})

    rng = random.Random(f"{device_id}:{datetime.now(timezone.utc).strftime('%Y%m%d%H%M%S')}")
    current = device["state"]
    if device["type_id"] == "temperature_humidity":
        current["temperature_c"] = round(max(16.0, min(34.0, current["temperature_c"] + rng.uniform(-0.25, 0.25))), 2)
        current["humidity_pct"] = round(max(20.0, min(85.0, current["humidity_pct"] + rng.uniform(-0.8, 0.8))), 2)
    elif device["type_id"] == "ambient_light":
        current["illuminance_lx"] = round(max(0, current["illuminance_lx"] + rng.uniform(-18, 18)), 1)
    elif device["type_id"] == "barometric_pressure":
        current["pressure_hpa"] = round(current["pressure_hpa"] + rng.uniform(-0.3, 0.3), 2)
    elif device["type_id"] == "orientation_3axis":
        phase = datetime.now(timezone.utc).timestamp()
        current.update({"x_deg": round(math.sin(phase) * 4, 2), "y_deg": round(math.cos(phase) * 4, 2), "z_deg": round(math.sin(phase / 2) * 6, 2)})
    elif device["type_id"] == "air_quality":
        current["co2_ppm"] = round(max(350, min(2000, current["co2_ppm"] + rng.uniform(-8, 12))), 1)
    elif device["type_id"] == "flame_detector":
        current["flame_detected"] = rng.random() < 0.01
    elif device["type_id"] == "gas_detector":
        current["gas_ppm"] = round(max(0, min(500, current["gas_ppm"] + rng.uniform(-2, 4))), 1)
    elif device["type_id"] == "light_barrier":
        current["beam_state"] = "blocked" if rng.random() < 0.08 else "clear"
    elif device["type_id"] == "pir_presence":
        current["motion_detected"] = rng.random() < 0.25
    elif device["type_id"] == "vibration":
        current["rms_m_s2"] = round(max(0, min(5, current["rms_m_s2"] + rng.uniform(-0.03, 0.05))), 3)
    elif device["type_id"] == "magnetic_field":
        current["field_uT"] = round(current["field_uT"] + rng.uniform(-0.7, 0.7), 2)

    payload = {
        "schema_version": "1.0",
        "event_id": str(uuid4()),
        "device_id": device_id,
        "scenario_id": device["scenario_id"],
        "occurred_at": utc_now(),
        "simulation": True,
        "readings": current.copy(),
        "quality": "good",
    }
    published, topic = mqtt_bridge.publish_telemetry(payload)
    payload["mqtt"] = {"published": published, "topic": topic}
    return payload


@router.post("/{device_id}/commands")
async def issue_virtual_command(device_id: str, body: DeviceCommand) -> dict[str, Any]:
    device = DEVICES.get(device_id)
    if device is None:
        raise HTTPException(status_code=404, detail={"code": "RESOURCE_NOT_FOUND", "message": "Device not found"})
    definition = TYPE_BY_ID[device["type_id"]]
    if definition["kind"] != "actuator":
        raise HTTPException(status_code=422, detail={"code": "UNSUPPORTED_OPERATION", "message": "Commands can only target actuators"})
    if body.action not in definition["commands"]:
        raise HTTPException(status_code=422, detail={"code": "UNSUPPORTED_OPERATION", "message": "Action is not supported by this actuator"})

    command_id = str(uuid4())
    payload = {
        "schema_version": "1.0",
        "command_id": command_id,
        "device_id": device_id,
        "scenario_id": device["scenario_id"],
        "issued_at": utc_now(),
        "action": body.action,
        "parameters": body.parameters,
        "requested_by": body.requested_by,
        "simulation": True,
    }
    COMMANDS[command_id] = {**payload, "status": "pending"}
    published, topic = mqtt_bridge.publish_command(payload)
    if not published:
        COMMANDS.pop(command_id, None)
        raise HTTPException(status_code=503, detail={"code": "MQTT_UNAVAILABLE", "message": "MQTT broker is not connected; virtual command was not accepted"})
    return {"command_id": command_id, "device_id": device_id, "status": "pending", "topic": topic, "simulation": True}


@router.get("/commands/{command_id}")
async def get_command(command_id: str) -> dict[str, Any]:
    command = COMMANDS.get(command_id)
    if command is None:
        raise HTTPException(status_code=404, detail={"code": "RESOURCE_NOT_FOUND", "message": "Command not found"})
    return command


def _apply_command(device: dict[str, Any], action: str, parameters: dict[str, Any]) -> dict[str, Any]:
    state = device["state"].copy()
    type_id = device["type_id"]
    if type_id == "fan":
        speed = int(parameters.get("speed_pct", 0)) if action == "set_speed" else 0
        if not 0 <= speed <= 100:
            raise ValueError("speed_pct must be between 0 and 100")
        state.update({"speed_pct": speed, "power": "on" if speed else "off"})
    elif type_id == "stepper_motor":
        if action == "move_to":
            angle = float(parameters.get("position_deg", 0))
            if not 0 <= angle <= 180:
                raise ValueError("position_deg must be between 0 and 180")
            state.update({"position_deg": angle, "running": True})
        else:
            state["running"] = False
    elif type_id == "buzzer": state["active"] = action == "beep"
    elif type_id == "rgb_led":
        color = str(parameters.get("color", "#FFFFFF"))
        if action == "off": state.update({"on": False, "color": "#000000"})
        elif len(color) == 7 and color.startswith("#"):
            state.update({"on": True, "color": color.upper()})
        else: raise ValueError("color must be a #RRGGBB hex value")
    elif type_id == "relay": state["on"] = action == "on"
    elif type_id == "electronic_lock": state["locked"] = action == "lock"
    else: raise ValueError("Actuator type is not supported")
    return state


def handle_mqtt_command(topic: str, payload: dict[str, Any]) -> tuple[dict[str, Any], dict[str, Any] | None]:
    command_id = str(payload.get("command_id", ""))
    if command_id in PROCESSED_COMMANDS:
        return PROCESSED_COMMANDS[command_id]
    device_id = str(payload.get("device_id", topic.split("/")[-2]))
    device = DEVICES.get(device_id)
    if device is None or device.get("source") == TWIN_SOURCE:
        # Not simulated here (unknown, or a Unity twin device): stay silent, its owner acks it.
        return None, None
    scenario_id = str(payload.get("scenario_id", device["scenario_id"]))
    ack: dict[str, Any] = {"schema_version": "1.0", "command_id": command_id, "device_id": device_id, "scenario_id": scenario_id, "occurred_at": utc_now(), "simulation": True}
    state_event = None
    if not command_id or not device or scenario_id != device["scenario_id"]:
        ack.update({"status": "rejected", "error": {"code": "INVALID_COMMAND", "message": "Command or device is invalid"}})
    else:
        try:
            definition = TYPE_BY_ID[device["type_id"]]
            action = str(payload.get("action", ""))
            if definition["kind"] != "actuator" or action not in definition["commands"]:
                raise ValueError("Action is not supported by this actuator")
            state = _apply_command(device, action, payload.get("parameters", {}))
            device["state"] = state
            ack.update({"status": "completed", "state": state})
            state_event = {"schema_version": "1.0", "device_id": device_id, "scenario_id": scenario_id, "occurred_at": ack["occurred_at"], "simulation": True, "state": state}
        except (ValueError, TypeError) as exc:
            ack.update({"status": "rejected", "error": {"code": "VALIDATION_ERROR", "message": str(exc)}})
    COMMANDS[command_id] = {**payload, **ack}
    result = (ack, state_event)
    if command_id:
        PROCESSED_COMMANDS[command_id] = result
    return result


def register_twin_index(scenario_id: str, payload: dict[str, Any]) -> None:
    """Adopt the Unity twin's devices (retained {root}/{scenario}/twin/index) under Unity's own device IDs,
    so A, the web app and Unity all name a device the same way. Unity executes and acks their commands."""
    if payload.get("scenario_id") != scenario_id or not isinstance(payload.get("devices"), list):
        return
    for item in payload["devices"][:200]:
        device_id = item.get("device_id") if isinstance(item, dict) else None
        if not isinstance(device_id, str) or not device_id or any(c in device_id for c in "/+#"):
            continue
        if DEVICES.get(device_id, {}).get("source", TWIN_SOURCE) != TWIN_SOURCE:
            continue  # never shadow one of A's own catalog devices
        actions = [a["name"] for a in item.get("actions", []) if isinstance(a, dict) and isinstance(a.get("name"), str)]
        type_id = "twin." + str(item.get("kind", "device"))
        if type_id not in TYPE_BY_ID:
            entry = {"type_id": type_id, "kind": "actuator" if actions else "sensor", "display_name": str(item.get("kind", "device")) + " (Unity twin)", "unit": "", "commands": actions}
            DEVICE_TYPES.append(entry)
            TYPE_BY_ID[type_id] = entry
        elif actions:
            TYPE_BY_ID[type_id]["commands"] = sorted(set(TYPE_BY_ID[type_id]["commands"]) | set(actions))
            TYPE_BY_ID[type_id]["kind"] = "actuator"
        network = item.get("network") if isinstance(item.get("network"), dict) else {}
        previous = DEVICES.get(device_id, {})
        DEVICES[device_id] = {
            "device_id": device_id, "type_id": type_id, "scenario_id": scenario_id,
            "name": str(item.get("name", device_id)), "location": item.get("location"), "source": TWIN_SOURCE,
            "protocol_id": TWIN_PROTOCOLS.get(str(network.get("protocol"))),
            "ieee_address": network.get("ieee_address"),
            "state": previous.get("state") or (item.get("state") if isinstance(item.get("state"), dict) else {}),
        }


def handle_mqtt_event(topic: str, payload: dict[str, Any]) -> None:
    # {root}/{scenario}/devices/{device_id}/{type} or {root}/{scenario}/twin/index; root may contain slashes.
    parts = topic.split("/")
    if len(parts) >= 3 and parts[-2:] == ["twin", "index"]:
        register_twin_index(parts[-3], payload)
        return
    if len(parts) < 4 or parts[-3] != "devices":
        return
    scenario_id, device_id, event_type = parts[-4], parts[-2], parts[-1]
    device = DEVICES.get(device_id)
    if not device or device["scenario_id"] != scenario_id:
        return
    if event_type == "telemetry" and isinstance(payload.get("readings"), dict):
        device["state"] = payload["readings"].copy()
    elif event_type == "state" and isinstance(payload.get("state"), dict):
        device["state"] = payload["state"].copy()
    elif event_type == "acks" and payload.get("command_id"):
        COMMANDS[str(payload["command_id"])] = payload


mqtt_bridge.set_handlers(handle_mqtt_command, handle_mqtt_event)
