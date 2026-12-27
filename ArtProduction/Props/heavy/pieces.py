import os as _os; DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import bpy,sys,glob
import numpy as np
L=(DH_LIBRARY + "/polyhaven/models/")
a=sys.argv[sys.argv.index("--")+1:]
for w in a:
    name,_,low=w.partition(":"); low=float(low or -9)
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=glob.glob(L+name+"/*.gltf")[0])
    for o in [o for o in bpy.data.objects if o.type=="MESH"]:
        me=o.data; M=np.array(o.matrix_world); v=np.empty(len(me.vertices)*3); me.vertices.foreach_get("co",v); v=v.reshape(-1,3)@M[:3,:3].T+M[:3,3]; v=v[:,[0,2,1]]
        me.calc_loop_triangles(); T=np.array([t.vertices[:] for t in me.loop_triangles]); key=np.unique(np.round(v,4),axis=0,return_inverse=True)[1].ravel(); K=key[T]; lab=np.arange(key.max()+1)
        while 1:
            m=lab[K].min(1); new=lab.copy()
            for i in range(3): np.minimum.at(new,K[:,i],m)
            if (new==lab).all(): break
            lab=new
        p=lab[K[:,0]]; ids,c=np.unique(p,return_counts=True); print("==",o.name,len(T),"tri",len(ids),"pieces")
        for i in ids[np.argsort(-c)][:90]:
            q=v[T[p==i]].reshape(-1,3); lo,hi=q.min(0),q.max(0)
            if hi[1]>low: print(int((p==i).sum()),"lo",lo.round(2).tolist(),"hi",hi.round(2).tolist())
