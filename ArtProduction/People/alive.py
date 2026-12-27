"""alive.py ID... [k=1]: a face that is the same left and right and has its eyes wide open reads as a doll. Lids at rest a little lowered, not both alike, one brow and one corner of the mouth
of its own, nose and chin a hair off the middle. The shapes of brows and mouth are expression units of the free MakeHuman kit (CC0), everything is a few millimetres, k= more or less of it.
Source: data/<id>_game_alive0.npz and data/<id>_blink_alive0.npz (made from the present files at the first run); result: data/<id>_game.npz, data/<id>_blink.npz. Points and triangles stay the same ones.
The lids: Blink stands for the whole way from open to shut and BlinkArc lifts them round the ball. Of that way the part w is now the rest. The way that is left ends where the old one did: B' = (1-w)B - 4w(1-w)A (the arc of what is left, (1-w)^2 A, is not written: the game knows only Blink)"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys; sys.path[:0]=[(DH_WORK + '/people'),(DH_WORK + '/people/lib')]
import numpy as np, os, shutil, blink, body, head
from geo import BVH
D=(DH_WORK + '/people/data/')
# lids: left, right (0 open, 1 shut) | units of the kit: name, side it is for (0 both), how much | nose and chin to his left, mm
FACE=dict(
 d1=dict(lid=(.02,.09),units=[('eyebrows-left-down',0,.30),('eyebrows-right-inner-up',0,.45),('mouth-depression',1,.35)],nose=-1.6,chin=1.5),
 d2=dict(lid=(.17,.10),units=[('eyebrows-right-down',0,.45),('eyebrows-left-extern-up',0,.35),('mouth-corner-puller',-1,.18),('mouth-depression',1,.25)],nose=1.7,chin=-1.8),
 d3=dict(lid=(.17,.25),units=[('eyebrows-left-inner-up',0,.55),('eyebrows-right-down',0,.30),('mouth-depression',-1,.40)],nose=1.2,chin=1.6),
 d4=dict(lid=(.20,.13),units=[('eyebrows-left-down',0,.40),('eyebrows-right-extern-up',0,.40),('mouth-corner-puller',1,.16)],nose=-1.2,chin=-1.5),
 col=dict(lid=(.0,.08),units=[('eyebrows-right-down',0,.40),('eyebrows-left-extern-up',0,.30),('mouth-depression',1,.45)],nose=1.6,chin=-1.4))
sm=lambda a,b,x: (lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1)); n1=lambda v: v/np.maximum(np.linalg.norm(v,axis=1,keepdims=True),1e-12)
def normals(V,F):
    """of the shape, the same for all corners at one place"""
    _,g=np.unique(np.round(V,6),axis=0,return_inverse=True); g=g.ravel(); q=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); n=np.zeros((g.max()+1,3)); [np.add.at(n,g[F[:,k]],q) for k in range(3)]; return n1(n[g])
def rot(a,b,x):
    """turns x as a turns to b"""
    c=np.cross(a,b); d=(a*b).sum(1,keepdims=True); return x*d+np.cross(c,x)+c*(c*x).sum(1,keepdims=True)/np.maximum(1+d,1e-3)
def alive(cid,k=1.):
    f=FACE[cid]; G0,L0=D+f'{cid}_game_alive0.npz',D+f'{cid}_blink_alive0.npz'
    for a,b in ((D+f'{cid}_game.npz',G0),(D+f'{cid}_blink.npz',L0)):
        if not os.path.exists(b): shutil.copyfile(a,b)
    z=dict(np.load(G0)); q=dict(np.load(L0)); names=[str(x) for x in z['names']]; ih,ie=names.index('head'),names.index('eyes'); hair=names.index('hair')
    b=body.Body(cid); P=b.P; F,_,I=head.topo(b); m=(I==7)|(I==1)|(I==3); bv=BVH(P,F[m]); V0=z['V0'].astype(float); FE=z['F0'][z['G0']==ie]; eyes=[blink.Ball(V0[np.unique(FE)],s) for s in (1,-1)]; mid=(eyes[0].c+eyes[1].c)/2
    d=np.zeros_like(P); half=sm(-.006,.006,P[:,0])
    for n,side,a in f['units']: d+=blink.target(n,len(P))*(k*a*(half if side>0 else 1-half if side<0 else np.ones(len(P))))[:,None]
    face=(np.abs(P[:,0])<.012)&(P[:,2]<mid[2]-.015)&(P[:,2]>mid[2]-.060)&(P[:,1]<mid[1]); tip=P[face][np.argmin(P[face][:,1])]; low=mid[2]-.115
    r=P-tip; d[:,0]+=.001*k*f['nose']*np.exp(-(r[:,0]/.020)**2-(r[:,1]/.026)**2-(r[:,2]/.020)**2)
    d[:,0]+=.001*k*f['chin']*np.exp(-((P[:,2]-low)/.030)**2)*sm(mid[1]+.075,mid[1]+.02,P[:,1])
    d*=np.prod([sm(.0165,.0245,np.linalg.norm(P-e.c,axis=1)) for e in eyes],axis=0)[:,None]; d[P[:,2]<mid[2]-.16]=0
    print(cid,'nose tip',np.round(tip,3),'eyes',np.round(mid,3),'most of the face %.1f mm'%(1000*np.linalg.norm(d,axis=1).max()),'lids',f['lid'])
    joint=[np.asarray(b.J['LeftEye' if np.asarray(b.J['LeftEye'])[0]*e.sd>0 else 'RightEye'],float) for e in eyes]; sight=[blink.Sight(V0,FE[V0[FE].mean(1)[:,0]*e.sd>0],e,j) for e,j in zip(eyes,joint)]; old={}
    for li in range(3):
        V=z[f'V{li}'].astype(float); G,Fa=z[f'G{li}'],z[f'F{li}']; iv=np.unique(Fa[(G==ih)|(G==hair)]); U=np.zeros_like(V); t,w,dist=bv.near(V[iv]); U[iv]=(np.asarray(w)[...,None]*d[F[m][t]]).sum(1); fh=Fa[G==ih]; hv=np.unique(fh)
        if li<2:
            B=q[f'B{li}'].astype(float); A,_=blink.arc(V,B,fh,eyes,sight,head.lap(V,fh)); s=np.where(V[:,0]>0,f['lid'][0],f['lid'][1])[:,None]*k; U+=s*B+4*s*(1-s)*A; q[f'B{li}']=((1-s)*B-4*s*(1-s)*A).astype(np.float32); q.pop(f'A{li}',None)
            if li==0: old=dict(V=V,F=fh,U=U.copy())
        else: # far away: the lids of the finest one
            t2,w2,_=BVH(old['V'],old['F']).near(V[hv]); near=np.min([np.linalg.norm(V[hv]-e.c,axis=1) for e in eyes],axis=0)<.03; U[hv[near]]=((np.asarray(w2)[...,None]*old['U'][old['F'][t2]]).sum(1))[near]
        a,c=normals(V,fh),normals(V+U,fh); N=z[f'N{li}'].astype(float); mv=hv[np.linalg.norm(a[hv]-c[hv],axis=1)>1e-4]; N[mv]=n1(rot(a[mv],c[mv],N[mv])); z[f'N{li}']=N.astype(z[f'N{li}'].dtype); z[f'V{li}']=(V+U).astype(z[f'V{li}'].dtype)
        print('  LOD',li,'points moved',int((np.linalg.norm(U,axis=1)>5e-5).sum()),'most %.1f mm'%(1000*np.linalg.norm(U,axis=1).max()),'normals turned',len(mv))
    np.savez(D+f'{cid}_game.npz',**z); np.savez(D+f'{cid}_blink.npz',**q)
if __name__=='__main__':
    k=float(next((a[2:] for a in sys.argv[1:] if a.startswith('k=')),1))
    for c in [a for a in sys.argv[1:] if '=' not in a]: alive(c,k)
