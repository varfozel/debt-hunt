"""Motion kit for the five people: skeleton, rotations, IK, splines, springs.
World: metres, Z up, the person looks along -Y, its LEFT side is +X, ground z=0 (same as people/rig/READY.md).
G = world rotation of a bone relative to the rest pose, L = the same relative to the parent (this is what rig.clip wants).
Angles are degrees everywhere outside this file. Positive pitch = bend forward, positive yaw = turn left, positive roll = lean left."""
import json,os,numpy as np
from scipy.spatial.transform import Rotation as SR
from scipy.interpolate import CubicSpline,PchipInterpolator
HERE=os.path.dirname(os.path.abspath(__file__)); RIG=os.path.join(HERE,'..','rig')
def yield_cpu(cls=0x4000):
    """this process gives way to everybody else: 0x40 = only when the processor is idle, 0x4000 = below normal"""
    if os.name=='nt':
        import ctypes
        k=ctypes.windll.kernel32; k.GetCurrentProcess.restype=ctypes.c_void_p; k.SetPriorityClass.argtypes=[ctypes.c_void_p,ctypes.c_uint32]; return bool(k.SetPriorityClass(k.GetCurrentProcess(),cls))
yield_cpu(int(os.environ.get('PRIO','0x40'),16))
D=json.load(open(os.path.join(RIG,'skeleton.json')))
NAMES=D['names']; PAR=dict(zip(NAMES,D['parents'])); IX={n:i for i,n in enumerate(NAMES)}; IDS=('d1','d2','d3','d4','col')
FPS=30; GRAV=9.81
X,Y,Z=np.eye(3); I3=np.eye(3); FWD=-Y
SIDES=('Left','Right'); SG=dict(Left=1.,Right=-1.); OTHER=dict(Left='Right',Right='Left')
FING=('Thumb','Index','Middle','Ring','Little'); SEG=('Proximal','Intermediate','Distal')

# ---- vectors and rotations ------------------------------------------------------------------------------------------------
def unit(v):
    v=np.asarray(v,float); return v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
def mv(M,v): return np.einsum('...ij,...j->...i',M,v)
def T_(M): return np.swapaxes(M,-1,-2)
def rot(axis,deg):
    """rotation about axis (3,) or (n,3) by deg, scalar or (n,)"""
    a=unit(axis); d=np.radians(np.asarray(deg,float)); sh=np.broadcast_shapes(a.shape[:-1],d.shape); a=np.broadcast_to(a,sh+(3,)); d=np.broadcast_to(d,sh)
    c,s=np.cos(d)[...,None,None],np.sin(d)[...,None,None]; K=np.zeros(sh+(3,3)); K[...,0,1]=-a[...,2]; K[...,0,2]=a[...,1]; K[...,1,0]=a[...,2]; K[...,1,2]=-a[...,0]; K[...,2,0]=-a[...,1]; K[...,2,1]=a[...,0]
    return I3*c+s*K+(1-c)*a[...,:,None]*a[...,None,:]
def ypr(yaw=0,pitch=0,roll=0):
    """yaw + = turn left, pitch + = bend forward, roll + = top leans to the left; order: roll, pitch, then yaw"""
    return rot(Z,yaw)@rot(X,pitch)@rot(Y,roll)
def log(M):
    M=np.asarray(M,float); return np.degrees(SR.from_matrix(M.reshape(-1,3,3)).as_rotvec()).reshape(M.shape[:-1])
def exp(v):
    v=np.asarray(v,float); return SR.from_rotvec(np.radians(v.reshape(-1,3))).as_matrix().reshape(v.shape+(3,))
def quat(M):
    """(n,3,3) -> (n,4) w,x,y,z, no sign jumps"""
    q=SR.from_matrix(M).as_quat()[:,[3,0,1,2]]; s=np.sign((q[1:]*q[:-1]).sum(1)); s[s==0]=1; q[1:]*=np.cumprod(s)[:,None]; return q
