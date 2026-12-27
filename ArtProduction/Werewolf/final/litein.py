# before / after lite.py: litein.py in | out
import os,sys,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
from coat import coat; from groom import un; from scipy.spatial import cKDTree
g=np.load(HERE+'data/body3.npz'); v,n=g['v'].astype(float),g['n'].astype(float); s=np.isin(g['tpart'],['skin','lid']); T=g['tri'][:,:,0][s]; L=np.char.rstrip(g['tlabel'][s].astype(str),'LR0123456789')
def vn(v,t):
    f=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]); N=np.zeros_like(v); [np.add.at(N,t[:,k],f) for k in range(3)]; return un(N)
if sys.argv[1]=='in':
    q=coat(v,n); fine=np.char.startswith(L,'lid')|np.isin(L,['dorsum','finger','foot','earin','earout','mouth','mouthU','mouthD','palm','sole'])|((L=='head')&(q['T'][T].mean(1)<.0085)); F=np.zeros(len(v)); F[T[fine]]=1; u=np.unique(T); m=np.full(len(v),-1); m[u]=np.arange(len(u)); np.savez(HERE+'data/liteIn.npz',v=v[u],t=m[T],fine=F[u])
else:
    z=np.load(HERE+'data/lite0.npz'); V,t=z['v'],z['t']; ar=np.linalg.norm(np.cross(V[t[:,1]]-V[t[:,0]],V[t[:,2]]-V[t[:,0]]),axis=1); t=t[ar>1e-9]; N=vn(V,t); k=cKDTree(v); d,i=k.query(V); 
    r=np.random.default_rng(1); w=r.dirichlet((1,1,1),4); C=np.einsum('kj,tjd->tkd',w,V[t]).reshape(-1,3); import cw; tr=cw.Tree(v[T].astype(np.float32)); nn=np.repeat(un(np.cross(V[t[:,1]]-V[t[:,0]],V[t[:,2]]-V[t[:,0]])),4,0); a,_=tr.rays(C+nn*1e-5,nn,0,.02); b,_=tr.rays(C-nn*1e-5,-nn,0,.02); out=np.where(a<b,a,0); out=np.where(out>.019,0,out); print('skin above the light mesh, mm p50/90/99:',(np.percentile(out,[50,90,99])*1000).round(2)); up=np.zeros(len(V)); [np.maximum.at(up,np.repeat(t[:,j],4),out) for j in range(3)]; q=coat(V,N); K=q['K']; f=K[t].max(1)>.05
    lab=np.concatenate([[x]*4 for x in L]) if 0 else None; cc=cKDTree(v[T].mean(1)); j=cc.query(V[t].mean(1))[1]; f&=~np.isin(L[j],['mouth','mouthU','mouthD','palm','sole']); np.savez(HERE+'data/lite.npz',v=V,n=N,t=t,furred=f,lift=np.minimum(up,.006),lab=L[j]); print('light mesh',len(t),'furred',f.sum(),{x:int((f&(L[j]==x)).sum()) for x in np.unique(L[j])})
