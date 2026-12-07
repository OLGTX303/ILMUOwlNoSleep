using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Twin
{
    // Builds a mesh from a converted NVIDIA SimReady asset (<name>.mesh.bytes, written by unity-twin/Tools/usd2unity.py)
    // when the object loads, in edit and play mode. Format (gzip): "SRM1", int vertexCount, int submeshCount,
    // float3 positions, float2 uvs, then per submesh: int indexCount, int indices.
    [ExecuteAlways, RequireComponent(typeof(MeshFilter))]
    public class SimReadyMesh : MonoBehaviour
    {
        public TextAsset mesh;
        static readonly Dictionary<TextAsset, Mesh> cache = new Dictionary<TextAsset, Mesh>();

        void OnEnable()
        {
            var mf = GetComponent<MeshFilter>();
            if (mesh != null && mf.sharedMesh == null) mf.sharedMesh = Load(mesh);
        }

        public static Mesh Load(TextAsset asset)
        {
            if (cache.TryGetValue(asset, out var m) && m != null) return m;
            using var gz = new GZipStream(new MemoryStream(asset.bytes), CompressionMode.Decompress);
            using var r = new BinaryReader(gz);
            if (new string(r.ReadChars(4)) != "SRM1") throw new InvalidDataException(asset.name + " is not a SimReady mesh");
            int n = r.ReadInt32(), subs = r.ReadInt32();
            var pos = new Vector3[n];
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++) pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < n; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            m = new Mesh { name = asset.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            m.vertices = pos;
            m.uv = uv;
            m.subMeshCount = subs;
            for (int s = 0; s < subs; s++)
            {
                var idx = new int[r.ReadInt32()];
                for (int i = 0; i < idx.Length; i++) idx[i] = r.ReadInt32();
                m.SetTriangles(idx, s, false);
            }
            m.RecalculateBounds();
            m.RecalculateNormals();
            m.RecalculateTangents(); // normal maps
            return cache[asset] = m;
        }
    }
}
