"""Hare skeleton: 30 bones. Rotations are deltas in the axes of the resting (standing) pose, as with the raven: G[b]=G[parent]@L[b],
head[b]=head[parent]+G[parent]@(J[b]-J[parent]+t[b]), a vertex goes to sum w (G (v-J)+head)."""
from shape import *
LX=np.array([1.,0,0]); FW=np.array([0,1.,0]); UP=np.array([0,0,1.]); B={}
def bone(n,p,h,t,z): B[n]=(p,np.asarray(h,float),np.asarray(t,float),np.asarray(z,float))
S0,S1,S2,S3,S4,S5,S6=[np.array([0,y,z]) for y,z in ((-14.2,21.9),(-9.6,23.1),(-3.6,23.2),(2.8,22.6),(9.8,22.2),(13.9,24.9),(17.0,28.3))]
bone('Hips',None,S0,S1,UP); bone('Spine1','Hips',S1,S2,UP); bone('Spine2','Spine1',S2,S3,UP); bone('Chest','Spine2',S3,S4,UP); bone('Neck1','Chest',S4,S5,(0,-.55,.83)); bone('Neck2','Neck1',S5,S6,(0,-.74,.67))
bone('Head','Neck2',S6,hp(8.0,0),HU); bone('Jaw','Head',hp(2.9,-1.2),hp(7.8,-2.2),HU); bone('Nose','Head',hp(8.0,.1),hp(9.9,.3),HU)
for s,sg in (('L',1),('R',-1)):
    m=np.array([sg,1,1.]); b2=lambda n,p,h,t,z: bone(n+'_'+s,p if p in('Hips','Chest','Head') else p+'_'+s,np.asarray(h,float)*m,np.asarray(t,float)*m,np.asarray(z,float)*m)
    b2('Ear1','Head',EAR-EART*.4,EAR+EART*5.2,EARN); b2('Ear2','Ear1',EAR+EART*5.2,EAR+EART*EARL-EARN*1.0,EARN)
    b2('Scapula','Chest',(2.6,7.2,23.4),SHO,(0,.93,.36)); b2('Arm','Scapula',SHO,ELB,(0,.7,-.7)); b2('Forearm','Arm',ELB,WRI,(0,.96,.28)); b2('Paw','Forearm',WRI,FTOE,(0,.6,.8))
    b2('Thigh','Hips',HIP,KNEE,(0,.74,.67)); b2('Shin','Thigh',KNEE,HOCK,(0,-.55,.83)); b2('Foot','Shin',HOCK,BALL,(0,.54,.84)); b2('Toes','Foot',BALL,HTOE,UP)
bone('Tail','Hips',(0,-18.0,22.7),(0,-25.0,24.4),UP)
ORDER=['Hips','Spine1','Spine2','Chest','Neck1','Neck2','Head','Jaw','Nose','Tail']+[f'{n}_{s}' for s in 'LR' for n in ('Ear1','Ear2','Scapula','Arm','Forearm','Paw','Thigh','Shin','Foot','Toes')]
NB=len(ORDER); assert sorted(ORDER)==sorted(B) and NB==30
IDX={n:i for i,n in enumerate(ORDER)}; PAR=[-1 if B[n][0] is None else IDX[B[n][0]] for n in ORDER]; J=np.array([B[n][1] for n in ORDER]); JT=np.array([B[n][2] for n in ORDER])
MIR=[IDX[n[:-1]+{'L':'R','R':'L'}[n[-1]]] if n[-2]=='_' else i for i,n in enumerate(ORDER)]
def _rest():
    R=np.zeros((NB,3,3))
    for i,n in enumerate(ORDER): y=unit(JT[i]-J[i]); z=B[n][3]; z=unit(z-y*(z@y)); R[i]=np.stack([np.cross(y,z),y,z],1)
    return R
REST=_rest()
class Pose:
    def __init__(s): s.L=np.broadcast_to(np.eye(3),(NB,3,3)).copy(); s.t=np.zeros((NB,3))
    def rot(s,n,axis,deg): i=IDX[n]; s.L[i]=rot(axis,deg)@s.L[i]; return s
    def fk(s):
        G=np.zeros((NB,3,3)); Q=np.zeros((NB,3))
        for i in range(NB):
            p=PAR[i]
            if p<0: G[i]=s.L[i]; Q[i]=J[i]+s.t[i]
            else: G[i]=G[p]@s.L[i]; Q[i]=Q[p]+G[p]@(J[i]-J[p]+s.t[i])
        return G,Q
def skin(V,N,Wt,G,Q):
    M=np.einsum('vb,bij->vij',Wt,G); T=np.einsum('vb,bi->vi',Wt,Q-np.einsum('bij,bj->bi',G,J)); return np.einsum('vij,vj->vi',M,V)+T,unit(np.einsum('vij,vj->vi',M,N))
if __name__=='__main__': np.savez('rig0.npz',names=np.array(ORDER),parent=np.array(PAR),J=J,JT=JT,Z=REST[:,:,2]); print('bones',NB)
