"""Poses of the hare. All angles of trunk, neck and head are given against the ground (degrees, nose up +), not against the parent bone: that is how one sees them.
Legs are solved from the place of the foot. x to the left, y forward, z up, centimetres."""
from skel import *
import sys
SOLE=dict(H=.47,F=.45)                                                                                             # how high the standing soles were modelled above zero: feet go down by this much
I_=IDX; l_=lambda a,b:float(np.linalg.norm(np.asarray(b)-np.asarray(a))); TH_,SH_,MT_=l_(HIP,KNEE),l_(KNEE,HOCK),l_(HOCK,BALL); UA_,FA_=l_(SHO,ELB),l_(ELB,WRI); FP0=float(np.degrees(np.arctan2(HOCK[2]-BALL[2],BALL[1]-HOCK[1])))
MASS=[('Hips',(0,-14,20.3),.21),('Spine1',(0,-6.8,20),.13),('Spine2',(0,-.4,19.4),.15),('Chest',(0,7,19.2),.18),('Neck2',(0,14.5,25),.055),('Head',tuple(hp(5,-.3)),.075)]+[(f'{b}_{s}',tuple(lerp(J[I_[f'{b}_{s}']],JT[I_[f'{b}_{s}']],.45)),m) for s in 'LR' for b,m in (('Thigh',.055),('Shin',.017),('Foot',.008),('Arm',.014),('Forearm',.006))]
MI=np.array([I_[a] for a,_,_ in MASS]); MP=np.array([b for _,b,_ in MASS],float); MM=np.array([c for *_,c in MASS]); MM/=MM.sum(); COM0=(MP*MM[:,None]).sum(0)
def R3(p=0,y=0,r=0): return rot(UP,-y)@rot(LX,p)@rot(FW,r)                                                         # nose up, turn to the left, lean to the left
def fr(d,h): d=unit(d); h=unit(h-d*(h@d)); return np.stack([h,d,np.cross(h,d)],1)                                   # along the bone, axis of the hinge
def two(H,A,l1,l2,side,out,sgn):
    """two bones from H towards A; the joint lies in front of the line (sgn 1, knee) or behind it (-1, elbow), whichever way the leg points"""
    v=A-H; d=np.linalg.norm(v); f=np.cross(side,unit(v)); pole=unit(f)*sgn+out; m=(l1+l2)*.997; lo=abs(l1-l2)*1.04; e=v/max(d,1e-6); d=float(np.clip(d,lo,m)); a=(l1*l1-l2*l2+d*d)/(2*d); h=np.sqrt(max(l1*l1-a*a,0)); p=unit(pole-e*(pole@e)); return H+e*a+p*h,H+e*d
