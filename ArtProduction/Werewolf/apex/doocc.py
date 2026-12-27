# occlusion (long, short) and thickness.  doocc.py SIZE RAYS PREFIX
from dobake import *
SZ,NR,PRE=int(sys.argv[1]),int(sys.argv[2]),sys.argv[3]; t0=time.time(); g=np.load(D+'game1.npz'); sk=g['tpart']=='skin'; V,T,N,A=skin(); bs,_=bvh(V,T); h=np.load(D+'hi_hard.npz'); bh,_=bvh(h['v'],h['t']); o=np.zeros((SZ,SZ,4),np.float32)
for m,b,b2,e,d in((sk,bs,bh,.0085,.022),(~sk,bh,bs,.0035,.010)): nt,LP,LN,LT,LU=low(m); L.occl(nt,F(LP),F(LN),F(LU),SZ,b,b2,fl(e),fl(d),NR,fl(.20),fl(.016),fl(.040),F(o))
np.save(D+f'bake/{PRE}_occ.npy',o.astype(np.float16)); c=o[...,3]>1; print('OCC %.1fs'%(time.time()-t0),'mean',o[c][:,:3].mean(0).round(3))
