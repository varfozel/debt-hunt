"""Raven skeleton: 43 bones. Rotations are written as deltas in the axes of the rest pose, so forward kinematics is
G[b]=G[parent]@L[b], head[b]=head[parent]+G[parent]@(J[b]-J[parent]+t[b]) and a vertex goes to sum w (G (v-J)+head)."""
from body import *
AX=np.array([0,np.cos(np.radians(27)),np.sin(np.radians(27))]); NX=np.array([0,-AX[2],AX[1]]); LX=np.array([1.,0,0])   # body axis, back normal, left
SHO=np.array([3.5,3.6,26.7+DZ])            # left shoulder joint
def wp(X,Y,Z=0,side=1):
    """wing plane (X out, Y forward along the body axis, Z up from the wing) -> model"""
    X,Y,Z=np.broadcast_arrays(np.asarray(X,float),np.asarray(Y,float),np.asarray(Z,float)); p=SHO+X[...,None]*LX+Y[...,None]*AX+Z[...,None]*NX
    return p if side>0 else p*[-1,1,1]
ELB=np.array([7.6,-4.0]); WRI=ELB+10.8*np.array([np.cos(np.radians(27)),np.sin(np.radians(27))]); TIP=WRI+9.5*np.array([np.cos(np.radians(-6)),np.sin(np.radians(-6))])
EYE=np.array([1.76,12.15-SH,36.40+DZ]); EYE_R=.72
def f2(a,h,x=0): p=bill(a,h); return np.array([x,p[0],p[1]])
TD=np.array([0,-np.cos(np.radians(32)),-np.sin(np.radians(32))]); TN=np.array([0,TD[2],-TD[1]])         # tail direction and its upper side
B={}                                     # name: parent, head, tail, z axis
U=np.array([0,0,DZ])
def bone(n,p,h,t,z): B[n]=(p,np.asarray(h,float),np.asarray(t,float),np.asarray(z,float))
def up_(n,p,h,t,z): bone(n,p,np.asarray(h,float)+U,np.asarray(t,float)+U,z)      # drawn before the body was lowered
up_('Body',None,(0,-4.2,19.2),(0,.4,21.6),NX); up_('Chest','Body',(0,.4,21.6),(0,3.6,25.6),NX)
up_('Neck1','Chest',(0,3.6,25.6),(0,5.8,29.0),(0,-.84,.54)); up_('Neck2','Neck1',(0,5.8,29.0),(0,7.3,32.0),(0,-.9,.45)); up_('Neck3','Neck2',(0,7.3,32.0),(0,8.7,34.6),(0,-.88,.47))
up_('Head','Neck3',(0,8.7,34.6),(0,12.5,35.3),(0,-.18,.98)); bone('Jaw','Head',f2(-2.0,-.38),f2(6.5,-.6),(0,BH[0],BH[1])); up_('Throat','Neck3',(0,9.6,31.4),(0,10.9,28.6),(0,.9,.42))
up_('Tail','Body',(0,-12.2,16.7),np.array([0,-12.2,16.7])+TD*9,TN)
for s,sg in (('L',1),('R',-1)):
    m=np.array([sg,1,1.])
    def b2(n,p,h,t,z): bone(n+'_'+s,p if p in ('Body','Chest','Head','Tail') else p+'_'+s,np.asarray(h,float)*m,np.asarray(t,float)*m,np.asarray(z,float)*m)
    b2('Lid','Head',EYE,EYE+np.array([1.,.12,.05]),(0,0,1))
    b2('TailFan','Tail',np.array([.85,-13.0,16.05])+U,np.array([.85,-13.0,16.05])+U+TD*8+np.array([1.4,0,0]),TN)
    b2('Scapular','Chest',wp(-.6,-.8,.6),wp(-1.2,-8.5,1.0),NX)
    b2('Humerus','Chest',wp(0,0),wp(*ELB),NX); b2('Forearm','Humerus',wp(*ELB),wp(*WRI),NX); b2('Hand','Forearm',wp(*WRI),wp(*TIP),NX)
    b2('Thigh','Body',(2.1,-4.1,16.8),(2.75,2.5,15.0),(.5,-.4,.8)); b2('Shin','Thigh',(2.75,2.5,15.0),(2.9,-3.5,6.8),(.0,.85,-.5)); b2('Tarsus','Shin',(2.9,-3.5,6.8),(3.1,-.55,1.05),(0,.9,.42))
    b2('Toes','Tarsus',(3.1,-.55,1.05),(3.4,3.4,.7),(0,0,1)); b2('Hallux','Tarsus',(3.05,-.75,1.0),(2.85,-3.2,.6),(0,0,1))
