"""Convert an NVIDIA SimReady (OpenUSD) asset to a compact mesh + textures + materials.json for the Unity twin.

    python usd2unity.py <asset.usd> <out_dir> [--tex 512]

Needs: pip install usd-core pillow. Writes:
  <name>.mesh.bytes  gzip: "SRM1", int vertexCount, int submeshCount, float3 pos[] (Unity metres, Y up),
                     float2 uv[], then per submesh int indexCount + int indices[] (Unity winding). Loaded by SimReadyMesh.cs.
  Textures/*         albedo (jpg), normal (png), "_MS" (png: R metallic, G occlusion, A smoothness for URP Lit)
  materials.json     [{name, albedo, normal, ms, color}] in submesh order
Binary instead of OBJ because the detailed SimReady meshes are 100k+ vertices (OBJ text would be ~80 MB).
"""
import argparse
import gzip
import json
import os
import re
import struct

from PIL import Image
from pxr import Gf, Usd, UsdGeom, UsdShade


def textures_of(mat):
    """Albedo / normal / ORM file paths (absolute) and a base colour from a UsdPreviewSurface or OmniPBR material."""
    out = {"color": [0.8, 0.8, 0.8]}
    for prim in Usd.PrimRange(mat.GetPrim()):
        if not prim.IsA(UsdShade.Shader):
            continue
        sh = UsdShade.Shader(prim)
        for inp in sh.GetInputs():
            v = inp.Get()
            name = inp.GetBaseName().lower()
            if name in ("diffusecolor", "diffuse_color_constant") and v is not None:
                out["color"] = [float(c) for c in v]
            if not hasattr(v, "resolvedPath"):
                continue
            path = v.resolvedPath or ""
            low = os.path.basename(path).lower()
            if not path:
                continue
            if "albedo" in low or "basecolor" in low or "diffuse" in name:
                out.setdefault("albedo", path)
            elif "normal" in low:
                out.setdefault("normal", path)
            elif "orm" in low or "roughness" in name or "metallic" in name:
                out.setdefault("orm", path)
            elif sh.GetInput("sourceColorSpace") and sh.GetInput("sourceColorSpace").Get() == "sRGB":
                out.setdefault("albedo", path)  # unnamed colour texture (e.g. textures/Image_0.jpg)
    return out


def save_tex(src, dst, size, mode=None):
    img = Image.open(src)
    if mode:
        img = img.convert(mode)
    if max(img.size) > size:
        img = img.resize((size, size) if img.size[0] == img.size[1] else (min(size, img.size[0]), min(size, img.size[1])), Image.LANCZOS)
    if dst.endswith(".jpg"):
        img.save(dst, quality=88, optimize=True)
    else:
        img.save(dst, optimize=True)


