"""Meshes of the undergrowth. Metres, y up, as Unity has it: the outside of a triangle a b c is where cross(b-a,c-a) points."""
import math,zlib,numpy as np
UP=np.array((0.,1.,0.)); unit=lambda v: v/max(1e-9,float(np.linalg.norm(v)))
def lerp(a,b,t): return a+(b-a)*t

class Mesh:
    def __init__(s): s.sub={}
    def patch(s,mat,P,N,T,W,UV,F):
        q=s.sub.setdefault(mat,[[],[],[],[],[],[],0]); base=q[6]
        for l,x in zip(q,(P,N,T,W,UV)): l.append(np.asarray(x,float).reshape(len(P),-1))
        q[5].append(np.asarray(F,int)+base); q[6]+=len(P)
    # rows by columns of points; `out`: where the outside is (r,c,3) or None for thin cards, which look up
    def grid(s,mat,P,UV,out=None,normal=None):
        P=np.asarray(P,float); UV=np.asarray(UV,float); r,c=P.shape[:2]
        du=np.gradient(P,axis=1); dv=np.gradient(P,axis=0); uu=np.gradient(UV,axis=1)[...,0]
        want=np.asarray(out if out is not None else np.broadcast_to(UP,P.shape),float)
        n=np.cross(du,dv); size=np.linalg.norm(n,axis=2,keepdims=True); n=np.where(size<1e-7,want/np.maximum(1e-9,np.linalg.norm(want,axis=2,keepdims=True)),n/np.maximum(1e-9,size))      # all corners of a middle lie in one point
        n=np.where((n*want).sum(2,keepdims=True)<0,-n,n)
        if normal is not None: n=np.asarray(normal,float)
        t=du*np.where(uu<0,-1,1)[...,None]; t=np.where(np.linalg.norm(t,axis=2,keepdims=True)<1e-6,np.array((.31,.23,.92)),t); t=t-n*(t*n).sum(2,keepdims=True); t/=np.maximum(1e-9,np.linalg.norm(t,axis=2,keepdims=True))
        vv=np.gradient(UV,axis=0)[...,1]; b=dv*np.where(vv<0,-1,1)[...,None]; w=np.where((np.cross(n,t)*b).sum(2)<0,-1.,1.)
        F=[]
        for i in range(r-1):
            for j in range(c-1):
                a,b_,c_,d=i*c+j,i*c+j+1,(i+1)*c+j+1,(i+1)*c+j
                p=P.reshape(-1,3); m=n.reshape(-1,3)
                for f in ((a,b_,c_),(a,c_,d)):
                    k=np.cross(p[f[1]]-p[f[0]],p[f[2]]-p[f[0]])
                    if np.linalg.norm(k)<1e-10: continue
                    F.append(f if k@(m[f[0]]+m[f[1]]+m[f[2]])>=0 else (f[0],f[2],f[1]))
        if F: s.patch(mat,p,n.reshape(-1,3),t.reshape(-1,3),w.reshape(-1,1),UV.reshape(-1,2),F)
    def count(s): return sum(sum(len(f) for f in q[5]) for q in s.sub.values())

def frames(path,first):
    path=np.asarray(path,float); d=np.gradient(path,axis=0); d/=np.maximum(1e-9,np.linalg.norm(d,axis=1,keepdims=True)); X=[]; x=np.asarray(first,float)
    for k in d: x=unit(x-k*(x@k)); X.append(x)
    X=np.array(X); return path,d,X,np.cross(d,X)

