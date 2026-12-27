"""under.py d2 PART[,PART..] [cover=jacket] [low=1.5] [gap=.005] [as=d2x]: an inner layer that comes out through the one above it. Every point that lies outside of the cover or closer than gap
under it goes under it, and takes over the weights of the cover there, so that both move together. Points and triangles stay the same ones (Blink still fits).
Without as=... the model itself is written; the one before stays as data/<id>_game_under0.npz and is always the source."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os,shutil; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people')]
import numpy as np
from scipy.spatial import cKDTree
D=(DH_WORK + '/people/data/')
def norm(v): return v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
def weld(V): u,ix=np.unique(np.round(V*1e5).astype(np.int64),axis=0,return_inverse=True); return ix.reshape(-1),len(u)
def closest(p,A,B,C):
    """closest point of triangles (n,3) to p (n,3), as barycentric"""
    ab,ac,ap=B-A,C-A,p-A; d1,d2=(ab*ap).sum(1),(ac*ap).sum(1); bp=p-B; d3,d4=(ab*bp).sum(1),(ac*bp).sum(1); cp=p-C; d5,d6=(ab*cp).sum(1),(ac*cp).sum(1)
    vc=d1*d4-d3*d2; vb=d5*d2-d1*d6; va=d3*d6-d5*d4; den=np.where(np.abs(va+vb+vc)<1e-20,1,va+vb+vc); v,w=vb/den,vc/den; o=np.stack([1-v-w,v,w],1); e=lambda a,b: np.clip(a/np.where(np.abs(b)<1e-20,1,b),0,1)
    def put(m,b): o[m]=b[m]
    z0=np.zeros(len(p)); t=e(d1,d1-d3); put((vc<=0)&(d1>=0)&(d3<=0),np.stack([1-t,t,z0],1)); t=e(d2,d2-d6); put((vb<=0)&(d2>=0)&(d6<=0),np.stack([1-t,z0,t],1)); t=e(d4-d3,(d4-d3)+(d5-d6)); put((va<=0)&(d4>=d3)&(d5>=d6),np.stack([z0,1-t,t],1))
    I=np.eye(3)[:,None]*np.ones((1,len(p),1)); put((d1<=0)&(d2<=0),I[0]); put((d3>=0)&(d4<=d3),I[1]); put((d6>=0)&(d5<=d6),I[2]); return o
def on_cover(P,V,N,W,F):
    """for every point: its closest place on the cover, the normal and the weights there"""
    m=V[F].mean(1); k=cKDTree(m).query(P,k=min(24,len(F)))[1]; best=np.full(len(P),9.); f=np.zeros(len(P),int); b=np.zeros((len(P),3))
    for c in k.T:
        q=closest(P,V[F[c,0]],V[F[c,1]],V[F[c,2]]); x=np.einsum('nk,nkd->nd',q,V[F[c]]); d=np.linalg.norm(P-x,axis=1); t=d<best-1e-9; best[t]=d[t]; f[t]=c[t]; b[t]=q[t]
    I=lambda a: np.einsum('nk,nkd->nd',b,a[F[f]]); return I(V),norm(I(N)),I(W),best
def pieces(F,ix):
    """number of the connected piece for every face"""
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    f=ix[F]; e=np.concatenate([f[:,[0,1]],f[:,[1,2]]]); n=int(ix.max())+1; return connected_components(coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(n,n)),directed=False)[1][f[:,0]]
def under(z,part,cover,low,gap,reach=.035,rounds=3,front=None,top=None):
    names=[str(n) for n in z['names']]; j,c=names.index(part),names.index(cover)
    for l in '012':
        if 'V'+l not in z: continue
        V,N,W,F,G=z['V'+l].astype(float),z['N'+l].astype(float),z['W'+l].astype(float),z['F'+l],z['G'+l]; own=np.unique(F[G==j]); own=own[V[own,2]>low]
        if not len(own): continue
        ix,n=weld(V); Fc=F[G==c]
        if top is not None:                                 # only the loose pieces of the cover that lie wholly above this height: the collar of a jacket, not the jacket
            k=pieces(Fc,np.arange(len(V))); zl=np.full(k.max()+1,9.); np.minimum.at(zl,k,V[Fc][:,:,2].min(1)); Fc=Fc[zl[k]>top]
            if not len(Fc): print('  LOD',l,'no such piece'); continue
        near=V[Fc][:,:,2].max(1)>low-.06; Fc=Fc[near]; mid=V[Fc].mean(1); fn=np.cross(V[Fc[:,1]]-V[Fc[:,0]],V[Fc[:,2]]-V[Fc[:,0]]); axis=np.array([0,np.median(V[np.unique(F[G==names.index('head')])][:,1]) if 'head' in names else 0.,0]); away=mid-axis; away[:,2]=np.maximum(mid[:,2]-1.74,0)*2; outer=(fn*away).sum(1)>0; print('  the cover here:',len(Fc),'faces,',int(outer.sum()),'of them its outer side'); Fc=Fc[outer]; P0=V[own].copy(); P=P0.copy()
        g=ix[own]; ug,inv=np.unique(g,return_inverse=True); Fo=F[G==j]; pos=np.full(n,-1); pos[ug]=np.arange(len(ug)); E=np.concatenate([Fo[:,[0,1]],Fo[:,[1,2]],Fo[:,[2,0]]]); E=pos[ix[E]]; E=E[(E>=0).all(1)]; E=np.concatenate([E,E[:,::-1]])
        first=None
        for r in range(rounds):
            X,Nc,Wc,dist=on_cover(P,V,N,W,Fc); d=((P-X)*Nc).sum(1); need=np.where(dist<reach,np.clip(d+gap,0,reach),0.)           # how far outside, or too close under it
            # points on the rim of the cover: the closest place lies beside them, they are not behind it
            aside=np.linalg.norm((P-X)-d[:,None]*Nc,axis=1); need[aside>.006]=0
            if front is not None: w=np.clip((P0[:,1]-front)/.04,0,1); need*=w*w*(3-2*w)
            S=np.zeros((len(ug),3)); np.maximum.at(S[:,0],inv,need); a=S[:,0].copy(); full=a.copy()
            for _ in range(6):                               # the neighbours follow, or the collar gets a dent
                s=np.zeros(len(ug)); k=np.zeros(len(ug)); np.add.at(s,E[:,0],a[E[:,1]]); np.add.at(k,E[:,0],1); a=np.maximum(full,.9*s/np.maximum(k,1))
            if first is None: first=(d.copy(),need.copy(),Wc,dist.copy(),aside.copy())
            P=P-Nc*a[inv][:,None]
            if need.max()<2e-4: break
        d,need,Wc,dist,aside=first; t=np.clip(1-(np.maximum(-d,0)-.012)/.02,0,1)*(dist<reach)*(aside<.012); t=t*t*(3-2*t)
        if front is not None: w=np.clip((P0[:,1]-front)/.04,0,1); t=t*w*w*(3-2*w)
        m=np.zeros(len(ug)); np.maximum.at(m,inv,t); t=m[inv][:,None]; Wn=W[own]*(1-t)+Wc*t; Wn[Wn<.004]=0; Wn/=Wn.sum(1,keepdims=True)
        # four or five influences, as everywhere
        q=np.argsort(-Wn,1)[:,4:]; np.put_along_axis(Wn,q,0,1); Wn/=Wn.sum(1,keepdims=True)
        moved=np.linalg.norm(P-P0,axis=1); print(f'  LOD{l} {part}: {len(own)} points above {low}; outside of {cover} {int((need>gap).sum())}, at most {1000*np.clip(d,None,reach)[need>0].max() if (need>0).any() else 0:.0f} mm; moved {int((moved>3e-4).sum())}, at most {1000*moved.max():.0f} mm; weights of the cover for {int((t>.5).sum())}')
        V[own]=P; W[own]=Wn; fn=np.cross(V[Fo[:,1]]-V[Fo[:,0]],V[Fo[:,2]]-V[Fo[:,0]]); a=np.zeros((n,3)); o0=np.cross(z['V'+l][Fo[:,1]].astype(float)-z['V'+l][Fo[:,0]],z['V'+l][Fo[:,2]].astype(float)-z['V'+l][Fo[:,0]]); b=np.zeros((n,3))
        for k in range(3): np.add.at(a,ix[Fo[:,k]],fn); np.add.at(b,ix[Fo[:,k]],o0)
        u=np.minimum(moved/.002,1)[:,None]; N[own]=norm(N[own]+u*(norm(a[ix[own]])-norm(b[ix[own]])))      # only what the move has changed
        z['V'+l],z['N'+l],z['W'+l]=V.astype(z['V'+l].dtype),N.astype(z['N'+l].dtype),W.astype(z['W'+l].dtype)
    return z
if __name__=='__main__':
    i=sys.argv[1]; A=dict(a.split('=') for a in sys.argv[3:] if '=' in a); s=D+i+'_game_under0.npz'
    if not os.path.exists(s): shutil.copyfile(D+i+'_game.npz',s)
    z=dict(np.load(s)); print(i)
    for p in sys.argv[2].split(','): z=under(z,p,A.get('cover','jacket'),float(A.get('low',1.5)),float(A.get('gap',.005)),front=float(A['front']) if 'front' in A else None,top=float(A['top']) if 'top' in A else None)
    np.savez(D+A.get('as',i)+'_game.npz',**z)
