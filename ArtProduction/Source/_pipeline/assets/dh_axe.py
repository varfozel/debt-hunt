# DH_AXE | Axe chopping axe (NEW, decorative). Target 0.22 x 0.72 x 0.062 (Unity): standing upright on its head?
# Modelled as resting state: haft vertical (Unity Y), head at the top, blade toward +X, flat faces toward Z.
# Wedged head with eye and kerf wedge, pale split haft with thumb polish and swell knob.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_AXE'
NAME = 'Axe'
SEED = 383
TEX_SIZE = 1024
FIT_MAX = 0.1
SLOTS = ['Iron', 'Heartwood']
FINISH_TO_SLOT = {'Iron': 'Iron', 'Edge': 'Iron', 'Heartwood': 'Heartwood', 'Haft': 'Heartwood', 'Wedge': 'Heartwood'}
CAPS = {'LOD0': 1200, 'LOD1': 345, 'LOD2': 68}
SPEC_DIMS_UNITY = [0.22, 0.72, 0.062]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.22, 0.062, 0.72)
COLLIDERS = []
ANCHORS = {'HandleMid': ((0.0, 0.0, 0.33), 'handle midpoint')}
NOTES = ['Upright resting pose inside the target box (haft along Unity Y); placement on stump / shed is the integrator\'s.']
INTEGRATION = ['New placement by the integrator (Shed or Stump), separate from the trade bundle.']
VARIANT_NOTES = {'V01': ['Pale ash haft, bright bevelled edge.'], 'V02': ['Old haft taped with cord near the head, rusted chipped bit.']}
VAR = 'V01'
HX = 4 / 3      # head profile length factor: poll to edge = 0.22 m target


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Iron': DM.iron('SRC_Iron', '#3a3e3e', '#4a4e4e', rust_amt=0.8 if VAR == 'V01' else 1.7),
            'Edge': DM.iron('SRC_Edge', '#9aa0a2', '#b8bec0', rust_amt=0.2 if VAR == 'V01' else 1.0),
            'Haft': DM.wood('SRC_Haft', '#c8a878' if VAR == 'V01' else '#9a7a58', '#8a6a44', '#9a9284', 30.0,
                            rough=(0.35, 0.6), weather_amt=0.05 if VAR == 'V01' else 0.4),
            'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0),
            'Wedge': DM.wood('SRC_Wedge', '#6a4a30', '#3a2818', '#5a5650', 20.0)}


def build(lod):
    seg = (10, 6, 4)[lod]
    # haft: oval section, slight S curve, swell knob at the bottom
    n = 8 if lod == 0 else 3
    pts = []
    for k in range(n + 1):
        t = k / n
        z = 0.01 + t * 0.66
        x = 0.012 * math.sin(t * math.pi * 1.2) - 0.01 * t
        pts.append((x, 0.0, z))
    o = G.tube('Haft', pts, 0.016, seg, finish='Haft', caps=True)
    for v in o.data.vertices:
        v.co.y *= 0.72          # oval
        if v.co.z < 0.06:
            v.co.x *= 1.0 + (0.06 - v.co.z) * 4
            v.co.y *= 1.0 + (0.06 - v.co.z) * 4
    # head: profile in XZ extruded along Y (thickness tapers toward the bit via vertex scaling)
    if lod < 2:
        prof = [(-0.045, 0.62), (-0.03, 0.6), (0.02, 0.605), (0.09, 0.575), (0.115, 0.56), (0.12, 0.62), (0.118, 0.705),
                (0.1, 0.69), (0.02, 0.672), (-0.03, 0.682), (-0.045, 0.668)]
    else:
        prof = [(-0.045, 0.6), (0.12, 0.56), (0.12, 0.71), (-0.045, 0.67)]
    prof = [(a * HX, b) for a, b in prof]
    o = G.prism('Head', prof, 'y', -0.031, 0.031, 'Iron', 'x')
    for v in o.data.vertices:
        if v.co.x > 0.0:
            v.co.y *= max(0.08, 1 - v.co.x / (0.125 * HX))
    if lod == 0:
        G.prism('Bevel', [(a * HX, b) for a, b in ((0.098, 0.57), (0.115, 0.56), (0.12, 0.62), (0.118, 0.705), (0.1, 0.69),
                                                   (0.104, 0.63))], 'y',
                -0.0045, 0.0045, 'Edge', 'x')
        G.box('Wedge', (0.006, 0.026, 0.012), (-0.005, 0.0, 0.686), 'Wedge', 'y')
        if VAR == 'V02':
            for k in range(8):
                G.cyl(f'Cord_{k}', 0.0185, 0.006, 8, G.T(-0.008, 0, 0.5 + k * 0.007), 'Wedge', caps=(False, False))
