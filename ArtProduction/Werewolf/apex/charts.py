# Split the game mesh into UV charts by anatomy and cut every chart open along the least visible path.
import numpy as np, heapq
from kit import *; import body as B, head as H, groom
from skel import *
ss=groom.ss
def seg(P,a,b): a=np.array(a,float); b=np.array(b,float); ba=b-a; t=((P-a)@ba)/(ba@ba); c=np.clip(t,0,1); return np.linalg.norm(P-a-c[:,None]*ba,axis=1),t
def fnorm(v,f): n=np.cross(v[f[:,2]]-v[f[:,0]],v[f[:,3]]-v[f[:,1]]); return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12)
def edges(f):
    h=np.concatenate([f[:,[k,(k+1)%4]] for k in range(4)]); fid=np.tile(np.arange(len(f)),4); s=np.sort(h,1).astype(np.int64); k=s[:,0]*10**8+s[:,1]; o=np.argsort(k,kind='stable'); k2=k[o].reshape(-1,2); assert (k2[:,0]==k2[:,1]).all(); return np.c_[k2[:,0]//10**8,k2[:,0]%10**8],fid[o].reshape(-1,2)
def label(v,f):
    P=v[f].mean(1); N=fnorm(v,f); s=np.sign(P[:,0]); s[s==0]=1; M=np.c_[s,np.ones((len(s),2))]; p=P*M; n=N*M; x,y,z=p.T; L=np.array(['']*len(f),object); side=np.where(s>0,'R','L')
    pts=np.c_[np.zeros(len(TP)),TP]; best=np.full(len(p),9.); T=np.zeros(len(p))
    for i in range(len(pts)-1): d,t=seg(p,pts[i],pts[i+1]); m=d<best; best[m]=d[m]; T[m]=i+np.clip(t,0,1)[m]
    c=np.stack([np.zeros(len(p)),np.interp(T,np.arange(len(TP)),TP[:,0]),np.interp(T,np.arange(len(TP)),TP[:,1])],1); D=np.stack([np.zeros(len(p)),np.interp(T,np.arange(len(TP)),np.gradient(TP[:,0])),np.interp(T,np.arange(len(TP)),np.gradient(TP[:,1]))],1); D/=np.linalg.norm(D,axis=1,keepdims=True); up=np.c_[np.zeros(len(p)),-D[:,2],D[:,1]]; ang=np.degrees(np.arctan2(x,((p-c)*up).sum(1)))
    L[:]='back'; L[ang>104]='front'
    d,t=seg(p,UA.a,UA.b); dF,tF=seg(p,FA.a,FA.b); arm=(x>.31)&(((t>.17)&(d<.19))|((tF>.0)&(dF<.16)&(z<1.6))); L[arm]='arm'+side[arm].astype(object)
    dT,tT=seg(p,TH.a,TH.b); dS,tS=seg(p,SH.a,SH.b); dM,tM=seg(p,MT.a,MT.b); leg=(z<1.14)&(x<.48)&(tT>.13)&(np.minimum(np.minimum(dT,dS),dM)<.24)&~((x<.10)&(y<-.27)); L[leg]='thigh'+side[leg].astype(object); m=leg&(tS>.10)&(z<.88); L[m]='shank'+side[m].astype(object); m=(z<.52)&(tM>.04)&(x<.48)&(np.minimum(dS,dM)<.2)&(y>-.32)&(x>.10); L[m]='meta'+side[m].astype(object); m=m&(tM>.80); L[m]='foot'+side[m].astype(object); m=m&(n[:,2]<-.45)&(z<.045); L[m]='sole'+side[m].astype(object)
    best=np.full(len(p),9.); tt=np.zeros(len(p))
    for i in range(6): d,t=seg(p,J['tail%d'%i],J['tail%d'%(i+1)]); m=d<best; best[m]=d[m]; tt[m]=i+np.clip(t,0,1)[m]
    m=(best<.12)&(tt>.45)&(y<-.28)&(x<.12); L[m]='tail'
    hd=(p-W0)@HT; hand=(x>.48)&(hd>.010)&(z<1.14); L[hand]=np.where((n[hand]@HD)>-.05,'dorsum','palm')+side[hand].astype(object); fb=np.full(len(p),9.); fk=np.zeros(len(p),int); fs=np.zeros(len(p))
    for k,(F,r) in enumerate(B.FN):
        for j in range(3): d,t=seg(p,F[j],F[j+1]); d=d/r; m=d<fb; fb[m]=d[m]; fk[m]=k; fs[m]=j+np.clip(t,0,1)[m]
    m=hand&(fs>np.where(fk==0,.45,.40))&(fb<2.2); L[m]=[f'finger{k}{q}' for k,q in zip(fk[m],side[m])]
    h=B.w2h(p); hn=n@B.HEADR; q=H.jawi(h); hx,hy,hz=h.T; head=(hy>-.085)&((hz>-.085)|((q[:,2]>-.158)&(q[:,1]>-.055)))&(p[:,1]>.40)&(np.linalg.norm(h,axis=1)<.42); L[head]='head'
    a,b=np.array((.080,-.050,.098)),np.array((.158,-.168,.262)); de,te=seg(h,a,b); ear=(de<.078)&(te>.13); ax=unit(b-a); ef=unit(vec(.50,.85,.10)-ax*(vec(.50,.85,.10)@ax)); L[ear]=np.where(hn[ear]@ef>0,'earin','earout')+side[ear].astype(object)
    def field(fn): S=Sculpt(); S.group(.004); fn(S); return S.points(B.w2h(P).astype(np.float32),.05)
    cav=field(H.cavity); gum=field(H.gums); mo=head&~ear&(hy>-.07)&((cav<.0085)|(gum<.0045))&~((q[:,2]<-.092))&~((hz>-.012)); zz=h@H.rot('x',-H.OPEN/2)[:,2] if False else (h-H.JP)@np.array([0,-np.sin(np.radians(-H.OPEN/2)),np.cos(np.radians(-H.OPEN/2))]); L[mo]=np.where(zz[mo]>0,'mouthU','mouthD')
    return L
def neigh(E,FF,nf): nb=[[] for _ in range(nf)]; [ (nb[a].append(b),nb[b].append(a)) for a,b in FF.tolist()]; return nb
def tidy(L,nb,it=6):
    L=L.copy()
    for _ in range(it):
        O=L.copy()
        for i,q in enumerate(nb):
            c={}
            for j in q: c[O[j]]=c.get(O[j],0)+1
            b=max(c,key=c.get)
            if b!=O[i] and c[b]>=3: L[i]=b
            elif b!=O[i] and c[b]==2 and c.get(O[i],0)<=1: L[i]=b
        if (O==L).all(): break
    for _ in range(4):                     # small islands join their neighbour
        seen=np.zeros(len(L),bool); comp={}
        for i in range(len(L)):
            if seen[i]: continue
            st=[i]; seen[i]=True; c=[]
            while st:
                a=st.pop(); c.append(a)
                for b in nb[a]:
                    if not seen[b] and L[b]==L[i]: seen[b]=True; st.append(b)
            comp.setdefault(L[i],[]).append(c)
        ch=0
        for k,cs in comp.items():
            for c in sorted(cs,key=len)[:-1]:
                co={}
                for a in c:
                    for b in nb[a]:
                        if L[b]!=k: co[L[b]]=co.get(L[b],0)+1
                if co: L[c]=max(co,key=co.get); ch+=1
        if not ch: break
    return L
def cuts(v,f,L,E,FF,hide):
    """seam flags per edge. hide: 0 visible .. 1 hidden, per vertex"""
    seam=L[FF[:,0]]!=L[FF[:,1]]; ln=np.linalg.norm(v[E[:,0]]-v[E[:,1]],axis=1); cost=ln*(1+7*(1-hide[E].mean(1))**1.5)
    rep={}
    for k in sorted(set(L)):
        fm=L==k; em=fm[FF].any(1); inner=em&~seam; bd=em&seam; adj={}
        for i in np.nonzero(em)[0]: a,b=E[i]; adj.setdefault(a,[]).append((b,i)); adj.setdefault(b,[]).append((a,i))
        bv=set(E[bd].ravel().tolist()); par={x:x for x in bv}
        def fd(x):
            while par[x]!=x: par[x]=par[par[x]]; x=par[x]
            return x
        for a,b in E[bd].tolist(): par[fd(a)]=fd(b)
        groups={}
        for x in bv: groups.setdefault(fd(x),set()).add(x)
        gs=sorted(groups.values(),key=len,reverse=True); n0=len(gs)
        if not gs: rep[k]=(int(fm.sum()),0); continue
        # long closed tubes also need a slit to the tip
        if k.startswith('finger') or k=='tail': vs=np.unique(f[fm]); c0=v[list(gs[0])].mean(0); tip=int(vs[np.argmax(np.linalg.norm(v[vs]-c0,axis=1))]); gs.append({tip})
        done=set(gs[0]); rest=[set(g) for g in gs[1:]]
        while rest:
            tgt={x:i for i,g in enumerate(rest) for x in g}; dist={x:0. for x in done}; prev={}; h=[(0.,x) for x in done]; heapq.heapify(h); hit=None
            while h:
                d,a=heapq.heappop(h)
                if d>dist[a]: continue
                if a in tgt: hit=a; break
                for b,i in adj[a]:
                    if seam[i] and not(b in done or b in tgt): continue
                    nd=d+cost[i]*(.01 if seam[i] else 1)
                    if nd<dist.get(b,1e9): dist[b]=nd; prev[b]=(a,i); heapq.heappush(h,(nd,b))
            if hit is None: break
            g=rest.pop(tgt[hit]); x=hit; done|=g
            while x in prev: a,i=prev[x]; seam[i]=True; done.add(x); done.add(a); x=a
        rep[k]=(int(fm.sum()),n0)
    return seam,rep
if __name__=='__main__':
    import sys; z=np.load(D+sys.argv[1]); v,f=z['v'].astype(float),z['f']; E,FF=edges(f); nb=neigh(E,FF,len(f)); L=tidy(label(v,f),nb); vn=np.zeros_like(v); N=fnorm(v,f); [np.add.at(vn,f[:,k],N) for k in range(4)]; vn/=np.linalg.norm(vn,axis=1,keepdims=True)+1e-9
    K=groom.field(v,vn)[3]; hide=K.copy(); mx=np.abs(v[:,0]); hs=(mx>.48)&(v[:,2]<1.12); hn=(vn*np.c_[np.where(v[:,0]<0,-1,1),np.ones((len(v),2))])@HD; hide[hs]=np.clip(.35-.65*hn[hs],0,1); seam,rep=cuts(v,f,L,E,FF,hide)
    print({k:r for k,r in rep.items()}); print('charts',len(rep),'seam length %.1f m'%np.linalg.norm(v[E[seam,0]]-v[E[seam,1]],axis=1).sum()); np.savez(D+'charts.npz',v=v,f=f,E=E,seam=seam,label=np.array(L,dtype='U12'),K=K)
