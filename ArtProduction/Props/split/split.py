"""Takes the moving parts out of finished props that were delivered as one mesh, so that they can turn.
  blender -b --factory-startup --python-exit-code 1 --python split.py -- JOB PROJECT OUT
Reads the delivered FBX files of the prop and every prefab named in the job. Writes into OUT/Assets one FBX with the body and the parts of every tier
(a part lies around its own axle, +X along it), its .meta, and the prefabs: there the tiers show the new body, and next to them stand the parts,
each with its own tiers in the same LODGroup. Names, ids, places, materials and colliders of the prefabs stay.
Faces, normals and UVs are taken over number by number, nothing is modeled or painted again. round=True makes a wheel round again when the
delivered prop was stretched along its length: an oval wheel hobbles as soon as it turns. The delivered files stay as they are.
All numbers are those of Unity: x to the right, y up, z ahead."""
import array, hashlib, json, os, re, sys
import numpy as np
from io_scene_fbx import parse_fbx, encode_bin, data_types
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import fbxids, mill_log

SITES, SET, HOME = "Assets/Art/WorldLocations/", "Assets/Art/Production/", "Assets/Campaign/Props/"
# parts: name -> pick (which loose pieces belong to it, from their lowest and highest corner), axle (x or -z of the prop, None: it only slides), at (its origin; without it: its middle),
# again (make it round again; a number: so much shorter), up (the part that carries it). The first part that picks a piece gets it. before: a change of the first tier that the part needs.
# extra: parts that the delivered prop did not have, only for the places in the world.
BOX = ((2.682, 1.17), (.125, .3715))                             # the collider of the carriage with its log, along x and y: it covers the way that they take
on = lambda x, y, far=.02: lambda lo, hi: abs(lo[0] + hi[0] - 2 * x) < 2 * far and abs(lo[1] + hi[1] - 2 * y) < 2 * far
JOBS = {
    "DH_HANDCART_V01": dict(model=SET + "Atlas/DH_HANDCART/DH_HANDCART_V01", prefabs=[SET + "Variants/DH_HANDCART_V01.prefab"], short="Handcart",
                            parts={"WheelL": dict(pick=lambda lo, hi: hi[0] < -.5, axle="x", again=True), "WheelR": dict(pick=lambda lo, hi: lo[0] > .5, axle="x", again=True)}),
    # the blade with its shaft and collar; the saw of both halls is an instance of KitMillSaw.prefab
    "DH_KIT_MILL_SAW_V01": dict(model=SET + "Atlas/DH_KIT_MILL_SAW/DH_KIT_MILL_SAW_V01", prefabs=[SET + "Variants/DH_KIT_MILL_SAW_V01.prefab", "Assets/Art/ProceduralProps/KitMillSaw.prefab"], short="MillSaw",
                                parts={"Blade": dict(pick=on(0, .959, .008), axle="-z", at=(0, .9587, .0225))}),
    # rails and ties stay, everything else rolls. In the sawmills it stood inside the motor of the saw: it goes back by .70 m and the barrel behind it by .85 m
    "DH_LOG_CARRIAGE_V01": dict(model=SET + "Atlas/DH_LOG_CARRIAGE/DH_LOG_CARRIAGE_V01", prefabs=[SET + "Variants/DH_LOG_CARRIAGE_V01.prefab", SITES + "Sawmill_0.prefab", SITES + "Sawmill_1.prefab"], short="LogCarriage",
                                parts={"Axle1": dict(pick=on(-.85, .221), axle="-z", at=(-.85, .2205, 0), up="Carriage"), "Axle2": dict(pick=on(.85, .221), axle="-z", at=(.85, .2205, 0), up="Carriage"), "Carriage": dict(pick=lambda lo, hi: hi[1] > .15, at=(0, 0, 0))},
                                shift={"Sawmill_0": ("DH_LOG_CARRIAGE_0", (.70, mill_log.UP, .0025), BOX), "Sawmill_1": ("DH_LOG_CARRIAGE_0", (.70, mill_log.UP, .0425), BOX)}, push=("RustyBarrel", "z", "-4", "-4.85"), extra=mill_log.extra, listed=("Assets/Art/ProceduralProps/KitMillSaw.prefab", "Blade")),
    # the fan of the generator lay between the slats of its grille: now there is a hole behind them, and it turns in there
    "DH_BASE_GENERATOR_V01": dict(model=SET + "Atlas/DH_BASE_GENERATOR/DH_BASE_GENERATOR_V01", prefabs=[SET + "Variants/DH_BASE_GENERATOR_V01.prefab"], short="BaseGenerator", before=lambda G: hollow(G),
                                  parts={"Fan": dict(pick=lambda lo, hi: abs(lo[0] + hi[0] + 2 * .782) < .002 and hi[1] - lo[1] > .19 and hi[2] - lo[2] < .30, axle="x", at=(-.782, .6868, .0600), again=.7066 / .7266)}),
}
AXLE = {None: (np.eye(3), (0, 0, 0, 1), (0, 0, 0)), "x": (np.eye(3), (0, 0, 0, 1), (0, 0, 0)), "-z": (np.array([[0, 0, -1], [0, 1, 0], [1, 0, 0.]]), (0, .7071068, 0, .7071068), (0, 90, 0))}      # rows: the axes of the part, seen from the prop
FLIP = np.array([-1, 1, 1.])                                                                                                                           # an FBX of this family has x the other way round
guid = lambda path: hashlib.md5(("debt hunt kit2 " + path).encode()).hexdigest()
kids = lambda e, name: [c for c in e.elems if c.id == name]
one = lambda e, name: kids(e, name)[0]
val = lambda e, name: np.array(one(e, name).props[0])


