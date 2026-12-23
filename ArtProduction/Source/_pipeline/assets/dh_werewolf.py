# DH_WEREWOLF | Werewolf towering feral biped. ~1.33 x 2.23 x 1.4 (Unity), in-place, muzzle +Z (model +Y), right = +X.
# High scapulae, narrow abdomen, long forearms with claws, digitigrade legs, black guard hair, wet muzzle, red eyes at the
# existing Eye anchors. Static bind-pose mesh for Visual + skinned *_Rig.fbx (generic digitigrade hierarchy).
import math, os
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import char_common as C

ASSET_ID = 'DH_WEREWOLF'
NAME = 'Werewolf'
SEED = 709
TEX_SIZE = 2048
EMISSION = True
FIT = False
PIVOT = 'free'
PIVOT_NOTE = 'Origin between the hind paws on the ground (character root).'
DIM_TOL = 0.1
DIM_WITHIN = True
SLOTS = ['Mat_WerewolfEyes', 'Mat_WerewolfEyes_2', 'Mat_Particle_ShadowSmoke', 'Mat_WerewolfBody']
FINISH_TO_SLOT = {'Eye': 'Mat_WerewolfEyes', 'Fur': 'Mat_WerewolfBody', 'FurLong': 'Mat_WerewolfBody', 'Skin': 'Mat_WerewolfBody',
                  'Claw': 'Mat_WerewolfBody', 'Nose': 'Mat_WerewolfBody', 'Teeth': 'Mat_WerewolfBody', 'Iron': 'Mat_WerewolfBody'}
CAPS = {'LOD0': 32000, 'LOD1': 13800, 'LOD2': 4100}
SPEC_DIMS_UNITY = [1.3325, 2.22872, 1.4]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.3325, 1.4, 2.22872)
COLLIDERS = [{'type': 'CapsuleCollider', 'center': [0, 1.18, 0], 'radius': 0.45, 'height': 2.35, 'direction': 'Y'}]
FORWARD = 'muzzle +Z (Unity), +Y up, right at +X'
ANCHORS = {'Eye_Right': ((0.1, 0.44, 2.08), 'existing child (kept)'), 'Eye_Left': ((-0.1, 0.44, 2.08), 'existing child (kept)'),
           'Eyes_RedGlow': ((0.0, 0.58, 2.17), 'existing child (kept)'), 'ShadowSmokeTrail': ((0.0, -0.15, 1.15), 'existing child (kept)')}
NOTES = ['Eye spheres sit exactly on the Eye_Right / Eye_Left anchors; the existing glow and smoke children are unchanged (no new lights).',
         'Mat_Particle_ShadowSmoke slot kept in order but carries no faces.']
INTEGRATION = ['Replace Visual mesh; keep eye lights, glow, smoke trail, capsule and NavMesh agent (radius .5).',
               'Optional *_Rig.fbx: generic digitigrade skeleton; Animator states have no clips yet, keep Speed/IsChasing/IsStunned/IsDead/AttackTrigger.']
RIG = {'profile': 'Generic digitigrade, in-place', 'file': 'Exports/DH_WEREWOLF/DH_WEREWOLF_V01_Rig.fbx', 'root': 'Root', 'max_influences': 4}
SUB = {0: 2, 1: 1, 2: 0}

J = {'pelvis': (0, -0.06, 1.12), 'spine1': (0, -0.03, 1.32), 'spine2': (0, 0.04, 1.54), 'chest': (0, 0.13, 1.74),
     'neck': (0, 0.27, 1.92), 'head': (0, 0.36, 2.06),
     'clav.R': (0.14, 0.12, 1.86), 'shoulder.R': (0.33, 0.1, 1.8), 'elbow.R': (0.47, 0.16, 1.36), 'wrist.R': (0.55, 0.3, 0.93),
     'palm.R': (0.58, 0.37, 0.82),
     'hip.R': (0.19, -0.06, 1.06), 'knee.R': (0.23, 0.2, 0.68), 'hock.R': (0.21, -0.2, 0.33), 'paw.R': (0.2, 0.02, 0.07),
     'toe.R': (0.2, 0.2, 0.03),
     'tail0': (0, -0.2, 1.08), 'tail1': (0, -0.45, 0.95), 'tail2': (0, -0.66, 0.78)}
