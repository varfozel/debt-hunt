"""Blender (background): all stored clips of one person -> FBX with one take per clip, no mesh, and his part of clips.json.
  $BLENDER -b -P export.py -- d1 E:/bratgame/deliver/people/clips [CLIP,CLIP]
  $BLENDER -b -P export.py -- arms1 E:/bratgame/deliver/people/clips       the first-person clips, file Arms_1_clips.fbx
Loops get one frame more than the generator makes (the last equals the first). Hips, Pack and, for the arms, the two shoulders also have location keys."""
import sys,os,json,ctypes
if os.name=='nt': k=ctypes.windll.kernel32; k.GetCurrentProcess.restype=ctypes.c_void_p; k.SetPriorityClass.argtypes=[ctypes.c_void_p,ctypes.c_uint32]; k.SetPriorityClass(k.GetCurrentProcess(),0x40)
import bpy,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,os.path.join(HERE,'..','rig')); import rig
a=sys.argv[sys.argv.index('--')+1:]; arms=a[0].startswith('arms'); cid='d'+a[0][4:] if arms else a[0]; out=a[1]; only=a[2].split(',') if len(a)>2 else None
NAME={'d1':'Debtor_1','d2':'Debtor_2','d3':'Debtor_3','d4':'Debtor_4','col':'Collector'}[cid]; NAME=NAME.replace('Debtor','Arms') if arms else NAME
LIST=json.load(open(os.path.join(HERE,'clips_list.json')))['arms' if arms else 'collector' if cid=='col' else 'debtor']; LIST=[c for c in LIST if only is None or c in only]
SIDES=('Left','Right'); rig.clean(); arm=rig.armature(cid); B=rig.rest(arm); info=[]
def location(act,bone,v):
    """v (n,3): offset in the rest axes of the parent"""
    v=np.asarray(v,float)@B[bone]; n=len(v); cb=act.layers[0].strips[0].channelbag(act.slots[0])
    for i in range(3):
        f=cb.fcurves.new('pose.bones["%s"].location'%bone,index=i); f.keyframe_points.add(n); co=np.empty(2*n,np.float32); co[::2]=np.arange(n); co[1::2]=v[:,i]; f.keyframe_points.foreach_set('co',co); f.keyframe_points.foreach_set('interpolation',np.full(n,1,np.int32)); f.update()
def save(path):
    """the settings of rig.export; keys that say nothing new are left out (0.001 of the size of a movement), or a file has 20 MB"""
    for o in bpy.data.objects: o.select_set(o==arm)
    bpy.context.view_layer.objects.active=arm; bpy.context.scene.render.fps=rig.FPS
    bpy.ops.export_scene.fbx(filepath=path,use_selection=True,object_types={'ARMATURE','MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=False,use_mesh_modifiers=False,mesh_smooth_type='OFF',use_tspace=False,add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',use_armature_deform_only=False,armature_nodetype='NULL',bake_anim=True,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=True,bake_anim_force_startend_keying=True,bake_anim_step=1.0,bake_anim_simplify_factor=float(os.environ.get('SIMPLE','0.1')),path_mode='STRIP',embed_textures=False)
for c in LIST:
    p=os.path.join(HERE,'data',cid,c+'.npz')
    if not os.path.exists(p): print('MISSING',NAME,c); continue
    z=np.load(p); m=json.loads(str(z['meta'])); L,h,pk=z['L'].astype(float),z['hips'],z['pack']; loop=bool(m.get('loop')); i=np.append(np.arange(len(L)),0) if loop else np.arange(len(L)); L,h,pk=L[i],h[i],pk[i]
    u,_,v=np.linalg.svd(L); L=u@v      # clean rotations after the 32 bit file
    act=rig.clip(arm,c,{b:L[:,j] for j,b in enumerate(rig.NAMES)},h); location(act,'Pack',pk)
    if arms:
        s=z['slide'][i] if 'slide' in z.files else np.zeros((len(i),2,3))
        for j,k in enumerate(SIDES): location(act,k+'Shoulder',s[:,j])
    e=dict(name=c,first=0,last=len(i)-1,loop=loop,speed=round(float(m.get('climb',m.get('speed',0.)) or 0.),3),mask=m.get('mask','full'))
    if m.get('strides'): e['strides']=m['strides']
    for q in('contactL','contactR','steps','hands','release','hit','rung','ladder','turn','lands','touch','taps','rail','ahead','over','runfrom','runto','knocks','door','take','weigh','pocket','turnfrom','turntime','side','movefrom'):
        if q in m: e[q]=m[q]
    info.append(e)
os.makedirs(out,exist_ok=True); f=os.path.join(out,NAME+'_clips.fbx'); save(f); json.dump(dict(file=NAME+'_clips.fbx',clips=info),open(os.path.join(HERE,'data',NAME+'.json'),'w')); print('FBX',f,os.path.getsize(f)//1024,'KB',len(info),'clips')
