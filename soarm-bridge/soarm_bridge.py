"""Bridge between the Unity twin's SO-ARM101 (device robot-arm-01) and a real SO-ARM101 via LeRobot.

  mirror  real arm -> twin   (publishes measured joints; set the twin arm's link mode to "mirror")
  drive   twin -> real arm   (follows the twin's joint targets; set the twin arm's link mode to "drive")

Topics (proposed by C, in addition to spec section 6):
  platform/v1/{scenario}/devices/{device}/joints/target   twin -> bridge  {"joints": {...}, "estop": bool, ...}
  platform/v1/{scenario}/devices/{device}/joints/state    bridge -> twin  {"joints": {...}, "source": "real", ...}
Joint values on MQTT are in the TWIN convention (0 = straight up, degrees; gripper 0 closed .. 100 open).
calibration.json maps them to the real arm: real = sign * twin + offset, then clamped to [min, max].

  python soarm_bridge.py --dry-run --mode drive                      # no hardware: fake arm
  python soarm_bridge.py --port COM5 --mode mirror                   # real arm -> twin
  python soarm_bridge.py --port COM5 --mode drive --enable-motion    # twin moves the real arm
"""
import argparse
import json
import logging
import os
import time
from datetime import datetime, timezone

JOINTS = ["shoulder_pan", "shoulder_lift", "elbow_flex", "wrist_flex", "wrist_roll", "gripper"]
# ponytail: identity mapping with conservative limits; calibrate per arm (see README) before --enable-motion.
DEFAULT_CAL = {
    "shoulder_pan": {"sign": 1, "offset": 0, "min": -110, "max": 110},
    "shoulder_lift": {"sign": 1, "offset": 0, "min": -100, "max": 100},
    "elbow_flex": {"sign": 1, "offset": 0, "min": -100, "max": 100},
    "wrist_flex": {"sign": 1, "offset": 0, "min": -100, "max": 100},
    "wrist_roll": {"sign": 1, "offset": 0, "min": -150, "max": 150},
    "gripper": {"sign": 1, "offset": 0, "min": 0, "max": 100},
}
log = logging.getLogger("soarm-bridge")


def now():
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%S.%f")[:-3] + "Z"


def twin_to_real(joints, cal):
    out = {}
    for j in JOINTS:
        if j in joints:
            c = cal[j]
            out[j] = min(c["max"], max(c["min"], c["sign"] * float(joints[j]) + c["offset"]))
    return out


def real_to_twin(joints, cal):
    return {j: (float(joints[j]) - cal[j]["offset"]) * cal[j]["sign"] for j in JOINTS if j in joints}


def step_limit(current, target, max_step):
    """Move each joint at most max_step degrees from where the arm is now (servo-safe ramp)."""
    out = {}
    for j, t in target.items():
        c = current.get(j, t)
        out[j] = c + max(-max_step, min(max_step, t - c))
    return out


class FakeArm:
    """Stands in for the real arm in --dry-run and tests: reaches commanded joints instantly."""

    def __init__(self):
        self.pos = {j: 0.0 for j in JOINTS}

    def connect(self):
        pass

    def read(self):
        return dict(self.pos)

    def write(self, joints):
        self.pos.update(joints)

    def disconnect(self):
        pass


class LeRobotArm:
    """SO-101 follower through LeRobot (pip install lerobot[feetech]); joints in degrees, gripper 0-100."""

    def __init__(self, port, robot_id):
        from lerobot.robots.so101_follower import SO101Follower, SO101FollowerConfig  # lazy: only with hardware
        self.robot = SO101Follower(SO101FollowerConfig(port=port, id=robot_id, use_degrees=True))

    def connect(self):
        self.robot.connect()  # uses LeRobot's calibration for this robot id; runs calibration the first time

    def read(self):
        obs = self.robot.get_observation()
        return {j: float(obs[f"{j}.pos"]) for j in JOINTS if f"{j}.pos" in obs}

    def write(self, joints):
        self.robot.send_action({f"{j}.pos": v for j, v in joints.items()})

    def disconnect(self):
        self.robot.disconnect()  # LeRobot disables torque on disconnect by default


