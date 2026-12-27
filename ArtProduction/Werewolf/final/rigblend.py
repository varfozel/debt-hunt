# Blender file with the skeleton and a light bound body for animators. rigblend.py -> rig/DH_Werewolf_rig.blend ; also used by the FBX export
import bpy,sys,os,json,numpy as np
from mathutils import Vector,Matrix
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE]
import rigkit
def armature(name='DH_Werewolf_Rig'):
    R=rigkit.Rig(); a=bpy.data.armatures.new(name); o=bpy.data.objects.new(name,a); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active=o; bpy.ops.object.mode_set(mode='EDIT'); E=[]
    for i,n in enumerate(R.names): b=a.edit_bones.new(n); b.head=Vector(R.head[i]); b.tail=Vector(R.tail[i]); b.align_roll(Vector(R.R[i][:,2])); b.use_connect=False; E.append(b)
    for i,n in enumerate(R.names):
        if R.par[i]>=0: E[i].parent=E[R.par[i]]
    bpy.ops.object.mode_set(mode='OBJECT'); err=max(abs(np.array(a.bones[n].matrix_local)-R.rest[i]).max() for i,n in enumerate(R.names)); print('rest pose against the numbers: %.6f'%err); a.display_type='STICK'; o.show_in_front=True
    for p in o.pose.bones: p.rotation_mode='QUATERNION'
    return o,R
def bind(me_name,v,t,n,I,W,names,arm,col=(.05,.048,.048)):
    me=bpy.data.meshes.new(me_name); me.from_pydata(np.asarray(v).tolist(),[],np.asarray(t).tolist()); me.update(); me.shade_smooth(); m=bpy.data.materials.new(me_name); m.diffuse_color=(*col,1); me.materials.append(m); o=bpy.data.objects.new(me_name,me); bpy.context.scene.collection.objects.link(o); g=[o.vertex_groups.new(name=x) for x in names]; r=np.repeat(np.arange(len(v)),4); i=I.ravel(); w=W.ravel().astype(float)
    for b in np.unique(i[w>0]):
        k=(i==b)&(w>0); q=np.round(w[k],3)
        for x in np.unique(q): g[b].add(r[k][q==x].tolist(),float(x),'REPLACE')
    o.parent=arm; mo=o.modifiers.new('Armature','ARMATURE'); mo.object=arm; return o
if __name__=='__main__':
    bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene; s.render.fps=30; s.unit_settings.system='METRIC'; arm,R=armature(); z=np.load(HERE+'data/rigmesh.npz'); bind('Body_preview',z['v'],z['t'],None,z['I'],z['W'],R.names,arm); bind('Eyes_preview',z['ev'],z['et'],None,z['eI'],z['eW'],R.names,arm,(.9,.5,.05)); bpy.ops.wm.save_as_mainfile(filepath=HERE+'rig/DH_Werewolf_rig.blend'); print('saved',len(R.names),'bones')
