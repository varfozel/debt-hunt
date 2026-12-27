# What is in the bilberry: parts, sizes, colours.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import bpy,sys,numpy as np
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=(DH_PROJECT + '/Assets/Art/Production/Atlas/DH_BILBERRY/DH_BILBERRY_V01.fbx'))
for o in bpy.data.objects:
    if o.type!='MESH': print('BERRY',o.name,o.type); continue
    m=o.data; print('BERRY',o.name,len(m.vertices),'v',len(m.polygons),'p','attributes',[(a.name,a.domain,a.data_type) for a in m.color_attributes],'uv',[u.name for u in m.uv_layers],'mats',[x.name if x else None for x in m.materials],'scale',list(o.scale),'rot',[round(x,3) for x in o.rotation_euler])
    P=np.array([v.co for v in m.vertices]); print('BERRY size',P.min(0).round(3),P.max(0).round(3))
    if m.color_attributes:
        a=m.color_attributes[0]; C=np.array([d.color for d in a.data]); print('BERRY colours min',C.min(0).round(3),'max',C.max(0).round(3)); u,n=np.unique(C.round(2),axis=0,return_counts=True)
        for i in np.argsort(-n)[:16]: print('BERRY   ',u[i],n[i])