for k in list(J):
    if k.endswith('.R'):
        x, y, z = J[k]
        J[k[:-2] + '.L'] = (-x, y, z)


def materials():
    return {'Fur': DM.fur('SRC_Fur', tip='#2a2522', under='#4a3a2e'), 'FurLong': DM.fur('SRC_FurLong', tip='#1a1816', under='#3a3028'),
            'Skin': DM.fungus('SRC_Skin', '#2a2220', '#3a2e2a', rough=(0.35, 0.6)),
            'Nose': DM.fungus('SRC_Nose', '#0e0c0c', '#1a1616', rough=(0.12, 0.25)),
            'Claw': DM.fungus('SRC_Claw', '#2a2620', '#6a6050', rough=(0.25, 0.45)),
            'Teeth': DM.fungus('SRC_Teeth', '#c8bc9a', '#8a7a5a', rough=(0.25, 0.4)),
            'Eye': DM.glass('SRC_Eye', '#3a0806', '#ff2a10'), 'Iron': DM.iron('SRC_Iron')}


def body(lod):
    j, L = J, C.lerp
    torso = [('pelvis', j['pelvis'], (0.2, 0.17)), ('belly', L(j['pelvis'], j['spine1'], 0.6), (0.16, 0.15)),
             ('spine1', j['spine1'], (0.17, 0.16)), ('spine2', j['spine2'], (0.27, 0.22)), ('chest', j['chest'], (0.34, 0.27)),
             ('neck', j['neck'], (0.14, 0.13)), ('neckt', L(j['neck'], j['head'], 0.6), (0.11, 0.11))]
    chains = [torso, [('pelvis', j['pelvis'], (0.2, 0.17)), ('tail0', j['tail0'], (0.07, 0.07)), ('tail1', j['tail1'], (0.06, 0.06)),
                      ('tail2', j['tail2'], (0.035, 0.035))]]
    for s in ('R', 'L'):
        chains.append([('chest', j['chest'], (0.34, 0.27)), (f'clav.{s}', j[f'clav.{s}'], (0.17, 0.15)),
                       (f'scap.{s}', (0.24 * (1 if s == 'R' else -1), 0.02, 1.95), (0.14, 0.12)),
                       (f'sh.{s}', j[f'shoulder.{s}'], (0.14, 0.13)), (f'bi.{s}', L(j[f'shoulder.{s}'], j[f'elbow.{s}'], 0.4), (0.1, 0.1)),
                       (f'el.{s}', j[f'elbow.{s}'], (0.07, 0.07)), (f'fa.{s}', L(j[f'elbow.{s}'], j[f'wrist.{s}'], 0.3), (0.085, 0.075)),
                       (f'wr.{s}', j[f'wrist.{s}'], (0.05, 0.045)), (f'pa.{s}', j[f'palm.{s}'], (0.065, 0.035))])
        chains.append([('pelvis', j['pelvis'], (0.2, 0.17)), (f'hip.{s}', j[f'hip.{s}'], (0.14, 0.14)),
                       (f'th.{s}', L(j[f'hip.{s}'], j[f'knee.{s}'], 0.45), (0.13, 0.13)), (f'kn.{s}', j[f'knee.{s}'], (0.08, 0.085)),
                       (f'sh2.{s}', L(j[f'knee.{s}'], j[f'hock.{s}'], 0.4), (0.075, 0.08)), (f'ho.{s}', j[f'hock.{s}'], (0.05, 0.055)),
                       (f'pw.{s}', j[f'paw.{s}'], (0.055, 0.05)), (f'to.{s}', j[f'toe.{s}'], (0.06, 0.03))])
    return C.skin_chains('Body', chains, 'Fur', subdiv=SUB[lod], smooth=0.6)


