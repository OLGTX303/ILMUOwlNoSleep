using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Twin.Devices
{
    // Simulated camera: publishes pose/intrinsics + a sim:// frame reference (no raw frames, see spec 6.3).
    [RequireComponent(typeof(Camera))]
    public class TwinCamera : TwinDevice
    {
        public int width = 1280, height = 720;
        public float metadataInterval = 1f;
        long frame;

        public override string[] Actions => new[] { "capture" };
        public override string Summary => "Virtual surveillance camera; publishes frame references and pose for AI recognition.";
        public override (string what, JObject parameters) Describe(string action) => ("publish a new frame reference now", null);

        void Start() { InvokeRepeating(nameof(Publish), 1f, metadataInterval); }

        public override IEnumerator Run(string action, JObject p) { Publish(); yield break; }

        void Publish()
        {
            var b = TwinBridge.Instance;
            if (b == null) return;
            var t = transform; var e = t.eulerAngles;
            b.Publish(Topics.CameraMetadata(b.scenarioId, deviceId),
                Envelope.CameraMetadata(b.scenarioId, deviceId, ++frame, width, height,
                    t.position.x, t.position.y, t.position.z, e.x, e.y, e.z, GetComponent<Camera>().fieldOfView), false);
        }

        public override JObject State() => new JObject { ["last_frame"] = frame, ["width"] = width, ["height"] = height };
    }
}
