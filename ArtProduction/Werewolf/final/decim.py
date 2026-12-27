# Fewer triangles, everything on the points kept (Blender). decim.py -- job.npz ... ; job: v, t, reg (region of each point), want (triangles left per region), A (columns carried by the points), optional uv (per corner) -> job_out.npz
# The mesh itself keeps the names and weights of its point groups, so they are cleared before every pass.
# One region after the other: Blender weighs a protected point against the squared error of the surface, so a soft protection of the head would eat up the body.
import bpy,sys,numpy as np
def tris(me): me.calc_loop_triangles(); T=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get('vertices',T); return T.reshape(-1,3)
def run(path):
    g=np.load(path); v,t,reg,want=g['v'].astype(np.float32),g['t'].astype(np.int32),g['reg'],g['want'].astype(int); A=g['A'].astype(np.float32); C=A.shape[1]; bpy.ops.wm.read_factory_settings(use_empty=True); me=bpy.data.meshes.new('m'); me.from_pydata(v.tolist(),[],t.tolist()); me.update()
    for k in range(0,C,3): a=me.attributes.new('a%03d'%k,'FLOAT_VECTOR','POINT'); q=np.zeros((len(v),3),np.float32); q[:,:min(3,C-k)]=A[:,k:k+3]; a.data.foreach_set('vector',q.ravel())
    a=me.attributes.new('reg','FLOAT','POINT'); a.data.foreach_set('value',reg.astype(np.float32))
    if 'uv' in g.files: u=me.uv_layers.new(name='uv'); u.data.foreach_set('uv',g['uv'].astype(np.float32).reshape(-1))
    say=[]
    for r in range(len(want)):
        T=tris(me); R=np.empty(len(me.vertices),np.float32); me.attributes['reg'].data.foreach_get('value',R); own=(np.abs(R-r)<.5); n=int((own[T].sum(1)>=2).sum())
        if n<=want[r]: say.append('%d'%n); continue
        o=bpy.data.objects.new('m%d'%r,me); bpy.context.scene.collection.objects.link(o); o.vertex_groups.clear(); gr=o.vertex_groups.new(name='w'); gr.add(np.nonzero(own)[0].tolist(),1.,'REPLACE'); gr.add(np.nonzero(~own)[0].tolist(),0.,'REPLACE'); m=o.modifiers.new('d','DECIMATE'); m.ratio=(len(T)-n+want[r])/len(T); m.vertex_group='w'; m.vertex_group_factor=1.; m.use_collapse_triangulate=True
        d=bpy.context.evaluated_depsgraph_get(); me=bpy.data.meshes.new_from_object(o.evaluated_get(d),preserve_all_data_layers=True,depsgraph=d); bpy.data.objects.remove(o); say.append('%d>%d'%(n,n-len(T)+len(tris(me))))
    n=len(me.vertices); T=tris(me); lo=np.empty(len(T)*3,np.int32); me.loop_triangles.foreach_get('loops',lo); V=np.empty(n*3,np.float32); me.vertices.foreach_get('co',V); B=np.zeros((n,C),np.float32)
    for k in range(0,C,3): q=np.empty(n*3,np.float32); me.attributes['a%03d'%k].data.foreach_get('vector',q); B[:,k:k+3]=q.reshape(-1,3)[:,:min(3,C-k)]
    out=dict(v=V.reshape(-1,3),t=T,A=B)
    if 'uv' in g.files: q=np.empty(len(me.loops)*2,np.float32); me.uv_layers['uv'].data.foreach_get('uv',q); out['uv']=q.reshape(-1,2)[lo].reshape(-1,3,2)
    np.savez(path.replace('.npz','_out.npz'),**out); print('decim',path.split('/')[-1],len(t),'->',len(T),'regions',' '.join(say))
if __name__=='__main__': [run(p) for p in sys.argv[sys.argv.index('--')+1:]]