TRUNK=('Hips','Spine1','Spine2','Chest','Neck1','Neck2','Head')
DEF=dict(y=0.,z=0.,x=0.,ep=0.,es=0.,er=0.,eq=0.,jaw=0.,nose=0.,tp=0.,ty=0.)
for b in TRUNK: DEF.update({b+k:0. for k in 'pyr'})
for s in 'LR': DEF.update({k+s:0. for k in ('ep','es','er','eq')}); DEF.update({'hy'+s:float(BALL[1]),'hx'+s:float(BALL[0]),'hz'+s:0.,'hp'+s:0.,'hw'+s:0.,'ht'+s:0.,'hk'+s:0.,'fy'+s:float(PAW[1]),'fx'+s:float(PAW[0]),'fz'+s:0.,'fp'+s:0.,'fw'+s:0.,'hang'+s:0.,'gy'+s:0.,'gz'+s:0.,'gx'+s:0.,'gp'+s:0.,'sc'+s:0.,'el'+s:0.})
def solve(q,info=None):
    """numbers -> Pose. hy hx hz: ball of the hind foot (off its resting height), hp: heel above flat (0 = sole on the ground), hw: foot turned out, ht: toes bent down, hk: knee out.
    fy fx fz fp fw: the same for the fore paw; hang 1: the paw hangs from the chest instead (gy gz gx gp). com: (y,z) puts the centre of mass there instead of the hips"""
    q={**DEF,**q}; P=Pose(); G={}; W=[R3(q[b+'p'],q[b+'y'],q[b+'r']) for b in TRUNK]
    for b,g in zip(TRUNK,W): G[b]=g
    for a,b in zip(TRUNK[1:],TRUNK[:-1]): P.L[I_[a]]=G[b].T@G[a]
    P.L[I_['Hips']]=G['Hips']; P.L[I_['Jaw']]=rot(LX,-q['jaw']); P.L[I_['Nose']]=rot(LX,q['nose']); P.L[I_['Tail']]=rot(LX,q['tp'])@rot(UP,q['ty'])
    for s,g in (('L',1),('R',-1)):
        m=np.array([g,1,1.]); t=EART*m; ax=EARS*m; nn=np.cross(ax,t); e=q['ep']+q['ep'+s]; P.L[I_['Ear1_'+s]]=rot(LX,e)@rot(FW,(q['es']+q['es'+s])*g)@rot(t,(q['er']+q['er'+s])*g); P.L[I_['Ear2_'+s]]=rot(LX,q['eq']+q['eq'+s])
    P.t[0]=[q['x'],q['y'],q['z']]
    for it in range(3 if 'com' in q else 1):
        legs(P,q,info); G_,Q_=P.fk()
        if 'com' not in q: break
        c=np.einsum('nij,nj->ni',G_[MI],MP-J[MI])+Q_[MI]; c=(c*MM[:,None]).sum(0); P.t[0][1:]+=np.array(q['com'])-c[1:]
    if 'com' in q: legs(P,q,info)
    return P