def orm_to_ms(src, dst, size):
    """ORM (R occlusion, G roughness, B metallic) -> URP mask: R metallic, G occlusion, A smoothness."""
    o, r, m = Image.open(src).convert("RGB").split()
    s = r.point(lambda x: 255 - x)
    img = Image.merge("RGBA", (m, o, o, s))
    if max(img.size) > size:
        img = img.resize((size, size), Image.LANCZOS)
    img.save(dst, optimize=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("usd")
    ap.add_argument("out")
    ap.add_argument("--tex", type=int, default=512)
    a = ap.parse_args()

    stage = Usd.Stage.Open(a.usd)
    mpu = UsdGeom.GetStageMetersPerUnit(stage) or 1.0
    zup = UsdGeom.GetStageUpAxis(stage) == UsdGeom.Tokens.z
    name = re.sub(r"^sm_|_01$", "", os.path.splitext(os.path.basename(a.usd))[0])
    os.makedirs(os.path.join(a.out, "Textures"), exist_ok=True)
    xf = UsdGeom.XformCache()

    def to_unity(p):
        # USD is right-handed; Unity left-handed Y-up. Z-up: (x, y, z) -> (x, z, y); Y-up: (x, y, z) -> (x, y, -z).
        p = Gf.Vec3d(p) * mpu
        return (p[0], p[2], p[1]) if zup else (p[0], p[1], -p[2])

    verts, uvs, groups, mats = [], [], {}, {}
    for prim in Usd.PrimRange.Stage(stage, Usd.TraverseInstanceProxies()):
        if not prim.IsA(UsdGeom.Mesh) or UsdGeom.Imageable(prim).ComputeVisibility() == UsdGeom.Tokens.invisible:
            continue
        if UsdGeom.Imageable(prim).ComputePurpose() not in (UsdGeom.Tokens.default_, UsdGeom.Tokens.render):
            continue  # skip proxy / guide (collision) meshes
        mesh = UsdGeom.Mesh(prim)
        pts = mesh.GetPointsAttr().Get()
        counts = mesh.GetFaceVertexCountsAttr().Get()
        idx = mesh.GetFaceVertexIndicesAttr().Get()
        if not pts or not counts:
            continue
        m = xf.GetLocalToWorldTransform(prim)
        base = len(verts)
        verts += [to_unity(m.Transform(Gf.Vec3d(p))) for p in pts]
        st = UsdGeom.PrimvarsAPI(prim).GetPrimvar("st")
        st_vals, st_interp, st_idx = None, None, None
        if st and st.HasValue():
            st_vals = st.Get()
            st_interp = st.GetInterpolation()
            st_idx = st.GetIndices() if st.IsIndexed() else None
        left = mesh.GetOrientationAttr().Get() == UsdGeom.Tokens.leftHanded

        # material per face (whole mesh, or GeomSubsets)
        face_mat = [None] * len(counts)
        bound, _ = UsdShade.MaterialBindingAPI(prim).ComputeBoundMaterial()
        default = bound
        for sub in UsdGeom.Subset.GetAllGeomSubsets(mesh):
            sm, _ = UsdShade.MaterialBindingAPI(sub.GetPrim()).ComputeBoundMaterial()
            for f in sub.GetIndicesAttr().Get() or []:
                face_mat[f] = sm
        fv = 0
        for f, c in enumerate(counts):
            mat = face_mat[f] or default
            key = mat.GetPrim().GetName() if mat else "default"
            if key not in mats:
                mats[key] = textures_of(mat) if mat else {"color": [0.7, 0.7, 0.7]}
            corners = []
            for k in range(c):
                vi = base + idx[fv + k]
                ti = 0
                if st_vals is not None:
                    if st_interp == UsdGeom.Tokens.faceVarying:
                        j = fv + k
                    elif st_interp in (UsdGeom.Tokens.vertex, UsdGeom.Tokens.varying):
                        j = idx[fv + k]
                    else:
                        j = 0
                    if st_idx is not None:
                        j = st_idx[j]
                    uvs.append(st_vals[j])
                    ti = len(uvs)
                corners.append((vi + 1, ti))
            fv += c
            # Checked in Unity renders: right-handed USD faces must be reversed for Unity's front faces after the
            # axis swap (otherwise boxes render inside-out); left-handed meshes keep their order.
            if not left:
                corners.reverse()
            for k in range(1, c - 1):
                groups.setdefault(key, []).append((corners[0], corners[k], corners[k + 1]))

    # Unique (position, uv) pairs become Unity vertices; one submesh per material.
    remap, pos, uv, subs = {}, [], [], []
    for key, tris in groups.items():
        ids = []
        for tri in tris:
            for v, t in tri:
                tv = (round(uvs[t - 1][0], 5), round(uvs[t - 1][1], 5)) if t else (0.0, 0.0)
                k = (v, tv)  # weld corners that share position and UV (faceVarying UVs are stored per corner)
                if k not in remap:
                    remap[k] = len(pos)
                    pos.append(verts[v - 1])
                    uv.append(tv)
                ids.append(remap[k])
        subs.append(ids)
    buf = bytearray(b"SRM1")
    buf += struct.pack("<ii", len(pos), len(subs))
    for p in pos:
        buf += struct.pack("<fff", *p)
    for t in uv:
        buf += struct.pack("<ff", *t)
    for ids in subs:
        buf += struct.pack("<i", len(ids))
        buf += struct.pack(f"<{len(ids)}i", *ids)
    with gzip.open(os.path.join(a.out, name + ".mesh.bytes"), "wb", 9) as f:
        f.write(bytes(buf))

    out = []
    for key in groups:
        t = mats[key]
        e = {"name": key, "color": t["color"]}
        for kind in ("albedo", "normal", "orm"):
            if kind in t and os.path.exists(t[kind]):
                base = os.path.splitext(os.path.basename(t[kind]))[0]
                if kind == "orm":
                    dst = base + "_MS.png"
                    orm_to_ms(t[kind], os.path.join(a.out, "Textures", dst), a.tex)
                    e["ms"] = "Textures/" + dst
                else:
                    dst = base + (".jpg" if kind == "albedo" else ".png")
                    save_tex(t[kind], os.path.join(a.out, "Textures", dst), a.tex, "RGB")
                    e[kind] = "Textures/" + dst
        out.append(e)
    json.dump(out, open(os.path.join(a.out, "materials.json"), "w"), indent=1)
    xs = [v[0] for v in verts]; ys = [v[1] for v in verts]; zs = [v[2] for v in verts]
    print(f"{name}: {len(verts)} verts, {sum(len(g) for g in groups.values())} tris, {len(mats)} materials, "
          f"{len(pos)} unity verts, size {max(xs)-min(xs):.2f} x {max(ys)-min(ys):.2f} x {max(zs)-min(zs):.2f} m")


if __name__ == "__main__":
    main()