class Geo: pass


def shape(g):
    G = Geo(); G.v = val(g, b"Vertices").reshape(-1, 3) * FLIP; pvi = val(g, b"PolygonVertexIndex"); G.end = pvi < 0; G.idx = np.where(G.end, -pvi - 1, pvi); G.poly = np.r_[0, np.cumsum(G.end)[:-1]]; G.n = G.poly[-1] + 1
    def corners(l, what, index):
        assert one(l, b"MappingInformationType").props[0] == b"ByPolygonVertex"; a = val(l, what).reshape(-1, 3 if what == b"Normals" else 2); return a[val(l, index)] if one(l, b"ReferenceInformationType").props[0] == b"IndexToDirect" else a
    G.normal = corners(one(g, b"LayerElementNormal"), b"Normals", b"NormalsIndex") * FLIP; G.uv = [(one(l, b"Name").props[0], corners(l, b"UV", b"UVIndex")) for l in kids(g, b"LayerElementUV")]
    # what hangs together; corners at one place belong together also when they are two points in the file
    key = np.unique(np.round(G.v, 5), axis=0, return_inverse=True)[1].ravel()[G.idx]; label = np.arange(key.max() + 1)
    while True:
        low = np.full(G.n, len(label)); np.minimum.at(low, G.poly, label[key]); new = label.copy(); np.minimum.at(new, key, low[G.poly])
        if (new == label).all(): break
        label = new
    G.piece = np.zeros(G.n, int); G.piece[G.poly] = label[key]
    return G


def read(path):
    """the meshes of a file by the names of their objects"""
    root, version = parse_fbx.parse(path); o = one(root, b"Objects"); names = {m.props[0]: m.props[1].split(b"\0")[0].decode() for m in kids(o, b"Model")}; to = {c.props[1]: c.props[2] for c in one(root, b"Connections").elems if c.props[0] == b"OO"}
    out = {names[to[g.props[0]]]: shape(g) for g in kids(o, b"Geometry")}; frame = Geo(); frame.root, frame.version = root, version; return out, frame


def belongs(G, pick):
    on = np.zeros(G.n, bool)
    for p in np.unique(G.piece):
        q = G.v[G.idx[G.piece[G.poly] == p]]
        if pick(q.min(0), q.max(0)): on |= G.piece == p
    return on


