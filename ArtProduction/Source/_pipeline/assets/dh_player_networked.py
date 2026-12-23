# DH_PLAYER_NETWORKED | PlayerNetworked remote body: tired ranger, short waxed jacket, hood down, reinforced trousers,
# wrapped boots, belt straps, small rucksack, shoulder lamp. 1.8 m, in-place A stance, gaze +Z (model +Y), right = +X.
# Static bind-pose mesh for the current Visual (main FBX + LODs) and a separately skinned *_Rig.fbx (Humanoid-ready).
import math, os
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import char_common as C

ASSET_ID = 'DH_PLAYER_NETWORKED'
NAME = 'PlayerNetworked'
SEED = 701
TEX_SIZE = 2048
FIT = False
PIVOT = 'free'
PIVOT_NOTE = 'Origin between the feet on the ground (character root), not the bounds centre (rucksack makes bounds asymmetric).'
DIM_TOL = 0.1
DIM_WITHIN = True
SLOTS = ['Mat_PlayerGear', 'Mat_PlayerCoat', 'Mat_PlayerHat']
FINISH_TO_SLOT = {'Skin': 'Mat_PlayerGear', 'Trousers': 'Mat_PlayerGear', 'Boots': 'Mat_PlayerGear', 'Leather': 'Mat_PlayerGear',
                  'Iron': 'Mat_PlayerGear', 'Glove': 'Mat_PlayerGear', 'Pack': 'Mat_PlayerGear', 'Lamp': 'Mat_PlayerGear',
                  'Coat': 'Mat_PlayerCoat', 'Hood': 'Mat_PlayerCoat', 'Hat': 'Mat_PlayerHat', 'Hair': 'Mat_PlayerHat'}
CAPS = {'LOD0': 24500, 'LOD1': 10500, 'LOD2': 3200}
SPEC_DIMS_UNITY = [0.81446, 1.8, 0.54105]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.81446, 0.54105, 1.8)
COLLIDERS = [{'type': 'CharacterController', 'center': [0, 0.9, 0], 'radius': 0.4, 'height': 1.8}]
FORWARD = 'gaze +Z (Unity), +Y up, right hand at +X'
ANCHORS = {'ThirdPersonItemSocket': ((0.33, 0.06, 0.86), 'existing Visual child [.33,.86,.06] (kept)'),
           'CameraClearance': ((0.0, 0.0, 1.6), 'Main Camera Y 1.6'), 'ShoulderLamp': ((-0.15, 0.09, 1.42), 'shoulder lamp mount')}
NOTES = ['Static bind-pose mesh = current Visual replacement; *_Rig.fbx carries the same LOD meshes skinned to a Humanoid-ready '
         'hierarchy (max 4 influences, normalized). No clips are assumed.',
         'Right hand rests at the ThirdPersonItemSocket; face and coat are kept below/behind the 1.6 m camera.']
INTEGRATION = ['Replace Visual mesh (keep children ThirdPersonItemSocket, camera, lamp, collider, NetworkIdentity).',
               'Optional: import *_Rig.fbx as Humanoid (Root > Hips ...), keep existing controller parameters; test stride, crouch, reach and collapse.']
RIG = {'profile': 'Humanoid-ready, in-place A stance', 'file': 'Exports/DH_PLAYER_NETWORKED/DH_PLAYER_NETWORKED_V01_Rig.fbx',
       'root': 'Root', 'max_influences': 4}

SUB = {0: 2, 1: 1, 2: 0}

J = {  # joints (model space)
    'pelvis': (0, 0.0, 0.98), 'spine': (0, -0.005, 1.12), 'chest': (0, 0.005, 1.29), 'uchest': (0, 0.0, 1.43),
    'neck': (0, 0.015, 1.54), 'head': (0, 0.03, 1.66), 'crown': (0, 0.02, 1.775),
    'shoulder.R': (0.185, -0.01, 1.43), 'elbow.R': (0.29, -0.02, 1.16), 'wrist.R': (0.355, 0.03, 0.92), 'hand.R': (0.37, 0.05, 0.83),
    'hip.R': (0.1, 0.0, 0.94), 'knee.R': (0.115, 0.03, 0.52), 'ankle.R': (0.12, -0.01, 0.09), 'toe.R': (0.125, 0.16, 0.035),
}
for k in list(J):
    if k.endswith('.R'):
        x, y, z = J[k]
        J[k[:-2] + '.L'] = (-x, y, z)


