import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys; sys.path[:0]=[(DH_WORK + '/people/rig'),(DH_WORK + '/people/lib')]
import numpy as np,json,skel
D=json.load(open((DH_WORK + '/people/rig/skeleton.json'))); N=D['names']; rot=skel.rot
def sticks(p,Q=None,G=None):
    V=[];F=[];n=0
    for k in N:
        a=np.array(p['head'][k]); b=np.array(p['tail'][k]); M=np.array(p['matrix'][k])
        if G is not None:
            q=k if k in G else D['parents'][N.index(k)]; a,b=[Q[q]+G[q]@(x-np.array(p['head'][q])) for x in (a,b)]; M=G[q]@M
        l=np.linalg.norm(b-a); w=max(.004,min(.012,l*.09)); m=a+(b-a)*.2; X,Z=M[:,0]*w,M[:,2]*w; v=[a,m+X,m+Z,m-X,m-Z,b]; V+=v; F+=[[n,n+1,n+2,n+2],[n,n+2,n+3,n+3],[n,n+3,n+4,n+4],[n,n+4,n+1,n+1],[n+5,n+2,n+1,n+1],[n+5,n+3,n+2,n+2],[n+5,n+4,n+3,n+3],[n+5,n+1,n+4,n+4]]; n+=6
    return np.array(V),np.array(F)
for c in ('d1','d3','col'):
    p=D['people'][c]; V,F=sticks(p); F=F[:,:3]; np.savez(f'{DH_WORK}/people/data/q_st_{c}.npz',V=V,F=F); z=np.load(f'{DH_WORK}/people/rig/{c}_mannequin.npz'); np.savez(f'{DH_WORK}/people/data/q_mn_{c}.npz',V=z['V'],F=z['F'])
p=D['people']['d2']; J={k:np.array(v) for k,v in p['head'].items()}; z=np.load((DH_WORK + '/people/rig/d2_mannequin.npz')); X=[1,0,0]
L={'Hips':rot(X,18),'Spine':rot(X,10),'Chest':rot(X,6),'Neck':rot(X,-14),'LeftUpperLeg':rot(X,-95),'LeftLowerLeg':rot(X,95),'LeftFoot':rot(X,-18),'RightUpperLeg':rot(X,-40),'RightLowerLeg':rot(X,85),'RightFoot':rot(X,10),'RightToes':rot(X,-45),'LeftUpperArm':rot(X,-50),'LeftLowerArm':rot(X,-60),'RightUpperArm':rot(X,30),'RightLowerArm':rot(X,-70)}
G,Q=skel.fk(J,L); W=z['W'].astype(float); V=np.zeros_like(z['V'],float)
for i,n in enumerate(N):
    m=W[:,i]>0
    if m.any(): q=n if n in G else D['parents'][i]; V[m]+=W[m,i,None]*((z['V'][m]-J[q])@G[q].T+Q[q])
np.savez((DH_WORK + '/people/data/q_mn_d2.npz'),V=V,F=z['F']); 
