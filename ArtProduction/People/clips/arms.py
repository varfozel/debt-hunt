"""First-person arms (Arms_1..4): same skeleton, only collar bones, arms and fingers move, the rest stays in the bind pose.
Eye space as in PrototypeHands: x right, y up, z forward, metres. The eye is .23 above and .05 ahead of the middle of the two shoulder joints,
so an Arms_n that is placed under the camera as PrototypeHands.Wear does it shows these clips in the right place."""
from acts import *
import styles
def vkeys(a,ks,kind='pchip'): return curve(a.t,[(t,np.array(v,float)) for t,v in ks],kind=kind)
from work import RUNG,limb
ARMS=('d1','d2','d3','d4')
def eye(P): return .5*(P.J['LeftUpperArm']+P.J['RightUpperArm'])+np.array([0,-.05,.23])
def B(v): v=np.asarray(v,float); return np.stack([-v[...,0],-v[...,2],v[...,1]],-1)      # eye space to the person's space
def rest(k,n): s=-SG[k]; return np.tile([s*.25,-.42,.36],(n,1)),np.tile([s*-.55,.62,.55],(n,1)),np.full(n,.38)
def slerp(a,b,w):
    a,b=unit(np.broadcast_to(a,(len(w),3))),unit(np.broadcast_to(b,(len(w),3))); t=np.arccos(np.clip((a*b).sum(-1),-1,1))[:,None]; s=np.maximum(np.sin(t),1e-6); w=np.asarray(w)[:,None]; return unit(np.where(t<1e-4,a,np.sin((1-w)*t)/s*a+np.sin(w*t)/s*b))
DIAG=26.      # the rig lays an item at 65 degrees to the hand, a torch or a shaft lies flatter in a real palm
def lay(P,k,diag):
    """turn of the socket in the palm, towards the fingers"""
    M=P.M['Hand_'+k[0]]; h=unit(P.J[k+'MiddleProximal']-P.J[k+'Hand']); return rot(M[:,0],np.sign(np.cross(M[:,2],h)@M[:,0])*np.asarray(diag,float))
def carry(al,b0):
    """a direction beside the axis that follows it without turning about it"""
    b=np.empty_like(al); b[0]=unit(b0-al[0]*(b0@al[0]))
    for i in range(1,len(al)):
        v=np.cross(al[i-1],al[i]); c=al[i-1]@al[i]; x=b[i-1]+np.cross(v,b[i-1])+np.cross(v,np.cross(v,b[i-1]))/(1+c); b[i]=unit(x-al[i]*(x@al[i]))
    return b
def strain(P,k,G2,H):
    """how far wrist and forearm are from a comfortable place: 1 = at the end of what a healthy arm does"""
    M=T_(G2)@H; d=P.arm[k].d2; tw=twist_about(M,d); sw=log(T_(rot(d,tw))@M); m=P.M[k+'Hand']; g=SG[k]; fl,dv,pr=-(sw@m[:,0]),g*(sw@m[:,2]),g*tw; u=np.stack([np.where(fl>0,fl/75,-fl/60),np.where(dv>0,dv/20,-dv/35),np.abs(pr)/80],-1); return (u**2*[1.,.7,.6]).sum(-1)+30*(np.maximum(u-1,0)**2).sum(-1)
