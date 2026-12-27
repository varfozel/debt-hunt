# Coat geometry: fur patches with coordinates along the hair, overlapping out of sight, copied into layers.
import os,sys,time,numpy as np, scipy.sparse as sp, scipy.sparse.linalg as sl
from scipy.spatial import cKDTree
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
from coat import coat,RUN; from groom import ss,un,volnorm
def frames(v,t,n):       # per triangle: hair direction Y, across X, scale, area
    a,b,c=(v[t[:,i]] for i in range(3)); fn=np.cross(b-a,c-a); ar=np.linalg.norm(fn,axis=1)/2; fn/=(2*ar)[:,None]+1e-15; cc=(a+b+c)/3; q=coat(cc,un(n[t].mean(1))); Y=q['F']; Y=un(Y-fn*(Y*fn).sum(1,keepdims=True)); return np.cross(Y,fn),Y,q['S'],ar,fn,cc,q
def solve(v,t,X,Y,S):
    u,i=np.unique(t,return_inverse=True); i=i.reshape(-1,3); m=len(u); p=v[u]; r=[];c=[];d=[]; bu=[];bv=[]
    a,b,cx=(p[i[:,k]] for k in range(3)); e=[(1,2,0),(2,0,1),(0,1,2)]; R=np.zeros((m,2)); 
    for x,y,z in e:
        px,py,pz=p[i[:,x]],p[i[:,y]],p[i[:,z]]; A,B=px-pz,py-pz; w=np.clip((A*B).sum(1)/(np.linalg.norm(np.cross(A,B),axis=1)+1e-12),.05,5)*.5; dd=py-px; g=np.stack([(dd*X).sum(1)/S,(dd*Y).sum(1)/S],1)*w[:,None]
        r+=[i[:,x],i[:,y],i[:,x],i[:,y]]; c+=[i[:,x],i[:,y],i[:,y],i[:,x]]; d+=[w,w,-w,-w]; np.add.at(R,i[:,y],g); np.add.at(R,i[:,x],-g)
    M=sp.csc_matrix((np.concatenate(d),(np.concatenate(r),np.concatenate(c))),(m,m))+sp.identity(m,format='csc')*1e-7; uv=sl.splu(M).solve(R)
    P=[uv[i[:,k]] for k in range(3)]; E1,E2=b-a,cx-a; ex=np.stack([(E1*X).sum(1),(E2*X).sum(1)],1); ey=np.stack([(E1*Y).sum(1),(E2*Y).sum(1)],1); det=ex[:,0]*ey[:,1]-ex[:,1]*ey[:,0]; det=np.where(np.abs(det)<1e-12,1e-12,det); D1,D2=P[1]-P[0],P[2]-P[0]
    dX=(D1*ey[:,1:2]-D2*ey[:,0:1])/det[:,None]*S[:,None]; dY=(D2*ex[:,0:1]-D1*ex[:,1:2])/det[:,None]*S[:,None]; return u,i,uv,np.stack([dX,dY],1)          # J[:, x/y, u/v]
def bad(Jc,ar):          # share of area where the hair would be turned or stretched visibly
    an=np.degrees(np.abs(np.arctan2(Jc[:,1,0],Jc[:,1,1]))); sv=np.linalg.svd(Jc,compute_uv=False); st=np.minimum(np.maximum(sv[:,0],1/np.maximum(sv[:,1],1e-6)),4); return an,st
def adj(t):
    e=np.sort(np.concatenate([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]]),1); f=np.tile(np.arange(len(t)),3); k=e[:,0].astype(np.int64)*(t.max()+1)+e[:,1]; o=np.argsort(k,kind='stable'); k,f=k[o],f[o]; s=np.nonzero(k[1:]==k[:-1])[0]; return f[s],f[s+1]
def comps(t,A,B,sel):
    m=np.zeros(len(t),bool); m[sel]=True; q=m[A]&m[B]; _,l=sp.csgraph.connected_components(sp.coo_matrix((np.ones(q.sum()),(A[q],B[q])),(len(t),len(t))),False); l=l[sel]; return [sel[l==x] for x in np.unique(l)]