# A round limb. Angle 0 is where `first` points. rough: share of the radius that wanders.
def tube(m,mat,path,radii,sides,urep,vper,first=(0,1,0),rough=0,rng=None,v0=0,u0=0,fold=None):
    path,d,X,Y=frames(path,first); radii=np.asarray(radii,float); n=len(path); a=np.linspace(0,2*np.pi,sides+1); run=np.concatenate([[0],np.cumsum(np.linalg.norm(np.diff(path,axis=0),axis=1))])
    o=X[:,None]*np.cos(a)[None,:,None]+Y[:,None]*np.sin(a)[None,:,None]; k=np.ones((n,sides+1))
    if rough:
        q=rng.normal(size=(n,sides))*rough; q=(q+np.roll(q,1,1)+np.roll(q,-1,1))/2; k=1+np.concatenate([q,q[:,:1]],1)
    if fold is not None: k=k*fold(a[None,:],np.arange(n)[:,None])
    P=path[:,None]+o*(radii[:,None]*k)[...,None]; V=v0+run*vper; UV=np.stack(np.broadcast_arrays(u0+a[None]/(2*np.pi)*urep,V[:,None]),-1)
    m.grid(mat,P,UV,o,None if rough or fold is not None else o); return P,o,d,V[-1]

# Broken wood at the end of a limb: long splinters at the rim, a ragged hollow in the middle. Outer and inner side are apart, each looks its own way.
def broken(m,ring,axis,rng,depth,mat='Heartwood',box=(.52,.02,.98,.48),fine=2):
    ring=np.asarray(ring)[:-1]; c=ring.mean(0); n=len(ring)*fine; f=np.arange(n)/fine; i=f.astype(int); ring=ring[i]+(ring[(i+1)%len(ring)]-ring[i])*(f-i)[:,None]
    L=np.where(np.arange(n)%2,rng.uniform(.25,1,n)**2.2,rng.uniform(.0,.25,n)); slope=np.cos(np.linspace(0,2*np.pi,n,endpoint=False)+rng.uniform(0,6.28))*.5+.5; L=(L*(.35+.65*slope)+.10*slope)*depth; inner=rng.uniform(-.2,.35,n)*depth*(1 if depth>.2 else .45); close=lambda q: np.vstack([q,q[:1]]); r=np.linalg.norm(ring-c,axis=1).mean(); vs=lambda x: min(1,.02+x/max(.25,2.4*r))
    lay=lambda k,off: close(c+(ring-c)*k+axis*np.asarray(off)[:,None]); tex=lambda v: [(lerp(box[0],box[2],j/n),lerp(box[1],box[3],v)) for j in range(n+1)]
    rim,tip,low,mid=lay(1.,np.zeros(n)),lay(.955,L),lay(.62,inner),lay(.0,np.full(n,-.1*depth)); side=np.array([unit(p-c) for p in close(ring)]); h=vs(depth*.6)
    m.grid(mat,[rim,tip],[tex(0),tex(h)],np.array([side,side])); m.grid(mat,[tip,low,mid],[tex(h),tex(min(1,h+.3)),tex(min(1,h+.6))],np.array([[unit(axis*.8-x*.6) for x in side]]*3))

# The top of an old stump: an uneven rim and a middle that rotted away. It keeps its rings, so one sees from afar what it was.
def crumbled(m,ring,axis,rng,depth,rim,centre=(.25,.25),radius=.232):
    ring=np.asarray(ring)[:-1]; n=len(ring); c=ring.mean(0); a=np.linspace(0,2*np.pi,n+1); side=ring-c; close=lambda r: np.vstack([r,r[:1]])
    wave=lambda: sum(w*np.cos(k*a+rng.uniform(0,6.28)) for k,w in ((1,.5),(2,.32),(3,.26),(5,.16)))
    lift=[np.zeros(n+1),.55+.45*wave(),.30+.55*wave(),-.35+.45*wave(),-.75+.25*wave(),np.full(n+1,-.80)]; k=(1.,.93,.80,.52,.24,0.)
    rows=[close(c+side*q)+axis*(h*depth)[:,None] for q,h in zip(k,lift)]; uv=[np.stack([centre[0]+np.cos(a)*radius*q,centre[1]+np.sin(a)*radius*q],1) for q in k]
    m.grid(rim,rows[:3],[np.stack([a/(2*np.pi),np.full(n+1,.02*i)],1) for i in range(3)],np.array([[unit(axis*q+unit(p)*(1-q)) for p in close(side)] for q in (.35,.8,1.)])); m.grid('Heartwood',rows[2:],uv[2:],np.broadcast_to(axis,(4,n+1,3)))

