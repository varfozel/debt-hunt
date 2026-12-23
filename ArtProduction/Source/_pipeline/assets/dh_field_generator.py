# DH_FIELD_GENERATOR | FieldGenerator portable diesel unit. Modelling frame: metres, Z up, front -Y, width X.
# Envelope 0.92 x 0.587 x 0.666 (Unity X, Z, Y) held exactly by the tubular cage.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_FIELD_GENERATOR'
NAME = 'FieldGenerator'
SEED = 23
TEX_SIZE = 2048
CALIBRATION = True
EMISSION = True
SLOTS = ['Iron', 'Oxide', 'Brass', 'Enamel']          # existing FieldGenerator slot order
FINISH_TO_SLOT = {'Iron': 'Iron', 'Frame': 'Iron', 'Cast': 'Iron', 'Rubber': 'Iron', 'Braid': 'Iron',
                  'Oxide': 'Oxide', 'Brass': 'Brass', 'Glass': 'Brass', 'Lens': 'Brass', 'Enamel': 'Enamel', 'Dark': 'Enamel'}
CAPS = {'LOD0': 5400, 'LOD1': 1750, 'LOD2': 320}
SPEC_DIMS_UNITY = [0.92, 0.666, 0.586923]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/FieldGenerator.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.92, 0.666, 0.58692], 'center': [0, 0.333, 0]}]
ANCHORS = {
    'ExhaustTip': ((0.40, 0.215, 0.205), 'proposed helper, outlet centre, axis +X'),
    'StatusGlass': ((-0.315, -0.236, 0.335), 'proposed helper, lens centre, faces -Z (Unity)'),
    'CableExit': ((-0.075, -0.247, 0.22), 'proposed helper, gland mouth, axis -Z (Unity)'),
    'FuelCapPivot': ((0.20, 0.0, 0.61), 'parked part pivot: cap rotates about Y through neck'),
    'SwitchPin': ((-0.125, -0.236, 0.335), 'parked part pivot: switch rotates about X through panel pin'),
    'RecoilHandleRest': ((0.21, -0.272, 0.265), 'parked part: recoil handle translates along cord (-Z Unity)'),
}
NOTES = ['Rubber feet, hoses, glass and frame paint are atlas regions in the existing four slots (no new slots).',
         'Status glass carries a small amber emission mask (Emission map); silhouette reads with emission off.',
         'Moving parts (cap, switch, recoil handle) are parked and merged into the single rigid render mesh.']
INTEGRATION = ['Swap FieldGenerator render mesh only; keep BoxCollider 0.92 x 0.666 x 0.587 at Y .333.',
               'Assign Emission map to a slot material only if the integrator wants the status glass lit.',
               'Base_0 copies need separate mapping.']

X0, Y0 = 0.438, 0.2715   # cage tube centrelines
R = 0.022


def materials():
    return {'Iron': DM.iron('SRC_Iron'),
            'Frame': DM.paint('SRC_Frame', '#2e3436', chip_amt=1.3, rough=(0.5, 0.7)),
            'Cast': DM.paint('SRC_Cast', '#596061', chip_to='#8e9699', chip_amt=0.8, rough=(0.55, 0.75)),
            'Rubber': DM.rubber('SRC_Rubber'),
            'Braid': DM.iron('SRC_Braid', '#6d7578', '#8a9295', rust_amt=0.4),
            'Oxide': DM.paint('SRC_Oxide', '#8a3f26', chip_to='#4f585a', chip_amt=1.4, rough=(0.55, 0.8)),
            'Brass': DM.brass('SRC_Brass'),
            'Glass': DM.glass('SRC_Glass', '#3a2a14', '#FF8A24'),
            'Lens': DM.glass('SRC_Lens', '#1c2426'),
            'Enamel': DM.paint('SRC_Enamel', '#2f4c46', chip_amt=1.0, rough=(0.42, 0.6)),
            'Dark': DM.paint('SRC_Dark', '#121414', chip_amt=0.2, rough=(0.6, 0.8))}


