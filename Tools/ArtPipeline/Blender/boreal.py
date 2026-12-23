# Background Blender only. Each FBX has a stable mesh name per distance tier.
from math import sin, cos, tau
from pathlib import Path
from random import Random
import bpy
import numpy as np
from mathutils import Vector as V

out = Path(__file__).resolve().parents[3] / 'Assets/Art/VisualPrototype/Canopy'
out.mkdir(parents=True, exist_ok=True)
assert bpy.app.background
bpy.ops.wm.read_factory_settings(use_empty=True)


def spray():
    # Branch atlas, stem at the bottom. Paint secondary shoots and individual needles.
    rng = Random(851)
    n = 1024
    rgba = np.zeros((n, n, 4), dtype=np.float32)
    rgba[:, :, :3] = (.26, .39, .27)

    def stroke(a, b, r, tone):
        dx, dy = b[0]-a[0], b[1]-a[1]
        count = int(max(abs(dx), abs(dy))) + 2
        t = np.linspace(0, 1, count)
        x = (a[0]+dx*t).astype(int)
        y = (a[1]+dy*t).astype(int)
        for offset in range(-r, r+1):
            i = x + (offset if abs(dx) < abs(dy) else 0)
            j = y + (offset if abs(dx) >= abs(dy) else 0)
            mask = (i >= 3) & (i < n-3) & (j >= 3) & (j < n-3)
            rgba[j[mask], i[mask]] = (tone*.8, tone, tone*.61, 1)

    stroke((512, 0), (512, 976), 6, .23)
    for sign in (-1, 1):
        for k in range(12):
            y = 15+77*k+rng.uniform(-12, 12)
            length = (410-23*k)*rng.uniform(.65, 1.04)
            prev = (512, y)
            for j in range(1, 16):
                t = j/15
                p = (512+sign*length*t, y+length*(.32*t+.29*t*t))
                base = .35+.24*t+.06*k/12
                stroke(prev, p, 5, base*.75)
                for side in (-1, 1):
                    end = (p[0]+sign*rng.uniform(12, 50), p[1]+side*rng.uniform(12, 41)+18)
                    for l in range(5):
                        a = (p[0]+(end[0]-p[0])*l/5, p[1]+(end[1]-p[1])*l/7)
                        stroke(a, (end[0]+rng.uniform(-17, 17), end[1]+rng.uniform(-13, 14)),
                               1, base*rng.uniform(.78, 1.25))
                prev = p
    img = bpy.data.images.new('Spray', width=n, height=n, alpha=True)
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = str(out/'Spray.png')
    img.file_format = 'PNG'
    img.save()


spray()
bark, green = [bpy.data.materials.new(name) for name in ('Bark', 'Spray')]


def tree(pine, seed):
    name = ('Pine' if pine else 'Fir')+str(seed)
    rand = Random(seed+142+30*pine).uniform
    height = rand(14, 22) if pine else rand(11, 17)
    start = rand(.38, .59) if pine else rand(.06, .18)
    radius = rand(.21, .37)
    lean = rand(-.85, .85)
    breadth = rand(2.2, 3.6)

    def trunk(t):
        return V((lean*t*t, .14*sin(t*8+seed)*t, height*t))

    branches = []
    for i in range(86):
        f = i/86
        t = start+(1-start)*f
        angle = i*2.4+rand(-.32, .32)
        length = breadth*(1-f)**(.48 if pine else .78)*rand(.65, 1.18)+.17
        branches.append((trunk(t), V((cos(angle), sin(angle), 0)), length, rand(-.51, .055)+.22*f))

    for level in range(3):
        verts, faces, uv, slots = [], [], [], []

        def face(points, coords, slot):
            faces.append(tuple(range(len(verts), len(verts)+len(points))))
            verts.extend(points)
            uv.extend(coords)
            slots.append(slot)

        def tube(a, b, r, end, sides, v=0):
            axis = (b-a).normalized()
            normal = axis.cross(V((0, 1, 0))).normalized()
            tangent = axis.cross(normal)
            for i in range(sides):
                d, e = [normal*cos(j*tau/sides)+tangent*sin(j*tau/sides) for j in (i, i+1)]
                w = v+(b-a).length/2
                face([a+d*r, a+e*r, b+e*end, b+d*end],
                     [(i/sides,v), ((i+1)/sides,v), ((i+1)/sides,w), (i/sides,w)], 0)

        up = V((0, 0, 1))
        steps = [14, 9, 6][level]
        for i in range(steps):
            t = i/steps
            tube(trunk(t)-up*(.32 if not i else .04), trunk(t+1/steps),
                 radius*(1.09-t)*(1.55 if not i else 1), radius*(1.095-t-1/steps),
                 [11, 7, 5][level], height*t/2)
        if level == 0:
            for i in range(7):
                tube(up*.36, V((cos(i*.89),sin(i*.89),-.27)), radius*.47, .04, 5)
        for index, (a, d, length, slope) in enumerate(branches):
            if (level == 1 and index % 4 == 1) or (level == 2 and index % 3 == 1):
                continue
            side = up.cross(d)
            if level == 0:
                tube(a, a+(d+up*slope)*length*.83, .035*length, .012, 4)
            # Drooping lateral sprays give each bough an uneven silhouette.
            count = [4, 1, 0][level]
            for j in range(count):
                t = .18+.63*j/count
                for sign in (1,-1):
                    base = a + (d+up*slope)*length*t
                    size = length*(.42-.13*t)
                    tip = base + (d*.65+side*sign*.64+up*rand(-.59,.09))*size
                    across = (d*.62-side*sign*.7+up*.28)*size*(.38 if not level else .58)
                    face([base-across, base+across, tip+across, tip-across],
                         [(0,0),(1,0),(1,1),(0,1)], 1)
            for k in range([1, 2, 2][level]):
                tilt = [.22, -.78, .95, -.28][k]
                across = (side*cos(tilt)+up*sin(tilt))*(length*[.24, .37, .51][level]+.11)
                base = a
                tip = a + (d*(1-.15*k)+up*(slope+.22*k))*length
                tip_width = across*(.82 if not level else .37)
                face([base-across, base+across, tip+tip_width, tip-tip_width],
                     [(0,0),(1,0),(1,1),(0,1)], 1)
        mesh = bpy.data.meshes.new(name+str(level))
        mesh.from_pydata(verts, [], faces)
        mesh.materials.append(bark)
        mesh.materials.append(green)
        mesh.polygons.foreach_set("material_index", slots)
        mesh.uv_layers.new().data.foreach_set("uv", np.array(uv, dtype='f').ravel())
        assert not mesh.validate()
        obj = bpy.data.objects.new(name+'Tier'+str(level), mesh)
        bpy.context.collection.objects.link(obj)
        obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')), use_selection=True,
                             use_mesh_modifiers=False, bake_anim=False, add_leaf_bones=False,
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True)
    bpy.ops.object.select_all(action='DESELECT')


for species in (False, True):
    for variant in range(5):
        tree(species, variant)
