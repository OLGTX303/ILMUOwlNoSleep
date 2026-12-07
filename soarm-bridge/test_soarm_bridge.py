"""No hardware, no broker: python test_soarm_bridge.py"""
import json

from soarm_bridge import DEFAULT_CAL, Bridge, FakeArm, real_to_twin, step_limit, twin_to_real

cal = json.loads(json.dumps(DEFAULT_CAL))
cal["shoulder_lift"].update(sign=-1, offset=10)


def check(ok, what):
    assert ok, "FAIL: " + what
    print("ok  ", what)


r = twin_to_real({"shoulder_lift": 30, "gripper": 150}, cal)
check(r == {"shoulder_lift": -20, "gripper": 100}, "twin -> real applies sign/offset and clamps")
check(real_to_twin(twin_to_real({"shoulder_lift": 30}, cal), cal) == {"shoulder_lift": 30}, "round trip inside limits")
check(step_limit({"elbow_flex": 0}, {"elbow_flex": 50}, 3) == {"elbow_flex": 3}, "step limit ramps")

sent = []
arm = FakeArm()
b = Bridge(arm, sent.append, "drive", cal, enable_motion=True, max_step=5)
check(b.tick(t=0) is None and json.loads(sent[-1])["source"] == "real", "no target yet: publishes state, sends nothing")
b.on_target(json.dumps({"joints": {"elbow_flex": 40}, "estop": False}), t=0)
check(b.tick(t=0.1) == {"elbow_flex": 5}, "drive moves toward the target, rate limited")
check(b.tick(t=1.0) is None, "stale target (watchdog) holds position")
b.on_target(json.dumps({"joints": {"elbow_flex": 40}, "estop": True}), t=1.0)
check(b.tick(t=1.05) is None, "estop from the twin stops motion")
b.on_target("not json")
check(b.estop, "garbage payload ignored")

m = Bridge(FakeArm(), sent.append, "mirror", cal, enable_motion=True)
m.arm.write({"shoulder_lift": -20})
m.on_target(json.dumps({"joints": {"elbow_flex": 40}}), t=0)
check(m.tick(t=0) is None and json.loads(sent[-1])["joints"]["shoulder_lift"] == 30, "mirror never moves the arm, reports twin convention")

off = Bridge(FakeArm(), sent.append, "drive", cal, enable_motion=False)
off.on_target(json.dumps({"joints": {"elbow_flex": 40}}), t=0)
check(off.tick(t=0) is None, "drive without --enable-motion stays still")
print("all soarm-bridge checks passed")
