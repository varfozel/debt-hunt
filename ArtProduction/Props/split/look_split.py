"""blender -b --factory-startup --python look_split.py -- JOB PROJECT IN PICTURE [angle ...]
First the numbers: the prop is put together from the new prefab as the game does it, and every corner is compared with the delivered one. Then pictures, the parts turned by the angles."""
import json, math, os, re, sys, time
import bpy, numpy as np
from mathutils import Vector as V
from mathutils.kdtree import KDTree
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import split, fbxids
ID, PROJECT, IN, PIC, *turns = sys.argv[sys.argv.index("--") + 1:]; J = json.load(open(f"{IN}/{ID}.json")); turns = [float(a) for a in turns] or [0, 25]
vec = lambda d, key: np.array([float(x.split(":")[1]) for x in re.search(rf"  {key}: \{{(.*)\}}", d)[1].split(",")]); ref = lambda d, key: re.search(rf"^  {key}: \{{fileID: (-?\d+)", d, re.M)[1]
def matrix(q): x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
new, _ = split.read(f"{IN}/{J['new']}"); names = {str(i): n for i, (k, n) in fbxids.ids(f"{IN}/{J['new']}").items() if k == "Mesh"}; NEW = split.guid(J["new"])


def stand(path):
    """every new mesh of a prefab: way, mesh, turn, place seen from the prop, tier; and the ways of ids checked"""
    text = open(f"{IN}/{path}", encoding="utf-8").read().replace("\r\n", "\n"); docs = {m[1]: m[2] for m in re.finditer(r"^--- !u!\d+ &(-?\d+)[^\n]*\n(.*?)(?=^--- |\Z)", text, re.M | re.S)}; lods = re.findall(r"renderers:\n((?:    - renderer: .*\n)+)", text); out = []; stop = J["anchor"] if path.startswith(split.SITES) else ""; title = lambda tr: re.search(r"m_Name: (.*)", docs[ref(docs[tr], "m_GameObject")])[1]
    owner = {ref(x, "m_GameObject"): j for j, x in docs.items() if x.startswith("Transform:") and "m_LocalPosition" in x}; shows = {ref(x, "m_GameObject"): j for j, x in docs.items() if x.startswith("MeshRenderer:") and "m_Materials" in x}
    for d in docs.values():
        if not d.startswith("MeshFilter") or f"guid: {NEW}" not in d: continue
        go = ref(d, "m_GameObject"); tr = owner[go]; R, p, way = np.eye(3), np.zeros(3), []
        while tr != "0" and not (stop and title(tr) == stop):
            x = docs[tr]
            if ref(x, "m_Father") != "0": r = matrix(vec(x, "m_LocalRotation")); p = r @ p + vec(x, "m_LocalPosition"); R = r @ R; assert tr in re.findall(r"^  - \{fileID: (-?\d+)\}", docs[ref(x, "m_Father")], re.M), "father and child"
            way.insert(0, title(tr)); tr = ref(x, "m_Father")
        tier = [k for k, l in enumerate(lods) if f"fileID: {shows[go]}}}" in l]; assert len(tier) == (1 if lods else 0), (way, tier); out.append(("/".join(way), names[ref(d, "m_Mesh")], R, p, tier[0] if tier else 0))
    assert not any(g in text for g in OLD), "it still shows the old mesh"; return sorted(out, key=lambda x: x[0]), text


OLD = [re.search(r"^guid: (\w+)", open(f"{PROJECT}/{x}.meta").read(300), re.M)[1] for x in J["old"]]
rx = lambda a: np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])
def soup(G, R=np.eye(3), p=np.zeros(3), long=1.0):
    S = np.array([1, 1, long]); n = G.normal / S; n /= np.linalg.norm(n, axis=1, keepdims=True); return ((G.v * S)[G.idx] @ R.T + p).reshape(-1, 3, 3), (n @ R.T).reshape(-1, 3, 3), np.stack([u for _, u in G.uv], 1).reshape(-1, 3, len(G.uv), 2)
