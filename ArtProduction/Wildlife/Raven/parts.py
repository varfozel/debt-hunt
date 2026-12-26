"""Raven parts except wings and tail: body tube, bill, mouth, eyes, legs. Every function adds to a base.Mesh."""
from skel import *
import atlas
VS=np.array([v_at_station(k) for k in range(len(ST))])
def st_of_v(v): return np.interp(v,VS,np.arange(len(VS)))
def ring_weights(k,u):
    """k station, u around (0 belly, .5 back): (n,43)"""
    k=np.asarray(k,float).ravel(); u=np.broadcast_to(np.asarray(u,float),k.shape).ravel(); n=len(k); c=np.cos(2*np.pi*u)       # 1 belly, -1 back
    e=[smooth(3.3,4.9,k),smooth(4.8,6.4,k),smooth(6.2,7.9,k),smooth(7.6,9.8,k),smooth(10.2,12.8,k),smooth(13.5,15.6,k)]
    names=['Head','Neck3','Neck2','Neck1','Chest','Body','Tail']; w=np.zeros((n,43))
    for i,a in enumerate(names): w[:,IDX[a]]=(e[i-1] if i else 1)*(1-e[i] if i<6 else 1)
    j=(1-smooth(1.2,3.6,k))*smooth(.15,.8,c)*.85; w*=(1-j)[:,None]; w[:,IDX['Jaw']]+=j
    t=np.exp(-((k-5.6)/1.9)**2)*smooth(.1,.9,c)*.6; w*=(1-t)[:,None]; w[:,IDX['Throat']]+=t
    return w
def body_weights(P,k,u):
    w=ring_weights(k,u); P=P.reshape(-1,3)
    for s,sg in (('L',1),('R',-1)):
        q=((P[:,0]-sg*3.9)/2.2)**2+((P[:,1]-1.2)/3.2)**2+((P[:,2]-13.4)/2.8)**2; a=.45*np.exp(-q)*(P[:,0]*sg>0); w*=(1-a)[:,None]; w[:,IDX['Thigh_'+s]]+=a
    return w
def body(M,rows,nu):
    """rows: station values of the rings; nu columns, seam at the belly"""
    v=np.interp(rows,np.arange(len(VS)),VS); u=np.linspace(0,1,nu+1); U,V=np.meshgrid(u,v); P=BODY.at(U,V); du,dv,N=BODY.frame(U,V)
    c=np.stack([0*P[...,0],P[...,1],P[...,2]],-1); mid=P.mean(1,keepdims=True); s=np.sign((N*(P-mid)).sum(-1).mean()); N=N*s; K=np.broadcast_to(np.asarray(rows,float)[:,None],U.shape)
    tu,tv=atlas.uv('body',U,V); W=body_weights(P,K.ravel(),U.ravel()); M.add(P,grid(len(v),nu+1),N,np.stack([tu,tv],-1),W,'body')
    # front end tucks into the bill, rear end into the tail
    for e,sgn,to in ((0,1,np.array([0,*bill(.9,.12)])),(-1,-1,np.array([0,P[-1,:,1].mean()-.25,P[-1,:,2].mean()-.1]))):
        R=P[e]; Q=lerp(R,to,.55); Q[:,1:]=lerp(R[:,1:],to[1:],.62); X=np.stack([R,Q,np.broadcast_to(to,R.shape)]); n=np.broadcast_to(np.array([0,sgn,0.])[None,None],X.shape)*.8+N[e][None]*.6
        uvv=np.broadcast_to(np.stack([tu[e],tv[e]],-1)[None],(3,)+tu[e].shape+(2,)); W3=np.tile(W.reshape(P.shape[0],P.shape[1],43)[e],(3,1)); M.add(X,grid(3,nu+1),n,uvv,W3,'body end')
