"""Raven motion: every clip is a function of time that fills a set of numbers (degrees, centimetres), pose() turns them into bones.
Legs stand by inverse kinematics on fixed foot points, the head is steered in the world so that it stays calm while the body moves."""
import sys
from cards import *
from scipy.optimize import least_squares
FPS=30
UP=np.array([0,0,1.]); FW=np.array([0,1.,0])
DEF=dict(bx=0,bf=0,bz=0,bp=0,by=0,br=0,cp=0,cy=0, n1=0,n2=0,n3=0,ny=0,nr=0, hp=0,hy=0,hr=0, jaw=0,lid=0,thr=0, tp=0,ts=3.5,tw=0,ty=0, sc=0,
  **{k+s:v for s in 'LR' for k,v in dict(wf=1,we=0,ws=0,wt=0,wb=0,wc=0,wh=None,fa=0, air=0,lx=0,lf=0,lz=0,fy=0,fp=0,tt=0,cu=0,ha=0,tr=0).items()})
def frame3(y,z): y=unit(y); z=unit(z-y*(z@y)); return np.stack([np.cross(y,z),y,z],1)
# legs in the air, in the frame of the resting body: knee, ankle, toe joint, toe direction. k=0 tucked under the tail, k=1 stretched down and forward
def _legpts(side,k,tr=0.):
    m=np.array([side,1,1.]); h=J[IDX['Thigh_L']]; l=[np.linalg.norm(J[IDX[b]]-J[IDX[a]]) for a,b in (('Thigh_L','Shin_L'),('Shin_L','Tarsus_L'),('Tarsus_L','Toes_L'))]
    A=[(.4,6.5,-1.0),(-.7,-9.9,-2.7),(-.2,6.2,1.0)]; B_=[(.12,.80-.25*tr,-.58-.2*tr),(.0,-.45,-.90),(.03*(1-tr),.72-1.17*tr,-.70-.19*tr)]; d=[unit(unit(np.array(a,float))*(1-k)+np.array(b)*k+np.array([0,0,-.9])*np.sin(k*np.pi)*(i==2)) for i,(a,b) in enumerate(zip(A,B_))]; K=h+d[0]*l[0]; N=K+d[1]*l[1]; T=N+d[2]*l[2]; return [p*m for p in (h,K,N,T)],[x*m for x in d]
def leg_ik(P,G,Q,s,p):
    sg=1 if s=='L' else -1; ih,ik,ia,it,ig=(IDX[n+'_'+s] for n in ('Thigh','Shin','Tarsus','Toes','Hallux')); Gb,Qb=G[0],Q[0]; H=Qb+Gb@(J[ih]-J[0]); l1,l2,l3=(np.linalg.norm(J[b]-J[a]) for a,b in ((ih,ik),(ik,ia),(ia,it))); g=lambda n:p[n+s]; rest=lambda a,b:unit(J[b]-J[a]); side=np.array([sg,0,0.])
    if g('air')>=1: ground=None
    foot=rot(UP,-g('fy'))@rot(LX,g('fp')); T=J[it]+np.array([g('lx')*sg,g('lf'),g('lz')]); u=rot(UP,-g('fy'))@rot(LX,-g('tt'))@(-rest(ia,it)); A=T+u*l3
    if g('air')<1:
        v=A-H; d=np.linalg.norm(v); dm=min(max(d,abs(l1-l2)+.3),(l1+l2)*.996)
        if d>dm: # leg too short: lift the ankle towards the hip, the foot stays
            A=H+v/d*dm
        v=A-H; d=np.linalg.norm(v); e=v/d; a=(l1*l1-l2*l2+d*d)/(2*d); h=np.sqrt(max(l1*l1-a*a,0)); pole=Gb@np.array([.10*sg,.95,.30]); pole=unit(pole-e*(pole@e)); K=H+e*a+pole*h; T2=A+unit(T-A)*l3
        pts=[H,K,A,T2]; dirs=[unit(K-H),unit(A-K),unit(T2-A)]
    if g('air')>0:
        q,d_=_legpts(sg,g('ha'),g('tr')); q=[Qb+Gb@(x-J[0]) for x in q]; d_=[Gb@x for x in d_]; w=smooth(0,1,g('air'))
        if g('air')>=1: pts,dirs,foot2=q,d_,None
        else: dirs=[unit(a*(1-w)+b*w) for a,b in zip(dirs,d_)]
    Gs=[]; px=side
    for i,(a,b) in enumerate(((ih,ik),(ik,ia),(ia,it))):
        r=rest(a,b); Gs.append(frame3(dirs[i],np.cross(Gb@px,dirs[i])*sg)@frame3(r,np.cross(px,r)*sg).T)
    if g('air')>0:
        fold_=Gs[2]@rot(LX,-g('cu')*(.3+.7*g('ha'))-(1-g('ha'))*62-g('ha')*8); foot=fold_ if g('air')>=1 else slerp(foot,fold_,smooth(0,1,g('air')))
    toes=foot if g('air')>0 else foot@rot(LX,-g('cu')); hal=(foot if g('air')>0 else foot)@rot(LX,(g('cu') if g('air')<=0 else 30*(1-g('ha'))))
    par=[Gb,Gs[0],Gs[1]]
    for i,b in enumerate((ih,ik,ia)): P.L[b]=par[i].T@Gs[i]
    P.L[it]=Gs[2].T@toes; P.L[ig]=Gs[2].T@hal
