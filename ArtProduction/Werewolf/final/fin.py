# Sculpt space (x its right, y forward, z up) -> final space of the game files (Blender axes: faces -Y, its left is +X, feet at 0, 2.35 m with the mane)
import os,json,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
_C=None
def const():
    global _C
    if _C is None: _C=json.load(open(HERE+'data/fin.json'))
    return _C
def warp(P):                 # broader shoulders and chest, a slightly fuller waist; the head and the legs keep their form
    P=np.asarray(P,float); x,y,z=P[...,0],P[...,1],P[...,2]; a=np.abs(x); hd=ss(.42,.60,y)*ss(1.60,1.72,z); g=np.maximum(ss(1.22,1.62,z)*(1-hd),ss(.43,.55,a)*ss(.35,.60,z)); f=np.where(a<.30,a,.30+.07*np.tanh((a-.30)/.07)); w=np.exp(-((z-1.27)/.10)**2)*ss(.42,.30,a); X=x+np.sign(x)*(.070*f*g+.030*np.minimum(a,.3)*w); return np.stack([X,y,z],-1)
def fin(P): c=const(); Q=(warp(P)+np.array((0,c['dy'],c['dz'])))*c['s']; return Q*np.array((-1.,-1.,1.))
def jac(P,h=1e-4): return np.stack([(fin(np.asarray(P,float)+h*np.eye(3)[k])-fin(np.asarray(P,float)-h*np.eye(3)[k]))/(2*h) for k in range(3)],-1)     # (n,3,3) d out / d in
def dirs(P,N,T=None):       # normals (and tangents) carried along
    J=jac(P); Ji=np.linalg.inv(J); n=np.einsum('nji,nj->ni',Ji,N); n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-12
    if T is None: return n
    t=np.einsum('nij,nj->ni',J,T); t-=n*(t*n).sum(1,keepdims=True); t/=np.linalg.norm(t,axis=1,keepdims=True)+1e-12; return n,t
if __name__=='__main__':
    g=np.load(HERE+'data/body2.npz'); s=np.load(HERE+'data/shell0.npz'); m=s['c'][:,1]>.5; W=warp(g['v']); S=warp(s['v'][m]); lo=W[:,2].min(); top=max(W[:,2].max(),S[:,2].max()); c=dict(dy=-.10,dz=float(-lo),s=float(2.35/(top-lo))); json.dump(c,open(HERE+'data/fin.json','w')); print('body top %.3f coat top %.3f floor %.4f'%(W[:,2].max(),S[:,2].max(),lo),c); F=fin(g['v']); print('final box',F.min(0).round(3),F.max(0).round(3)); L=fin(np.load(HERE+'data/locks0.npz')['v']); print('locks top %.3f'%L[:,2].max())
