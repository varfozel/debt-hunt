# DH_KIT_FREIGHT | KitFreight short steel cargo container. Unity 6.056 x 2.56 x 2.47. Doors on +X end, closed.
# V01 paint, V02 impact (dented side + crushed corner), V03 oxidised.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_FREIGHT'
NAME = 'KitFreight'
SEED = 197
TEX_SIZE = 2048
SLOTS = ['Oxide', 'Iron']
FINISH_TO_SLOT = {'Paint': 'Oxide', 'Oxide': 'Oxide', 'OxideTrim': 'Oxide', 'Iron': 'Iron', 'Rubber': 'Iron', 'Cast': 'Iron'}
CAPS = {'LOD0': 2500, 'LOD1': 780, 'LOD2': 126}
SPEC_DIMS_UNITY = [6.056, 2.56, 2.47]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitFreight.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [6.056, 2.56, 2.47], 'center': [0, 1.28, 0]}]
L, W, H = 6.056, 2.47, 2.56
ANCHORS = {f'CornerCasting_{i}': ((sx * L / 2, sy * W / 2, z), 'corner casting') for i, (sx, sy, z) in enumerate(
    [(sx, sy, z) for sx in (-1, 1) for sy in (-1, 1) for z in (0.0, H)])}
NOTES = ['Doors parked closed on the +X end with four locking rods; hinges at the outer edges.']
INTEGRATION = ['Swap KitFreight render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V01': ['Paint: muted teal-grey livery, light wear.'],
                 'V02': ['Impact: dented long side and crushed top corner, scraped paint.'],
                 'V03': ['Oxidised: heavy rust, faded primer, one rod handle missing.']}
VAR = 'V01'
PAINT = {'V01': '#3f5552', 'V02': '#6b3b2a', 'V03': '#7a4a32'}


def set_variant(v):
    global VAR
    VAR = v


def materials():
    chip = {'V01': 0.9, 'V02': 1.6, 'V03': 2.4}[VAR]
    return {'Paint': DM.paint('SRC_Paint', PAINT[VAR], chip_to='#824D36' if VAR != 'V01' else '#5b6466', chip_amt=chip,
                              rough=(0.5, 0.75)),
            'Oxide': DM.paint('SRC_OxideTrim', '#2b2d2b', chip_to='#824D36', chip_amt=chip),
            'Iron': DM.iron('SRC_Iron', rust_amt=1.0 if VAR != 'V03' else 1.8),
            'Rubber': DM.rubber('SRC_Rubber'), 'Cast': DM.iron('SRC_Cast', '#3d3f3e', '#4a4c4a', rust_amt=1.4)}


def corrugated_wall(name, x0, x1, y, out, z0, z1, pitch, lod, dent=None):
    """Trapezoidal corrugation in X along a long wall at plane y (out = +-1)."""
    pts = []
    n = int(round((x1 - x0) / pitch))
    p = (x1 - x0) / n
    d = 0.036
    for k in range(n):
        a = x0 + k * p
        if lod == 0:
            pts += [(a, 0.0), (a + p * 0.2, 0.0), (a + p * 0.3, d), (a + p * 0.7, d), (a + p * 0.8, 0.0)]
        else:
            pts += [(a, 0.0), (a + p * 0.5, d)]
    pts.append((x1, 0.0))
    prof = [(x, y + out * dd) for x, dd in pts] + [(x1, y - out * 0.01), (x0, y - out * 0.01)]
    if out < 0:
        prof = prof[::-1]
    o = G.prism(name, prof, 'z', z0, z1, 'Paint', 'z', caps=(True, True))
    if dent:
        cx, cz, rad, depth = dent
        for v in o.data.vertices:
            dd = math.hypot(v.co.x - cx, (v.co.z - cz) * 1.3)
            if dd < rad:
                v.co.y -= out * depth * (1 - (dd / rad) ** 2) ** 2
    return o