def mix(A,B,w):
    """rotation between A and B, w 0..1 (scalar or (n,))"""
    w=np.asarray(w,float); return A@exp(log(T_(A)@B)*(w[...,None] if w.ndim else w))
def twist_about(R,a):
    """angle of the twist of R about the unit axis a (R = swing * twist)"""
    q=SR.from_matrix(R).as_quat(); return np.degrees(2*np.arctan2(q[...,:3]@a,q[...,3])+np.pi)%360-180
def frame3(a,b): return np.stack([a,b,np.cross(a,b)],-1)     # columns

# ---- curves ---------------------------------------------------------------------------------------------------------------
def ss(x): x=np.clip(x,0,1); return x*x*(3-2*x)
def mj(x): x=np.clip(x,0,1); return x**3*(10-15*x+6*x*x)      # minimum jerk step
def full(v,n):
    v=np.asarray(v,float); return np.broadcast_to(v,(n,)+v.shape) if v.ndim==0 or v.shape[0]!=n else v
def moves(t,v0,*steps,loop=False):
    """value that rests and moves: steps (start, duration, new value). In a loop the last value must be v0 again"""
    t=np.asarray(t,float); c=np.asarray(v0,float); o=np.zeros(t.shape+c.shape)+c
    for a,d,w in steps: w=np.asarray(w,float); x=mj((t-a)/d); o=o+(w-c)*(x[...,None] if w.ndim else x); c=w
    assert not loop or np.allclose(c,v0),'last value of a loop must equal the first'
    return o
def curve(t,ks,period=None,kind='cubic',ends=None):
    """spline through (time, value) keys. cubic: soft curve, pchip: no overshoot"""
    x=np.array([k[0] for k in ks],float); y=np.array([k[1] for k in ks],float)
    if period is not None:
        if kind=='pchip': xx=np.concatenate([x-period,x,x+period]); yy=np.concatenate([y,y,y]); return PchipInterpolator(xx,yy)(np.mod(t,period))
        x=np.append(x,x[0]+period); y=np.concatenate([y,y[:1]]); return CubicSpline(x,y,bc_type='periodic')(np.mod(np.asarray(t)-x[0],period)+x[0])
    t=np.clip(t,x[0],x[-1])
    if kind=='pchip': return PchipInterpolator(x,y)(t)
    z=np.zeros(y.shape[1:]); return CubicSpline(x,y,bc_type=((1,z if ends is None else ends[0]),(1,z if ends is None else ends[1])))(t)
def wave(p,a,at=0.,skew=0.):
    """a*cos: highest at phase `at` (in cycles); skew > 0 rises slower than it falls"""
    x=2*np.pi*(np.asarray(p)-at); return a*np.cos(x+skew*np.sin(x))
def noise(n,seed,lo=1,hi=6,p=1.):
    """smooth periodic noise over n samples, rms 1; harmonics lo..hi"""
    r=np.random.default_rng(seed); t=np.arange(n)/n; o=np.zeros(n)
    for k in range(lo,hi+1): o+=k**-p*r.normal()*np.cos(2*np.pi*k*t)+k**-p*r.normal()*np.sin(2*np.pi*k*t)
    return o/max(o.std(),1e-9)
# ---- springs --------------------------------------------------------------------------------------------------------------
def spring(u,dt,f,z,loop=True):
    """second order follower of u: natural frequency f (Hz), damping z. Lags, overshoots, comes to rest on u"""
    u=np.asarray(u,float); w0=2*np.pi*f
    if loop:
        w=2*np.pi*np.fft.fftfreq(len(u),dt); H=w0*w0/(w0*w0-w*w+2j*z*w0*w); H=H.reshape((-1,)+(1,)*(u.ndim-1)); return np.real(np.fft.ifft(np.fft.fft(u,axis=0)*H,axis=0))
    x=u[0].copy() if u.ndim>1 else float(u[0]); v=0*x; o=np.empty_like(u); m=4; h=dt/m
    for i in range(len(u)):
        a=u[max(i-1,0)]; b=u[i]
        for k in range(m): g=a+(b-a)*(k+1)/m; v=v+h*(w0*w0*(g-x)-2*z*w0*v); x=x+h*v
        o[i]=x
    return o
