# export.py -- OUT.fbx [OUT.blend]   (Blender) armature, three skinned levels and all clips -> one FBX, 1 unit = 1 m, the hare faces -Y here = +Z in Unity
import bpy,sys,os,numpy as np
from mathutils import Matrix,Vector
a=sys.argv[sys.argv.index('--')+1:]; out=os.path.abspath(a[0]); CM=.01; M=np.diag([1.,-1.,1.])
for o in list(bpy.data.objects): bpy.data.objects.remove(o,do_unlink=True)
sc=bpy.context.scene; sc.render.fps=60; sc.unit_settings.system='METRIC'; sc.unit_settings.scale_length=1.
R=np.load('rig.npz'); names=[str(n) for n in R['names']]; par=R['parent']; b3=lambda p:Vector((M@np.asarray(p,float)*CM).tolist()); d3=lambda v:Vector((M@np.asarray(v,float)).tolist())
arm=bpy.data.armatures.new('HareRig'); rig=bpy.data.objects.new('Rig',arm); sc.collection.objects.link(rig); bpy.context.view_layer.objects.active=rig; rig.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); E=[]
for i,n in enumerate(names):
    e=arm.edit_bones.new(n); e.head=b3(R['J'][i]); e.tail=b3(R['JT'][i]); e.align_roll(d3(R['Z'][i])); e.use_connect=False
    if par[i]>=0: e.parent=E[par[i]]
    E.append(e)
bpy.ops.object.mode_set(mode='OBJECT'); assert [b.name for b in arm.bones]==names or set(b.name for b in arm.bones)==set(names)
RB=np.array([np.array(arm.bones[n].matrix_local.to_3x3()) for n in names])
mat=bpy.data.materials.new('Hare'); tris=[]
for l in range(3):
    z=np.load(f'lod{l}.npz'); V=z['V']@M*CM; N=z['N']@M; F=z['T'].copy(); UV=z['UV']; W=z['W']; g=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); s=(g*N[F].mean(1)).sum(1)<0; F[s]=F[s][:,::-1]
    me=bpy.data.meshes.new(f'Hare_LOD{l}'); me.from_pydata(V.tolist(),[],F.tolist()); me.polygons.foreach_set('use_smooth',np.ones(len(F),bool)); u=me.uv_layers.new(name='UVMap'); li=np.empty(len(me.loops),np.int32); me.loops.foreach_get('vertex_index',li); u.data.foreach_set('uv',UV[li].astype(np.float32).ravel()); assert len(me.polygons)==len(F),(l,len(me.polygons),len(F))
    me.normals_split_custom_set_from_vertices((N/np.linalg.norm(N,axis=1,keepdims=True)).tolist()); me.materials.append(mat); o=bpy.data.objects.new(f'Hare_LOD{l}',me); sc.collection.objects.link(o); o.parent=rig
    for i,n in enumerate(names):
        k=np.where(W[:,i]>1e-4)[0]
        if len(k):
            vg=o.vertex_groups.new(name=n)
            for w in np.unique(np.round(W[k,i],4)): vg.add(k[np.round(W[k,i],4)==w].tolist(),float(w),'REPLACE')
    md=o.modifiers.new('Rig','ARMATURE'); md.object=rig; o.select_set(True); tris.append(len(F))
print('EXPORT tris',tris,'bones',len(names))
# --- clips -----------------------------------------------------------------------------------------------------------------------
def quats(A):
    """(n,3,3) -> (n,4) wxyz without sign jumps"""
    q=np.array([np.array(Matrix(m.tolist()).to_quaternion()) for m in A])
    for i in range(1,len(q)):
        if q[i]@q[i-1]<0: q[i]=-q[i]
    return q
C=np.load('clips.npz'); moved=np.zeros(len(names),bool)
for c in R['clips']: moved|=np.abs(C[c[0]+'_t']).max((0,2))>1e-5
print('EXPORT bones that also move',[names[i] for i in np.where(moved)[0]]); rig.animation_data_create(); acts=[]
for pb in rig.pose.bones: pb.rotation_mode='QUATERNION'
for name,n,loop in R['clips']:
    name=str(name); L=C[name+'_L']; t=C[name+'_t']; nf=len(L); act=bpy.data.actions.new(name); act.use_fake_user=True; sl=act.slots.new(id_type='OBJECT',name=rig.name); st=act.layers.new('L').strips.new(type='KEYFRAME'); cb=st.channelbag(sl,ensure=True); fr=np.arange(nf,dtype=float)
    for i,b in enumerate(names):
        B=RB[i].T@(M@L[:,i]@M)@RB[i]; ch=[('rotation_quaternion',k,v) for k,v in enumerate(quats(B).T)]
        if moved[i]: ch+=[('location',k,v) for k,v in enumerate(((t[:,i]@M*CM)@RB[i]).T)]
        for path,k,v in ch:
            f=cb.fcurves.new(f'pose.bones["{b}"].{path}',index=k); f.keyframe_points.add(nf); f.keyframe_points.foreach_set('co',np.stack([fr,v],1).ravel()); f.keyframe_points.foreach_set('interpolation',np.ones(nf,np.int32)); f.update()
    acts.append((act,sl))
rig.animation_data.action=acts[0][0]; rig.animation_data.action_slot=acts[0][1]; sc.frame_start=0; sc.frame_end=600; sc.frame_set(0)
# Nothing is ever scaled. Taking matrices apart gives 0.9999999, which Unity keeps as 129 useless curves in every clip: write exactly 1.
import io_scene_fbx.fbx_utils as fu
_tx=fu.ObjectWrapper.fbx_object_tx
def _exact(self,*q,**k): l,r,sca,m,mr=_tx(self,*q,**k); return l,r,Vector([round(x,4) for x in sca]),m,mr
fu.ObjectWrapper.fbx_object_tx=_exact
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=out,use_selection=True,object_types={'ARMATURE','MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=False,use_mesh_modifiers=False,mesh_smooth_type='OFF',use_tspace=False,add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',use_armature_deform_only=False,armature_nodetype='NULL',bake_anim=True,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=True,bake_anim_force_startend_keying=True,bake_anim_step=1.0,bake_anim_simplify_factor=0.0,path_mode='STRIP',embed_textures=False)
if len(a)>1: bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a[1]))
print('EXPORT done %.1f MB'%(os.path.getsize(out)/1e6))