def materials():
    return {'Skin': DM.fungus('SRC_Skin', '#b08468', '#8a6450', rough=(0.45, 0.65)),
            'Hair': DM.cloth('SRC_Hair', '#3a2a1e', weave=900.0, rough=(0.6, 0.8)),
            'Coat': DM.cloth('SRC_Coat', '#4a4a30', weave=200.0, rough=(0.35, 0.6), wear=0.9, dirt='#2a2418'),
            'Hood': DM.cloth('SRC_Hood', '#3e3e28', weave=200.0, rough=(0.4, 0.65), wear=0.6),
            'Trousers': DM.cloth('SRC_Trousers', '#3a3c34', weave=260.0, rough=(0.6, 0.88), wear=0.8, dirt='#2a2418'),
            'Boots': DM.cloth('SRC_Boots', '#3a2618', weave=30.0, rough=(0.4, 0.7), wear=1.0, dirt='#1a120a'),
            'Leather': DM.cloth('SRC_Leather', '#5a3a22', weave=40.0, rough=(0.4, 0.7), wear=0.9),
            'Glove': DM.cloth('SRC_Glove', '#6a4a30', weave=40.0, rough=(0.4, 0.7), wear=1.0),
            'Pack': DM.cloth('SRC_Pack', '#5e5a3e', weave=260.0, rough=(0.55, 0.85), wear=0.7),
            'Hat': DM.cloth('SRC_Hat', '#3a3226', weave=90.0, rough=(0.8, 0.95), wear=0.4),
            'Iron': DM.iron('SRC_Iron'), 'Lamp': DM.paint('SRC_Lamp', '#1c1e1e', chip_amt=0.6)}


def body(lod):
    j = J
    L = C.lerp
    torso = [('pelvis', j['pelvis'], (0.16, 0.115)), ('waist', L(j['pelvis'], j['spine'], 0.6), (0.145, 0.105)),
             ('spine', j['spine'], (0.15, 0.108)), ('chest', j['chest'], (0.172, 0.118)), ('uchest', j['uchest'], (0.16, 0.105)),
             ('neck', j['neck'], (0.052, 0.055)), ('necktop', (0, 0.02, 1.6), (0.048, 0.05))]
    chains = [torso]
    for s in ('R', 'L'):
        sh, el, wr = j[f'shoulder.{s}'], j[f'elbow.{s}'], j[f'wrist.{s}']
        chains.append([('uchest', j['uchest'], (0.16, 0.105)), (f'clav.{s}', L(j['uchest'], sh, 0.55), (0.07, 0.06)),
                       (f'sh.{s}', sh, (0.058, 0.058)), (f'bi.{s}', L(sh, el, 0.45), (0.05, 0.052)), (f'el.{s}', el, (0.04, 0.042)),
                       (f'fa.{s}', L(el, wr, 0.35), (0.043, 0.038)), (f'wr.{s}', wr, (0.03, 0.025))])
        hp, kn, an = j[f'hip.{s}'], j[f'knee.{s}'], j[f'ankle.{s}']
        chains.append([('pelvis', j['pelvis'], (0.16, 0.115)), (f'hip.{s}', hp, (0.088, 0.09)), (f'th.{s}', L(hp, kn, 0.4), (0.078, 0.08)),
                       (f'kn.{s}', kn, (0.056, 0.06)), (f'calf.{s}', L(kn, an, 0.3), (0.058, 0.062)), (f'an.{s}', an, (0.042, 0.045))])
    return C.skin_chains('Body', chains, 'Skin', subdiv=SUB[lod])