class Eye(Act):
    def begin(s): s.quiet=0.; s.tr=Track(s.P,s.n); s.tr.hips(np.zeros((s.n,3)),I3); [s.tr.put(b) for b in('Spine','Chest','UpperChest','Neck','Head')]; s.E=eye(s.P); s.over=0; s.p={k:rest(k,s.n) for k in SIDES}; s.shr={k:(0.,0.) for k in SIDES}; s.sl={k:np.zeros(3) for k in SIDES}; s.strain=0.; return s
    def root(s,k): s.tr.clavicle(k,*s.shr[k]); s.tr.move_arm(k,B(np.broadcast_to(np.asarray(s.sl[k],float)*[-SG[k],1,1],(s.n,3))))      # sl: outwards, up, forward
    def fist(s,k,at,axis,curl,top=None,thumb=None,spread=0.):
        """middle of the fist at `at`, thumb side out along `axis`, the top of the fist looks to the elbow (the game's own rule)"""
        P,tr,n=s.P,s.tr,s.n; q=-SG[k]; A=s.E+B(np.broadcast_to(at,(n,3))); al=B(unit(np.broadcast_to(axis,(n,3)))); el=s.E+B([q*.3,-.46,.06]) if top is None else A+B(np.broadcast_to(top,(n,3))); H=grip(P,k,al,el-A,'Hand_'); s.root(k); W=A-mv(H,P.J['Hand_'+k[0]]-P.J[k+'Hand']); tr.arm_ik(k,W,B([q*.42,-1.,-.1]),H,cap=45.); s.over=max(s.over,float(tr.reach.max())); tr.fingers(k,curl if isinstance(curl,(list,tuple)) else [curl*.96,curl,curl*1.03,curl*1.05],spread,curl*.95 if thumb is None else thumb)
    def grab(s,k,at,axis,curl,diag=DIAG,want=62.,start=None,stop=None,still=False,thumb=.80,spread=0.):
        """an item in the fist as a hand really holds it: laid across the palm by `diag` (the socket Hand_ is keyed with it), elbow and wrist where they strain least.
        still: one posture for the whole clip; start, stop: postures (from an earlier grab) the clip must begin and end with. Returns (first posture, last posture)"""
        P,tr,n=s.P,s.tr,s.n; q=-SG[k]; s.root(k); A=s.E+B(np.broadcast_to(at,(n,3))); al=B(unit(np.broadcast_to(axis,(n,3)))); D=lay(P,k,full(diag,n)); off=P.J['Hand_'+k[0]]-P.J[k+'Hand']; S=tr.at(k+'Shoulder',P.J[k+'UpperArm']); c=P.arm[k]; b=carry(al,B([q*.5,-1.,-.2])); side=np.cross(al,b)
        def pole(f,S_,W_): d,o=round_(S_,W_,k); f=np.radians(np.asarray(f,float))[...,None]; return np.cos(f)*d+np.sin(f)*o
        def hand(r,i): r=np.radians(r); return grip(P,k,al[i],np.cos(r)[...,None]*b[i]+np.sin(r)[...,None]*side[i],'Hand_')@T_(D[i])
        def cost(f,r,i): H=hand(r,i); W=A[i]-mv(H,off); _,G1,G2,_,o=c.solve(S[i],W,pole(f,S[i],W),.997); return strain(P,k,G2,H)+.25*((f-want)/40)**2+(np.maximum(o-.10,0)/.01)**2
        ph=np.arange(0,116,5.); ro=np.arange(-180,180,5.); F_,R_=[x.ravel() for x in np.meshgrid(ph,ro,indexing='ij')]
        def enter(H,i): y=mv(H@D[i],P.M['Hand_'+k[0]][:,1]); return np.degrees(np.arctan2(y@side[i],y@b[i]))      # the turn of a given hand in this clip's own frame
        if still or n<6:
            i=np.linspace(0,n-1,7).round().astype(int) if still else np.array([0]); C=np.mean([cost(F_,R_,np.full(len(F_),j)) for j in i],0); j=C.argmin(); f=np.full(n,F_[j]); r=np.full(n,R_[j]); s.strain=max(s.strain,float(C[j]))
        else:
            i=np.unique(np.append(np.arange(0,n,s.sub),n-1)); C=np.stack([cost(F_,R_,np.full(len(F_),j)) for j in i]); dr=(R_[:,None]-R_[None]+180)%360-180; T=.045*((F_[:,None]-F_[None])/5)**2+.045*(dr/5)**2; ends=[]
            for e,p in((0,start),(-1,stop)):
                if p is not None: fe,re=p[0],enter(p[1],i[e]); d=np.abs(F_-fe)/5+np.abs((R_-re+180)%360-180)/5; C[e]=np.where(d<=d.min()+1e-9,C[e]*0,1e6); ends.append((e,fe,re))
            V=C[0].copy(); bk=[]
            for j in range(1,len(i)): W=V[:,None]+T; a=W.argmin(0); bk.append(a); V=W[a,np.arange(len(F_))]+C[j]
            z=[int(V.argmin())]
            for a in reversed(bk): z.append(int(a[z[-1]]))
            z=z[::-1]; f=F_[z].copy(); r=np.degrees(np.unwrap(np.radians(R_[z]))); s.strain=max(s.strain,float(C[np.arange(len(i)),z].max()))
            for e,fe,re in ends: f[e]=fe; r[e]=re+360*np.round((r[e]-re)/360)
            f,r=[PchipInterpolator(i,u)(np.arange(n)) for u in(f,r)]; w=np.minimum(ss(np.arange(n)/(.08/s.dt)),ss((n-1-np.arange(n))/(.08/s.dt))); f,r=[u+(smooth(u,s.dt,.028,False)-u)*w for u in(f,r)]
        H=hand(r,np.arange(n)); W=A-mv(H,off); d=W-S; far=np.linalg.norm(d,axis=-1); e=np.maximum(far-c.len*.975,0)
        if e.max()>0:      # the root follows a target that is too far
            from scipy.ndimage import maximum_filter1d
            e=smooth(maximum_filter1d(e,2*int(.05/s.dt)+1,mode='wrap' if s.loop else 'nearest'),s.dt,.03,s.loop); s.pull=max(getattr(s,'pull',0.),float(e.max())); e=d/far[:,None]*e[:,None]; tr.Q[k+'Shoulder']=tr.Q[k+'Shoulder']+e; tr.slide[k]=tr.slide[k]+e; S=S+e
        tr.arm_ik(k,W,pole(f,S,W),H,cap=45.); s.over=max(s.over,float(tr.reach.max())); cu=np.asarray(curl,float); tr.fingers(k,curl if isinstance(curl,(list,tuple)) else [cu*.80,cu*.97,cu*1.05,cu*1.10],spread,thumb); tr.put('Hand_'+k[0],tr.G[k+'Hand']@D)
        return (f[0],H[0]),(f[-1],H[-1])
    def end(s): s.tr.finish(); return s.tr
