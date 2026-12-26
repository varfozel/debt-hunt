"""mesh2.py QUADS OUT.npz EYE_RADIUS RINGS : the remeshed half evens out on the fine surface, goes back to its true shape, gets lids laid round the eye, is mirrored and welded"""
import sys
from mesh1 import *
def edges(F):
    e=np.stack([F,np.roll(F,-1,1)],-1).reshape(-1,2); e=e[e[:,0]!=e[:,1]]; return np.unique(np.sort(e,1),axis=0,return_counts=True)
def even(P,F,mid,D,DN,n=20,amount=.5):
    """each corner moves to the middle of its neighbours and back onto the fine surface D (points with normals)"""
    q,_=edges(F); A=coo_matrix((np.ones(2*len(q)),(np.r_[q[:,0],q[:,1]],np.r_[q[:,1],q[:,0]])),shape=(len(P),)*2).tocsr(); r,c=A.nonzero(); M=coo_matrix(((mid[r]&mid[c]).astype(float),(r,c)),shape=A.shape).tocsr(); k=cKDTree(D); a=np.maximum(np.asarray(A.sum(1)),1); b=np.maximum(np.asarray(M.sum(1)),1)
    i=k.query(P,k=400,workers=4)[1]; keep=smooth(.40,.82,np.linalg.norm(DN[i].mean(1),axis=1))[:,None]                  # tips of ears, toes, nose and tail stay where they are
    for _ in range(n):
        P=P+amount*keep*(np.where(mid[:,None],M@P/b,A@P/a)-P); d,i=k.query(P,k=6,workers=4); w=1/(d+1e-3)**2; w/=w.sum(1,keepdims=True); off=(((P[:,None]-D[i])*DN[i]).sum(2)*w).sum(1); P=P-unit((DN[i]*w[...,None]).sum(1))*off[:,None]; P[mid,0]=0; P[~mid,0]=np.maximum(P[~mid,0],.02)
    return P
def hole(P,F,near):
    """take away the quads that touch `near`; the edge of the hole as one simple loop"""
    cut=near[F].any(1)
    for _ in range(12):
        u,c=edges(F[cut]); o=u[c==1]; bad=np.where(np.bincount(o.ravel(),minlength=len(P))>2)[0]
        if not len(bad): break
        cut|=np.isin(F,bad).any(1)
    nx={(i,j) for q in F[cut] for i,j in zip(q,np.roll(q,-1))}; d=dict((i,j) for i,j in nx if (j,i) not in nx); s=[next(iter(d))]
    while d[s[-1]]!=s[0]: s.append(d[s[-1]])
    assert len(s)==len(d),(len(s),len(d)); return F[~cut],np.array(s)
def tidy(P,F,*more): use=np.unique(F); m=-np.ones(len(P),int); m[use]=np.arange(len(use)); return (P[use],m[F])+tuple(x[use] for x in more)
def rows(P,F,s,rings):
    """lay rings with the corners of loop s one after the other"""
    n=len(s); V=[P]; Fs=[F]; o=s; k=len(P)
    for r in rings: i=np.arange(k,k+n); k+=n; V.append(r); Fs.append(np.stack([o,np.roll(o,-1),np.roll(i,-1),i],1)); o=i
    return np.concatenate(V),np.concatenate(Fs),o
def lids(P,F,r0,rings):
    """a frame of quads round the opening of the eye"""
    a=unit(np.cross(EYE_D,HU)); a*=np.sign(a@HD); b=np.cross(EYE_D,a); b*=np.sign(b[2]); x,y,z=(P-EYE)@a,(P-EYE)@b,(P-EYE)@EYE_D; F,s=hole(P,F,(np.hypot(x/1.12,y)<r0)&(z>-.2)); th=np.unwrap(np.arctan2(y[s],x[s]/1.12)); n=len(s); reg=th[0]+np.sign(th[-1]-th[0])*2*np.pi*np.arange(n)/n; reg+=np.mean(th-reg); R=[]
    for j,(rx,ry,depth) in enumerate(rings):
        t=lerp(th,reg,min(1,(j+1)/len(rings)*1.4)); p=EYE+a*(rx*np.cos(t))[:,None]+b*(ry*np.sin(t)+.03*np.cos(t))[:,None]
        if depth is None: p=snap(hide,p+EYE_D*.9,12,.4)
        else: rr=EYE_R+depth; q=np.hypot(rx*np.cos(t),ry*np.sin(t)); p=p+EYE_D*np.sqrt(np.maximum(rr*rr-q*q,.05))[:,None]
        R.append(p)
    m=len(P); P,F,_=rows(P,F,s,R); lid=np.zeros(len(P),int); lid[m:]=np.repeat(np.arange(1,len(R)+1),n); P,F,lid=tidy(P,F,lid); return P,F,lid,n
