"""Blender: collapses mesh parts to given triangle counts, texture corners kept: dec.py in.npz out.npz"""
import bpy,sys,numpy as np
a=sys.argv[sys.argv.index('--')+1:]; z=np.load(a[0]); V,F,UV,I,G=z['V'],z['F'],z['UV'],z['I'],z['G']; o={}
for li,t in enumerate(z['targets']):
    me=bpy.data.meshes.new('m'); me.from_pydata(V.tolist(),[],F.tolist()); u=me.uv_layers.new(name='UVMap'); u.data.foreach_set('uv',UV.astype(np.float32).ravel()); me.polygons.foreach_set('material_index',I.astype(np.int32)); me.polygons.foreach_set('use_smooth',np.ones(len(F),bool))
    for k in range(int(I.max())+1): me.materials.append(bpy.data.materials.new(str(k)))
    ob=bpy.data.objects.new('m',me); bpy.context.scene.collection.objects.link(ob); g=ob.vertex_groups.new(name='g')
    for w in np.unique(np.round(G,2)): g.add(np.nonzero(np.round(G,2)==w)[0].tolist(),float(w),'REPLACE')
    m=ob.modifiers.new('d','DECIMATE'); m.decimate_type='COLLAPSE'; m.ratio=min(1.,float(t)/len(F)); m.vertex_group='g'; m.invert_vertex_group=True; m.vertex_group_factor=float(z['factor']); m.use_collapse_triangulate=True
    e=ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); n=len(e.vertices); X=np.empty(3*n,np.float32); e.vertices.foreach_get('co',X); e.calc_loop_triangles(); T=len(e.loop_triangles); f=np.empty(3*T,np.int32); l=np.empty(3*T,np.int32); mi=np.empty(T,np.int32); e.loop_triangles.foreach_get('vertices',f); e.loop_triangles.foreach_get('loops',l); e.loop_triangles.foreach_get('material_index',mi); q=np.empty(2*len(e.loops),np.float32); e.uv_layers[0].data.foreach_get('uv',q)
    o[f'V{li}'],o[f'F{li}'],o[f'UV{li}'],o[f'I{li}']=X.reshape(-1,3),f.reshape(-1,3),q.reshape(-1,2)[l].reshape(-1,3,2),mi; print('DEC',li,len(F),'->',T)
np.savez(a[1],**o)
