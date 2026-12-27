# Bake the sculpt into the game atlas with baker.c.  dobake.py SIZE SS [prefix]  -> bake/<prefix>_*.npy
import sys,time,ctypes as ct,numpy as np
from kit import D
L=ct.CDLL(D+'baker.dylib'); L.bvh_new.restype=ct.c_void_p; F=lambda a:np.ascontiguousarray(a,np.float32).ctypes.data_as(ct.POINTER(ct.c_float)); I=lambda a:np.ascontiguousarray(a,np.int32).ctypes.data_as(ct.POINTER(ct.c_int)); fl=ct.c_float; keep=[]
def bvh(v,t): v=np.ascontiguousarray(v,np.float32); t=np.ascontiguousarray(t,np.int32); keep.extend([v,t]); return ct.c_void_p(L.bvh_new(F(v),I(t),len(t))),t
from surf import vnorm
KEYS=('rough','curv','hairless','vein','scar','crease','kk'); KA=10
def skin():
    V=[];T=[];N=[];A=[];b=0
    for nm in('hi_body0','hi_head0','hi_hands0','hi_hands1','hi_feet0','hi_feet1'):
        z=np.load(D+nm+'.npz'); v,f=z['v'],z['f']; n=vnorm(v,f).astype(np.float32); V.append(v);N.append(n);T.append(np.concatenate([f[:,[0,1,2]],f[:,[0,2,3]]]).astype(np.int32)+b); A.append(np.c_[z['col'],np.stack([z[k] for k in KEYS],1)].astype(np.float32)); b+=len(v)
    return [np.concatenate(x) for x in(V,T,N,A)]
def low(m):
    g=np.load(D+'game1.npz'); t=g['tri'][m]; return len(t),np.ascontiguousarray(g['v'][t[:,:,0]].reshape(-1,9),np.float32),np.ascontiguousarray(g['cn'][m].reshape(-1,9),np.float32),np.ascontiguousarray(g['tan'][m].reshape(-1,12),np.float32),np.ascontiguousarray(g['uv'][t[:,:,1]].reshape(-1,6),np.float32)
if __name__=='__main__':
    SZ,SS=int(sys.argv[1]),int(sys.argv[2]); PRE=sys.argv[3] if len(sys.argv)>3 else 'b'; t0=time.time(); say=lambda *x:print('BAKE',*x,'%.1fs'%(time.time()-t0),flush=True)
    g=np.load(D+'game1.npz'); sk=g['tpart']=='skin'
    V,T,N,A=skin(); bs,_=bvh(V,T); say('skin',len(T)); z=np.load(D+'hi_fuzz.npz'); fv,ff,fn,fc=z['v'],z['f'],z['n'].astype(np.float32),z['col'].astype(np.float32); ff=ff if ff.shape[1]==3 else np.concatenate([ff[:,[0,1,2]],ff[:,[0,2,3]]]); bf,ff=bvh(fv,ff); say('fuzz',len(ff)); h=np.load(D+'hi_hard.npz'); HA=np.c_[h['a'],np.zeros(len(h['v']))].astype(np.float32); bh,ht=bvh(h['v'],h['t']); say('hard',len(ht)); S=KA+14
    jobs=[(low(sk),bs,T,N,A,bf,.0085,.022,1.0),(low(~sk),bh,ht,h['n'].astype(np.float32),HA,None,.0035,.010,0.0)]; out={k:np.zeros((SZ,SZ,c),np.float16 if k in('nrm',) else np.uint8) for k,c in(('nrm',3),('col',3),('att',7),('rel',3),('fz',4),('cov',1),('miss',1))}; pos=np.zeros((SZ//4,SZ//4,3),np.float32); H=512
    for y in range(0,SZ,H):
        o=np.zeros((H*SZ,S),np.float32); cv=np.zeros(H*SZ,np.float32)
        for (nt,LP,LN,LT,LU),b,t,n,a,f,ext,dep,mic in jobs: L.bake(nt,F(LP),F(LN),F(LT),F(LU),SZ,y,y+H,SS,b,I(t),F(n),F(a),KA,f,I(ff),F(fn),F(fc),fl(ext),fl(dep),fl(mic),3,5,F(o),F(cv))
        o=o.reshape(H,SZ,S); s=slice(y,y+H); u8=lambda x:(np.clip(x,0,1)*255+.5).astype(np.uint8); out['nrm'][s]=o[...,:3]; out['col'][s]=u8(np.sqrt(np.clip(o[...,3:6],0,1))); at=o[...,6:13].copy(); at[...,1]=at[...,1]*.5+.5; out['att'][s]=u8(at); out['rel'][s]=np.stack([u8(o[...,13]),u8(o[...,14]),u8(o[...,15]*.5+.5)],2); cf=o[...,16]; out['fz'][s]=np.concatenate([u8(np.sqrt(np.clip(o[...,17:20]/np.maximum(cf,1e-4)[...,None],0,1))),u8(cf)[...,None]],2); out['cov'][s,:,0]=u8(cv.reshape(H,SZ)); out['miss'][s,:,0]=u8(o[...,23]); pos[y//4:(y+H)//4]=o[::4,::4,20:23]
    c=out['cov'][...,0]>0; say('bands done; filled %.1f%%, missed %.3f%%'%(c.mean()*100,(out['miss'][...,0][c]>127).mean()*100))
    for k,x in out.items(): np.save(D+f'bake/{PRE}_{k}.npy',x)
    np.save(D+f'bake/{PRE}_pos.npy',pos); say('saved')
