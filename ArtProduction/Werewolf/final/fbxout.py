# data/fbx.npz + clips/*.npz -> DH_Werewolf.fbx (Blender). fbxout.py -- OUT.fbx [clip,clip,..|all|none]
# The scene is built in the axes of the FBX itself (y up, faces +z), so no node carries a turn or a scale: Unity gets identity transforms in metres.
import bpy,bmesh,sys,os,json,glob,time,numpy as np
from mathutils import Vector,Matrix
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE]
import rigkit
C=np.array([[1.,0,0],[0,0,1],[0,-1,0]])                # final space (z up, faces -y) -> FBX (y up, faces +z)
ORDER=['Alert','AttackLunge','AttackSwipe','BackOff','Death','DoorBash','EatBait','HitReact','Howl','Idle','IdleSniff','Prowl','Retreat','Run','Search','Sleep','Stare','StunRecover','StunnedLoop','TurnLeft90','TurnRight90','WakeUp','Walk']
# two materials = the same triangles twice: outer hair first for the closed core, inner hair first for the soft fringe. So the file needs no extra script in Unity.
MAT={'Body':('M_Wolf_Body',),'Fur':('M_Wolf_FurCore','M_Wolf_FurFringe'),'Locks':('M_Wolf_LocksCore','M_Wolf_LocksFringe'),'Eyes':('M_Wolf_Eye',),'EyeGlow':('M_Wolf_EyeGlow',)}
class Op:
    def report(s,k,m): print('fbx',k,m)
def armature(name='DH_Werewolf_Rig'):
    R=rigkit.Rig(); a=bpy.data.armatures.new(name); o=bpy.data.objects.new(name,a); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active=o; bpy.ops.object.mode_set(mode='EDIT'); E=[]
    for i,n in enumerate(R.names): b=a.edit_bones.new(n); b.head=Vector(C@R.head[i]); b.tail=Vector(C@R.tail[i]); b.align_roll(Vector(C@R.R[i][:,2])); b.use_connect=False; E.append(b)
    for i,n in enumerate(R.names):
        if R.par[i]>=0: E[i].parent=E[R.par[i]]
    bpy.ops.object.mode_set(mode='OBJECT'); X=np.eye(4); X[:3,:3]=C; err=max(np.abs(np.array(a.bones[n].matrix_local)-X@R.rest[i]).max() for i,n in enumerate(R.names)); print('rest pose against the numbers: %.6f'%err); assert err<1e-4
    for p in o.pose.bones: p.rotation_mode='QUATERNION'
    return o,R
def bare(x,v,t,I=None,W=None):
    me=bpy.data.meshes.new(x); me.vertices.add(len(v)); me.vertices.foreach_set('co',v.astype(np.float32).ravel())
    if I is not None:          # bone weights on the bare points, before there are any faces: many times faster than one group after the other
        me.update(); bm=bmesh.new(); bm.from_mesh(me); dl=bm.verts.layers.deform.verify()
        for q,i,w in zip(bm.verts,I.tolist(),W.tolist()):
            d=q[dl]
            for a,b in zip(i,w):
                if b>0: d[a]=b
        bm.to_mesh(me); bm.free(); assert len(me.vertices)==len(v)
    me.loops.add(len(t)*3); me.loops.foreach_set('vertex_index',t.ravel().astype(np.int32)); me.polygons.add(len(t)); me.polygons.foreach_set('loop_start',np.arange(0,len(t)*3,3,dtype=np.int32)); me.polygons.foreach_set('loop_total',np.full(len(t),3,np.int32)); me.update(calc_edges=True); return me
def free_normals(me,n,x):      # as plain vectors: the packed form turns normals of very thin triangles into nothing
    a=me.attributes.new('custom_normal','FLOAT_VECTOR','POINT'); a.data.foreach_set('vector',n.astype(np.float32).ravel()); me.update(); q=np.empty(len(me.loops)*3,np.float32); me.corner_normals.foreach_get('vector',q); lv=np.empty(len(me.loops),np.int32); me.loops.foreach_get('vertex_index',lv); e=np.abs(q.reshape(-1,3)-n[lv]).max()
    if not e<1e-3: me.attributes.remove(me.attributes['custom_normal']); me.normals_split_custom_set_from_vertices(n); me.corner_normals.foreach_get('vector',q); e=np.abs(q.reshape(-1,3)-n[lv]).max(); print('  !!',x,'packed normals, off by %.4f'%e)
