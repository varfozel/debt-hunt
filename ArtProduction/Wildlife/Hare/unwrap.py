# unwrap.py -- (Blender) m0.npz -> uv.npz : one flat piece per chart, packed on one sheet; and the lower levels by decimation -> l1.npz l2.npz
import bpy,bmesh,sys,numpy as np,time
a=sys.argv[sys.argv.index('--')+1:]; z=np.load('m0.npz'); V=z['V']; F=[list(dict.fromkeys(f)) for f in z['F'].tolist()]; ch=z['chart']; th=z['turn']
for o in list(bpy.data.objects): bpy.data.objects.remove(o,do_unlink=True)
def ball(n,m,cap):
    # front of an eyeball, pole to the outside; angles from the pole
    P=[(0,0,1.)]; Q=[]
    for i in range(1,m+1):
        t=np.radians(cap)*i/m; P+=[(np.sin(t)*np.cos(2*np.pi*j/n),np.sin(t)*np.sin(2*np.pi*j/n),np.cos(t)) for j in range(n)]
    Q+=[[0,1+j,1+(j+1)%n] for j in range(n)]; Q+=[[1+(i-1)*n+j,1+i*n+j,1+i*n+(j+1)%n,1+(i-1)*n+(j+1)%n] for i in range(1,m) for j in range(n)]; return np.array(P),Q
me=bpy.data.meshes.new('h'); me.from_pydata((V*.01).tolist(),[],F); ob=bpy.data.objects.new('h',me); bpy.context.scene.collection.objects.link(ob); bpy.context.view_layer.objects.active=ob; ob.select_set(True)
at=me.attributes.new('chart','INT','FACE'); at.data.foreach_set('value',ch.astype(np.int32)); me.uv_layers.new(name='UVMap'); bm=bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); ns=0
for e in bm.edges:
    f=[x.index for x in e.link_faces]
    if len(f)==2 and (ch[f[0]]!=ch[f[1]] or (ch[f[0]]%5>2 and abs(th[f[0]]-th[f[1]])>180)): e.seam=True; ns+=1
bm.to_mesh(me); bm.free(); t=time.time()
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); print('UNWRAP',bpy.ops.uv.unwrap(method='MINIMUM_STRETCH',iterations=60,no_flip=True,margin=.004),ns,'seams %.0f s'%(time.time()-t))
bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(rotate=True,scale=True,margin_method='FRACTION',margin=.006,shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT'); print('PACK %.0f s'%(time.time()-t))
def out(ob,name):
    me=ob.data; me.calc_loop_triangles(); T=np.array([list(t.vertices) for t in me.loop_triangles]); L=np.array([list(t.loops) for t in me.loop_triangles]); P=np.array([t.polygon_index for t in me.loop_triangles]); uv=np.empty(len(me.loops)*2); me.uv_layers[0].data.foreach_get('uv',uv); c=np.empty(len(me.polygons),np.int32); me.attributes['chart'].data.foreach_get('value',c); v=np.empty(len(me.vertices)*3); me.vertices.foreach_get('co',v); np.savez(name,V=v.reshape(-1,3)*100,T=T,TUV=uv.reshape(-1,2)[L],TC=c[P]); print('LEVEL',name,len(T),'triangles')
out(ob,'l0.npz')
for i,most in ((1,int(a[0])),(2,int(a[1]))):
    o=ob.copy(); o.data=ob.data.copy(); bpy.context.scene.collection.objects.link(o); m=o.modifiers.new('d','DECIMATE'); m.decimate_type='COLLAPSE'; m.ratio=most/len(np.load('l0.npz')['T']); m.use_symmetry=True; m.symmetry_axis='X'; m.use_collapse_triangulate=True; dg=bpy.context.evaluated_depsgraph_get(); e=o.evaluated_get(dg); n=bpy.data.meshes.new_from_object(e); q=bpy.data.objects.new(f'l{i}',n); bpy.context.scene.collection.objects.link(q); out(q,f'l{i}.npz')
P,Q=ball(16,6,78); np.savez('eye0.npz',P=P,Q=np.array([q if len(q)==4 else q+[q[-1]] for q in Q])); P,Q=ball(10,3,78); np.savez('eye1.npz',P=P,Q=np.array([q if len(q)==4 else q+[q[-1]] for q in Q])); P,Q=ball(6,1,62); np.savez('eye2.npz',P=P,Q=np.array([q if len(q)==4 else q+[q[-1]] for q in Q]))