class Bridge:
    def __init__(self, arm, publish, mode, cal, enable_motion, max_step=3.0, stale_after=0.5):
        self.arm, self.publish, self.mode, self.cal = arm, publish, mode, cal
        self.enable_motion, self.max_step, self.stale_after = enable_motion, max_step, stale_after
        self.target, self.target_at, self.estop = None, 0.0, False

    def on_target(self, payload, t=None):
        try:
            msg = json.loads(payload)
        except (ValueError, TypeError):
            return
        if not isinstance(msg.get("joints"), dict):
            return
        self.estop = bool(msg.get("estop"))
        self.target, self.target_at = msg["joints"], time.monotonic() if t is None else t

    def tick(self, t=None):
        """One control step: read the real arm, publish it (twin convention), and in drive mode move toward the target."""
        t = time.monotonic() if t is None else t
        real = self.arm.read()
        self.publish(json.dumps({"schema_version": "1.0", "occurred_at": now(), "source": "real",
                                 "joints": {j: round(v, 2) for j, v in real_to_twin(real, self.cal).items()}}))
        if self.mode != "drive" or not self.enable_motion or self.estop or self.target is None:
            return None
        if t - self.target_at > self.stale_after:  # watchdog: twin went quiet, hold position
            return None
        cmd = step_limit(real, twin_to_real(self.target, self.cal), self.max_step)
        self.arm.write(cmd)
        return cmd


def load_cal(path):
    cal = json.loads(json.dumps(DEFAULT_CAL))
    if path and os.path.exists(path):
        for j, v in json.load(open(path)).items():
            if j in cal:
                cal[j].update(v)
    return cal


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--mode", choices=["mirror", "drive"], default="mirror")
    ap.add_argument("--port", help="serial port of the SO-101 follower, e.g. COM5 or /dev/ttyACM0")
    ap.add_argument("--robot-id", default="twin_so101")
    ap.add_argument("--dry-run", action="store_true", help="fake arm, no hardware")
    ap.add_argument("--enable-motion", action="store_true", help="required for drive mode on real hardware")
    ap.add_argument("--calibration", default=os.path.join(os.path.dirname(__file__), "calibration.json"))
    ap.add_argument("--hz", type=float, default=30)
    ap.add_argument("--max-step", type=float, default=3.0, help="max degrees per tick per joint")
    ap.add_argument("--mqtt-host", default=os.getenv("TWIN_MQTT_HOST", "localhost"))
    ap.add_argument("--mqtt-port", type=int, default=int(os.getenv("TWIN_MQTT_PORT", "1883")))
    ap.add_argument("--scenario", default="smart-sorting")
    ap.add_argument("--device", default="robot-arm-01")
    a = ap.parse_args()
    logging.basicConfig(level=logging.INFO)
    if not a.dry_run and not a.port:
        ap.error("--port is required unless --dry-run")

    import paho.mqtt.client as mqtt
    base = f"platform/v1/{a.scenario}/devices/{a.device}/joints"
    client = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2, client_id=f"soarm-bridge-{os.getpid()}")
    arm = FakeArm() if a.dry_run else LeRobotArm(a.port, a.robot_id)
    bridge = Bridge(arm, lambda p: client.publish(f"{base}/state", p, qos=0), a.mode, load_cal(a.calibration),
                    enable_motion=a.enable_motion or a.dry_run, max_step=a.max_step)
    client.on_connect = lambda c, *_: c.subscribe(f"{base}/target", qos=0)
    client.on_message = lambda _c, _u, m: bridge.on_target(m.payload)
    client.connect_async(a.mqtt_host, a.mqtt_port)
    client.loop_start()
    arm.connect()
    log.info("%s mode, %s, %s Hz on %s", a.mode, "dry run" if a.dry_run else a.port, a.hz, base)
    try:
        while True:
            bridge.tick()
            time.sleep(1 / a.hz)
    except KeyboardInterrupt:
        pass
    finally:
        arm.disconnect()
        client.loop_stop()


if __name__ == "__main__":
    main()