def build(lod):
    b = body(lod)
    off = {0: 1.0, 1: 1.0, 2: 1.3}[lod]
    seg = {0: 16, 1: 10, 2: 6}[lod]
    # head, ears, hair under the cap
    hs = {0: (28, 20), 1: (16, 12), 2: (10, 8)}[lod]
    C.head_mesh('Head', Vector((0, 0.025, 1.675)), size=(0.078, 0.095, 0.11), segs=hs)
    if lod < 2:
        for s in (-1, 1):
            G.lathe(f'Ear_{s}', [(0.0, 0.0), (0.02, 0.003), (0.024, 0.02), (0.012, 0.03), (0.0, 0.028)], (8, 6)[lod],
                    G.T(s * 0.076, 0.0, 1.66) @ Matrix.Rotation(s * math.pi / 2, 4, 'Y') @ Matrix.Diagonal((1.0, 0.45, 1.6, 1.0)), 'Skin')
        o = C.head_mesh('Hair', Vector((0, 0.012, 1.69)), size=(0.083, 0.098, 0.11), finish='Hair', segs=(20, 14) if lod == 0 else (12, 8),
                        nose=0.0, brow=0.0)
        import bmesh as _b
        bm = _b.new()
        bm.from_mesh(o.data)
        kill = [f for f in bm.faces if f.calc_center_median().y > 0.06 or f.calc_center_median().z < 1.6]
        _b.ops.delete(bm, geom=kill, context='FACES')
        bm.to_mesh(o.data)
        bm.free()
    # garments as offset shells of the body (clipped by region)
    C.shell(b, 'Jacket', 'Coat', 0.02 * off, keep=lambda co: 0.84 < co.z < 1.56 and not (abs(co.x) > 0.26 and co.z < 1.04))
    C.shell(b, 'Trousers', 'Trousers', 0.011 * off, keep=lambda co: 0.14 < co.z < 1.0 and abs(co.x) < 0.25)
    if lod < 2:
        # jacket hem flare, collar, cuffs
        G.tube('Hem', [(0.18 * math.cos(a), 0.135 * math.sin(a), 0.86) for a in [2 * math.pi * k / seg for k in range(seg)]], 0.016,
               4, closed=True, finish='Coat')
        for s, sx in (('R', 1), ('L', -1)):
            wr = Vector(J[f'wrist.{s}'])
            el = Vector(J[f'elbow.{s}'])
            d = (wr - el).normalized()
            G.cyl(f'Cuff_{s}', 0.046, 0.05, seg, Matrix.Translation(wr - d * 0.06) @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4(),
                  'Coat', caps=(False, False))
        G.tube('Collar', [(0.085 * math.cos(a), 0.075 * math.sin(a) - 0.0, 1.535) for a in
                          [math.pi * (-0.15 + 1.3 * k / (seg - 1)) - math.pi * 0.0 for k in range(seg)]], 0.02, 5 if lod == 0 else 4,
               finish='Coat')
    # hands and boots
    for s, sx in (('R', 1), ('L', -1)):
        wr = Vector(J[f'wrist.{s}'])
        el = Vector(J[f'elbow.{s}'])
        fwd = (wr - el).normalized()
        side = Vector((0, 1, 0)).cross(fwd).normalized() * (-1 if sx > 0 else 1)
        up = fwd.cross(side).normalized()
        C.hand_mesh(f'Hand{s}_', wr - fwd * 0.005, fwd, side, Vector((sx, 0, 0)).cross(fwd).cross(fwd) * -1 if False else up,
                    scale=0.95, finish='Glove', seg={0: 8, 1: 6, 2: 4}[lod], lod=lod)
        C.boot_mesh(f'Boot{s}_', J[f'ankle.{s}'], Vector((0, 1, 0)), finish='Boots', sole='Leather', lod=lod)
    # belt + buckle, hood rolled down at the neck, cap on the head
    G.tube('Belt', [(0.185 * math.cos(a), 0.135 * math.sin(a), 0.94) for a in [2 * math.pi * k / seg for k in range(seg)]],
           0.018, 4 if lod < 2 else 3, closed=True, finish='Leather')
    G.tube('Hood', [(0.11 * math.cos(a), -0.035 + 0.085 * math.sin(a), 1.52) for a in
                    [math.pi * (1.05 + 0.9 * k / (seg - 1)) for k in range(seg)]], 0.032, {0: 8, 1: 6, 2: 4}[lod], finish='Hood')
    G.lathe('Cap', [(0.0, 1.805), (0.06, 1.8), (0.088, 1.765), (0.092, 1.735), (0.0, 1.735)] if lod < 2 else
            [(0.0, 1.805), (0.092, 1.75), (0.0, 1.735)], seg, G.T(0, 0.02, 0), 'Hat')
    if lod < 2:
        G.box('CapBrim', (0.15, 0.07, 0.008), (0, 0.12, 1.74), 'Hat', 'x', bevel=0.003 if lod == 0 else 0,
              rot=Matrix.Rotation(-0.15, 4, 'X'))
    # cross strap + shoulder lamp, small rucksack
    G.tube('Strap', [(0.16, 0.1, 0.96), (0.0, 0.13, 1.2), (-0.13, 0.1, 1.44), (-0.13, -0.08, 1.46), (0.1, -0.14, 1.1)], 0.012,
           4 if lod < 2 else 3, radius=0.05 if lod == 0 else 0.0, fsegs=2, finish='Leather')
    G.box('Pack', (0.3, 0.14, 0.34), (0, -0.2, 1.22), 'Pack', 'z', bevel=0.05 if lod == 0 else 0.02, segs=2 if lod == 0 else 1)
    if lod < 2:
        G.box('PackFlap', (0.31, 0.15, 0.07), (0, -0.2, 1.4), 'Pack', 'x', bevel=0.03 if lod == 0 else 0, segs=2 if lod == 0 else 1)
        G.cyl('BedRoll', 0.06, 0.34, (12, 8)[lod], G.T(0, -0.21, 1.0) @ G.RY90, 'Pack')
        for s in (-1, 1):
            G.tube(f'PackStrap_{s}', [(s * 0.1, -0.13, 1.36), (s * 0.11, 0.02, 1.47), (s * 0.12, 0.12, 1.36), (s * 0.13, 0.12, 1.12),
                                      (s * 0.12, -0.12, 1.08)], 0.01, 3, radius=0.04 if lod == 0 else 0.0, fsegs=2, finish='Leather')
    G.cyl('ShoulderLamp', 0.022, 0.06, (10, 6, 4)[lod], G.T(-0.13, 0.1, 1.42) @ G.RX90, 'Lamp')
    if lod == 0:
        G.box('Buckle', (0.05, 0.01, 0.04), (0, 0.142, 0.94), 'Iron', 'x', bevel=0.004)
        for s in (-1, 1):
            G.box(f'Pocket_{s}', (0.09, 0.025, 0.08), (s * 0.1, 0.13, 1.05), 'Coat', 'x', bevel=0.012, segs=1)
            G.box(f'KneePatch_{s}', (0.08, 0.02, 0.1), (s * 0.115, 0.08, 0.52), 'Trousers', 'x', bevel=0.01, segs=1)
            G.box(f'Pouch_{s}', (0.07, 0.05, 0.09), (s * 0.17, 0.05, 0.9), 'Leather', 'x', bevel=0.012, segs=1)
        G.box('Zip', (0.012, 0.004, 0.6), (0, 0.142, 1.2), 'Iron', 'z')

