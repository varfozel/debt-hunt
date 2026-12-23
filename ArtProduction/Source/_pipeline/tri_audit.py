# blender -b --factory-startup --python tri_audit.py -- <asset_module> [lod]
import sys, os, importlib
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, 'assets'))
import bpy
import dh_geo as G
argv = sys.argv[sys.argv.index('--') + 1:]
A = importlib.import_module(argv[0])
lod = int(argv[1]) if len(argv) > 1 else 0
col = G.begin('AUDIT', A.SEED)
A.build(lod)
rows = []
for o in col.objects:
    t = sum(len(p.vertices) - 2 for p in o.data.polygons)
    rows.append((t, o.name))
rows.sort(reverse=True)
groups = {}
for t, n in rows:
    k = n.split('_')[0]
    groups[k] = groups.get(k, 0) + t
print('TOTAL', sum(t for t, _ in rows))
for k, v in sorted(groups.items(), key=lambda x: -x[1]):
    print(f'{v:6d} {k}')
