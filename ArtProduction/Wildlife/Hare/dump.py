# dump.py OUTPREFIX CLIP:t ..   posed hares as npz for look.py (V N UV T in cm), prints the list of meshes with places beside each other
import sys; ARG=sys.argv[1:]; sys.argv=['x']
import numpy as np
from clips import *
D=seen(0); z=np.load('lod0.npz'); gap=float(ARG[0].split('@')[1]) if '@' in ARG[0] else .75; pre=ARG[0].split('@')[0]; o=[]
for i,a in enumerate(ARG[1:]):
    n,t=a.split(':'); V,N=posed(D,at(n,float(t))); np.savez(f'{pre}{i}.npz',V=V,N=N,UV=z['UV'],T=z['T']); o.append(f'{pre}{i}.npz@0,{(i-(len(ARG)-2)/2)*gap:.3f},0')
print(' '.join(o))
