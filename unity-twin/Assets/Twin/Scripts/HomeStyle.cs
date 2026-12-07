using System.Collections.Generic;
using UnityEngine;

namespace Twin
{
    // Two looks for the home, after NeonPlan 3D's styles (github.com/Mastershort/neonplan3d, concept only):
    //  Homely - wood and tile floors, warm walls, real furniture colours (day).
    //  Neon   - dark navy house, glowing cyan wall edges, lights and devices keep their signal colours (night).
    // Auto follows DayCycle (neon once the lamps are on). N cycles Auto -> Homely -> Neon; view action "style" sets it.
    public class HomeStyle : MonoBehaviour
    {
        public enum Style { Auto, Homely, Neon }
        public Style style = Style.Auto;
        public static HomeStyle Instance { get; private set; }
        public bool NeonNow { get; private set; }

        readonly Dictionary<Renderer, Material[]> homely = new Dictionary<Renderer, Material[]>();
        readonly List<GameObject> edges = new List<GameObject>();
        Material navy, navyFloor;
        bool applied, appliedNeon;

        void Awake() { Instance = this; }

        void Start()
        {
            navy = Make(new Color(.07f, .09f, .2f), new Color(.02f, .04f, .12f));
            navyFloor = Make(new Color(.04f, .05f, .12f), new Color(.01f, .02f, .07f));
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "NeonEdge") { edges.Add(t.gameObject); continue; }
                // Lights and particle effects keep their signal colours in every style.
                if (t.GetComponentInParent<Devices.LightSwitch>() != null || t.GetComponent<ParticleSystem>() != null) continue;
                var r = t.GetComponent<MeshRenderer>();
                if (r != null) homely[r] = r.sharedMaterials;
            }
        }

        static Material Make(Color baseC, Color emit)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { color = baseC };
            m.SetFloat("_Smoothness", 0.6f);
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit);
            return m;
        }

        public void SetStyle(string name)
        {
            style = name == "neon" ? Style.Neon : name == "homely" ? Style.Homely : Style.Auto;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.N)) style = (Style)(((int)style + 1) % 3);
            bool neon = style == Style.Neon || (style == Style.Auto && DayCycle.LampsOn);
            if (applied && neon == appliedNeon) return;
            applied = true; appliedNeon = NeonNow = neon;
            foreach (var kv in homely)
            {
                if (kv.Key == null) continue;
                if (!neon) { kv.Key.sharedMaterials = kv.Value; continue; }
                var mats = new Material[kv.Value.Length];
                bool floor = kv.Key.bounds.size.y < 0.15f;
                for (int i = 0; i < mats.Length; i++) mats[i] = floor ? navyFloor : navy;
                kv.Key.sharedMaterials = mats;
            }
            foreach (var e in edges) e.SetActive(neon);
        }

        void OnGUI()
        {
            GUI.Label(new Rect(Screen.width - 260, Screen.height - 44, 250, 20), $"Style: {(NeonNow ? "Neon" : "Homely")} ({style}, N)");
        }
    }
}