def ddt(u,dt,loop=True):
    u=np.asarray(u,float)
    if loop: return (np.roll(u,-1,0)-np.roll(u,1,0))/(2*dt)
    return np.gradient(u,dt,axis=0)
def integrate2(a,dt):
    """periodic double integral of a (zero mean part), zero mean"""
    w=2*np.pi*np.fft.fftfreq(len(a),dt); A=np.fft.fft(a,axis=0); w[0]=1; k=-1/(w*w); k[0]=0; return np.real(np.fft.ifft(A*k.reshape((-1,)+(1,)*(np.ndim(a)-1)),axis=0))
def smooth(u,dt,s,loop=True):
    """gaussian of s seconds"""
    from scipy.ndimage import gaussian_filter1d
    return gaussian_filter1d(np.asarray(u,float),s/dt,axis=0,mode='wrap' if loop else 'nearest')

# ---- two bones ------------------------------------------------------------------------------------------------------------
class Chain:
    """hip-knee-ankle or shoulder-elbow-wrist"""
    def __init__(s,A,B,C):
        s.l1,s.l2=np.linalg.norm(B-A),np.linalg.norm(C-B); s.d1,s.d2=unit(B-A),unit(C-B); s.h=unit(np.cross(s.d1,s.d2)); s.F1,s.F2=frame3(s.h,s.d1),frame3(s.h,s.d2); s.len=s.l1+s.l2
        s.bend=np.degrees(np.arccos(np.clip(s.d1@s.d2,-1,1)))
    def frames(s,h,t,q): return frame3(h,t)@s.F1.T, frame3(h,q)@s.F2.T
    def solve(s,S,W,pole,reach=.9995):
        """root S, target W, pole = where the joint points. Returns joint place, G1, G2, bend angle, distance the target was out of reach"""
        d=W-S; r=np.linalg.norm(d,axis=-1); m=np.clip(r,abs(s.l1-s.l2)*1.01+1e-4,s.len*reach); u=d/np.maximum(r,1e-9)[...,None]; a=(s.l1**2+m*m-s.l2**2)/(2*m); b=np.sqrt(np.maximum(s.l1**2-a*a,0))
        n=pole-u*(pole*u).sum(-1,keepdims=True); n=unit(n); E=S+u*a[...,None]+n*b[...,None]; W2=S+u*m[...,None]; t=(E-S)/s.l1; q=(W2-E)/s.l2; h=np.cross(n,u); G1,G2=s.frames(h,t,q)
        return E,G1,G2,np.degrees(np.arccos(np.clip((t*q).sum(-1),-1,1))),r-m
    def gamma(s,k):  # angle between the first bone and the line root-end for bend k
        k=np.radians(k); return np.degrees(np.arctan2(s.l2*np.sin(k),s.l1+s.l2*np.cos(k)))
    def dist(s,k): return np.sqrt(s.l1**2+s.l2**2+2*s.l1*s.l2*np.cos(np.radians(k)))
    def bend_at(s,r): return np.degrees(np.arccos(np.clip((r*r-s.l1**2-s.l2**2)/(2*s.l1*s.l2),-1,1)))