def rings(m,ring,axis,mat='Heartwood',centre=(.25,.25),radius=.232,lift=0.):
    ring=np.asarray(ring)[:-1]; n=len(ring); c=ring.mean(0)+axis*lift; a=np.linspace(0,2*np.pi,n+1)[:-1]; P=np.vstack([ring,c[None]]); UV=np.vstack([np.stack([centre[0]+np.cos(a)*radius,centre[1]+np.sin(a)*radius],1),[centre]])
    N=np.repeat(axis[None],n+1,0); t=unit(np.cross(axis,(.3,.1,.9))); F=[]
    for j in range(n):
        f=(j,(j+1)%n,n); k=np.cross(P[f[1]]-P[f[0]],P[f[2]]-P[f[0]]); F.append(f if k@axis>=0 else (f[1],f[0],f[2]))
    m.patch(mat,P,N,np.repeat(t[None],n+1,0),np.ones((n+1,1)),UV,F)

# One spray of needles that hangs under its own weight and is folded along its middle.
def spray(m,mat,base,d,up,L,W,hang,fold,nu=2,nv=2,twist=0.):
    d=unit(d); side=unit(np.cross(d,up)); nor=unit(np.cross(side,d)); nor=nor if nor[1]>=0 else -nor; flat=1-.75*abs(d[1]); P=[];UV=[]
    for i in range(nv+1):
        v=i/nv; row=[];tex=[]
        for j in range(nu+1):
            u=j/nu; e=2*u-1; row.append(base+d*L*v+side*W*(u-.5)-UP*hang*L*v*v*flat-nor*W*(fold*abs(e)**1.5*(.35+.65*v)-twist*e*v)); tex.append((u,v))
        P.append(row); UV.append(tex)
    m.grid(mat,P,UV)

# A young conifer, dense down to the ground. level 0 near, 1 middle, 2 far.
def conifer(seed,H,R,level,needles,stem,pine=False,dead=False):
    rng=np.random.default_rng(seed); any_=rng.uniform; m=Mesh(); lean=np.array((any_(-.03,.03),0,any_(-.03,.03)))*H; axis=lambda y: np.array((0,y,0))+lean*(y/H)**2
    whorls=(max(5,int(round(H*(2.9 if pine else 5.2)+(2.2 if pine else 3))))) if level==0 else max(4,int(round(H*(2.4 if pine else 3.6)+2))) if level==1 else (4 if H>1.5 else 3)
    per=((5 if pine else 7),(5 if pine else 5),(3,4)[H>1.5])[level]; bare=.14 if pine else .015
    if level==0: tube(m,stem,[axis(y) for y in (-.12,.02*H,.5*H,.95*H)],(np.array((1.25,1.,.62,.18)) if level==0 else np.array((1.2,1,.6,.2)))*(.0105*H+.007),5 if level==0 else 3,.24,1.2,first=(1,0,0))
    for w in range(whorls):
        t=(w+any_(0,.35))/whorls; y=H*(bare+(.93-bare)*t**(.95 if pine else .9)); c=axis(y); turn=any_(0,6.28); k=max(3,per-int(round(2.2*t)))
        reach=(R*(1-t)**(.62 if pine else .82)*(1 if not pine else .72+.5*math.sin(math.pi*min(1,t*1.15+.12)))+.045*H)*any_(.92,1.08)
        for b in range(k):
            if dead and any_(0,1)<.3: continue
            a=turn+2*math.pi*(b+any_(-.18,.18))/k; rise=(lerp(.45,1.5,t) if pine else lerp(-.10,.95,t**1.25))+any_(-.09,.09)
            if dead: rise-=.25
            d=unit(np.array((math.cos(a),rise,math.sin(a)))); L=reach*any_(.80,1.16)*(1.0 if level<2 else 1.12); wide=(1.0 if not pine else .92)*(1.0,1.12,1.45)[level]
            nu,nv=((2,2),(2,1),(1,1))[level]; hang=any_(.05,.14) if pine else any_(.10,.22); fold=any_(.10,.2) if level==0 else .13
            spray(m,needles,c-d*.02*L,d,UP,L,L*wide,hang,fold,nu,nv,any_(-.08,.08))
            if level==0 and L>.16*H*.5+.1:
                for s in (-1,1):
                    f=any_(.24,.42); side=unit(np.cross(d,UP)); e=unit(d*.86+side*s*any_(.38,.62)+UP*any_(.02,.30)); spray(m,needles,c+d*L*f+UP*(.012*H*any_(.4,1.6)-hang*L*f*f),e,UP,L*any_(.52,.72),L*any_(.52,.70),any_(.06,.18),any_(.08,.2),2,1,any_(-.1,.1))
    # the leader, and what closes the middle
    for i in range((3,2,2)[level]):
        a=any_(0,3.14)+i*math.pi/(3,2,2)[level]; s=np.array((math.cos(a),0,math.sin(a))); h=H*(.24 if not pine else .2); spray(m,needles,axis(H*.8),unit(axis(H)-axis(H*.8)+s*.02),s,h*any_(.95,1.1),h*.72,0,.02,1,1)
    if not dead:
        for i in range((3,2,1)[level]):
            a=any_(0,3.14)+i*math.pi/(3,2,1)[level]; s=np.array((math.cos(a),0,math.sin(a))); spray(m,needles,axis(H*(bare+.01)*(1 if level==0 else .1)),UP,s,H*(.86 if level==0 else .97),R*(1.25 if level<2 else 1.75),0,.03,1,1)
    return m

