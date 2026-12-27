# Smooth stand-in for the game mesh: same shape, none of the tiny parts.
from detail import *
S,info=base(True); v,f,q=S.mesh(.0040); v,q,_=biggest(v,q); w=apply(S,v,q,lite=True); np.savez(D+'proxy.npz',v=w,f=q); print('proxy',len(w))