def hollow(G):
    """a round hole in the front of the generator, out of its own faces and pictures: a dark tunnel in which the fan has room to turn"""
    c = lambda lo, hi: (np.add(lo, hi) / 2, np.subtract(hi, lo)); near = lambda a, b, d=.004: np.abs(np.subtract(a, b)).max() < d; assert G.end[2::3].all(); tri = np.arange(len(G.idx)).reshape(-1, 3); V = G.v[G.idx].reshape(-1, 3, 3); N = G.normal.reshape(-1, 3, 3); mid = np.array([.6868, .06]); FRONT, BACK = -.82, -.735
    disc = belongs(G, lambda lo, hi: near(c(lo, hi)[0], (-.84, .687, .06)) and hi[1] - lo[1] > .6); fan = belongs(G, lambda lo, hi: abs(c(lo, hi)[0][0] + .83) < .001 and .19 < hi[1] - lo[1] < .31 and hi[2] - lo[2] < .30); box = belongs(G, lambda lo, hi: near(c(lo, hi)[0], (-.71, .658, .06))); assert disc.sum() == 70 and fan.sum() == 72 and box.sum() == 44, (disc.sum(), fan.sum(), box.sum())
    front = box & (np.abs(V[..., 0] - FRONT).max(1) < 1e-4); cap = disc & (np.ptp(V[..., 0], axis=1) < 1e-4); wall = disc & ~cap; assert front.sum() == 2 and cap.sum() == 22 and wall.sum() == 48
    P = V[front].reshape(-1, 3); one_ = lambda q: np.c_[q[:, 1:], np.ones(len(q))]; maps = [np.linalg.lstsq(one_(P), uv[tri[front].ravel()], rcond=None)[0] for _, uv in G.uv]; assert np.abs(one_(P) @ maps[0] - G.uv[0][1][tri[front].ravel()]).max() < 1e-4       # the pictures of the front: it has the dark of the opening
    # the front with a hole: from the rim of the tunnel to its four corners
    ang = lambda q: np.arctan2(q[:, 2] - mid[1], q[:, 1] - mid[0]); order = lambda q: q[np.argsort(ang(q))]; rim = np.unique(np.round(V[cap].reshape(-1, 3), 6), axis=0); rim[:, 0] = FRONT; rim, out = order(rim), order(np.unique(np.round(P, 6), axis=0)); assert len(rim) == 24 and len(out) == 4
    b = np.r_[ang(out), ang(out)[:1] + 2 * np.pi]; R = np.roll(rim, -int(np.argmin(np.abs((ang(rim) - b[0] + np.pi) % (2 * np.pi) - np.pi))), 0); a = np.unwrap(ang(R)); a = np.r_[a, a[0] + 2 * np.pi]; a += np.round((b[0] - a[0]) / (2 * np.pi)) * 2 * np.pi; faces = []; i = j = 0
    while i < 24 or j < 4:
        if j == 4 or (i < 24 and (a[i] + a[i + 1]) / 2 < (b[j] + b[j + 1]) / 2): faces.append((R[i % 24], R[(i + 1) % 24], out[j % 4])); i += 1
        else: faces.append((R[i % 24], out[(j + 1) % 4], out[j % 4])); j += 1
    F = np.array(faces); side = np.sign(np.cross(P[1] - P[0], P[2] - P[0])[0]); F = np.array([t if np.cross(t[1] - t[0], t[2] - t[0])[0] * side > 0 else t[::-1] for t in F]); area = lambda T: np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1).sum() / 2; hole = 12 * np.sin(np.pi / 12) * .3533 * .3633; assert abs(area(P.reshape(-1, 3, 3)) - area(F) - hole) < .002, (area(P.reshape(-1, 3, 3)), area(F), hole)
    # the rim that stood in front stays and closes to the front; behind it the tunnel, whose faces look inward, and its end
    W, ahead = V[wall].copy(), V[wall][..., 0] < -.84; W[..., 0] = np.where(ahead, -.85, FRONT); T = V[wall][:, ::-1].copy(); T[..., 0] = np.where(ahead[:, ::-1], -.85, BACK); C = V[cap][:, ::-1].copy(); C[..., 0] = BACK; flat = np.array([-1, 0, 0.]); inward = np.concatenate([np.zeros((len(T), 3, 1)), (mid - T[..., 1:]) * (1, .945)], -1); inward /= np.linalg.norm(inward, axis=-1, keepdims=True)
    def dark(q, k): p = q.copy(); p[:, 1:] = mid + (p[:, 1:] - mid) * k[:, None]; return [one_(p) @ m for m in maps]
    t, e = T.reshape(-1, 3), C.reshape(-1, 3); new = [(F.reshape(-1, 3), np.tile(flat, (F.size // 3, 1)), [one_(F.reshape(-1, 3)) @ m for m in maps]), (W.reshape(-1, 3), N[wall].reshape(-1, 3), [uv[tri[wall].ravel()] for _, uv in G.uv]), (t, inward.reshape(-1, 3), dark(t, np.where(t[:, 0] < -.84, .95, .70))), (e, np.tile(flat, (len(e), 1)), dark(e, np.full(len(e), .70)))]
    G.v[np.unique(G.idx[fan[G.poly]]), 0] += .048; keep = ~(front | disc); on = keep[G.poly]; v, n = (np.concatenate(x) for x in list(zip(*new))[:2]); out = Geo(); out.v = np.concatenate([G.v, v]); out.idx = np.r_[G.idx[on], len(G.v) + np.arange(len(v))]; out.end = np.r_[G.end[on], np.arange(len(v)) % 3 == 2]; out.poly = np.r_[0, np.cumsum(out.end)[:-1]]; out.n = out.poly[-1] + 1; out.normal = np.concatenate([G.normal[on], n])
    out.uv = [(name, np.concatenate([uv[on], *(x[2][i] for x in new)])) for i, (name, uv) in enumerate(G.uv)]; out.piece = np.r_[G.piece[keep], np.full(len(v) // 3, G.piece.max() + 1)]; print(f"  the front has a hole now: {len(F)} faces for 2, tunnel {len(T)}, its end {len(C)}"); return out


def middle(G, faces, axle):
    """the middle of the part, and how much shorter it must be along the prop to be round"""
    p = G.v[np.unique(G.idx[faces[G.poly]])]; lo, hi = p.min(0), p.max(0); side = 2 if axle == "x" else 0; return (lo + hi) / 2, (hi[1] - lo[1]) / (hi[side] - lo[side])


def cut(G, faces, pivot=(0, 0, 0), turn=np.eye(3), size=(1, 1, 1)):
    c = faces[G.poly]; used, idx = np.unique(G.idx[c], return_inverse=True); g = Geo(); g.v = (G.v[used] - pivot) @ turn.T * size; n = G.normal[c] @ turn.T / size
    g.normal = n / np.linalg.norm(n, axis=1, keepdims=True); g.uv = [(name, uv[c]) for name, uv in G.uv]; g.end = G.end[c]; g.idx = idx.ravel(); return g


# ---------------------------------------------------------------- FBX, with the writer of Blender

def E(parent, id, *props):
    e = encode_bin.FBXElem(id); parent.elems.append(e)
    for p in props:
        if isinstance(p, bytes): e.add_string(p)
        elif isinstance(p, (int, np.integer)): e.add_int64(int(p)) if id in (b"Geometry", b"Model", b"C") else e.add_int32(int(p))
        elif p.dtype.kind == "f": e.add_float64_array(array.array(data_types.ARRAY_FLOAT64, p.ravel().tolist()))
        else: e.add_int32_array(array.array(data_types.ARRAY_INT32, p.ravel().tolist()))
    return e


ADD = {"B": "add_bool", "C": "add_char", "Z": "add_int8", "Y": "add_int16", "I": "add_int32", "L": "add_int64", "F": "add_float32", "D": "add_float64", "R": "add_bytes", "S": "add_string",
       "f": "add_float32_array", "i": "add_int32_array", "d": "add_float64_array", "l": "add_int64_array", "b": "add_bool_array", "c": "add_byte_array"}


def copy(parent, e):
    n = encode_bin.FBXElem(e.id)
    if parent is not None: parent.elems.append(n)
    for p, t in zip(e.props, e.props_type): getattr(n, ADD[chr(t)])(p)
    for k in e.elems: copy(n, k)
    return n


def direct(parent, layer, number, name, what, values, index):
    vals, at = np.unique(values, axis=0, return_inverse=True); l = E(parent, layer, number); E(l, b"Version", 101); E(l, b"Name", name)
    E(l, b"MappingInformationType", b"ByPolygonVertex"); E(l, b"ReferenceInformationType", b"IndexToDirect"); E(l, what, vals); E(l, index, at.ravel())


def geometry(objects, id, name, g):
    e = E(objects, b"Geometry", id, name + b"\0\1Geometry", b"Mesh"); E(e, b"Properties70"); E(e, b"GeometryVersion", 124); E(e, b"Vertices", g.v * FLIP); E(e, b"PolygonVertexIndex", np.where(g.end, -g.idx - 1, g.idx))
    first = np.r_[0, np.nonzero(g.end)[0][:-1] + 1]; poly = np.r_[0, np.cumsum(g.end)[:-1]]; nxt = np.where(g.end, first[poly], np.arange(len(g.idx)) + 1)
    pair = np.sort(np.c_[g.idx, g.idx[nxt]], axis=1); E(e, b"Edges", np.sort(np.unique(pair, axis=0, return_index=True)[1]))
    direct(e, b"LayerElementNormal", 0, b"", b"Normals", g.normal * FLIP, b"NormalsIndex")
    for i, (n, uv) in enumerate(g.uv): direct(e, b"LayerElementUV", i, n, b"UV", uv, b"UVIndex")
    for i in range(len(g.uv)):
        l = E(e, b"Layer", i); E(l, b"Version", 100)
        for kind in ([b"LayerElementNormal"] if i == 0 else []) + [b"LayerElementUV"]: k = E(l, b"LayerElement"); E(k, b"Type", kind); E(k, b"TypedIndex", i)


def write(path, sample, parts):
    """parts: (name, Geo). The frame of the file is that of the delivered one, without its materials and pictures."""
    root = encode_bin.FBXElem(b""); n = len(parts)
    for e in sample.root.elems:
        if e.id == b"Definitions":
            d = E(root, b"Definitions"); E(d, b"Version", 100); E(d, b"Count", 1 + 2 * n)
            for t in kids(e, b"ObjectType"):
                if t.props[0] not in (b"GlobalSettings", b"Geometry", b"Model"): continue
                o = E(d, b"ObjectType", t.props[0]); E(o, b"Count", 1 if t.props[0] == b"GlobalSettings" else n)
                for k in t.elems:
                    if k.id != b"Count": copy(o, k)
        elif e.id == b"Objects":
            o = E(root, b"Objects"); model = one(e, b"Model"); ids = [int(guid(name)[:7], 16) + 1000 for name, _ in parts]; assert len({*ids, *(i + 1 for i in ids)}) == 2 * n
            for i, (name, g) in zip(ids, parts): geometry(o, i, name.encode(), g)
            for i, (name, g) in zip(ids, parts):
                m = E(o, b"Model", i + 1, name.encode() + b"\0\1Model", b"Mesh")
                for k in model.elems: copy(m, k)
        elif e.id == b"Connections":
            c = E(root, b"Connections")
            for i in ids: E(c, b"C", b"OO", i + 1, 0); E(c, b"C", b"OO", i, i + 1)
        else: copy(root, e)
    os.makedirs(os.path.dirname(path), exist_ok=True); encode_bin.write(path, root, sample.version)


def same(path):
    """the writer gives back the delivered file byte by byte"""
    root, version = parse_fbx.parse(path); again = f"{OUT}/again.fbx"; encode_bin.write(again, copy(None, root), version); ok = open(path, "rb").read() == open(again, "rb").read(); os.remove(again); return ok


# ---------------------------------------------------------------- prefabs, as text

BASE = "  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n"
f = lambda x: "%.6g" % (x if abs(x) > 1e-7 else 0)


def thing(go, tr, name, up, comps=(), below=(), at=(0, 0, 0), turn=(0, 0, 0, 1), hint=(0, 0, 0)):
    return (f"--- !u!1 &{go}\nGameObject:\n{BASE}  serializedVersion: 6\n  m_Component:\n" + "".join(f"  - component: {{fileID: {c}}}\n" for c in (tr, *comps)) + f"  m_Layer: 0\n  m_Name: {name}\n  m_TagString: Untagged\n  m_Icon: {{fileID: 0}}\n  m_NavMeshLayer: 0\n  m_StaticEditorFlags: 0\n  m_IsActive: 1\n"
            f"--- !u!4 &{tr}\nTransform:\n{BASE}  m_GameObject: {{fileID: {go}}}\n  serializedVersion: 2\n  m_LocalRotation: {{x: {f(turn[0])}, y: {turn[1]:.8g}, z: {f(turn[2])}, w: {turn[3]:.8g}}}\n  m_LocalPosition: {{x: {f(at[0])}, y: {f(at[1])}, z: {f(at[2])}}}\n  m_LocalScale: {{x: 1, y: 1, z: 1}}\n  m_ConstrainProportionsScale: 0\n"
            + ("  m_Children:\n" + "".join(f"  - {{fileID: {k}}}\n" for k in below) if below else "  m_Children: []\n") + f"  m_Father: {{fileID: {up}}}\n  m_LocalEulerAnglesHint: {{x: {f(hint[0])}, y: {f(hint[1])}, z: {f(hint[2])}}}\n")


def patch(text, path, old, model, meshes, places):
    """old: guids of the delivered models by tier; model: guid of the new one; meshes: (part, tier) -> id; places: part -> at, turn, hint, up (the part that carries it), mat (guid of a material of its own), sites (only in the world). Gives the new text and how often the prop stands in it.
    The parts hang on the object that holds the tiers as its children, or, where the first tier is the object itself, on that one."""
    docs = re.split(r"(?=^--- !u!)", text, flags=re.M); at = {m[1]: i for i, d in enumerate(docs) if (m := re.match(r"--- !u!\d+ &(-?\d+)", d))}; ref = lambda d, key: re.search(rf"^  {key}: \{{fileID: (-?\d+)", d, re.M)[1]; found = {}
    for i, d in enumerate(docs):
        m = re.search(r"^  m_Mesh: \{fileID: -?\d+, guid: (\w+), type: 3\}", d, re.M)
        if not d.startswith("--- !u!33 ") or not m or m[1] not in old: continue
        go = ref(d, "m_GameObject"); comps = re.findall(r"component: \{fileID: (-?\d+)\}", docs[at[go]]); tr, mr = (next(c for c in comps if docs[at[c]].startswith(k)) for k in ("--- !u!4 ", "--- !u!23 "))
        tiered = re.search(r"^  m_Name: (?:Tier\d|Production LOD\d)$", docs[at[go]], re.M); found.setdefault(ref(docs[at[tr]], "m_Father") if tiered else tr, []).append((old.index(m[1]), i, mr))
    tail = ""
    for up, tiers in found.items():
        num = lambda *a: int(hashlib.md5("|".join(map(str, (path, up, *a))).encode()).hexdigest()[:15], 16) + 10 ** 6; news = []
        here = {w: x for w, x in places.items() if not x.get("sites") or path.startswith(SITES)}
        for part, x in here.items():
            boss = x.get("up"); below = [num(p, "tr") for p, y in here.items() if y.get("up") == part]; foot = num(boss, "tr") if boss else up; pivot = np.subtract(x["at"], here[boss]["at"]) if boss else x["at"]
            for tier, i, mr in sorted(tiers):
                if (part, tier) not in meshes: continue
                go, tr, mf, me = (num(part, tier, k) for k in ("go", "tr", "mf", "mr")); assert not {str(go), str(tr), str(mf), str(me)} & set(at); tail += thing(go, tr, f"Tier{tier}", num(part, "tr"), (mf, me)); below.append(tr)
                tail += f"--- !u!33 &{mf}\nMeshFilter:\n{BASE}  m_GameObject: {{fileID: {go}}}\n  m_Mesh: {{fileID: {meshes[part, tier]}, guid: {model}, type: 3}}\n"
                tail += re.sub(r"m_GameObject: \{fileID: -?\d+\}", f"m_GameObject: {{fileID: {go}}}", re.sub(r"^--- !u!23 &-?\d+", f"--- !u!23 &{me}", docs[at[mr]]), count=1) if not x.get("mat") else re.sub(r"  m_Materials:\n(?:  - \{.*\}\n)+", f"  m_Materials:\n  - {{fileID: 2100000, guid: {x['mat']}, type: 2}}\n", re.sub(r"m_GameObject: \{fileID: -?\d+\}", f"m_GameObject: {{fileID: {go}}}", re.sub(r"^--- !u!23 &-?\d+", f"--- !u!23 &{me}", docs[at[mr]]), count=1))
                for j, d in enumerate(docs):
                    if d.startswith("--- !u!205 "): docs[j] = d.replace(f"    - renderer: {{fileID: {mr}}}\n", f"    - renderer: {{fileID: {mr}}}\n    - renderer: {{fileID: {me}}}\n")
            tail += thing(num(part, "go"), num(part, "tr"), part, foot, (), below, pivot, x["turn"], x["hint"]); news += [] if boss else [num(part, "tr")]
        for tier, i, mr in tiers: docs[i] = re.sub(r"m_Mesh: \{.*\}", f"m_Mesh: {{fileID: {meshes['Body', tier]}, guid: {model}, type: 3}}", docs[i])
        rows = "".join(f"  - {{fileID: {n}}}\n" for n in news); d = docs[at[up]]; docs[at[up]] = d.replace("  m_Children: []\n", "  m_Children:\n" + rows) if "  m_Children: []\n" in d else re.sub(r"(  m_Children:\n(?:  - \{.*\}\n)+)", lambda m: m[1] + rows, d); assert docs[at[up]] != d
    return "".join(docs) + tail, len(found)


def shifted(text, name, by, box):
    """an object goes along its own axes, its collider covers the way that its parts take (size and middle along x and y)"""
    docs = re.split(r"(?=^--- !u!)", text, flags=re.M); at = {m[1]: i for i, d in enumerate(docs) if (m := re.match(r"--- !u!\d+ &(-?\d+)", d))}; go = next(d for d in docs if d.startswith("--- !u!1 ") and f"  m_Name: {name}\n" in d); comps = [at[c] for c in re.findall(r"component: \{fileID: (-?\d+)\}", go)]
    t = next(i for i in comps if docs[i].startswith("--- !u!4 ")); v = lambda key: np.array([float(x.split(":")[1]) for x in re.search(rf"  {key}: \{{(.*)\}}", docs[t])[1].split(",")]); q, a = v("m_LocalRotation"), np.array(by, float); u = 2 * np.cross(q[:3], a); p = v("m_LocalPosition") + a + q[3] * u + np.cross(q[:3], u)
    docs[t] = re.sub(r"m_LocalPosition: \{.*\}", f"m_LocalPosition: {{x: {f(p[0])}, y: {f(p[1])}, z: {f(p[2])}}}", docs[t]); b = next(i for i in comps if docs[i].startswith("--- !u!65 ")); docs[b] = re.sub(r"m_Size: \{x: [^,]*, y: [^,]*,", f"m_Size: {{x: {box[0][0]}, y: {box[0][1]},", re.sub(r"m_Center: \{x: [^,]*, y: [^,]*,", f"m_Center: {{x: {box[1][0]}, y: {box[1][1]},", docs[b])); print(f"  {name} now at {p.round(4)}"); return "".join(docs)


def pushed(text, name, axis, was, now):
    """another prop inside of the prefab makes room"""
    docs = re.split(r"(?=^--- !u!)", text, flags=re.M); hit = [i for i, d in enumerate(docs) if d.startswith("--- !u!1001 ") and re.search(rf"propertyPath: m_Name\n\s+value: {name}\n", d)]; assert len(hit) == 1, (name, len(hit)); d, n = re.subn(rf"(propertyPath: m_LocalPosition\.{axis}\n\s+value: ){was}\n", rf"\g<1>{now}\n", docs[hit[0]]); assert n == 1, f"{name} does not lie at {axis} {was}"; docs[hit[0]] = d; return "".join(docs)


def listed(text, inner, path, part):
    """a new part inside of another prefab that stands in this one goes into the same step of the LODGroup as its neighbor, or it would stay when the others disappear"""
    docs = re.split(r"(?=^--- !u!)", text, flags=re.M); own = re.split(r"(?=^--- !u!)", inner, flags=re.M); at = {m[1]: d for d in own if (m := re.match(r"--- !u!\d+ &(-?\d+)", d))}; ref = lambda d, key: re.search(rf"^  {key}: \{{fileID: (-?\d+)", d, re.M)[1]; G = re.search(r"^guid: (\w+)", open(f"{PROJECT}/{path}.meta").read(), re.M)[1]; name = lambda d: re.search(r"m_Name: (.*)", d)[1]
    boss = next(d for d in own if d.startswith("--- !u!1 ") and name(d) == part); tr = next(c for c in re.findall(r"component: \{fileID: (-?\d+)\}", boss)); kid = re.findall(r"^  - \{fileID: (-?\d+)\}", at[tr], re.M)[0]; mr = next(c for c in re.findall(r"component: \{fileID: (-?\d+)\}", at[ref(at[kid], "m_GameObject")]) if at[c].startswith("--- !u!23 "))
    row = next(i for i, d in enumerate(docs) if re.match(r"--- !u!23 &-?\d+ stripped", d) and f"guid: {G}," in d); m = re.match(r"--- !u!23 &(-?\d+) stripped", docs[row])[1]; src = re.search(r"m_CorrespondingSourceObject: \{fileID: (-?\d+)", docs[row])[1]; box = re.search(r"m_PrefabInstance: \{fileID: (-?\d+)", docs[row])[1]; cross = lambda a, b: (int(a) ^ int(b)) & 0x7FFFFFFFFFFFFFFF; assert cross(src, box) == int(m), "the way in which Unity counts such ids"
    new = str(cross(mr, box)); assert f"&{new}" not in text; docs[row] += docs[row].replace(f"&{m} ", f"&{new} ").replace(f"fileID: {src},", f"fileID: {mr},"); n = 0
    for i, d in enumerate(docs):
        if d.startswith("--- !u!205 ") and f"fileID: {m}}}" in d: docs[i] = d.replace(f"    - renderer: {{fileID: {m}}}\n", f"    - renderer: {{fileID: {m}}}\n    - renderer: {{fileID: {new}}}\n"); n += 1
    assert n == 1, n; print(f"  {part} of {os.path.basename(path)} stands in the LODGroup, too ({new})"); return "".join(docs)


if __name__ == "__main__":
    ID, PROJECT, OUT = sys.argv[sys.argv.index("--") + 1:][:3]; J = JOBS[ID]; os.makedirs(OUT, exist_ok=True); text = lambda p: open(f"{PROJECT}/{p}", encoding="utf-8", newline="").read()
    files = [f"{PROJECT}/{J['model']}{t}.fbx" for t in ("", "_LOD1", "_LOD2")]; got = [read(p) for p in files]; tiers = [next(iter(g.values())) for g, _ in got]; print("the writer gives back the delivered files:", [same(p) for p in files]); parts, places, shrink = [], {}, {}
    if "before" in J: tiers[0] = J["before"](tiers[0])
    for lod, G in enumerate(tiers):
        on, taken = {}, np.zeros(G.n, bool)
        for w, p in J["parts"].items(): on[w] = belongs(G, p["pick"]) & ~taken; taken |= on[w]
        rest = ~taken; print(f"tier {lod}: {G.n} faces, body {rest.sum()}", *(f"{w} {o.sum()}" for w, o in on.items())); assert lod or all(o.any() for o in on.values()); parts.append((f"{J['short']}_Body_LOD{lod}", cut(G, rest)))
        for w, p in J["parts"].items():
            if not on[w].any(): continue
            again, axle = p.get("again"), p.get("axle"); m, k = middle(G, on[w], axle or "x"); k = again if isinstance(again, float) else k; T, q, hint = AXLE[axle]; m = np.array(p.get("at", m), float); places.setdefault(w, dict(at=m, turn=q, hint=hint, up=p.get("up"))); assert np.abs(m - places[w]["at"]).max() < .003, (m, places[w]["at"]); g = cut(G, on[w], places[w]["at"], T, (1, 1, k if again else 1)); r = np.hypot(g.v[:, 1], g.v[:, 2]); parts.append((f"{J['short']}_{w}_LOD{lod}", g))
            shrink[w] = float(k) if again else 1.0; print(f"  {w}: middle at ({m[0]:.4f}, {m[1]:.4f}, {m[2]:.4f}), {'was' if again else 'is'} {1 / k:.4f} times too long, radius {r.max():.4f}, width {np.ptp(g.v[:, 0]):.3f}")
    for w, (geos, mat, up) in (J["extra"](sys.modules[__name__], PROJECT, OUT) if "extra" in J else {}).items():
        own = f"{OUT}/{mat}.meta"; places[w] = dict(at=np.zeros(3), turn=(0, 0, 0, 1), hint=(0, 0, 0), up=up, sites=True, mat=re.search(r"^guid: (\w+)", open(own if os.path.exists(own) else f"{PROJECT}/{mat}.meta").read(), re.M)[1]); parts += [(f"{J['short']}_{w}_LOD{k}", g) for k, g in enumerate(geos)]
    rel = f"{HOME}{ID}/{ID}_SPLIT.fbx"; path = f"{OUT}/{rel}"; write(path, got[0][1], parts)
    put = lambda p, t: (os.makedirs(os.path.dirname(f"{OUT}/{p}"), exist_ok=True), open(f"{OUT}/{p}", "w", encoding="utf-8", newline="").write(t)); put(rel + ".meta", re.sub(r"^guid: \w+", "guid: " + guid(rel), text(HOME + "DH_SAFE/DH_SAFE_V01.fbx.meta"), count=1, flags=re.M))
    folder = os.path.dirname(rel); put(folder + ".meta", f"fileFormatVersion: 2\nguid: {guid(folder)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
    ids = {name: i for i, (kind, name) in fbxids.ids(path).items() if kind == "Mesh"}; meshes = {(n.split("_")[-2], int(n[-1])): ids[n] for n, _ in parts}; old = [re.search(r"^guid: (\w+)", text(f"{J['model']}{t}.fbx.meta"), re.M)[1] for t in ("", "_LOD1", "_LOD2")]
    for p in J["prefabs"]:
        t = text(p); crlf = "\r\n" in t; new, n = patch(t.replace("\r\n", "\n"), p, old, guid(rel), meshes, places)
        if p.startswith(SITES): new = listed(pushed(shifted(new, *J["shift"][os.path.basename(p)[:-7]]), *J["push"]), open(f"{OUT}/{J['listed'][0]}", encoding="utf-8").read().replace("\r\n", "\n"), *J["listed"])
        put(p, new.replace("\n", "\r\n") if crlf else new); print(p, n, "times"); assert n
    s = lambda p: "new(" + ",".join((q := f"{round(float(x), 4):.4f}".rstrip("0").rstrip("."), "0" if q in ("0", "-0") else q.replace("0.", ".", 1) + "f" if "." in q else q)[1] for x in p) + ")"
    for name, g in parts:
        w = name.split("_")[-2]
        if not name.endswith("LOD0") or places.get(w, {}).get("sites"): continue
        at, T = (np.zeros(3), np.eye(3)) if w == "Body" else (places[w]["at"], AXLE[J["parts"][w].get("axle")][0]); u = g.v @ T + at; print(f'            ("{J["prefabs"][0][:-7]}","{"" if w == "Body" else w}",{s(at)},{s(u.min(0))},{s(u.max(0))},{int(g.end.sum())}),')
    json.dump(dict(new=rel, prefabs=J["prefabs"], anchor=next(iter(J["shift"].values()))[0] if "shift" in J else "", fresh=[w for w, x in places.items() if x.get("sites")], reshaped="before" in J, turns=[w for w, p in J["parts"].items() if p.get("axle")], slides=[w for w, p in J["parts"].items() if p.get("up") or not p.get("axle")] + [w for w, x in places.items() if x.get("sites") and x["up"]], old=[J["model"] + t + ".fbx" for t in ("", "_LOD1", "_LOD2")], shrink=shrink), open(f"{OUT}/{ID}.json", "w"), indent=1)
    print("triangles", {n: int(g.end.sum()) for n, g in parts}); print("written", path, os.path.getsize(path))
