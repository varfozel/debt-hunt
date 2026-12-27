"""Everything a clip needs, in numpy. Final space: faces -Y, z up, metres, 30 frames a second.
Clip file (clips/<Name>.npz): names (B), q (F,B,4) and p (F,B,3) = turn (w,x,y,z) and shift of every bone in its own rest axes, exactly as Blender pose bones hold them; meta = json text {"loop":true,"speed":1.8,"events":{"step_L":[0,18]}}.
fk(q,p) gives world matrices (B,4,4); skin matrices are world @ inverse(rest). ik2() solves a knee or an elbow. view.py draws contact sheets."""
import os,json,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'
un=lambda a:a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-12)
def qmul(a,b): w,x,y,z=np.moveaxis(np.asarray(a,float),-1,0); W,X,Y,Z=np.moveaxis(np.asarray(b,float),-1,0); return np.stack([w*W-x*X-y*Y-z*Z,w*X+x*W+y*Z-z*Y,w*Y-x*Z+y*W+z*X,w*Z+x*Y-y*X+z*W],-1)
def qaxis(ax,deg): a=np.radians(np.asarray(deg,float))/2; ax=un(np.asarray(ax,float)); return np.concatenate([np.cos(a)[...,None],np.sin(a)[...,None]*ax],-1)
def qmat(q): w,x,y,z=np.moveaxis(un(np.asarray(q,float)),-1,0); return np.stack([np.stack([1-2*(y*y+z*z),2*(x*y-w*z),2*(x*z+w*y)],-1),np.stack([2*(x*y+w*z),1-2*(x*x+z*z),2*(y*z-w*x)],-1),np.stack([2*(x*z-w*y),2*(y*z+w*x),1-2*(x*x+y*y)],-1)],-2)
def matq(M):
    M=np.asarray(M,float); m=M.reshape(-1,3,3); q=np.empty((len(m),4)); t=np.trace(m,axis1=1,axis2=2); o=np.stack([t,m[:,0,0],m[:,1,1],m[:,2,2]],1).argmax(1)
    for i in range(len(m)):
        a=m[i]; k=o[i]
        if k==0: r=np.sqrt(max(1+t[i],0)); s=.5/r; q[i]=(.5*r,(a[2,1]-a[1,2])*s,(a[0,2]-a[2,0])*s,(a[1,0]-a[0,1])*s)
        else: x=k-1; y=(x+1)%3; z=(x+2)%3; r=np.sqrt(max(1+a[x,x]-a[y,y]-a[z,z],0)); s=.5/r; c=np.empty(4); c[0]=(a[z,y]-a[y,z])*s; c[1+x]=.5*r; c[1+y]=(a[y,x]+a[x,y])*s; c[1+z]=(a[z,x]+a[x,z])*s; q[i]=c
    return q.reshape(M.shape[:-2]+(4,))
class Rig:
    def __init__(s):
        b=json.load(open(HERE+'rig/bones.json'))['bones']; s.names=[x['name'] for x in b]; s.ix={n:i for i,n in enumerate(s.names)}; s.par=np.array([s.ix.get(x['parent'],-1) for x in b]); s.head=np.array([x['head'] for x in b]); s.tail=np.array([x['tail'] for x in b]); s.len=np.array([x['length'] for x in b]); y=un(s.tail-s.head); x=np.array([q['x'] for q in b],float); x=un(x-y*(x*y).sum(1,keepdims=True)); s.R=np.stack([x,y,np.cross(x,y)],-1); s.rest=np.tile(np.eye(4),(len(b),1,1)); s.rest[:,:3,:3]=s.R; s.rest[:,:3,3]=s.head; s.inv=np.linalg.inv(s.rest); s.loc=np.array([s.rest[i] if s.par[i]<0 else s.inv[s.par[i]]@s.rest[i] for i in range(len(b))]); s.n=len(b)
    def zero(s,F=None): q=np.zeros(((F,) if F else ())+(s.n,4)); q[...,0]=1; return q,np.zeros(((F,) if F else ())+(s.n,3))
    def fk(s,q,p=None):      # (B,4),(B,3) -> world (B,4,4)
        R=qmat(q); W=np.empty((s.n,4,4))
        for i in range(s.n):
            m=np.eye(4); m[:3,:3]=R[i]; m[:3,3]=0 if p is None else p[i]; l=s.loc[i]@m; W[i]=l if s.par[i]<0 else W[s.par[i]]@l
        return W
    def local(s,i,Wp,Rw): return matq((Wp[:3,:3]@s.loc[i][:3,:3]).T@Rw)          # turn of bone i that gives it the world axes Rw under parent matrix Wp
def ytwist(q): t=np.degrees(2*np.arctan2(q[...,2],q[...,0])); return (t+180)%360-180            # turn about the bone's own length, degrees
def fill_twist(s,q):          # s: Rig, q (F,B,4): sets the six twist bones from the hands, upper arms and thighs. Call it last.
    q=q.copy()
    for d in 'RL':
        h=s.ix['Hand_'+d]; L=s.loc[h][:3,:3]; D=matq(L@qmat(q[...,h,:])@L.T); q[...,s.ix['Forearm_Twist_'+d],:]=qaxis((0,1,0),.5*ytwist(D))
        for a in('UpperArm_','Thigh_'): q[...,s.ix[a+'Twist_'+d],:]=qaxis((0,1,0),-.5*ytwist(q[...,s.ix[a+d],:]))
    return q
def ik2(a,t,l1,l2,pole):      # joint a, target t, lengths, direction the middle joint should point to -> middle joint
    d=t-a; L=np.linalg.norm(d); L_=np.clip(L,abs(l1-l2)+1e-4,(l1+l2)*.9995); d=d/max(L,1e-9); x=(l1*l1-l2*l2+L_*L_)/(2*L_); h=np.sqrt(max(l1*l1-x*x,0)); p=pole-d*(pole@d); p=p/max(np.linalg.norm(p),1e-9); return a+d*x+p*h
def skin(v,I,W,M,n=None):   # v (N,3), I/W (N,4), M (B,4,4) skin matrices
    A=(M[I]*W[...,None,None]).sum(1); o=np.einsum('nij,nj->ni',A[:,:3,:3],v)+A[:,:3,3]
    return o if n is None else (o,[un(np.einsum('nij,nj->ni',A[:,:3,:3],k)) for k in n])
