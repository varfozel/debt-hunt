import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import bpy,sys,numpy as np
R=(DH_PROJECT + '/Assets/ZNS3D/FREE_VEGETATION_PACK/MODELS/')
out={}
for k in (1,2,3):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=R+'Rock_%d.fbx'%k)
    for o in bpy.data.objects:
        print('OBJ',k,o.name,o.type,'loc',np.round(o.matrix_world.translation,3),'rot',np.round(np.degrees(o.matrix_world.to_euler()),1),'scale',np.round(o.matrix_world.to_scale(),4),'parent',o.parent)
        if o.type!='MESH': continue
        m=o.data; m.calc_loop_triangles(); n=len(m.loops)
        co=np.empty(len(m.vertices)*3,np.float32); m.vertices.foreach_get('co',co); co=co.reshape(-1,3)
        print('   local',np.round(co.min(0),3),np.round(co.max(0),3),'tris',len(m.loop_triangles),'uv layers',[l.name for l in m.uv_layers],'mats',[x.name for x in m.materials])
        vi=np.empty(n,int); m.loops.foreach_get('vertex_index',vi); uv=np.empty(n*2,np.float32); m.uv_layers[0].data.foreach_get('uv',uv); uv=uv.reshape(-1,2)
        nr=np.empty(n*3,np.float32); m.corner_normals.foreach_get('vector',nr); nr=nr.reshape(-1,3)
        t=np.empty(len(m.loop_triangles)*3,int); m.loop_triangles.foreach_get('loops',t); t=t.reshape(-1,3)
        out['p%d'%k]=co[vi][t]; out['n%d'%k]=nr[t]; out['u%d'%k]=uv[t]; out['m%d'%k]=np.array(o.matrix_world)
        a=co[vi][t]; ar=np.linalg.norm(np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0]),axis=1).sum()/2; w=uv[t]; ua=np.abs(np.cross(w[:,1]-w[:,0],w[:,2]-w[:,0])).sum()/2
        print('   area',ar,'uv area',ua,'uv',uv.min(0),uv.max(0))
np.savez((DH_WORK + '/work/picture_lab/rock/rocks.npz'),**out)
