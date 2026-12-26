"""Hare, small geometry tools shared with the raven. Centimetres; x to the left of the animal, y forward, z up (origin on the ground
under the middle of the body). Blender space is (x,-y,z)/100, which the FBX exporter turns into Unity's Y up, +Z forward."""
import numpy as np
from scipy.interpolate import Akima1DInterpolator, PchipInterpolator, CubicSpline
from scipy.ndimage import map_coordinates
CM=.01
def lerp(a,b,t): return a+(b-a)*t
def smooth(a,b,x):
    t=np.clip((np.asarray(x,float)-a)/(b-a),0,1); return t*t*(3-2*t)
def unit(v,axis=-1): return v/np.maximum(np.linalg.norm(v,axis=axis,keepdims=True),1e-12)
def ak(t,P): return Akima1DInterpolator(np.asarray(t,float),np.asarray(P,float),method='makima',extrapolate=True)
def pc(t,P): return PchipInterpolator(np.asarray(t,float),np.asarray(P,float),extrapolate=True)
def cs(t,P): return CubicSpline(np.asarray(t,float),np.asarray(P,float),bc_type='natural')
def rot(axis,deg):
    a=unit(np.asarray(axis,float)); t=np.radians(deg); K=np.array([[0,-a[2],a[1]],[a[2],0,-a[0]],[-a[1],a[0],0]]); return np.eye(3)+np.sin(t)*K+(1-np.cos(t))*K@K
def rots(axis,deg):
    """same axis, many angles -> (n,3,3)"""
    a=unit(np.asarray(axis,float)); t=np.radians(np.asarray(deg,float)); K=np.array([[0,-a[2],a[1]],[a[2],0,-a[0]],[-a[1],a[0],0]]); return np.eye(3)+np.sin(t)[...,None,None]*K+(1-np.cos(t))[...,None,None]*(K@K)
def grid(nv,nu,wrap=False,flip=False):
    """quads of an (nv,nu) vertex grid"""
    j,i=np.meshgrid(np.arange(nv-1),np.arange(nu if wrap else nu-1),indexing='ij'); k=(i+1)%nu if wrap else i+1
    q=np.stack([j*nu+i,j*nu+k,(j+1)*nu+k,(j+1)*nu+i],-1).reshape(-1,4); return q[:,::-1] if flip else q
def grid_normals(P,wrap=False):
    """smooth normals of a (nv,nu,3) grid, direction dv x du"""
    if wrap: E=np.concatenate([P[:,-1:],P,P[:,:1]],1); du=(E[:,2:]-E[:,:-2])
    else: du=np.gradient(P,axis=1)
    dv=np.gradient(P,axis=0); return unit(np.cross(dv,du))
class Surface:
    """dense table of a closed tube, asked by (u,v) in 0..1; u runs around and wraps"""
    def __init__(s,T): s.T=T; s.nv,s.nu=T.shape[:2]; s.E=np.concatenate([T[:,-4:],T,T[:,:4]],1)
    def at(s,u,v):
        u,v=np.broadcast_arrays(np.asarray(u,float),np.asarray(v,float)); c=np.array([np.clip(v,0,1)*(s.nv-1),(u%1)*s.nu+4]).reshape(2,-1)
        return np.stack([map_coordinates(s.E[...,k],c,order=1) for k in range(3)],-1).reshape(u.shape+(3,))
    def frame(s,u,v,e=.004):
        du=(s.at(np.asarray(u)+e,v)-s.at(np.asarray(u)-e,v))/(2*e); v0,v1=np.clip(np.asarray(v)-e,0,1),np.clip(np.asarray(v)+e,0,1); dv=(s.at(u,v1)-s.at(u,v0))/(v1-v0)[...,None]; return du,dv,unit(np.cross(du,dv))
class Mesh:
    """collects parts of one level of detail"""
    def __init__(s): s.V=[];s.N=[];s.UV=[];s.W=[];s.T=[];s.n=0;s.part=[]
    def add(s,V,F,N,UV,W,name=''):
        V=np.asarray(V,float).reshape(-1,3); N=unit(np.asarray(N,float).reshape(-1,3)); UV=np.asarray(UV,float).reshape(-1,2); F=np.asarray(F,int); W=np.asarray(W,float)
        if W.ndim==1: W=np.broadcast_to(W,(len(V),len(W)))
        assert len(V)==len(N)==len(UV)==len(W),(name,len(V),len(N),len(UV),len(W))
        T=F if F.shape[1]==3 else np.concatenate([F[:,[0,1,2]],F[:,[0,2,3]]])
        A=np.linalg.norm(np.cross(V[T[:,1]]-V[T[:,0]],V[T[:,2]]-V[T[:,0]]),axis=1); T=T[A>1e-9]
        s.V.append(V);s.N.append(N);s.UV.append(UV);s.W.append(W);s.T.append(T+s.n);s.part.append((name,s.n,len(V),len(T)));s.n+=len(V)
    def done(s):
        V,N,UV,W,T=(np.concatenate(a) for a in (s.V,s.N,s.UV,s.W,s.T)); use=np.zeros(len(V),bool); use[T.ravel()]=True; k=np.cumsum(use)-1
        return dict(V=V[use],N=N[use],UV=UV[use],W=W[use],T=k[T],part=s.part)
def mirror_pts(P): return np.asarray(P)*np.array([-1,1,1])
