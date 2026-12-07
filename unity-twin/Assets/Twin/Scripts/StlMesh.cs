using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Twin
{
    // Builds a mesh from an STL file (imported as a .bytes TextAsset) when the object loads, in edit and play mode.
    // Keeps the repo small: no generated mesh assets, the official CAD STLs are the source of truth.
    [ExecuteAlways, RequireComponent(typeof(MeshFilter))]
    public class StlMesh : MonoBehaviour
    {
        public TextAsset stl;
        static readonly Dictionary<TextAsset, Mesh> cache = new Dictionary<TextAsset, Mesh>();

        void OnEnable()
        {
            var mf = GetComponent<MeshFilter>();
            if (stl != null && mf.sharedMesh == null) mf.sharedMesh = Load(stl);
        }

        public static Mesh Load(TextAsset asset)
        {
            if (cache.TryGetValue(asset, out var m) && m != null) return m;
            var bytes = asset.bytes;
            var verts = new List<Vector3>();
            uint n = bytes.Length >= 84 ? BitConverter.ToUInt32(bytes, 80) : 0;
            if (bytes.Length == 84 + 50L * n) // binary STL
                for (int i = 0; i < n; i++)
                {
                    int o = 84 + i * 50 + 12; // skip the facet normal
                    for (int k = 0; k < 3; k++, o += 12)
                        verts.Add(new Vector3(BitConverter.ToSingle(bytes, o), BitConverter.ToSingle(bytes, o + 4), BitConverter.ToSingle(bytes, o + 8)));
                }
            else // ASCII STL
                using (var r = new StringReader(System.Text.Encoding.ASCII.GetString(bytes)))
                    for (string line; (line = r.ReadLine()) != null;)
                    {
                        var t = line.Trim().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                        if (t.Length == 4 && t[0] == "vertex")
                            verts.Add(new Vector3(F(t[1]), F(t[2]), F(t[3])));
                    }

            // ROS (x fwd, y left, z up, right-handed) -> Unity (x right, y up, z fwd): mirror flips winding.
            var uv = new Vector3[verts.Count];
            var tris = new int[verts.Count];
            for (int i = 0; i < verts.Count; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    uv[i + k] = Urdf.Pos(verts[i + k]);
                    tris[i + k] = i + 2 - k;
                }
            m = new Mesh { name = asset.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            m.vertices = uv;
            m.triangles = tris;
            m.RecalculateNormals(); // per-face vertices: flat, CAD-like shading
            m.RecalculateBounds();
            return cache[asset] = m;
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    }

    // URDF/ROS frame conversions. unity = M * ros with M = [[0,-1,0],[0,0,1],[1,0,0]] (det -1).
    public static class Urdf
    {
        public static Vector3 Pos(Vector3 ros) => new Vector3(-ros.y, ros.z, ros.x);

        // URDF rpy (fixed-axis X, then Y, then Z) -> Unity rotation, R_u = M R M^T.
        public static Quaternion Rot(Vector3 rpy)
        {
            float cr = Mathf.Cos(rpy.x), sr = Mathf.Sin(rpy.x), cp = Mathf.Cos(rpy.y), sp = Mathf.Sin(rpy.y), cy = Mathf.Cos(rpy.z), sy = Mathf.Sin(rpy.z);
            // R = Rz(y) Ry(p) Rx(r), columns = images of the ROS basis vectors
            var c0 = new Vector3(cy * cp, sy * cp, -sp);
            var c1 = new Vector3(cy * sp * sr - sy * cr, sy * sp * sr + cy * cr, cp * sr);
            var c2 = new Vector3(cy * sp * cr + sy * sr, sy * sp * cr - cy * sr, cp * cr);
            // R_u maps Unity z (= ROS x) to M R(ROS x) and Unity y (= ROS z) to M R(ROS z):
            var fwd = Pos(c0); // R_u * unity z = M R (ROS x)
            var up = Pos(c2);  // R_u * unity y = M R (ROS z)
            return Quaternion.LookRotation(fwd, up);
        }

        // A right-handed rotation about ROS axis a equals, in Unity numbers, AngleAxis(angle, -M a).
        public static Vector3 Axis(Vector3 rosAxis) => -Pos(rosAxis);

        public static Vector3 Vec(string s)
        {
            if (string.IsNullOrEmpty(s)) return Vector3.zero;
            var t = s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            return new Vector3(float.Parse(t[0], CultureInfo.InvariantCulture), float.Parse(t[1], CultureInfo.InvariantCulture), float.Parse(t[2], CultureInfo.InvariantCulture));
        }
    }
}
