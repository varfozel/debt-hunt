# DH_CABIN_DOOR | CabinDoor ranger door. Unity 1.657 x 2.264 x 0.1745. Hardware side kept as original
# (ledges, brace, strap hinges and knob on model -Y). Origin bottom centre; WorldDevice moves the whole part.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import kit_common as K

ASSET_ID = 'DH_CABIN_DOOR'
NAME = 'CabinDoor'
SEED = 89
MODE = 'trim'
SPLASH = True
SLOTS = ['Oak', 'Heartwood', 'Brass', 'Iron']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Heartwood': 'Heartwood', 'Brass': 'Brass', 'Iron': 'Iron'}
CAPS = {'LOD0': 2200, 'LOD1': 720, 'LOD2': 110}
SPEC_DIMS_UNITY = [1.657, 2.264, 0.1745]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/CabinDoor.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [1.657, 2.264, 0.1745], 'center': [0, 1.132, 0]}]
DY = 0.05275
ANCHORS = {'HingeHelper': ((-0.8285, 0.0, 0.0), 'source helper: hinge axis Y through left hinge (Unity X -0.8285)'),
           'Pull': ((-0.657, -0.14 + 0.05275, 1.094), 'pull / knob on free stile side as in original'),
           'LatchSpindle': ((-0.657, -0.0875 + 0.05275, 1.094), 'latch rotates around spindle Z')}
NOTES = ['Hardware layout copied from the original (straps toward +X, knob at X -0.657) to retain the hardware side; manifest lists the hinge helper at X -0.8285.',
         'Seven heavy boards with diagonal brace planking, strap hinges with fishtails, hammered thumb latch, brass knob with hand-polish.']
INTEGRATION = ['Swap CabinDoor render mesh only; keep BoxCollider and WorldDevice poses (shut identity, open yaw 107).',
               'Codex: verify hinge helper side vs strap side at .92 parent and both door poses.']


def materials():
    m = K.wood_mats('Oak', 'Heartwood')
    m['Brass'] = DM.brass('SRC_Brass')
    m['Iron'] = DM.iron('SRC_Iron')
    return m


def Y(y):
    return y + DY


def build(lod):
    r = random.Random(5)
    if lod == 2:
        G.box('Boards', (1.657, 0.069, 2.264), (0, Y(0), 1.132), 'Oak', 'z', drop=((0, 0, -1),))
        for z in (0.323, 1.937):
            G.box(f'Ledge_{z}', (1.624, 0.052, 0.137), (0, Y(-0.061), z), 'Heartwood', 'x', drop=((0, 1, 0),))
        G.box('Knob', (0.08, 0.08, 0.08), (-0.657, Y(-0.1), 1.094), 'Brass', 'y', drop=((0, 1, 0),))
        return
    # seven heavy boards with V-joints
    for k in range(7):
        x = -0.711 + 0.237 * k
        if lod == 0:
            G.box(f'Board_{k}', (0.233, 0.069, 2.264 - r.uniform(0, 0.006)), (x, Y(0), 1.132), 'Oak', 'z',
                  bevel=0.006, segs=1, sel=lambda e: abs((e.verts[0].co - e.verts[1].co).normalized().z) > 0.99,
                  drop=((0, 0, -1),))
        else:
            G.box(f'Board_{k}', (0.233, 0.069, 2.264), (x, Y(0), 1.132), 'Oak', 'z', drop=((0, 0, -1),))
    # ledges and the diagonal brace (heavy diagonal planking)
    for i, z in enumerate((0.323, 1.937)):
        G.box(f'Ledge_{i}', (1.624, 0.052, 0.137), (0, Y(-0.061), z), 'Heartwood', 'x', bevel=0.007 if lod == 0 else 0,
              sel='x', drop=((0, 1, 0),))
    p0, p1 = Vector((-0.70, 0.40)), Vector((0.70, 1.86))
    d = p1 - p0
    m = G.T((p0.x + p1.x) / 2, Y(-0.061), (p0.y + p1.y) / 2) @ Matrix.Rotation(-math.atan2(d.y, d.x), 4, 'Y')
    G.box('Brace', (d.length, 0.048, 0.114), (0, 0, 0), 'Heartwood', 'x', mat=m, bevel=0.007 if lod == 0 else 0,
          sel='x', drop=((0, 1, 0),))
    # strap hinges with fishtail ends (+X side as original)
    for i, z in enumerate((0.323, 1.937)):
        prof = [(0.818, z - 0.032), (0.30, z - 0.032), (0.26, z - 0.05), (0.27, z), (0.26, z + 0.05), (0.30, z + 0.032),
                (0.818, z + 0.032)]
        G.prism(f'Strap_{i}', prof, 'y', Y(-0.103), Y(-0.087), 'Iron', 'x', caps=(True, False),
                bevel=0.0)
        if lod == 0:
            for j, x in enumerate((0.352, 0.518, 0.684)):
                G.lathe(f'Stud_{i}{j}', [(0.0, 0.0), (0.012, 0.0), (0.012, 0.004), (0.008, 0.012), (0.0, 0.014)], 8,
                        G.T(x, Y(-0.103), z) @ G.RX90, 'Iron')
            G.cyl(f'Knuckle_{i}', 0.02, 0.11, 10, G.T(0.808, Y(-0.08), z), 'Iron')
    # knob plate, knob, thumb latch
    G.lathe('KnobPlate', [(0.0, 0.0), (0.078, 0.0), (0.078, 0.01), (0.07, 0.022), (0.0, 0.027)], 16 if lod == 0 else 8,
            G.T(-0.657, Y(-0.0335), 1.094) @ G.RX90, 'Iron')
    G.lathe('Knob', [(0.0, 0.0), (0.018, 0.0), (0.016, 0.03), (0.036, 0.045), (0.044, 0.062), (0.04, 0.075),
                     (0.025, 0.079), (0.0, 0.08)], 16 if lod == 0 else 8, G.T(-0.657, Y(-0.06), 1.094) @ G.RX90, 'Brass')
    if lod == 0:
        G.box('LatchBar', (0.20, 0.012, 0.022), (-0.53, Y(-0.075), 1.19), 'Iron', 'x', bevel=0.003)
        G.box('LatchKeeper', (0.03, 0.03, 0.05), (-0.43, Y(-0.05), 1.19), 'Iron', 'x', bevel=0.004)
        G.lathe('LatchThumb', [(0.0, 0.0), (0.02, 0.0), (0.02, 0.006), (0.0, 0.008)], 8,
                G.T(-0.65, Y(-0.072), 1.19) @ G.RX90, 'Iron')
        # clenched nails along ledges and brace
        for i, z in enumerate((0.323, 1.937)):
            for k in range(7):
                x = -0.711 + 0.237 * k
                for dz in (-0.04, 0.04):
                    if 0.25 < x < 0.83:
                        continue
                    G.cyl(f'Nail_{i}{k}{dz}', 0.007, 0.003, 5, G.T(x + r.uniform(-0.02, 0.02), Y(-0.0885), z + dz) @ G.RX90,
                          'Iron', caps=(False, True))
        for k in range(6):
            t = (k + 0.5) / 6
            p = p0 + d * t
            G.cyl(f'BraceNail_{k}', 0.007, 0.003, 5, G.T(p.x, Y(-0.0865), p.y) @ G.RX90, 'Iron', caps=(False, True))