def pose(p):
    p={**DEF,**p}; P=Pose(); hip=J[IDX['Thigh_L']]*[0,1,1]
    R=rot(UP,-p['by'])@rot(LX,p['bp'])@rot(FW,p['br']); P.L[0]=R; P.t[0]=np.array([p['bx'],p['bf'],p['bz']])+(hip-J[0])-R@(hip-J[0])      # the body turns about the hips
    P.L[1]=rot(NX,-p['cy'])@rot(LX,p['cp'])
    for n,k,y in (('Neck1','n1',.38),('Neck2','n2',.34),('Neck3','n3',.28)): P.L[IDX[n]]=rot(UP,-p['ny']*y)@rot(LX,p[k])@rot(FW,p['nr']*y)
    G,Q=P.fk(); T=rot(UP,-p['hy'])@rot(LX,p['hp'])@rot(FW,p['hr']); h=IDX['Head']; P.L[h]=G[PAR[h]].T@T
    P.L[IDX['Jaw']]=rot(LX,-p['jaw']); th=IDX['Throat']; P.L[th]=rot(LX,12*p['thr']-.35*p['jaw']); P.t[th]=np.array([0,.55,-.35])*p['thr']
    for s,sg in (('L',1),('R',-1)): e=EYE*[sg,1,1]; n,u,w=eyeframe(sg); P.L[IDX['Lid_'+s]]=rot(u,-LIDSIGN[s]*p['lid']*(LID_OPEN-2))
    for s in 'LR': set_wing(P,s,p['wf'+s],p['we'+s],p['ws'+s],p['wt'+s],(p['wb'+s],p['wc'+s]),p['wh'+s],p['fa'+s])
    if p['sc']:
        for s in 'LR': i=IDX['Scapular_'+s]; P.L[i]=rot(LX,p['sc'])@P.L[i]
    set_tail(P,p['ts'],p['tp']+6.*min(p['wfL'],p['wfR']),p['tw'],p['ty']); G,Q=P.fk()      # shut wings rest on the tail
    for s in 'LR': leg_ik(P,G,Q,s,p)
    return P
from parts import _eyeframe as eyeframe
LIDSIGN={s:(1 if np.dot(np.cross(eyeframe(sg)[1],eyeframe(sg)[0]),eyeframe(sg)[2])>0 else -1) for s,sg in (('L',1),('R',-1))}
# --- keys and cycles ---------------------------------------------------------------------------------------------------------
def key(t,*kv):
    """holds and eased moves: key(t, t0,v0, t1,v1, ...)"""
    T,V=np.array(kv[::2],float),np.array(kv[1::2],float); i=int(np.clip(np.searchsorted(T,t,'right')-1,0,len(T)-2)); x=np.clip((t-T[i])/(T[i+1]-T[i]),0,1); return V[i]+(V[i+1]-V[i])*x*x*(3-2*x)
def spl(t,*kv):
    """soft curve through the keys, flat at both ends"""
    from scipy.interpolate import PchipInterpolator as P; return float(P(np.array(kv[::2],float),np.array(kv[1::2],float))(np.clip(t,kv[0],kv[-2])))
def bump(t,a,b,c=None):
    """0 -> 1 -> 0 between a and b"""
    return float(np.sin(np.pi*np.clip((t-a)/(b-a),0,1))**2)
TAU=2*np.pi
def add(p,**k):
    for n,v in k.items(): p[n]=p.get(n,DEF[n])+v
    return p
