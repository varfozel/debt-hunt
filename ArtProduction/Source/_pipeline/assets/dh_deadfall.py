# DH_DEADFALL | Deadfall wind-snapped branch (trigger collider). Unity 1.416 x 0.1428 x 0.5943. Forked fractured bough
# lying flat with torn pale core and lichen. V01 fresh snap, V02 older mossy, V03 broken into two pieces.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import nature_common as N

ASSET_ID = 'DH_DEADFALL'
NAME = 'Deadfall'
SEED = 443
TEX_SIZE = 1024
FIT_MAX = 0.15
SLOTS = ['Bark']
FINISH_TO_SLOT = {'Bark': 'Bark', 'BarkMoss': 'Bark', 'Heartwood': 'Bark', 'Lichen': 'Bark'}
CAPS = {'LOD0': 610, 'LOD1': 200, 'LOD2': 44}
SPEC_DIMS_UNITY = [1.41637, 0.142767, 0.594337]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/Deadfall.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [1.41637, 0.14277, 0.59434], 'center': [0, 0.07138, 0], 'trigger': True}]
ANCHORS = {}
NOTES = ['Single Bark slot (existing binding); torn core, lichen and moss are regions of the baked atlas.', 'Low ground contact kept.']
INTEGRATION = ['Swap Deadfall render mesh only; keep the trigger BoxCollider.']
VARIANT_NOTES = {'V01': ['Fresh snap, pale torn core.'], 'V02': ['Older, mossy upper faces, greyed core.'],
                 'V03': ['Snapped into two pieces with a gap.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    m = N.bark_mats()
    m['Lichen'] = DM.leafmat('SRC_Lichen', '#8a9a7a', '#a8b090', rough=(0.7, 0.9))
    if VAR == 'V02':
        m['Heartwood'] = DM.wood('SRC_Heartwood', '#8a8070', '#5a5040', '#8a8880', 18.0, weather_amt=0.6)
    return m


def _zc(t):
    return 0.05 - 0.01 * t + 0.035 * math.sin(t * math.pi)      # shallow arch, both ends on the ground


def build(lod):
    r = random.Random(47 + int(VAR[1:]))
    seg = {0: 7, 1: 5, 2: 3}[lod]
    npt = {0: 6, 1: 3, 2: 2}[lod]
    # main bough along X with a gentle bow, lying flat
    main = [(-0.7 + 1.4 * t, 0.06 * math.sin(t * math.pi) - 0.05, _zc(t)) for t in [i / (npt - 1) for i in range(npt)]]
    fin = 'BarkMoss' if VAR == 'V02' else 'Bark'
    if VAR == 'V03' and lod < 2:
        a = [p for p in main if p[0] < 0.05] + [(0.05, main[-1][1] * 0, 0.045)]
        b = [(0.12, 0.02, 0.043)] + [p for p in main if p[0] > 0.12]
        N.branch('Main_A', a, 0.052, 0.045, seg, fin, torn=1 if lod == 0 else None)
        N.branch('Main_B', b, 0.044, 0.03, seg, fin, torn=None)
        if lod == 0:
            N.branch('Main_B2', [(0.12, 0.02, 0.043), (0.1, 0.02, 0.043)], 0.044, 0.044, seg, fin, torn=2)
    else:
        N.branch('Main', main, 0.055, 0.025, seg, fin, torn=1 if lod == 0 else None)
    # forked side branches fanning toward +Y / -Y (flat)
    nb = {0: 4, 1: 3, 2: 1}[lod]
    for k in range(nb):
        t = 0.25 + 0.6 * k / max(1, nb - 1)
        x0 = -0.7 + 1.4 * t
        s = 1 if k % 2 == 0 else -1
        dx = min(r.uniform(0.22, 0.34), 0.69 - x0)      # forks stay inside the bough length
        dy = r.uniform(0.255, 0.285)                    # and fill the original 0.594 m spread
        p0 = (x0, s * 0.02, _zc(t))
        p1 = (x0 + dx * 0.5, s * dy * 0.5, 0.05)
        p2 = (x0 + dx, s * dy, 0.02)
        N.branch(f'Fork_{k}', [p0, p1, p2] if lod < 2 else [p0, p2], 0.028, 0.008, max(3, seg - 2), fin,
                 torn=10 + k if (lod == 0 and k == 1) else None)
    if lod == 0:
        for k in range(5):
            x = r.uniform(-0.6, 0.5)
            t = (x + 0.7) / 1.4
            if VAR == 'V03' and 0.0 < x < 0.16:
                continue        # gap between the two pieces
            G.cyl(f'Lichen_{k}', r.uniform(0.012, 0.02), 0.004, 6, G.T(x, -0.05 + 0.06 * math.sin(t * math.pi),
                                                                         _zc(t) + 0.053 - 0.03 * t), 'Lichen', caps=(False, True))
