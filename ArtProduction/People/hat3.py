"""hat3.py [do] [rim=.92] [col=.25] [low=.010] [ear=.004]: person 3: the collar of the coat came up through the brim of the hat behind (crouching, climbing, a little in the run), the rims of the ears through the hair.
1. the brim behind takes part in the movement of the neck: when the head goes back, the collar pushes it up, as with a real hat. At rest the hat is as it was
2. the upper edge of the collar behind goes a little with the head and lies a few millimetres lower
3. the ears lie closer to the head, under the hair
Points and triangles stay the same ones, the shape Blink still fits. Source: data/d3_game_under0.npz; result data/d3x_game.npz, with do: data/d3_game.npz"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os,shutil; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people'),(DH_WORK + '/people/rig')]
import numpy as np
from scipy.spatial import cKDTree
from posed import posed,frame
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components as cc
D=(DH_WORK + '/people/data/'); A=dict(rim=.92,col=.25,low=.010,ear=.004); A.update({k:float(v) for k,v in (a.split('=') for a in sys.argv[1:] if '=' in a)})
S=lambda t: (lambda q: q*q*(3-2*q))(np.clip(t,0,1)); norm=lambda v: v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
if not os.path.exists(D+'d3_game_under0.npz'): shutil.copyfile(D+'d3_game.npz',D+'d3_game_under0.npz')
def share(W,k,t):
    """the bone k gets the share t of every point, the others give way; at most four bones"""
    Wn=W*(1-t[:,None]); Wn[:,k]+=t; q=np.argsort(-Wn,1)[:,4:]; np.put_along_axis(Wn,q,0,1); Wn[Wn<.004]=0; return Wn/Wn.sum(1,keepdims=True)
def pieces(V,F,G,names):
    """the points of the brim (upper side and underside) and those of the crown: the hat is sewn from three pieces"""
    f=F[G==names.index('hat')]; u,i=np.unique(f,return_inverse=True); i=i.reshape(-1,3); k,lab=cc(coo_matrix((np.ones(2*len(i)),(np.r_[i[:,0],i[:,1]],np.r_[i[:,1],i[:,2]])),shape=(len(u),)*2),directed=False)
    low=[q for q in range(k) if V[u[lab==q],2].min()<1.5]; return [u[lab==q] for q in low],u[~np.isin(lab,low)]
def frame3(V,F,G,names):
    """from the finest level: axis of the hat, the line where the brim is sewn to the crown, the edge of the brim"""
    B,C=pieces(V,F,G,names); T=cKDTree(V[C]); seam=np.concatenate([V[q][T.query(V[q])[0]<2e-4] for q in B]); c=V[C][V[C][:,2]>np.percentile(V[C][:,2],60)]; O=np.array([(c[:,0].min()+c[:,0].max())/2,(c[:,1].min()+c[:,1].max())/2])
    edge=V[B[0]][cKDTree(V[B[1]]).query(V[B[0]])[0]<2e-4]; edge=edge[cKDTree(seam).query(edge)[0]>.03]; return O,seam,edge
def fields(V,F,G,names,H):
    """how much of the brim, of the collar (functions of the place, so all levels of detail agree)"""
    O,seam,edge=H; brim=np.zeros(len(V)); p=np.unique(np.concatenate(pieces(V,F,G,names)[0])); a,b=cKDTree(seam).query(V[p])[0],cKDTree(edge).query(V[p])[0]; back=(V[p,1]-O[1])/np.maximum(np.hypot(V[p,0]-O[0],V[p,1]-O[1]),1e-6); brim[p]=S(a/(a+b+1e-9)/.9)*S((back-.05)/.6)
    cloth=np.isin(np.arange(len(V)),np.unique(F[np.isin(G,[names.index('jacket'),names.index('sweater')])])); ring=S((V[:,2]-1.383)/.036)*S((V[:,1]+.005)/.05)*cloth*(np.hypot(V[:,0],V[:,1]-.01)<.12); return brim,ring
def make(z,rim,col,low,ear,say=False):
    z={k:np.array(v) for k,v in z.items()}; names=[str(n) for n in z['names']]; bones=[str(b) for b in z['bones']]; O=frame3(z['V0'].astype(float),z['F0'],z['G0'],names)
    if say: print('axis of the hat',np.round(O[0],3),'; seam',len(O[1]),'points, edge',len(O[2]))
    for l in '012':
        if 'V'+l not in z: continue
        V,W,N=z['V'+l].astype(float),z['W'+l].astype(float),z['N'+l].astype(float); F,G=z['F'+l],z['G'+l]; b,c=fields(V,F,G,names,O); W=share(W,bones.index('Neck'),b*rim); W=share(W,bones.index('Head'),c*col); V[:,2]-=low*c
        if ear>0: V,N,said=ears(V,N,F,G,names,ear)
        if say: print(f'LOD{l}: brim {int((b>.02).sum())} points, collar {int((c>.02).sum())}'+(', '+said if ear>0 else ''))
        z['V'+l],z['W'+l],z['N'+l]=V.astype(z['V'+l].dtype),W.astype(z['W'+l].dtype),N.astype(z['N'+l].dtype)
    return z
def ears(V,N,F,G,names,gap):
    """an ear that stands out of the hair goes back towards the skull, the whole ear by the same way, so its shape stays"""
    hd=np.unique(F[G==names.index('head')]); Fh=F[G==names.index('hair')]; m=V[Fh].mean(1); said=[]
    for s in (-1,1):
        e=hd[(s*V[hd,0]>.062)&(V[hd,2]>1.47)&(V[hd,2]<1.60)&(V[hd,1]>-.075)&(V[hd,1]<.03)]
        if not len(e): said.append('no ear'); continue
        # the outermost hair at the height and depth of every point of the ear
        H=m[s*m[:,0]>.03]; T=cKDTree(H[:,1:]); d,k=T.query(V[e][:,1:],k=12); out=np.where(d<.012,s*H[k][:,:,0],-9).max(1); over=np.where(out>0,s*V[e,0]-(out-gap),-9)
        need=np.clip(over,0,None); q=need.max(); t=S((s*V[e,0]-.062)/.012); V[e,0]-=s*q*t; said.append(f'ear {"right" if s<0 else "left"} stood out {1000*max(over.max()-gap,0):.0f} mm, goes in by {1000*q:.0f} mm ({len(e)} points)')
    return V,N,'; '.join(said)
POSES=[f'{c}@{p}' for c,ps in dict(Idle=(.1,),Walk=(.1,.6),Run=(.1,.35,.85),CrouchIdle=(.3,),CrouchWalk=(.1,.6),Climb=(.1,.7),Swing=(.3,.6),Throw=(.6,),Jump=(.5,),Land=(.3,)).items() for p in ps]
def measure(z,poses=POSES,extra=0.):
    """the highest point of collar and sweater over the underside of the brim, in millimetres, pose by pose; extra: the player looks so many degrees further up"""
    names=[str(n) for n in z['names']]; bones=[str(b) for b in z['bones']]; V,W,F,G=z['V0'].astype(float),z['W0'].astype(float),z['F0'],z['G0']; hat=G==names.index('hat'); Fh=F[hat&(V[F][:,:,1].max(1)>-.02)]
    c=np.unique(F[np.isin(G,[names.index('jacket'),names.index('sweater')])]); c=c[(V[c,2]>1.36)&(V[c,1]>.0)&(np.abs(V[c,0])<.12)]; res=[]
    for p in poses:
        Gb,Q,J=frame('d3',p); 
        if extra:
            a=-np.radians(extra)
            def turn(b,share):
                R=np.array([[1,0,0],[0,np.cos(a*share),-np.sin(a*share)],[0,np.sin(a*share),np.cos(a*share)]]); piv=Q[b].copy()
                for q in (['Neck','Head'] if b=='Neck' else ['Head']): Gb[q]=R@Gb[q]; Q[q]=R@(Q[q]-piv)+piv
            turn('Neck',.2); turn('Head',.4)
        def skin(k):
            X=np.zeros((len(k),3))
            for j,b in enumerate(bones):
                w=W[k,j]; o=np.nonzero(w>1e-5)[0]
                if len(o): X[o]+=w[o,None]*((V[k[o]]-J[b])@Gb[b].T+Q[b])
            return (X/W[k].sum(1,keepdims=True)-Q['Head'])@Gb['Head']+J['Head']
        u,inv=np.unique(Fh,return_inverse=True); H=skin(u)[inv.reshape(-1,3)]; L=skin(c); a0,b0,c0=H[:,0],H[:,1],H[:,2]; d1,d2=b0[:,:2]-a0[:,:2],c0[:,:2]-a0[:,:2]; den=d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0]; ok=np.abs(den)>1e-9; best=-9.
        for x in L:
            q=x[:2]-a0[:,:2]; s=(q[:,0]*d2[:,1]-q[:,1]*d2[:,0])/np.where(ok,den,1); t=(d1[:,0]*q[:,1]-d1[:,1]*q[:,0])/np.where(ok,den,1); m=ok&(s>=0)&(t>=0)&(s+t<=1)
            if m.any(): best=max(best,x[2]-(a0[m,2]+s[m]*(b0[m,2]-a0[m,2])+t[m]*(c0[m,2]-a0[m,2])).min())
        res.append(1000*best)
    return np.array(res)
if __name__=='__main__':
    z0=dict(np.load(D+'d3_game_under0.npz')); f=lambda r: ' '.join(f'{v:6.1f}' for v in r); print('poses  ',' '.join(f'{p[:6]:>6s}' for p in POSES)); print('before ',f(measure(z0)))
    if 'grid' in sys.argv:
        for rim,col,low in ((.5,.2,.008),(.75,.2,.008),(.9,.2,.008),(.75,.35,.008),(.9,.35,.01),(.75,.2,.015)):
            z=make(z0,rim,col,low,0); print(rim,col,low,'\n       ',f(measure(z)),'\n  up 30',f(measure(z,extra=30)))
    else:
        z=make(z0,A['rim'],A['col'],A['low'],A['ear'],True); print('after  ',f(measure(z)),'\nup 30  ',f(measure(z,extra=30))); np.savez(D+'d3x_game.npz',**z)
        if 'do' in sys.argv: np.savez(D+'d3_game.npz',**z); print('written: d3_game.npz')