def billmesh(M,na,nq,m=5):
    h=W(Head=1); jw=W(Jaw=1)
    for up,A1,isl in ((True,7.27,'billU'),(False,6.59,'billL')):
        a=-1.6+(A1+1.6)*np.linspace(0,1,na)**.92; q=np.linspace(-1,1,nq); Q,A=np.meshgrid(q,a); P=mandible(A,Q,up); N=grid_normals(P); c=P.mean(1,keepdims=True); N*=np.sign((N*(P-c)).sum(-1).mean()); N[-1]=unit(N[-1]+np.array([0,BA[0],BA[1]])*1.2)
        tu,tv=atlas.uv(isl,(Q+1)/2*.72+.0,(A+1.6)/(A1+1.6))
        P=np.concatenate([P,np.broadcast_to(P[-1].mean(0)+np.array([0,BA[0],BA[1]])*.05,P[-1:].shape)]); N=np.concatenate([N,np.broadcast_to(unit(np.array([0,BA[0],BA[1]-.35])),N[-1:].shape)]); tu,tv=np.concatenate([tu,tu[-1:]]),np.concatenate([tv,tv[-1:]])   # closed at the tip
        M.add(P,grid(na+1,nq),N,np.stack([tu,tv],-1),h if up else jw,isl)
        # inside: palate or floor, a shallow channel between the cutting edges
        if not m: continue
        s=np.linspace(-1,1,m); S,A=np.meshgrid(s,a); E=mandible(a,np.full(na,-1.),up),mandible(a,np.full(na,1.),up); L=E[0][:,None]*(1-S[...,None])/2+E[1][:,None]*(1+S[...,None])/2; w=np.abs(E[0][:,0]-E[1][:,0]); d=(1-S**2)*w[:,None]*(.22 if up else -.24)
        L=L+np.stack([0*d,BH[0]*d,BH[1]*d],-1); n=np.broadcast_to(np.array([0,BH[0],BH[1]])*(-1 if up else 1),L.shape).copy(); n[...,0]+=-S*.5; tu,tv=atlas.uv(isl,.74+.25*(S+1)/2,(A+1.6)/(A1+1.6)); M.add(L,grid(na,m),n,np.stack([tu,tv],-1),h if up else jw,isl+' inside')
def mouth(M):
    """dark pocket behind the cutting edges and a tongue"""
    m=12; th=np.linspace(0,2*np.pi,m+1); a=np.array([-2.6,-1.9,-1.0,.2]); r=np.array([.15,.75,.95,1.0]); hh=np.array([.1,.42,.5,.5]); T,A=np.meshgrid(th,a); p=bill(A,TOM(A)+.0+hh[:,None]*np.sin(T)); P=np.stack([r[:,None]*np.cos(T),p[...,0],p[...,1]],-1); c=P.mean(1,keepdims=True); N=unit(c-P); up=smooth(-.35,.35,np.sin(T)).ravel()
    w=np.zeros((up.size,43)); w[:,IDX['Head']]=up; w[:,IDX['Jaw']]=1-up; tu,tv=atlas.uv('mouth',T/2/np.pi,(A+2.6)/2.8*.45); M.add(P,grid(4,m+1),N,np.stack([tu,tv],-1),w,'mouth')
    a=np.linspace(-1.2,4.4,6); q=np.linspace(-1,1,3); Q,A=np.meshgrid(q,a); wd=np.interp(a,[-1.2,0,2.5,4.4],[.45,.5,.36,.04]); p=bill(A,TOM(A)-.22+.10*(1-Q**2)); P=np.stack([-Q*wd[:,None],p[...,0],p[...,1]],-1); n=np.broadcast_to([0,BH[0],BH[1]],P.shape); tu,tv=atlas.uv('mouth',(Q+1)/2,.52+.46*(A+1.2)/5.6); M.add(P,grid(6,3),n,np.stack([tu,tv],-1),W(Jaw=1),'tongue')
