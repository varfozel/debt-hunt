"""Shared skeleton of the five people for Blender 5.2: build the armature, write clips, export FBX for Unity.
  import sys; sys.path.insert(0,'E:/bratgame/people/rig'); import rig
  arm,man=rig.build('d1')                      armature 'Rig' in the rest pose (arms 63 degrees down) and a skinned preview mannequin
  rig.clip(arm,'Walk',rot,hips,fps=30)         rot: {bone: (frames,3,3)} rotation of the bone relative to its parent, written in the REST pose's world axes
                                               (identity = rest); hips: (frames,3) movement of the hips away from the rest position, metres
  rig.export(path,[arm],clips=True)            FBX with one take per action, no mesh; rig.export(path,[arm,mesh],clips=False) for a model
Forward kinematics outside Blender: E:/bratgame/people/lib/skel.py fk() uses the same convention."""
import bpy,json,os,numpy as np
from mathutils import Matrix,Vector
R=os.path.dirname(os.path.abspath(__file__)); D=json.load(open(os.path.join(R,'skeleton.json'))); NAMES=D['names']; PAR=dict(zip(NAMES,D['parents'])); DEF=dict(zip(NAMES,D['deform'])); FPS=30
def clean():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o,do_unlink=True)
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    bpy.context.scene.render.fps=FPS; bpy.context.scene.unit_settings.scale_length=1
def armature(cid,name='Rig'):
    p=D['people'][cid]; a=bpy.data.armatures.new(name); o=bpy.data.objects.new(name,a); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active=o; bpy.ops.object.mode_set(mode='EDIT')
    for n in NAMES:
        e=a.edit_bones.new(n); h,t=Vector(p['head'][n]),Vector(p['tail'][n]); e.head=h; e.tail=t if (t-h).length>.004 else h+Vector(np.array(p['matrix'][n])[:,1])*.02; e.align_roll(Vector(np.array(p['matrix'][n])[:,2])); e.use_deform=DEF[n]; e.use_connect=False
        if PAR[n]: e.parent=a.edit_bones[PAR[n]]
    bpy.ops.object.mode_set(mode='OBJECT')
    for b in o.pose.bones: b.rotation_mode='QUATERNION'
    o['person']=cid; return o
def skin(o,arm,W,names=NAMES):
    """W (verts, bones): keeps the four largest, normalised"""
    W=np.asarray(W,float).copy(); k=np.argsort(-W,1)[:,4:]; np.put_along_axis(W,k,0,1); W/=W.sum(1,keepdims=True)
    for j,n in enumerate(names):
        i=np.nonzero(W[:,j]>1e-4)[0]
        if not len(i): continue
        g=o.vertex_groups.new(name=n)
        for w in np.unique(np.round(W[i,j],4)): g.add(i[np.round(W[i,j],4)==w].tolist(),float(w),'REPLACE')
    m=o.modifiers.new('Armature','ARMATURE'); m.object=arm; o.parent=arm
def build(cid,mannequin=True):
    arm=armature(cid); 
    if not mannequin: return arm,None
    z=np.load(os.path.join(R,cid+'_mannequin.npz')); me=bpy.data.meshes.new('mannequin'); me.from_pydata(z['V'].tolist(),[],z['F'].tolist()); me.polygons.foreach_set('use_smooth',np.ones(len(me.polygons),bool)); o=bpy.data.objects.new('mannequin',me); bpy.context.scene.collection.objects.link(o); skin(o,arm,z['W']); return arm,o
def rest(arm): return {b.name:np.array(b.matrix_local.to_3x3()) for b in arm.data.bones}
def quats(M):
    """(n,3,3) -> (n,4) w,x,y,z without sign jumps"""
    q=np.array([Matrix(m).to_quaternion() for m in M]); s=np.sign((q[1:]*q[:-1]).sum(1)); s[s==0]=1; q[1:]*=np.cumprod(s)[:,None]; return q
def clip(arm,name,rot,hips=None,fps=FPS,start=0):
    """one action; every bone gets rotation keys so that no pose leaks from another clip"""
    B=rest(arm); n=max(len(np.asarray(v)) for v in rot.values()) if rot else len(hips); a=bpy.data.actions.new(name); a.use_fake_user=True; sl=a.slots.new(id_type='OBJECT',name=arm.name); st=a.layers.new('L').strips.new(type='KEYFRAME'); cb=st.channelbag(sl,ensure=True); fr=np.arange(n)+start
    def curve(path,i,v):
        f=cb.fcurves.new(path,index=i); f.keyframe_points.add(n); co=np.empty(2*n,np.float32); co[::2]=fr; co[1::2]=v; f.keyframe_points.foreach_set('co',co); f.keyframe_points.foreach_set('interpolation',np.full(n,1,np.int32)); f.update()
    for b in NAMES:
        L=np.asarray(rot[b],float) if b in rot else np.broadcast_to(np.eye(3),(n,3,3)); q=quats(B[b].T@L@B[b]); p=f'pose.bones["{b}"].rotation_quaternion'
        for i in range(4): curve(p,i,q[:,i])
    H=np.zeros((n,3)) if hips is None else np.asarray(hips,float); H=H@B['Hips']
    for i in range(3): curve('pose.bones["Hips"].location',i,H[:,i])
    a.frame_range=(start,start+n-1); a.use_frame_range=True; arm.animation_data_create(); arm.animation_data.action=a; arm.animation_data.action_slot=sl; return a
def export(path,objs,clips=True):
    for o in bpy.data.objects: o.select_set(o in objs)
    bpy.context.view_layer.objects.active=objs[0]; bpy.context.scene.render.fps=FPS
    bpy.ops.export_scene.fbx(filepath=path,use_selection=True,object_types={'ARMATURE','MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=False,use_mesh_modifiers=False,mesh_smooth_type='OFF',use_tspace=False,add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',use_armature_deform_only=False,armature_nodetype='NULL',bake_anim=clips,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=clips,bake_anim_force_startend_keying=True,bake_anim_step=1.0,bake_anim_simplify_factor=0.0,path_mode='STRIP',embed_textures=False)
