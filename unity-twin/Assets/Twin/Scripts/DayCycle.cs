using System;
using System.Collections.Generic;
using UnityEngine;

namespace Twin
{
    // Time of day that follows the PC clock (or a fixed hour): sun path, sky, ambient, fog, and at dusk the
    // street lamps, neon and lit windows. T cycles Auto -> morning -> noon -> afternoon -> evening -> night.
    // AI agents set it through the twin/view topic: {"action":"time","hour":20} or {"action":"time","mode":"auto"}.
    public class DayCycle : MonoBehaviour
    {
        public KeyCode cycleKey = KeyCode.T;
        [Tooltip("-1 = follow the clock; 0-24 = fixed hour.")] public float hourOverride = -1;
        [Tooltip("Sunrise / sunset hours (local).")] public float sunrise = 6.2f, sunset = 19.2f;
        [Tooltip("Compass rotation of the sun path, degrees.")] public float northOffset = 30f;

        public static bool LampsOn { get; private set; }
        public static float Hour { get; private set; } = 12;
        // 0 at night, 1 at noon: drives the simulated light sensors.
        public static float Daylight => Mathf.Clamp01(Mathf.Sin((Hour - 6f) / 12f * Mathf.PI));
        public static string Phase => Hour < 5 || Hour >= 20.5f ? "Night" : Hour < 10.5f ? "Morning" : Hour < 13.5f ? "Noon" : Hour < 17.5f ? "Afternoon" : "Evening";

        static readonly float[] Presets = { -1, 7.5f, 12.5f, 15.5f, 18.8f, 22.5f };
        int preset;
        Light sun;
        Material sky;
        readonly List<GameObject> nightObjects = new List<GameObject>();
        readonly Dictionary<Renderer, Material[]> windows = new Dictionary<Renderer, Material[]>();
        bool? lampsApplied; // null until the first Apply, so the lamps always get set once
        bool init;

        void Start() => Init();

        void Init()
        {
            if (init) return;
            init = true;
            // Forward rendering lights each mesh with at most pixelLightCount lights; the road is one mesh under
            // every street lamp, so the default 4 would drop most lamp pools at night.
            QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, 16);
            sun = RenderSettings.sun != null ? RenderSettings.sun : FindFirstObjectByType<Light>();
            if (RenderSettings.skybox != null) RenderSettings.skybox = sky = new Material(RenderSettings.skybox); // never edit the asset
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == "NightLight") nightObjects.Add(t.gameObject);
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var p = r.transform.parent;
                if (p != null && (p.name.StartsWith("Building") || p.name == "Shop")) windows[r] = r.sharedMaterials;
            }
            lampsApplied = null;
        }

        void Update()
        {
            if (Input.GetKeyDown(cycleKey)) { preset = (preset + 1) % Presets.Length; hourOverride = Presets[preset]; }
            Apply(hourOverride >= 0 ? hourOverride : (float)DateTime.Now.TimeOfDay.TotalHours);
        }

        public void SetHour(float hour) { hourOverride = hour; if (!Application.isPlaying) Apply(hour); }

        public void Apply(float hour)
        {
            Init();
            Hour = Mathf.Repeat(hour, 24f);
            float day = Mathf.InverseLerp(sunrise, sunset, Hour);                 // 0 at sunrise, 1 at sunset
            bool up = Hour > sunrise && Hour < sunset;
            float elev = up ? Mathf.Sin(day * Mathf.PI) * 62f : -12f;              // sun elevation, degrees
            float low = 1f - Mathf.Clamp01(elev / 25f);                           // 1 near the horizon
            float lit = Mathf.Clamp01((elev + 4f) / 14f);                        // 0 at night, 1 once the sun is up

            if (sun != null)
            {
                if (up) sun.transform.rotation = Quaternion.Euler(Mathf.Max(elev, 2f), northOffset - 90f + day * 180f, 0);
                else sun.transform.rotation = Quaternion.Euler(40f, northOffset + 150f, 0);        // moon
                var warm = Color.Lerp(new Color(1f, .96f, .9f), new Color(1f, .58f, .32f), low * low);
                sun.color = up ? warm : new Color(.62f, .7f, 1f);
                sun.intensity = up ? Mathf.Lerp(0.25f, 1.35f, lit * (1f - 0.45f * low)) : 0.22f;
                sun.shadowStrength = up ? 0.85f : 0.5f;
            }

            // Trilight ambient: bright enough that nights read as "night street", not black.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            var skyDay = new Color(.58f, .68f, .82f); var skyDusk = new Color(.55f, .42f, .45f); var skyNight = new Color(.16f, .19f, .3f);
            var skyC = up ? Color.Lerp(skyDay, skyDusk, low * low) : skyNight;
            RenderSettings.ambientSkyColor = skyC;
            RenderSettings.ambientEquatorColor = up ? Color.Lerp(new Color(.5f, .5f, .5f), new Color(.55f, .38f, .3f), low * low) : new Color(.12f, .13f, .18f);
            RenderSettings.ambientGroundColor = up ? new Color(.28f, .26f, .23f) : new Color(.05f, .05f, .07f);
            RenderSettings.fogColor = up ? Color.Lerp(new Color(.72f, .78f, .86f), new Color(.85f, .6f, .45f), low * low) : new Color(.06f, .07f, .11f);
            RenderSettings.fogDensity = up ? 0.006f : 0.012f;
            if (sky != null) sky.SetFloat("_Exposure", up ? Mathf.Lerp(0.55f, 1.15f, lit) : 0.32f);

            bool lamps = elev < 6f;
            LampsOn = lamps;
            if (lamps != lampsApplied)
            {
                lampsApplied = lamps;
                foreach (var g in nightObjects) if (g != null) g.SetActive(lamps);
                LitWindows(lamps);
            }
        }

        // Buildings glow faintly from their own texture after dusk, so windows read as lit.
        void LitWindows(bool on)
        {
            foreach (var kv in windows)
            {
                if (kv.Key == null) continue;
                if (!on) { kv.Key.sharedMaterials = kv.Value; continue; }
                var mats = new Material[kv.Value.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    mats[i] = new Material(kv.Value[i]);
                    mats[i].EnableKeyword("_EMISSION");
                    if (mats[i].HasProperty("_EmissionMap")) mats[i].SetTexture("_EmissionMap", mats[i].mainTexture);
                    mats[i].SetColor("_EmissionColor", new Color(1f, .85f, .6f) * 0.5f);
                }
                kv.Key.sharedMaterials = mats;
            }
        }

        void OnGUI()
        {
            GUI.Label(new Rect(Screen.width - 250, Screen.height - 24, 240, 20),
                $"{Phase} {Mathf.FloorToInt(Hour):00}:{Mathf.FloorToInt(Hour % 1 * 60):00}  ({(hourOverride < 0 ? "clock" : "fixed")}, T)");
        }
    }
}