EYE_N=unit(np.array([1.,.16,.10]))        # where the left eye looks
def _eyeframe(sg): n=EYE_N*[sg,1,1]; u=unit(np.array([0,1,0])-n*n[1]); w=np.cross(n,u); w*=np.sign(w[2]); return n,u,w
def eyes(M,na,nr,lids=True,rim=True):
    for s,sg in (('L',1),('R',-1)):
        n,u,w=_eyeframe(sg); c=EYE*[sg,1,1]; th=np.linspace(0,2*np.pi,na+1); ph=np.linspace(0,np.radians(66),nr); T,F=np.meshgrid(th,ph); D=np.cos(F)[...,None]*n+np.sin(F)[...,None]*(np.cos(T)[...,None]*u+np.sin(T)[...,None]*w); P=c+D*EYE_R*(1+.03*np.exp(-(F/.5)**2))[...,None]
        r=np.sin(F)/np.sin(ph[-1])*.5; tu,tv=atlas.uv('eye',.5+r*np.cos(T),.5-r*np.sin(T)); M.add(P,grid(nr,na+1),D,np.stack([tu,tv],-1),W(Head=1),'eye')
        if not rim: continue
        # rim of bare skin around the opening
        a=np.radians([40,45,52,60,70]); hgt=np.array([.015,.075,.105,.09,-.05]); T,F=np.meshgrid(th,a); squash=1-.13*np.maximum(0,np.sin(T))**2-.05*np.maximum(0,-np.sin(T))**2; F=F*squash; D=np.cos(F)[...,None]*n+np.sin(F)[...,None]*(np.cos(T)[...,None]*u+np.sin(T)[...,None]*w); P=c+D*(EYE_R+hgt[:,None])[...,None]; N=grid_normals(P); N*=np.sign((N*D).sum(-1).mean()); tu,tv=atlas.uv('skin',T/2/np.pi,np.linspace(0,.5,5)[:,None]*np.ones_like(T)); M.add(P,grid(5,na+1),N,np.stack([tu,tv],-1),W(Head=1),'rim')
        if not lids: continue
        # upper lid, turned away under the brow; the lid bone brings it down
        e=np.linspace(-62,62,7); f=np.linspace(-46,50,5); E,Fz=np.meshgrid(np.radians(e),np.radians(f)); D=np.cos(E)[...,None]*np.cos(Fz)[...,None]*n+np.cos(E)[...,None]*np.sin(Fz)[...,None]*w+np.sin(E)[...,None]*u; R=rot(u,LID_OPEN*(1 if np.dot(np.cross(u,n),w)>0 else -1)); D=D@R.T; tu,tv=atlas.uv('skin',(E/np.radians(124)+.5),.55+.42*(Fz-Fz.min())/np.ptp(Fz)); M.add(c+D*(EYE_R+.035),grid(5,7),D,np.stack([tu,tv],-1),W(**{'Lid_'+s:1}),'lid')
LID_OPEN=98
def tube(M,C,rx,ry,up,m,isl,Wt,uvv=(0,1),cap=True,uvu=(0,1),name=''):
    """round bar along C (n,3); rx sideways, ry along up"""
    C=np.asarray(C,float); n=len(C); t=unit(np.gradient(C,axis=0)); up=np.broadcast_to(np.asarray(up,float),C.shape); z=unit(up-t*(up*t).sum(1,keepdims=True)); x=np.cross(t,z); th=np.linspace(0,2*np.pi,m+1); ca,sa=np.cos(th),np.sin(th); rx,ry=np.broadcast_to(rx,n),np.broadcast_to(ry,n)
    P=C[:,None]+x[:,None]*(ca[None,:,None]*rx[:,None,None])+z[:,None]*(sa[None,:,None]*ry[:,None,None]); N=unit(x[:,None]*(ca[None,:,None]/np.maximum(rx,1e-3)[:,None,None])+z[:,None]*(sa[None,:,None]/np.maximum(ry,1e-3)[:,None,None])); sl=np.gradient((rx+ry)/2)/np.maximum(np.linalg.norm(np.gradient(C,axis=0),axis=1),1e-6); N=unit(N-t[:,None]*np.clip(sl,-1.2,1.2)[:,None,None])
    s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(C,axis=0),axis=1))]; s/=s[-1]; U,V=np.meshgrid(np.linspace(uvu[0],uvu[1],m+1),lerp(uvv[0],uvv[1],s)); tu,tv=atlas.uv(isl,U,V); Wt=np.asarray(Wt); Wt=np.repeat(Wt,m+1,0) if Wt.ndim==2 else Wt; M.add(P,grid(n,m+1),N,np.stack([tu,tv],-1),Wt,name or isl)
