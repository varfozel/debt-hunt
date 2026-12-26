# verify.py -- FILE.fbx   (fresh Blender) reads the exported file back and compares it with the numbers it was made from
import bpy,sys,os,numpy as np
a=sys.argv[sys.argv.index('--')+1:]
for o in list(bpy.data.objects): bpy.data.objects.remove(o,do_unlink=True)
for x in list(bpy.data.actions): bpy.data.actions.remove(x)
bpy.context.scene.render.fps=60
bpy.ops.import_scene.fbx(filepath=os.path.abspath(a[0]),use_anim=True,ignore_leaf_bones=False,automatic_bone_orientation=False)
R=np.load('rig.npz'); names=[str(n) for n in R['names']]; par=R['parent']; C=np.load('clips.npz'); J=R['J']; ob=bpy.data.objects; rig=[o for o in ob if o.type=='ARMATURE'][0]
print('VERIFY objects',sorted((o.name,o.type) for o in ob)); print('VERIFY rig scale',[round(x,4) for x in rig.matrix_world.to_scale()],'euler',[round(np.degrees(x),2) for x in rig.matrix_world.to_euler()]); print('VERIFY bones',len(rig.data.bones),'missing',set(names)-set(b.name for b in rig.data.bones),'wrong parent',[n for i,n in enumerate(names) if (rig.data.bones[n].parent.name if rig.data.bones[n].parent else None)!=(names[par[i]] if par[i]>=0 else None)])
M=np.diag([1.,-1.,1.]); dg=bpy.context.evaluated_depsgraph_get
hd=np.array([list(rig.matrix_world@rig.data.bones[n].head_local) for n in names]); print('VERIFY joints off by max %.5f cm'%(np.linalg.norm(hd*100@M-J,axis=1).max()))
for l in range(3):
    z=np.load(f'lod{l}.npz'); o=[x for x in ob if x.name.startswith(f'Hare_LOD{l}')][0]; me=o.data; V=np.array([list(o.matrix_world@v.co) for v in me.vertices])*100@M; gi={g.index:g.name for g in o.vertex_groups}; W=np.zeros((len(V),len(names)))
    for v in me.vertices:
        for g in v.groups: W[v.index,names.index(gi[g.group])]=g.weight
    same=len(V)==len(z['V']); nm=np.array([list(o.matrix_world.to_3x3()@c.vector) for c in me.corner_normals]); li=np.array([x.vertex_index for x in me.loops]); uv=np.array([list(x.uv) for x in me.uv_layers[0].data]); nn=nm@M; ref=z['N'][li]/np.linalg.norm(z['N'][li],axis=1,keepdims=True) if same else nn
    print(f'VERIFY LOD{l} verts {len(V)} tris {len(me.polygons)} box min {np.round(V.min(0),1)} max {np.round(V.max(0),1)}',('position off %.4f cm weight off %.4f most bones %d sum %.3f..%.3f normal off %.1f deg uv off %.5f'%(np.abs(V-z['V']).max(),np.abs(W-z['W']).max(),(W>1e-4).sum(1).max(),W.sum(1).min(),W.sum(1).max(),np.degrees(np.arccos(np.clip((nn*ref).sum(1),-1,1))).max(),np.abs(uv-z['UV'][li]).max())) if same else 'VERTEX COUNT DIFFERS '+str(len(z['V'])),'materials',[m.name for m in me.materials])
def fk(L,t):
    G=np.zeros((len(names),3,3)); Q=np.zeros((len(names),3))
    for i in range(len(names)):
        p=par[i]
        if p<0: G[i]=L[i]; Q[i]=J[i]+t[i]
        else: G[i]=G[p]@L[i]; Q[i]=Q[p]+G[p]@(J[i]-J[p]+t[i])
    return G,Q
CN=[str(c[0]) for c in R['clips']]; acts={([q for q in x.name.split('|') if q in CN]+[x.name])[0]:x for x in bpy.data.actions}; print('VERIFY actions',sorted((k,tuple(round(f,1) for f in v.frame_range)) for k,v in acts.items()))
z=np.load('lod1.npz'); o=[x for x in ob if x.name.startswith('Hare_LOD1')][0]
for name,n,loop in R['clips']:
    name=str(name); act=acts.get(name)
    if act is None: print('VERIFY clip',name,'MISSING'); continue
    rig.animation_data.action=act
    if act.slots: rig.animation_data.action_slot=act.slots[0]
    f0=act.frame_range[0]; w=0; jm=0
    for f in (0,int(n)//3,int(n)*2//3,int(n)):
        bpy.context.scene.frame_set(int(round(f0+f))); e=o.evaluated_get(dg()); em=e.to_mesh(); V=np.array([list(e.matrix_world@v.co) for v in em.vertices])*100@M; e.to_mesh_clear(); G,Q=fk(C[name+'_L'][f],C[name+'_t'][f]); K=np.einsum('vb,bij->vij',z['W'],G); T=np.einsum('vb,bi->vi',z['W'],Q-np.einsum('bij,bj->bi',G,J)); P=np.einsum('vij,vj->vi',K,z['V'])+T; w=max(w,np.linalg.norm(V-P,axis=1).max()); q=np.array([list(rig.matrix_world@rig.pose.bones[b].head) for b in names])*100@M; jm=max(jm,np.linalg.norm(q-Q,axis=1).max())
    print(f'VERIFY clip {name:11s} {act.frame_range[1]-act.frame_range[0]:.0f} of {n} frames, skin off {w:.3f} cm, joints off {jm:.3f} cm')
