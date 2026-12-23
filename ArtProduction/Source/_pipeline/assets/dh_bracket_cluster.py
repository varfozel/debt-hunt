# DH_BRACKET_CLUSTER | BracketCluster birch polypores (NEW). Target 0.44 x 0.27 x 0.25 (Unity). Pivot: centre of the
# back contact patch (model y = 0 plane is the bark contact, shelves project toward -Y = Unity -Z outward).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_BRACKET_CLUSTER'
NAME = 'BracketCluster'
SEED = 463
TEX_SIZE = 1024
PIVOT = 'free'
PIVOT_NOTE = 'Centre of the back contact patch (bark plane at local Z 0, centred in X and Y); shelves face -Z.'
FIT = False
DIM_WITHIN = True
SLOTS = ['Fungus', 'Bark']
FINISH_TO_SLOT = {'Fungus': 'Fungus', 'Lip': 'Fungus', 'Bark': 'Bark'}
CAPS = {'LOD0': 430, 'LOD1': 152, 'LOD2': 42}
SPEC_DIMS_UNITY = [0.44, 0.27, 0.25]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.44, 0.25, 0.27)
COLLIDERS = []
ANCHORS = {'BarkContact': ((0, 0, 0), 'back contact patch centre (seat flush with bark)')}
NOTES = ['Flat rear contact (no floating rear edge): every shelf root lies on the bark plane; small bark patch included.']
INTEGRATION = ['New placement by the integrator on Snag or Stump bark; not collectible.']
VARIANT_NOTES = {'V01': ['Three stacked shelves.'], 'V02': ['Two older shelves with chipped pale lips and a dead lower one.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Fungus': DM.fungus('SRC_Fungus', '#8a6a44', '#b89a6a', rough=(0.6, 0.85)),
            'Lip': DM.fungus('SRC_Lip', '#d8ccb0', '#e8dcc0', rough=(0.5, 0.8)),
            'Bark': DM.wood('SRC_Bark', '#d8d4c8', '#3a3430', '#b8b4a8', 30.0, rough=(0.6, 0.85), weather_amt=0.2)}


def shelf(name, z, w, d, th, lod, chip=False):
    seg = {0: 10, 1: 6, 2: 4}[lod]
    # half-disc shelf: profile in (x, y) extruded in z; y from 0 (bark) to -d
    pts = []
    for k in range(seg + 1):
        a = math.pi * k / seg
        rr = 1.0 - (0.15 if (chip and 0.3 < k / seg < 0.5) else 0.0)
        pts.append((w / 2 * math.cos(a) * rr, -d * math.sin(a) * rr))
    o = G.prism(name, [(x, y) for x, y in pts], 'z', z - th / 2, z + th / 2, 'Fungus', 'x')
    for v in o.data.vertices:
        # thinner toward the lip, top sloping down to the lip
        t = -v.co.y / d
        if v.co.z > z:
            v.co.z -= th * 0.5 * t
    if lod == 0:
        lip = [(x * 1.01, y * 1.01) for x, y in pts[1:-1]]
        G.prism(name + 'Lip', lip + [(x * 0.92, y * 0.92) for x, y in lip[::-1]], 'z', z - th / 2, z - th / 2 + 0.008, 'Lip', 'x')


def build(lod):
    G.box('BarkPatch', (0.44, 0.004, 0.27), (0, -0.002, 0), 'Bark', 'x', drop=((0, 1, 0),))
    spec = [(0.07, 0.34, 0.2, 0.05), (-0.03, 0.26, 0.15, 0.04), (-0.1, 0.18, 0.11, 0.035)]
    if VAR == 'V02':
        spec = [(0.06, 0.38, 0.24, 0.06), (-0.07, 0.3, 0.18, 0.05)]
    n = {0: len(spec), 1: len(spec), 2: 1}[lod]
    for k, (z, w, d, th) in enumerate(spec[:n]):
        shelf(f'Shelf_{k}', z, w, d, th, lod, chip=VAR == 'V02')