# ---- person ---------------------------------------------------------------------------------------------------------------
class Person:
    def __init__(s,cid):
        p=D['people'][cid]; s.id=cid; s.name=p['name']; s.height=p['height']; s.J={n:np.array(p['head'][n],float) for n in NAMES}; s.T={n:np.array(p['tail'][n],float) for n in NAMES}; s.M={n:np.array(p['matrix'][n],float) for n in NAMES}
        s.leg={k:Chain(s.J[k+'UpperLeg'],s.J[k+'LowerLeg'],s.J[k+'Foot']) for k in SIDES}; s.arm={k:Chain(s.J[k+'UpperArm'],s.J[k+'LowerArm'],s.J[k+'Hand']) for k in SIDES}; s.L=s.leg['Left'].len; s.A=s.arm['Left'].len
        s.sole={}
        for k in SIDES:
            c=p['contact'][k]; f=np.array(c['forward']); s.sole[k]=dict(heel=np.array(c['heel']),ball=np.array(c['ball']),toe=np.array(c['toe']),fwd=f,lat=np.cross(Z,f),half=c['halfwidth'],yaw=np.degrees(np.arctan2(f[0],-f[1])))
        s.hipz=s.J['LeftUpperLeg'][2]; s.ankle=s.J['LeftFoot'][2]; s.mass=segments(s)
def segments(p):
    """mass points: (bone it rides on, place in the rest pose, share). Winter's table, boots and pack added"""
    J=p.J; m=[('Head',J['Head']+[0,-.01,.07],.081),('UpperChest',.5*(J['UpperChest']+J['Neck'])+[0,-.03,-.02],.216),('Spine',J['Chest']+[0,-.05,0],.139),('Hips',J['Hips']+[0,-.01,.02],.142)]
    for k in SIDES:
        A=lambda a,b,w:J[k+a]*(1-w)+J[k+b]*w
        m+=[(k+'UpperArm',A('UpperArm','LowerArm',.436),.028),(k+'LowerArm',A('LowerArm','Hand',.43),.016),(k+'Hand',J[k+'MiddleProximal'],.007),(k+'UpperLeg',A('UpperLeg','LowerLeg',.433),.10),(k+'LowerLeg',A('LowerLeg','Foot',.433),.0465),(k+'Foot',A('Foot','Toes',.45)-[0,0,.015],.026)]
    if p.id=='d1': m.append(('UpperChest',J['Pack']+[0,.10,-.15],.06))
    if p.id=='d3': m.append(('Hips',J['Bag']-[0,0,.12],.02))
    w=sum(x[2] for x in m); return [(b,np.asarray(q,float),x/w) for b,q,x in m]

