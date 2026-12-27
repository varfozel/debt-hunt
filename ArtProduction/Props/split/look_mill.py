"""blender -b --factory-startup --python look_mill.py -- PROJECT IN PICTURE    saw, carriage and log together as they stand in the hall, without the graphics card; and what touches what"""
import json, os, sys, time
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]; import split, soft, mill_log
from mathutils.bvhtree import BVHTree
PROJECT, IN, PIC = sys.argv[sys.argv.index("--") + 1:][:3]; A = "Assets/Campaign/Props/"; UP = mill_log.UP
car, saw = (split.read(f"{IN}/{A}{n}/{n}_SPLIT.fbx")[0] for n in ("DH_LOG_CARRIAGE_V01", "DH_KIT_MILL_SAW_V01")); dirs = [f"{PROJECT}/Assets/Art/Production", f"{PROJECT}/Assets/Art/Textures", IN]
M = {k: soft.Material(PROJECT if not own else IN, p, dirs if i == 0 else ()) for i, (k, p, own) in enumerate((("car", "Assets/Art/Production/Materials/DH_LOG_CARRIAGE.mat", 0), ("saw", "Assets/Art/Production/Materials/DH_KIT_MILL_SAW.mat", 0), ("bark", "Assets/Art/ProceduralProps/Bark.mat", 0), ("ends", A + "DH_LOG_CARRIAGE_V01/DH_MILL_LOG.mat", 1)))}
turn = split.AXLE["-z"][0]; at = {"Axle1": (-.85, .2205, 0), "Axle2": (.85, .2205, 0)}
def tri(G, T=np.eye(3), p=(0, 0, 0)): return (G.v[G.idx] @ T + p).reshape(-1, 3, 3), (G.normal @ T).reshape(-1, 3, 3), G.uv[0][1].reshape(-1, 3, 2)
def stage(x, k=0):
    out = []; g = lambda w: car[f"LogCarriage_{w}_LOD{k}"]
    for w, m, moves in (("Body", "car", 0), ("Blocks", "saw", 0), ("Carriage", "car", 1), ("Axle1", "car", 1), ("Axle2", "car", 1), ("Log", "bark", 1), ("LogEnds", "ends", 1)): out.append((w, *tri(g(w), turn if w in at else np.eye(3), np.add(at.get(w, (0, 0, 0)), (x * moves, UP, 0))), M[m]))
    out.append(("Saw", *tri(saw[f"MillSaw_Body_LOD{k}"], p=(-2.74, 0, -.0225)), M["saw"])); out.append(("Blade", *tri(saw[f"MillSaw_Blade_LOD{k}"], turn, (-2.74, .9587, 0)), M["saw"])); return out
tree = lambda v: BVHTree.FromPolygons(v.reshape(-1, 3).tolist(), np.arange(len(v) * 3).reshape(-1, 3).tolist())
for x in (-.15, 0, .40):
    S = {w: tree(v) for w, v, *_ in stage(x)}; hit = {f"{a} and {b}": len(S[a].overlap(S[b])) for a, b in (("Log", "Saw"), ("Log", "Blade"), ("LogEnds", "Blade"), ("Log", "Carriage"), ("Carriage", "Saw"), ("Axle1", "Saw"), ("Body", "Saw"), ("Blocks", "Saw"), ("Blocks", "Body"), ("Blocks", "Axle1"), ("Blocks", "Carriage"))}; print(f"carriage at {x:+.2f}, triangles that cross:", {k: n for k, n in hit.items() if n})
if PIC == "-": sys.exit()
floor = (np.array([[[-9, 0, -9], [9, 0, -9], [9, 0, 9]], [[-9, 0, -9], [9, 0, 9], [-9, 0, 9]]], float), np.tile([0, 1, 0.], (2, 3, 1)), np.zeros((2, 3, 2)), soft.Material.__new__(soft.Material)); floor[3].maps, floor[3].color = {}, np.array([.16, .13, .10])
for i, (x, k, view) in enumerate(((0, 0, (55, 16, 4.6, -.9, .8, 0)), (-.15, 0, (60, 18, 1.5, -2.2, 1.05, 0)), (.40, 0, (125, 14, 1.3, -1.7, 1.03, 0)), (0, 0, (25, 16, 1.9, .9, .85, 0)), (0, 0, (-65, 30, 3.6, -.5, .8, 0)), (0, 1, (55, 16, 4.6, -.9, .8, 0)))):
    t = time.time(); soft.render([(v, n, u, m) for _, v, n, u, m in stage(x, k)] + [floor], view, f"{PIC}_{i}.png"); print("picture", i, round(time.time() - t, 1), "s", flush=True)