TH=lambda t:.27*np.interp(t,[0,.15,.9,1],[1.5,1.1,.78,.40])
def section(t,n0=400):
    """cross-section of the ear at height t as a closed line: along the opening from one rim to the other, round the rim, back along the outside; and where on it both rims are"""
    w=max(EW(t)-TH(t),.015); c=EC(t)*EW(t); th=TH(t); x=np.linspace(1,-1,n0)*w/EW(t); u=x*EW(t); m=c*(x*x-.35); sl=2*c*x/EW(t); co=1/np.sqrt(1+sl*sl); mid=np.stack([u,m],1); nn=np.stack([-sl*co,co],1); tt=np.stack([co,sl*co],1); a=np.linspace(0,np.pi,24)[1:-1,None]
    r1=mid[-1]+nn[-1]*th*np.cos(a)-tt[-1]*th*np.sin(a); r0=mid[0]-nn[0]*th*np.cos(a)+tt[0]*th*np.sin(a); L=np.concatenate([mid+nn*th,r1,(mid-nn*th)[::-1],r0]); k0=len(L)-11; L=np.roll(L,-k0,0); i1=n0+11+11; d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(np.r_[L,L[:1]],axis=0),axis=1))]; return np.r_[L,L[:1]],d/d[-1],d[i1]/d[-1],d[-1]
def ears(P,F,ts,near,most=0):
    """rings from a hole in the head up to the tip. Corners are shared out so that the rims keep theirs all the way up"""
    c=EAR+EART*1.0; q=P-c; x,y,z=q@EARS,q@EARN,q@EART; F,s=hole(P,F,(np.hypot(x/1.15,(y-.05)/1.05)<near)&(np.abs(z)<2.2)&(P[:,2]>27)); n=len(s); at=lambda t,uv:EAR+EART*(t*EARL)+EARS*uv[:,:1]+EARN*(uv[:,1:]-1.1*t*t)
    q=P[s]-c; an=np.unwrap(np.arctan2(q@EARN,q@EARS)); turn=np.sign(an[-1]-an[0]); L,d,r1,_=section(ts[0]); sec=np.arctan2(L[:-1,1]-L[:-1,1].mean(),L[:-1,0]); way=np.sign(np.sin(np.diff(sec)).sum())
    a0=np.degrees(np.arctan2(q@EARN,q@EARS))%360; first=int(np.argmin(np.abs((a0-28+180)%360-180))); s=np.roll(s,-first)
    if turn!=way: s=np.r_[s[0],s[1:][::-1]]                                                                          # the loop has to run the way the section does
    nf=int(round(n*.46)); R=[]; f=np.r_[np.arange(nf)/nf,1+np.arange(n-nf)/(n-nf)]
    for t in ts:
        L,d,r1,_=section(t); g=np.where(f<1,f*r1,r1+(f-1)*(1-r1)); R.append(at(t,np.stack([np.interp(g,d,L[:,k]) for k in (0,1)],1)))
    R[0]=snap(hide,R[0],4,.15); R[1]=snap(hide,R[1],3,.1); k0=len(P); f0=len(F); P,F,o=rows(P,F,s,R); lab=np.full(len(F),-1); face=np.arange(n); front=face<nf; lab[f0+n:]=np.tile(np.where(front,1,2),len(R)-1)
    z=[]; i,j=0,n-1                                                                                                 # close the tip
    while i+1<j: z.append([o[i],o[(i+1)%n],o[j],o[(j+1)%n]] if i else [o[0],o[1],o[j],o[j]]); i+=1; j-=1
    if i+1==j: z.append([o[i],o[j],o[(j+1)%n],o[(j+1)%n]])
    F=np.concatenate([F,z]); lab=np.r_[lab,np.full(len(z),2)]
    if turn!=way: F[f0:]=F[f0:][:,::-1]
    return P,F,lab,n
def whole(P,F,mid):
    """half + mirror, corners on the middle shared"""
    n=len(P); m=np.arange(n)+n; m[mid]=np.where(mid)[0]; k=np.r_[np.ones(n,bool),~mid]; new=np.cumsum(k)-1; V=np.concatenate([P,P*[-1,1,1]])[k]; m=new[m]; return V,np.concatenate([F,m[F][:,::-1]]),m
