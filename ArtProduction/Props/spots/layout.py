"""What stands where in the small places. Python writes it, Assets/Editor/Campaign/SpotsImport.cs builds the prefabs from it.
at: meters, turn: pitch, yaw, roll as in Unity; side: 0 always there, 1 before it was searched, 2 after; last: the last tier in which a thing is still drawn."""
import json, os
import numpy as np
from shape import turn
rows = lambda *a: [round(float(x), 4) for x in a]
SIDE = {None: 0, "before": 1, "after": 2}


class Spot:
    def __init__(s, name, reach=(18, 50, 150), rule=3.2): s.name, s.d, s.shapes, s.rule = name, dict(name=name, reach=list(reach), rule=rule, put=[], solid=[], use=[], loot=[]), [], rule
    def put(s, model, at=(0, 0, 0), yaw=0, pitch=0, roll=0, scale=1, side=None, last=2, cuts=(), name="", child="", without="", pivot=(0, 0, 0), dress=""):
        """a model of the project; gives back its axes and place for what is computed around it. child: only what is called so, without: all but that; pivot: the point of the model that comes to lie at the place;
        dress: a material instead of its own one"""
        M = turn(yaw, pitch, roll); at = np.array(at, float) - M @ (np.array(pivot, float) * scale); s.d["put"].append(dict(model=model, name=name, mat="", dress=dress, child=child, without=without, at=rows(*at), turn=rows(pitch, yaw, roll), scale=rows(*np.broadcast_to(scale, 3)), side=SIDE[side], last=last, cuts=list(cuts))); return M, at
    def own(s, shape, side=None, last=2): s.shapes.append(shape); s.d["put"].append(dict(model=shape.name, name="", mat=shape.mat, child="", without="", at=rows(0, 0, 0), turn=rows(0, 0, 0), scale=rows(1, 1, 1), side=SIDE[side], last=last, cuts=[])); return shape
    def solid(s, at, size, yaw=0, pitch=0, roll=0, round_=False, side=None): s.d["solid"].append(dict(at=rows(*at), turn=rows(pitch, yaw, roll), size=rows(*size), round=round_, side=SIDE[side]))        # round: size is radius, length; it stands along its y
    def pole(s, a, b, r, side=None):
        a, b = np.array(a, float), np.array(b, float); d = b - a; L = np.linalg.norm(d); d /= L; yaw = np.degrees(np.arctan2(d[0], d[2])); pitch = np.degrees(np.arccos(np.clip(d[1], -1, 1))); s.solid((a + b) / 2, (r, L + r, 0), yaw, pitch, 0, True, side)
    def save(s, folder): os.makedirs(folder, exist_ok=True); json.dump(s.d, open(f"{folder}/{s.name}.json", "w", newline="\n"), separators=(",", ":"))
    def hands(s, *at): s.d["use"] = rows(*at)
    def finds(s, *places): s.d["loot"] = [x for p in places for x in rows(*p)]


def cut(lo, hi, drop=False, only=False, pivot=(0, 0, 0), at=(0, 0, 0), yaw=0, pitch=0, roll=0, scale=1, flip=False, big=0, small=99):
    """loose pieces of a model whose box lies between lo and hi: they fall away (drop), everything else falls away (only), or they are turned and scaled around the pivot and moved.
    big, small: only pieces whose longest side is at least or at most so long"""
    return dict(lo=rows(*lo), hi=rows(*hi), pivot=rows(*pivot), at=rows(*at), turn=rows(pitch, yaw, roll), scale=rows(*np.broadcast_to(scale, 3)), drop=drop, only=only, flip=flip, big=big, small=small)