def legs(P,q,info=None):
    for b in ('Thigh','Shin','Foot','Toes','Scapula','Arm','Forearm','Paw'):
        for s in 'LR': P.L[I_[b+'_'+s]]=np.eye(3)
    G,Q=P.fk()
    for s,g in (('L',1),('R',-1)):
        m=np.array([g,1,1.]); ih,ik,ia,ib=(I_[b+'_'+s] for b in ('Thigh','Shin','Foot','Toes')); H=Q[ih]; T=np.array([q['hx'+s]*g,q['hy'+s],BALL[2]-SOLE['H']+q['hz'+s]]); yaw=rot(UP,q['hw'+s]*g); hp_=q['hp'+s]-1.5
        for k in range(60):                                                                                        # leg too short: the heel comes up, the toes stay
            a=np.radians(hp_); A=T+yaw@np.array([0,-np.cos(a),np.sin(a)])*MT_
            if np.linalg.norm(A-H)<=(TH_+SH_)*.985 or hp_>118: break
            hp_+=2.
        K,A2=two(H,A,TH_,SH_,G[0][:,0],G[0][:,0]*(.10+q['hk'+s])*g,1); T2=A2+unit(T-A)*MT_; ax=np.cross(K-H,A2-K); ax=unit(ax) if np.linalg.norm(ax)>1e-6 else G[0][:,0]; ax=ax*np.sign(ax@G[0][:,0]); f0=lambda a,b,c:fr(b-a,c); r0=unit(np.cross((KNEE-HIP)*m,(HOCK-KNEE)*m)); r0=r0*np.sign(r0[0])
        g1=fr(K-H,ax)@fr((KNEE-HIP)*m,r0).T; g2=fr(A2-K,ax)@fr((HOCK-KNEE)*m,r0).T; fa=unit(yaw@LX); g3=fr(T2-A2,fa)@fr((BALL-HOCK)*m,LX).T; g4=yaw@rot(LX,-q['ht'+s]); P.L[ih]=G[0].T@g1; P.L[ik]=g1.T@g2; P.L[ia]=g2.T@g3; P.L[ib]=g3.T@g4
        if info is not None: info.setdefault('hind'+s,[]).append((hp_,float(np.linalg.norm(T2-T)),float(np.degrees(np.arccos(np.clip(unit(H-K)@unit(A2-K),-1,1)))),float(np.linalg.norm(A-H)/(TH_+SH_))))
        ic=I_['Chest']; Gc,Qc=G[ic],Q[ic]; iu,ie,iw,ip=(I_[b+'_'+s] for b in ('Scapula','Arm','Forearm','Paw')); C=lambda p:Gc@(np.asarray(p)*m-J[ic])+Qc; h=q['hang'+s]; pg=np.array([q['fx'+s]*g,q['fy'+s],PAW[2]-SOLE['F']+q['fz'+s]]); yw=rot(UP,q['fw'+s]*g); fp=q['fp'+s]
        for k in range(40):                                                                                        # paw too far: it rolls over the toes
            gp=yw@rot(LX,-fp); piv=FTOE*m*[1,1,0]+np.array([0,0,.35]); W=pg+yw@((FTOE-PAW)*m)*[1,1,0]+[0,0,FTOE[2]-PAW[2]]; W=W+gp@((WRI-FTOE)*m); S0=C(SHO); reach=unit(W-S0)@Gc[:,1]; sc=np.clip(27*reach+q['sc'+s],-28,28); gs=Gc@rot(LX,sc); S=C(SCAP)+gs@((SHO-SCAP)*m)
            if h>0 or np.linalg.norm(W-S)<=(UA_+FA_)*.985 or fp>80: break
            fp+=2.5
        if h>0: Wh=C(WRI+np.array([q['gx'+s],q['gy'+s],q['gz'+s]])); gh=Gc@rot(LX,-q['gp'+s]); W=W*(1-h)+Wh*h; gp=slerp(gp,gh,h); gs=Gc@rot(LX,sc*(1-h)+q['sc'+s]*h); S=C(SCAP)+gs@((SHO-SCAP)*m)
        E,W2=two(S,W,UA_,FA_,Gc[:,0],Gc[:,0]*(.10+q['el'+s])*g,-1); ax=np.cross(E-S,W2-E); ax=unit(ax) if np.linalg.norm(ax)>1e-6 else Gc[:,0]; ax=ax*np.sign(ax@Gc[:,0]); r0=unit(np.cross((ELB-SHO)*m,(WRI-ELB)*m)); r0=r0*np.sign(r0[0]); g1=fr(E-S,ax)@fr((ELB-SHO)*m,r0).T; g2=fr(W2-E,ax)@fr((WRI-ELB)*m,r0).T
        P.L[iu]=Gc.T@gs; P.L[ie]=gs.T@g1; P.L[iw]=g1.T@g2; P.L[ip]=g2.T@gp
        if info is not None: info.setdefault('fore'+s,[]).append((fp,float(np.linalg.norm(W2-W)),float(np.degrees(np.arccos(np.clip(unit(S-E)@unit(W2-E),-1,1)))),float(np.linalg.norm(W-S)/(UA_+FA_))))
SCAP=np.array([2.6,7.2,23.4])
def slerp(a,b,w):
    from scipy.spatial.transform import Rotation as Ro
    d=Ro.from_matrix(a.T@b).as_rotvec(); return a@Ro.from_rotvec(d*w).as_matrix()
def com(P): G,Q=P.fk(); c=np.einsum('nij,nj->ni',G[MI],MP-J[MI])+Q[MI]; return (c*MM[:,None]).sum(0)
def posed(D,P): G,Q=P.fk(); V,N=skin(D['V'],D['N'],D['W'],G,Q); return V,N
def seen(l=0):
    """level with a colour for every corner, for quick pictures"""
    import cv2
    D=dict(np.load(f'lod{l}.npz')); V,F=D['V'],D['T']; g=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); w=(g*D['N'][F].mean(1)).sum(1)<0; F=F.copy(); F[w]=F[w][:,::-1]; D['T']=F; I=cv2.GaussianBlur(cv2.imread('tex/Hare_BaseColor.png'),(0,0),5)[...,::-1]/255.; h,w=I.shape[:2]; D['C']=I[np.clip(((1-D['UV'][:,1])*h).astype(int),0,h-1),np.clip((D['UV'][:,0]*w).astype(int),0,w-1)]*1.25; return D
