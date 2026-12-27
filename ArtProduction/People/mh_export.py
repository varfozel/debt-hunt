# Blender + MPFB: five bodies -> <work>/people/data/<id>_mh.npz  (Blender axes: Z up, person looks along -Y, metres)
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import bpy, sys, os, json, gzip, glob, numpy as np
bpy.ops.preferences.addon_enable(module='bl_ext.user_default.mpfb')
from bl_ext.user_default.mpfb.services.humanservice import HumanService
from bl_ext.user_default.mpfb.services.targetservice import TargetService
sys.path.insert(0,(DH_WORK + '/people')); import chars
D=(DH_LIBRARY + '/makehuman_cc0/mpfb2/mpfb2-2.0.18/src/mpfb/data'); OUT=(DH_WORK + '/people/data'); os.makedirs(OUT,exist_ok=True)
idx={}
for p in glob.glob(D+'/targets/**/*.target.gz',recursive=True):
    p=p.replace('\\','/'); n=os.path.basename(p)[:-10]
    if '/macrodetails/' in p or '/expression/' in p: continue
    idx[n]=p
def target(p,n):
    d=np.zeros((n,3))
    for l in gzip.open(p,'rt'):
        if l[0]=='#': continue
        a=l.split()
        if len(a)==4: i=int(a[0]); d[i]=(float(a[1])*.1,-float(a[3])*.1,float(a[2])*.1)
    return d
rig=json.load(open(D+'/rigs/standard/rig.default.json')); wts=json.load(open(D+'/rigs/standard/weights.default.json'))['weights']
def one(cid):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o,do_unlink=True)
    c=chars.C[cid]; m=TargetService.get_default_macro_info_dict(); m.update(c['macro'])
    o=HumanService.create_human(macro_detail_dict=m,feet_on_ground=False,mask_helpers=False)
    me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks if me.shape_keys else None
    B=np.empty(n*3); (kb[0].data if kb else me.vertices).foreach_get('co',B); B=B.reshape(-1,3); P=B.copy()
    if kb:
        for k in list(kb)[1:]:
            Q=np.empty(n*3); k.data.foreach_get('co',Q); P+=k.value*(Q.reshape(-1,3)-B)
    for t,w in c['t'].items():
        if t not in idx: print('NO TARGET',t); continue
        P+=w*target(idx[t],n)
    # expression units, kept as separate deltas for later shapes
    race=max(m['race'],key=m['race'].get); ex={}
    for p in glob.glob(f'{D}/targets/expression/units/{race}/*.gz'): ex[os.path.basename(p)[:-10]]=target(p,n)
    F=np.array([list(p.vertices)+([-1] if len(p.vertices)==3 else []) for p in me.polygons]); uv=np.full((len(F),4,2),np.nan); U=me.uv_layers.active.data
    for k,p in enumerate(me.polygons):
        for j,li in enumerate(p.loop_indices): uv[k,j]=U[li].uv
    gn=[g.name for g in o.vertex_groups]; G={g:[] for g in gn}
    for v in me.vertices:
        for g in v.groups:
            if g.weight>.5: G[gn[g.group]].append(v.index)
    body=np.zeros(n,bool); body[G['body']]=True
    z=P[body,2]; s=chars.HEIGHT[cid]/(z.max()-z.min()); P=(P-[0,0,z.min()])*s
    J={g[6:]:P[v].mean(0) for g,v in G.items() if g.startswith('joint-') and v}
    bones={}
    for b,d in rig.items():
        def pt(e):
            if e['strategy']=='CUBE': return P[G[e['cube_name']]].mean(0)
            if e['strategy']=='VERTEX': return P[e['vertex_index']]
            if e['strategy']=='MEAN': return P[e['vertex_indices']].mean(0)
            raise Exception(e['strategy'])
        bones[b]=(d['parent'],pt(d['head']),pt(d['tail']))
    bn=list(bones); W=np.zeros((n,len(bn)),np.float32)
    for b,l in wts.items():
        for i,w in l:
            if i<n: W[i,bn.index(b)]=w
    np.savez_compressed(f'{OUT}/{cid}_mh.npz',P=P,F=F,uv=uv.astype(np.float32),W=W,bn=bn,bp=[bones[b][0] or '' for b in bn],bh=np.array([bones[b][1] for b in bn]),bt=np.array([bones[b][2] for b in bn]),
        s=s,**{'G_'+g:np.array(v) for g,v in G.items() if not g.startswith('joint-')},**{'J_'+k:v for k,v in J.items()},**{'E_'+k:(v*s).astype(np.float32) for k,v in ex.items()})
    print('OK',cid,'scale %.3f'%s,'verts',n,'faces',len(F),'body',body.sum(),{k:np.round(v,3).tolist() for k,v in J.items() if k in('l-shoulder','l-elbow','l-hand','pelvis','neck','head','l-knee','l-ankle')})
for c in (sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else chars.C): one(c)
