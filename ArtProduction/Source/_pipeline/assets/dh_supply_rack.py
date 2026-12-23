# DH_SUPPLY_RACK | SupplyRack stores racking. Unity 1.158 x 1.78 x 0.391. Bent-angle uprights, cross brace,
# perforated adjustable shelves (timber deck boards on the bottom two levels). Shelf tops are prop planes.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_SUPPLY_RACK'
NAME = 'SupplyRack'
SEED = 269
TEX_SIZE = 2048
SLOTS = ['Heartwood', 'Oak']
FINISH_TO_SLOT = {'Steel': 'Heartwood', 'Iron': 'Heartwood', 'Oak': 'Oak', 'Heartwood': 'Heartwood'}
CAPS = {'LOD0': 2100, 'LOD1': 610, 'LOD2': 132}
SPEC_DIMS_UNITY = [1.158, 1.78, 0.391]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/SupplyRack.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [1.158, 1.78, 0.391], 'center': [0, 0.89, 0]}]
LEVELS = (0.13, 0.539, 0.948, 1.357, 1.766)
ANCHORS = {f'Shelf_{k}': ((0, 0, z), 'shelf prop plane') for k, z in enumerate(LEVELS)}
NOTES = ['Steel uprights and pressed shelves share the Heartwood slot region (baked atlas); timber decks in Oak. Shelf top heights kept from the original.']
INTEGRATION = ['Swap SupplyRack render mesh only; keep BoxCollider. Depth .391 preserved.']
VARIANT_NOTES = {'V02': ['B: one bent upright, a shelf hung one notch lower on one side, missing cross brace.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Steel': DM.paint('SRC_Steel', '#4f5c5a', chip_to='#8a9294', chip_amt=1.3),
            'Iron': DM.iron('SRC_Iron'),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.2),
            'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0)}


def build(lod):
    r = random.Random(4)
    hw, hd = 0.579, 0.1955
    for sx in (-1, 1):
        for sy in (-1, 1):
            if lod == 0:
                t = 0.003
                w = 0.045
                prof = [(0, 0), (w, 0), (w, t), (t, t), (t, w), (0, w)]
                pts = [(sx * (hw - a), sy * (hd - b)) for a, b in prof]
                if sx * sy < 0:
                    pts = pts[::-1]
                o = G.prism(f'Upright_{sx}{sy}', pts, 'z', 0.0, 1.78, 'Steel', 'z')
                if VAR == 'V02' and sx > 0 and sy < 0:
                    for v in o.data.vertices:
                        v.co.y += 0.012 * math.sin(min(1, v.co.z / 0.6) * math.pi) * (v.co.z < 0.6)
                # slot perforations as dark insets down the front face
                for k in range(18):
                    z = 0.08 + k * 0.095
                    G.box(f'Slot_{sx}{sy}{k}', (0.008, 0.001, 0.03), (sx * (hw - 0.024), sy * (hd + 0.0005), z), 'Iron', 'z',
                          drop=((0, -sy, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)))
            else:
                G.box(f'Upright_{sx}{sy}', (0.045, 0.045, 1.78), (sx * (hw - 0.0225), sy * (hd - 0.0225), 0.89), 'Steel', 'z',
                      drop=((0, 0, -1),))
        # side cross brace (X) between front and back uprights
        if lod < 2 and not (VAR == 'V02' and sx > 0):
            for d in (-1, 1):
                L = math.hypot(0.34, 0.8)
                ang = math.atan2(0.8, 0.34) * d
                for j, zc in enumerate((0.45, 1.25)):
                    G.box(f'Brace_{sx}{d}{j}', (0.004, L, 0.025), (0, 0, 0), 'Steel', 'y',
                          mat=G.T(sx * (hw - 0.004), 0, zc) @ Matrix.Rotation(ang, 4, 'X'))
    # shelves
    for k, z in enumerate(LEVELS):
        tilt = math.radians(1.2) if (VAR == 'V02' and k == 2) else 0.0
        m = G.T(0, 0, z - 0.02) @ Matrix.Rotation(tilt, 4, 'Y')
        if lod == 2:
            G.box(f'Shelf_{k}', (1.1, 0.35, 0.03), (0, 0, 0), 'Steel', 'x', mat=m)
            continue
        if k < 2:
            for j in range(3):
                y = -0.12 + j * 0.12
                G.box(f'Deck_{k}{j}', (1.08, 0.11, 0.025), (0, 0, 0), 'Oak', 'x', mat=m @ G.T(0, y, 0.005),
                      bevel=0.003 if lod == 0 else 0, sel='x')
            G.box(f'ShelfBeam_{k}F', (1.1, 0.012, 0.05), (0, 0, 0), 'Steel', 'x', mat=m @ G.T(0, -0.18, -0.02))
            G.box(f'ShelfBeam_{k}B', (1.1, 0.012, 0.05), (0, 0, 0), 'Steel', 'x', mat=m @ G.T(0, 0.18, -0.02))
        else:
            # pressed steel tray with folded lips
            prof = [(-0.175, 0.02), (-0.175, -0.025), (0.175, -0.025), (0.175, 0.02), (0.170, 0.02), (0.170, -0.02),
                    (-0.170, -0.02), (-0.170, 0.02)] if lod == 0 else [(-0.175, 0.02), (-0.175, -0.025), (0.175, -0.025),
                                                                    (0.175, 0.02)]
            G.prism(f'Shelf_{k}', prof, 'x', -0.55, 0.55, 'Steel', 'x', mat=m)
            if lod == 0:
                for j in range(8):
                    for i in range(3):
                        G.box(f'Perf_{k}{j}{i}', (0.05, 0.012, 0.001), (0, 0, 0), 'Iron', 'x',
                              mat=m @ G.T(-0.46 + j * 0.13, -0.08 + i * 0.08, 0.0201),
                              drop=((0, 0, -1), (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0)))
    if lod == 0:
        for k in range(4):
            G.cyl(f'Foot_{k}', 0.03, 0.006, 8, G.T((-1 if k % 2 else 1) * (hw - 0.03), (-1 if k < 2 else 1) * (hd - 0.03), 0.003),
                  'Iron')