BONES = None


def bone_list():
    jb = J
    b = [('Root', (0, 0, 0), (0, 0.15, 0), None, 0.0),
         ('Hips', jb['pelvis'], jb['spine'], 'Root', 0.0), ('Spine', jb['spine'], jb['chest'], 'Hips', 0.0),
         ('Chest', jb['chest'], (0, 0.0, 1.36), 'Spine', 0.0), ('UpperChest', (0, 0.0, 1.36), jb['uchest'], 'Chest', 0.0),
         ('Neck', jb['uchest'], jb['neck'], 'UpperChest', 0.0), ('Head', jb['neck'], jb['crown'], 'Neck', 0.0)]
    for s, sx in (('R', 1), ('L', -1)):
        sh = jb[f'shoulder.{s}']
        b += [(f'Shoulder.{s}', (sx * 0.04, 0.0, 1.44), sh, 'UpperChest', 0.0),
              (f'UpperArm.{s}', sh, jb[f'elbow.{s}'], f'Shoulder.{s}', 0.0),
              (f'LowerArm.{s}', jb[f'elbow.{s}'], jb[f'wrist.{s}'], f'UpperArm.{s}', 0.0),
              (f'Hand.{s}', jb[f'wrist.{s}'], jb[f'hand.{s}'], f'LowerArm.{s}', 0.0)]
        hand = Vector(jb[f'hand.{s}'])
        wrist = Vector(jb[f'wrist.{s}'])
        d = (hand - wrist).normalized()
        for fi, (fname, off) in enumerate((('Thumb', -0.025), ('Index', -0.015), ('Middle', 0.0), ('Ring', 0.012), ('Little', 0.022))):
            base = hand + Vector((0, off, 0)) + (Vector((0, -0.02, 0.01)) if fname == 'Thumb' else Vector())
            seg = [0.03, 0.022, 0.018] if fname != 'Thumb' else [0.028, 0.022, 0.018]
            p = base
            parent = f'Hand.{s}'
            for k, L in enumerate(seg):
                q = p + d * L
                nm = f'{fname}{k + 1}.{s}'
                b.append((nm, tuple(p), tuple(q), parent, 0.0))
                parent = nm
                p = q
        b += [(f'UpperLeg.{s}', jb[f'hip.{s}'], jb[f'knee.{s}'], 'Hips', 0.0),
              (f'LowerLeg.{s}', jb[f'knee.{s}'], jb[f'ankle.{s}'], f'UpperLeg.{s}', 0.0),
              (f'Foot.{s}', jb[f'ankle.{s}'], (sx * 0.12, 0.1, 0.04), f'LowerLeg.{s}', 0.0),
              (f'Toes.{s}', (sx * 0.12, 0.1, 0.04), jb[f'toe.{s}'], f'Foot.{s}', 0.0)]
    return b


