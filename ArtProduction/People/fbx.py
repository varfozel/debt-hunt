"""Blender: FBX of one person: fbx.py -- d1 [arms] OUTDIR  -> <Name>.fbx (skeleton, LOD0..2) or Arms_n.fbx"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import bpy,sys,os,numpy as np
sys.path.insert(0,(DH_WORK + '/people/rig')); import rig
a=sys.argv[sys.argv.index('--')+1:]; cid=a[0]; arms='arms' in a; z=np.load(f'{DH_WORK}/people/data/{cid}_{"arms" if arms else "game"}.npz'); bones=[str(x) for x in z['bones']]; NAME={'d1':'Debtor_1','d2':'Debtor_2','d3':'Debtor_3','d4':'Debtor_4','col':'Collector'}[cid]; NAME=NAME.replace('Debtor','Arms') if arms else NAME
rig.clean(); arm=rig.armature(cid); O=[arm]; mats=[bpy.data.materials.new(NAME+s) for s in (('',) if arms else ('_Body','_Head'))]
def lining(V,F,W,G):
    """the strip inside the hem of the long coats: its faces look down, where the game has almost no light, by day it is a black hole; the cloth is drawn from both sides anyway, so it is left out (found and written by the helper of the movements)"""
    j=[str(x) for x in z['names']].index('jacket'); on=W[:,[i for i,x in enumerate(bones) if x.startswith('Skirt')]].sum(1)>.05; s=(G==j)&on[F].all(1)
    if not s.any(): return s
    P=V[F]; n=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); m=P.mean(1); o=m-np.median(m[s],axis=0); o[:,2]=0
    return s&((n*o).sum(1)<-.3*np.linalg.norm(n,axis=1)*np.linalg.norm(o,axis=1))
BL=f'{DH_WORK}/people/data/{cid}_blink.npz'
def shut(o,V,li):
    """the closed lids of blink.py as the shape Blink, and BlinkArc, which lifts them round the ball on their way"""
    if arms or li>1 or not os.path.exists(BL): return
    Z=np.load(BL); o.shape_key_add(name='Basis',from_mix=False)
    for name,key in (('Blink','B'),('BlinkArc','A')):
        if key+str(li) not in Z.files: continue
        B=Z[key+str(li)]; assert len(B)==len(V),(len(B),len(V)); k=o.shape_key_add(name=name,from_mix=False); k.data.foreach_set('co',(V.astype(np.float64)+B).astype(np.float32).ravel()); k.value=0; print('MESH',o.name,'shape',name,'moves',int((np.linalg.norm(B,axis=1)>1e-5).sum()),'corners')
for li in range(3):
    if f'V{li}' not in z.files: continue
    V,F,UV,W,N,M=[z[k+str(li)] for k in ('V','F','UV','W','N','M')]
    if not arms: q=~lining(V,F,W,z['G'+str(li)]); print('MESH lining left out',int((~q).sum())); F,M=F[q],M[q]
    me=bpy.data.meshes.new(f'{NAME}_LOD{li}'); me.from_pydata(V.tolist(),[],F.tolist()); u=me.uv_layers.new(name='UVMap'); u.data.foreach_set('uv',UV[F.reshape(-1)].astype(np.float32).ravel()); me.polygons.foreach_set('use_smooth',np.ones(len(F),bool)); [me.materials.append(m) for m in mats]; me.polygons.foreach_set('material_index',(M if not arms else 0*M).astype(np.int32)); me.normals_split_custom_set_from_vertices(N.tolist()); o=bpy.data.objects.new(me.name,me); bpy.context.scene.collection.objects.link(o); rig.skin(o,arm,W,bones); O.append(o); shut(o,V,li); print('MESH',me.name,'tris',len(F),'verts',len(V),'max influences',int((np.sort(W,1)[:,-5:]>1e-4).sum(1).max()))
p=f'{a[-1]}/{NAME}.fbx'; os.makedirs(os.path.dirname(p),exist_ok=True); rig.export(p,O,clips=False); print('FBX',p,os.path.getsize(p)//1024,'KB')
