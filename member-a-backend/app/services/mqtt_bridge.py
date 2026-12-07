"""MQTT transport adapter for telemetry, commands, acknowledgments, and device state."""

import json
import logging
import os
from collections.abc import Callable
from typing import Any

import paho.mqtt.client as mqtt

logger = logging.getLogger(__name__)
CommandHandler = Callable[[str, dict[str, Any]], tuple[dict[str, Any], dict[str, Any] | None]]
EventHandler = Callable[[str, dict[str, Any]], None]


class MqttBridge:
    def __init__(self) -> None:
        self.enabled = os.getenv("MQTT_ENABLED", "true").lower() in {"1", "true", "yes", "on"}
        self.simulator_enabled = os.getenv("MQTT_DEVICE_SIMULATOR", "true").lower() in {"1", "true", "yes", "on"}
        self.host = os.getenv("MQTT_HOST", "127.0.0.1")
        self.port = int(os.getenv("MQTT_PORT", "1883"))
        self.username = os.getenv("MQTT_USERNAME")
        self.password = os.getenv("MQTT_PASSWORD")
        self.topic_root = os.getenv("MQTT_TOPIC_ROOT", "platform/v1").strip("/")
        self.client: mqtt.Client | None = None
        self.simulator_client: mqtt.Client | None = None
        self.connected = False
        self.simulator_connected = False
        self.command_handler: CommandHandler | None = None
        self.event_handler: EventHandler | None = None

    def set_handlers(self, command_handler: CommandHandler, event_handler: EventHandler) -> None:
        self.command_handler = command_handler
        self.event_handler = event_handler

    def _new_client(self, client_id: str) -> mqtt.Client:
        client = mqtt.Client(
            callback_api_version=mqtt.CallbackAPIVersion.VERSION2,
            client_id=client_id,
            protocol=mqtt.MQTTv311,
        )
        if self.username:
            client.username_pw_set(self.username, self.password)
        return client

    def start(self) -> None:
        if not self.enabled:
            logger.info("MQTT bridge disabled by configuration")
            return
        try:
            self.client = self._new_client(os.getenv("MQTT_CLIENT_ID", "member-a-api"))
            self.client.on_connect = self._on_connect
            self.client.on_disconnect = self._on_disconnect
            self.client.on_message = self._on_message
            self.client.connect_async(self.host, self.port, keepalive=45)
            self.client.loop_start()

            if self.simulator_enabled:
                simulator_id = os.getenv("MQTT_SIMULATOR_CLIENT_ID", "member-a-virtual-device-simulator")
                self.simulator_client = self._new_client(simulator_id)
                self.simulator_client.on_connect = self._on_simulator_connect
                self.simulator_client.on_disconnect = self._on_simulator_disconnect
                self.simulator_client.on_message = self._on_simulator_message
                self.simulator_client.connect_async(self.host, self.port, keepalive=45)
                self.simulator_client.loop_start()
            logger.info("MQTT bridge connecting to %s:%s", self.host, self.port)
        except Exception:
            logger.exception("Unable to start MQTT bridge")
            self.stop()

    def stop(self) -> None:
        for client in (self.simulator_client, self.client):
            if client is not None:
                try:
                    client.disconnect()
                    client.loop_stop()
                except Exception:
                    logger.exception("Error while stopping MQTT client")
        self.connected = False
        self.simulator_connected = False
        self.simulator_client = None
        self.client = None

    def _on_connect(self, client: mqtt.Client, userdata: Any, flags: Any, reason_code: Any, properties: Any) -> None:
        if reason_code.is_failure:
            self.connected = False
            logger.error("MQTT API client connection rejected: %s", reason_code)
            return
        self.connected = True
        client.subscribe(f"{self.topic_root}/+/devices/+/telemetry", qos=1)
        client.subscribe(f"{self.topic_root}/+/devices/+/acks", qos=1)
        client.subscribe(f"{self.topic_root}/+/devices/+/state", qos=1)
        client.subscribe(f"{self.topic_root}/+/twin/index", qos=1)  # Unity twin device catalog (retained)
        logger.info("MQTT API client connected")

    def _on_disconnect(self, client: mqtt.Client, userdata: Any, disconnect_flags: Any, reason_code: Any, properties: Any) -> None:
        self.connected = False
        if reason_code:
            logger.warning("MQTT API client disconnected: %s", reason_code)

    def _on_simulator_connect(self, client: mqtt.Client, userdata: Any, flags: Any, reason_code: Any, properties: Any) -> None:
        if reason_code.is_failure:
            self.simulator_connected = False
            logger.error("MQTT virtual-device simulator connection rejected: %s", reason_code)
            return
        self.simulator_connected = True
        client.subscribe(f"{self.topic_root}/+/devices/+/commands", qos=1)
        logger.info("MQTT virtual-device simulator connected")

    def _on_simulator_disconnect(self, client: mqtt.Client, userdata: Any, disconnect_flags: Any, reason_code: Any, properties: Any) -> None:
        self.simulator_connected = False
        if reason_code:
            logger.warning("MQTT virtual-device simulator disconnected: %s", reason_code)

    @staticmethod
    def _decode(payload: bytes) -> dict[str, Any] | None:
        try:
            value = json.loads(payload.decode("utf-8"))
            return value if isinstance(value, dict) else None
        except (UnicodeDecodeError, json.JSONDecodeError):
            return None

    def _on_message(self, client: mqtt.Client, userdata: Any, message: mqtt.MQTTMessage) -> None:
        payload = self._decode(message.payload)
        if payload is None:
            logger.warning("Ignoring non-object/invalid MQTT payload on %s", message.topic)
            return
        if self.event_handler:
            try:
                self.event_handler(message.topic, payload)
            except Exception:
                logger.exception("MQTT event handler failed for %s", message.topic)

    def _on_simulator_message(self, client: mqtt.Client, userdata: Any, message: mqtt.MQTTMessage) -> None:
        payload = self._decode(message.payload)
        if payload is None or self.command_handler is None:
            logger.warning("Ignoring invalid MQTT command on %s", message.topic)
            return
        try:
            acknowledgment, state = self.command_handler(message.topic, payload)
            if acknowledgment is None:
                return
            scenario_id = str(acknowledgment.get("scenario_id", "unknown"))
            device_id = str(acknowledgment.get("device_id", "unknown"))
            self._publish(client, f"{self.topic_root}/{scenario_id}/devices/{device_id}/acks", acknowledgment, qos=1)
            if state is not None:
                self._publish(client, f"{self.topic_root}/{scenario_id}/devices/{device_id}/state", state, qos=1, retain=True)
        except Exception:
            logger.exception("MQTT command handler failed for %s", message.topic)

    @staticmethod
    def _publish(client: mqtt.Client | None, topic: str, payload: dict[str, Any], qos: int, retain: bool = False) -> bool:
        if client is None:
            return False
        try:
            info = client.publish(topic, json.dumps(payload, separators=(",", ":"), ensure_ascii=False), qos=qos, retain=retain)
            return info.rc == mqtt.MQTT_ERR_SUCCESS
        except Exception:
            logger.exception("MQTT publish failed for %s", topic)
            return False

    def publish_telemetry(self, payload: dict[str, Any]) -> tuple[bool, str]:
        topic = f"{self.topic_root}/{payload['scenario_id']}/devices/{payload['device_id']}/telemetry"
        return self._publish(self.client if self.connected else None, topic, payload, qos=1), topic

    def publish_command(self, payload: dict[str, Any]) -> tuple[bool, str]:
        topic = f"{self.topic_root}/{payload['scenario_id']}/devices/{payload['device_id']}/commands"
        return self._publish(self.client if self.connected else None, topic, payload, qos=1), topic

    def status(self) -> dict[str, Any]:
        return {
            "enabled": self.enabled,
            "connected": self.connected,
            "device_simulator_enabled": self.simulator_enabled,
            "device_simulator_connected": self.simulator_connected,
            "host": self.host,
            "port": self.port,
            "topic_root": self.topic_root,
        }


mqtt_bridge = MqttBridge()
