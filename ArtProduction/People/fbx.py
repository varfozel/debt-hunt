"""Blender: FBX of one person: fbx.py -- d1 [arms] OUTDIR  -> <Name>.fbx (skeleton, LOD0..2) or Arms_n.fbx"""
import bpy,sys,os,numpy as np
sys.path.insert(0,'E:/bratgame/people/rig'); import rig
a=sys.argv[sys.argv.index('--')+1:]; cid=a[0]; arms='arms' in a; z=np.load(f'E:/bratgame/people/data/{cid}_{"arms" if arms else "game"}.npz'); bones=[str(x) for x in z['bones']]; NAME={'d1':'Debtor_1','d2':'Debtor_2','d3':'Debtor_3','d4':'Debtor_4','col':'Collector'}[cid]; NAME=NAME.replace('Debtor','Arms') if arms else NAME
rig.clean(); arm=rig.armature(cid); O=[arm]; mats=[bpy.data.materials.new(NAME+s) for s in (('',) if arms else ('_Body','_Head'))]
for li in range(3):
    if f'V{li}' not in z.files: continue
    V,F,UV,W,N,M=[z[k+str(li)] for k in ('V','F','UV','W','N','M')]; me=bpy.data.meshes.new(f'{NAME}_LOD{li}'); me.from_pydata(V.tolist(),[],F.tolist()); u=me.uv_layers.new(name='UVMap'); u.data.foreach_set('uv',UV[F.reshape(-1)].astype(np.float32).ravel()); me.polygons.foreach_set('use_smooth',np.ones(len(F),bool)); [me.materials.append(m) for m in mats]; me.polygons.foreach_set('material_index',(M if not arms else 0*M).astype(np.int32)); me.normals_split_custom_set_from_vertices(N.tolist()); o=bpy.data.objects.new(me.name,me); bpy.context.scene.collection.objects.link(o); rig.skin(o,arm,W,bones); O.append(o); print('MESH',me.name,'tris',len(F),'verts',len(V),'max influences',int((np.sort(W,1)[:,-5:]>1e-4).sum(1).max()))
p=f'{a[-1]}/{NAME}.fbx'; os.makedirs(os.path.dirname(p),exist_ok=True); rig.export(p,O,clips=False); print('FBX',p,os.path.getsize(p)//1024,'KB')
