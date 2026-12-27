# Light carrier for the coat: the skin of body2 with fewer triangles (fine where the fur is short). Runs in Blender. lite.py -- TRUNK FINE -> data/lite.npz (v,n,t)
import bpy,sys,os,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; a=sys.argv[sys.argv.index('--')+1:]; NT,NF=int(a[0]),int(a[1])
def dec(v,t,w,ratio,sym=False):
    bpy.ops.wm.read_factory_settings(use_empty=True); me=bpy.data.meshes.new('m'); me.from_pydata(v.tolist(),[],t.tolist()); me.update(); o=bpy.data.objects.new('m',me); bpy.context.scene.collection.objects.link(o); g=o.vertex_groups.new(name='w')
    for x in np.unique(np.round(w,2)): g.add(np.nonzero(np.round(w,2)==x)[0].tolist(),float(x),'REPLACE')
    m=o.modifiers.new('d','DECIMATE'); m.ratio=ratio; m.vertex_group='w'; m.vertex_group_factor=1.0; m.use_collapse_triangulate=True; d=bpy.context.evaluated_depsgraph_get(); e=o.evaluated_get(d).to_mesh(); V=np.empty(len(e.vertices)*3); e.vertices.foreach_get('co',V); e.calc_loop_triangles(); T=np.empty(len(e.loop_triangles)*3,int); e.loop_triangles.foreach_get('vertices',T); return V.reshape(-1,3),T.reshape(-1,3)
g=np.load(HERE+'data/liteIn.npz'); v,t,f=g['v'],g['t'],g['fine']; nf=int((f[t].min(1)>.5).sum()); nt=len(t)-nf; print('in',len(t),'fine',nf,'trunk',nt)
v1,t1=dec(v,t,np.where(f>.5,1.,0.),(nt+NF)/len(t)); from mathutils import kdtree
k=kdtree.KDTree(len(v)); [k.insert(p,i) for i,p in enumerate(v)]; k.balance(); f1=np.array([f[k.find(p)[1]] for p in v1]); nt1=int((f1[t1].min(1)<=.5).sum()); print('after fine',len(t1),'trunk',nt1); v2,t2=dec(v1,t1,np.where(f1>.5,0.,1.),(len(t1)-nt1+NT)/len(t1)); print('after trunk',len(t2)); np.savez(HERE+'data/lite0.npz',v=v2,t=t2)
