# blender -b --factory-startup --python tri_audit_multi.py -- mod1 mod2 ...   (all variants x 3 LODs, prints cap check)
import sys, os, importlib, traceback
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, 'assets'))
import bpy
import dh_geo as G
import dh_pipe as PP
mods = sys.argv[sys.argv.index('--') + 1:]
st = PP.load_status()
for m in mods:
    try:
        A = importlib.import_module(m)
        vars_ = list(st['assets'][A.ASSET_ID]['variants'].keys())
        for v in vars_:
            if hasattr(A, 'set_variant'):
                A.set_variant(v)
            res = []
            for lod in (0, 1, 2):
                PP.clear_scene()
                col = G.begin('AUDIT', A.SEED)
                A.build(lod)
                t = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in col.objects)
                if hasattr(A, 'post_bake') and 'BERR' in A.ASSET_ID:
                    pass
                cap = A.CAPS[f'LOD{lod}']
                res.append(f'L{lod}={t}/{cap}' + ('!!' if t > cap else ''))
            print('AUDIT', m, v, ' '.join(res))
    except Exception:
        print('AUDIT', m, 'ERROR', traceback.format_exc().splitlines()[-3:])
