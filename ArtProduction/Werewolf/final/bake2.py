# Bake the sculpt onto the final mesh (data/body2.npz) with the ray baker of apex/. bake2.py [SIZE] [SS] -> final/bake/b_*.npy
import os,sys,time,shutil,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; A=HERE+'../apex/'; sys.path[:0]=[A,HERE]
import dobake as d
from dobake import bvh,L,F,I,fl,KA,skin
def low(g,m): t=g['tri'][m]; c=lambda a,n:np.ascontiguousarray(a.reshape(-1,n),np.float32); return len(t),c(g['v'][t[:,:,0]],9),c(g['cn'][m],9),c(g['tan'][m],12),c(g['uv'][t[:,:,1]],6)
def main(SZ=4096,SS=2,PRE='b'):
    SZ,SS=int(SZ),int(SS); t0=time.time(); say=lambda *x:print('BAKE',*x,'%.1fs'%(time.time()-t0),flush=True); g=np.load(HERE+'data/body2.npz'); sk=g['tpart']=='skin'; hd=~sk&(g['tpart']!='lid'); os.makedirs(HERE+'bake',exist_ok=True)
    V,T,N,At=skin(); bs,_=bvh(V,T); z=np.load(A+'hi_fuzz.npz'); fv,ff,fn,fc=z['v'],z['f'],z['n'].astype(np.float32),z['col'].astype(np.float32); ff=ff if ff.shape[1]==3 else np.concatenate([ff[:,[0,1,2]],ff[:,[0,2,3]]]); bf,ff=bvh(fv,ff); h=np.load(A+'hi_hard.npz'); HA=np.c_[h['a'],np.zeros(len(h['v']))].astype(np.float32); bh,ht=bvh(h['v'],h['t']); S=KA+14; say('trees')
    jobs=[(low(g,sk),bs,T,N,At,bf,.0085,.022,1.0),(low(g,hd),bh,ht,h['n'].astype(np.float32),HA,None,.0035,.010,0.0)]; out={k:np.zeros((SZ,SZ,c),np.float16 if k=='nrm' else np.uint8) for k,c in(('nrm',3),('col',3),('att',7),('rel',3),('fz',4),('cov',1),('miss',1))}; pos=np.zeros((SZ//4,SZ//4,3),np.float32); H=512
    for y in range(0,SZ,H):
        o=np.zeros((H*SZ,S),np.float32); cv=np.zeros(H*SZ,np.float32)
        for (nt,LP,LN,LT,LU),b,t,n,a,f,ext,dep,mic in jobs: L.bake(nt,F(LP),F(LN),F(LT),F(LU),SZ,y,y+H,SS,b,I(t),F(n),F(a),KA,f,I(ff),F(fn),F(fc),fl(ext),fl(dep),fl(mic),3,5,F(o),F(cv))
        o=o.reshape(H,SZ,S); s=slice(y,y+H); u8=lambda x:(np.clip(x,0,1)*255+.5).astype(np.uint8); out['nrm'][s]=o[...,:3]; out['col'][s]=u8(np.sqrt(np.clip(o[...,3:6],0,1))); at=o[...,6:13].copy(); at[...,1]=at[...,1]*.5+.5; out['att'][s]=u8(at); out['rel'][s]=np.stack([u8(o[...,13]),u8(o[...,14]),u8(o[...,15]*.5+.5)],2); cf=o[...,16]; out['fz'][s]=np.concatenate([u8(np.sqrt(np.clip(o[...,17:20]/np.maximum(cf,1e-4)[...,None],0,1))),u8(cf)[...,None]],2); out['cov'][s,:,0]=u8(cv.reshape(H,SZ)); out['miss'][s,:,0]=u8(o[...,23]); pos[y//4:(y+H)//4]=o[::4,::4,20:23]
    c=out['cov'][...,0]>0; say('filled %.1f%%, missed %.3f%%'%(c.mean()*100,(out['miss'][...,0][c]>127).mean()*100))
    for k,x in out.items(): np.save(HERE+f'bake/{PRE}_{k}.npy',x)
    np.save(HERE+f'bake/{PRE}_pos.npy',pos); shutil.copyfile(A+f'bake/{PRE}_occ.npy',HERE+f'bake/{PRE}_occ.npy'); say('saved')
if __name__=='__main__': main(*sys.argv[1:])
