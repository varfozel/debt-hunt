"""Raven wing kinematics: where every wing bone goes when the wing is shut, and the way between open and shut."""
from wing import *
AXM=np.array([0,-2.0,20.2+DZ])              # a point on the torso axis
def _radius():
    """distance of the plumage from the torso axis over (a along from the shoulder, angle)"""
    from scipy.interpolate import RegularGridInterpolator,griddata
    S=TAB[::5,::6].reshape(-1,3); o=AXM+AX*((SHO-AXM)@AX); v=S-o; a=v@AX; q=v-np.outer(a,AX); g=np.degrees(np.arctan2(q@NX,q@LX)); r=np.linalg.norm(q,axis=1); ok=(a<7.5); a,g,r=a[ok],g[ok],r[ok]; A=np.arange(-29,7.1,.5); Gd=np.arange(-100,101,4.); X,Y=np.meshgrid(A,Gd,indexing='ij'); z=griddata(np.stack([a,g/8],1),r,(X,Y/8),method='linear'); z2=griddata(np.stack([a,g/8],1),r,(X,Y/8),method='nearest'); z=np.where(np.isfinite(z),z,z2); return RegularGridInterpolator((A,Gd),z,bounds_error=False,fill_value=None)
RAD=_radius()
def polar(p): v=np.asarray(p,float)-(AXM+AX*((SHO-AXM)@AX)); a=v@AX; q=v-a[...,None]*AX; return a,np.degrees(np.arctan2(q@NX,q@LX)),np.linalg.norm(q,axis=-1)
def clear(p):
    a,g,r=polar(p); R=RAD(np.stack([np.clip(a,-29,7),np.clip(g,-100,100)],-1)); return np.where(a<-28.5,9.,r-R)
def radial(g): g=np.radians(g); return LX*np.cos(g)+NX*np.sin(g)
def flank(a,ang,off): return AXM+AX*((SHO-AXM)@AX+a)+radial(ang)*(float(RAD((a,ang)))+off)
def lay(base,ang,L,c,rmin=0.,edge=(1.2,-2.6),t0=.3,nang=None):
    """a stiff feather of length L from base backwards that ends at angle ang round the axis and just clears the plumage by c -> frame"""
    ab,gb,_=polar(base); o=AXM+AX*((SHO-AXM)@AX); t=np.linspace(t0,1,24)
    for r in np.linspace(rmin,9,120):
        lat=radial(ang)*r-(base-o-AX*ab); a=ab-np.sqrt(max(L*L-lat@lat,1)); tip=o+AX*a+radial(ang)*r; y=unit(tip-base); mid=base+(tip-base)*.45; n=radial(polar(mid)[1] if nang is None else nang); n=unit(n-y*(n@y)); x=np.cross(n,y); p=base+(tip-base)*t[:,None]; k=min(clear(p).min()-c,min(clear(p+x*e).min() for e in (-edge[0],-edge[1]))-c+.35)
        if k>=0: break
    return frame(base,tip,n)
def frame(base,to,n): y=unit(to-base); z=unit(n-y*(n@y)); return base,np.stack([np.cross(y,z),y,z],1)
def quat(R):
    q=np.empty(4); t=np.trace(R)
    if t>0: s=np.sqrt(t+1)*2; q[:]=s/4,(R[2,1]-R[1,2])/s,(R[0,2]-R[2,0])/s,(R[1,0]-R[0,1])/s
    else: i=int(np.argmax(np.diag(R))); j,k=(i+1)%3,(i+2)%3; s=np.sqrt(max(1+R[i,i]-R[j,j]-R[k,k],1e-12))*2; q[0]=(R[k,j]-R[j,k])/s; q[1+i]=s/4; q[1+j]=(R[j,i]+R[i,j])/s; q[1+k]=(R[k,i]+R[i,k])/s
    return q
def mat(q):
    w,x,y,z=q/np.linalg.norm(q); return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def slerp(A,B,t):
    a,b=quat(A),quat(B); c=a@b
    if c<0: b,c=-b,-c
    if c>.9995: return mat(a+(b-a)*t)
    w=np.arccos(c); return mat((np.sin((1-t)*w)*a+np.sin(t*w)*b)/np.sin(w))