# ---- a pose track ---------------------------------------------------------------------------------------------------------
class Track:
    """n frames of the whole skeleton, built from the hips outwards. Missing bones follow their parent"""
    def __init__(s,P,n): s.P=P; s.n=n; s.G={}; s.Q={}; s.loc={}; s.fing={}; s.slide={}
    def hips(s,root,G): s.root=np.broadcast_to(np.asarray(root,float),(s.n,3)).copy(); s.G['Hips']=np.broadcast_to(G,(s.n,3,3)); s.Q['Hips']=s.P.J['Hips']+s.root
    def at(s,b,x):       # world place of a point given in the rest pose, riding on bone b
        if b not in s.G: s.put(b)
        return s.Q[b]+mv(s.G[b],np.asarray(x,float)-s.P.J[b])
    def put(s,b,G=None):
        p=PAR[b]
        if p not in s.G: s.put(p)
        s.Q[b]=s.Q[p]+mv(s.G[p],s.P.J[b]-s.P.J[p]); s.G[b]=s.G[p] if G is None else np.broadcast_to(G,(s.n,3,3))
    def turn(s,b,L):     # rotation relative to the parent
        p=PAR[b]
        if p not in s.G: s.put(p)
        s.put(b,s.G[p]@L)
    def local_axis(s,b,ax,deg): return rot(s.P.M[b][:,ax],deg)     # about the bone's own axis, for turn()
    def finish(s):
        for b in NAMES:
            if b not in s.G: s.put(b)
        return s
    def com(s): return sum(w*s.at(b,q) for b,q,w in s.P.mass)
    def L(s): s.finish(); return {b:(T_(s.G[PAR[b]])@s.G[b] if PAR[b] else s.G[b]) for b in NAMES}
    # -- pieces of a body
    def torso(s,chest,share=((.40,.62,.45),(.32,.20,.30)),act=None):
        """chest: world rotation wanted for UpperChest. share: how much of the way (pitch, roll, yaw) Spine and Chest take"""
        R=log(T_(s.G['Hips'])@chest); a=exp(R*np.array([share[0][0],share[0][1],share[0][2]])); b=exp(R*np.array([share[1][0],share[1][1],share[1][2]])); s.turn('Spine',a); s.turn('Chest',b)
        if act is None: s.put('UpperChest',chest)
        else: h=exp(log(act)*.45); s.put('Chest',h@s.G['Chest']); s.put('UpperChest',act@chest)      # act: what a throw or a blow adds, all of it above the Spine bone so that a chest mask keeps it
    def head(s,G,neck=.5,fore=0.):
        """G: world rotation of the head; fore: the neck reaches forward by this angle, the head stays level"""
        u=s.G['UpperChest']; s.put('Neck',u@exp(log(T_(u)@G)*neck)@rot(X,fore)); s.put('Head',G)
    def clavicle(s,k,up=0.,fwd=0.): g=SG[k]; s.turn(k+'Shoulder',rot(Z,-g*np.asarray(fwd,float))@rot(Y,-g*np.asarray(up,float)))
    def move_arm(s,k,d):
        """slides the root of an arm by d (n,3): only for the first-person arms, whose shoulders nobody sees"""
        s.slide[k]=np.broadcast_to(d,(s.n,3)).copy(); s.Q[k+'Shoulder']=s.Q[k+'Shoulder']+s.slide[k]
    def arm_fk(s,k,ref,flex,abd,turn,elbow,pron=0.,wrist=0.,dev=0.):
        """ref: world rotation the angles are measured in (usually the yaw of the chest). flex + forward, abd + away from the body,
        turn + forearm swings inwards, elbow bend, pron + palm down, wrist + palm flexion, dev + towards the thumb"""
        n=s.n; g=SG[k]; c=s.P.arm[k]; f,a,r,e=[np.radians(full(v,n)) for v in (flex,abd,turn,elbow)]
        if k+'Shoulder' not in s.G: s.put(k+'Shoulder')
        d=np.stack([g*np.sin(a),0*a,-np.cos(a)],-1); h=np.stack([np.cos(a),0*a,g*np.sin(a)],-1); F=rot(X,-np.degrees(f)); d=mv(F,d); h=mv(F,h); h=mv(rot(d,g*np.degrees(r)),h); q=mv(rot(h,-np.degrees(e)),d)
        d,h,q=[mv(ref,v) for v in (d,h,q)]; G1,G2=c.frames(-h,d,q); s.put(k+'UpperArm',G1); s.forearm(k,G2,pron,wrist,dev)
    def forearm(s,k,G2,pron=0.,wrist=0.,dev=0.):
        g=SG[k]; c=s.P.arm[k]; pron,wrist,dev=[full(v,s.n) for v in (pron,wrist,dev)]; M=s.P.M[k+'Hand']; s.put(k+'LowerArm',G2@rot(c.d2,g*pron*.5)); s.put(k+'Hand',G2@rot(c.d2,g*pron)@rot(M[:,2],g*dev)@rot(M[:,0],-wrist))
    def arm_ik(s,k,W,pole,hand=None,pron=0.,wrist=0.,dev=0.,follow=.5,cap=None):
        """wrist to W (n,3); pole: where the elbow points; hand: world rotation of the hand, or None and angles as in arm_fk"""
        c=s.P.arm[k]
        if k+'Shoulder' not in s.G: s.put(k+'Shoulder')
        S=s.at(k+'Shoulder',s.P.J[k+'UpperArm']); W=np.broadcast_to(W,(s.n,3)); E,G1,G2,b,o=c.solve(S,W,np.broadcast_to(pole,(s.n,3)),.997); s.put(k+'UpperArm',G1); s.reach=np.maximum(o,0)
        if hand is None: s.forearm(k,G2,pron,wrist,dev)
        else:
            tw=np.degrees(np.unwrap(np.radians(twist_about(T_(G2)@hand,c.d2)))); tw=tw-360*np.round(np.mean(tw)/360); s.put(k+'LowerArm',G2@rot(c.d2,tw*follow if cap is None else tw-np.clip(tw*(1-follow),-cap,cap))); s.put(k+'Hand',hand)      # cap: the wrist takes no more than this, the forearm the rest. Unwrapped: half of a turn that passes 180 degrees must not jump
        for q in ('HandProp_'+k[0],'Hand_'+k[0]): s.G.pop(q,None); s.Q.pop(q,None)
        if k in s.fing: s.fingers(k,*s.fing[k])      # the fingers ride on the hand: set them again after it has moved
        return b
    def leg_ik(s,k,A,pole):
        c=s.P.leg[k]; H=s.at('Hips',s.P.J[k+'UpperLeg']); K,G1,G2,b,o=c.solve(H,A,np.broadcast_to(pole,(s.n,3))); s.put(k+'UpperLeg',G1); s.put(k+'LowerLeg',G2); return b,o
    def fingers(s,k,curl,spread=0.,thumb=None):
        """curl: 0 = as in the rest pose, 1 = fist; scalar, (n,) or one per finger (index..little)"""
        s.fing[k]=(curl,spread,thumb); n=s.n; g=SG[k]; c=[full(v,n) for v in (curl if isinstance(curl,(list,tuple)) else [curl]*4)]
        for f,cu,sp in zip(FING[1:],c,(-1,-.2,.5,1.2)):
            s.turn(k+f+SEG[0],s.local_axis(k+f+SEG[0],2,-g*sp*(6*(1-cu)*spread-3*cu))@s.local_axis(k+f+SEG[0],0,-78*cu)); s.turn(k+f+SEG[1],s.local_axis(k+f+SEG[1],0,-88*cu)); s.turn(k+f+SEG[2],s.local_axis(k+f+SEG[2],0,-52*cu))
        th=full(c[0]*.8 if thumb is None else thumb,n); s.turn(k+'ThumbProximal',s.local_axis(k+'ThumbProximal',0,-24*th)); s.turn(k+'ThumbIntermediate',s.local_axis(k+'ThumbIntermediate',0,-34*th)); s.turn(k+'ThumbDistal',s.local_axis(k+'ThumbDistal',0,-46*th))
