"""python glab/limits.py ID: the new arms against the old ones (glab/old_src): palm side within 1.5 mm, bones, weights at the joints, triangles"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people'),(DH_WORK + '/people/rig')]
import numpy as np,head,handmap,glove
from geo import BVH,vnormals
cid=sys.argv[1]; a,b=np.load(f'glab/old_src/{cid}_arms.npz'),np.load(f'data/{cid}_arms.npz'); na,nb=[[str(x) for x in z['names']] for z in (a,b)]; print('bones the same and in the same order:',[str(x) for x in a['bones']]==[str(x) for x in b['bones']],' triangles',len(a['F0']),'->',len(b['F0']),'%.1f %%'%(100*len(b['F0'])/len(a['F0'])-100))
def part(z,n,k): F=z['F0'][z['G0']==n.index(k)]; u,i=np.unique(F,return_inverse=True); return z['V0'][u].astype(float),i.reshape(-1,3),z['W0'][u],z['N0'][u].astype(float)
Va,Fa,Wa,Na=part(a,na,'hands'); Vb,Fb,Wb,Nb=part(b,nb,'hands')
# points spread over both surfaces, from one to the other and back
def pts(V,F,n,seed=1): r=np.random.default_rng(seed); w=np.linalg.norm(np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]),axis=1); t=r.choice(len(F),n,p=w/w.sum()); q=r.random((n,2)); q=np.where(q.sum(1,keepdims=True)>1,1-q,q); q=np.c_[1-q.sum(1),q]; return t,q
h=np.load(f'glab/coord_{cid}.npz'); from scipy.spatial import cKDTree
tree=cKDTree(h['V'])
for title,V,F,V2,F2 in (('new to old',Vb,Fb,Va,Fa),('old to new',Va,Fa,Vb,Fb)):
    t,q=pts(V,F,60000); P=np.einsum('nk,nkd->nd',q,V[F[t]]); B=BVH(V2,F2); t2,b2,d=B.near(P); Q=np.einsum('nk,nkd->nd',b2,V2[F2[t2]]); n=vnormals(V2,F2); n=np.einsum('nk,nkd->nd',b2,n[F2[t2]]); s=((P-Q)*n).sum(1)*1000; i=tree.query(P)[1]; f,tt,co,up,l=[h[k][i] for k in ('f','t','co','up','l')]
    inner=(((f>0)&(tt>.45)&(co<-.25))|((f==0)&(tt>1.1)&(co<-.25))|(~((f>0)&(tt>.45))&~((f==0)&(tt>1.1))&(up<-.35)))&(l>.026); back=~inner&(l>.026)
    print(title,'| palm and inner side: middle %+.2f, 1%%..99%% %+.2f..%+.2f, most %+.2f/%+.2f mm, share beyond 1.5 mm %.2f %%'%(s[inner].mean(),*np.quantile(s[inner],[.01,.99]),s[inner].min(),s[inner].max(),100*(np.abs(s[inner])>1.5).mean()),'| back and sides: middle %+.2f, 1%%..99%% %+.2f..%+.2f mm'%(s[back].mean(),*np.quantile(s[back],[.01,.99])))
B=BVH(Va,Fa); t,w,d=B.near(Vb); W0=np.einsum('nk,nkd->nd',w,Wa[Fa[t]].astype(float)); e=np.abs(W0-Wb).sum(1)/2; print('weights moved to other bones: middle %.3f, 99%% %.3f, most %.3f'%(e.mean(),np.quantile(e,.99),e.max()))
