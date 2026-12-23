# DH_PANTRY_SET | PantrySet ration row. Unity 0.566 x 0.253 x 0.128. Preserve jars, tins and folded wax paper on one
# continuous support plane (single batch) for a shallow shelf. V02: half-used row, a tipped tin, torn paper.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_PANTRY_SET'
NAME = 'PantrySet'
SEED = 499
TEX_SIZE = 1024
FIT_MAX = 0.1
SLOTS = ['Canvas', 'Enamel', 'Linen', 'Brass']
FINISH_TO_SLOT = {'Paper': 'Canvas', 'Label': 'Canvas', 'Enamel': 'Enamel', 'Tin': 'Enamel', 'Cloth': 'Linen', 'Glass': 'Linen',
                  'Jam': 'Linen', 'Brass': 'Brass', 'Lid': 'Brass'}
CAPS = {'LOD0': 1400, 'LOD1': 430, 'LOD2': 80}
SPEC_DIMS_UNITY = [0.566, 0.253, 0.128]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/PantrySet.glb'
COLLIDERS = [{'type': 'BoxCollider', 'note': 'existing collider kept'}]
ANCHORS = {}
NOTES = ['Every item sits on the common plane Y 0; glass jars are opaque-looking preserves (no transparent slot).']
INTEGRATION = ['Swap PantrySet render mesh only; keep collider.']
VARIANT_NOTES = {'V02': ['B: one jar removed, a tin tipped on its side, torn wax paper.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Paper': DM.paper('SRC_Paper', '#d8c8a0', stripes=0.0), 'Label': DM.paper('SRC_Label', '#b8a070', stripes=0.0),
            'Enamel': DM.paint('SRC_Enamel', '#e0dccc', chip_to='#2a2a28', chip_amt=1.2, rough=(0.3, 0.5)),
            'Tin': DM.iron('SRC_Tin', '#8a8e8c', '#a8acaa', rust_amt=0.8), 'Cloth': DM.cloth('SRC_Cloth', '#b8a888', weave=500.0),
            'Glass': DM.glass('SRC_Glass', '#4a3020'), 'Jam': DM.fungus('SRC_Jam', '#5a1a14', '#7a2a1a', rough=(0.2, 0.4)),
            'Brass': DM.brass('SRC_Brass'), 'Lid': DM.brass('SRC_Lid')}


def jar(name, x, y, h, rr, lod):
    s = (14, 8, 6)[lod]
    G.lathe(name, [(0.0, 0.0), (rr * 0.9, 0.0), (rr, 0.01), (rr, h * 0.8), (rr * 0.8, h * 0.9), (rr * 0.8, h)], s, G.T(x, y, 0), 'Jam')
    G.lathe(name + 'Lid', [(rr * 0.82, h), (rr * 0.85, h + 0.012), (0.0, h + 0.014)], s, G.T(x, y, 0), 'Lid')
    if lod == 0:
        G.lathe(name + 'Cloth', [(rr * 0.9, h - 0.01), (rr * 1.05, h + 0.005), (rr * 0.6, h + 0.022), (0.0, h + 0.024)], 10,
                G.T(x, y, 0), 'Cloth')
        G.lathe(name + 'Label', [(rr * 1.002, h * 0.25), (rr * 1.002, h * 0.6)], 12, G.T(x, y, 0), 'Label')


def tin(name, x, y, h, rr, lod, tipped=False):
    s = (14, 8, 6)[lod]
    m = G.T(x, y, 0) if not tipped else G.T(x, y, rr) @ Matrix.Rotation(math.pi / 2, 4, 'X') @ G.T(0, 0, -h / 2)
    G.lathe(name, [(0.0, 0.0), (rr, 0.0), (rr * 1.01, 0.006), (rr, h - 0.006), (rr * 1.01, h - 0.003), (0.0, h)], s, m, 'Tin')
    if lod == 0:
        G.lathe(name + 'Label', [(rr * 1.003, h * 0.15), (rr * 1.003, h * 0.85)], 14, m, 'Label')


def build(lod):
    r = random.Random(5)
    G.box('PaperLiner', (0.566, 0.128, 0.002), (0, 0, 0.001), 'Paper', 'x', drop=((0, 0, -1),))
    if lod == 2:
        G.box('Row', (0.5, 0.1, 0.2), (0, 0, 0.1), 'Tin', 'x', drop=((0, 0, -1), (0, 1, 0)))
        return
    jar('JarA', -0.22, 0.0, 0.225, 0.05, lod)
    if not (VAR == 'V02' and lod < 2):
        jar('JarB', -0.11, 0.005, 0.17, 0.045, lod)
    tin('TinA', 0.0, 0.0, 0.14, 0.04, lod)
    tin('TinB', 0.09, -0.01, 0.11, 0.035, lod, tipped=VAR == 'V02')
    if lod == 0:
        tin('TinC', 0.09, 0.0, 0.12, 0.035, lod) if VAR == 'V01' else None
        G.lathe('Mug', [(0.0, 0.0), (0.04, 0.0), (0.042, 0.09), (0.038, 0.09), (0.036, 0.01), (0.0, 0.01)], 14,
                G.T(0.2, 0.01, 0), 'Enamel')
        G.tube('MugHandle', [(0.24, 0.01, 0.07), (0.265, 0.01, 0.065), (0.265, 0.01, 0.03), (0.24, 0.01, 0.025)], 0.005, 6,
               radius=0.01, fsegs=2, finish='Enamel')
        # folded wax paper packet
        G.box('Packet', (0.08, 0.06, 0.05), (0.2, 0.0, 0.18) if False else (-0.02, 0.025, 0.25) if False else (0.15, 0.03, 0.025),
              'Paper', 'x', bevel=0.006, segs=1, rot=Matrix.Rotation(0.2, 4, 'Z'))
        if VAR == 'V02':
            G.box('TornPaper', (0.06, 0.04, 0.002), (-0.05, 0.03, 0.003), 'Paper', 'x', rot=Matrix.Rotation(0.6, 4, 'Z'))
