using System.Collections.Generic;
using UnityEngine;

namespace Twin
{
    // Press F to switch between the realistic view and an autopilot-style visualisation:
    // dark world, white vehicles, smart devices glowing cyan (bloom picks up the emission).
    public class TwinStyle : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.F;
        public bool fsd;
        public Color world = new Color(.07f, .08f, .1f), vehicle = new Color(.85f, .87f, .9f), device = new Color(.1f, .75f, 1f);

        static readonly string[] Vehicles = { "Car", "Taxi", "Van", "SUV", "Police" };
        readonly Dictionary<Renderer, Material[]> original = new Dictionary<Renderer, Material[]>();
        Material worldMat, vehicleMat, deviceMat;
        CameraClearFlags clear; Color bg; bool fog; Material sky;

        void Update()
        {
            if (Input.GetKeyDown(toggleKey)) Apply(!fsd);
        }

        public void Apply(bool on)
        {
            fsd = on;
            var cam = Camera.main;
            if (on)
            {
                // ponytail: shader looked up by name; add the materials to a Resources folder if a player build strips URP/Lit.
                worldMat ??= Make(world, 0); vehicleMat ??= Make(vehicle, 0); deviceMat ??= Make(device, 3f);
                clear = cam.clearFlags; bg = cam.backgroundColor; fog = RenderSettings.fog; sky = RenderSettings.skybox;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; RenderSettings.fog = false;
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r is ParticleSystemRenderer || r.GetComponent<TextMesh>() != null) continue;
                    original[r] = r.sharedMaterials;
                    var m = r.GetComponentInParent<TwinDevice>() != null ? deviceMat : IsVehicle(r.transform) || r.name == "LaneMark" ? vehicleMat : worldMat;
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = m;
                    r.sharedMaterials = mats;
                }
            }
            else
            {
                foreach (var kv in original) if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
                original.Clear();
                if (cam != null) { cam.clearFlags = clear; cam.backgroundColor = bg; }
                RenderSettings.fog = fog; RenderSettings.skybox = sky;
            }
        }

        static bool IsVehicle(Transform t)
        {
            for (; t != null; t = t.parent)
                foreach (var v in Vehicles) if (t.name == v) return true;
            return false;
        }

        static Material Make(Color c, float glow)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader) { color = c };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.6f);
            if (glow > 0) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * glow); }
            return m;
        }
    }
}
