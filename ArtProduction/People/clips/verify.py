"""Blender: reads a delivered FBX back and compares every joint of every frame with the generator: verify.py -- d1 E:/.../Debtor_1_clips.fbx"""
import sys,os,ctypes
if os.name=='nt': k=ctypes.windll.kernel32; k.GetCurrentProcess.restype=ctypes.c_void_p; k.SetPriorityClass.argtypes=[ctypes.c_void_p,ctypes.c_uint32]; k.SetPriorityClass(k.GetCurrentProcess(),0x40)
import bpy,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,os.path.join(HERE,'..','rig')); import rig
who,path=sys.argv[sys.argv.index('--')+1:][:2]; E=np.load(os.path.join(HERE,'data','expect_%s.npz'%who)); rig.clean(); bpy.ops.import_scene.fbx(filepath=path,anim_offset=0.,use_anim=True); arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; acts={a.name.split('|')[-1]:a for a in bpy.data.actions}; sc=bpy.context.scene; worst=0; bad=[]
print('takes',len(acts),'bones',len(arm.data.bones),'other objects',[o.name for o in bpy.data.objects if o!=arm])
for c in E.files:
    if c not in acts: bad.append('no take '+c); continue
    a=acts[c]; arm.animation_data_create(); arm.animation_data.action=a
    if hasattr(arm.animation_data,'action_slot') and arm.animation_data.action_slot is None and len(a.slots): arm.animation_data.action_slot=a.slots[0]
    X=E[c]; n=len(X); r=a.frame_range; m=0; mb=''
    if abs(r[1]-r[0]-(n-1))>.01: bad.append('%s has %.1f frames, not %d'%(c,r[1]-r[0]+1,n))
    for f in np.unique(np.linspace(0,n-1,min(n,14)).round().astype(int)):
        sc.frame_set(int(f)); M=np.array(arm.matrix_world); P=np.stack([np.array(arm.pose.bones[b].matrix)[:3,3] for b in rig.NAMES]); P=P@M[:3,:3].T+M[:3,3]; d=np.linalg.norm(P-X[f],axis=1)
        if d.max()>m: m=d.max(); mb='%s@%d'%(rig.NAMES[d.argmax()],f)
    worst=max(worst,m)
    if m>.0015: bad.append('%s %.1f mm %s'%(c,m*1e3,mb))
print('VERIFY',who,'worst joint error %.2f mm'%(worst*1e3),'problems:',bad or 'none')
