# blender -b -P torchprop.py : the torch of the game (kit model) -> data/torch_arms.npz, origin in the glass, +Z the beam, +Y the top. Only for my pictures.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import bpy,numpy as np
A=(DH_PROJECT + '/Assets/Art/Production/'); bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=A+'Atlas/DH_FLASHLIGHT_BODY/DH_FLASHLIGHT_BODY_V01.fbx'); V=[];N=[];U=[];F=[];n=0
for o in bpy.context.scene.objects:
    if o.type!='MESH': continue
    m=o.data; m.calc_loop_triangles(); M=np.array(o.matrix_world); nr=np.linalg.inv(M[:3,:3]).T; uv=m.uv_layers.active.data; cn=m.corner_normals
    for t in m.loop_triangles:
        for l,v in zip(t.loops,t.vertices): V.append(M[:3,:3]@np.array(m.vertices[v].co)+M[:3,3]); q=nr@np.array(cn[l].vector); N.append(q/np.linalg.norm(q)); U.append(tuple(uv[l].uv))
        F.append((n,n+1,n+2)); n+=3
    print('PART',o.name,len(m.loop_triangles),[x.name for x in m.materials])
V=np.array(V);N=np.array(N); lo,hi=V.min(0),V.max(0); print('BOX',lo.round(4),hi.round(4)); ax=int((hi-lo).argmax()); c=(lo+hi)/2; r=np.linalg.norm(np.delete(V-c,ax,1),axis=1); a=r[V[:,ax]>hi[ax]-.03].max(); b=r[V[:,ax]<lo[ax]+.03].max(); s=1 if a>b else -1; print('AXIS',ax,'wide end',s,a.round(4),b.round(4))
z=np.zeros(3); z[ax]=s; y=np.array([0,0,1.]) if ax!=2 else np.array([0,1.,0]); x=np.cross(y,z); R=np.stack([x,y,z]); o=c.copy(); o[ax]=hi[ax] if s>0 else lo[ax]; V=(V-o)@R.T; N=N@R.T
F=np.array(F); np.savez((DH_WORK + '/people/data/torch_arms.npz'),V0=V.astype(np.float32),N0=N.astype(np.float32),UV0=np.array(U,np.float32),F0=F,M0=np.zeros(len(F),int),W0=np.ones((len(V),1),np.float32),bones=np.array(['Hand_L'])); print('SAVED',len(F))