def build(lod):
    b = body(lod)
    import random
    r = random.Random(3)
    hs = {0: (32, 22), 1: (18, 12), 2: (10, 8)}[lod]
    # head with a long muzzle; separate lower jaw; ears; nose; eyes at the anchors
    C.head_mesh('Head', Vector((0, 0.36, 2.07)), size=(0.15, 0.17, 0.15), finish='Fur', segs=hs, muzzle=0.17, brow=0.035, nose=0.0, jaw=0.7)
    C.head_mesh('Jaw', Vector((0, 0.48, 1.98)), size=(0.07, 0.15, 0.04), finish='Skin', segs=(hs[0] // 2, hs[1] // 2), nose=0.0, brow=0.0)
    G.lathe('Nose', [(0.0, 0.0), (0.035, 0.0), (0.03, 0.025), (0.0, 0.035)], {0: 12, 1: 8, 2: 5}[lod],
            G.T(0, 0.635, 2.06) @ Matrix.Rotation(-math.pi / 2, 4, 'X'), 'Nose')
    for s in (-1, 1):
        G.lathe(f'Ear_{s}', [(0.0, 0.0), (0.05, 0.0), (0.035, 0.07), (0.0, 0.14)], {0: 8, 1: 6, 2: 4}[lod],
                G.T(s * 0.08, 0.27, 2.17) @ Matrix.Rotation(s * -0.35, 4, 'Y') @ Matrix.Rotation(-0.3, 4, 'X') @ Matrix.Diagonal((1.0, 0.5, 1.0, 1.0)),
                'FurLong')
        G.lathe(f'Eye_{s}', [(0.0, -0.022), (0.02, -0.012), (0.022, 0.0), (0.02, 0.012), (0.0, 0.022)], {0: 10, 1: 6, 2: 4}[lod],
                G.T(s * 0.1, 0.44, 2.08) @ Matrix.Rotation(-math.pi / 2, 4, 'X'), 'Eye')
    # shaggy coat: tufts sampled over the body surface, laid along the normal with a downward / backward bias
    me = b.data
    polys = list(me.polygons)
    ntuft = {0: 700, 1: 160, 2: 0}[lod]
    rr = random.Random(11)
    for k in range(ntuft):
        p = polys[rr.randrange(len(polys))]
        c = Vector(p.center)
        n = Vector(p.normal)
        if c.z < 0.18 or (abs(c.x) > 0.5 and c.z < 1.0):
            continue
        d = (n * 0.55 + Vector((0, -0.35, -0.55))).normalized()
        L = rr.uniform(0.05, 0.11) * (1.6 if (c.z > 1.6 and abs(c.x) < 0.35) else 1.0)
        w = rr.uniform(0.018, 0.03)
        G.lathe(f'Coat_{k}', [(w, 0.0), (w * 0.45, L * 0.55), (0.0, L)], 3,
                Matrix.Translation(c - n * 0.004) @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4(),
                'FurLong' if rr.random() < 0.4 else 'Fur')
    if lod < 2:
        # teeth along the jaw line
        nt = 8 if lod == 0 else 4
        for k in range(nt):
            t = k / (nt - 1)
            for s in (-1, 1):
                x = s * (0.05 - 0.02 * t)
                y = 0.42 + 0.17 * t
                G.cyl(f'ToothU_{k}{s}', 0.008, 0.035 if k in (nt - 2,) else 0.02, 4, G.T(x, y, 2.01) @ Matrix.Rotation(math.pi, 4, 'X'),
                      'Teeth', r2=0.001, caps=(False, False))
        # guard hair tufts: shoulders, neck ruff, back ridge, forearms
        nt = 260 if lod == 0 else 60
        spots = []
        for k in range(nt):
            u = k / nt
            if u < 0.45:      # neck ruff + shoulders / scapulae
                a = r.uniform(-2.2, 2.2)
                c = Vector((0.3 * math.sin(a), 0.12 + 0.12 * math.cos(a) * 0.3 - 0.08, 1.88 + r.uniform(-0.12, 0.12)))
                d = Vector((math.sin(a) * 0.6, -0.5, 0.6)).normalized()
            elif u < 0.75:    # back ridge
                z = 1.3 + (u - 0.45) / 0.3 * 0.55
                c = Vector((r.uniform(-0.08, 0.08), -0.12 + 0.12 * (z - 1.3), z))
                d = Vector((0, -0.8, 0.5)).normalized()
            elif u < 0.85:    # flanks / thighs
                s = 1 if k % 2 else -1
                c = Vector((s * r.uniform(0.12, 0.22), r.uniform(-0.15, 0.05), r.uniform(0.85, 1.5)))
                d = Vector((s * 0.7, -0.4, -0.5)).normalized()
            else:             # forearms
                s = 1 if k % 2 else -1
                t = r.uniform(0.2, 0.8)
                c = Vector(C.lerp(J[f'elbow.{"R" if s > 0 else "L"}'], J[f'wrist.{"R" if s > 0 else "L"}'], t)) + Vector((s * 0.05, -0.05, 0))
                d = Vector((s * 0.6, -0.7, 0.2)).normalized()
            L = r.uniform(0.09, 0.2)
            G.lathe(f'Tuft_{k}', [(0.03, 0.0), (0.014, L * 0.6), (0.0, L)], 4 if lod == 0 else 3,
                    Matrix.Translation(c) @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4(), 'FurLong')
    # hands: palm + 4 curved claws; hind paws with toe claws
    for s, sx in (('R', 1), ('L', -1)):
        wr, pa = Vector(J[f'wrist.{s}']), Vector(J[f'palm.{s}'])
        d = (pa - wr).normalized()
        side = Vector((0, 0, 1)).cross(d).normalized() * sx
        for k in range(4):
            base = pa + side * (k - 1.5) * 0.03 + d * 0.02
            pts = [base]
            dd = d.copy()
            for i, Ls in enumerate((0.07, 0.06, 0.05)):
                dd = Matrix.Rotation(-0.35, 3, side) @ dd
                pts.append(pts[-1] + dd * Ls)
            G.tube(f'Finger{s}_{k}', pts, [0.018, 0.016, 0.014, 0.012], {0: 6, 1: 5, 2: 3}[lod], finish='Skin', caps=False)
            G.lathe(f'Claw{s}_{k}', [(0.012, 0.0), (0.006, 0.03), (0.0, 0.055)], {0: 6, 1: 4, 2: 3}[lod],
                    Matrix.Translation(pts[-1]) @ Vector((0, 0, 1)).rotation_difference(Matrix.Rotation(-0.6, 3, side) @ dd).to_matrix().to_4x4(),
                    'Claw')
        to = Vector(J[f'toe.{s}'])
        for k in range(3 if lod < 2 else 1):
            base = to + Vector(((k - 1) * 0.035, 0.0, 0.0))
            G.lathe(f'ToeClaw{s}_{k}', [(0.012, 0.0), (0.006, 0.025), (0.0, 0.045)], {0: 6, 1: 4, 2: 3}[lod],
                    Matrix.Translation(base) @ Vector((0, 0, 1)).rotation_difference(Vector((0, 1, -0.5)).normalized()).to_matrix().to_4x4(),
                    'Claw')
    if lod == 0:
        # torn iron shackle on the left wrist (story detail)
        wr = Vector(J['wrist.L'])
        G.tube('Shackle', [wr + Vector((0.06 * math.cos(a), 0.06 * math.sin(a), 0.03)) for a in [2 * math.pi * k / 12 for k in range(12)]],
               0.01, 5, closed=True, finish='Iron')


def bone_list():
    j = J
    b = [('Root', (0, 0, 0), (0, 0.2, 0), None, 0.0),
         ('Pelvis', j['pelvis'], j['spine1'], 'Root', 0.0), ('Spine01', j['spine1'], j['spine2'], 'Pelvis', 0.0),
         ('Spine02', j['spine2'], j['chest'], 'Spine01', 0.0), ('Chest', j['chest'], (0, 0.2, 1.84), 'Spine02', 0.0),
         ('Neck', (0, 0.2, 1.84), j['neck'], 'Chest', 0.0), ('Head', j['neck'], (0, 0.5, 2.1), 'Neck', 0.0),
         ('Jaw', (0, 0.36, 2.0), (0, 0.6, 1.98), 'Head', 0.0),
         ('Tail01', j['tail0'], j['tail1'], 'Pelvis', 0.0), ('Tail02', j['tail1'], j['tail2'], 'Tail01', 0.0)]
    for s, sx in (('R', 1), ('L', -1)):
        b += [(f'Ear.{s}', (sx * 0.08, 0.27, 2.17), (sx * 0.12, 0.22, 2.3), 'Head', 0.0),
              (f'Clavicle.{s}', (sx * 0.04, 0.14, 1.84), j[f'shoulder.{s}'], 'Chest', 0.0),
              (f'UpperArm.{s}', j[f'shoulder.{s}'], j[f'elbow.{s}'], f'Clavicle.{s}', 0.0),
              (f'LowerArm.{s}', j[f'elbow.{s}'], j[f'wrist.{s}'], f'UpperArm.{s}', 0.0),
              (f'Palm.{s}', j[f'wrist.{s}'], j[f'palm.{s}'], f'LowerArm.{s}', 0.0)]
        pa, wr = Vector(j[f'palm.{s}']), Vector(j[f'wrist.{s}'])
        d = (pa - wr).normalized()
        side = Vector((0, 0, 1)).cross(d).normalized() * sx
        for k in range(4):
            p = pa + side * (k - 1.5) * 0.03 + d * 0.02
            parent = f'Palm.{s}'
            dd = d.copy()
            for i, Ls in enumerate((0.07, 0.06, 0.05)):
                dd = Matrix.Rotation(-0.35, 3, side) @ dd
                q = p + dd * Ls
                nm = f'Claw{k + 1}_{i + 1}.{s}'
                b.append((nm, tuple(p), tuple(q), parent, 0.0))
                parent, p = nm, q
        b += [(f'Thigh.{s}', j[f'hip.{s}'], j[f'knee.{s}'], 'Pelvis', 0.0),
              (f'Shin.{s}', j[f'knee.{s}'], j[f'hock.{s}'], f'Thigh.{s}', 0.0),
              (f'Hock.{s}', j[f'hock.{s}'], j[f'paw.{s}'], f'Shin.{s}', 0.0),
              (f'Paw.{s}', j[f'paw.{s}'], j[f'toe.{s}'], f'Hock.{s}', 0.0),
              (f'Toe.{s}', j[f'toe.{s}'], (sx * 0.2, 0.26, 0.02), f'Paw.{s}', 0.0)]
    return b


def extra_exports(PP, G_, src, game, edir, vid):
    import bpy, json
    objs = sorted([o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith(NAME + '_LOD')], key=lambda o: o.name)
    rcol = bpy.data.collections.new('RIG')
    bpy.context.scene.collection.children.link(rcol)
    arm = C.make_armature(NAME + '_Armature', bone_list(), rcol)
    arm.name = 'Armature'
    copies, report = [], {}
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
            report[c.name] = {'weights': 'transferred from LOD0'}
        copies.append(c)
    report.update(C.weight_report(copies))
    pdir = os.path.join(PP.AP, 'Previews', ASSET_ID)
    os.makedirs(pdir, exist_ok=True)
    C.pose_test(PP, arm, [copies[0]], os.path.join(pdir, f'{vid}_pose_stride_reach.png'),
                {'Thigh.R': [('X', -30)], 'Shin.R': [('X', -25)], 'Thigh.L': [('X', 20)], 'UpperArm.R': [('X', -70)],
                 'LowerArm.R': [('X', -30)], 'Jaw': [('X', 25)], 'Head': [('X', -15)], 'Spine02': [('X', 12)]})
    C.pose_test(PP, arm, [copies[0]], os.path.join(pdir, f'{vid}_pose_collapse.png'),
                {'Spine01': [('X', 30)], 'Spine02': [('X', 25)], 'Thigh.R': [('X', -70)], 'Thigh.L': [('X', -70)],
                 'Shin.R': [('X', -60)], 'Shin.L': [('X', -60)], 'UpperArm.R': [('Y', 40)], 'UpperArm.L': [('Y', -40)]})
    p = os.path.join(edir, f'{vid}_Rig.fbx')
    C.export_rig(PP, arm, copies, p)
    os.makedirs(os.path.join(PP.AP, 'Reports', ASSET_ID), exist_ok=True)
    json.dump(report, open(os.path.join(PP.AP, 'Reports', ASSET_ID, 'V01_rig.json'), 'w'), indent=1)
    return [p]