def blend(a,b,x):
    q={}
    for n in set(a)|set(b): u,v=a.get(n,DEF[n]),b.get(n,DEF[n]); q[n]=(None if u is None and v is None else (a.get('wf'+n[-1],1) if u is None else u)*(1-x)+(b.get('wf'+n[-1],1) if v is None else v)*x)
    return q
def mirror(p):
    q={}
    for n,v in p.items():
        if n[-1] in 'LR' and n[:-1]+'L' in DEF: q[n[:-1]+('R' if n[-1]=='L' else 'L')]=v
        else: q[n]=-v if n in ('bx','by','br','cy','ny','nr','hy','hr','tw','ty') else v
    return q
def tip(P,a=7.1,h=-.7):
    """bill tip and bill direction of a pose"""
    G,Q=P.fk(); i=IDX['Head']; return Q[i]+G[i]@(np.array([0,*bill(a,h)])-J[i]),G[i]@np.array([0,BA[0],BA[1]])
def breathe(t,T): return dict(cp=.7*np.sin(TAU*t*round(T/2.2)/T),bz=.07*np.sin(TAU*t*round(T/2.2)/T+.6),thr=.08)
def look(p,hy,hp,hr=0.): return add(p,hy=hy,hp=hp,hr=hr,ny=.42*hy,nr=.15*hr)
# --- on the ground -------------------------------------------------------------------------------------------------------------
def idle(t):
    p=breathe(t,6.); look(p,key(t,0,0,.55,0,.66,-34,1.55,-34,1.64,-26,2.35,-26,2.5,38,3.3,38,3.4,55,4.25,55,4.42,14,5.2,14,5.32,0,6,0),key(t,0,0,.55,0,.66,-5,1.55,-5,1.64,7,2.35,7,2.5,-3,3.3,-3,3.4,-12,4.25,-12,4.42,5,5.2,5,5.32,0,6,0),key(t,0,0,.55,0,.66,7,1.55,7,1.64,2,2.35,2,2.5,-4,3.3,-4,3.4,-17,4.25,-17,4.42,0,6,0))
    s=key(t,0,0,1.7,0,2.3,1,4.6,1,5.3,0,6,0); add(p,bx=.75*s,br=2.6*s,by=2.0*s,bz=-.25*bump(t,1.7,2.3)-.25*bump(t,4.6,5.3)); f=bump(t,2.95,3.25)+.8*bump(t,5.35,5.62); add(p,tp=7*f,ts=4*f); w=bump(t,4.45,4.95)
    for k in 'LR': p['wf'+k]=1-.075*w; p['we'+k]=2.5*w
    p['sc']=2*w; p['lid']=max(bump(t,.53,.72),bump(t,2.36,2.56),bump(t,4.24,4.46),bump(t,5.6,5.8)); return p
def fit(target,direction,start,free,wd=6.,reg=.02,**fix):
    """numbers of a pose that brings the bill tip to a point: free = names to vary, the rest stays"""
    x0=np.array([start.get(n,DEF[n]) for n in free],float); mk=lambda x:{**start,**fix,**dict(zip(free,x))}
    def err(x): a,d=tip(pose(mk(x))); return np.r_[(a-target),wd*(d-unit(np.asarray(direction,float))),reg*(x-x0)]
    return mk(least_squares(err,x0,diff_step=1e-3).x)
_c={}
def cached(n,f):
    if n not in _c: _c[n]=f()
    return _c[n]
def pk(h,f=18.5,x=0.): return cached(('pk',h,f,x),lambda:fit(np.array([x,f,h]),(0,.35,-.94),dict(bp=-38,n1=-20,n2=-16,n3=-8,hp=-62,tp=6),('bp','n1','n2','n3','hp'),bz=-1.0,bf=-.6,hy=0,ts=4))
def peck(t):
    T=3.; a=pk(.25); b=pk(4.2,17.8); a2=pk(.25,17.6); b2=pk(5.5,17.0); w=key(t,0,0,.12,0,.46,1,1.18,1,1.42,.42,1.62,.42,1.80,1,2.12,1,2.50,0,3,0); u=key(t,.40,1,.52,0,.60,0,.70,1,.80,0,.88,0,.97,.55,1.05,0,1.16,0,1.3,1,1.70,1,1.83,0,2.06,0,2.2,1); q=blend(a if t<1.4 else a2,b if t<1.4 else b2,u); p=blend(breathe(t,T),q,w)
    l=key(t,0,0,1.24,0,1.38,1,1.60,1,1.72,0,3,0); look(p,28*l,34*l,-8*l); g=key(t,2.42,0,2.56,1,2.66,1,2.82,0); add(p,hp=20*g,n3=5*g); p['jaw']=max(9*bump(t,.44,.62),7*bump(t,.72,.90),16*key(t,.96,0,1.04,1,1.10,.35,2.30,.35,2.36,1,2.42,.2,2.5,1.1,2.6,0)); p['thr']=p.get('thr',0)+.5*bump(t,2.45,2.8); p['ts']=p.get('ts',3.5)+2.5*bump(t,.40,.62); j=bump(t,1.90,2.04)*1.; add(p,bp=1.6*j,hr=9*bump(t,1.86,1.96)-9*bump(t,1.96,2.08)); p['lid']=max(bump(t,.02,.2),bump(t,2.2,2.42)); return p
