# DH_KIT_CONCRETE | KitConcrete precast saw hall panel. Unity 3.0 x 2.992 x 0.27. Three stacked panels,
# formwork strips, flush tie plugs, hairline cracks and broken corners. No projecting rebar.
import random
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_CONCRETE'
NAME = 'KitConcrete'
SEED = 59
MODE = 'trim'
SLOTS = ['Granite', 'Iron']
FINISH_TO_SLOT = {'Granite': 'Granite', 'Iron': 'Iron'}
CAPS = {'LOD0': 520, 'LOD1': 170, 'LOD2': 24}
SPEC_DIMS_UNITY = [3.0, 2.992, 0.27]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitConcrete.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [3.0, 2.992, 0.27], 'center': [0, 1.496, 0]}]
ANCHORS = {f'TieHole_{i}': (((-1.25 if i % 2 == 0 else 1.25), -0.135, 0.5 + (i // 2)), 'flush tie plug') for i in range(6)}
NOTES = ['Granite sheet is a 2D tiling stone/concrete set (3 m period, metre box projection) so stacked panels and neighbours stay in phase.']
INTEGRATION = ['Swap KitConcrete render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V02': ['B: heavier damage - larger spalled corner, a slumped formwork strip, one tie plug missing (dark socket).']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Granite': DM.stone('SRC_Granite'), 'Iron': DM.iron('SRC_Iron')}


def build(lod):
    r = random.Random(3 if VAR == 'V01' else 4)
    if lod == 2:
        G.box('Panel', (3.0, 0.27, 2.992), (0, 0, 1.496), 'Granite', 'x', drop=((0, 0, -1),))
        return
    H = 0.992 + 0.008 / 3
    for p in range(3):
        z0 = p * 1.0
        zc = z0 + 0.496
        G.box(f'Core_{p}', (3.0, 0.245, 0.992), (0, 0.0125, zc), 'Granite', 'x',
              bevel=0.012 if lod == 0 else 0, sel='x', drop=((0, 0, -1),) if p == 0 else ())
        if lod == 0:
            # formwork strips (4 per panel) proud of the core by 2-5 mm, last one broken at a corner
            for s in range(4):
                sz0 = z0 + 0.02 + s * 0.238
                d = r.uniform(0.010, 0.025) if not (VAR == 'V02' and p == 1 and s == 2) else 0.004
                x0, x1 = -1.49, 1.49
                if (p == 0 and s == 0) or (VAR == 'V02' and p == 2 and s == 3):
                    big = VAR == 'V02'
                    cut = 0.28 if big else 0.14
                    prof = [(x0 + cut, sz0), (x1, sz0), (x1, sz0 + 0.232), (x0, sz0 + 0.232), (x0, sz0 + cut * 0.55),
                            (x0 + cut * 0.4, sz0 + cut * 0.25)]
                    G.prism(f'Strip_{p}{s}', prof, 'y', -0.11, -0.11 - d, 'Granite', 'x')
                else:
                    G.box(f'Strip_{p}{s}', (x1 - x0, d, 0.232), (0, -0.11 - d / 2, sz0 + 0.116), 'Granite', 'x',
                          drop=((0, 1, 0),))
    for i in range(6):
        x = -1.25 if i % 2 == 0 else 1.25
        z = 0.5 + (i // 2) * 1.0
        if VAR == 'V02' and i == 3:
            G.cyl(f'TieSocket_{i}', 0.034, 0.004, 10 if lod == 0 else 6, G.T(x, -0.135 + 0.002, z) @ G.RX90, 'Iron',
                  caps=(False, True))
            continue
        G.cyl(f'TiePlug_{i}', 0.032, 0.006, 8 if lod == 0 else 6, G.T(x, -0.1325, z) @ G.RX90, 'Iron',
              caps=(False, True))
        if False:
            G.cyl(f'TiePlugB_{i}', 0.032, 0.006, 10, G.T(x, 0.132, z) @ G.RX90.inverted(), 'Iron',
                  caps=(False, True))
