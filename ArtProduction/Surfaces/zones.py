"""zones.py: what of the cabin prefab and of Base_0 reaches into a box that has to stay free (metres of the prefab). Triangles are sampled, so a large one that only passes through counts too."""
import sys, os
S = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, S)
import numpy as np, final as F
import dh_unity as U
ZONES = dict(safe=((-1.455, .03, 1.90), (-.90, .72, 2.425)), safe_front=((-1.455, .06, 1.00), (-.90, 1.9, 1.90)), door_braces=((-.95, .10, -2.56), (.95, 2.25, -2.34)))
if len(sys.argv) > 1: ZONES = {"zone": tuple(tuple(float(x) for x in a.split(",")) for a in sys.argv[1:3])}
n = 48; a, b = np.meshgrid(np.linspace(0, 1, n), np.linspace(0, 1, n)); k = a + b <= 1; BA = np.stack([1 - a[k] - b[k], a[k], b[k]], 1)
def test(who, label, m, W):
    v = m["v"] @ W[:3, :3].T + W[:3, 3]; T = v[m["vi"][m["t"]]]; lo, hi = T.min(1), T.max(1)
    for z, (p, q) in ZONES.items():
        s = np.all((lo < q) & (hi > p), axis=1)
        if not s.any(): continue
        P = np.einsum("kc,tcx->tkx", BA, T[s]).reshape(-1, 3); i = np.all((P > p) & (P < q), axis=1)
        if i.any(): g = P[i]; print("%-11s %-4s %-46s x %6.3f %6.3f  y %6.3f %6.3f  z %6.3f %6.3f" % (z, who, label[-46:], g[:, 0].min(), g[:, 0].max(), g[:, 1].min(), g[:, 1].max(), g[:, 2].min(), g[:, 2].max()))
R, raw = F.renderers()
for r in R:
    if r["tier"] in (0, None): test("own", r["path"], U.unity_mesh(r["file"], r["mesh"]), r["W"])
for p, name, W, mesh, mats in U.parts(U.ROOT + "/Assets/Art/WorldLocations/Base_0.prefab"):
    try: test("base", p, U.unity_mesh(mesh), W)
    except Exception as e: print("unread", p, e)