def surf(k,ang,up=0.): p,d,n=on_body(k,ang,1); return p+n*up
def pr1(h=0.): return cached(('pr1',h),lambda:fit(surf(8.1,42,.3+h),(.10,-.35,-.93),dict(n1=16,n2=6,n3=-26,ny=24,hp=-104,hy=30,hr=0),('n1','n2','n3','ny','hp','hy'),reg=.03))
def pr2(h=0.): return cached(('pr2',h),lambda:fit(surf(10.4,84,1.6+h),(.05,-.62,-.78),dict(n1=2,n2=2,n3=-10,ny=92,nr=0,hp=-48,hy=140,hr=0,cy=8),('n1','n2','n3','ny','hp','hy'),reg=.03,wfL=.93,weL=3,brk=0) if False else fit(surf(10.4,84,1.6+h),(.05,-.62,-.78),dict(n1=2,n2=2,n3=-10,ny=92,hp=-48,hy=140,cy=8),('n1','n2','n3','ny','hp','hy'),reg=.03,wfL=.94,weL=2.5))
def preen(t):
    T=4.; a,b=pr1(),pr1(1.6); c,d=pr2(),pr2(1.8); w1=key(t,0,0,.12,0,.52,1,1.62,1,1.95,0,4,0); w2=key(t,0,0,1.60,0,2.05,1,3.40,1,3.86,0,4,0); n1=.5+.5*np.cos(TAU*(t-.52)*3.6); n2=.5+.5*np.cos(TAU*(t-2.05)*3.2); p=breathe(t,T); p=blend(p,blend(a,b,.65*n1),w1); p=blend(p,blend(c,d,.65*n2),w2)
    p['jaw']=5*(w1*(n1)+w2*n2)*(.6+.4*np.sin(t*9)); p['lid']=float(np.clip(.55*w1+.6*w2+bump(t,1.62,1.9),0,1)); add(p,br=3*w2,bx=.4*w2,ts=2*w2,thr=.35*w1,hr=(6*w1+7*w2)*np.sin(TAU*t*1.8)*.5); return p
def hop(t):
    T=.6; x=t/T; air=np.clip((x-.30)/.40,0,1); h=7.5*4*air*(1-air); cr=spl(x,0,.3,.17,1,.30,-.7,.45,0,.70,-.2,.80,.9,1,.3); p=dict(bz=h-2.6*max(cr,0)+1.6*max(-cr,0),bp=-9*bump(x,.08,.45)+5*bump(x,.55,.95),tp=8*bump(x,.62,1.)-4*bump(x,.1,.5),ts=3.5+4*bump(x,.25,.85)); sw=key(x,0,0,.30,-1,.68,1,1,0)
    for s in 'LR': o=.0 if s=='L' else .02; p.update({'lz'+s:h+1.3*bump(x,.30+o,.70),'lf'+s:2.2*sw,'cu'+s:38*bump(x,.30,.72),'fp'+s:-26*bump(x,.24,.44)+14*bump(x,.52,.72),'tt'+s:10*bump(x,.2,.45),'wf'+s:1-.10*bump(x,.18,.80),'we'+s:5*bump(x,.2,.8)})
    look(p,0,0); add(p,n1=-5*bump(x,.05,.45)+3*bump(x,.6,1.)); return p
