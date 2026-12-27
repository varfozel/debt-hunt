# finished clothes (grids) -> game meshes at any density, visibility, texture islands
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import numpy as np, json
from scipy.sparse import coo_matrix, diags
from scipy.sparse.csgraph import connected_components
from scipy.ndimage import map_coordinates
from geo import BVH, raster, vnormals
DATA=(DH_WORK + '/people/data'); BL=2     # visibility blocks per cell: shared by all LODs
def samp(A,x,y):
    """bilinear at fractional node positions, A (nu,nv,d), x,y same shape"""
    A=np.asarray(A,float); A=A[...,None] if A.ndim==2 else A; return np.stack([map_coordinates(A[...,k],[x,y],order=1,mode='nearest') for k in range(A.shape[-1])],-1)
class Piece:
    def __init__(s,cid,name,mv=None,rims=(),flips=(),split=0,iron=0):
        """rims: (new grid name, grid, edge, from cell, to cell, thickness, depth inside in cells): turned edges with an inner strip"""
        z=np.load(f'{DATA}/{cid}_{name}.npz'); i=json.loads(str(z['info'])); s.cid,s.name,s.info=cid,name,i; s.N=2**i['level']; s.g=i['grids']; s.w=i['welds']; s.mv=mv or {}; s.mu={}; s.rp={}
        for k,g in enumerate(s.g): g['X']=z[f'X{k}'].astype(float); g['R']=z[f'R{k}'].astype(float)
        if split: s.split(split)
        s.ix={g['name']:k for k,g in enumerate(s.g)}
        for g in s.g: g['flip']=int(g['flip'])^int(g['name'] in flips)
        s.isrim=set(); s.base=s.build(); s.nmain=len(s.g)
        if iron:    # heavy cloth: no creases smaller than a finger
            X=s.low(iron)
            for k,g in enumerate(s.g): g['X']=X[s.iw[s.off[k]:s.off[k]+(g['cu']*s.N+1)*(g['cv']*s.N+1)]].reshape(g['X'].shape)
            s.base=s.build()
        for r in rims: s.rim(*r)
        s.build()
    def split(s,k):
        """sleeves in two pieces: the k rows next to the cuff keep the name S, the rest becomes U and may have coarser texture; both are painted as the one whole panel ('as', 'R0')"""
        n=k*s.N; new=[]
        for g in s.g:
            if g['name'][0]!='S': continue
            u=dict(g,name='U'+g['name'][1:],cv=g['cv']-k,X=g['X'][:,n:],R=g['R'][:,n:],R0=g['R']); u['as']=g['name']; new.append(u); g.update(cv=k,R0=g['R'],X=g['X'][:,:n+1],R=g['R'][:,:n+1])
        t={u['as']:u['name'] for u in new}; W=[]
        for a,ea,ra,b,eb,rb,rev in s.w:
            if a in t and ea in 'LR': assert b in t and list(ra)==[0,None]; W+=[[a,ea,ra,b,eb,rb,rev],[t[a],ea,ra,t[b],eb,rb,rev]]
            else: W.append([t[a] if a in t and ea=='T' else a,ea,ra,t[b] if b in t and eb=='T' else b,eb,rb,rev])
        s.g+=new; s.w=W+[[a,'T',[0,None],b,'B',[0,None],False] for a,b in t.items()]
    def build(s):
        off,ix,nv=s.ids(s.N,full=True); s.off,s.iw,s.nw=off,ix,nv; X=np.concatenate([g['X'].reshape(-1,3) for g in s.g]); s.Xw=s.avg(ix,nv,X); Q=[]
        for k,g in enumerate(s.g): Q.append(s.quads(g,s.N,s.N)+off[k])
        s.Qw=ix[np.concatenate(Q)]; s.Fw=np.concatenate([s.Qw[:,[0,1,2]],s.Qw[:,[0,2,3]]]); s.Nw=vnormals(s.Xw,s.Fw); e=np.concatenate([s.Fw[:,[0,1]],s.Fw[:,[1,2]],s.Fw[:,[2,0]]]); lo,hi=e.min(1),e.max(1); k=lo.astype(np.int64)*nv+hi; u,c=np.unique(k,return_counts=True); a,b=u//nv,u%nv; s.E=np.stack([a,b],1); s.Eb=s.E[c==1]
        def op(E): A=coo_matrix((np.ones(2*len(E)),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),shape=(nv,nv)).tocsr(); d=np.asarray(A.sum(1)).ravel(); return diags(1/np.maximum(d,1))@A,d
        s.S,_=op(s.E); Sb,d=op(s.Eb); s.border=d>0; D=diags(s.border.astype(float)); s.S=(diags((~s.border).astype(float))@s.S+D@Sb).tocsr(); return dict(Xw=s.Xw,S=s.S,iw=ix,off=off)
    def rim(s,name,grid,e,a,b,thick,depth,rows=1):
        """turned edge (first cell) and an inner strip `depth` cells deep; its faces look inwards"""
        g=s.g[s.ix[grid]]; b=(g['cv'] if e in 'LR' else g['cu']) if b is None else b; nd=max(1,int(np.ceil(depth-1e-6))); s.rp[name]=(grid,e,a,b,thick,depth,nd); X,R=s.rimshape(g['X'],g['R'],g,e,a,b,thick,depth,nd); fl=bool(g['flip'])^(e in 'BR'); R[...,0]*=-1 if fl else 1
        q=dict(name=name,src=grid,cu=b-a,cv=1+nd,flip=int(fl),X=X,R=R); s.ix[name]=len(s.g); s.g.append(q); s.isrim.add(name); s.mv={**s.mv,name:rows}; r=s.rows(g,99) if e in 'LR' else 99; s.mu={**s.mu,name:r}; s.w=s.w+[[name,'B',[0,None],grid,e,[a,b],False]]
    def rimshape(s,X,R,g,e,a,b,thick,depth,nd):
        N=s.N; n=np.cross(np.gradient(X,axis=0),np.gradient(X,axis=1)); n/=np.maximum(np.linalg.norm(n,axis=-1,keepdims=True),1e-12); n=-n if g['flip'] else n; Y=X-n*thick
        if e in 'LR': Xe,Ye,Re=X,Y,R
        else: Xe,Ye,Re=[q.transpose(1,0,2) for q in (X,Y,R)]
        if e in 'RT': Xe,Ye,Re=Xe[::-1],Ye[::-1],Re[::-1]
        sl=slice(a*N,b*N+1); Xe,Ye,Re=Xe[:,sl],Ye[:,sl],Re[:,sl]; t=np.arange(N+1)/N; edge=Xe[0]; ny=(Ye-Xe)[0]; out=edge-Xe[min(2,len(Xe)-1)]; out/=np.maximum(np.linalg.norm(out,axis=1,keepdims=True),1e-9)
        A=np.stack([edge+ny*(1-np.cos(q*np.pi/2))*.5+ny*.5*q+out*thick*.35*np.sin(q*np.pi) for q in t],1); k=np.arange(1,nd*N+1)/nd*depth; B=np.stack([Ye[min(int(q),len(Ye)-1)]*(1-q%1)+Ye[min(int(q)+1,len(Ye)-1)]*(q%1) for q in k],1); L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(Re[0],axis=0),axis=1))]; dw=np.linalg.norm(Re[min(int(depth*N),len(Re)-1)]-Re[0],axis=1).mean(); W=np.r_[t*thick*1.6,thick*1.6+k/(depth*N)*dw]
        return np.concatenate([A,B],1),np.stack(np.broadcast_arrays(L[:,None],W[None]),-1).astype(float)
    @staticmethod
    def avg(ix,nv,A): n=np.maximum(np.bincount(ix,minlength=nv),1); return np.stack([np.bincount(ix,A[:,k],nv)/n for k in range(A.shape[1])],1)
    @staticmethod
    def quads(g,m,mv,nv=None):
        nu,nv=g['cu']*m+1,nv or g['cv']*mv+1; I=np.arange(nu*nv).reshape(nu,nv); q=np.stack([I[:-1,:-1],I[1:,:-1],I[1:,1:],I[:-1,1:]],-1).reshape(-1,4); return q[:,[0,3,2,1]] if g['flip'] else q
    def rows(s,g,m,full=False): return m if full else min(m,s.mv.get(g['name'],s.mv.get(g['name'][:-1],s.mv.get(g['name'][:1],m))))
    def vpos(s,g,m,full=False):
        """rows of a grid in cells. The inside of a turned edge takes the rows of the cloth it lines, so it never comes through"""
        if full or g['name'] not in s.rp: r=s.rows(g,m,full); return np.arange(g['cv']*r+1)/r
        q,e,a,b,th,dp,nd=s.rp[g['name']]; h=s.g[s.ix[q]]; k=s.rows(h,m) if e in 'BT' else s.cols(h,m); j=np.arange(1,int(dp*k+1e-6)+1)/(k*dp)*nd; return np.r_[0,1,1+(j if len(j) else np.array([nd]))]
    def cols(s,g,m,full=False): return m if full else min(m,s.mu.get(g['name'],m))
    def ids(s,m,full=False):
        """welded vertex numbers at m cells per pattern cell"""
        off=[];n=0; R=[s.rows(g,m,full) for g in s.g]; C=[s.cols(g,m,full) for g in s.g]
        NV=[len(s.vpos(g,m,full)) for g in s.g]
        for g,q,c in zip(s.g,NV,C): off.append(n); n+=(g['cu']*c+1)*q
        def edge(name,e,rg):
            k=s.ix[name]; g=s.g[k]; r=R[k]; c=C[k]; nu,nv=g['cu']*c+1,NV[k]; I=off[k]+np.arange(nu*nv).reshape(nu,nv); q={'B':I[:,0],'T':I[:,-1],'L':I[0,:],'R':I[-1,:]}[e]; d=c if e in 'BT' else r; a,b=rg; b=(len(q)-1)//d if b is None else b; return q[int(a*d):int(b*d)+1]
        P=[]
        for a,ea,ra,b,eb,rb,rev in s.w:
            x,y=edge(a,ea,ra),edge(b,eb,rb); y=y[::-1] if rev else y; assert len(x)==len(y),(s.name,a,ea,b,eb,len(x),len(y)); P.append(np.stack([x,y],1))
        P=np.concatenate(P) if P else np.zeros((0,2),int); _,l=connected_components(coo_matrix((np.ones(len(P)),(P[:,0],P[:,1])),shape=(n,n)),directed=False); return off,l,l.max()+1
    def low(s,n,A=None): # low pass over the welded surface
        X=s.Xw if A is None else A
        for _ in range(n): X=.5*X+.5*(s.S@X)
        return X
    def fine(s,k,A): g=s.g[k]; nu,nv=g['cu']*s.N+1,g['cv']*s.N+1; return np.asarray(A)[s.iw[s.off[k]:s.off[k]+nu*nv]].reshape(nu,nv,-1)
    def lod(s,m,smooth,keep=None,W=None):
        """mesh with m cells per pattern cell; keep: per grid visible blocks. Returns dict: V (welded), Q (corner -> grid node), node arrays"""
        off,ix,nv=s.ids(m); X=s.base['Xw']; XG=[]
        for _ in range(smooth): X=.5*X+.5*(s.base['S']@X)
        for k,g in enumerate(s.g):
            if k<s.nmain: a=s.base['off'][k]; nu,n2=g['cu']*s.N+1,g['cv']*s.N+1; XG.append(X[s.base['iw'][a:a+nu*n2]].reshape(nu,n2,3))
            else: q,e,a,b,th,dp,nd=s.rp[g['name']]; XG.append(s.rimshape(XG[s.ix[q]],s.g[s.ix[q]]['R'],s.g[s.ix[q]],e,a,b,th*(1 if smooth<8 else 1.4 if smooth<30 else 2),dp,nd)[0])
        V=[];ST=[];G=[];Rr=[];WW=[];Q=[];gq=[]
        for k,g in enumerate(s.g):
            c=s.cols(g,m); vp=s.vpos(g,m); a,b=np.meshgrid(np.arange(g['cu']*c+1)/c,vp,indexing='ij'); x,y=a*s.N,b*s.N; V.append(samp(XG[k],x,y).reshape(-1,3)); Rr.append(samp(g['R'],x,y).reshape(-1,2)); ST.append(np.stack([a,b],-1).reshape(-1,2)); G.append(np.full(a.size,k))
            if W is not None: WW.append(samp(s.fine(k,W),x,y).reshape(-1,W.shape[1]))
            q=s.quads(g,c,None,len(vp))+off[k]
            if keep is not None: st=ST[-1][q-off[k]].mean(1); q=q[keep[k][np.minimum((st[:,0]*BL).astype(int),keep[k].shape[0]-1),np.minimum((st[:,1]*BL).astype(int),keep[k].shape[1]-1)]]
            Q.append(q); gq.append(np.full(len(q),k))
        o=dict(V=s.avg(ix,nv,np.concatenate(V)),ix=ix,Q=np.concatenate(Q),gq=np.concatenate(gq),st=np.concatenate(ST),R=np.concatenate(Rr),gn=np.concatenate(G))
        if W is not None: o['W']=s.avg(ix,nv,np.concatenate(WW))
        return o
    def blocks(s,vis,grow):
        """vis: per welded fine vertex visible yes/no; grow: keep everything closer than this to something visible"""
        from scipy.spatial import cKDTree
        d=np.full(s.nw,9.); 
        if vis.any(): d,_=cKDTree(s.Xw[vis]).query(s.Xw,distance_upper_bound=grow*1.01)
        ok=d<=grow; o=[]
        for k,g in enumerate(s.g):
            a=s.fine(k,ok.astype(float))[...,0]>.5; n=s.N//BL; bu,bv=g['cu']*BL,g['cv']*BL; m=np.zeros((bu,bv),bool)
            for i in range(n+1):
                for j in range(n+1): m|=a[i:i+bu*n:n][:bu,j:j+bv*n:n][:,:bv]
            o.append(m)
        return o