def arm(name,frames,loop=False,mask='arms',**meta): return clip(name,frames,loop,mask,feet=False,eye=True,**meta)
def living(a,k,i,amp=1.): return np.stack([a.N(70+i,.003*amp,1,4),.005*amp*a['br']+a.N(71+i,.003*amp,1,4),a.N(72+i,.004*amp,1,4)],-1)
def tilt(axis,yaw,pitch):
    """turns a direction of the eye space: yaw + to the left, pitch + up (degrees)"""
    v=B(np.broadcast_to(axis,(len(np.atleast_1d(yaw)),3))); r=unit(np.cross(v,Z)); v=mv(rot(Z,yaw)@rot(r,pitch),v); return np.stack([-v[...,0],v[...,2],-v[...,1]],-1)
def eyes(f):
    """a clip of the arms is made with the class Eye"""
    def g(a): a.__class__=Eye; a.c['alive']=1.; return f(a.begin())
    return g
@arm('ArmsIdle',150,True)
@eyes
def idle(a):
    a.breathe(2)
    for i,k in enumerate(SIDES): p,x,c=rest(k,a.n); w=a.d((1.1+.9*i,.5,1.),(2.1+.9*i,.7,0.)); a.fist(k,p+living(a,k,10*i,1.6)+np.outer(w,[0,.012,.006]),tilt(x,a.N(75+i,1.5,1,4),a.N(77+i,1.5,1,4)),c+.14*w)
    return a.end()
def pace(name): return {w:styles.FRAMES[name][styles.IDS.index(w)] for w in styles.IDS}
@arm('ArmsWalk',pace('Walk'),True,strides=4,speed=4.)
@eyes
def walk(a):
    ph=a.t/a.T*4
    for i,k in enumerate(SIDES): q=-SG[k]; x=ph-(.5 if k=='Left' else 0); s=wave(x,1.,.03,.25)*(1+a.N(80+i,.06,1,3)); b=wave(2*ph,1.,.30); u=.5+.5*s; p=np.stack([q*(.262-.050*u),-.455+.130*u+.012*b,.23+.21*u],-1)+living(a,k,10*i,.8); a.shr[k]=(1.5*b,3*s); a.fist(k,p,tilt([q*-.50,.70,.50],q*8*s,-12*s),.42+.03*s)
    a.meta=dict(strides=4,speed=4.); return a.end()
@arm('ArmsRun',pace('Run'),True,strides=4,speed=7.)
@eyes
def run(a):
    ph=a.t/a.T*4
    for i,k in enumerate(SIDES): q=-SG[k]; x=ph-(.5 if k=='Left' else 0); s=wave(x,1.,.03,.2)*(1+a.N(80+i,.05,1,3)); b=wave(2*ph,1.,.28); u=np.clip(.5+.5*s,0,None); p=np.stack([q*(.300-.150*u),-.440+.215*u**1.15+.018*b,.10+.31*u],-1)+living(a,k,10*i,1.); a.shr[k]=(2.5*b,5*s); a.fist(k,p,tilt([q*-.42,.78,.46],q*14*s,-14*s),.58+.04*s)
    a.meta=dict(strides=4,speed=7.); return a.end()