TOES=[('II',-24,3.35,1.45,.37),('III',3,4.35,1.55,.41),('IV',29,3.45,1.25,.36)]
def legs(M,m_leg,n_leg,m_toe,n_toe,claws=True,trousers=(16,9)):
    for s,sg in (('L',1),('R',-1)):
        S=np.array([sg,1,1.]); b=lambda n:J[IDX[n+'_'+s]]; w1=lambda **k:W(**{a+'_'+s:x for a,x in k.items()})
        if trousers:                       # shaggy feathering of the tibia
            t=np.linspace(-.25,1.03,trousers[1]); C=b('Shin')+(b('Tarsus')-b('Shin'))*t[:,None]+np.array([0,1,0.])*(-.5*np.sin(np.clip(t,0,1)*np.pi))[:,None]; r=np.interp(t,[-.25,-.05,.15,.3,.5,.72,.9,1.0],[.4,1.15,1.65,1.82,1.60,1.12,.74,.56]); up=np.array([0,.85,.5]); a=smooth(-.35,.25,t); Wt=np.array([w1(Thigh=1-x,Shin=x) for x in a]); k=(1-smooth(-.25,.10,t))*.7; Wt=Wt*(1-k)[:,None]; Wt[:,IDX['Body']]+=k; tube(M,C,r*.80,r*1.15,up,trousers[0],'small',Wt,(0,1),name='trousers')
        # shank
        A,T0=b('Tarsus'),b('Toes'); d=unit(T0-A); C=np.concatenate([[A-d*.46],A+(T0-A)*np.linspace(0,1,n_leg)[:,None]]); q=np.r_[-.14,np.linspace(0,1,n_leg)]; rx=np.interp(q,[-.14,0,.12,.5,.85,1],[.05,.42,.33,.27,.32,.44]); ry=np.interp(q,[-.14,0,.12,.5,.85,1],[.05,.47,.42,.37,.36,.40]); a=smooth(-.10,.12,q); Wt=np.array([w1(Shin=1-x,Tarsus=x) for x in a]); a=smooth(.86,1.06,q)*.5
        Wt=Wt*(1-a)[:,None]; Wt[:,IDX['Toes_'+s]]+=a; tube(M,C,rx,ry,(0,1,.4),m_leg,'tarsus',Wt,name='shank')
        for nm,ang,L,cl,r in TOES+[('I',180,2.35,1.95,.36)]:
            hal=nm=='I'; g=np.radians(ang*sg if not hal else 180+8*sg); dr=np.array([np.sin(g),np.cos(g),0]); o=b('Hallux') if hal else T0; bo=w1(Hallux=1) if hal else w1(Toes=1); t=np.linspace(0,1,n_toe); z=np.interp(t,[0,.12,.3,1],[o[2]-.12,.78,r+.10,r-.03])+.10*np.sin(t*np.pi*3)**2*(t>.25); C=np.array([o[0],o[1],0])+dr*(t*L)[:,None]; C[:,2]=z; rr=r*np.interp(t,[0,.2,.33,.5,.66,.82,1],[1.05,.95,1.06,.92,1.03,.88,.86])
            Wt=np.tile(bo,(n_toe,1)); tube(M,C,rr,rr*.95,(0,0,1),m_toe,'toe',Wt,name='toe '+nm)
            if claws:
                t=np.linspace(0,1,3 if m_toe<5 else 5); e=C[-1]; ar=np.radians(np.interp(t,[0,1],[12,-62])); st=np.r_[0,np.diff(t)]*cl*1.12; fwd=np.cumsum(st*np.cos(ar)); zz=np.cumsum(st*np.sin(ar)); c2=e+dr*(fwd-.12)[:,None]+np.array([0,0,1.])*(zz+.06)[:,None]; c2[:,2]=np.maximum(c2[:,2],.03); rc=r*.72*(1-t**1.5)+.015; tube(M,c2,rc*.72,rc,(0,0,1),max(3,m_toe-1),'claw',np.tile(bo,(len(t),1)),name='claw '+nm)
if __name__=='__main__':
    import sys
    M=Mesh(); body(M,np.r_[np.linspace(0,5,15),np.linspace(5.5,17,27)],40); billmesh(M,18,17); mouth(M); eyes(M,16,7); legs(M,8,7,7,9)
    D=M.done(); print('verts',len(D['V']),'tris',len(D['T'])); print({n:t for n,_,_,t in D['part']}); np.savez('clay.npz',V=to_blender(D['V']),N=to_blender(D['N'])*100,T=D['T'],UV=D['UV'])
