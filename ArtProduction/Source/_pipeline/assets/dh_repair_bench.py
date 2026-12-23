# DH_REPAIR_BENCH | RepairBench ranger barter bench. Modelling frame: metres, Z up, front -Y, width X.
# Envelope 1.89 x 0.99987 x 0.99141 (Unity X, Y, Z), bounds centre on origin in XZ. Worktop surface Z .922.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_REPAIR_BENCH'
NAME = 'RepairBench'
SEED = 37
TEX_SIZE = 2048
CALIBRATION = True
SLOTS = ['Heartwood', 'Brass', 'Iron', 'Oak']          # existing RepairBench slot order
FINISH_TO_SLOT = {'Heartwood': 'Heartwood', 'Oak': 'Oak', 'OakTop': 'Oak', 'Iron': 'Iron', 'Brass': 'Brass'}
CAPS = {'LOD0': 3400, 'LOD1': 1050, 'LOD2': 190}
SPEC_DIMS_UNITY = [1.89, 0.999869, 0.991413]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/RepairBench.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [1.89, 0.99987, 0.99141], 'center': [0, 0.49993, 0]}]
DY = 0.1077          # original Sculta layout shifted so XZ bounds centre sits on the origin
TOP = 0.922          # preserved worktop contact height
NOTES = ['Worktop surface preserved at Y .922; tallest point (vice tommy-bar knob) at Y .99987 so POI loot height maxY+.06 is unchanged.',
         'Centre of top kept clear for the loot seat; sale target stays at bounds centre.',
         'Iron end band wraps the right end on front/end/back faces only, leaving the top clear.']
INTEGRATION = ['Swap RepairBench render mesh only; keep BoxCollider.', 'Verify Base and Radio transforms unchanged.',
               'Base_0 copies need separate mapping.']


def Y(y):
    return y + DY


ANCHORS = {
    'SaleTarget_BoundsCentre': ((0.0, 0.0, 0.49993), 'existing behaviour: bounds centre (derived, not a transform)'),
    'LootSeat_TopCentre': ((0.0, Y(0.0), TOP), 'existing behaviour: POI loot at maxY+.06 above top centre'),
    'ViceScrewAxis': ((0.606, Y(-0.45), 0.85), 'parked part: vice screw translates along jaw axis (Unity Z)'),
}


def materials():
    return {'Heartwood': DM.wood('SRC_Heartwood', '#8d6440', '#4a3222', '#77736a', 9.0, weather_amt=0.25),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.2),
            'OakTop': DM.wood('SRC_OakTop', '#b08a5e', '#5a412d', '#8e8678', 12.0, rough=(0.42, 0.68), weather_amt=0.12),
            'Iron': DM.iron('SRC_Iron'),
            'Brass': DM.brass('SRC_Brass')}