def compare(placed):
  for lod, path in enumerate(J["old"]):
    if not any(k == lod for *_, k in placed): continue
    old = next(iter(split.read(f"{PROJECT}/{path}")[0].values())); a, an, au = soup(old); parts = [soup(new[n], R, p, 1 / J["shrink"].get(n.split("_")[-2], 1)) for _, n, R, p, k in placed if k == lod and n.split("_")[-2] not in J.get("fresh", [])]; b, bn, bu = (np.concatenate(x) for x in zip(*parts))
    kd = KDTree(len(a)); [kd.insert(V(c), i) for i, c in enumerate(a.mean(1))]; kd.balance(); used = set(); far = bent = tex = 0
    for i, c in enumerate(b.mean(1)):
        j = min((h[1] for h in kd.find_n(V(c), 6)), key=lambda j: (j in used, np.abs(au[j] - bu[i]).max() + np.abs(a[j] - b[i]).max())); used.add(j); far = max(far, np.abs(a[j] - b[i]).max()); tex = max(tex, np.abs(au[j] - bu[i]).max()); bent = max(bent, np.degrees(np.arccos(np.clip((an[j] * bn[i]).sum(1), -1, 1))).max())
    if J.get("reshaped") and lod == 0: near = [i for i, c in enumerate(b.mean(1)) if min(np.abs(a[h[1]] - b[i]).max() for h in kd.find_n(V(c), 6)) < 1e-5]; print(f"tier 0 has a new shape: {len(a)} triangles before, {len(b)} now, {len(near)} of them untouched"); continue
    print(f"tier {lod}: {len(a)} triangles before, {len(b)} now, every one found: {len(used) == len(a) == len(b)}; farthest corner {far * 1000:.3f} mm, UV {tex:.6f}, normal {bent:.3f} degrees")
for path in J["prefabs"][::-1]:
    placed, text = stand(path); print("==", path)
    for w, n, R, p, k in placed: print(f"  tier {k}  {w or '(itself)'} <- {n}  at {p.round(4)}")
    compare(placed)
if PIC == "-": sys.exit()
def scene(tier, angle):
    """the corners, normals and UVs of one tier in place, the moving parts moved on by the angle"""
    out = []
    for _, n, R, p, k in placed:
        w = n.split("_")[-2]
        if k == tier: v, nn, uv = soup(new[n], R @ (rx(math.radians(angle)) if w in J["turns"] else np.eye(3)), p + (np.array([math.radians(angle) * .1105, 0, 0]) if w in J["slides"] else 0)); out.append((v, nn, uv[:, :, 0]))
    return out
if os.environ.get("SOFT"):                                                                          # without the graphics card: SOFT="tier:angle:azimuth,height,distance,x,y,z ..."
    import soft
    where = [f"{PROJECT}/Assets/Art/Production", IN]; first = next(d for d in text.split("--- !u!") if d.startswith("23 ") and "m_Materials" in d); ids = {re.search(r"guid: (\w+)", open(os.path.join(d, x)).read(200))[1]: os.path.join(d, x)[:-5] for w in where for d, _, fs in os.walk(w) for x in fs if x.endswith(".mat.meta")}; m = soft.Material(PROJECT, ids[re.search(r"m_Materials:\n  - \{.*guid: (\w+)", text)[1]], where)
    for i, shot in enumerate(os.environ["SOFT"].split()): tier, angle, view = shot.split(":"); soft.render([(*t, m) for t in scene(int(tier), float(angle))], tuple(map(float, view.split(","))), f"{PIC}_s{i}.png")
    sys.exit()
# ---------------------------------------------------------------- pictures
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.render.threads_mode = "FIXED"; sc.render.threads = 4; sc.view_settings.view_transform = "Standard"; sc.cycles.samples = 48; sc.cycles.use_denoising = True; sc.render.resolution_x, sc.render.resolution_y = 960, 640
c = bpy.context.preferences.addons["cycles"].preferences; c.compute_device_type = "OPTIX"; c.refresh_devices()
for d in c.devices: d.use = d.type == "OPTIX"
sc.cycles.device = "GPU"; sc.cycles.denoiser = "OPTIX"
def files():
    for d, _, fs in os.walk(PROJECT + "/Assets/Art"):
        for x in fs:
            if x.endswith((".mat.meta", ".png.meta", ".jpg.meta")): yield re.search(r"guid: (\w+)", open(os.path.join(d, x)).read(200))[1], os.path.join(d, x)[:-5]