WALK_T=22/30; WALK_A=7.0; WALK_D=.62        # cycle, half stance length, share of the cycle on the ground
def walk(t):
    x=t/WALK_T; p={}
    for s,o in (('L',0.),('R',.5)):
        y=(x+o)%1
        if y<WALK_D: lf=WALK_A*(1-2*y/WALK_D); lift=0; q=0; e=smooth(.40,WALK_D,y); p.update({'tt'+s:16*e,'cu'+s:-14*e*0})
        else: q=(y-WALK_D)/(1-WALK_D); lf=-WALK_A+2*WALK_A*(q-np.sin(TAU*q)/TAU*.9); lift=4.6*np.sin(np.pi*q)**1.2; p.update({'tt'+s:16*(1-smooth(0,.4,q))-14*bump(q,.45,1.1),'cu'+s:52*bump(q,.0,.95),'fp'+s:-22*bump(q,-.15,.7)+12*bump(q,.6,1.05)})
        p['lf'+s]=lf-1.0; p['lz'+s]=lift
    c=np.cos(TAU*(x-WALK_D/2)); add(p,bx=1.15*c,br=3.6*c,by=3.0*np.sin(TAU*(x-WALK_D/2)),bz=-.5+.35*np.cos(2*TAU*(x-WALK_D/2)),bp=-3+1.2*np.sin(2*TAU*x)); hb=np.sin(2*TAU*(x-.08)); add(p,n1=-3+4.5*hb,n2=-2*hb,hy=0,hp=1.0*hb,tw=-3*c,ty=1.5*np.sin(TAU*x)); return p
def cawp(t,k=1.):
    """one deep call; k scales the body part, the head layer uses the same numbers"""
    i=key(t,0,0,.17,1,.30,0,1.2,0); c=key(t,.14,0,.31,1,.70,1,.98,0,1.2,0); e=key(t,.19,0,.30,1,.62,1,.76,0,1.2,0); r=np.sin(TAU*t*11)*e; h=np.sin(TAU*t*5.5)*c; p=dict(bp=k*(5*i-13*c+1.0*h),bz=k*(.6*i-.8*c),cp=k*(3*i-2*c+1.6*h),n1=7*i-15*c,n2=3*i-9*c,n3=-3*c,hp=-4*i+13*c+1.0*r,jaw=33*e+2.2*r,thr=.08+.2*i+1.25*c+.12*r,tp=k*(-7*c+2*h),ts=3.5+k*8*c,sc=k*3*c,lid=.35*c)
    for s in 'LR': p['wf'+s]=1-k*.10*c; p['we'+s]=k*(5*c+1.2*h)
    return p
def cawfly(t):
    """the call in flight: neck, head and bill only, the game lays it over the beating wings"""
    p=dict(glide(0.)); c=cawp(t,0.); add(p,**{k:.8*c[k] for k in ('n1','n2','n3','hp')}); p.update({k:c[k] for k in ('jaw','thr','lid')}); return p
def perch(t):
    T=6.; p=breathe(t,T); add(p,bp=15,cp=3,n1=5,n2=2,n3=-4,thr=.35,tp=-5); look(p,key(t,0,0,.8,0,.92,42,1.9,42,2.02,30,2.75,30,2.92,-28,3.3,-28,3.42,0,4.2,0,4.33,-48,5.2,-48,5.36,0,6,0),key(t,0,-3,.8,-3,.92,-14,1.9,-14,2.02,4,2.75,4,2.92,-18,3.3,-18,3.42,-3,4.2,-3,4.33,-22,5.2,-22,5.36,-3,6,-3),key(t,0,0,.8,0,.92,-10,1.9,-10,2.02,0,4.2,0,4.33,14,5.2,14,5.36,0,6,0))
    k=key(t,3.40,0,3.52,1,3.95,1,4.12,0); sh=np.sin(TAU*(t-3.45)*7.5)*k; add(p,hr=24*sh,nr=7*np.sin(TAU*(t-3.49)*7.5)*k,br=2.5*np.sin(TAU*(t-3.53)*7.5)*k,thr=.8*k,sc=3*k); s=key(t,0,0,2.1,0,2.7,1,4.9,1,5.6,0,6,0); add(p,bx=-.6*s,br=-2.0*s,bz=-.2*bump(t,2.1,2.7)-.2*bump(t,4.9,5.6)); p['lid']=max(bump(t,.78,.96),bump(t,2.74,2.96),.8*k,bump(t,5.18,5.4))
    for w in 'LR': p['cu'+w]=26; p['lx'+w]=-.5; p['wf'+w]=1-.05*k; p['we'+w]=2.5*k+1.0*sh*(1 if w=='L' else -1)
    f=bump(t,4.05,4.35); add(p,tp=5*f,ts=4*f); return p
