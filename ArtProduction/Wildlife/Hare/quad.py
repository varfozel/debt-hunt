# quad.py -- N1 N2 ..   (Blender) half.npz -> quads_N.npz : even quads, the open edge in the middle stays
import bpy,sys,numpy as np,time
a=sys.argv[sys.argv.index('--')+1:]; z=np.load('half.npz')
for n in a:
    n,seed=(n.split(':')+['0'])[:2]
    for o in list(bpy.data.objects): bpy.data.objects.remove(o,do_unlink=True)
    t=time.time(); me=bpy.data.meshes.new('h'); me.from_pydata((z['V']*10).tolist(),[],z['F'].tolist()); me.validate(); o=bpy.data.objects.new('h',me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active=o; o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT'); e=np.array([list(x.vertices) for x in me.edges]); c=np.array([list(v.co) for v in me.vertices]); pass
    r=bpy.ops.object.quadriflow_remesh(use_mesh_symmetry=False,use_preserve_sharp=False,use_preserve_boundary=True,smooth_normals=False,mode='FACES',target_faces=int(n),seed=int(seed)); me=o.data; V=np.array([list(v.co) for v in me.vertices])*.1; F=[list(p.vertices) for p in me.polygons]; k=[len(f) for f in F]; F=np.array([f if len(f)==4 else f+[f[-1]] for f in F]); np.savez(f'quads_{n}_{seed}.npz',V=V,F=F); print('QUAD',n,seed,r,len(V),len(F),'not quads',sum(x!=4 for x in k),'%.0f s'%(time.time()-t))