def stubs(m,mat,P,d,o,radii,rng,n,span,long_,sides=4,vper=.68,brown=None,skip=.35):
    """Broken branches on a lying trunk; none points into the ground."""
    rows,cols=P.shape[:2]; ends=[]
    for i in range(n):
        s=rng.uniform(*span)*(rows-1); i0=min(rows-2,int(s)); f=s-i0; j=rng.integers(cols-1)
        for _ in range(20):
            if o[i0,j][1]>-skip: break
            j=rng.integers(cols-1)
        c=lerp(P[i0].mean(0),P[i0+1].mean(0),f); r=lerp(radii[i0],radii[i0+1],f); way=unit(o[i0,j]+d[i0]*rng.uniform(.25,.8)+rng.normal(size=3)*.12); L=rng.uniform(*long_)*(1 if rng.random()<.7 else .4); q=rng.uniform(.10,.2)*r+.006
        a=c+o[i0,j]*r*.8; bend=rng.normal(size=3)*.07*L; path=[a,a+way*L*.5+bend*.5,a+way*L+bend]; tube(m,mat,path,[q,q*.72,q*.38],sides,.3,vper,first=(.3,.2,.9)); ends.append((path[2],way,L))
    return ends

def trunk(seed,L,r0,r1,level,mat,lie,sides=(12,8,5),segs=(13,6,3),rough=.035,bow=.05,butt='broken',top='broken',stub=9,crown=0,hollow=False,urep=1.):
    rng=np.random.default_rng(seed); m=Mesh(); n=segs[level]; inner='Heartwood' if level==0 else mat; s=np.linspace(0,1,n+1); wander=np.interp(s,np.linspace(0,1,6),rng.normal(size=6))*bow
    path=np.stack([(s-.5)*L,lie(s),wander],1); radii=lerp(r0,r1,s)*(1+.16*np.exp(-s*9)); P,o,d,_=tube(m,mat,path,radii,sides[level],urep,.68,first=(0,1,0),rough=rough if level==0 else 0,rng=rng)
    if level<2:
        if hollow and level==0:
            c=P[0].mean(0); inside=[c+d[0]*x for x in (0.,.12,.7)]; k=np.array((.80,.74,.55))*radii[0]; path_,dd,X,Y=frames(inside,(0,1,0)); a=np.linspace(0,2*np.pi,sides[0]+1)
            Q=np.array([[inside[i]+(X[i]*math.cos(b)+Y[i]*math.sin(b))*k[i] for b in a] for i in range(3)]); UV=[[(lerp(.52,.98,b/6.2832),lerp(.02,.46,i/2)) for b in a] for i in range(3)]; m.grid('Heartwood',Q,UV,-np.array([[Q[i][j]-inside[i] for j in range(len(a))] for i in range(3)]))
            rim=np.array([P[0],Q[0]]); m.grid('Heartwood',rim,[[(lerp(.52,.98,b/6.2832),.30+.1*i) for b in a] for i in range(2)],np.broadcast_to(-d[0],rim.shape))
        elif butt=='broken': broken(m,P[0],-d[0],rng,.30 if level==0 else .14,inner,fine=2 if level==0 else 1)
        elif butt=='cut': rings(m,P[0],-d[0])
        if top=='broken': broken(m,P[-1],d[-1],rng,.42 if level==0 else .18,inner,fine=2 if level==0 else 1)
        elif top=='cut': rings(m,P[-1],d[-1])
    else:       # far away one flat face is enough
        for q,x in ((P[0],-d[0]),(P[-1],d[-1])): rings(m,q,x,mat,(.5,.5),.2)
    ends=stubs(m,mat,P,d,o,radii,rng,stub if level==0 else stub//2,(.25,.97),(.10,.75)) if level<2 else []
    if crown and level<2:
        for i in range(crown if level==0 else crown//2):
            j=min(len(P)-2,int((.62+.36*rng.random())*n)); c=P[j].mean(0); a=rng.uniform(-1.9,1.9); way=unit(X_dir(d[j],a)+d[j]*rng.uniform(.5,1.1)); l=rng.uniform(.7,1.35); q=c+way*radii[j]*.7
            tube(m,mat,[q,q+way*l*.55-UP*.03*l,q+way*l-UP*.12*l],[.020,.013,.006],4 if level==0 else 3,.3,.68,first=(.3,.2,.9))
            for k in range(3 if level==0 else 0): spray(m,'Dry',q+way*l*rng.uniform(.25,.7)-UP*.05*l,unit(way+rng.normal(size=3)*.35),UP,l*rng.uniform(.5,.75),l*rng.uniform(.4,.6),rng.uniform(.1,.3),.12,2 if level==0 else 1,1)
    return m,P,d,radii,rng
def X_dir(d,a): x=unit(UP-d*(UP@d)); y=np.cross(d,x); return x*math.cos(a)+y*math.sin(a)

def windthrow(seed,level):
    """Torn out by a storm: the trunk rests on its crown and on the plate of earth its roots have lifted."""
    L,r0,r1=8.0,.27,.13; m,P,d,radii,rng=trunk(seed,L,r0,r1,level,'Deadbark',lambda s: lerp(.80,.16,s**.8),butt='none',stub=9,crown=5,bow=.08)
    c=P[0].mean(0)+np.array((.05,-.02,0)); n=(22,12,8)[level]; ax=-d[0]; X,Y=X_dir(ax,0),X_dir(ax,math.pi/2); lobes=rng.uniform(0,6.28,3); w=lambda b: X*math.cos(b)+Y*math.sin(b); a=np.linspace(0,2*np.pi,n+1)
    rim=.88+.12*np.sin(2*a+lobes[0])+.09*np.sin(3*a+lobes[1])+.05*np.sin(7*a+lobes[2]); prof=((.0,.20),(.22,.22),(.45,.19),(.68,.16),(.88,.08),(1.,-.05)) if level==0 else ((.0,.18),(.55,.18),(1.,-.03)); back=((1.,-.05),(.82,-.19),(.50,-.34),(.24,-.60)) if level==0 else ((1.,-.03),(.35,-.45))
    def shell(rows,sign,seed_):
        g=np.random.default_rng(seed_); bump=g.normal(size=(len(rows),n)); bump=(bump*2+np.roll(bump,1,1)+np.roll(bump,-1,1))/2.45*(.055 if level==0 else .03); bump=np.concatenate([bump,bump[:,:1]],1); bump[[i for i,r in enumerate(rows) if r[0] in(0.,1.)]]=0
        Q=np.array([[c+w(b)*rim[j]*k+ax*(h+bump[i][j]*sign) for j,b in enumerate(a)] for i,(k,h) in enumerate(rows)]); UV=[[(.25+.22*k*math.cos(b),.75+.22*k*math.sin(b)) for b in a] for k,h in rows]
        m.grid('Heartwood' if level<2 else 'Deadbark',Q,UV,np.array([[unit(w(b)*(.15+k*.5)+ax*sign) for b in a] for k,h in rows]))
    shell(prof,1,seed+1); shell(back,-1,seed+2)
    for i in range((40,18,7)[level]):      # roots wander outwards from the stem, hang, and end thin
        b=rng.uniform(0,6.28); u=w(b); s=rng.uniform(.30,.97); q=c+u*s*np.interp(b,a,rim)+ax*(.17*(1-s)+.03); way=unit(u*rng.uniform(.8,1.3)+ax*rng.uniform(-.1,.45)+rng.normal(size=3)*.2); l=rng.uniform(.35,1.05); k=rng.uniform(.009,.020)*(1 if i%6 else 2.3)*(1,1.3,2.)[level]; steps=(5,3,2)[level]; path=[q-way*.12]
        for j in range(steps): path.append(path[-1]+way*l/steps); way=unit(way+rng.normal(size=3)*(.30,.34,.2)[level]-UP*.14)
        if min(x[1] for x in path)<-.75: continue
        tube(m,'Heartwood' if level<2 else 'Deadbark',path,[k*(1.5*(1-j/steps)**.8+.12) for j in range(steps+1)],(4,3,3)[level],.35,.35,first=(.3,.2,.9),u0=.56,v0=.04)
    return m

def birch(seed,level):
    """A dead birch, broken at the height of the chest: the upper part still hangs on the stump."""
    rng=np.random.default_rng(seed); m=Mesh(); h=1.25; sides=(10,7,4)[level]
    def bark(path,radii,first,rough=.03):
        # the picture of the bark runs up and down again, so no seam is seen
        path=np.asarray(path,float); P=None
        for i in range(len(path)-1):
            q=np.array([path[i],path[i+1]]); fr=frames(path,first); a=np.linspace(0,2*np.pi,sides+1); o=fr[2][i:i+2,None]*np.cos(a)[None,:,None]+fr[3][i:i+2,None]*np.sin(a)[None,:,None]; P=q[:,None]+o*np.array(radii[i:i+2])[:,None,None]
            v=(.52,.98) if i%2==0 else (.98,.52); m.grid('Heartwood',P,[[(lerp(.505,.995,b/6.2832),v[k]) for b in a] for k in range(2)],o,o)
        return P,fr[1]
    P,d=bark([(0,-.25,0),(.01,.35,.01),(.02,h*.72,0),(.05,h,0)] if level<2 else [(0,-.25,0),(.05,h,0)],(.135,.115,.108,.10) if level<2 else (.13,.10),(1,0,0))
    if level<2: broken(m,P[1],UP,rng,.26,fine=1)
    s=np.linspace(0,1,(7,4,2)[level]); top=np.stack([.06+s*4.3,h+.05-(h-.08)*s**1.15,.10*np.sin(s*2.4)],1); r=.095-.05*s; P,d=bark(top,r,(0,1,0))
    if level<2:
        broken(m,np.array(P[1]),d[-1],rng,.14,fine=1)
        for i in range((17,7)[level]):
            k=rng.uniform(.30,1.)**.8; c=np.array([np.interp(k,s,top[:,j]) for j in range(3)]); a=rng.uniform(-2.2,2.2); w=unit(X_dir(unit(top[-1]-top[0]),a)+unit(top[-1]-top[0])*rng.uniform(.4,1)); l=rng.uniform(.3,1.1); tube(m,'Deadbark' if level==0 else 'Heartwood',[c,c+w*l*.5+rng.normal(size=3)*.04,c+w*l-UP*.1*l],[.014,.009,.003],4 if level==0 else 3,.3,.68 if level==0 else .3,first=(.3,.2,.9),u0=0 if level==0 else .6,v0=0 if level==0 else .06)
    return m

def stump(seed,level,h,r,mat,cut):
    rng=np.random.default_rng(seed); m=Mesh(); sides=(14,9,6)[level]; lobes=rng.uniform(0,6.28); ys=((-.18,0,.07,.17,.6*h,h),(-.15,.0,.12,h),(-.1,h))[level]; flare=((1.75,1.52,1.28,1.12,1.02,1.),(1.6,1.45,1.12,1.),(1.35,1.))[level]
    P,o,d,_=tube(m,mat,[(0,y,0) for y in ys],[r*f for f in flare],sides,1.,.68,first=(1,0,0),rough=.02 if level==0 else 0,rng=rng,fold=(lambda a,i: 1+np.clip(1-np.array(ys)[i]/.22,0,1)*.17*np.cos(5*a+lobes)) if level<2 else None)
    top=np.array(P[-1])
    if cut:
        rings(m,top,UP)
    elif level<2 and h<=.6: crumbled(m,top,UP,rng,.10,mat)
    elif level<2:
        broken(m,top,UP,rng,.42 if h>.6 else .11,'Heartwood' if level==0 else mat,fine=2 if level==0 else 1)
        for i in range((4 if h>.6 else 0) if level==0 else 0):     # single shards that stood longest
            a=rng.uniform(0,6.28); w=np.array((math.cos(a),0,math.sin(a))); q=w*r*.8+UP*(h-.08); l=rng.uniform(.25,.75); t=np.cross(UP,w)*rng.uniform(.05,.10); tip=q+UP*l+w*rng.uniform(-.02,.08)
            m.grid('Heartwood',[[q-t,q+t],[(q+tip)/2-t*.6,(q+tip)/2+t*.7],[tip-t*.1,tip+t*.1]],[[(.6,.05),(.72,.05)],[(.61,.25),(.71,.25)],[(.64,.46),(.68,.46)]],np.broadcast_to(w,(3,2,3))); m.grid('Heartwood',[[q-t-w*.02,q+t-w*.02],[(q+tip)/2-t*.6-w*.015,(q+tip)/2+t*.7-w*.015],[tip-t*.1,tip+t*.1]],[[(.6,.05),(.72,.05)],[(.61,.25),(.71,.25)],[(.64,.46),(.68,.46)]],np.broadcast_to(-w,(3,2,3)))
    else: broken(m,top,UP,rng,.25 if h>.6 else .14,mat,fine=1)
    return m

def snag(seed,level):
    rng=np.random.default_rng(seed); m=Mesh(); H=4.1; n=(9,5,2)[level]; s=np.linspace(0,1,n+1); path=np.stack([.10*s*s,-.2+s*(H+.2),-.05*s],1); r=.185*(1-.32*s)*(1+.5*np.exp(-s*14)); P,o,d,_=tube(m,'Deadbark',path,r,(11,7,5)[level],1.,.68,first=(1,0,0),rough=.03 if level==0 else 0,rng=rng)
    broken(m,P[-1],UP,rng,(.85,.6,.4)[level],'Heartwood' if level==0 else 'Deadbark',fine=2 if level==0 else 1)
    for i in range((13,6,0)[level]):
        y=rng.uniform(1.1,3.9); a=rng.uniform(0,6.28); w=np.array((math.cos(a),0,math.sin(a))); l=rng.uniform(.08,.95)*(1 if rng.random()<.6 else .35); k=rng.uniform(.010,.024); q=np.array((.10*(y/H)**2,y,0))+w*.13; e=unit(w+UP*rng.uniform(-.55,.15)); tube(m,'Deadbark',[q,q+e*l*.5,q+e*l-UP*.06*l],[k,k*.7,k*.3],4 if level==0 else 3,.3,.68,first=(.3,.2,.9))
    return m

def brush(seed,level):
    rng=np.random.default_rng(seed); m=Mesh(); n=(30,15,10)[level]
    for i in range(n):
        a=rng.uniform(0,6.28) if i%3 else rng.normal(0,.35); w=np.array((math.cos(a),0,math.sin(a))); l=rng.uniform(.8,2.1); lay=(i/n); c=np.array((rng.normal()*.30,.05+.50*lay*rng.uniform(.6,1.),rng.normal()*.26)); t=rng.uniform(-.16,.16); k=rng.uniform(.009,.026)*(1.,1.35,2.2)[level]; bend=np.array((0,rng.uniform(-.12,.06),0))+np.cross(w,UP)*rng.uniform(-.12,.12)
        a_,b_=c-w*l*.5-UP*(t*l*.5+.05),c+w*l*.5+UP*(t*l*.5-.05); a_[1]=max(a_[1],.0); b_[1]=max(b_[1],.0); tube(m,'Deadbark',[a_,c+bend*.5,b_] if level<2 else [a_,b_],[k,k*.8,k*.35] if level<2 else [k,k*.5],(5,3,3)[level],.3,.68,first=(.3,.9,.2))
        if level==0 and i%3==0: 
            q=lerp(c,b_,rng.uniform(.2,.8)); e=unit(w+np.cross(w,UP)*rng.choice((-1,1))*rng.uniform(.5,1.2)+UP*rng.uniform(-.1,.5)); tube(m,'Deadbark',[q,q+e*.25,q+e*.5+UP*.03],[k*.6,k*.4,k*.2],3,.3,.68,first=(.3,.9,.2))
    for i in range((14,8,0)[level]):
        a=rng.uniform(0,6.28); w=np.array((math.cos(a),rng.uniform(-.25,.35),math.sin(a))); c=np.array((rng.normal()*.35,rng.uniform(.12,.52),rng.normal()*.30)); l=rng.uniform(.45,.85)*(1,1.1,1.35)[level]; spray(m,'Dry',c,w,UP,l,l*rng.uniform(.6,.85),rng.uniform(.15,.4),.12,(2,1,1)[level],(2,1,1)[level])
    return m

def bush(seed,level,H,W,stems):
    rng=np.random.default_rng(seed); m=Mesh(); thick=(1.,1.3,2.1)[level]; kids=((4,3),(4,),(2,))[level]; bits=((3,2,2),(2,1),(1,1))[level]
    def twig(p,d,l,k,depth):
        n=bits[depth]; bend=rng.normal(size=3)*.10*l; path=[p+d*l*i/n+bend*(i/n)**2+UP*.10*l*(i/n)**2 for i in range(n+1)]; tube(m,'Twigs',path,[k*lerp(1,.45,i/n) for i in range(n+1)],3,.2,1.2,first=(.3,.2,.9))
        if depth<len(kids):
            for i in range(kids[depth]):
                f=rng.uniform(.3,.98); q=np.array([np.interp(f,np.linspace(0,1,n+1),[x[j] for x in path]) for j in range(3)]); e=unit(d+rng.normal(size=3)*.55+UP*.15); twig(q,e,l*rng.uniform(.32,.55),k*.55,depth+1)
    for i in range(stems):
        a=2*math.pi*(i+rng.uniform(-.4,.4))/stems; s=rng.uniform(.15,1)**.7; d=unit(np.array((math.cos(a)*W*s,H*rng.uniform(.75,1.05),math.sin(a)*W*s))); twig(np.array((math.cos(a)*.09*s,-.06,math.sin(a)*.09*s)),d,H*rng.uniform(.72,1.08),rng.uniform(.0065,.012)*thick,0)
    return m