where = dict(files()); mat = open(where[re.search(r"m_Materials:\n  - \{.*guid: (\w+)", text)[1]]).read(); tex = lambda slot: (m := re.search(rf"- {slot}:\n\s+m_Texture: \{{.*guid: (\w+)", mat)) and where.get(m[1])
m = bpy.data.materials.new("prop"); m.use_nodes = True; t = m.node_tree; b = t.nodes["Principled BSDF"]
def image(slot, srgb): x = t.nodes.new("ShaderNodeTexImage"); x.image = bpy.data.images.load(tex(slot)); x.image.colorspace_settings.name = "sRGB" if srgb else "Non-Color"; x.image.alpha_mode = "CHANNEL_PACKED"; return x
t.links.new(image("_BaseMap", 1).outputs[0], b.inputs["Base Color"])
if tex("_MetallicGlossMap"): ms = image("_MetallicGlossMap", 0); inv = t.nodes.new("ShaderNodeInvert"); sep = t.nodes.new("ShaderNodeSeparateColor"); t.links.new(ms.outputs[1], inv.inputs[1]); t.links.new(inv.outputs[0], b.inputs["Roughness"]); t.links.new(ms.outputs[0], sep.inputs[0]); t.links.new(sep.outputs[0], b.inputs["Metallic"])
if tex("_BumpMap"): nn = t.nodes.new("ShaderNodeNormalMap"); t.links.new(image("_BumpMap", 0).outputs[0], nn.inputs[1]); t.links.new(nn.outputs[0], b.inputs["Normal"])
blue = bpy.data.materials.new("part"); blue.use_nodes = True; blue.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (.02, .18, .6, 1)
fm = bpy.data.materials.new("floor"); fm.use_nodes = True; fm.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (.07, .065, .045, 1); g = bpy.data.meshes.new("floor"); g.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)]); g.materials.append(fm); sc.collection.objects.link(bpy.data.objects.new("floor", g))
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.42, .50, .56, 1); sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 3.2; sun.rotation_euler = (.85, 0, .7); sc.collection.objects.link(sun); cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.sensor_fit = "VERTICAL"; cam.data.angle = .6
made = {}
for _, n, R, p, k in placed:
    G = new[n]; me = bpy.data.meshes.new(n); me.from_pydata((G.v[:, [0, 2, 1]]).tolist(), [], G.idx.reshape(-1, 3).tolist()); l = me.uv_layers.new(name="UV0"); l.data.foreach_set("uv", G.uv[0][1].astype(np.float32).ravel()); me.normals_split_custom_set(G.normal[:, [0, 2, 1]].tolist()); me.materials.append(m); o = made[n] = bpy.data.objects.new(n, me); sc.collection.objects.link(o)
top = [q for _, n, R, p, k in placed if k == 0 for q in new[n].v @ R.T + p]; lo, hi = np.min(top, 0), np.max(top, 0); mid = (lo + hi) / 2; wide = np.linalg.norm(hi - lo)
def shot(name, tier, angle, view, plain=False):
    from mathutils import Matrix as M
    for o in made.values(): o.hide_render = True
    for _, n, R, p, k in placed:
        if k != tier: continue
        o = made[n]; o.hide_render = False; part = n.split("_")[-2] != "Body"; w = n.split("_")[-2]; Q = R @ (rx(math.radians(angle)) if w in J["turns"] else np.eye(3)); p = p + (np.array([math.radians(angle) * .1105, 0, 0]) if w in J["slides"] else 0); P = np.array([[1, 0, 0], [0, 0, 1], [0, 1, 0.]]); X = P @ Q @ P; o.matrix_world = M([[*X[0], p[0]], [*X[1], p[2]], [*X[2], p[1]], [0, 0, 0, 1]]); o.data.materials[0] = blue if part and plain else m
    a, e, near = view; d = V((math.cos(math.radians(a)) * math.cos(math.radians(e)), math.sin(math.radians(a)) * math.cos(math.radians(e)), math.sin(math.radians(e)))); at = V((mid[0], mid[2], mid[1])); cam.location = at + d * wide * near; cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler(); sc.render.filepath = f"{PIC}_{name}.png"; t0 = time.time(); bpy.ops.render.render(write_still=True); print(f"  picture {name} {time.time() - t0:.0f} s", flush=True)
for i, a in enumerate(turns): shot(f"a{i}", 0, a, (15, 14, 1.9))
shot("parts", 0, turns[-1], (-50, 20, 1.9), True); shot("back", 0, turns[-1], (200, 20, 1.9)); shot("tier1", 1, turns[-1], (15, 14, 1.9)); shot("tier2", 2, turns[-1], (15, 14, 1.9))
