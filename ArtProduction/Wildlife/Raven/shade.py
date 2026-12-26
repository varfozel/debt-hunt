"""One light over the resting bird: shoulder feathers, coverts and the cards of the breast side each have a flat face of their own, and where two such
patches meet on the shut wing the light jumps. Their normals are therefore turned, feather by feather, towards the closed outline of the resting
bird; the curve of every single feather stays."""
from tuck import *
from scipy.ndimage import gaussian_filter
from scipy.interpolate import RegularGridInterpolator
Ea=np.arange(-24,7.01,.5); Eg=np.arange(-48,92.1,4.)
SHARE={'scapular':.85,'covert':.70,'shoulder':.70,'secondary':.35}; MOST=12.      # no feather turns further than this (degrees): the open wing has to look right as well
_E=None
def envelope():
    """normals of the smoothed outline over (a, angle), from the finest level"""
    global _E
    if _E is not None: return _E
    from model import lod0
    M=lod0(); D=M.done(); X=shutpos(D['V'],D['W']); H=np.zeros((len(Ea),len(Eg))); c=0
    for n,a,b,t in D['part']:
        T=D['T'][c:c+t]; c+=t
        if n not in SHARE and n!='primary': continue
        if X[T.ravel(),0].mean()<0: continue
        p,o=samples(X,D['UV'],T); p=p[o]; a_,g,_r=polar(p); h=np.clip(clear(p),0,3); i,j=np.round((a_-Ea[0])/.5).astype(int),np.round((g-Eg[0])/4).astype(int); k=(i>=0)&(i<len(Ea))&(j>=0)&(j<len(Eg)); np.maximum.at(H,(i[k],j[k]),h[k])
    H2=np.concatenate([H,H[:,-2::-1]],1); H2=gaussian_filter(H2,(3.2,3.4),mode='nearest')[:,:len(Eg)]                 # the other side of the back mirrors this one
    A_,G_=np.meshgrid(Ea,Eg,indexing='ij'); R_=RAD(np.stack([A_,G_],-1))+H2; R_=gaussian_filter(np.concatenate([R_,R_[:,-2::-1]],1),(1.5,1.5),mode='nearest')[:,:len(Eg)]
    P_=AXM+AX*((SHO-AXM)@AX+A_[...,None])+(LX*np.cos(np.radians(G_))[...,None]+NX*np.sin(np.radians(G_))[...,None])*R_[...,None]; da=np.gradient(P_,axis=0); dg=np.gradient(P_,axis=1); N=np.cross(da,dg); N=unit(N); N*=np.sign((N*(LX*np.cos(np.radians(G_))[...,None]+NX*np.sin(np.radians(G_))[...,None])).sum(-1,keepdims=True)); N[:,-1]=unit(N[:,-1]*[0,1,1.])
    _E=RegularGridInterpolator((Ea,Eg),N,bounds_error=False,fill_value=None); return _E
def soften(D):
    """new normals for a level (dictionary with V N W T part)"""
    E=envelope(); V,N,Wt=D['V'],D['N'].copy(),D['W']; X=shutpos(V,Wt); c=0; Mx=np.einsum('vb,bij->vij',Wt,G)            # chest and wing bones of the resting pose
    for n,a,b,t in D['part']:
        t=int(t); T=D['T'][c:c+t]; c+=t; k=SHARE.get(str(n))
        if not k: continue
        v=np.unique(T); m=np.array([1. if X[v,0].mean()>0 else -1.,1,1]); p=X[v]*m; a_,g,_=polar(p); e=unit(E(np.stack([np.clip(a_,Ea[0],Ea[-1]),np.clip(g,Eg[0],Eg[-1])],-1)))*m; e=e@G[ic].T; e=unit(np.einsum('vji,vj->vi',Mx[v],e)); o=unit(N[v].mean(0)); turn=np.degrees(np.arccos(np.clip(unit(e.mean(0))@o,-1,1))); f=min(k,MOST/max(turn,1e-3))*smooth(-22,-15,a_)[:,None]; q=unit(N[v]+(e-o)*f); N[v]=np.where((q*N[v]).sum(1,keepdims=True)>.35,q,N[v])
    return N
if __name__=='__main__':
    E=envelope(); print('angle that the outline faces (rows a, columns angle)'); [print('%5.0f '%a,' '.join('%4.0f'%np.degrees(np.arctan2(*(np.ravel(E((a,g)))@np.stack([NX,LX],1)))) for g in range(-40,91,10))) for a in range(4,-23,-3)]
    L=cv2.imread('tex/Raven_BaseColor.png',cv2.IMREAD_UNCHANGED).astype(float); K=cv2.imread('tex/Raven_Mask.png',cv2.IMREAD_UNCHANGED).astype(float); print('island: mean colour (sRGB, blue green red), metallic, occlusion, smoothness')
    for k in list(SHAPE)+['body']:
        u,v=atlas.uv(k,np.array([0.,1.]),np.array([0.,1.])); x0,x1=sorted((u*2048).astype(int)); y0,y1=sorted(((1-v)*2048).astype(int)); q=L[y0:y1,x0:x1]; s=K[y0:y1,x0:x1]; o=q[...,3]>200
        if o.any(): print('  %-6s'%k,'%5.1f %5.1f %5.1f'%tuple(q[o][:,:3].mean(0)),'   M %.3f O %.2f A %.2f'%(s[o][:,2].mean()/255,s[o][:,1].mean()/255,s[o][:,3].mean()/255))
