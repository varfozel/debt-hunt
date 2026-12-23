# blender -b <blend> --python inspect_render.py -- out.png dirx diry dirz [object_prefix] [res]
import sys, os, math
import bpy
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import dh_pipe as PP
a = sys.argv[sys.argv.index('--') + 1:]
out = a[0]
d = Vector((float(a[1]), float(a[2]), float(a[3]))).normalized()
pref = a[4] if len(a) > 4 else None
res = int(a[5]) if len(a) > 5 else 900
PP.setup_cycles(32)
objs = [o for o in bpy.data.objects if o.type == 'MESH' and (pref is None or o.name.startswith(pref))]
for o in bpy.data.objects:
    if o.type == 'MESH':
        o.hide_render = o not in objs
import numpy as np
pts = np.concatenate([np.array([o.matrix_world @ v.co for v in o.data.vertices]) for o in objs])
lo, hi = pts.min(0), pts.max(0)
c = Vector(((lo + hi) / 2).tolist())
size = max(hi - lo)
PP.preview_stage('neutral')
bpy.data.objects['PV_Ground'].location.z = lo[2]
cam = PP.camera()
cam.data.type = 'PERSP'
cam.data.lens = 60
PP.aim(cam, c + d * (size * 1.9 + 0.3), c)
PP.render(out, res=res, samples=48)