# --- in the air ----------------------------------------------------------------------------------------------------------------
AIR=dict(bp=-25,n1=-9,n2=-10,n3=-8,hp=2,airL=1,airR=1,haL=0,haR=0,cuL=35,cuR=35)
def beat(f,amp=1.,mid=0.,fold=1.):
    """one wing beat, f 0..1 from the top: numbers for both wings and the body"""
    f=f%1; D=.55; d=f<D; x=f/D if d else (f-D)/(1-D); up=48*amp+mid; dn=-33*amp+mid; we=dn+(up-dn)*(.5+.5*np.cos(np.pi*x)) if d else dn+(up-dn)*(.5-.5*np.cos(np.pi*x)); b=np.sin(np.pi*x); p={}; u=0 if d else b**1.4; v=b if d else 0; wh=.03+fold*(.60*u+.10*(np.exp(-((f-1.0)/.07)**2)+np.exp(-(f/.07)**2))); wf=.02+fold*.34*u
    for s in 'LR': p.update({'we'+s:we,'wf'+s:wf,'wh'+s:wh,'ws'+s:(-5+20*(.5-.5*np.cos(np.pi*x)) if d else 15-20*(.5-.5*np.cos(np.pi*x)))*amp,'wt'+s:-13*v+17*u,'wb'+s:4*v-7*u,'wc'+s:15*v-17*u,'fa'+s:5*v-4*u})
    p.update(bz=1.35*amp*np.sin(TAU*(f-.30)),bp=-25+2.2*amp*np.sin(TAU*(f-.10)),n1=-9-4.4*amp*np.sin(TAU*(f-.30)),n2=-10-2.6*amp*np.sin(TAU*(f-.3)),tp=2+3*amp*np.sin(TAU*(f-.45)),ts=11+2.5*v,sc=4*u); return p
def fly(t,roll=0.):
    # Level flight takes shallow beats. The hard ones for a climb are a clip of their own, the game mixes the two.
    T=1/3.; p={**AIR,**beat(t/T,.78,3.)}; r=roll
    if r: add(p,br=30*r,hr=7*r,hy=13*r,ny=9*r,tw=-9*r,ts=2,weL=(-1 if r<0 else 3)*abs(r),weR=(-1 if r>0 else 3)*abs(r)); q='L' if r>0 else 'R'; add(p,**{'wf'+q:.05*abs(r)}); p['wh'+q]+=.09*abs(r)
    return p
def climb(t):
    T=1/3.; p={**AIR,**beat(t/T,1.30,4.)}; add(p,ts=3); return p
def glide(t,roll=0.):
    T=2.; a=TAU*t/T; r=roll; p={**AIR}; add(p,bz=.5*np.sin(a),bp=1.2*np.sin(a+.8),ts=12.5-9*0,tp=1.5+1.6*np.sin(a+2),tw=4*np.sin(2*a+.4)*(1-.5*abs(r))); look(p,key(t,0,0,.5,0,.62,-13,1.25,-13,1.37,9,1.75,9,1.87,0,2,0)*(1-.6*abs(r)),2*np.sin(a))
    for s,g in (('L',1),('R',-1)): i=g*r; p.update({'wf'+s:.055+.02*np.sin(a+g)+.09*max(i,0),'wh'+s:.13+.03*np.sin(a*2+g*1.2)+.13*max(i,0)-.05*max(-i,0),'we'+s:6+1.6*np.sin(a+.3*g)+5*max(i,0)-2*max(-i,0),'wb'+s:-2,'wc'+s:-3+2.2*np.sin(2*a+g),'ws'+s:5,'wt'+s:1.8*np.sin(a*2+g*.8)-3*i,'fa'+s:3})
    if r: add(p,br=36*r,hr=9*r,hy=16*r,ny=11*r,tw=-13*r,ts=2.5,by=4*r)
    return p
