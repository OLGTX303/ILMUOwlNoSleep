using System;
using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Scaled-up SO-ARM101 (TheRobotStudio / Hugging Face LeRobot, 5 DOF + gripper) running a pick-and-place sim.
    // Built from the official URDF + STL (so101_new_calib): joint names, axes, zero pose and limits match the real arm,
    // so twin degrees = LeRobot degrees (zero = middle of each joint's range). Gripper 0 (closed) .. 100 (open).
    //
    // Link modes (reserved real-robot API, see soarm-bridge/):
    //   sim    twin only
    //   drive  twin publishes joint targets on .../devices/{id}/joints/target (20 Hz) for the real arm to follow
    //   mirror twin follows the real arm's .../devices/{id}/joints/state
    public class SoArm101 : TwinDevice
    {
        public static readonly string[] Joints = { "shoulder_pan", "shoulder_lift", "elbow_flex", "wrist_flex", "wrist_roll", "gripper" };
        // URDF limits (degrees); gripper in LeRobot percent.
        static readonly float[] Min = { -110, -100, -96.8f, -95, -157.2f, 0 };
        static readonly float[] Max = { 110, 100, 96.8f, 95, 162.8f, 100 };
        public float[] home = { 0, -60, 60, 60, 0, 30 };

        [Header("Joint pivots from the URDF (rotate about axes[i]); tip = gripper_frame_link")]
        public Transform[] pivots = new Transform[6];
        public Vector3[] axes = new Vector3[6];
        public Transform tip;
        // Measured on the SO101 STLs (tip-local, metres before scaling): the fixed jaw's inner face lies on tip z = 0 and the
        // moving jaw opens toward -z; the fingers span tip y -0.03..0. Grasp centre = middle of a 44 mm (scaled 0.22 m) parcel.
        public Vector3 graspLocal = new Vector3(0, -0.015f, -0.022f);
        [Tooltip("Gripper % where the jaws touch the parcel (gap 44.6 mm at 30%). Closing further would pass through it.")]
        public float gripOnItem = 30f, gripOpen = 60f;
        public Vector3 Grasp => tip.TransformPoint(graspLocal);
        [Header("Cell")]
        public Transform pickPoint, placePoint;
        public Conveyor conveyor;
        public float jointSpeed = 90f; // deg/s
        public float publishHz = 20f;

        public enum Link { Sim, Drive, Mirror }
        public Link link = Link.Sim;
        public bool running = true;

        readonly float[] cur = new float[6], real = new float[6];
        [NonSerialized] public readonly float[] target = new float[6];
        float realAt = -1, publishTimer;
        bool estop;
        int cycles;
        Transform held;
        Coroutine loop;

        public override string[] Actions => new[] { "start", "stop", "emergency_stop", "reset", "home", "set_joints", "gripper", "set_link_mode" };
        public override string Summary => "Scaled-up SO-ARM101 6-axis robot arm (5 DOF + gripper) picking items off the conveyor into the bin. Can drive or mirror a real SO-ARM101.";

        public override (string what, JObject parameters) Describe(string action)
        {
            switch (action)
            {
                case "start": return ("start the automatic pick-and-place cycle", null);
                case "stop": return ("stop the cycle and hold the current pose", null);
                case "emergency_stop": return ("halt immediately; stays locked until reset (the real arm stops following too)", null);
                case "reset": return ("clear a latched emergency stop (does not restart)", null);
                case "home": return ("move to the home pose", null);
                case "gripper": return ("open or close the gripper", Param("position", "number", "0 = closed, 100 = fully open", 0, 100));
                case "set_link_mode":
                    return ("choose whether the twin drives or mirrors a real SO-ARM101", new JObject
                    {
                        ["type"] = "object", ["required"] = new JArray("mode"),
                        ["properties"] = new JObject { ["mode"] = new JObject { ["type"] = "string", ["enum"] = new JArray("sim", "drive", "mirror"), ["description"] = "sim: twin only; drive: real arm follows the twin; mirror: twin follows the real arm" } },
                    });
                default:
                    var props = new JObject();
                    for (int i = 0; i < 6; i++)
                        props[Joints[i]] = new JObject { ["type"] = "number", ["minimum"] = Min[i], ["maximum"] = Max[i], ["description"] = i == 5 ? "gripper opening %" : "joint angle, degrees" };
                    return ("move one or more joints to absolute positions (stops the automatic cycle)", new JObject { ["type"] = "object", ["properties"] = props });
            }
        }

        public override string Reject(string action, JObject p)
        {
            var baseErr = base.Reject(action, p);
            if (baseErr != null) return baseErr;
            bool motion = action is "start" or "home" or "set_joints" or "gripper";
            if (motion && estop) return "emergency stop latched, send reset first";
            if (motion && link == Link.Mirror) return "arm is mirroring the real robot; set_link_mode to sim or drive first";
            if (action == "set_link_mode")
                return (string)p["mode"] is "sim" or "drive" or "mirror" ? null : "set_link_mode needs parameters.mode = sim | drive | mirror";
            if (action == "gripper") return Num(p["position"], 0, 100) ? null : "gripper needs parameters.position 0-100";
            if (action == "set_joints")
            {
                if (!p.Properties().Any()) return "set_joints needs at least one joint";
                foreach (var prop in p.Properties())
                {
                    int i = Array.IndexOf(Joints, prop.Name);
                    if (i < 0) return $"unknown joint '{prop.Name}'; valid: {string.Join(", ", Joints)}";
                    if (!Num(prop.Value, Min[i], Max[i])) return $"{prop.Name} must be a number {Min[i]}..{Max[i]}";
                }
            }
            return null;
        }

        static bool Num(JToken v, float min, float max) =>
            v != null && v.Type is JTokenType.Integer or JTokenType.Float && (float)v >= min && (float)v <= max;

        public override IEnumerator Run(string action, JObject p)
        {
            switch (action)
            {
                case "start": running = true; Restart(); break;
                case "stop": Halt(); break;
                case "emergency_stop": Halt(); estop = true; Array.Copy(cur, target, 6); PublishTarget(); break;
                case "reset": estop = false; break;
                case "set_link_mode": link = (string)p["mode"] == "drive" ? Link.Drive : (string)p["mode"] == "mirror" ? Link.Mirror : Link.Sim; if (link == Link.Mirror) Halt(); break;
                case "home": Halt(); Array.Copy(home, target, 6); yield return Reached(); break;
                case "gripper": target[5] = (float)p["position"]; yield return Reached(); break;
                case "set_joints":
                    Halt();
                    foreach (var prop in p.Properties()) target[Array.IndexOf(Joints, prop.Name)] = (float)prop.Value;
                    yield return Reached();
                    break;
            }
            StateChanged();
        }

        void Halt() { running = false; if (loop != null) StopCoroutine(loop); loop = null; }
        void Restart() { if (loop != null) StopCoroutine(loop); loop = StartCoroutine(Cycle()); }

        void Start()
        {
            Array.Copy(home, cur, 6); Array.Copy(home, target, 6);
            Pose();
            if (running) Restart();
        }

        void Update()
        {
            if (link == Link.Mirror && realAt >= 0)
                for (int i = 0; i < 6; i++) cur[i] = Mathf.Lerp(cur[i], real[i], Time.deltaTime * 15f);
            else if (!estop)
                for (int i = 0; i < 6; i++) cur[i] = Mathf.MoveTowards(cur[i], target[i], jointSpeed * (i == 5 ? 2f : 1f) * Time.deltaTime);
            Pose();

            if (link == Link.Drive && (publishTimer -= Time.deltaTime) <= 0) { publishTimer = 1f / publishHz; PublishTarget(); }
        }

        void Pose() => Set(cur);

        public void Set(float[] q)
        {
            for (int i = 0; i < 5; i++) pivots[i].localRotation = Quaternion.AngleAxis(q[i], axes[i]);
            // ponytail: gripper percent -> jaw degrees 1:1 (URDF jaw travels -10..100 deg); calibrate against the real jaw.
            pivots[5].localRotation = Quaternion.AngleAxis(q[5], axes[5]);
        }

        // Numeric IK on the real kinematic chain: place the gripper tip at `world`, fingers pointing down.
        // Coarse pan search, then pattern search over pan/lift/elbow/wrist_flex within the URDF limits.
        // ponytail: ~1-2k forward-kinematics evaluations per call; fine for a handful of waypoints per cycle.
        public void Aim(Vector3 world)
        {
            var q = (float[])target.Clone();
            float Cost(float[] t)
            {
                Set(t);
                var approach = (tip.position - pivots[4].position).normalized;
                float scale = transform.lossyScale.y;
                return (Grasp - world).sqrMagnitude / (scale * scale) * 400f + (approach - Vector3.down).sqrMagnitude;
            }
            float best = float.MaxValue, bestPan = q[0];
            for (float p = Min[0]; p <= Max[0]; p += 10) { q[0] = p; float c = Cost(q); if (c < best) { best = c; bestPan = p; } }
            q[0] = bestPan; best = Cost(q);
            for (float step = 12f; step > 0.05f; step *= 0.5f)
                for (bool improved = true; improved;)
                {
                    improved = false;
                    for (int i = 0; i < 4; i++)
                        foreach (var dir in new[] { step, -step })
                        {
                            float old = q[i];
                            q[i] = Mathf.Clamp(old + dir, Min[i], Max[i]);
                            float c = Cost(q);
                            if (c < best - 1e-6f) { best = c; improved = true; } else q[i] = old;
                        }
                }
            Array.Copy(q, target, 4);
            target[4] = 0;
            Set(cur); // IK only probes poses; the arm still moves there at joint speed
        }

        IEnumerator Reached()
        {
            while (link != Link.Mirror && !estop && Enumerable.Range(0, 6).Any(i => Mathf.Abs(cur[i] - target[i]) > 0.5f)) yield return null;
        }

        IEnumerator MoveTo(Vector3 world, float gripper) { Aim(world); target[5] = gripper; yield return Reached(); }

        IEnumerator Cycle()
        {
            var up = Vector3.up * 0.45f;
            while (true)
            {
                yield return MoveTo(pickPoint.position + up, gripOpen);
                // Take the next item arriving at the pick point; the conveyor stops moving it once claimed.
                Transform item = null;
                for (float t = 0; t < 10f && item == null; t += Time.deltaTime)
                {
                    item = conveyor != null ? conveyor.items.FirstOrDefault(it => it != null && !conveyor.held.Contains(it) && Vector3.Distance(it.position, pickPoint.position) < 0.3f) : null;
                    if (item == null) yield return null;
                }
                if (item == null) continue;
                conveyor.held.Add(item);
                float beltY = item.position.y;
                // Straddle the parcel with open jaws, close until they touch it, then it rides between the fingers.
                yield return MoveTo(item.position + up, gripOpen);
                yield return MoveTo(item.position, gripOpen);
                yield return MoveTo(item.position, gripOnItem);
                held = item; item.SetParent(tip, true);
                yield return MoveTo(pickPoint.position + up, gripOnItem);
                yield return MoveTo(placePoint.position + up, gripOnItem);
                yield return MoveTo(placePoint.position + Vector3.up * 0.15f, gripOnItem);
                yield return MoveTo(placePoint.position + Vector3.up * 0.15f, gripOpen);
                item.SetParent(conveyor.transform.parent, true);
                held = null;
                cycles++;
                StateChanged();
                StartCoroutine(BackToBelt(item, beltY));
                yield return MoveTo(placePoint.position + up, gripOpen);
            }
        }

        // ponytail: items recycle to the start of the belt so the demo runs forever.
        IEnumerator BackToBelt(Transform item, float y)
        {
            // Released parcel falls into the bin (ponytail: scripted fall, no rigidbodies; floor = placePoint - 0.45 m).
            float floor = placePoint.position.y - 0.45f, v = 0;
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                v += 9.81f * Time.deltaTime;
                var p = item.position; p.y = Mathf.Max(floor, p.y - v * Time.deltaTime); item.position = p;
                yield return null;
            }
            var start = conveyor.transform.TransformPoint(0, 0, -0.48f);
            item.position = new Vector3(start.x, y, start.z);
            item.rotation = conveyor.transform.rotation;
            conveyor.held.Remove(item);
        }

        // ---- real robot link ----
        // Called by TwinBridge for .../devices/{id}/joints/state (from soarm-bridge). Values in twin convention.
        public void OnRealJoints(JObject msg)
        {
            if (msg["joints"] is not JObject j) return;
            for (int i = 0; i < 6; i++) if (j[Joints[i]] != null) real[i] = (float)j[Joints[i]];
            realAt = Time.time;
        }

        void PublishTarget()
        {
            if (TwinBridge.Instance == null) return;
            var joints = new JObject();
            for (int i = 0; i < 6; i++) joints[Joints[i]] = Math.Round(target[i], 2);
            TwinBridge.Instance.Publish(Topics.JointTarget(TwinBridge.Instance.scenarioId, deviceId), new JObject
            {
                ["schema_version"] = Envelope.SchemaVersion, ["device_id"] = deviceId, ["occurred_at"] = Envelope.Now(),
                ["simulation"] = true, ["estop"] = estop, ["joints"] = joints,
            }, false);
        }

        public override void Readings(JObject r)
        {
            for (int i = 0; i < 6; i++) r[Joints[i]] = Envelope.Reading(cur[i], i == 5 ? "%" : "deg");
            r["cycles"] = Envelope.Reading(cycles, "count");
        }

        public override JObject State()
        {
            var joints = new JObject();
            for (int i = 0; i < 6; i++) joints[Joints[i]] = Math.Round(cur[i], 1);
            return new JObject
            {
                ["running"] = running, ["estop"] = estop, ["cycles"] = cycles, ["holding_item"] = held != null,
                ["link_mode"] = link.ToString().ToLowerInvariant(), ["real_arm_seen"] = realAt >= 0 && Time.time - realAt < 2f, ["joints"] = joints,
            };
        }
    }
}