def build(lod):
    xs = 0.794
    # ---------------- legs
    for i, (sx, sy) in enumerate([(-1, -1), (-1, 1), (1, -1), (1, 1)]):
        if lod == 0:
            G.box(f'Leg_{i}', (0.09, 0.09, 0.837), (sx * xs, Y(sy * 0.282), 0.4185), 'Heartwood', 'z', bevel=0.008,
                  segs=2, sel='z', drop=((0, 0, -1),))
        else:
            G.box(f'Leg_{i}', (0.09, 0.09, 0.837), (sx * xs, Y(sy * 0.282), 0.4185), 'Heartwood', 'z',
                  drop=((0, 0, -1), (0, 0, 1)))
    # ---------------- worktop: laminated planks, thick front board
    widths = [0.22, 0.18, 0.18, 0.184]
    if lod < 2:
        y = -0.382
        for k, w in enumerate(widths):
            G.box(f'TopPlank_{k}', (1.878, w, 0.085), (-0.006, Y(y + w / 2), TOP - 0.0425), 'OakTop', 'x',
                  bevel=0.005 if lod == 0 else 0.0, segs=2 if lod == 0 else 1,
                  sel=lambda e: e.verts[0].co.z > 0 and e.verts[1].co.z > 0)
            y += w
    else:
        G.box('Top', (1.878, 0.764, 0.085), (-0.006, Y(0), TOP - 0.0425), 'OakTop', 'x')
    # ---------------- aprons and rails
    if lod < 2:
        for s in (-1, 1):
            G.box(f'Apron_{s}', (1.50, 0.045, 0.12), (0, Y(s * 0.282), 0.777), 'Heartwood', 'x',
                  bevel=0.004 if lod == 0 else 0, sel='x', drop=((1, 0, 0), (-1, 0, 0)))
            G.box(f'EndRail_{s}', (0.045, 0.474, 0.12), (s * xs, Y(0), 0.777), 'Heartwood', 'y',
                  drop=((0, 1, 0), (0, -1, 0)))
            # low stretchers with through-tenons and wedges
            G.box(f'Stretcher_{s}', (1.75, 0.05, 0.07), (0, Y(s * 0.282), 0.16), 'Heartwood', 'x',
                  bevel=0.004 if lod == 0 else 0, sel='x')
            G.box(f'EndStretcher_{s}', (0.05, 0.474, 0.07), (s * xs, Y(0), 0.16), 'Heartwood', 'y',
                  drop=((0, 1, 0), (0, -1, 0)))
        if lod == 0:
            for sx in (-1, 1):
                for sy in (-1, 1):
                    G.box(f'Wedge_{sx}{sy}', (0.012, 0.02, 0.05), (sx * 0.871, Y(sy * 0.282), 0.16), 'Oak', 'z',
                          rot=Matrix.Rotation(math.radians(4 * sx), 4, 'Y'))
        # shelf slats resting on end stretchers
        n = 5 if lod == 0 else 3
        for k in range(n):
            yy = -0.20 + k * (0.40 / (n - 1))
            G.box(f'Slat_{k}', (1.62, 0.43 / n - 0.012, 0.022), (0, Y(yy), 0.206), 'Heartwood', 'x',
                  bevel=0.003 if lod == 0 else 0, sel='x')
    else:
        G.box('Apron', (1.50, 0.61, 0.12), (0, Y(0), 0.777), 'Heartwood', 'x', drop=((0, 0, 1),))
        G.box('Shelf', (1.62, 0.56, 0.06), (0, Y(0), 0.19), 'Heartwood', 'x')
    # ---------------- iron end band (right end, front/end/back)
    if lod < 2:
        G.box('EndBand_End', (0.006, 0.776, 0.072), (0.936, Y(0), TOP - 0.044), 'Iron', 'z', drop=((-1, 0, 0),))
        for s in (-1, 1):
            G.box(f'EndBand_{s}', (0.07, 0.006, 0.072), (0.904, Y(s * 0.385), TOP - 0.044), 'Iron', 'x',
                  drop=((0, -s, 0),))
        if lod == 0:
            for s in (-1,):
                for k, bx in enumerate((0.884, 0.919)):
                    m = G.T(bx, Y(s * 0.388 + s * 0.004), TOP - 0.044) @ Matrix.Rotation(-s * math.pi / 2, 4, 'X')
                    G.cyl(f'BandBolt_{s}{k}', 0.008, 0.008, 6, m, 'Iron', r2=0.006, caps=(False, True))
            for k, by in enumerate((-0.25, 0.0, 0.25)):
                G.cyl(f'BandRivet_{k}', 0.007, 0.006, 6, G.T(0.941, Y(by), TOP - 0.044) @ G.RY90, 'Iron', r2=0.005,
                      caps=(False, True))
    # ---------------- vice (front right)
    vx = 0.606
    if lod < 2:
        G.box('ViceRearJaw', (0.24, 0.03, 0.12), (vx, Y(-0.397), TOP - 0.06 + 0.002), 'Iron', 'x',
              bevel=0.004 if lod == 0 else 0)
        G.box('ViceFrontJaw', (0.24, 0.035, 0.12), (vx, Y(-0.4645), TOP - 0.06 + 0.002), 'Iron', 'x',
              bevel=0.004 if lod == 0 else 0)
        if lod == 0:
            for k, yy in enumerate((-0.4105, -0.451)):
                G.box(f'VicePad_{k}', (0.235, 0.008, 0.035), (vx, Y(yy), TOP - 0.016), 'Oak', 'x')
        for s in (-1, 1):
            G.cyl(f'ViceGuide_{s}', 0.011, 0.20, (10, 6)[lod], G.T(vx + s * 0.085, Y(-0.39), 0.82) @ G.RX90, 'Iron',
                  caps=(False, True))
        G.cyl('ViceScrew', 0.016, 0.26, (14, 8)[lod], G.T(vx, Y(-0.43), 0.85) @ G.RX90, 'Iron', caps=(False, True))
        G.lathe('ViceHub', [(0.0, 0.0), (0.03, 0.0), (0.034, 0.012), (0.034, 0.05), (0.026, 0.0614), (0.0, 0.0614)],
                (16, 8)[lod], G.T(vx, Y(-0.542), 0.862) @ G.RX90, 'Iron')
        tb = G.T(vx, Y(-0.585), 0.862) @ Matrix.Rotation(math.radians(17), 4, 'Y')
        G.cyl('TommyBar', 0.012, 0.2549, (10, 6)[lod], tb, 'Iron', caps=(False, False))
        for s in (-1, 1):
            G.lathe(f'TommyKnob_{s}', [(0.0, -0.016), (0.012, -0.013), (0.016, 0.0), (0.012, 0.013), (0.0, 0.016)],
                    (10, 6)[lod], tb @ G.T(0, 0, s * 0.1274), 'Brass')
    else:
        G.box('Vice', (0.24, 0.10, 0.12), (vx, Y(-0.432), TOP - 0.058), 'Iron', 'x', drop=((0, 1, 0),))
        tb = G.T(vx, Y(-0.585), 0.862) @ Matrix.Rotation(math.radians(17), 4, 'Y')
        G.cyl('TommyBar', 0.014, 0.2869, 4, tb, 'Iron', caps=(False, False))
        G.box('ViceHub', (0.06, 0.12, 0.06), (vx, Y(-0.545), 0.862), 'Iron', 'y', drop=((0, 1, 0),))
    # ---------------- pegs on back apron, brass rule inlay, planing stop
    if lod < 2:
        for k, px in enumerate((-0.60, -0.30, 0.0, 0.30)):
            G.lathe(f'Peg_{k}', [(0.016, 0.0), (0.014, 0.03), (0.012, 0.055), (0.018, 0.062), (0.0, 0.07)],
                    (8, 5)[lod], G.T(px, Y(0.3045), 0.78) @ Matrix.Rotation(-math.pi / 2, 4, 'X'), 'Oak', grain='z')
    if lod == 0:
        G.box('BrassRule', (0.60, 0.0015, 0.018), (-0.45, Y(-0.38275), TOP - 0.02), 'Brass', 'x', drop=((0, 1, 0),))
        G.box('PlaningStop', (0.03, 0.06, 0.012), (-0.90, Y(-0.10), TOP + 0.006), 'Iron', 'x', bevel=0.003)
        for k, (px, py) in enumerate([(-0.60, -0.25), (-0.30, -0.25)]):
            G.cyl(f'DogHoleRing_{k}', 0.014, 0.0012, 8, G.T(px, Y(py), TOP + 0.0006), 'Brass', caps=(False, True))

    # ---------------- extra joinery / furniture detail (LOD0 only)
    if lod == 0:
        # drawer under the worktop, front left, with brass pull
        G.box('DrawerFront', (0.46, 0.022, 0.10), (-0.42, Y(-0.3155), 0.777), 'Oak', 'x', bevel=0.004, segs=1,
              drop=((0, 1, 0),))
        G.lathe('DrawerPullL', [(0.0, 0.0), (0.009, 0.0), (0.007, 0.02), (0.0, 0.021)], 8,
                G.T(-0.47, Y(-0.3265), 0.79) @ G.RX90, 'Brass')
        G.lathe('DrawerPullR', [(0.0, 0.0), (0.009, 0.0), (0.007, 0.02), (0.0, 0.021)], 8,
                G.T(-0.37, Y(-0.3265), 0.79) @ G.RX90, 'Brass')
        G.cyl('DrawerPullBar', 0.006, 0.12, 8, G.T(-0.42, Y(-0.345), 0.79) @ G.RY90, 'Brass')
        G.box('DrawerLabel', (0.07, 0.002, 0.03), (-0.42, Y(-0.3275), 0.755), 'Brass', 'x', drop=((0, 1, 0),))
        # trenail pegs through leg / apron joints
        for sx in (-1, 1):
            for sy in (-1, 1):
                for k, z in enumerate((0.75, 0.80)):
                    m = G.T(sx * xs, Y(sy * 0.282 + sy * 0.046), z) @ Matrix.Rotation(-sy * math.pi / 2, 4, 'X')
                    G.cyl(f'Trenail_{sx}{sy}{k}', 0.008, 0.003, 6, m, 'Oak', caps=(False, True), grain='y')
        # holdfast parked in a dog hole at the left end (clear of the loot centre)
        G.tube('Holdfast', [(-0.83, Y(-0.05), TOP - 0.03), (-0.83, Y(-0.05), TOP + 0.035),
                            (-0.79, Y(-0.05), TOP + 0.05), (-0.70, Y(-0.05), TOP + 0.012)], 0.009, 8, radius=0.025,
               fsegs=3, finish='Iron')
        G.box('HoldfastPad', (0.05, 0.03, 0.008), (-0.69, Y(-0.05), TOP + 0.004), 'Iron', 'x', bevel=0.002)
        # tool till rail at the back edge
        G.box('BackBoard', (1.20, 0.022, 0.06), (-0.15, Y(0.371), TOP + 0.03), 'Heartwood', 'x', bevel=0.004, segs=1)