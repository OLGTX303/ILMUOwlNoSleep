using UnityEngine;

namespace Twin
{
    // Roam mode: hold right mouse to look, WASD move, Q/E down/up, Shift fast, scroll to dolly.
    // Focus(device) flies to a close-up (micro view); Tab returns to the start pose (macro view).
    // Uses the legacy Input Manager: set Player > Active Input Handling to "Both" on Unity 6.
    public class RoamCamera : MonoBehaviour
    {
        public float speed = 6f, lookSensitivity = 3f, flySeconds = 0.6f;

        Vector3 homePos; Quaternion homeRot;
        Vector3 flyFromPos, flyToPos; Quaternion flyFromRot, flyToRot;
        float flyT = 1f, yaw, pitch;

        void Start()
        {
            homePos = transform.position; homeRot = transform.rotation;
            SyncAngles();
        }

        void SyncAngles() { var e = transform.eulerAngles; yaw = e.y; pitch = e.x > 180 ? e.x - 360 : e.x; }

        public void Focus(Transform target)
        {
            var b = new Bounds(target.position, Vector3.one * 0.5f);
            foreach (var r in target.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            float dist = Mathf.Max(2f, b.extents.magnitude * 2.5f);
            var dir = (transform.position - b.center); dir.y = 0;
            dir = dir.sqrMagnitude < 0.01f ? -Vector3.forward : dir.normalized;
            var pos = b.center + dir * dist + Vector3.up * dist * 0.5f;
            FlyTo(pos, Quaternion.LookRotation(b.center - pos));
        }

        public void Home() => FlyTo(homePos, homeRot);

        // Zone preset: frame a group of objects (devices sharing a location).
        public void FocusBounds(Bounds b)
        {
            float dist = Mathf.Max(3f, b.extents.magnitude * 2.2f);
            var dir = transform.position - b.center; dir.y = 0;
            dir = dir.sqrMagnitude < 0.01f ? -Vector3.forward : dir.normalized;
            var pos = b.center + dir * dist + Vector3.up * dist * 0.6f;
            FlyTo(pos, Quaternion.LookRotation(b.center - pos));
        }

        void FlyTo(Vector3 p, Quaternion r)
        {
            flyFromPos = transform.position; flyFromRot = transform.rotation;
            flyToPos = p; flyToRot = r; flyT = 0f;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab)) Home();

            if (flyT < 1f)
            {
                flyT = Mathf.Min(1f, flyT + Time.deltaTime / flySeconds);
                float s = Mathf.SmoothStep(0, 1, flyT);
                transform.SetPositionAndRotation(Vector3.Lerp(flyFromPos, flyToPos, s), Quaternion.Slerp(flyFromRot, flyToRot, s));
                if (flyT >= 1f) SyncAngles();
                return;
            }

            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * lookSensitivity;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * lookSensitivity, -89f, 89f);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            }

            var move = new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical"));
            if (Input.GetKey(KeyCode.E)) move.y += 1;
            if (Input.GetKey(KeyCode.Q)) move.y -= 1;
            move = transform.TransformDirection(move) + transform.forward * Input.mouseScrollDelta.y * 5f;
            float k = speed * (Input.GetKey(KeyCode.LeftShift) ? 3f : 1f);
            transform.position += move * k * Time.deltaTime;
        }
    }
}
