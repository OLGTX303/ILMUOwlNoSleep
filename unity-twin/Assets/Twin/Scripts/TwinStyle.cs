using System;
using UnityEngine;

namespace Twin
{
    // Press F for the autopilot view: chase camera behind the simulated ego car, its planned path, and a driving HUD.
    // Lighting comes from DayCycle (follows the clock), so this works at any time of day. F again: back to roam view.
    public class TwinStyle : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.F;
        public bool fsd;
        public static bool Autopilot { get; private set; }

        EgoDrive ego;
        RoamCamera roam;

        void Start() { if (fsd) Apply(true); }

        void Update()
        {
            if (Input.GetKeyDown(toggleKey)) Apply(!fsd);
        }

        void LateUpdate()
        {
            if (fsd && ego != null) Chase(Time.deltaTime * 4f);
        }

        public void Apply(bool on)
        {
            fsd = on; Autopilot = on;
            ego = FindFirstObjectByType<EgoDrive>();
            var cam = Camera.main;
            roam = cam != null ? cam.GetComponent<RoamCamera>() : null;
            if (roam != null)
            {
                roam.enabled = !(on && ego != null);
                if (!on && Application.isPlaying) roam.Home();
            }
            if (ego != null) { ego.Visuals(); if (on) Chase(1f); }
        }

        // Third-person camera behind and above the ego car, looking down the road.
        void Chase(float t)
        {
            var cam = Camera.main.transform;
            var e = ego.transform;
            var pos = e.position - e.forward * 8.5f + Vector3.up * 4.2f;
            var rot = Quaternion.LookRotation(e.position + e.forward * 9f - pos);
            cam.position = Vector3.Lerp(cam.position, pos, Mathf.Clamp01(t));
            cam.rotation = Quaternion.Slerp(cam.rotation, rot, Mathf.Clamp01(t));
        }

        // ---------- HUD ----------
        GUIStyle big, small, blue, card, sign;

        void OnGUI()
        {
            if (!fsd || ego == null) return;
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = 64, normal = { textColor = Color.white } };
                small = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, normal = { textColor = new Color(.9f, .92f, .95f) } };
                blue = new GUIStyle(small) { fontSize = 17, fontStyle = FontStyle.Bold, normal = { textColor = new Color(.3f, .6f, 1f) } };
                sign = new GUIStyle(GUI.skin.box) { fontSize = 11, richText = true, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.black, background = Tex(Color.white) } };
                card = new GUIStyle(GUI.skin.box) { normal = { background = Tex(new Color(.08f, .09f, .11f, .82f)) } };
            }
            // Backing panel keeps the HUD readable on a bright daytime road.
            GUI.Box(new Rect(10, 10, 300, 240), GUIContent.none, card);
            float x = 24, y = 18;
            GUI.Label(new Rect(x, y, 120, 20), "<b>P R N <color=#4da3ff>D</color></b>", small);
            GUI.Label(new Rect(x - 4, y + 14, 160, 80), Mathf.RoundToInt(ego.Speed * 2.237f).ToString(), big);
            GUI.Label(new Rect(x, y + 88, 80, 20), "MPH", small);
            GUI.Label(new Rect(x, y + 116, 200, 24), "Self-Driving", blue);
            GUI.Label(new Rect(x, y + 138, 280, 20), "Simulation · " + ego.destination, small);
            GUI.Box(new Rect(x, y + 168, 44, 50), $"SPEED\nLIMIT\n<size=18><b>{ego.speedLimitMph}</b></size>", sign);
            GUI.Box(new Rect(Screen.width - 230, 10, 220, 30), GUIContent.none, card);
            GUI.Label(new Rect(Screen.width - 220, 15, 210, 20), $"{DateTime.Now:h:mm tt}   {DayCycle.Phase}   twin: sim", small);

            float w = 380, h = 74;
            var r = new Rect((Screen.width - w) / 2, Screen.height - h - 40, w, h);
            GUI.Box(r, GUIContent.none, card);
            float miles = ego.Remaining / 1609f, min = ego.Remaining / Mathf.Max(ego.maxSpeed, 0.1f) / 60f;
            GUI.Label(new Rect(r.x + 16, r.y + 10, 240, 22), $"<size=16>{ego.destination}</size>", small);
            GUI.Label(new Rect(r.x + 16, r.y + 38, 240, 22), string.IsNullOrEmpty(ego.Status) ? "On route" : ego.Status, blue);
            GUI.Label(new Rect(r.xMax - 120, r.y + 10, 110, 22), $"{Mathf.CeilToInt(min)} min  {miles:0.00} mi", small);
        }

        static Texture2D Tex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
    }
}