def extra_exports(PP, G_, src, game, edir, vid):
    import bpy
    objs = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith(NAME + '_LOD')]
    objs.sort(key=lambda o: o.name)
    # rig copies (keep the static objects untouched)
    rcol = bpy.data.collections.new('RIG')
    bpy.context.scene.collection.children.link(rcol)
    arm = C.make_armature(NAME + '_Armature', bone_list(), rcol)
    arm.name = 'Armature'
    copies = []
    report = {}
    for i, o in enumerate(objs):
        c = o.copy()
        c.data = o.data.copy()
        c.name = o.name.replace('_LOD', '_Skinned_LOD')
        rcol.objects.link(c)
        if i == 0:
            ok, uw = C.bind(c, arm)
            fixed = C.nearest_bone_fill(c, arm)
            report[c.name] = {'auto_weights': ok, 'filled_unweighted': fixed}
        else:
            C.transfer_weights(c, copies[0], arm)
            report[c.name] = {'weights': 'transferred from LOD0 (nearest face interpolated)'}
        copies.append(c)
    report.update(C.weight_report(copies))
    globals()['RIG_REPORT'] = report
    pdir = os.path.join(PP.AP, 'Previews', ASSET_ID)
    os.makedirs(pdir, exist_ok=True)
    C.pose_test(PP, arm, [copies[0]], os.path.join(pdir, f'{vid}_pose_stride_reach.png'),
                {'UpperLeg.R': [('X', -35)], 'LowerLeg.R': [('X', 45)], 'UpperLeg.L': [('X', 20)], 'UpperArm.R': [('X', -60)],
                 'LowerArm.R': [('X', -50)], 'UpperArm.L': [('Z', 30)], 'Spine': [('X', 10)], 'Head': [('Z', 20)]})
    C.pose_test(PP, arm, [copies[0]], os.path.join(pdir, f'{vid}_pose_crouch.png'),
                {'UpperLeg.R': [('X', -90)], 'LowerLeg.R': [('X', 110)], 'UpperLeg.L': [('X', -90)], 'LowerLeg.L': [('X', 110)],
                 'Spine': [('X', 25)], 'Foot.R': [('X', -20)], 'Foot.L': [('X', -20)]})
    p = os.path.join(edir, f'{vid}_Rig.fbx')
    C.export_rig(PP, arm, copies, p)
    import json
    os.makedirs(os.path.join(PP.AP, 'Reports', ASSET_ID), exist_ok=True)
    json.dump(report, open(os.path.join(PP.AP, 'Reports', ASSET_ID, 'V01_rig.json'), 'w'), indent=1)
    return [p]
