# Lays the finished game mesh of the head (same triangles, texture layout and labels) onto the second sculpt (head2.py).
import os,sys,numpy as np, scipy.sparse as sp
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
import body as B_,cw,head2; from head2 import lipu,LL,mm,place,short,shortj; from head import JP,JM,jawi,jawp,LIPU,LIPL,EYE; from groom import ss,un
EYm=np.array(EYE)*1000; _S=[None]
def S_():
    if _S[0] is None: _S[0]=head2.sculpt()
    return _S[0]
def rbf(src,dst,q):         # smooth 3-D warp through pairs of points (biharmonic), all in mm
    n=len(src); A=np.linalg.norm(src[:,None]-src[None],axis=2); P=np.c_[np.ones(n),src/100]; M=np.zeros((n+4,n+4)); M[:n,:n]=A-np.eye(n)*.6; M[:n,n:]=P; M[n:,:n]=P.T; W=np.linalg.solve(M,np.r_[dst-src,np.zeros((4,3))]); o=np.empty_like(q)
    for i in range(0,len(q),4000): z=q[i:i+4000]; o[i:i+4000]=z+np.linalg.norm(z[:,None]-src[None],axis=2)@W[:n]+np.c_[np.ones(len(z)),z/100]@W[n:]
    return o
def trace(f,o,d,far=.20):    # first hit of the sculpt from outside; o in metres
    t=np.zeros(len(o)); 
    for _ in range(60): t=np.minimum(t+np.maximum(f(o+d*t[:,None]),-.001)*.8,far)
    return o+d*t[:,None],t<far-1e-4
def along(poly,fr):         # points at fractions of the length of a polyline
    s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(poly,axis=0),axis=1))]; return np.stack([np.interp(np.asarray(fr)*s[-1],s,poly[:,k]) for k in range(poly.shape[1])],1)
