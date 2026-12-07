# soarm-bridge — real SO-ARM101 ↔ Unity twin

Connects a real SO-101 follower arm (via Hugging Face LeRobot) to the twin's `robot-arm-01` over MQTT.

| Topic | Direction |
|---|---|
| `platform/v1/smart-sorting/devices/robot-arm-01/joints/target` | twin → bridge (drive mode) |
| `platform/v1/smart-sorting/devices/robot-arm-01/joints/state` | bridge → twin (always) |

Joints are in degrees, using LeRobot names (`shoulder_pan` … `wrist_roll`). `gripper` is 0–100 %.

```powershell
pip install -r requirements.txt            # paho-mqtt; add lerobot[feetech] for the real arm
python test_soarm_bridge.py                # no hardware, no broker
python soarm_bridge.py --dry-run           # fake arm, publishes state
python soarm_bridge.py --mode mirror --port COM5
python soarm_bridge.py --mode drive --port COM5 --enable-motion
```

Safety:
- The arm only moves in `drive` mode and only with `--enable-motion`.
- Each tick may move at most `--max-step` degrees.
- If the twin's target is older than 0.5 s, the arm holds its position.
- An estop from the twin stops all motion.

Run LeRobot calibration (`lerobot-calibrate`) first. The twin uses the URDF zero (middle of each joint's range),
the same as LeRobot degrees, so `calibration.json` is identity. Change `sign` or `offset` per joint if your arm differs.
