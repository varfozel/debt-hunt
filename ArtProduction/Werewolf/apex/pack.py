import numpy as np, ctypes, time, os
_P=ctypes.CDLL(os.path.dirname(os.path.abspath(__file__))+'/pack.dylib'); pt=lambda a:a.ctypes.data_as(ctypes.c_void_p)
def pack(uv,tl,isl,N=1024,margin=2,R=32,limit=40,seed=0):
    """uv per corner, tl triangle corners, isl island per triangle -> packed uv in 0..1, coverage"""
    t0=time.time(); ids=np.unique(isl); o=np.argsort(isl,kind='stable'); T=uv[tl[o]].astype(np.float32); cnt=np.array([(isl==i).sum() for i in ids]); off=np.r_[0,np.cumsum(cnt)].astype(np.int32); c=np.array([T[off[k]:off[k+1]].reshape(-1,2).mean(0) for k in range(len(ids))],np.float32); T-=np.repeat(c,cnt,0)[:,None]; T=np.ascontiguousarray(T)
    ar=np.abs((T[:,1,0]-T[:,0,0])*(T[:,2,1]-T[:,0,1])-(T[:,1,1]-T[:,0,1])*(T[:,2,0]-T[:,0,0]))/2; A=ar.sum(); ia=np.add.reduceat(ar,off[:-1]); ext=np.array([np.ptp(T[off[k]:off[k+1]].reshape(-1,2),axis=0).max() for k in range(len(ids))]); rng=np.random.default_rng(seed); best=(0,None)
    s0=N*np.sqrt(.60/A); orders=[np.argsort(-ia),np.argsort(-ext),np.argsort(-(ia**.5*ext))]; k=0
    while time.time()-t0<limit:
        od=orders[k%len(orders)] if k<len(orders) else np.argsort(-(ia**.5*ext**rng.uniform(.0,1.2))*rng.uniform(.80,1.25,len(ids))); k+=1; s=max(s0,best[0]*1.004)
        while time.time()-t0<limit*1.3:
            out=np.zeros((len(ids),3),np.float32); ok=_P.pack(pt(T),pt(off),len(ids),pt(od.astype(np.int32)),ctypes.c_float(s),N,margin,R,pt(out))
            if not ok: break
            best=(s,out.copy()); s*=1.010
    s,out=best; uvn=uv.astype(np.float64).copy(); ci=np.empty(len(uv),int); 
    for j in range(3): ci[tl[o][:,j]]=np.repeat(np.arange(len(ids)),cnt)
    a=out[ci,0]; p=(uv-c[ci])*s; uvn=np.stack([p[:,0]*np.cos(a)-p[:,1]*np.sin(a)+out[ci,1],p[:,0]*np.sin(a)+p[:,1]*np.cos(a)+out[ci,2]],1)/N; return uvn,A*s*s/N/N,k
