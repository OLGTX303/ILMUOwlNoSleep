using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GLTFast;
using GLTFast.Export;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Twin.EditorTools
{
    // Twin/Export Web 3D: each scene's real meshes, materials and textures as binary glTF for Member D's
    // three.js view (frontend/public/twin3d/{scenario}.glb), via glTFast (already a dependency).
    // Anything under "Cupboard" is deactivated during export: that model is all-rights-reserved.
    public static class TwinWebExport
    {
        static readonly string[] Scenes = { "Home", "Parking", "Traffic", "Sorting" };
        public static bool Busy { get; private set; }
        public static string Last = "";

        [MenuItem("Twin/Export Web 3D")]
        public static async void ExportAll()
        {
            if (Busy) return;
            if (EditorApplication.isPlaying) { Debug.LogError("[Twin] stop Play mode before exporting"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Busy = true; Last = "";
            var current = EditorSceneManager.GetActiveScene().path;
            var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../frontend/public/twin3d"));
            Directory.CreateDirectory(outDir);
            try
            {
                foreach (var s in Scenes) Last += await Export(s, outDir) + "\n";
            }
            catch (System.Exception e) { Last += "FAILED " + e.Message; Debug.LogException(e); }
            finally
            {
                if (!string.IsNullOrEmpty(current)) EditorSceneManager.OpenScene(current, OpenSceneMode.Single);
                Busy = false;
                Debug.Log("[Twin] web 3D export\n" + Last);
            }
        }

        static async Task<string> Export(string sceneName, string outDir)
        {
            var scene = EditorSceneManager.OpenScene($"Assets/Twin/Scenes/{sceneName}.unity", OpenSceneMode.Single);
            var id = "smart-" + sceneName.ToLowerInvariant(); // matches each scene's TwinBridge.scenarioId (own asmdef: no access to it)
            var hidden = new List<GameObject>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.Contains("Cupboard") && t.gameObject.activeSelf) { t.gameObject.SetActive(false); hidden.Add(t.gameObject); }
            var temp = SplitSubMeshes();
            try
            {
                var export = new GameObjectExport(
                    new ExportSettings { Format = GltfFormat.Binary, FileConflictResolution = FileConflictResolution.Overwrite, ComponentMask = ComponentType.Mesh, Compression = Compression.Draco },
                    new GameObjectExportSettings { OnlyActiveInHierarchy = true, DisabledComponents = false });
                export.AddScene(scene.GetRootGameObjects().Where(g => g.activeInHierarchy).ToArray(), id);
                var path = Path.Combine(outDir, id + ".glb");
                var ok = await export.SaveToFileAndDispose(path);
                return $"{id}: {(ok ? new FileInfo(path).Length / 1024 + " KB" : "FAILED")}";
            }
            finally
            {
                foreach (var g in temp) if (g != null) Object.DestroyImmediate(g);
                foreach (var g in hidden) if (g != null) g.SetActive(true);
            }
        }

        // ponytail: glTFast's Draco export corrupts some sub-meshes of multi-material meshes (garbage index counts,
        // three.js then refuses the whole file). Export each sub-mesh as its own single-material mesh instead:
        // temporary child objects, never saved; the originals are hidden meanwhile. Drop when glTFast fixes it.
        static List<GameObject> SplitSubMeshes()
        {
            var temp = new List<GameObject>();
            var parts = new Dictionary<(Mesh, int), Mesh>(); // shared mesh -> shared parts, so instances stay instanced
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var mf = mr.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (!mr.enabled || !mr.gameObject.activeInHierarchy || mesh == null || mesh.subMeshCount < 2) continue; // editor can read non-readable meshes
                var v = mesh.vertices; var n = mesh.normals; var tg = mesh.tangents; var uv = mesh.uv;
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    if (mesh.GetTopology(i) != MeshTopology.Triangles) continue;
                    if (!parts.TryGetValue((mesh, i), out var part)) parts[(mesh, i)] = part = Part(mesh, i, v, n, tg, uv);
                    if (part == null) continue;
                    var go = new GameObject(mr.name + "_" + i);
                    go.transform.SetParent(mr.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = part;
                    go.AddComponent<MeshRenderer>().sharedMaterial = mr.sharedMaterials[Mathf.Min(i, mr.sharedMaterials.Length - 1)];
                    temp.Add(go);
                }
                mr.enabled = false; mf.sharedMesh = null; // re-enabled when the scene is reopened from disk
            }
            return temp;
        }

        static Mesh Part(Mesh mesh, int i, Vector3[] v, Vector3[] n, Vector4[] tg, Vector2[] uv)
        {
            var idx = mesh.GetIndices(i, true);
            if (idx.Length == 0) return null;
            var map = new Dictionary<int, int>(); var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nt = new List<Vector4>(); var nu = new List<Vector2>();
            var ni = new int[idx.Length];
            for (int k = 0; k < idx.Length; k++)
            {
                if (!map.TryGetValue(idx[k], out var j))
                {
                    j = map[idx[k]] = nv.Count; nv.Add(v[idx[k]]);
                    if (n.Length == v.Length) nn.Add(n[idx[k]]);
                    if (tg.Length == v.Length) nt.Add(tg[idx[k]]);
                    if (uv.Length == v.Length) nu.Add(uv[idx[k]]);
                }
                ni[k] = j;
            }
            var part = new Mesh { name = mesh.name + "_" + i, indexFormat = nv.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            part.SetVertices(nv); if (nn.Count > 0) part.SetNormals(nn); if (nt.Count > 0) part.SetTangents(nt); if (nu.Count > 0) part.SetUVs(0, nu);
            part.SetTriangles(ni, 0); part.RecalculateBounds();
            return part;
        }
    }
}