def landmarks(h,T,lab,part,bone,lids,m):
    """pairs old -> new in mm: upper head (head space) and lower jaw (space of the closed jaw)"""
    S=S_(); f=(lab=='head'); hm=h*1000; tr=cw.Tree(h[T[f]].astype(np.float32)); hj=jawi(h); tj=cw.Tree(hj[T[f]].astype(np.float32)); a,b,la,lb=[],[],[],[]; sj=lambda q:S.points(jawp(q)); put=lambda o,n,A_=a,B__=b:(A_.append(np.atleast_2d(o)),B__.append(np.atleast_2d(n)))
    OU,OL=np.array(LIPU)*1000,np.array(LIPL)*1000
    for sg in(1,-1):
        o=OU*[sg,1,1]; n=lipu(sg); o_=o.copy(); o_[:,1]=short(o[:,1]/1000)*1000; fr=np.linspace(0,1,15); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(o_,axis=0),axis=1))]; put(np.stack([np.interp(fr*s[-1],s,o[:,k]) for k in range(3)],1),along(n,fr))                       # upper lip
        o=OL*[sg,1,1]; n=LL*[sg,1,1]; o_=o.copy(); o_[:,1]=shortj(o[:,1]/1000)*1000; s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(o_,axis=0),axis=1))]; put(np.stack([np.interp(fr*s[-1],s,o[:,k]) for k in range(3)],1),along(n,fr),la,lb)                 # lower lip
        # muzzle: slices from the ridge down to the lip
        for y in(150,166,182,198,214,230,246,262,276,290):
            zc=.014; al=np.interp(y,OU[::-1,1],np.degrees(np.arctan2(OU[::-1,0],OU[::-1,2]-14))); an=np.radians(np.linspace(0,al-5,48)); d=np.stack([sg*np.sin(an),0*an,np.cos(an)],1); o=np.array((0,y/1000,zc))+d*.16; t,_=tr.rays(o,-d,0,.158); P=(o-d*t[:,None])*1000; P=P[t<.157]; L=np.array([sg*np.interp(y,OU[::-1,1],OU[::-1,0]),y,np.interp(y,OU[::-1,1],OU[::-1,2])]); po=np.r_[P,[L]]
            y1=short(y/1000)*1000; N=lipu(sg)[::-1]; Ln=np.array([np.interp(y1,N[:,1],N[:,0]),y1,np.interp(y1,N[:,1],N[:,2])]); al=np.degrees(np.arctan2(abs(Ln[0]),Ln[2]-14)); an=np.radians(np.linspace(0,al-6,48)); d=np.stack([sg*np.sin(an),0*an,np.cos(an)],1); q,ok=trace(S.points,np.array((0,y1/1000,zc))+d*.13,-d,.128); pn=np.r_[q[ok]*1000,[Ln]]; fr=[.0,.16,.32,.48,.64,.82] if sg>0 else [.16,.32,.48,.64,.82]; A_,N_=along(po,fr),along(pn,fr); k=np.linalg.norm(np.c_[np.abs(A_[:,0]),A_[:,1:]]-EYm,axis=1)>31; put(A_[k],N_[k])
        # skull: slices at equal angles
        for y in(-52,-30,-5,20,45,70,95,118,136):
            an=np.radians(np.array([0,18,36,54,72,88,102] if sg>0 else [18,36,54,72,88,102],float)); d=np.stack([sg*np.sin(an),0*an,np.cos(an)],1); o=np.array((0,y/1000,.034))+d*.19; t,_=tr.rays(o,-d,0,.185); P=(o-d*t[:,None])*1000; q,ok=trace(S.points,np.array((0,y/1000,.034))+d*.15,-d,.148); Q=q*1000; e=np.linalg.norm(np.c_[np.abs(P[:,0]),P[:,1:]]-EYm,axis=1); k=(t<.184)&ok&(e>30)&(np.linalg.norm(P-Q,axis=1)<26); w=np.interp(y,[-60,-20],[.25,1]); put(P[k],P[k]+(Q[k]-P[k])*w)
        # lower jaw: slices from the lip to the middle of the underside
        for y in(20,50,80,110,140,170,200,225,248,264):
            Lo=np.array([sg*np.interp(y,OL[::-1,1],OL[::-1,0]),y,np.interp(y,OL[::-1,1],OL[::-1,2])]); y1=shortj(y/1000)*1000; N=LL[::-1]; Ln=np.array([sg*np.interp(y1,N[:,1],N[:,0]),y1,np.interp(y1,N[:,1],N[:,2])]); an=np.radians(np.linspace(100,180,44)); d=np.stack([sg*np.sin(an),0*an,np.cos(an)],1); o=np.array((0,y/1000,-.084))+d*.15; t,_=tj.rays(o,-d,0,.148); P=(o-d*t[:,None])*1000; P=P[(t<.147)]
            q,ok=trace(sj,np.array((0,y1/1000,-.084))+d*.12,-d,.118); Q=q[ok]*1000
            if len(P)<20 or len(Q)<20: continue
            fr=[.2,.4,.6,.8,1.] if sg>0 else [.2,.4,.6,.8]; put(along(np.r_[[Lo],P],fr),along(np.r_[[Ln],Q],fr),la,lb)
        # nose pad and nostrils
        PO=np.array([(0,335,28.5),(9,335,28.5),(17,333,26.5),(23.5,331,21.5),(27,328,13.5),(25.5,329,5),(19.5,331,-1.5),(12.5,334,-7.5),(6.5,335,-12.5),(0,335,-14.5),(0,336.5,7),(12.5,327.5,9.5),(20.5,330,6.0),(25.5,328,2.6)],float); PN=np.array([(0,311,52.4),(8.5,309,51.2),(16.2,301,47.4),(20.6,297,42.5),(21.5,295,36),(20.4,295,27.5),(15,304.5,21.6),(9.4,307,16),(5,308,10.6),(0,308.5,7),(0,314.5,37),(10.4,304,36),(18.6,307,31.6),(22,298,29.5)],float); k=slice(None) if sg>0 else np.abs(PO[:,0])>.1; put((PO*[sg,1,1])[k],(PN*[sg,1,1])[k])
    # chin, front of the jaw in the middle
    an=np.radians(np.linspace(62,178,40)); d=np.stack([0*an,np.sin(an),np.cos(an)],1); o=np.array((0,.235,-.092))+d*.12; t,_=tj.rays(o,-d,0,.118); P=(o-d*t[:,None])*1000; P=P[t<.117]; q,ok=trace(sj,np.array((0,.232,-.090))+d*.10,-d,.098); Q=q[ok]*1000; put(along(np.r_[[OL[0]*[0,1,1]],P],[.18,.36,.54]),along(np.r_[[LL[0]*[0,1,1]],Q],[.18,.36,.54]),la,lb)
    # teeth: their roots carry the gums
    low=np.zeros(len(h),bool); low[np.unique(T[np.isin(bone,['Jaw','Tongue'])])]=True; hp=place(h,low)
    for c in np.unique(lab[part=='tooth']):
        i=np.unique(T[lab==c]); up=not low[i[0]]; z=hm[i] if up else hj[i]*1000; s=z[:,2]*(1 if up else -1); i=i[s>np.percentile(s,75)]
        if up: put(hm[i].mean(0),hp[i].mean(0)*1000)
        else: put(hj[i].mean(0)*1000,jawi(hp[i]).mean(0)*1000,la,lb)
    # what stays: ring of the lids on the ball, back of the head, bases of the ears, root of the jaw
    r=np.random.default_rng(4); de=np.linalg.norm(np.c_[np.abs(hm[:,0]),hm[:,1:]]-EYm,axis=1); pick=lambda k,n:r.permutation(np.nonzero(k)[0])[:n]; outer=np.zeros(len(h),bool); outer[np.unique(T[f])]=True; ear=np.zeros(len(h),bool); ear[np.unique(T[np.char.startswith(lab,'ear')])]=True
    for i in(pick(lids&(de<21),26),pick(outer&(hm[:,1]<-78),34),pick(ear&(hm[:,2]<118),14)): put(hm[i],hm[i])
    i=pick(outer&(hm[:,1]<-70)&(hm[:,2]<0),30); put(hj[i]*1000,hj[i]*1000,la,lb); i=pick(outer&(m>.6)&(hj[:,1]<-.01),16); put(hj[i]*1000,hj[i]*1000,la,lb)
    c=lambda L:np.concatenate(L)
    def thin(o,n):          # drop near doubles, they would tear the warp
        k=[]; 
        for i in range(len(o)):
            if not k or np.linalg.norm(o[k]-o[i],axis=1).min()>3.0: k.append(i)
        return o[k],n[k]
    return thin(c(a),c(b)),thin(c(la),c(lb)),hp,low
