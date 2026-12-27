"""trim.py d4 [part=sweater] [try]: repairs an inner layer in the finished model. Takes away the triangles that hang on the arms and lie
under the jacket for good, and turns the rest outward (the export had turned it inside out: the covered side "sees" less than the hollow one).
UVs and textures stay as they are. try: writes data/<id>x_game.npz only, to look at it first."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,numpy as np
D=(DH_WORK + '/people/data/')
def repair(i,part='sweater',to=None):
    """i: d1..d4; called by make.py at its end, harmless when it runs twice"""
    f=f'{D}{i}_game.npz'; z=dict(np.load(f)); names=[str(n) for n in z['names']]; bones=[str(b) for b in z['bones']]
    if part not in names: return
    arm=[k for k,b in enumerate(bones) if 'Arm' in b or 'Hand' in b]; j=names.index(part)
    for l in '012':
        V,N,W,F,G=z['V'+l].astype(float),z['N'+l].astype(float),z['W'+l],z['F'+l],z['G'+l]; hang=W[:,arm].sum(1); drop=(G==j)&((hang[F].max(1)>.12)|(np.abs(V[F][:,:,0]).max(1)>.14)); q=np.nonzero((G==j)&~drop)[0]
        c=V[F[q]].mean(1); mid=np.median(V[np.unique(F[q])],0); n=np.cross(V[F[q,1]]-V[F[q,0]],V[F[q,2]]-V[F[q,0]]); out=(n[:,0]*c[:,0]+n[:,1]*(c[:,1]-mid[1])); top=c[:,2]>np.quantile(c[:,2],.97); bad=(out<0)&~top
        F=F.copy(); F[q[bad]]=F[q[bad]][:,[0,2,1]]
        # normals of this part anew, over points that lie on each other
        u,ix=np.unique(np.round(V*1e5).astype(np.int64),axis=0,return_inverse=True); ix=ix.reshape(-1); a=np.zeros((len(u),3)); n=np.cross(V[F[q,1]]-V[F[q,0]],V[F[q,2]]-V[F[q,0]])
        for k in range(3): np.add.at(a,ix[F[q,k]],n)
        p=np.unique(F[q]); N[p]=a[ix[p]]/np.maximum(np.linalg.norm(a[ix[p]],axis=1),1e-12)[:,None]
        keep=~drop; used=np.unique(F[keep]); new=np.full(len(V),-1); new[used]=np.arange(len(used)); print(f'LOD{l}: {part} {int((G==j).sum())} -> {len(q)}, turned {int(bad.sum())}, all {len(F)} -> {int(keep.sum())}')
        z['N'+l]=N.astype(z['N'+l].dtype); z['F'+l]=new[F[keep]].astype(F.dtype); z['G'+l]=G[keep]; z['M'+l]=z['M'+l][keep]
        for k in ('V','N','UV','W'): z[k+l]=z[k+l][used]
    np.savez(to or f,**z)
if __name__=='__main__':
    i=sys.argv[1]; repair(i,next((a[5:] for a in sys.argv if a.startswith('part=')),'sweater'),f'{D}{i}x_game.npz' if 'try' in sys.argv else None)
