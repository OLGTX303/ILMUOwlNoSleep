using System.IO;
using UnityEditor;
using UnityEngine;

namespace Twin.EditorTools
{
    // Turns a converted NVIDIA SimReady asset folder (Assets/Twin/Models/SimReady/<asset>/, made by Tools/usd2unity.py)
    // into URP Lit materials and a prefab the scene builder can place like any other model.
    public static class SimReadyImport
    {
        const string Root = "Assets/Twin/Models/SimReady";

        [System.Serializable] class Mat { public string name, albedo, normal, ms; public float[] color; }
        [System.Serializable] class Mats { public Mat[] m; }

        public static GameObject Prefab(string asset)
        {
            var dir = $"{Root}/{asset}";
            var path = $"{dir}/{asset}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var bytes = AssetDatabase.LoadAssetAtPath<TextAsset>($"{dir}/{Name(asset)}.mesh.bytes");
            if (bytes == null) return null;

            var mats = JsonUtility.FromJson<Mats>("{\"m\":" + File.ReadAllText($"{dir}/materials.json") + "}").m;
            Directory.CreateDirectory($"{dir}/Materials");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var materials = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                var d = mats[i];
                var m = new Material(shader) { name = d.name };
                if (d.color != null && d.color.Length >= 3) m.SetColor("_BaseColor", new Color(d.color[0], d.color[1], d.color[2]));
                if (Tex(dir, d.albedo, true) is Texture2D a) { m.SetTexture("_BaseMap", a); m.SetColor("_BaseColor", Color.white); }
                if (Tex(dir, d.normal, false, true) is Texture2D n) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
                if (Tex(dir, d.ms, false) is Texture2D ms)
                {
                    // usd2unity packs R metallic, G occlusion, A smoothness: URP reads metallic/smoothness and occlusion (G) from it.
                    m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                    m.SetTexture("_OcclusionMap", ms); m.EnableKeyword("_OCCLUSIONMAP");
                    m.SetFloat("_Smoothness", 1f);
                }
                else m.SetFloat("_Smoothness", 0.35f);
                AssetDatabase.CreateAsset(m, $"{dir}/Materials/{Safe(d.name)}.mat");
                materials[i] = m;
            }

            var go = new GameObject(asset);
            var vis = new GameObject("mesh");
            vis.transform.SetParent(go.transform, false);
            vis.AddComponent<MeshFilter>().sharedMesh = SimReadyMesh.Load(bytes);
            vis.AddComponent<SimReadyMesh>().mesh = bytes;
            vis.AddComponent<MeshRenderer>().sharedMaterials = materials;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static string Name(string asset)
        {
            foreach (var f in Directory.GetFiles($"{Root}/{asset}", "*.mesh.bytes")) return Path.GetFileName(f).Replace(".mesh.bytes", "");
            return asset;
        }

        static Texture2D Tex(string dir, string rel, bool srgb, bool normal = false)
        {
            if (string.IsNullOrEmpty(rel)) return null;
            var p = $"{dir}/{rel}";
            if (AssetImporter.GetAtPath(p) is TextureImporter ti)
            {
                bool dirty = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (!normal && ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        static string Safe(string s) { foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_'); return s; }
    }
}