def mesh(g,x,names,shapes,arm):
    v=g[x+'_v']@C.T; n=g[x+'_n']@C.T; t=g[x+'_t']; q=bare('test',v,t); n0=len(q.polygons); q.validate(clean_customdata=False); bad=n0-len(q.polygons); bpy.data.meshes.remove(q); assert not bad,'%s: %d broken or double faces'%(x,bad)
    ms=MAT[x.split('_')[0]]; mi=np.zeros(len(t),np.int32)
    if len(ms)==2: k=np.argsort(g[x+'_c'][t][:,:,0].mean(1),kind='stable'); mi=np.repeat([0,1],len(t)); t=np.concatenate([t[k[::-1]],t[k]])
    w=np.round(g[x+'_W'].astype(float),4); w/=np.maximum(w.sum(1,keepdims=True),1e-9); me=bare(x,v,t,g[x+'_I'].astype(int),w)
    lv=np.empty(len(me.loops),np.int32); me.loops.foreach_get('vertex_index',lv)
    for k in('uv0','uv1'):
        if x+'_'+k in g.files: u=me.uv_layers.new(name=k,do_init=False); u.data.foreach_set('uv',g[x+'_'+k][lv].astype(np.float32).ravel())
    if x+'_c' in g.files: c=me.color_attributes.new(name='Col',type='FLOAT_COLOR',domain='POINT'); c.data.foreach_set('color',g[x+'_c'].astype(np.float32).ravel())
    me.polygons.foreach_set('use_smooth',np.ones(len(me.polygons),bool)); free_normals(me,n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9),x); [me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m)) for m in ms]; me.polygons.foreach_set('material_index',mi); o=bpy.data.objects.new(x,me); bpy.context.scene.collection.objects.link(o)
    [o.vertex_groups.new(name=q) for q in names]; assert [q.name for q in o.vertex_groups]==list(names)
    o.parent=arm; mo=o.modifiers.new('Armature','ARMATURE'); mo.object=arm; mo.show_viewport=False; ns=0
    if any(x+'_S_'+s in g.files for s in shapes):
        o.shape_key_add(name='Basis')
        for s in shapes:
            if x+'_S_'+s in g.files: kb=o.shape_key_add(name=s,from_mix=False); kb.data.foreach_set('co',(v+g[x+'_S_'+s]@C.T).astype(np.float32).ravel()); kb.value=0; ns+=1
    print('  %-12s %6d triangles %6d points %d face shapes'%(x,len(me.polygons),len(v),ns)); return o
def action(R,f):
    from bpy_extras import anim_utils
    c=np.load(f,allow_pickle=True); name=os.path.basename(f)[:-4]; meta=json.loads(str(c['meta'])); q,p=c['q'].astype(float),c['p'].astype(float); assert list(c['names'].astype(str))==R.names,name+': other bones'
    if meta['loop']: q=np.concatenate([q,q[:1]]); p=np.concatenate([p,p[:1]])          # the closing frame, the same as the first
    q=q/np.linalg.norm(q,axis=-1,keepdims=True)
    for i in range(1,len(q)): s=np.where((q[i]*q[i-1]).sum(-1)<0,-1.,1.); q[i]*=s[:,None]
    F=len(q); fr=np.arange(F,dtype=np.float32); a=bpy.data.actions.new(name); a.use_fake_user=True; sl=a.slots.new(id_type='OBJECT',name='DH_Werewolf_Rig'); cb=anim_utils.action_ensure_channelbag_for_slot(a,sl)
    def curve(path,i,y): fc=cb.fcurves.new(path,index=i); fc.keyframe_points.add(F); fc.keyframe_points.foreach_set('co',np.c_[fr,y].astype(np.float32).ravel()); fc.keyframe_points.foreach_set('interpolation',np.ones(F,np.int32)); fc.update()
    for b,n in enumerate(R.names):
        for i in range(4): curve('pose.bones["%s"].rotation_quaternion'%n,i,q[:,b,i])
        if np.abs(p[:,b]).max()>1e-6:
            for i in range(3): curve('pose.bones["%s"].location'%n,i,p[:,b,i])
    return name,F-1,meta
if __name__=='__main__':
    t0=time.time(); A=sys.argv[sys.argv.index('--')+1:]; out=A[0]; want=A[1] if len(A)>1 else 'all'; bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene; s.render.fps=30; s.render.fps_base=1; s.unit_settings.system='METRIC'; s.unit_settings.scale_length=1; arm,R=armature(); g=np.load(HERE+'data/fbx.npz'); names=[str(x) for x in g['names']]; assert names==R.names; shapes=[str(x) for x in g['shapes']]
    for x in [y[:-2] for y in g.files if y.endswith('_t')]: mesh(g,x,names,shapes,arm)
    print('meshes %.0fs'%(time.time()-t0)); T={}
    if want!='none':
        for n in (ORDER if want=='all' else want.split(',')):
            f=HERE+'clips/%s.npz'%n
            if not os.path.exists(f): print('  !! clip missing:',n); continue
            nm,F,meta=action(R,f); T[nm]=dict(frames=F,seconds=round(F/30,4),loop=meta['loop'],speed=meta.get('speed',0),events=meta.get('events',{}),events_s=meta.get('events_s',{}),note=meta.get('note',''))
        arm.animation_data_create(); print('clips',len(T),'%.0fs'%(time.time()-t0))
    s.frame_set(0); bpy.context.view_layer.update(); from io_scene_fbx import export_fbx_bin as E
    one=E.fbx_animations_do; E.fbx_animations_do=lambda sd,*a,**k:one(sd._replace(data_deformers_shape={}),*a,**k)          # no curves for the face shapes: a constant zero in every clip would overrule the game's code
    r=E.save(Op(),bpy.context,filepath=out,use_selection=False,global_matrix=Matrix.Identity(4),axis_up='Y',axis_forward='-Z',apply_unit_scale=True,global_scale=1.0,apply_scale_options='FBX_SCALE_ALL',object_types={'ARMATURE','MESH'},use_mesh_modifiers=False,mesh_smooth_type='OFF',use_tspace=False,use_armature_deform_only=False,bake_anim=bool(T),bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=True,bake_anim_step=1.0,bake_anim_simplify_factor=.001,bake_anim_force_startend_keying=True,add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',path_mode='STRIP',use_mesh_edges=False,embed_textures=False,use_custom_props=False,bake_space_transform=False,armature_nodetype='NULL',colors_type='LINEAR',prioritize_active_color=False)
    json.dump(T,open(out.replace('.fbx','_clips.json'),'w'),indent=1); print(r,'%.1f MB'%(os.path.getsize(out)/1e6),'%.0fs'%(time.time()-t0))
