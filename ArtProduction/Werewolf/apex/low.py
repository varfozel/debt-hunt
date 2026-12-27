# Quad game mesh: QuadriFlow in a space where head, hands, paws and tail are blown up, so they get smaller quads. Several seeds, the best by measurement wins. args: in.npz out.npz faces input_triangles seeds
import bpy,sys,time,numpy as np
from mathutils.bvhtree import BVHTree
from kit import *; import body as B; from dress import tri,vn,dec
a=sys.argv[sys.argv.index('--')+1:]; t0=time.time(); bpy.ops.wm.read_factory_settings(use_empty=True)
z=np.load(D+a[0]); v,f=z['v'].astype(np.float32),z['f']; v,f=dec(v,f,int(a[3]) if len(a)>3 else 160000); print('decimated',len(f),'%.1fs'%(time.time()-t0),flush=True)
def blow(p):
    p=np.asarray(p,float); o=p.copy()
    for c,r0,s in [(B.h2w((0,.105,-.040)),.30,1.72)]+[(np.array([sg*c[0],c[1],c[2]]),r0,s) for c,r0,s in((B.W0+B.HT*.125,.135,1.85),(B.J['ball']+vec(0,.045,-.045),.135,1.55)) for sg in(1,-1)]:
        d=p-c; r=np.linalg.norm(d,axis=1,keepdims=True); o+=d/np.maximum(r,1e-9)*(s-1)*np.minimum(r,r0)
    ax=crom(np.array([(0,-.190,1.255)]+[B.J['tail%d'%i] for i in range(1,7)]),6); dd=np.linalg.norm(p[:,None]-ax[None],axis=2) if len(p)<4000 else np.concatenate([np.linalg.norm(p[i:i+4000,None]-ax[None],axis=2) for i in range(0,len(p),4000)]); k=dd.argmin(1); c=ax[k]; d=p-c; T=np.gradient(ax,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True); d-=T[k]*(d*T[k]).sum(1,keepdims=True); r=np.linalg.norm(d,axis=1,keepdims=True); o+=d/np.maximum(r,1e-9)*1.0*np.minimum(r,.034)*np.clip((-.30-p[:,1:2])/.10,0,1)      # tail
    return o
w=blow(v); me=bpy.data.meshes.new('m'); me.from_pydata(w.tolist(),[],f.tolist()); me.validate(); me.update(); o=bpy.data.objects.new('m',me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active=o; o.select_set(True)
import bmesh
b=bmesh.new(); b.from_mesh(me); print('open or branching edges after decimation',sum(not e.is_manifold for e in b.edges)); b.free()
clean=me.copy(); T=BVHTree.FromPolygons(w.tolist(),f.tolist(),all_triangles=True); rng=np.random.default_rng(1); sm=rng.choice(len(w),16000); best=None
for sd in [int(x) for x in a[4].split(',')]:
    o.data=clean.copy(); r=bpy.ops.object.quadriflow_remesh(use_mesh_symmetry=False,use_preserve_sharp=False,use_preserve_boundary=False,mode='FACES',target_faces=int(a[2]),seed=sd); me=o.data; q=np.array([x.co[:] for x in me.vertices]); F=[tuple(p.vertices) for p in me.polygons]
    if len(F)==len(clean.polygons): print('seed',sd,'failed'); continue
    P=np.empty_like(q); fi=np.empty(len(q),int)
    for i,p in enumerate(q.tolist()): h=T.find_nearest(p); P[i]=h[0]; fi[i]=h[2]
    A,B_,C=(w[f[fi][:,k]] for k in range(3)); e0,e1,e2=B_-A,C-A,P-A; d00,d01,d11=(e0*e0).sum(1),(e0*e1).sum(1),(e1*e1).sum(1); d20,d21=(e2*e0).sum(1),(e2*e1).sum(1); dn=d00*d11-d01*d01+1e-18; bv=(d11*d20-d01*d21)/dn; bw=(d00*d21-d01*d20)/dn; bu=1-bv-bw
    V=v[f[fi][:,0]]*bu[:,None]+v[f[fi][:,1]]*bv[:,None]+v[f[fi][:,2]]*bw[:,None]; quad=np.array([list(x)+[x[0]]*(4-len(x)) if len(x)<4 else x[:4] for x in F]); L=BVHTree.FromPolygons(P.tolist(),quad.tolist()); ds=np.array([L.find_nearest(p)[3] for p in w[sm].tolist()])*1000; E=[P[quad[:,(k+1)%4]]-P[quad[:,k]] for k in range(4)]; ln=np.stack([np.linalg.norm(e,axis=1) for e in E],1)+1e-9; cs=np.stack([-(E[k]*E[(k+3)%4]).sum(1)/(ln[:,k]*ln[:,(k+3)%4]) for k in range(4)],1); bad=((np.abs(cs).max(1)>.80)|(ln.max(1)/ln.min(1)>4.5)).mean()
    e=np.sort(np.concatenate([quad[:,[k,(k+1)%4]] for k in range(4)]),1); u,c=np.unique(e[:,0]*10**7+e[:,1],return_counts=True); chi=len(V)-len(u)+len(quad); sc=ds.mean()+np.percentile(ds,99)*.25+bad*40+(c!=2).sum()*.02; mi=sm[ds.argsort()[-400:]]; print('worst near',np.round(np.median(v[mi],0),2).tolist(),np.round(v[mi[-1]],2).tolist()); print('seed %d faces %d dist mean %.2f p99 %.2f max %.1f mm  bad quads %.1f%%  chi %d open %d  score %.2f  %.1fs'%(sd,len(F),ds.mean(),np.percentile(ds,99),ds.max(),bad*100,chi,(c!=2).sum(),sc,time.time()-t0),flush=True)
    if best is None or sc<best[0]: best=(sc,V,quad,sd)
np.savez(D+a[1],v=best[1].astype(np.float32),f=best[2].astype(np.int32),score=best[0]); print('LOW',best[3],len(best[1]),len(best[2]))