RINGS={3:[(1.02,.90,None),(.84,.72,.10),(.78,.66,.05),(.76,.64,-.16)],1:[(.86,.74,.06),(.78,.66,-.12)],0:[]}
def load(name,h,DN,n=16):
    """a remeshed half, evened out: corners, quads, middle, and how good it is"""
    z=np.load(name); F=z['F']; P=z['V']; u,c=edges(F); mid=np.zeros(len(P),bool); mid[u[c==1].ravel()]=True; P[mid,0]=0; P0=P; topo=(int((c>2).sum()),len(P)-len(u)+len(F))
    k=cKDTree(h['V'])
    if ((tnormals(P,F)*DN[k.query(P)[1]]).sum(1)<0).mean()>.5: F=F[:,::-1]
    P=even(P,F,mid,h['V'],DN,n); g=np.linspace(0,1,5); a,b=[x.ravel()[:,None,None] for x in np.meshgrid(g,g)]; q=P[F]; dense=((q[None,:,0]*(1-a)+q[None,:,1]*a)*(1-b)+(q[None,:,3]*(1-a)+q[None,:,2]*a)*b).reshape(-1,3); d=cKDTree(dense).query(h['V'],workers=4)[0]
    fn=unit(np.cross(P[F[:,2]]-P[F[:,0]],P[F[:,3]]-P[F[:,1]])); turned=((fn*DN[k.query(P[F].mean(1))[1]]).sum(1)<.2).sum(); l=np.linalg.norm(P[F]-P[np.roll(F,-1,1)],axis=2); asp=np.percentile(l.max(1)/np.maximum(l.min(1),1e-3),97); return P,F,mid,topo,float(np.percentile(d,99.8)),float(d.max()),h['V'][d.argmax()].round(1),int(turned),float(asp)
if __name__=='__main__':
    import glob
    h=np.load('half.npz'); DN=tnormals(h['V'],h['F'])
    if ((DN*unit(h['V']-h['V'].mean(0))).sum(1)).mean()<0: DN=-DN
    if sys.argv[1]=='pick':
        best=None
        for f in sorted(glob.glob('quads_*_*.npz')):
            P,F,mid,topo,d,dm,at,t,asp=load(f,h,DN,16); sc=d+.3*dm+.04*t+.4*asp+(9 if topo!=(0,1) else 0); print(f,'quads',len(F),'pinched, euler',topo,'off %.2f max %.2f at'%(d,dm),at,'turned',t,'aspect %.1f'%asp,'score %.2f'%sc)
            if len(F)<=int(sys.argv[2]) and (best is None or sc<best[0]): best=(sc,f)
        open('best.txt','w').write(best[1]); print('BEST',best); sys.exit()
    name=open('best.txt').read().strip() if sys.argv[1]=='best' else sys.argv[1]; P,F,mid,topo,d,dm,at,t,asp=load(name,h,DN,int(sys.argv[5]) if len(sys.argv)>5 else 16)
    P=unwarp(P); P[mid,0]=0; P=snap(trunk,P,6,.12); P[mid,0]=0; rg=RINGS[int(sys.argv[4])]; P,F,lid,n=lids(P,F,float(sys.argv[3]),rg); k=len(P); P,F,lab,ne=ears(P,F,[.085,.125,.18,.25,.33,.42,.51,.60,.69,.78,.86,.92,.96,.985,.999],.86); use=np.unique(F); lid=np.r_[lid,np.zeros(len(P)-k,int)]; P,F,lid=tidy(P,F,lid); mid=P[:,0]==0
    V,Q,m=whole(P,F,mid); u,c=edges(Q); N=tnormals(V,Q); L=np.linalg.norm(V[u[:,0]]-V[u[:,1]],axis=1); g=unit(grad(hide,V)); in_=np.r_[lid>1,(lid>1)[~mid]]; ok=(N*g).sum(1); fn=np.cross(V[Q[:,2]]-V[Q[:,0]],V[Q[:,3]]-V[Q[:,1]]); fc=P[F].mean(1); ch,th=chart(fc,unit(N[:len(P)][F].mean(1))); ch=np.where(lab>=0,lab,np.where((ch==1)|(ch==2),0,ch)); ch=np.r_[ch,ch+5]; th=np.r_[th,th]
    np.savez(sys.argv[2],V=V,N=N,F=Q,chart=ch,turn=th,mirror=m,half=len(P),lid=in_); print('whole',len(V),'quads',len(Q),'triangles',(1+(Q[:,2]!=Q[:,3])).sum(),'open edges',(c==1).sum(),'= lids 2 x',n,'more than two',(c>2).sum(),'ear ring',ne,'faces turned over',int(((fn*N[Q].mean(1)).sum(1)<=0).sum()),'normals against the field',int((ok[~in_]<.3).sum()),'edge mm %.1f %.1f %.1f'%tuple(np.percentile(L,[2,50,98])*10),'field %.3f'%np.abs(hide(V[~in_])).max(),'charts',np.bincount(ch)[:5],'%.0f s'%time.process_time())