TO_K,LA_K=1.6,1.5     # these two are written slower than the game plays them, or thirty pictures a second would not hold five beats
def takeoff(t):
    # The leap carries the body 16 cm up on the spot, so that neither feet nor wing tips pass through the ground before the game moves the bird.
    # Five beats in 0.9 s, the first one shallow because the ground is near. The last one runs into Climb.
    t=t/TO_K; T=1.0625; cr=key(t,0,0,.10,1,.19,0,T,0); lp=key(t,.09,0,.20,1,.34,0,T,0); a=key(t,.12,0,.60,1,T,1); g=dict(blend(breathe(0,6.),AIR,a)); g.update(airL=0,airR=0); up_=16*key(t,.17,0,.36,1,.55,1,T,0); add(g,bz=-3.6*cr+4.2*lp+up_,bf=1.2*lp,bp=-13*cr+20*lp*1+13*key(t,.2,0,.34,1,.62,1,T,0),hp=5*lp,tp=14*bump(t,.06,.44),ts=10*key(t,.05,0,.22,1,.75,1,T,.95))
    o=key(t,.02,0,.17,1,T,1); bt=[(.17,.35,1.05,14.),(.35,.53,1.25,9.),(.53,.71,1.32,6.),(.71,.887,1.32,4.5),(.887,T,1.30,4.)]; f=0.; A,m=bt[0][2:]
    for x,y,q,z in bt:
        if t>=x: f=min((t-x)/(y-x),1.); A,m=q,z
    w=beat(f if f<1 else 0.,A,mid=m); shut_={k:v for k,v in dict(weL=26*bump(t,0,.4),weR=26*bump(t,0,.4)).items()}; wing={k:w[k] for k in w if k[0]=='w' and k[-1] in 'LR'}
    if t<.17: q=blend({**{'wf'+s:1. for s in 'LR'}},wing,o); g.update({k:v for k,v in q.items() if k[0]=='w'})
    else: g.update(wing); add(g,bz=(w['bz'])*key(t,.17,0,.5,1),bp=(w['bp']+25)*key(t,.17,0,.5,1),n1=(w['n1']+9)*key(t,.17,0,.5,1),n2=(w['n2']+10)*key(t,.17,0,.5,1))
    air=key(t,.20,0,.31,1,T,1); ha=key(t,0,1,.45,1,.95,0,T,0)
    for s in 'LR': g.update({'air'+s:air,'ha'+s:ha*.92,'cu'+s:35*key(t,.3,0,.8,1,T,1),'lz'+s:2.4*key(t,.13,0,.21,1,T,1)+max(0,(t-.2))*30,'tr'+s:key(t,.18,0,.27,1,T,1),'tt'+s:14*lp,'fp'+s:-30*key(t,.13,0,.21,1,T,1)*(1-air)})
    return g
def land(t):
    # Body upright, tail spread, three quick beats against the way, legs forward. The feet stand at 0.72 s of 1.2. Before that the body comes
    # forward again and the tail goes up, there are 25 cm of feathers behind it.
    t=t/LA_K; T=1.2; a=key(t,0,1,.22,1,.70,0,1.2,0); f0=dict(glide(0.)); g=dict(blend(breathe(0,6.),{k:v for k,v in f0.items() if k[0]!='w'},a)); g.update(airL=0,airR=0); fl=key(t,0,0,.28,1,.46,1,.74,.26,.92,0,1.2,0); up_=key(t,.30,0,.54,1,.84,1,1.12,0); add(g,bp=36*fl,tp=-9*fl+34*up_,ts=13*max(fl,.6*up_),n1=-9*fl,n2=-7*fl,hp=-9*fl,bz=2.6*key(t,.1,0,.5,1,.72,1,.80,0,1.2,0)-3.8*bump(t,.70,1.04),bf=-.8*fl)
    w0={k:v for k,v in f0.items() if k[0]=='w'}; b1=lambda f,A,m:{k:v for k,v in beat(f,A,m,.7).items() if k[0]=='w'}
    if t<.20: w=blend(w0,b1(0.,.85,16),key(t,0,0,.20,1))
    elif t<.40: w=b1((t-.20)/.20,.85,16)
    elif t<.60: w=b1((t-.40)/.20,.85,16)
    elif t<.80: w=b1((t-.60)/.20,.68,19)
    else: w=blend(b1(0.,.68,19),{**{'wf'+s:1. for s in 'LR'},**{'wh'+s:1. for s in 'LR'}},key(t,.80,0,1.10,1,1.2,1)); add(w,weL=15*bump(t,.82,1.12),weR=15*bump(t,.82,1.12))
    for s in 'LR':
        w['ws'+s]=w.get('ws'+s,0)+14*fl; g.update({k:v for k,v in w.items() if k[-1]==s}); g.update({'air'+s:key(t,0,1,.58,1,.72,0,1.2,0),'ha'+s:key(t,0,0,.08,0,.42,1,1.2,1),'cu'+s:35*key(t,0,1,.25,0,1.2,0)-10*bump(t,.4,.72),'lz'+s:2.2*key(t,0,1,.56,1,.72,0,1.2,0)})
    return g