def build(lod):
    r = random.Random(11)
    hl, hw = L / 2, W / 2
    if lod == 2:
        G.box('Box', (L - 0.04, W - 0.04, H - 0.04), (0, 0, H / 2), 'Paint', 'x', drop=((0, 0, -1),))
        for sx in (-1, 1):
            for sy in (-1, 1):
                G.box(f'Post_{sx}{sy}', (0.16, 0.16, H), (sx * (hl - 0.08), sy * (hw - 0.08), H / 2), 'Oxide', 'z',
                      drop=((0, 0, -1), (0, 0, 1)))
        return
    # frame: bottom/top rails, corner posts, corner castings
    for sy in (-1, 1):
        G.box(f'BotRail_{sy}', (L - 0.36, 0.16, 0.16), (0, sy * (hw - 0.08), 0.08), 'Oxide', 'x', drop=((0, 0, -1),))
        G.box(f'TopRail_{sy}', (L - 0.36, 0.12, 0.10), (0, sy * (hw - 0.06), H - 0.05), 'Oxide', 'x')
    for sx in (-1, 1):
        G.box(f'EndBot_{sx}', (0.16, W - 0.36, 0.16), (sx * (hl - 0.08), 0, 0.08), 'Oxide', 'y', drop=((0, 0, -1),))
        G.box(f'EndTop_{sx}', (0.12, W - 0.36, 0.12), (sx * (hl - 0.06), 0, H - 0.06), 'Oxide', 'y')
        for sy in (-1, 1):
            G.box(f'Post_{sx}{sy}', (0.15, 0.15, H - 0.36), (sx * (hl - 0.075), sy * (hw - 0.075), H / 2), 'Oxide', 'z',
                  drop=((0, 0, -1), (0, 0, 1)))
            for z in (0.09, H - 0.09):
                crushed = VAR == 'V02' and sx < 0 and sy < 0 and z > 1
                G.box(f'Casting_{sx}{sy}{z:.1f}', (0.178, 0.162, 0.118 if not crushed else 0.1),
                      (sx * (hl - 0.089), sy * (hw - 0.081), z - (0.01 if crushed else 0)), 'Cast', 'x',
                      bevel=0.006 if lod == 0 else 0, drop=((0, 0, -1),) if z < 1 else ())
                if lod == 0:
                    # oval twist-lock apertures (dark insets)
                    G.box(f'Aperture_{sx}{sy}{z:.1f}', (0.06, 0.002, 0.03), (sx * (hl - 0.089), sy * (hw + 0.0001), z),
                          'Rubber', 'x', drop=((0, -sy, 0),))
    # corrugated long walls
    pitch = 0.34 if lod == 0 else 0.68
    for sy in (-1, 1):
        dent = (-0.8, 1.3, 0.7, 0.08) if (VAR == 'V02' and sy < 0 and lod == 0) else None
        corrugated_wall(f'Side_{sy}', -hl + 0.15, hl - 0.15, sy * (hw - 0.05), sy, 0.16, H - 0.10, pitch, lod, dent)
    # roof (shallow corrugation as panels) and closed -X end wall
    G.box('Roof', (L - 0.3, W - 0.24, 0.02), (0, 0, H - 0.03), 'Paint', 'x', drop=((0, 0, -1),))
    if lod == 0:
        for k in range(8):
            x = -hl + 0.3 + k * (L - 0.6) / 7
            G.box(f'RoofRib_{k}', (0.06, W - 0.26, 0.012), (x, 0, H - 0.014), 'Paint', 'y', drop=((0, 0, -1),))
    corr_end = []
    G.box('EndWall', (0.03, W - 0.3, H - 0.32), (-hl + 0.06, 0, H / 2 + 0.03), 'Paint', 'y',
          drop=((1, 0, 0),))  # interior face, never visible with doors sealed
    if lod == 0:
        for k in range(8):
            y = -hw + 0.3 + k * (W - 0.6) / 7
            G.box(f'EndRib_{k}', (0.03, 0.08, H - 0.34), (-hl + 0.035, y, H / 2 + 0.03), 'Paint', 'z')
    # +X doors (two leaves), locking rods, hinges, seals
    for sy in (-1, 1):
        G.box(f'Door_{sy}', (0.04, hw - 0.17, H - 0.32), (hl - 0.06, sy * (hw - 0.15) / 2 + sy * 0.005, H / 2 + 0.03),
              'Paint', 'y', bevel=0.004 if lod == 0 else 0)
        if lod == 0:
            for k in range(4):
                y = sy * (0.12 + k * 0.25)
                G.box(f'DoorRib_{sy}{k}', (0.02, 0.09, H - 0.5), (hl - 0.03, y, H / 2 + 0.03), 'Paint', 'z')
            for k, z in enumerate((0.45, 1.3, 2.15)):
                G.box(f'DoorHinge_{sy}{k}', (0.03, 0.10, 0.08), (hl - 0.025, sy * (hw - 0.19), z), 'Iron', 'y', bevel=0.004)
            G.box(f'Seal_{sy}', (0.012, 0.02, H - 0.34), (hl - 0.035, sy * 0.008, H / 2 + 0.03), 'Rubber', 'z')
        for k, y in enumerate((0.33, 0.85) if lod == 0 else (0.6,)):
            yy = sy * y
            G.cyl(f'Rod_{sy}{k}', 0.016, H - 0.25, (8, 5)[lod], G.T(hl - 0.012, yy, H / 2), 'Iron', caps=(False, False))
            if lod == 0:
                for z in (0.2, H - 0.2):
                    G.box(f'RodGuide_{sy}{k}{z:.1f}', (0.03, 0.06, 0.05), (hl - 0.017, yy, z), 'Iron', 'y', bevel=0.004)
                if not (VAR == 'V03' and sy > 0 and k == 1):
                    G.box(f'RodHandle_{sy}{k}', (0.02, 0.03, 0.32), (0, 0, 0), 'Iron', 'z', bevel=0.004,
                          mat=G.T(hl - 0.004, yy - sy * 0.03, 1.1) @ Matrix.Rotation(math.radians(8 * sy), 4, 'X'))