WB=['Humerus','Forearm','Hand','Sec1','Sec2','Prim1','Prim2','Prim3','Prim4','Scapular']
def tailp(back,x,up): return J[IDX['Tail']]+TD*back+LX*x+TN*up
SEC1=dict(base=44,off=.0,end=60,c=.10,nang=58)      # the innermost flight feathers: base, angle at the tip, clearance, angle that their upper side faces
SHIELD=.50                                  # cm: on the shut wing the shoulder feathers lie over the coverts, not between them
def shut():
    """targets for the left wing in the frame of the resting body -> {bone:(L,t)}"""
    n=radial; F={}
    el=flank(-8.4,42,-1.7); el=SHO+unit(el-SHO)*np.linalg.norm(J[IDX['Forearm_L']]-SHO); wr=flank(.4,-12,-2.9); wr=el+unit(wr-el)*10.8; hd=flank(-7.6,-16,-1.7); hd=wr+unit(hd-wr)*9.5
    F['Humerus']=frame(SHO,el,n(50)); F['Forearm']=frame(el,wr,n(20)); F['Hand']=frame(wr,hd,n(5))
    q=SEC1; F['Sec1']=lay(flank(-8.3,q['base'],q['off']),q['end'],14.4,q['c'],nang=q['nang']); F['Sec2']=lay(flank(-.7,-6,-.85),13,22.9,.24,nang=10)
    F['Prim1']=lay(flank(-.7,-10,-1.40),11,23.4,-.12,nang=10); F['Prim2']=lay(flank(-3.0,-12,-1.20),13,28.2,-.14,rmin=1.8,nang=16); F['Prim3']=lay(flank(-5.8,-15,-.80),17,36.9,-.16,rmin=2.9,nang=24); F['Prim4']=lay(flank(-8.6,-18,-.95),8,20,-.10,nang=24)
    up=n(52)*SHIELD; F['Scapular']=frame(flank(-1.2,86,-.85)+up,flank(-9.5,80,-.55)+up,n(64)); G={}; out={}
    for b,(p,R) in F.items():
        i=IDX[b+'_L']; G[b]=(R@REST[i].T,p)
    G['Chest']=(np.eye(3),J[IDX['Chest']])
    for b in WB:
        i=IDX[b+'_L']; pb='Chest' if b in('Humerus','Scapular') else 'Humerus' if b=='Forearm' else 'Forearm' if b in('Hand','Sec1','Sec2') else 'Hand'; Gp,Qp=G[pb]; Jp=J[IDX[pb if pb=='Chest' else pb+'_L']]; Gb,Qb=G[b]; out[b]=(Gp.T@Gb,Gp.T@(Qb-Qp)-(J[i]-Jp))
    return out
SHUT=shut(); MIR=np.diag([-1.,1,1])
CHAIN={'Humerus':0,'Forearm':1,'Hand':2}
def set_wing(P,s,fold,elev=0.,sweep=0.,twist=0.,bend=(0.,0.),hand=None,fan=0.):
    """fold 0 open .. 1 shut; degrees: elev up, sweep forward, twist leading edge up, bend = forearm and hand up, fan = extra spread of the primaries;
    hand: own fold value for the hand and the primaries"""
    flap=rot(NX,sweep)@rot(AX,-elev)@rot(LX,twist); h=fold if hand is None else hand
    for b in WB:
        L,t=SHUT[b]; f=h if b[:4] in('Hand','Prim') else fold; A=slerp(np.eye(3),L,f); T=t*(smooth(0,1,f) if b!='Scapular' else f)
        if b=='Humerus': A=flap@A
        elif b=='Scapular': A=rot(AX,-.45*elev*(1-fold))@A
        elif b=='Forearm' and bend[0]: A=A@rot(AX,-bend[0])
        elif b=='Hand' and bend[1]: A=A@rot(AX,-bend[1])
        elif fan and b[:4]=='Prim': A=rot(NX,fan*{'1':-.6,'2':-.2,'3':.25,'4':.7}[b[4]])@A
        if s=='R': A=MIR@A@MIR; T=MIR@T
        i=IDX[b+'_'+s]; P.L[i]=A; P.t[i]=T
    return P
def set_tail(P,spread=0.,up=0.,twist=0.,sway=0.):
    """spread: degrees of the outermost feather away from the middle (drawn at 18)"""
    i=IDX['Tail']; P.L[i]=rot(LX,-up)@rot(NX,sway)@rot(TD,twist)@P.L[i]
    for s,sg in (('L',1),('R',-1)): i=IDX['TailFan_'+s]; k=1 if np.cross(LX,TD)@TN>0 else -1; P.L[i]=rot(TN,sg*k*(18.4-spread)*TAILSIGN)
    return P
TAILSIGN=1
def stand(): 
    P=Pose()
    for s in 'LR': set_wing(P,s,1)
    return set_tail(P,3.5)
