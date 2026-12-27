"""hide.py ID PART [cover=scarf,jacket] [low=1.3] [as=d4x] [say] [behind] [push] [rounds=1]: faces of an inner layer that are seen only because they come out through the cover go away.
Rays from all sides in the poses of the clips: a face counts as honestly seen, or as poking, when the outside of the cover lies less than 3 cm behind it.
behind: everything seen from behind counts as poking (a corner in a gap of the scarf).
Source data/<id>_game.npz (the one before stays as data/<id>_game_hide0.npz and is always the source); points stay, so Blink still fits."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os,shutil; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people'),(DH_WORK + '/people/rig')]
import numpy as np
from geo import BVH
from posed import posed
from scipy.spatial import cKDTree
D=(DH_WORK + '/people/data/'); i=sys.argv[1]; part=sys.argv[2]; A=dict(a.split('=') for a in sys.argv[3:] if '=' in a); cov=A.get('cover','jacket').split(','); low=float(A.get('low',1.3)); STEP=float(A.get('step',.004))
norm=lambda v: v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
s0=D+i+'_game_hide0.npz'
if not os.path.exists(s0): shutil.copyfile(D+i+'_game.npz',s0)
z=dict(np.load(s0)); names=[str(n) for n in z['names']]; bones=[str(b) for b in z['bones']]; V,N,W,F,G=z['V0'].astype(float),z['N0'].astype(float),z['W0'].astype(float),z['F0'],z['G0']; j=names.index(part); c=[names.index(q) for q in cov if q in names]
F_all=F.copy(); lost=np.zeros(len(F),bool); push=[]; mid=V[F].mean(1)
for turn in range(int(A.get('rounds',1))):      # what lies behind the part that went is looked at again; a face that went is folded to a point, the rays do not see it
    F=np.where(lost[:,None],F_all[:,:1],F_all); on=(G==j)&(V[F_all][:,:,2].min(1)>low)&~lost; near=np.unique(F_all[on]); L=np.zeros(len(F)); P=np.zeros(len(F)); depth=np.zeros(len(F)); where={}
    for spec in ['rest']+[f'{a}@{p}' for a,ps in dict(Run=(.1,.35,.6,.85),Walk=(.1,.6),CrouchWalk=(.1,.6),Idle=(.1,.6),Climb=(.1,.4,.7),Swing=(.3,.6),Throw=(.3,.6),Jump=(.5,),HoldLight=(0.,),Warm=(.5,)).items() for p in ps]:
        try: X=V if spec=='rest' else posed(i.replace('x',''),spec)(V,N,W,bones)[0]
        except Exception as e: print('no pose',spec,str(e)[:50]); continue
        b=BVH(X,F); fn=norm(np.cross(X[F[:,1]]-X[F[:,0]],X[F[:,2]]-X[F[:,0]])); m=X[near].mean(0); half=np.linalg.norm(X[near]-m,axis=1).max()+.01
        for el in (-20,5,30,55):
            for az in range(0,360,20):
                a_,e_=np.radians(az),np.radians(el); f=-np.array([np.sin(a_)*np.cos(e_),-np.cos(a_)*np.cos(e_),np.sin(e_)]); r=norm(np.cross(f,[0,0,1.])); u=np.cross(r,f); g=np.arange(-half,half,STEP); A_,B_=np.meshgrid(g,g); O=m-f*2+r*A_.reshape(-1,1)+u*B_.reshape(-1,1); Dr=np.broadcast_to(f,O.shape); t,k,ba=b.ray(O,Dr,0.,5.); h=np.nonzero((k>=0)&np.isin(k,np.nonzero(on)[0]))[0]
                if not len(h): continue
                k1=k[h]; t2,k2,_=b.ray(O[h]+f*(t[h]+3e-4)[:,None],Dr[h],0.,.03); bad=np.zeros(len(h),bool); g2=k2>=0; bad[g2]=np.isin(G[k2[g2]],c)&((fn[k2[g2]]@f)<0)
                if 'behind' in sys.argv and 95<az<265: bad[:]=True      # nothing of this part belongs to the picture from behind
                np.add.at(L,k1[~bad],1); np.add.at(P,k1[bad],1); np.maximum.at(depth,k1[bad],np.where(k2[bad]>=0,t2[bad]*np.abs(fn[k2[bad]]@f),0)); w=(spec,az,el); where[w]=int(bad.sum())
                if 'push' in sys.argv and el<=30 and 35<=min(az,360-az)<=150 and bad.any(): bb=ba[h[bad]]; push.append(np.c_[np.einsum('nk,nkd->nd',bb.astype(float),V[F[k1[bad]]]),t2[bad]*np.abs(fn[k2[bad]]@f)])
    top=sorted(where.items(),key=lambda q:-q[1])[:5]; print(i,part,'faces above',low,int(on.sum()),'; seen honestly',int((L>0).sum()),'; poking',int((P>0).sum()),'; worst views (cm2):',[(k,round(n*(STEP*100)**2,1)) for k,n in top])
    new=(P>0)&((L<=.25*P)|(('behind' in sys.argv)&(mid[:,1]>-.02)))&~lost; lost|=new; print('   round',turn+1,': go',int(new.sum()))
    if not new.any(): break
gone=lost; both=(P>0)&~gone; F=F_all; m=mid
for nme,q in (('go',gone),('stay although they poke',both)):
    if q.any(): print('  ',nme,int(q.sum()),'x',np.round([m[q,0].min(),m[q,0].max()],3),'y',np.round([m[q,1].min(),m[q,1].max()],3),'z',np.round([m[q,2].min(),m[q,2].max()],3),'deepest %.1f mm'%(1000*depth[q].max()),'area %.1f cm2'%(5e3*np.linalg.norm(np.cross(V[F[q,1]]-V[F[q,0]],V[F[q,2]]-V[F[q,0]]),axis=1).sum()))
if push:
    # what stays and still shows at the sides goes towards the neck, softly, by the depth it stood out and 4 mm more
    Q=np.concatenate(push); R=.02
    # only spots: small islands in a side view, away from the edge of the opening in front (there the collar rightly lies over the cloth)
    ok=(np.abs(Q[:,0])>.045)&(Q[:,1]>float(A.get('back',-.078)))&(Q[:,3]<.014); print('   pushing: places',int(ok.sum()),'of',len(Q),'x',np.round([Q[ok,0].min(),Q[ok,0].max()],3),'y',np.round([Q[ok,1].min(),Q[ok,1].max()],3),'z',np.round([Q[ok,2].min(),Q[ok,2].max()],3),'stand out by up to %.1f mm'%(1000*Q[ok,3].max())); Q=Q[ok]; T2=cKDTree(Q[:,:3])
    for l in '012':
        if 'V'+l not in z: continue
        Vl=z['V'+l].astype(float); o=np.unique(z['F'+l][z['G'+l]==j]); mv=np.zeros(len(o))
        for a_,(v,near_) in enumerate(zip(Vl[o],T2.query_ball_point(Vl[o],R))):
            if near_: d_=np.linalg.norm(Q[near_,:3]-v,axis=1); q_=1-d_/R; mv[a_]=((Q[near_,3]+.003)*np.minimum(1.6*q_,1)).max()
        way=np.stack([-Vl[o,0],-.035-Vl[o,1],np.zeros(len(o))],1); way/=np.maximum(np.linalg.norm(way,axis=1,keepdims=True),1e-6); Vl[o]+=way*np.minimum(mv,.012)[:,None]; z['V'+l]=Vl.astype(z['V'+l].dtype); print('   LOD',l,'pushed',int((mv>3e-4).sum()),'points by at most %.1f mm'%(1000*min(mv.max(),.012)))
if gone.any():
    T=cKDTree(m[gone]); K=cKDTree(m[(G==j)&(L>0)])
    for l in '012':
        if 'F'+l not in z: continue
        Fl,Gl,Vl=z['F'+l],z['G'+l],z['V'+l].astype(float); q=(Gl==j); ml=Vl[Fl].mean(1); d=T.query(ml)[0]; kd=K.query(ml)[0]; out=gone if l=='0' else q&(d<.012*int(l))&(d<kd); z['F'+l],z['G'+l],z['M'+l]=Fl[~out],Gl[~out],z['M'+l][~out]; print('   LOD',l,part,int(q.sum()),'- goes',int(out.sum()),'; the whole figure',len(z['F'+l]))
if 'say' not in sys.argv: np.savez(D+A.get('as',i)+'_game.npz',**z); print('written',A.get('as',i))
