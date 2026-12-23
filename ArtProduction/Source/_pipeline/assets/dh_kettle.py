# DH_KETTLE | Kettle enamel field kettle. Unity 0.3334 x 0.312 x 0.25. Soot crescent on the rounded base, bent wire
# bail (parked flat), patched spout, lid knob. Footprint on the stove kept.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KETTLE'
NAME = 'Kettle'
SEED = 491
TEX_SIZE = 1024
FIT_MAX = 0.12
SLOTS = ['Heartwood', 'Brass', 'Iron', 'Enamel']
FINISH_TO_SLOT = {'Wood': 'Heartwood', 'Brass': 'Brass', 'Iron': 'Iron', 'Soot': 'Iron', 'Enamel': 'Enamel', 'Patch': 'Brass'}
CAPS = {'LOD0': 1500, 'LOD1': 470, 'LOD2': 95}
SPEC_DIMS_UNITY = [0.333362, 0.312, 0.25]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/Kettle.glb'
COLLIDERS = [{'type': 'BoxCollider', 'note': 'existing collider kept'}]
ANCHORS = {'Spout': ((0.15, 0.0, 0.2), 'spout tip'), 'Knob': ((0.0, 0.0, 0.25), 'lid knob'),
           'BailLugs': ((0.0, 0.0, 0.215), 'parked: bail about X through lugs')}
NOTES = ['Wooden bail grip in the Heartwood slot; soot crescent baked into the Iron slot region on the base.']
INTEGRATION = ['Swap Kettle render mesh only; keep collider.']


def materials():
    return {'Enamel': DM.paint('SRC_Enamel', '#2f4a5a', chip_to='#2a2a28', chip_amt=1.4, rough=(0.3, 0.5)),
            'Iron': DM.iron('SRC_Iron'), 'Soot': DM.paint('SRC_Soot', '#141312', chip_to='#3a3a38', chip_amt=0.6, rough=(0.7, 0.9)),
            'Brass': DM.brass('SRC_Brass'), 'Patch': DM.iron('SRC_Patch', '#6a6a64', '#8a8a84', rust_amt=0.8),
            'Wood': DM.wood('SRC_Wood', '#8a6a4c', '#4a3626', '#7b7a74', 30.0, weather_amt=0.1)}


def build(lod):
    s = (24, 12, 7)[lod]
    if lod == 2:
        G.lathe('Body', [(0.0, 0.0), (0.12, 0.0), (0.125, 0.08), (0.07, 0.19), (0.0, 0.2)], 6, Matrix(), 'Enamel')
        G.tube('Spout', [(0.09, 0.0, 0.06), (0.166, 0.0, 0.19)], 0.016, 4, finish='Enamel', caps=False)
        G.box('Bail', (0.19, 0.012, 0.012), (0, 0.01, 0.302), 'Wood', 'x', drop=())
        return
    G.lathe('SootBase', [(0.0, 0.0), (0.09, 0.0), (0.11, 0.01), (0.122, 0.03)], s, Matrix(), 'Soot')
    G.lathe('Body', [(0.122, 0.03), (0.125, 0.07), (0.12, 0.12), (0.1, 0.16), (0.07, 0.185), (0.06, 0.19), (0.0, 0.19)][:6] +
            [(0.0, 0.19)], s, Matrix(), 'Enamel')
    G.lathe('Lid', [(0.0, 0.205), (0.062, 0.19), (0.064, 0.193), (0.04, 0.205), (0.0, 0.207)], (16, 8, 6)[lod], Matrix(), 'Enamel')
    G.lathe('Knob', [(0.0, 0.205), (0.012, 0.205), (0.01, 0.22), (0.018, 0.232), (0.0, 0.24)], (10, 6, 4)[lod], Matrix(), 'Wood')
    # spout: tapered tube from body toward +X, patched collar
    sp = [Vector((0.09, 0.0, 0.06)), Vector((0.14, 0.0, 0.11)), Vector((0.166, 0.0, 0.19))]
    G.tube('Spout', sp if lod < 2 else [sp[0], sp[2]], [0.022, 0.015, 0.011], (10, 6, 4)[lod], finish='Enamel', caps=False)
    if lod == 0:
        G.cyl('SpoutPatch', 0.024, 0.03, 10, Matrix.Translation(Vector((0.115, 0, 0.085))) @
              Vector((0, 0, 1)).rotation_difference((sp[1] - sp[0]).normalized()).to_matrix().to_4x4(), 'Patch')
        for sx in (-1, 1):
            G.box(f'Lug_{sx}', (0.012, 0.02, 0.03), (sx * 0.072, 0, 0.19), 'Iron', 'z', bevel=0.003)
    if lod < 2:
        bail = [(-0.075, 0, 0.19), (-0.095, 0, 0.25), (-0.07, 0.01, 0.302), (0.07, 0.01, 0.302), (0.095, 0, 0.25), (0.075, 0, 0.19)]
        G.tube('Bail', bail, 0.003, (5, 4)[lod], radius=0.02 if lod == 0 else 0.0, fsegs=2, finish='Iron')
        G.cyl('BailGrip', 0.009, 0.07, (8, 5)[lod], G.T(0, 0.01, 0.302) @ G.RY90, 'Wood')