def ears(h,T,lab):          # a fifth shorter, sharper, wide at the base, laid back, one notch in each; the outline is smoothed first
    m=np.char.startswith(lab,'ear'); b=np.array((.0856,-.0836,.1212)); ax=un(np.array((.337,-.543,.769))[None])[0]; e1=np.array((.758,-.329,-.563)); e1=un((e1-ax*(e1@ax))[None])[0]; e2=np.cross(ax,e1); e2=e2*np.sign(e2@np.array((.559,.773,.301))); L=.130; o=h.copy(); a=np.radians(-5); R=np.array([[1,0,0],[0,np.cos(a),np.sin(a)],[0,-np.sin(a),np.cos(a)]]); a2=np.radians(9); R=np.array([[np.cos(a2),np.sin(a2),0],[-np.sin(a2),np.cos(a2),0],[0,0,1]])@R; nv=len(h)
    ed=lambda F:np.sort(np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]),1)
    for sd in(1,-1):
        me=m&(h[T].mean(1)[:,0]*sd>0); i=np.unique(T[me]); inn=np.char.startswith(lab,'earin')&me; ein=ed(T[inn]); eo=ed(T[me&~inn]) if (me&~inn).any() else ed(T[(lab=='head')]); K=lambda e:e[:,0].astype(np.int64)*nv+e[:,1]; rim=ein[np.isin(K(ein),K(eo))]; ri=np.unique(rim); q=h.copy(); q[:,0]*=sd; q0=q.copy(); t_=((q-b)@ax)/L; Ar=sp.coo_matrix((np.ones(len(rim)*2),(np.r_[rim[:,0],rim[:,1]],np.r_[rim[:,1],rim[:,0]])),(nv,nv)).tocsr(); dg=np.asarray(Ar.sum(1)).ravel(); two=(dg==2)&(t_>.08)&(t_<.97)
        for k_ in range(24): z=(Ar@q)/np.maximum(dg,1)[:,None]; q=np.where(two[:,None],q+(z-q)*(.5 if k_%2==0 else -.51),q)
        D=q-q0; e=ed(T[me]); Ae=sp.coo_matrix((np.ones(len(e)*2),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),(nv,nv)).tocsr(); Ae.data[:]=1; de=np.maximum(np.asarray(Ae.sum(1)).ravel(),1); isr=np.zeros(nv,bool); isr[ri]=True; ie=np.zeros(nv,bool); ie[i]=True; fr=ie&~isr
        for _ in range(6): D=np.where(fr[:,None],(Ae@D)/de[:,None],D)
        q=q0+D
        for k_ in range(6): z=(Ae@q)/de[:,None]; q=np.where((fr&(t_>.05))[:,None],q+(z-q)*(.4 if k_%2==0 else -.41),q)
        q=q[i]; c=q-b; t=(c@ax)/L; t=np.where(t>0,t/max(t.max(),.5),t); u,d=c@e1,c@e2; Wo=np.interp(np.clip(t,0,1),np.array([0,.15,.3,.45,.6,.72,.82,.9,.95,.98,1.0]),np.array([49,52,51,46.5,39,30.5,22,14.5,9.5,6,2.0])/1000); Wn=np.interp(np.clip(t,0,1),[0,.15,.3,.45,.6,.75,.88,1.],np.array([55,57,53.5,45.5,34.5,21.5,10.5,1.8])/1000); nu=np.clip(u/np.maximum(Wo,.002),-1.15,1.15); k=Wn/Wo
        c0,wd,dp,side=(.62,.075,.34,1) if sd>0 else(.40,.06,.24,-1); nk=1-dp*np.maximum(0,1-np.abs(t-c0)/wd)*ss(.45,1.0,nu*side); T_=np.where(t>0,t*.94,t); p=b+(np.outer(T_*L,ax)+np.outer(nu*Wo*k*nk,e1)+np.outer(d*np.interp(t,[0,.5,1],[1,.9,.6]),e2))@R.T; w=ss(.0,.26,t)[:,None]; q=q*(1-w)+p*w; q[:,0]*=sd; o[i]=q
    return o