def patches(v,t,n,amax=17,smax=1.42,tol=.07,say=print):
    X,Y,S,ar,fn,cc,q=frames(v,t,n); A,B=adj(t); todo=comps(t,A,B,np.arange(len(t))); done=[]
    def badarea(s): u,i,uv,Jc=solve(v,t[s],X[s],Y[s],S[s]); an,st=bad(Jc,ar[s]); w=ar[s]; return (w*((an>amax)|(st>smax))).sum()+3*(w*((an>36)|(st>2.2))).sum()
    score=lambda s:badarea(s)/ar[s].sum()
    while todo:
        s=todo.pop(); 
        if len(s)<8 or score(s)<tol: done.append(s); continue
        f=np.c_[cc[s],fn[s]*np.sqrt(ar[s].sum())*.42]; c=f[[np.argmin(f@np.linalg.svd(f-f.mean(0),full_matrices=False)[2][0]),np.argmax(f@np.linalg.svd(f-f.mean(0),full_matrices=False)[2][0])]]
        for _ in range(12): l=((f[:,None]-c[None])**2).sum(2).argmin(1); c=np.stack([f[l==k].mean(0) if (l==k).any() else c[k] for k in(0,1)])
        for k in(0,1):
            if (l==k).any(): todo+=comps(t,A,B,s[l==k])
    # join neighbours again, but only where the joined piece lies as well as the two did apart: closing a tube round a limb would smear the whole limb
    lab=np.empty(len(t),int); live={}; E={}; F={}; seq=0
    def err(s): u,i,uv,Jc=solve(v,t[s],X[s],Y[s],S[s]); an,st=bad(Jc,ar[s]); w=ar[s]; return (w*((an>amax)|(st>smax))).sum()+3*(w*((an>36)|(st>2.2))).sum(),(w*(np.clip(an/amax,0,3)+np.clip((st-1)/(smax-1),0,3))).sum()
    for k,s in enumerate(done): lab[s]=k; live[k]=s; E[k],F[k]=err(s)
    ln=np.linalg.norm(cc[A]-cc[B],axis=1); tried=set()
    while True:
        la,lb=lab[A],lab[B]; d=la!=lb; pr=np.sort(np.c_[la[d],lb[d]],1); kk,inv=np.unique(pr[:,0]*100000+pr[:,1],return_inverse=True); w=np.bincount(inv,ln[d]); best=None
        for j in np.argsort(-w):
            a,b=int(kk[j]//100000),int(kk[j]%100000); key=(a,len(live[a]),b,len(live[b]))
            if key in tried: continue
            tried.add(key); aa,ab=ar[live[a]].sum(),ar[live[b]].sum()
            if aa+ab>.42: continue          # big enough
            s=np.concatenate([live[a],live[b]]); e,f=err(s)
            if e<tol*(aa+ab) and e-E[a]-E[b]<.0008+.05*min(aa,ab): best=(a,b,s,e,f); break
        if best is None: break
        a,b,s,e,f=best; live[a]=s; lab[s]=a; E[a],F[a]=e,f; del live[b]
    # the crumbs left over go to whichever neighbour takes them best; the price is what the join adds, per area of the crumb
    while True:
        sm=sorted((ar[s].sum(),k) for k,s in live.items()); hit=False
        for a0,k in sm:
            if a0>.030: break
            d=(lab[A]==k)^(lab[B]==k); nb=np.unique(np.r_[lab[A][d],lab[B][d]]); nb=[int(x) for x in nb if x!=k]
            if not nb: continue
            L_=[(x,ln[d&((lab[A]==x)|(lab[B]==x))].sum()) for x in nb]; L_=sorted(L_,key=lambda z:-z[1])[:4]; sc=[]
            for x,_ in L_: s=np.concatenate([live[x],live[k]]); e,f=err(s); sc.append(((f-F[x])/a0,x,s,e,f))
            sc.sort(key=lambda z:z[0]); val,x,s,e,f=sc[0]
            if val<(2.8 if a0<.0025 else 2.0 if a0<.008 else 1.2): live[x]=s; lab[s]=x; E[x],F[x]=e,f; del live[k]; hit=True; break
        if not hit: break
    for it in range(4):             # last pass: islands where the hair is still turned more than 32 degrees become patches of their own
        new=[]; ch=False
        for k,s in list(live.items()):
            u,i,uv,Jc=solve(v,t[s],X[s],Y[s],S[s]); an,st=bad(Jc,ar[s]); b=np.zeros(len(t),bool); b[s[an>36]]=True
            for _ in range(2): b2=b.copy(); b2[A[b[B]]]=True; b2[B[b[A]]]=True; ins=np.zeros(len(t),bool); ins[s]=True; b=b2&ins
            is_=[q for q in comps(t,A,B,np.nonzero(b)[0]) if ar[q].sum()>.0028] if b.any() else []
            if not is_ or sum(len(q) for q in is_)>.85*len(s): continue
            m=np.ones(len(t),bool); [m.__setitem__(q,False) for q in is_]; rest=s[m[s]]; ch=True; del live[k]; new+=is_+comps(t,A,B,rest)
        for q in new: live[max(live,default=0)+1]=q
        if not ch: break
    out=sorted(live.values(),key=lambda s:-ar[s].sum()); say('patches',len(done),'->',len(out),'areas cm2',[int(ar[s].sum()*1e4) for s in out][:40]); return out,(X,Y,S,ar,fn,cc,q)
def overlap(v,t,s,m,u0,uv0,S):        # triangles within m metres of the patch. Where the margins of two sides of one patch meet behind a limb they must not join, or the limb would become a closed tube and its hair would smear
    from scipy.sparse.csgraph import dijkstra
    vs=np.zeros(len(v),bool); vs[t[s]]=True; lo,hi=v[vs].min(0)-m,v[vs].max(0)+m; c=np.nonzero(((v[t]>lo)&(v[t]<hi)).all(2).any(1))[0]; e=np.concatenate([t[c][:,[0,1]],t[c][:,[1,2]],t[c][:,[2,0]]]); w=np.linalg.norm(v[e[:,0]]-v[e[:,1]],axis=1); G=sp.coo_matrix((w,(e[:,0],e[:,1])),(len(v),len(v))).tocsr(); d,_,src=dijkstra(G,directed=False,indices=np.nonzero(vs)[0],limit=m*1.3,min_only=True,return_predecessors=True); k=c[(d[t[c]].min(1)<m*.98)&(d[t[c]].max(1)<9)]; core=np.zeros(len(t),bool); core[s]=True; k=k[~core[k]]
    p=np.full((len(v),2),np.nan); p[u0]=uv0; q=src[t[k]]; ok=(q>=0).all(1); q=np.where(q>=0,q,0); sc=S[k]; bad_=np.zeros(len(k),bool)
    for i,j in((0,1),(1,2),(2,0)): bad_|=np.linalg.norm(p[q[:,i]]-p[q[:,j]],axis=1)*sc>2.0*np.linalg.norm(v[q[:,i]]-v[q[:,j]],axis=1)+.018
    k=k[ok&~bad_]; return np.concatenate([s,k]),d,int(bad_.sum())
def build(v,n,t,margin=.021,say=print,fresh=False,**k):
    """v,n,t: smooth furred surface. Returns the one-layer coat: vertices with position, base normal, tile uv, patch id, fade, and coat attributes"""
    t0=time.time(); cf=HERE+'data/seg.npz'; old=np.load(cf) if os.path.exists(cf) and not fresh else None
    if old is not None and old['t'].shape==t.shape and (old['t']==t).all():
        X,Y,S,ar,fn,cc,q=frames(v,t,n); P=[np.nonzero(old['lab']==j)[0] for j in range(old['lab'].max()+1)]; say('patch layout from cache:',len(P))
    else:
        P,(X,Y,S,ar,fn,cc,q)=patches(v,t,n,say=say,**k); lab=np.empty(len(t),int)
        for j,s in enumerate(P): lab[s]=j
        np.savez(cf,lab=lab,t=t)
    o=dict(p=[],n=[],uv=[],f=[],fade=[],pid=[],src=[]); b=0; R=[]
    for j,s in enumerate(P):
        u0,_,uv0,J0=solve(v,t[s],X[s],Y[s],S[s]); x,d,cutn=overlap(v,t,s,margin,u0,uv0,S); u,i,uv,Jc=solve(v,t[x],X[x],Y[x],S[x]); an,st=bad(Jc,ar[x]); R.append((np.average(an,weights=ar[x]),np.average(st,weights=ar[x]),ar[x].sum()))
        rng=np.random.default_rng(j); uv=uv-uv.mean(0); o['p'].append(v[u]);o['n'].append(n[u]);o['uv'].append(uv);o['f'].append(i+b);o['fade'].append(1-ss(margin*.35,margin*.97,np.minimum(d[u],9)));o['pid'].append(np.full(len(u),j));o['src'].append(u);b+=len(u)
    o={k:np.concatenate(z) for k,z in o.items()}; R=np.array(R); say('area turned over 35 degrees: %.2f%%'%(100*sum(((bad(solve(v,t[s],X[s],Y[s],S[s])[3],ar[s])[0]>35)*ar[s]).sum() for s in P)/ar.sum())); say('coat base: %d patches, %d triangles (%.2fx), %d vertices, hair turned %.1f deg, stretched %.2f on average, %.1fs'%(len(P),len(o['f']),len(o['f'])/len(t),len(o['p']),np.average(R[:,0],weights=R[:,2]),np.average(R[:,1],weights=R[:,2]),time.time()-t0)); return o
if __name__=='__main__':
    z=np.load(HERE+'data/lite.npz'); v,n,t=z['v'].astype(float),z['n'].astype(float),z['t']; m=z['furred']; print('furred triangles',m.sum(),'of',len(t)); mg=float(sys.argv[1]) if len(sys.argv)>1 else .026; o=build(v,n,t[m],margin=mg); np.savez(HERE+'data/coat0.npz',**o)