LAMP,LAMPAX=np.array([-.21,-.2,.4]),np.array([.035,.033,1.]); THING,THINGAX=np.array([.2,-.205,.42]),np.array([-.05,.06,1.]); SPEARAT,SPEARAX,GAP=np.array([.2,-.2,.36]),unit(np.array([-.06,.05,1.])),.23; AXE,AXEAX=np.array([.235,-.25,.42]),np.array([.1,.84,.54]); AXEROOT=np.array([.0,-.02,-.06])
def low(a,k,i,rise=0.): p,x,c=rest(k,a.n); a.fist(k,p+living(a,k,10*i)+np.outer(full(rise,a.n),[0,1,0]),x,c)
def posture(a,k): H=np.array(a.tr.G[k+'Hand']); S,E,W=a.tr.Q[k+'UpperArm'],a.tr.Q[k+'LowerArm'],a.tr.Q[k+'Hand']; return [swivel(k,S[i],E[i],W[i],H[i]) for i in(0,-1)]
def round_(S,W,k):
    """two directions beside the line shoulder-wrist: 0 degrees = the elbow hangs, 90 = it stands out to the side"""
    u=unit(W-S); d=unit(-Z+u*u[...,2:3]); o=np.cross(u,d); return d,o*np.sign((o*[SG[k],0,0]).sum(-1,keepdims=True)+1e-12)
def swivel(k,S,E,W,H):
    """a pose made by `fist` told in the words of `grab`"""
    d,o=round_(S,W,k); n=E-S; return np.degrees(np.arctan2(n@o,n@d)),H
OUT=np.array([.05,.03,-.13])      # root of an arm that holds something forward: outwards, up, back. Nobody sees it and the forearm runs as flat as in a real grip
@arm('ArmsHoldLight',90,True,mask='leftarm')
@eyes
def light(a): a.breathe(1); low(a,'Right',1); a.sl['Left']=OUT; a.grab('Left',LAMP+living(a,'Left',0),tilt(LAMPAX,a.N(75,.7,1,4),a.N(76,.6,1,4)),.80,want=70.,still=True); return a.end()
def thing_(a,**kw): a.sl['Right']=OUT; return a.grab('Right',THING+living(a,'Right',1),tilt(THINGAX,a.N(75,.8,1,4),a.N(76,.7,1,4)),.82,want=70.,still=True,**kw)
@arm('ArmsHoldItem',90,True,mask='rightarm')
@eyes
def item_(a): a.breathe(1); low(a,'Left',0); thing_(a); return a.end()
def two(a,push=0.,yaw=0.,pitch=0.,gap=GAP,off=(0,0,0),amp=1.,ends=None):
    r=min(1.,a.P.A/Person('d2').A); push=np.asarray(push)*r; gap=np.asarray(gap)*r; off=np.asarray(off)+np.array([0,0,-.36*(1-r)*1.3])      # shorter arms hold everything a little closer
    x=tilt(SPEARAX,full(yaw,a.n)+a.N(75,.6*amp,1,4),full(pitch,a.n)+a.N(76,.5*amp,1,4)); p=SPEARAT+living(a,'Right',1,amp)+np.asarray(off)+x*full(push,a.n)[:,None]; kw=lambda k:dict(still=True) if ends is None else dict(start=ends[k],stop=ends[k])
    return {k:a.grab(k,p+x*(full(gap,a.n)[:,None] if k=='Left' else 0),x,c,want=w,**kw(k))[0] for k,c,w in(('Right',.86,70.),('Left',.84,35.))}
def ready(a): a.sl['Left']=np.array([-.10,-.08,.08]); a.sl['Right']=np.array([.04,.04,-.15])      # the front hand reaches from below, the rear one comes from behind
@arm('ArmsHoldSpear',90,True)
@eyes
def spear_(a): a.breathe(1); ready(a); two(a); return a.end()
@arm('ArmsUse',18,mask='rightarm')
@eyes
def use_(a):
    low(a,'Left',0); p,x,c=rest('Right',a.n); w=curve(a.t,[(0,0),(.22,1),(.32,.98),(.6,0)]); w=np.clip(w,0,1.02); go=np.array([.10,-.16,.55])+0*p; arc=np.sin(np.pi*np.clip(w,0,1))[:,None]*np.array([.03,.03,0]); a.shr['Right']=(3*w,9*w); a.fist('Right',p+(go-p)*w[:,None]+arc,slerp(x,[-.85,.3,.4],np.clip(w,0,1)),curve(a.t,[(0,.38),(.15,.10),(.24,.12),(.33,.50),(.45,.46),(.6,.38)],kind='pchip'),spread=.7*np.clip(w,0,1)); return a.end()