def ground(t):
    """what a feeding bird does, in one long loop: the controller starts every bird at another place of it"""
    for f,T in ((idle,6.),(peck,3.),(lambda x:mirror(idle(x)),6.),(preen,4.),(lambda x:mirror(peck(x)),3.)):
        if t<T: return f(t)
        t-=T
    return idle(0.)
CLIPS={'IdleGround':(idle,6.,1),'Peck':(peck,3.,1),'Preen':(preen,4.,1),'Hop':(hop,.6,1),'Walk':(walk,WALK_T,1),'Caw':(cawp,1.2,0),'TakeOff':(takeoff,1.7,0),'Fly':(fly,1/3.,1),'Glide':(glide,2.,1),'BankLeft':(lambda t:glide(t,1.),2.,1),'BankRight':(lambda t:glide(t,-1.),2.,1),'Land':(land,1.8,0),'PerchIdle':(perch,6.,1),'FlyLeft':(lambda t:fly(t,1.),1/3.,1),'FlyRight':(lambda t:fly(t,-1.),1/3.,1),'GroundLoop':(ground,22.,1),'CawFly':(cawfly,1.2,0),'Climb':(climb,1/3.,1)}
def bake(name):
    f,T,loop=CLIPS[name]; n=int(round(T*FPS)); L=np.zeros((n+1,43,3,3)); t=np.zeros((n+1,43,3))
    for i in range(n+1): P=pose(f(0. if loop and i==n else i/FPS)); L[i]=P.L; t[i]=P.t
    return L,t
def load(i): z=np.load(f'lod{i}.npz'); D={k:z[k] for k in ('V','N','UV','W','T')}; D['part']=[(a,int(b),int(c),int(d)) for a,b,c,d in z['part']]; return D
def seams():
    """how far the clips are apart where one runs into the other (cm, largest over all joints)"""
    q=lambda n,t:pose(CLIPS[n][0](t)).fk()[1]
    for a,ta,b,tb in (('IdleGround',0,'Peck',0),('IdleGround',0,'Preen',0),('IdleGround',0,'Walk',0),('IdleGround',0,'Hop',0),('IdleGround',0,'Caw',0),('Caw',1.2,'IdleGround',0),('IdleGround',0,'TakeOff',0),('TakeOff',1.7,'Climb',0),('Glide',0,'Land',0),('Land',1.8,'IdleGround',0),('GroundLoop',6,'Peck',0),('GroundLoop',9,'IdleGround',0),('GroundLoop',15,'Preen',0)): d=np.linalg.norm(q(a,ta)-q(b,tb),axis=1); print(f'{a} {ta} -> {b} {tb}: {d.max():.2f} cm at {ORDER[int(d.argmax())]}')
if __name__=='__main__':
    # clips.py bake            -> clips.npz with every clip;   clips.py NAME LOD t1 t2 ... -> q_0.npz .. posed meshes for a picture
    from model import posed
    a=sys.argv[1:]
    if a and a[0]=='seams': seams()
    elif a and a[0]=='bake':
        o={}; 
        for n in (a[1:] or CLIPS): L,t=bake(n); o[n+'_L']=L; o[n+'_t']=t; e=np.abs(L[0]-L[-1]).max(); v=np.abs(np.diff(L,axis=0)).max((0,2,3)); k=int(v.argmax()); print(f'{n:11s} {len(L)-1:4d} frames  ends differ {e:.3f}  fastest {ORDER[k]} {v[k]:.2f}/frame')
        np.savez_compressed('clips.npz' if len(a)==1 else 'clips_part.npz',**o); np.savez('rig.npz',names=np.array(ORDER),parent=np.array(PAR),J=J,JT=JT,Z=REST[:,:,2],clips=np.array([(n,str(int(round(v[1]*FPS))),str(v[2])) for n,v in CLIPS.items()]))
    else:
        f=CLIPS[a[0]][0]; D=load(int(a[1]))
        for i,t in enumerate(a[2:]):
            P=pose(f(float(t))); np.savez(f'q_{i}.npz',**posed(D,P)); G,Q=P.fk(); print(t,'tip z %.1f'%tip(P)[0][2],'toes',np.round(Q[IDX['Toes_L']],1),np.round(Q[IDX['Toes_R']],1),'ankle',np.round(Q[IDX['Tarsus_L']],1))