def wrap(h,T,lab,part,bone,m,A,on,lids,log=print):
    """h head space (m), before -> after, and how far every point belongs to the new head (0..1)"""
    S=S_(); hm=h*1000; nv=len(h); par=lambda x:np.unique(T[x]); (a,b),(la,lb),hp,low=landmarks(h,T,lab,part,bone,lids,m); log('landmarks',len(a),'upper',len(la),'lower; largest shift %.0f / %.0f mm'%(np.linalg.norm(a-b,axis=1).max(),np.linalg.norm(la-lb,axis=1).max()))
    reg=(hm[:,1]>-112); r=np.nonzero(reg)[0]; up=rbf(a,b,hm[r]); lo=jawp(rbf(la,lb,jawi(h[r])*1000)/1000)*1000; o=h.copy(); o[r]=(up*(1-m[r])[:,None]+lo*m[r][:,None])/1000; fade=ss(-112,-70,hm[:,1]); o=h+(o-h)*fade[:,None]
    ear=np.zeros(nv,bool); ear[par(np.char.startswith(lab,'ear'))]=True; hard=np.zeros(nv,bool); hard[par(np.isin(part,['tooth','tongue']))]=True; o[hard]=hp[hard]; de=np.linalg.norm(np.c_[np.abs(hm[:,0]),hm[:,1:]]-EYm,axis=1); mouth=np.zeros(nv,bool); mouth[par(np.char.startswith(lab,'mouth'))]=True; outer=np.zeros(nv,bool); outer[par(lab=='head')]=True
    wp=ss(-74,-34,hm[:,1])*on*~ear*~hard*ss(19,29,de); inner=mouth&~outer; wp=np.where(inner,wp*ss(70,125,hm[:,1]),wp); lipline=mouth&outer; o=np.where((lids&(de<24))[:,None],h,o); fr=(1-ss(19,29,de))[:,None]*lids[:,None]; o=o*(1-fr)+h*fr; base=o.copy(); p=o.copy(); mov=(on&~ear&~hard&(hm[:,1]>-110))[:,None]&~(lids&(de<24))[:,None]
    def fn(p): f=np.cross(p[T[:,1]]-p[T[:,0]],p[T[:,2]]-p[T[:,0]]); N=np.zeros_like(p); [np.add.at(N,T[:,k],f) for k in range(3)]; return un(N)
    act=np.nonzero(wp>0)[0]; d0=np.abs(S.points(p[act]))
    def proj(p,cl,k=.9): q=p[act]; d=S.points(q); g=S.grad(q,.0012); n=fn(p)[act]; ok=ss(-.1,.35,(n*g).sum(1)); p=p.copy(); p[act]=q-g*(np.clip(d,-cl,cl)*wp[act]*ok*k)[:,None]; return p
    for it in range(30):
        lam=np.interp(it,[0,10,20,29],[.80,.55,.25,.06]); p=proj(p,.004); D=p-base
        for _ in range(2): D=np.where(mov,D*(1-lam)+(A@D)*lam,D)
        p=base+D
    for _ in range(3): p=proj(p,.003)
    for it in range(8):      # even out the triangles along the surface, lip line stays
        n=fn(p); L=(A@p)-p; L=L-n*(L*n).sum(1,keepdims=True); p=p+L*(.35*wp*(~lipline)*mov[:,0])[:,None]; p=proj(p,.003)
    d1=np.abs(S.points(p[act])); q=np.percentile(d1*1000,[50,90,99]); log('distance to the sculpt, mm: before p50 %.1f p90 %.1f; after p50 %.2f p90 %.2f p99 %.2f'%(*np.percentile(d0*1000,[50,90]),*q)); return ears(p,T,lab),wp
