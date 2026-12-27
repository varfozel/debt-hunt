import sys,numpy as np; from surf import *; import groom
for nm in sys.argv[1:]: z=dict(np.load(D+nm)); n=vnorm(z['v'],z['f']); f2=fbm(z['v0'],26,4,37); K=groom.field(z['v0'].astype(float),n.astype(float))[3]; z['kk']=(np.clip(ss(.03,.60,K+.16*f2),0,1)*(1-np.minimum(z['hairless'],1))).astype(np.float32); np.savez(D+nm,**z); print(nm,'fur share %.2f'%z['kk'].mean())