def first(who,name,f):
    """posture of a hold, for the clips that start from it"""
    b=Eye(Person(who),2,True); b.c['alive']=0.; return f(b.begin())
@arm('ArmsThrow',21,mask='rightarm',release=.34)
@eyes
def throw_(a):
    v=lambda ks:vkeys(a,ks,'cubic'); f=lambda *k:curve(a.t,k); p0=first(a.P.id,'item',thing_)[0]; p=v([(0,THING),(.09,(.31,-.17,.29)),(.18,(.40,.00,.10)),(.25,(.35,.11,.20)),(.34,(.11,.00,.53)),(.43,(-.02,-.25,.52)),(.55,(.13,-.43,.43)),(.7,(.25,-.42,.36))]); x=unit(v([(0,unit(THINGAX)),(.09,(-.50,.35,.79)),(.18,(-.90,.42,.10)),(.25,(-.93,.36,.10)),(.34,(-.90,.20,.38)),(.43,(-.84,-.10,.53)),(.55,(-.66,.28,.68)),(.7,unit([-.55,.62,.55]))]))
    low(a,'Left',0); low(a,'Right',1); p1=posture(a,'Right')[1]; a.sl['Right']=vkeys(a,[(0,OUT),(.18,(.09,.05,-.17)),(.34,(-.02,.03,.03)),(.45,(-.04,-.02,.05)),(.7,(0,0,0))],'cubic'); o=curve(a.t,[(0,1),(.27,1),(.36,0),(.7,0)],kind='pchip')
    a.grab('Right',p,x,[curve(a.t,[(0,.82*q),(.27,.78*q),(.34,.14),(.45,.22),(.7,.38)],kind='pchip') for q in(.80,.97,1.05,1.10)],diag=DIAG*o,start=p0,stop=p1,spread=curve(a.t,[(0,0),(.28,0),(.36,.8),(.7,0)],kind='pchip'),thumb=curve(a.t,[(0,.80),(.27,.74),(.34,.2),(.7,.36)],kind='pchip')); return a.end()
@arm('ArmsThrust',15)
@eyes
def thrust_(a):
    f=lambda *k:curve(a.t,k); e=first(a.P.id,'spear',lambda b:(ready(b),two(b))[1]); pu=f((0,0),(.09,-.075),(.20,.215),(.26,.205),(.5,0)); ready(a); go=f((0,0),(.09,-.03),(.20,.13),(.27,.12),(.5,0)); a.sl['Left']=a.sl['Left']+np.outer(go,[0,0,.6]); a.sl['Right']=a.sl['Right']+np.outer(go,[-.3,-.2,1])
    two(a,push=pu,yaw=f((0,0),(.09,-1.5),(.2,1.5),(.5,0)),pitch=f((0,0),(.09,2.5),(.2,-1.),(.5,0)),gap=GAP+f((0,0),(.09,0),(.2,-.07),(.27,-.065),(.5,0)),off=np.outer(f((0,0),(.09,.012),(.2,.03),(.5,0)),[-.5,1,0]),amp=0.,ends=e); return a.end()
def axe_(a): a.sl['Right']=AXEROOT; return a.grab('Right',np.broadcast_to(AXE,(a.n,3)),np.broadcast_to(AXEAX,(a.n,3)),.88,diag=12.,want=48.,still=True)
@arm('ArmsHoldAxe',90,True,mask='rightarm')
@eyes
def holdaxe(a): a.breathe(1); low(a,'Left',0); a.sl['Right']=AXEROOT; a.grab('Right',AXE+living(a,'Right',1),tilt(AXEAX,a.N(75,1.,1,4),a.N(76,1.,1,4)),.88,diag=12.,want=48.,still=True); return a.end()
@arm('ArmsSwing',18,mask='rightarm',hit=.30)
@eyes
def swing_(a):
    v=lambda ks:vkeys(a,ks,'cubic'); f=lambda *k:curve(a.t,k); e=first(a.P.id,'axe',axe_)[0]; p=v([(0,AXE),(.09,(.29,-.15,.36)),(.165,(.335,.01,.30)),(.225,(.28,.02,.40)),(.30,(.075,-.25,.55)),(.37,(-.005,-.36,.50)),(.47,(.12,-.34,.45)),(.6,AXE)]); x=unit(v([(0,unit(AXEAX)),(.09,(.12,.98,.10)),(.165,(.12,.84,-.53)),(.225,(.05,.97,-.10)),(.30,(-.16,.56,.81)),(.37,(-.30,.10,.95)),(.47,(-.10,.52,.84)),(.6,unit(AXEAX))]))
    low(a,'Left',0); a.sl['Right']=vkeys(a,[(0,AXEROOT),(.165,AXEROOT+[.04,.05,-.05]),(.31,(-.03,-.01,.05)),(.40,(-.05,-.04,.05)),(.6,AXEROOT)],'cubic'); a.grab('Right',p,x,.88,diag=12.,want=48.,start=e,stop=e); return a.end()      # held like a hammer: the head lands in the middle of the picture
