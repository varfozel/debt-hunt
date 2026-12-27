# Blender: grow the three tiers of cards on the body. args: body.npz out.npz budget seed [fuzz]
import bpy,sys,numpy as np,time
from mathutils.bvhtree import BVHTree
D=__import__('os').path.dirname(__import__('os').path.abspath(__file__)).replace(chr(92),'/')+'/'
def tri(f): return f if f.shape[1]==3 else np.concatenate([f[:,[0,1,2]],f[:,[0,2,3]]])
def vn(v,f3):
    c=np.cross(v[f3[:,1]]-v[f3[:,0]],v[f3[:,2]]-v[f3[:,0]]); n=np.zeros((len(v),3))
    for k in range(3):
        for a in range(3): n[:,a]+=np.bincount(f3[:,k],c[:,a],len(v))
    return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12)
def prep(v,f3,it=16):
    n=vn(v,f3); e=np.concatenate([f3[:,[0,1]],f3[:,[1,2]],f3[:,[2,0]]]); dg=np.bincount(e.ravel(),minlength=len(v))[:,None]+1; s=n.copy()
    for _ in range(it): s=(s+np.stack([np.bincount(e[:,0],s[e[:,1],c],len(v))+np.bincount(e[:,1],s[e[:,0],c],len(v)) for c in range(3)],1))/dg
    fn=s[f3].mean(1); fn/=np.maximum(np.linalg.norm(fn,axis=1,keepdims=True),1e-9); T=BVHTree.FromPolygons(v.tolist(),f3.tolist(),all_triangles=True)
    def near(p):
        a=np.empty((len(p),3)); b=np.empty((len(p),3))
        for i,q in enumerate(p.tolist()): h=T.find_nearest(q); a[i]=h[0]; b[i]=fn[h[2]]
        return a,b
    return n,near
def dec(v,f,target):
    me=bpy.data.meshes.new('m'); me.vertices.add(len(v)); me.vertices.foreach_set('co',v.astype(np.float32).ravel()); me.loops.add(f.size); me.loops.foreach_set('vertex_index',f.astype(np.int32).ravel()); me.polygons.add(len(f)); me.polygons.foreach_set('loop_start',np.arange(0,f.size,f.shape[1])); me.update(calc_edges=True); o=bpy.data.objects.new('o',me); bpy.context.scene.collection.objects.link(o); m=o.modifiers.new('d','DECIMATE'); m.ratio=target/(len(f)*(f.shape[1]-2)); h=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); h.calc_loop_triangles(); vv=np.empty(len(h.vertices)*3,np.float32); h.vertices.foreach_get('co',vv); ff=np.empty(len(h.loop_triangles)*3,np.int32); h.loop_triangles.foreach_get('vertices',ff); return vv.reshape(-1,3),ff.reshape(-1,3)
if __name__=='__main__':
    a=sys.argv[sys.argv.index('--')+1:]; import groom; t=time.time(); bpy.ops.wm.read_factory_settings(use_empty=True); z=np.load(D+a[0]); v,f=(z['v'],z['tri'][z['tpart']=='skin'][:,:,0]) if 'tri' in z else (z['v'],z['f'])
    if len(f)>200000: v,f=dec(v,f,70000); np.savez(D+'shell.npz',v=v,f=f)
    v=v.astype(float); f=tri(f); n,near=prep(v,f); o=groom.cards(v,f,n,near,budget=int(a[2]),seed=int(a[3])); rep=o.pop('report'); np.savez(D+a[1],**{k:(x.astype(np.float32) if x.dtype.kind=='f' else x) for k,x in o.items()}); print('FUR',rep,'triangles',len(o['f']),'%.1fs'%(time.time()-t))