def build(lod):
    ts = (10, 6, 4)[lod]
    fs = (4, 2, 0)[lod]
    cs = (24, 12, 6)[lod]
    # ---------------- tubular cage
    loop = [(-Y0, 0.022), (Y0, 0.022), (Y0, 0.644), (-Y0, 0.644)]
    for s in (-1, 1):
        G.tube(f'CageLoop_{s}', [(s * X0, y, z) for y, z in loop], R, ts, radius=0.07 if fs else 0.0, fsegs=max(min(fs, 3), 1),
               closed=True, finish='Frame')
    rails = [(0.16, 0.640), (-0.16, 0.640), (Y0, 0.10), (-Y0, 0.10)]
    for i, (y, z) in enumerate(rails):
        G.tube(f'Rail_{i}', [(-X0, y, z), (X0, y, z)], R * 0.9, ts, finish='Frame', caps=False)
    for s in (-1, 1):
        G.box(f'Bed_{s}', (0.05, 0.54, 0.04), (s * 0.25, 0, 0.10), 'Frame', 'y', bevel=0.004 if lod == 0 else 0, sel='y')
    if lod == 0:
        for s in (-1, 1):
            for t in (-1, 1):
                G.cyl(f'Grip_{s}{t}', R + 0.004, 0.10, 8, G.T(s * 0.10, t * 0.16, 0.640) @ G.RY90, 'Rubber')
    G.box('BaseTray', (0.56, 0.50, 0.006), (0, 0, 0.123), 'Frame', 'x', drop=((0, 0, -1),) if lod == 2 else ())
    # ---------------- engine (right, +X)
    G.box('Crankcase', (0.30, 0.28, 0.16), (0.21, 0, 0.21), 'Cast', 'x', bevel=0.022 if lod < 2 else 0,
          segs=2 if lod == 0 else 1)
    if lod < 2:
        G.box('Sump', (0.33, 0.30, 0.02), (0.21, 0, 0.13), 'Cast', 'x', bevel=0.004 if lod == 0 else 0)
    tilt = G.T(0.25, 0.03, 0.275) @ Matrix.Rotation(math.radians(-14), 4, 'Y')
    nf = (7, 4, 0)[lod]
    if lod < 2:
        G.cyl('Barrel', 0.05, 0.13, cs, tilt @ G.T(0, 0, 0.065), 'Cast', caps=(False, False))
        for k in range(nf):
            z = 0.02 + k * (0.095 / max(1, nf - 1))
            G.box(f'Fin_{k}', (0.17, 0.17, 0.007), (0, 0, 0), 'Cast', 'x', bevel=0.03 if lod == 0 else 0,
                  segs=2, sel='z', mat=tilt @ G.T(0, 0, z))
        G.box('Head', (0.16, 0.19, 0.045), (0, 0, 0), 'Cast', 'x', bevel=0.01 if lod == 0 else 0,
              mat=tilt @ G.T(0, 0, 0.138))
    else:
        G.box('Barrel', (0.17, 0.17, 0.17), (0, 0, 0), 'Cast', 'x', mat=tilt @ G.T(0, 0, 0.09))
    if lod == 0:
        G.box('ValveCover', (0.12, 0.13, 0.025), (0, 0, 0), 'Dark', 'x', bevel=0.008, mat=tilt @ G.T(0, 0, 0.17))
        for i, (bx, by) in enumerate([(-0.05, -0.055), (0.05, -0.055), (-0.05, 0.055), (0.05, 0.055)]):
            G.cyl(f'HeadBolt_{i}', 0.008, 0.01, 6, tilt @ G.T(bx, by, 0.163), 'Iron', caps=(False, True))
        plug = tilt @ G.T(0.08, 0.0, 0.14) @ Matrix.Rotation(math.radians(70), 4, 'Y')
        G.lathe('PlugBoot', [(0.0, 0.0), (0.011, 0.0), (0.012, 0.03), (0.009, 0.05), (0.0, 0.055)], 10, plug, 'Rubber')
        G.tube('HTLead', [(0.345, 0.03, 0.41), (0.39, -0.01, 0.35), (0.375, -0.06, 0.29), (0.33, -0.11, 0.26)], 0.0045, 6,
               radius=0.03, fsegs=3, finish='Rubber')
    # recoil starter (front)
    st = G.T(0.21, -0.14, 0.255) @ G.RX90
    if lod < 2:
        G.lathe('StarterCover', [(0.0, 0.10), (0.05, 0.098), (0.095, 0.088), (0.118, 0.07), (0.125, 0.04),
                                 (0.125, 0.0)], (24, 14, 8)[lod], st, 'Enamel')
    else:
        G.cyl('StarterCover', 0.125, 0.09, 6, st @ G.T(0, 0, 0.045), 'Enamel', caps=(False, True))
    if lod == 0:
        for k in range(8):
            a = 2 * math.pi * k / 8
            m = st @ G.T(0, 0, 0.092) @ Matrix.Rotation(a, 4, 'Z') @ G.T(0.065, 0, 0) @ Matrix.Rotation(math.radians(-12), 4, 'Y')
            G.box(f'StarterVent_{k}', (0.05, 0.008, 0.006), (0, 0, 0), 'Dark', 'x', mat=m)
        G.lathe('StarterHub', [(0.0, 0.0), (0.03, 0.0), (0.03, 0.012), (0.018, 0.02), (0.0, 0.021)], 12,
                st @ G.T(0, 0, 0.098), 'Iron')
        G.tube('Cord', [(0.21, -0.24, 0.257), (0.21, -0.255, 0.262)], 0.0025, 4, finish='Dark', caps=False)
    if lod < 2:
        h = G.T(0.21, -0.272, 0.265) @ G.RY90
        G.lathe('RecoilGrip', [(0.0, -0.045), (0.011, -0.045), (0.014, -0.035), (0.013, 0.0), (0.014, 0.035),
                               (0.011, 0.045), (0.0, 0.045)], (8, 6)[lod], h, 'Rubber')
    # muffler + exhaust (rear)
    if lod < 2:
        G.cyl('Muffler', 0.048, 0.20, (16, 10, 6)[lod], G.T(0.27, 0.205, 0.205) @ G.RY90, 'Iron', bevel=0.008 if lod == 0 else 0,
              bsegs=2)
        G.tube('Exhaust', [(0.36, 0.205, 0.205), (0.40, 0.215, 0.205)], 0.016, (10, 6)[lod], finish='Iron', caps=False)
        G.tube('Downpipe', [(0.29, 0.10, 0.31), (0.29, 0.17, 0.29), (0.22, 0.205, 0.25)], 0.015, (8, 5)[lod],
               radius=0.03, fsegs=2, finish='Iron', caps=False)
    else:
        G.box('Muffler', (0.20, 0.09, 0.09), (0.27, 0.205, 0.205), 'Iron', 'x')
    if lod == 0:
        G.lathe('ExhaustLip', [(0.016, 0.0), (0.019, 0.0), (0.019, 0.006), (0.014, 0.006)], 10,
                G.T(0.394, 0.215, 0.205) @ G.RY90, 'Iron')
        # perforated heat shield (curved plate)
        pts = []
        for k in range(9):
            a = math.radians(-20 + k * 17.5)
            pts.append((0.062 * math.cos(a), 0.062 * math.sin(a)))
        inner = [(0.056 * math.cos(math.atan2(y, x)), 0.056 * math.sin(math.atan2(y, x))) for x, y in pts]
        prof = [(y, x) for x, y in pts] + [(y, x) for x, y in inner[::-1]]
        G.prism('HeatShield', [(0.205 + a, 0.205 + b) for a, b in prof], 'x', 0.19, 0.35, 'Iron')
        G.box('AirFilter', (0.10, 0.075, 0.12), (0.10, 0.17, 0.33), 'Dark', 'x', bevel=0.012, segs=1)
        G.cyl('FilterNut', 0.012, 0.012, 6, G.T(0.10, 0.17, 0.396), 'Iron', caps=(False, True))
        G.box('Carb', (0.05, 0.05, 0.05), (0.16, 0.15, 0.30), 'Cast', 'x', bevel=0.006)
    # ---------------- alternator (left, -X)
    al = G.T(-0.20, 0, 0.27) @ G.RY90
    G.cyl('Alternator', 0.148, 0.28, (28, 14, 8)[lod], al, 'Enamel', caps=(False, False))
    if lod < 2:
        G.lathe('AltEndBell', [(0.148, 0.0), (0.150, 0.02), (0.13, 0.05), (0.08, 0.065), (0.0, 0.07)],
                (20, 12)[lod], G.T(-0.34, 0, 0.27) @ Matrix.Rotation(-math.pi / 2, 4, 'Y'), 'Enamel')
        G.lathe('Adaptor', [(0.148, 0.0), (0.14, 0.03), (0.115, 0.12), (0.0, 0.121)], (20, 12)[lod],
                G.T(-0.06, 0, 0.27) @ G.RY90, 'Cast')
    else:
        G.cyl('AltEnd', 0.12, 0.08, 8, G.T(-0.38, 0, 0.27) @ G.RY90, 'Enamel', caps=(True, False))
    if lod == 0:
        for k, x in enumerate((-0.27, -0.13)):
            G.cyl(f'AltRib_{k}', 0.154, 0.010, 28, G.T(x, 0, 0.27) @ G.RY90, 'Enamel', caps=(True, True))
        for k in range(10):
            a = 2 * math.pi * k / 10
            m = G.T(-0.395, 0, 0.27) @ Matrix.Rotation(a, 4, 'X') @ G.T(0, 0.085, 0)
            G.box(f'AltVent_{k}', (0.006, 0.04, 0.012), (0, 0, 0), 'Dark', 'x', mat=m)
        G.box('DataPlate', (0.09, 0.003, 0.05), (-0.20, 0.146, 0.30), 'Brass', 'x', bevel=0.001)
    if lod < 2:
        for k, x in enumerate((-0.30, -0.10)):
            G.box(f'AltFoot_{k}', (0.06, 0.22, 0.03), (x, 0, 0.145), 'Cast', 'x')
            if False:
                for t in (-1, 1):
                    G.cyl(f'Mount_{k}{t}', 0.02, 0.012, 10, G.T(x, t * 0.08, 0.124), 'Rubber', caps=(False, True))
    # ---------------- control panel (front of alternator)
    pn = (-0.21, -0.205, 0.29)
    for k, x in enumerate((-0.31, -0.11)):
        G.box(f'PanelBracket_{k}', (0.025, 0.07, 0.03), (x, -0.155, 0.29), 'Cast', 'y')
    G.box('Panel', (0.30, 0.04, 0.17), pn, 'Enamel', 'x', bevel=0.008 if lod == 0 else 0, segs=1)
    if lod < 2:
        G.box('PanelFace', (0.27, 0.006, 0.14), (pn[0], -0.228, pn[2]), 'Dark', 'x', drop=((0, 1, 0),))
        for k, x in enumerate((-0.31, -0.215, -0.12)):
            G.lathe(f'Socket_{k}', [(0.0, 0.004), (0.022, 0.004), (0.03, 0.0), (0.03, 0.014), (0.0, 0.012)], (10, 6)[lod], G.T(x, -0.229, 0.245) @ G.RX90, 'Dark')
    if lod == 0:
        for k, x in enumerate((-0.31, -0.215, -0.12)):
            G.cyl(f'SocketBrass_{k}', 0.004, 0.004, 6, G.T(x - 0.008, -0.246, 0.245) @ G.RX90, 'Brass', caps=(False, True))
            G.cyl(f'SocketBrassB_{k}', 0.004, 0.004, 6, G.T(x + 0.008, -0.246, 0.245) @ G.RX90, 'Brass', caps=(False, True))
        # status glass (amber) with brass bezel
        G.lathe('StatusBezel', [(0.0, 0.0), (0.024, 0.0), (0.024, 0.006), (0.017, 0.008), (0.0, 0.008)], 12,
                G.T(-0.315, -0.229, 0.335) @ G.RX90, 'Brass')
        G.lathe('StatusGlass', [(0.0, 0.0), (0.016, 0.0), (0.014, 0.004), (0.0, 0.006)], 12,
                G.T(-0.315, -0.236, 0.335) @ G.RX90, 'Glass')
        # volt gauge
        G.lathe('GaugeRim', [(0.0, 0.0), (0.03, 0.0), (0.03, 0.008), (0.025, 0.01), (0.0, 0.006)], 16,
                G.T(-0.215, -0.229, 0.335) @ G.RX90, 'Brass')
        G.cyl('GaugeNeedle', 0.002, 0.02, 4, G.T(-0.215, -0.2365, 0.335) @ Matrix.Rotation(math.radians(35), 4, 'Y')
              @ G.T(0, 0, 0.01), 'Dark')
        # toggle switch, parked
        G.cyl('SwitchNut', 0.011, 0.008, 6, G.T(-0.125, -0.233, 0.335) @ G.RX90, 'Iron', caps=(False, True))
        G.cyl('SwitchLever', 0.0035, 0.03, 6, G.T(-0.125, -0.237, 0.335) @ Matrix.Rotation(math.radians(110), 4, 'X')
              @ G.T(0, 0, 0.015), 'Iron', r2=0.0025)
        for i, (bx, bz) in enumerate([(-0.345, 0.365), (-0.075, 0.365), (-0.345, 0.215), (-0.075, 0.215)]):
            G.cyl(f'PanelScrew_{i}', 0.006, 0.004, 6, G.T(bx, -0.229, bz) @ G.RX90, 'Iron', caps=(False, True))
        # cable gland + run
        G.lathe('CableGland', [(0.0, 0.0), (0.016, 0.0), (0.016, 0.01), (0.012, 0.022), (0.009, 0.022), (0.0, 0.02)], 8,
                G.T(-0.075, -0.225, 0.22) @ G.RX90, 'Brass')
        G.tube('Cable', [(-0.075, -0.245, 0.22), (-0.075, -0.262, 0.205), (-0.06, -0.255, 0.15), (0.0, -0.22, 0.134),
                         (0.16, -0.21, 0.134), (0.21, -0.17, 0.134)], 0.0075, 6, radius=0.04, fsegs=2, finish='Rubber')
    elif lod == 1:
        G.cyl('StatusGlass', 0.02, 0.008, 6, G.T(-0.315, -0.229, 0.335) @ G.RX90, 'Glass', caps=(False, True))
        G.cyl('GaugeRim', 0.03, 0.008, 8, G.T(-0.215, -0.229, 0.335) @ G.RX90, 'Brass', caps=(False, True))
        G.tube('Cable', [(-0.075, -0.245, 0.22), (-0.075, -0.262, 0.205), (-0.06, -0.255, 0.15), (0.0, -0.22, 0.134), (0.21, -0.17, 0.134)],
               0.0075, 4, radius=0.03, fsegs=1, finish='Rubber', caps=False)
    # ---------------- fuel tank on top
    if lod < 2:
        G.box('Tank', (0.62, 0.36, 0.13), (0, 0, 0.53), 'Oxide', 'x', bevel=0.045 if lod == 0 else 0.03,
              segs=3 if lod == 0 else 1)
        G.box('TankSeam', (0.628, 0.368, 0.01), (0, 0, 0.53), 'Oxide', 'x', bevel=0.045 if lod == 0 else 0.03,
              segs=3 if lod == 0 else 1, sel='z', drop=((0, 0, 1), (0, 0, -1)))
        G.cyl('FillerNeck', 0.032, 0.03, (14, 8)[lod], G.T(0.20, 0, 0.605), 'Iron', caps=(False, True))
        G.lathe('FillerCap', [(0.0, 0.0), (0.044, 0.0), (0.046, 0.01), (0.046, 0.025), (0.04, 0.032), (0.0, 0.034)],
                    (16, 10)[lod], G.T(0.20, 0, 0.618), 'Brass')
    else:
        G.box('Tank', (0.62, 0.36, 0.13), (0, 0, 0.53), 'Oxide', 'x', drop=((0, 0, -1),))
    if lod == 0:
        for k in range(8):
            a = 2 * math.pi * k / 8
            G.box(f'CapKnurl_{k}', (0.006, 0.008, 0.02), (0, 0, 0), 'Brass', 'z',
                  mat=G.T(0.20 + 0.047 * math.cos(a), 0.047 * math.sin(a), 0.636) @ Matrix.Rotation(a, 4, 'Z'))
        G.tube('CapChain', [(0.245, 0.0, 0.63), (0.26, 0.02, 0.61), (0.25, 0.05, 0.598)], 0.0025, 4, radius=0.01,
               fsegs=2, finish='Iron')
        G.lathe('FuelGauge', [(0.0, 0.0), (0.034, 0.0), (0.034, 0.008), (0.028, 0.012), (0.0, 0.012)], 16,
                G.T(-0.20, 0.06, 0.594), 'Brass')
        G.cyl('FuelGaugeGlass', 0.026, 0.003, 16, G.T(-0.20, 0.06, 0.6075), 'Lens', caps=(False, True))
        for s in (-1, 1):
            x = s * 0.21
            G.prism(f'TankStrap_{s}', [(-0.183, 0.47), (-0.183, 0.598), (0.183, 0.598), (0.183, 0.47), (0.188, 0.47),
                                       (0.188, 0.603), (-0.188, 0.603), (-0.188, 0.47)], 'x', x - 0.015, x + 0.015,
                    'Iron', caps=(True, True))
        # braided fuel return line tank -> carburettor
        G.tube('ReturnLine', [(-0.05, 0.15, 0.465), (-0.04, 0.21, 0.42), (0.06, 0.22, 0.36), (0.15, 0.17, 0.315)],
               0.0065, 6, radius=0.04, fsegs=3, finish='Braid')
        for k, p in enumerate([(-0.05, 0.15, 0.462), (0.145, 0.172, 0.318)]):
            G.cyl(f'HoseClamp_{k}', 0.0095, 0.012, 8, G.T(*p), 'Brass')
        G.tube('FuelLine', [(0.10, 0.12, 0.465), (0.12, 0.13, 0.40), (0.16, 0.15, 0.33)], 0.005, 6, radius=0.03,
               fsegs=3, finish='Rubber')
