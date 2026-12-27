"""reads the files back the way Unity does: readback.py FOLDER"""
import sys, glob, os, numpy as np; sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)) + "/../held/src"]
import dh_unity as U
for f in sorted(glob.glob(sys.argv[1] + "/*.fbx")):
    r = U.fbx(f); names = [g.props[1].split(b"\0")[0].decode() for g in r["Objects"].all("Geometry") if g.props[2] == b"Mesh"]
    for name in names:
        m = U.unity_mesh(f, name) if len(names) > 1 else U.unity_mesh(f); v, c = m["v"], m["vi"][m["t"]]; a, b, d = v[c[:, 0]], v[c[:, 1]], v[c[:, 2]]; e = np.cross(b - a, d - a); n = m["n"][m["t"]].mean(1); uv = m["uv"]; w = (e * n).sum(1); l = np.linalg.norm(e, axis=1)
        print(os.path.basename(f), name, len(c), "triangles", "from", v.min(0).round(4).tolist(), "to", v.max(0).round(4).tolist(), "| turned against their normal:", int((w < -.05 * l).sum()), "without area:", int((l < 1e-11).sum()), "uv %.3f..%.3f" % (uv.min(), uv.max()), "scale", m["node"].get("Lcl Scaling"), "rotation", m["node"].get("Lcl Rotation"))