# --- flight feathers (wing plane): base, angle back from straight out, length. P1..P10 on the hand, S1..S10 on the forearm ----
def along(a,b,d,off): u=(b-a)/np.linalg.norm(b-a); n=np.array([u[1],-u[0]]); return a+u*d+n*off
P_D=[.45,1.25,2.1,3.0,3.95,4.95,5.95,7.0,8.1,9.1]; P_A=[74,64.5,55.5,46.5,37.5,29,21.5,15,9,3.5]; P_L=[23.4,24.6,26.2,28.2,31.2,35.4,36.9,36.4,33.4,20.0]
S_D=[.75,1.8,2.85,3.9,4.95,6.0,7.05,8.1,9.15,10.2]; S_A=[81,85,87.5,89.5,91,93,95.5,99,104.5,112]; S_L=[22.9,22.5,22.1,21.7,21.3,20.7,19.9,18.6,16.8,14.4]
PF=[(along(WRI,TIP,d,.30),a,l) for d,a,l in zip(P_D,P_A,P_L)]; SF=[(along(WRI,ELB,d,-.42),a,l) for d,a,l in zip(S_D,S_A,S_L)]
def fdir(a): return np.array([np.cos(np.radians(a)),-np.sin(np.radians(a))])
PB=[0,3,6,9]; SB=[0,9]                    # feathers that own a fan bone: P1,P4,P7,P10 and S1,S10
for s,sg in (('L',1),('R',-1)):
    m=np.array([sg,1,1.])
    for k,i in enumerate(PB): b_,a_,l_=PF[i]; bone(f'Prim{k+1}_{s}','Hand_'+s,wp(*b_)*m,wp(*(b_+fdir(a_)*l_*.5))*m,NX*m)
    for n,i in (('Sec1',9),('Sec2',0)): b_,a_,l_=SF[i]; bone(f'{n}_{s}','Forearm_'+s,wp(*b_)*m,wp(*(b_+fdir(a_)*l_*.5))*m,NX*m)
ORDER=['Body','Chest','Neck1','Neck2','Neck3','Head','Jaw','Throat','Lid_L','Lid_R','Tail','TailFan_L','TailFan_R']+[f'{n}_{s}' for s in 'LR' for n in ('Scapular','Humerus','Forearm','Sec1','Sec2','Hand','Prim1','Prim2','Prim3','Prim4')]+[f'{n}_{s}' for s in 'LR' for n in ('Thigh','Shin','Tarsus','Toes','Hallux')]
assert sorted(ORDER)==sorted(B) and len(ORDER)==43
IDX={n:i for i,n in enumerate(ORDER)}; PAR=[-1 if B[n][0] is None else IDX[B[n][0]] for n in ORDER]; J=np.array([B[n][1] for n in ORDER]); JT=np.array([B[n][2] for n in ORDER])
def _rest():
    R=np.zeros((43,3,3))
    for i,n in enumerate(ORDER): y=unit(JT[i]-J[i]); z=B[n][3]; z=unit(z-y*(z@y)); R[i]=np.stack([np.cross(y,z),y,z],1)
    return R
REST=_rest()                              # columns: x,y,z axis of the bone; x,f,z space is left handed when f=-y, see to_blender
def W(**k):
    w=np.zeros(43)
    for n,x in k.items(): w[IDX[n]]=x
    return w
def wv(n,names):
    """list of (name, array n) -> (n,43)"""
    A=np.zeros((n,43))
    for k,x in names: A[:,IDX[k]]+=x
    return A
class Pose:
    def __init__(s): s.L=np.broadcast_to(np.eye(3),(43,3,3)).copy(); s.t=np.zeros((43,3))
    def rot(s,n,axis,deg): i=IDX[n]; s.L[i]=rot(axis,deg)@s.L[i]; return s
    def fk(s):
        G=np.zeros((43,3,3)); Q=np.zeros((43,3))
        for i in range(43):
            p=PAR[i]
            if p<0: G[i]=s.L[i]; Q[i]=J[i]+s.t[i]
            else: G[i]=G[p]@s.L[i]; Q[i]=Q[p]+G[p]@(J[i]-J[p]+s.t[i])
        return G,Q
def skin(V,N,Wt,G,Q):
    M=np.einsum('vb,bij->vij',Wt,G); T=np.einsum('vb,bi->vi',Wt,Q-np.einsum('bij,bj->bi',G,J)); return np.einsum('vij,vj->vi',M,V)+T,unit(np.einsum('vij,vj->vi',M,N))
def to_blender(V): V=np.asarray(V,float); return np.stack([V[...,0],-V[...,1],V[...,2]],-1)*CM