def pick(tr,idx):
    """the frames idx of a track"""
    o=Track(tr.P,len(idx)); tr.finish(); o.root=tr.root[idx]; o.G={k:np.asarray(v)[idx] for k,v in tr.G.items()}; o.Q={k:np.asarray(v)[idx] for k,v in tr.Q.items()}; o.loc={k:np.asarray(v)[idx] for k,v in tr.loc.items()}; o.slide={k:np.asarray(v)[idx] for k,v in tr.slide.items()}; return o
def skin(tr,man):
    """moved vertices of the mannequin, (n,verts,3)"""
    V,W=man['V'].astype(float),man['W'].astype(float); tr.finish(); k=np.argsort(-W,1)[:,:4]; w=np.take_along_axis(W,k,1); w/=w.sum(1,keepdims=True); G=np.stack([tr.G[b] for b in NAMES],1); Q=np.stack([tr.Q[b]+mv(np.eye(3),tr.loc.get(b,np.zeros((tr.n,3)))) for b in NAMES],1); J=np.stack([tr.P.J[b] for b in NAMES]); O=np.zeros((tr.n,len(V),3))
    t=Q-np.einsum('nbij,bj->nbi',G,J)
    for i in range(4): O+=w[None,:,i,None]*(np.einsum('nvij,vj->nvi',G[:,k[:,i]],V)+t[:,k[:,i]])
    return O
def mannequin(cid): z=np.load(os.path.join(RIG,cid+'_mannequin.npz')); return dict(V=z['V'],F=z['F'],W=z['W'])