@arm('ArmsClimb',20,True)
@eyes
def climb_(a):
    import store
    P=a.P; T=a.T; ph=a.t/T; v=2*RUNG/T; dh=.64; m=store.load(P.id,'Climb').meta; zh=m['handtop']-1.60      # the camera of the game is 1.60 m over the root
    while zh<.02: zh+=RUNG
    for i,k in enumerate(SIDES):
        q=-SG[k]; at=.5*(1-i)-.045; z,y,st,u=limb(ph,T,v,at%1,dh,zh,.075,.045); op=np.where(st,0,np.sin(np.pi*np.clip(u,0,1))**1.2); x=(ph-at)%1; e=np.where(st,np.clip(x/dh,0,1),1-u); b_=np.radians(24+36*e); al=np.stack([np.full(a.n,-q*1.),0*b_,0*b_],-1); H=grip(P,k,B(al),B(np.stack([0*b_,-np.sin(b_),np.cos(b_)],-1)),'HandProp_'); W=a.E+B(np.stack([np.full(a.n,q*.165),z,.34-y+.004],-1))-mv(H,P.J['HandProp_'+k[0]]-P.J[k+'Hand']); a.tr.clavicle(k,4+wave(ph,5,at+.02),6+wave(ph,5,at+.02)); a.tr.arm_ik(k,W,B([q*.60,-.70,-.40]),H); a.over=max(a.over,float(a.tr.reach.max())); cu=.78-.45*op; a.tr.fingers(k,[cu*.9,cu,cu*1.04,cu*1.06],op*.4,.85-.5*op)
    a.meta=dict(climb=round(v,3)); return a.end()
@arm('ArmsCart',pace('PullCart'),True,strides=4,speed=2.6)
@eyes
def cart_(a):
    ph=a.t/a.T*4
    for i,k in enumerate(SIDES): q=-SG[k]; b=wave(2*ph,.006,.3); a.shr[k]=(2.,-4.); H=grip(a.P,k,[0,-.97,.24],[-SG[k],.10,-.12]); W=a.E+B(np.stack([np.full(a.n,q*.285),-.74+b,np.full(a.n,-.42)],-1))-H@(a.P.J['HandProp_'+k[0]]-a.P.J[k+'Hand']); a.tr.clavicle(k,2.,-4.); a.tr.arm_ik(k,W,B([q*.5,-.1,-1.]),np.broadcast_to(H,(a.n,3,3))); a.tr.fingers(k,.80,0.,.95)
    a.meta=dict(strides=4,speed=2.6); return a.end()
@arm('ArmsDeath',48)
@eyes
def death_(a):
    """the hands jerk up, reach for the ground and sink out of the picture"""
    f=lambda *k:curve(a.t,k,kind='pchip')
    for i,k in enumerate(SIDES):
        q=-SG[k]; p0,x,c=rest(k,a.n); d=.035*i; p=vkeys(a,[(0,p0[0]),(.16+d,(q*.13,-.30+.03*i,.33)),(.42+d,(q*.21,-.285,.50)),(.66+d,(q*.27,-.50,.50)),(.98,(q*.33,-.84,.40)),(1.6,(q*.33,-.86,.39))]); w=f((0,0),(.16,.45),(.42,1),(.8,.9),(1.1,.7),(1.6,.7)); a.shr[k]=(5*f((0,0),(.16,1),(.5,.3),(1.,0),(1.6,0)),6*f((0,0),(.42,1),(1.,.3),(1.6,.3)))
        a.fist(k,p,slerp(x,[q*-.88,.34,.34],w),f((0,.38),(.10,.15),(.42,.08),(.7,.22),(1.1,.35),(1.6,.35)),spread=f((0,0),(.2,.7),(.5,.6),(1.,.1),(1.6,.1)))
    return a.end()
