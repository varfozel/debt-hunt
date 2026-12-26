"""Motion of the hare. A gait is one cycle in the world: feet stand on fixed prints, the centre of mass follows a free-fall curve while no foot is down, the root runs evenly along its path.
clips.py bake -> clips.npz, rig.npz;  clips.py strip OUT.jpg NAME t0 t1 n view.. ;  clips.py check [NAME ..] ;  clips.py bend -> the numbers that CampaignHare.cs knows by heart"""
import sys
from poses import *
FPS=60; G9=981.
def per(keys):
    """smooth closed curve through (phase,value)"""
    k=sorted(keys); t=np.array([a for a,_ in k]+[k[0][0]+1]); v=np.array([b for _,b in k]+[k[0][1]],float); c=CubicSpline(t,v,bc_type='periodic'); return lambda p:float(c((p-t[0])%1+t[0]))
def perp(keys):
    """the same without overshoot"""
    k=sorted(keys); t=np.array([a-1 for a,_ in k]+[a for a,_ in k]+[a+1 for a,_ in k]); v=np.array([b for _,b in k]*3,float); c=PchipInterpolator(t,v); return lambda p:float(c(p%1))
def key(t,*k): a=np.array(k,float).reshape(-1,2); return float(PchipInterpolator(a[:,0],a[:,1])(np.clip(t,a[0,0],a[-1,0])))
def bump(t,a,b): u=np.clip((t-a)/(b-a),0,1); return float(np.sin(np.pi*u)**2)
def mix(a,b,w):
    a={**DEF,**a}; b={**DEF,**b}; f=(lambda k:w) if np.isscalar(w) else (lambda k:w.get(k,w['*'])); return {k:a[k]*(1-f(k))+b[k]*f(k) for k in a}
def add(q,**d):
    q=dict(q)
    for k,v in d.items(): q[k]=q.get(k,DEF.get(k,0.))+v
    return q
def fall(T,flights,z0,z1):
    """height of the centre of mass: free fall in both flights, a soft push in between. flights: ((from,to),(from,to)); z0 at the first take-off, z1 at the second"""
    (a,b),(c,d)=flights; va=G9*(b-a)*T/2; vc=G9*(d-c)*T/2; h=lambda s,L,p0,v0,p1,v1:((2*s**3-3*s**2+1)*p0+(s**3-2*s**2+s)*v0*L+(-2*s**3+3*s**2)*p1+(s**3-s**2)*v1*L)
    def f(p):
        p=p%1; p+=1 if p<a else 0
        if p<=b: t=(p-a)*T; return z0+va*t-G9*t*t/2
        if p<c: L=(c-b)*T; return h((p-b)/(c-b),L,z0,-va,z1,vc)
        if p<=d: t=(p-c)*T; return z1+vc*t-G9*t*t/2
        L=(a+1-d)*T; return h((p-d)/(a+1-d),L,z1,-vc,z0,va)
    return f
class Gait:
    """T seconds, S cm a cycle, kap: curvature of the path (1/cm, to the left +). feet: {leg:(down,up,x,y at touch down)}; swing: {leg:[(share of the swing,x,y,z)..]}; pitch,toe: {leg:[(phase,deg)..]}; body: {name:[(phase,value)..]}"""
    def __init__(s,T,S,feet,swing,pitch,toe,body,com,kap=0.,side=0.):
        s.T,s.S,s.kap,s.feet=T,S,kap,feet; s.side=side; s.body={k:(per(v) if isinstance(v,list) else (lambda p,v=v:v)) for k,v in body.items()}; s.com=com; s.pitch={k:perp(v) for k,v in pitch.items()}; s.toe={k:perp(v) for k,v in toe.items()}; s.sw={}
        for l,(p0,p1,x,y) in feet.items():
            # the hind foot swings along a path of its hock (the foot trails behind it), the fore foot along a path of the paw; place and speed run on without a break where the foot leaves and meets the ground
            e=1e-3; hind=l[0]=='H'; f=(lambda p,l=l:np.r_[s.stand(l,p),0.]+s.heel(l,p)) if hind else (lambda p,l=l:np.r_[s.stand(l,p),0.]); a,b=f(p1),f(p0); va=(f(p1)-f(p1-e))/e; vb=(f(p0+e)-f(p0))/e; L=p0+1-p1
            if not hind: va[2]=vb[2]=0
            ks=np.array([(p1,*a)]+[(p1+u*L,sx,sy,sz) for u,sx,sy,sz in swing[l]]+[(p0+1,*b)]); s.sw[l]=CubicSpline(ks[:,0],ks[:,1:],bc_type=((1,va),(1,vb)))
    def heel(s,l,p): a=np.radians(s.pitch[l](p)-1.5); return np.array([0,-np.cos(a),np.sin(a)])*MT_                      # hock as seen from the ball of the foot
    def root(s,p):
        a=s.kap*s.S*p; d=s.S*p
        return (np.array([(1-np.cos(a))/s.kap,np.sin(a)/s.kap]) if abs(s.kap)>1e-9 else np.array([0.,d])),a
    def stand(s,l,p):
        """print of leg l as the root sees it at phase p"""
        p0,p1,x,y=s.feet[l]; g=1 if l[1]=='L' else -1; pm=.5*(p0+p1); q=np.array([x*g+s.side,y-s.S*(pm-p0)]); (o,a),(c,b)=s.root(pm),s.root(p); M=lambda t:np.array([[np.cos(t),np.sin(t)],[-np.sin(t),np.cos(t)]]); w=o+M(a)@q; return M(b).T@(w-c)      # turning to the left takes forward (0,1) towards +x
    def down(s,l,p): p0,p1=s.feet[l][:2]; return ((p-p0)%1)<=(p1-p0)
    def __call__(s,t):
        p=(t/s.T)%1; q={k:f(p) for k,f in s.body.items()}; q['com']=(s.com[0](p),s.com[1](p)); q['tp']=q.get('tp',0.)
        for l,(p0,p1,x,y) in s.feet.items():
            g=1 if l[1]=='L' else -1; k,sd=('h','f')[l[0]=='F'],l[1]; u=(p-p0)%1
            if u<=p1-p0: xy=s.stand(l,p0+u); z=0.
            else: c=s.sw[l](p0+u)-(s.heel(l,p) if k=='h' else 0); xy=c[:2]; z=max(0.,float(c[2]))
            q[k+'x'+sd]=float(xy[0])*g; q[k+'y'+sd]=float(xy[1]); q[k+'z'+sd]=z; q[k+'p'+sd]=s.pitch[l](p)
            if k=='h': q['ht'+sd]=s.toe[l](p)
        return q
sh=lambda K,d:[((p+d)%1,v) for p,v in K]
# --- flight: 9 m/s, hind feet together, far ahead of the prints of the fore feet; back bends and stretches ---------------------------------------------------------
RT,RS=.30,270.
def run(turn=0.):
    kap=turn/500.; side=-turn*9.4; hd=[(.09,3.6,-32.5,11.2),(.20,3.9,-28.5,12.8),(.35,4.6,-18.5,12.0),(.50,5.4,-9.5,9.6),(.66,5.9,-2.0,9.4),(.81,5.7,2.4,8.6),(.94,5.0,2.6,4.8)]; fd=[(.06,1.8,-6.5,3.4),(.17,2.2,-3.5,5.4),(.34,2.4,4.5,5.8),(.53,2.2,16.5,6.6),(.70,1.8,25,6.8),(.86,1.5,27.0,3.6),(.955,1.4,25.4,1.0)]; o=lambda K:[(f,x,y,z) for f,x,y,z in K]
    sw={}
    for l,K in (('HL',hd),('HR',hd),('FL',fd),('FR',fd)): g=1 if l[1]=='L' else -1; K0=hd if l[0]=='H' else fd; sw[l]=[(f,x*g+side,y,z) for f,x,y,z in K0]
    hp=[(0,16),(.05,14),(.095,46),(.15,104),(.22,140),(.33,160),(.45,146),(.57,112),(.68,78),(.79,48),(.90,27)]; ht=[(0,0),(.105,0),(.15,-28),(.20,45),(.30,40),(.55,18),(.85,-8)]; fp=[(0,-6),(.045,0),(.098,50),(.17,104),(.32,112),(.48,84),(.64,40),(.82,8)]
    B={'Hipsp':[(0,40),(.09,21),(.18,-3),(.30,-12),(.42,-7),(.54,7),(.66,23),(.80,37),(.91,42)],'Spine1p':[(0,27),(.09,13),(.18,-5),(.30,-11),(.42,-7),(.54,1),(.66,13),(.80,24),(.91,28)],'Spine2p':[(0,6),(.09,4),(.18,0),(.30,-3),(.42,-5),(.54,-7),(.66,-5),(.80,1),(.91,5)],'Chestp':[(0,-14),(.09,-4),(.18,9),(.30,11),(.42,2),(.54,-11),(.66,-20),(.80,-22),(.91,-19)],
       'Neck1p':[(0,-20),(.18,-13),(.42,-14),(.66,-22),(.84,-23)],'Neck2p':[(0,-17),(.18,-13),(.42,-13),(.66,-18),(.84,-19)],'Headp':[(0,5),(.2,7),(.42,5),(.66,2),(.84,3)],'ep':[(0,66),(.18,73),(.42,64),(.66,58),(.84,62)],'es':3.,'eq':[(0,6),(.25,12),(.5,2),(.75,-2)],'tp':[(0,2),(.2,24),(.45,14),(.7,-8)]}
    if turn:
        for b,r,y in (('Hips',30,-9),('Spine1',32,-5),('Spine2',34,1),('Chest',34,7),('Neck1',28,11),('Neck2',20,13),('Head',10,15)): B[b+'r']=r*turn; B[b+'y']=y*turn
    d=.018; return Gait(RT,RS,{'HR':(0,.148,4.4,6.4),'HL':(d,.148+d,4.6,5.6),'FR':(.42,.515,1.3,23.4),'FL':(.512,.612,1.5,22.4)},sw,{'HR':hp,'HL':sh(hp,d),'FR':sh(fp,.42),'FL':sh(fp,.512)},{'HR':ht,'HL':sh(ht,d)},B,(per([(0,-1.),(.18,.4),(.42,.6),(.65,-.8)]),fall(RT,((.166,.42),(.612,1.)),17.2-2.9*abs(turn),17.8-2.9*abs(turn))),kap,side)
# --- easy bounds: 4.2 m/s --------------------------------------------------------------------------------------------------------------------------------------
BT,BS=25/60.,175.
def bound():
    hd=[(.10,3.6,-28.0,10.4),(.23,3.9,-24.0,11.6),(.38,4.6,-15.5,10.2),(.54,5.3,-7.0,8.2),(.70,5.6,-1.0,8.2),(.83,5.2,2.2,6.8),(.94,4.7,2.4,4.0)]; fd=[(.07,1.9,-6.5,3.2),(.20,2.3,-3,5.2),(.38,2.4,5.5,5.6),(.58,2.2,16.5,5.8),(.80,1.8,24.4,3.8),(.94,1.7,24.0,1.0)]; hp=[(0,10),(.07,4),(.15,30),(.23,88),(.32,126),(.44,138),(.57,108),(.70,72),(.82,42),(.92,20)]; ht=[(0,0),(.17,0),(.24,-26),(.31,38),(.5,22),(.85,-6)]; fp=[(0,-6),(.08,0),(.155,46),(.25,92),(.42,96),(.60,60),(.80,12)]; sw={l:[(f,x*(1 if l[1]=='L' else -1),y,z) for f,x,y,z in (hd if l[0]=='H' else fd)] for l in ('HL','HR','FL','FR')}
    B={'Hipsp':[(0,40),(.12,23),(.24,4),(.35,-3),(.46,-1),(.59,10),(.71,24),(.86,38)],'Spine1p':[(0,28),(.12,15),(.24,1),(.35,-4),(.46,-3),(.59,4),(.71,14),(.86,26)],'Spine2p':[(0,8),(.12,6),(.24,4),(.35,1),(.46,-3),(.59,-6),(.71,-4),(.86,4)],'Chestp':[(0,-12),(.12,-1),(.24,11),(.35,10),(.46,0),(.59,-12),(.71,-19),(.86,-19)],'Neck1p':[(0,-8),(.24,-2),(.46,-4),(.71,-11),(.86,-11)],'Neck2p':[(0,-5),(.24,-2),(.46,-3),(.71,-7),(.86,-7)],'Headp':[(0,3),(.24,5),(.46,3),(.71,1),(.86,2)],'ep':[(0,40),(.24,48),(.46,38),(.71,32),(.86,36)],'es':3.,'eq':[(0,5),(.25,9),(.5,1),(.75,-2)],'tp':[(0,8),(.24,26),(.5,16),(.75,0)]}
    d=.02; return Gait(BT,BS,{'HR':(0,.23,4.3,7.),'HL':(d,.23+d,4.5,6.),'FR':(.46,.61,1.7,22.),'FL':(.545,.70,1.9,22.)},sw,{'HR':hp,'HL':sh(hp,d),'FR':sh(fp,.46),'FL':sh(fp,.545)},{'HR':ht,'HL':sh(ht,d)},B,(per([(0,-2.4),(.24,.4),(.46,1.),(.70,-1.4)]),fall(BT,((.25,.46),(.70,1.)),17.0,17.5)))
# --- slow hop: 0.53 m/s, begins and ends in the sitting posture, so that single hops can be strung together -------------------------------------------------------------
HT,HS=34/60.,30.
def hop():
    y0,f0=SIT['hyL'],SIT['fyL']; hx,fx=SIT['hxL'],SIT['fxL']; P0={k:SIT[k] for k in ('Hipsp','Spine1p','Spine2p','Chestp','Neck1p','Neck2p','Headp')}; c0=com(solve(SIT)); up=.64
    hd=[(.24,4.7,-25.,9.6),(.50,4.9,-17.5,8.4),(.76,4.6,-14.0,4.6)]; fR=[(.35,2.1,12,3.2),(.75,2.0,24,3.2)]; fL=[(.35,2.1,11.5,3.0),(.75,2.0,21.5,3.0)]; sw={'HL':hd,'HR':[(f,-x,y,z) for f,x,y,z in hd],'FL':fL,'FR':[(f,-x,y,z) for f,x,y,z in fR]}
    K=lambda n,*v:[(0,P0[n])]+list(zip((.16,.32,.48,.64,.82),v))
    B={'Hipsp':K('Hipsp',32,18,12,20,40),'Spine1p':K('Spine1p',26,12,7,15,34),'Spine2p':K('Spine2p',9,4,0,1,9),'Chestp':K('Chestp',-4,3,-6,-15,-23),'Neck1p':K('Neck1p',9,4,0,2,10),'Neck2p':K('Neck2p',9,6,2,4,11),'Headp':K('Headp',4,2,-2,-2,2),'ep':[(0,4.),(.3,12),(.6,6),(.82,-2)],'es':0.,'tp':[(0,46.),(.35,28),(.64,22),(.82,34)]}
    hp=[(0,0),(.30,0),(.48,24),(up,74),(.74,72),(.87,34),(.96,5)]; ht=[(0,0),(.52,0),(up,-22),(.74,24),(.9,2)]; r0,r1=.36,1.03; l0,l1=.47,1.10; pf=lambda a,b:[(a,-4),(a+.08,0),(b-.12,0),(b,30),(b+.06,58),(b+.14,34)]
    return Gait(HT,HS,{'HR':(0,up,hx,y0),'HL':(.0,up,hx,y0),'FR':(r0,r1,fx,f0+HS*(1-r0)),'FL':(l0,l1,fx,f0+HS*(1-l0))},sw,{'HR':hp,'HL':hp,'FR':pf(r0,r1),'FL':pf(l0,l1)},{'HR':ht,'HL':ht},B,(per([(0,c0[1]),(.16,c0[1]+3.4),(.32,c0[1]+7.4),(.48,c0[1]+8.6),(.64,c0[1]+6.6),(.82,c0[1]+2.4)]),per([(0,c0[2]),(.16,c0[2]+.9),(.32,c0[2]+1.0),(.48,c0[2]+.5),(.64,c0[2]+1.5),(.80,c0[2]+2.9),(.90,c0[2]+1.9)])))
# --- hook: 90 degrees in 0.4 s. The fore feet brake outside of the turn, the rump swings round in the air, the hind feet come down beyond and push off the new way ------------------
KT=22/60.; KA,KB=.112,.236                                                                                          # fore feet down until KA, in the air until KB, hind feet down until KT
HK={1:{'FR':(8.,0.),'FL':(6.,0.),'HR':(5.,-3.),'HL':(7.,3.)},-1:{'FR':(4.,-1.5),'FL':(7.,1.5),'HR':(5.,1.5),'HL':(6.,-1.5)}}                                                    # prints: this far outside of the turn and ahead (cm), found by `clips.py tune`
class Hook:
    def __init__(s,sg):
        s.sg=sg; s.base=R0; s.T=KT; n=4800; t=np.linspace(0,KT,n+1); V=np.array([[0,500.],[150.,214.],[420.,0.]]); w1=smooth(-.012,KA+.004,t); w2=smooth(KB-.004,KT+.012,t); v=V[0]+(V[1]-V[0])*w1[:,None]+(V[2]-V[1])*w2[:,None]; c=np.concatenate([[[0,0]],np.cumsum((v[1:]+v[:-1])*.5*np.diff(t)[:,None],0)]); s.t=t; s.c=c*[sg,1]; s.v=v
        s.yaw=PchipInterpolator([0,.05,KA,.17,KB,.30,KT],np.array([0,7,27,54,75,87,90.])*sg); s.phi=PchipInterpolator([0,KA,KB,KT],[.42,.612,1.,1.166]); out=lambda ti,a,ah,l,x,y:(s.at(ti)[0]+np.array([a*sg,ah]))+s.turn(s.yaw(ti))@np.array([x,y])
        s.lp={'FR':(0,.066,-1.6,9.),'FL':(.046,KA,1.6,9.),'HR':(KB,.352,-4.4,-9.),'HL':(.246,KT,4.4,-9.)}; s.place()
    def place(s):
        s.pr={l:(a,b,s.at(.5*(a+b))[0]+s.turn(s.yaw(.5*(a+b)))@np.array([x-HK[s.sg][l][0]*s.sg,y+HK[s.sg][l][1]])) for l,(a,b,x,y) in s.lp.items()}
    def turn(s,deg): a=np.radians(deg); return np.array([[np.cos(a),np.sin(a)],[-np.sin(a),np.cos(a)]])            # root frame -> world for a root turned to the left
    def at(s,t): return np.array([np.interp(t,s.t,s.c[:,k]) for k in (0,1)]),float(s.yaw(t))
    def print_(s,l,t): c,y=s.at(t); return s.turn(y).T@(s.pr[l][2]-c)
    def down(s,l,p): a,b,_=s.pr[l]; return a<=p*s.T<=b
    def height(s,t):
        h=lambda u,L,p0,v0,p1,v1:((2*u**3-3*u*u+1)*p0+(u**3-2*u*u+u)*v0*L+(3*u*u-2*u**3)*p1+(u**3-u*u)*v1*L); v=G9*(KB-KA)/2
        return h(t/KA,KA,16.6,-34.,14.8,v) if t<KA else 14.8+v*(t-KA)-G9*(t-KA)**2/2 if t<KB else h((t-KB)/(KT-KB),KT-KB,14.8,-v,16.6,34.)
    def __call__(s,t):
        t=float(np.clip(t,0,KT)); p=float(s.phi(t)); f=s.base; q=f(p*f.T); g=s.sg; k=lambda *a:key(t,*a); q['com']=(f.com[0](p),s.height(t)); lean=k(0,8,.05,28,KA,37,.17,36,KB,38,.30,32,KT,12); bend=k(0,2,.06,12,KA,18,.17,20,KB,13,.31,4,KT,0)
        for b,r,y in (('Hips',.92,-.95),('Spine1',.97,-.5),('Spine2',1,.05),('Chest',1,.55),('Neck1',.8,.9),('Neck2',.6,1.15),('Head',.3,1.4)): q[b+'r']=lean*r*g; q[b+'y']=bend*y*g
        dip=bump(t,-.02,KA+.03); q['Chestp']-=5*dip; q['Hipsp']+=7*bump(t,.08,.34); q['Spine1p']+=5*bump(t,.08,.34); q['tp']-=10*dip; q['epL']=9*np.sin(t*40); q['epR']=-9*np.sin(t*40+.5)
        for l,(a,b,w) in s.pr.items():
            sd=l[1]; m=1 if sd=='L' else -1; k_='h' if l[0]=='H' else 'f'; bx,by=q[k_+'x'+sd]*m,q[k_+'y'+sd]; p0,p1=f.feet[l][:2]
            if a<=t<=b: x,y=s.print_(l,t); z=0.
            else:
                lift=(b,p1) if t>b else (b-9,p1); d0=s.print_(l,b)-f.stand(l,p1) if t>b else np.zeros(2); d1=s.print_(l,a)-f.stand(l,p0) if t<a else np.zeros(2)
                if t<a: d=d1*smooth(max(0,a-.13),a,t)
                else: d=d0*smooth(b+.12,b,t)
                x,y=np.array([bx,by])+d; z=q[k_+'z'+sd]
            q[k_+'x'+sd]=float(x)*m; q[k_+'y'+sd]=float(y); q[k_+'z'+sd]=z
        return q
# --- on the spot ----------------------------------------------------------------------------------------------------------------------------------------------------
def nose(t,T,rate=6.,bursts=2): a=np.sin(2*np.pi*round(rate*T)*t/T); return 7*a*max(0.,np.sin(2*np.pi*bursts*t/T+.6))**.5
def breath(q,t,T,n,a=1.): b=np.sin(2*np.pi*n*t/T); return add(q,Spine1p=.8*a*b,Spine2p=-.5*a*b,Hipsp=-.6*a*b,z=.10*a*b)
def sit(t):
    T=10.; q=breath(SIT,t,T,13); w=2*np.pi*t/T; look=key(t,0,0,1.2,0,1.6,14,4.0,14,4.4,-5,6.6,-5,7.0,9,8.6,9,9.2,0,10,0); up=key(t,0,0,4.0,0,4.4,5,6.5,5,7,0,10,0); q=add(q,Heady=look,Neck2y=look*.55,Neck1y=look*.25,Headp=up*.6,Neck2p=up,Neck1p=up*.6,Headr=2.5*np.sin(w*2),nose=nose(t,T))
    e=lambda a:key(t,*a); return add(q,erL=e((0,0,1.0,0,1.25,38,2.6,38,2.9,8,5.4,8,5.65,48,6.3,48,6.6,0,10,0)),erR=e((0,0,2.3,0,2.55,30,3.6,30,3.9,0,7.4,0,7.65,42,8.8,42,9.1,0,10,0)),epL=4*np.sin(w)+e((0,0,5.4,0,5.7,-8,6.4,-8,6.8,0,10,0)),epR=4*np.sin(w+1)+e((0,0,7.3,0,7.6,-9,8.7,-9,9.1,0,10,0)),tp=3*np.sin(w*3))
def feed(t):
    T=9.; d=key(t,0,1,3.9,1,4.35,0,7.7,0,8.25,1,9,1); q=mix(SIT,FEED,d); q=breath(q,t,T,12,.7); w=2*np.pi*t/T; b=key(t,0,1,3.5,1,3.9,0,8.3,0,8.6,1,9,1); nib=np.sin(2*np.pi*3.*t)*b; crop=sum(bump(t,a,a+.24) for a in (.55,1.25,2.05,2.8)); ch=key(t,0,0,4.4,0,4.6,1,7.4,1,7.6,0,9,0); side=key(t,0,-4,.7,-4,1.1,7,2.1,7,2.5,-2,3.8,-2,4.3,6,7.6,6,8.3,-4,9,-4)
    return add(q,Headp=-1.6*nib+5*crop,Neck2p=2.2*crop,jaw=3.2*max(0,np.sin(2*np.pi*5*t))*(b+ch)+2*crop,nose=5*np.sin(2*np.pi*5*t)*(b+ch*.7),Heady=side,Neck2y=side*.6,Neck1y=side*.3,epL=5*np.sin(w*2)-6*ch,epR=5*np.sin(w*2+2)-6*ch,erL=key(t,0,0,1.6,0,1.9,34,3.0,34,3.3,0,5,0,5.3,30,7,30,7.3,0,9,0),erR=key(t,0,10,2.2,10,2.5,40,3.6,40,4.0,0,5.8,0,6.1,40,7.2,40,7.5,10,9,10),tp=3*np.sin(w*2))
def alert(t):
    T=8.; q=breath(ALERT,t,T,14,.8); w=2*np.pi*t/T; look=key(t,0,0,1.5,0,1.85,16,3.6,16,4.0,-12,6.2,-12,6.6,0,8,0); q=add(q,Heady=look,Neck2y=look*.5,Neck1y=look*.25,Chesty=look*.12,nose=nose(t,T,6.5,3),z=.15*np.sin(w*2),Headr=2*np.sin(w))
    e=lambda a:key(t,*a); return add(q,erL=e((0,6,.6,6,.85,55,2.0,55,2.25,-8,3.8,-8,4.05,40,5.2,40,5.5,6,8,6)),erR=e((0,6,1.3,6,1.55,48,2.9,48,3.15,0,4.6,0,4.85,60,6.4,60,6.65,6,8,6)),epL=e((0,0,2.1,0,2.35,-10,3.8,-10,4.1,0,8,0)),epR=e((0,0,4.5,0,4.8,9,6.4,9,6.7,0,8,0)),gzL=.4*np.sin(w*3),gzR=.4*np.sin(w*3+1),gyL=.3*np.sin(w*2))
UP_T,DN_T,TH_T=36/60.,36/60.,54/60.
def rise(t):
    # head and ears first, then the chest leaves the ground, the paws are drawn in, a little too far up and back
    a=sit(0.); b=alert(0.); u=t/UP_T; hd=key(u,0,0,.42,.82,.72,1.06,1,1); ch=key(u,0,0,.10,-.03,.68,1.05,.86,1.015,1,1); hp=key(u,0,0,.20,0,.80,1.03,1,1); hg=key(u,0,0,.16,0,.46,1,1,1); w={'*':ch,**{k:hd for k in ('Headp','Neck2p','Neck1p','Heady','epL','epR','erL','erR')},**{k:hp for k in ('Hipsp','Spine1p','y','z','tp')},**{k+s:hg for k in ('hang',) for s in 'LR'}}; return add(mix(a,b,w),fzL=1.5*bump(u,.12,.6),fzR=1.5*bump(u,.16,.64),fpL=35*bump(u,.05,.5),fpR=35*bump(u,.09,.54))
def sink(t):
    a=alert(0.); b=sit(0.); u=t/DN_T; ch=key(u,0,0,.62,1.04,.80,1.0,1,1); hd=key(u,0,0,.30,.15,.80,1.03,1,1); hg=key(u,0,0,.34,0,.62,1,1,1); w={'*':ch,**{k:hd for k in ('Headp','Neck2p','Neck1p','Heady','epL','epR','erL','erR')},**{'hang'+s:hg for s in 'LR'}}; return add(mix(a,b,w),z=-.9*bump(u,.52,.95),Chestp=-3*bump(u,.5,.95),fzL=1.2*bump(u,.34,.66),fzR=2.0*bump(u,.38,.74))
def thump(t):
    """one hind foot beats the ground twice, the body braces itself"""
    q=sit(0.); br=key(t,0,0,.10,1,.62,1,.9,0); up=lambda a:key(t,a-.13,0,a-.03,1,a,.93,a+.045,0) if a-.13<=t<=a+.045 else 0.; k=up(.24)+up(.46); hit=sum(np.exp(-(t-a)/.035)*np.sin((t-a)*2*np.pi*14) for a in (.285,.505) if t>=a); return add(q,Hipsp=-7*br+2.5*hit,Hipsr=-3*br,Spine1p=-4*br,z=1.2*br+.3*hit,y=.6*br,hzR=5.2*k,hpR=12*k,htR=6*k,Neck2p=8*br,Neck1p=5*br,Headp=2*br+1.2*hit,epL=-10*br+3*hit,epR=-10*br+3*hit,erL=20*br,erR=26*br,tp=-14*br)
def lie(t):
    T=6.; q=breath(LIE,t,T,6,1.1); w=2*np.pi*t/T; return add(q,nose=.5*nose(t,T,5.,1),epL=1.5*np.sin(w),epR=1.5*np.sin(w+1.4),erL=4*bump(t,2.,2.6),erR=5*bump(t,3.6,4.3))
R0,R1,R2,B0,H0=run(),run(1.),run(-1.),bound(),hop(); K1,K2=Hook(1),Hook(-1)
CLIPS={'Sit':(sit,10.,1),'Feed':(feed,9.,1),'Up':(rise,UP_T,0),'Alert':(alert,8.,1),'Down':(sink,DN_T,0),'Hop':(H0,HT,1),'Bound':(B0,BT,1),'Run':(R0,RT,1),'RunLeft':(R1,RT,1),'RunRight':(R2,RT,1),'HookLeft':(K1,KT,0),'HookRight':(K2,KT,0),'Thump':(thump,TH_T,0),'Lie':(lie,6.,1)}
def world(name,t):
    """where the root is after t seconds: place (cm) and heading (degrees, to the left +)"""
    f=CLIPS[name][0]
    if isinstance(f,Gait): c,a=f.root(t/f.T); return c,float(np.degrees(a))
    if isinstance(f,Hook): return f.at(min(t,KT))
    return np.zeros(2),0.
def at(name,t): f,T,loop=CLIPS[name]; return solve(f(t%T if loop else min(t,T)))
def strip(out,name,t0,t1,n,views,cell=(330,250),world=True):
    D=seen(0); rows=[]; f=CLIPS[name][0]; g=f if isinstance(f,Gait) else None
    for v in views:
        row=[]
        for t in np.linspace(t0,t1,n): V,N=posed(D,at(name,t)); I=render(V,N,D['T'],v[:2],cell[0],cell[1],D['C'],span=v[2] if len(v)>2 else 100,mid=(0,-2,v[3] if len(v)>3 else 17)); cv2.putText(I,'%.3f'%t+(' %.2f'%((t/g.T)%1) if g else ''),(cell[0]-110,16),cv2.FONT_HERSHEY_SIMPLEX,.42,(40,40,40),1,cv2.LINE_AA); row.append(I)
        rows.append(np.hstack(row))
    cv2.imwrite(out,np.vstack(rows),[cv2.IMWRITE_JPEG_QUALITY,86])
def why(name,all_=False):
    """which leg does not reach or bends too far, and when"""
    f,T,loop=CLIPS[name]
    for t in np.arange(0,T,T/40):
        i={}; q=f(t); P=solve(q,i); G,Q=P.fk(); o={}
        for k,v in i.items():
            d=isinstance(f,Gait) and f.down(k[0].upper()+k[-1],t/T); m=v[-1]
            if all_ or m[1]>(.05 if d else 2.) or m[2]<30: o[k]=('down' if d else 'air','%.1f'%m[1],'%.0f deg'%m[2])
        if o: print('%.3f'%(t/T),'hip',Q[I_['Thigh_L']][1:].round(1),'shoulder',Q[I_['Arm_L']][1:].round(1),'pawL %.0f %.0f pawR %.0f %.0f hockL'%(q['fyL'],q['fzL'],q['fyR'],q['fzR']),Q[I_['Foot_L']][1:].round(1),o)
def tune(sg):
    """where the feet have to stand in the hook so that every leg reaches its print from the first to the last moment"""
    K=K1 if sg>0 else K2; H=HK[K.sg]
    for l in H:
        k=('hind' if l[0]=='H' else 'fore')+l[1]; best=None; a,b=K.lp[l][:2]; ts=np.linspace(a+1e-4,b-1e-4,7)
        for dx in np.arange(3.,13.1,1.):
            for dy in np.arange(-9.,9.1,1.5):
                H[l]=(float(dx),float(dy)); K.place(); m=[]; e=[]
                for t in ts: i={}; q=K(t); solve(q,i); m.append(i[k][-1][1]); e.append(i[k][-1][3])
                sc=max(m)*10+max(e)+.02*abs(dx-9.5)
                if best is None or sc<best[0]: best=(sc,H[l],round(max(m),2),round(max(e),2))
        H[l]=best[1]; K.place(); print(l,best[1:])
    print(K.sg,repr(H))
def above(out,seq,n):
    """several clips one after the other seen from above and from the side in the world, every picture one moment. seq: NAME:from:to,NAME:from:to .."""
    D=seen(0); fr=[]; pos=np.zeros(2); yaw=0.
    for part in seq.split(','):
        nm,a,b=part.split(':'); a,b=float(a),float(b); m=max(2,int(round((b-a)*60))); c0,y0=world(nm,a); R=lambda d:np.array([[np.cos(np.radians(d)),np.sin(np.radians(d))],[-np.sin(np.radians(d)),np.cos(np.radians(d))]])
        for t in np.linspace(a,b,m+1)[:-1]: c,y=world(nm,t); fr.append((pos+R(yaw-y0)@(c-c0),yaw+y-y0,nm,t))
        c,y=world(nm,b); pos=pos+R(yaw-y0)@(c-c0); yaw+=y-y0
    pick=[fr[i] for i in np.linspace(0,len(fr)-1,n).round().astype(int)]; allV=[]; 
    for c,y,nm,t in pick: V,N=posed(D,at(nm,t)); r=rot(UP,-y); V=V@r.T+np.array([c[0],c[1],0]); N=N@r.T; allV.append((V,N))
    P=np.concatenate([v for v,_ in allV]); lo,hi=P.min(0),P.max(0); mid=(lo+hi)/2; span=max(hi[0]-lo[0],(hi[1]-lo[1])*1.0)+20; h=int(900*(hi[1]-lo[1]+20)/span); w=int(900*(hi[0]-lo[0]+20)/span); T=np.concatenate([D['T']+k*len(D['V']) for k in range(n)]); I=render(P,np.concatenate([v for _,v in allV]),T,(180,89),w,h,np.tile(D['C'],(n,1)),span=(hi[0]-lo[0]+20),mid=tuple(mid)); cv2.imwrite(out,I,[cv2.IMWRITE_JPEG_QUALITY,88]); print(out,I.shape,'path',(hi-lo).round())
def check(names=None):
    """does a standing foot stay where it is, does the middle of mass fall freely, does anything go through the ground, how far are legs bent"""
    D=seen(1)
    for n in names or CLIPS:
        f,T,loop=CLIPS[n]; g=f if isinstance(f,Gait) else None; m=int(round(T*FPS)); hz=4 if m<40 else 1; ts=np.arange(m*hz+1)/(FPS*hz); st_=1 if m<200 else 6; ts=ts[::st_]; low=9; slip=0; air=0; bend=[180.,180.]; C=[]; hp=[]; last=None; jump=0
        for t in ts:
            i={}; q=f(t if t<T or not loop else 0.); P=solve(q,i); G,Q=P.fk(); C.append(com(P)); V,_=posed(D,P); low=min(low,V[D['part']==0][:,2].min()); bend=[min(bend[0],i['hindL'][-1][2],i['hindR'][-1][2]),min(bend[1],i['foreL'][-1][2],i['foreR'][-1][2])]; ph=(t/T)%1 if loop else t/T; st=lambda l:(g is None and not isinstance(f,Hook)) or f.down(l,ph); air=max([air]+[i[k+s][-1][1] for k,l in (('hind','H'),('fore','F')) for s in 'LR' if not st(l+s)]); slip=max([slip]+[i[k+s][-1][1] for k,l in (('hind','H'),('fore','F')) for s in 'LR' if st(l+s) and q.get('hang'+s,0)<.01]); jump=max(jump,0 if last is None else np.linalg.norm(Q-last,axis=1).max()); last=Q
        C=np.array(C); s=f'{n:9s} {T:.3f} s  standing foot off by {slip:.2f} cm, swinging {air:.1f}, lowest skin {low:.2f}, knee >= {bend[0]:.0f}, elbow >= {bend[1]:.0f} deg, fastest joint {jump*FPS*hz/st_/100:.1f} m/s'
        if g: s+=f'  speed {g.S/g.T/100:.2f} m/s, middle of mass {C[:,2].min():.1f}..{C[:,2].max():.1f} cm'
        if loop: a,b=solve(f(0.)).fk()[1],solve(f(T-1e-6)).fk()[1]; s+=f'  ends apart {np.abs(a-b).max():.3f} cm'
        print(s,flush=True)
def bake():
    o={}; info=[]
    for n,(f,T,loop) in CLIPS.items():
        m=int(round(T*FPS)); L=np.zeros((m+1,NB,3,3)); t=np.zeros((m+1,NB,3))
        for i in range(m+1): P=solve(f(0. if loop and i==m else i/FPS)); L[i]=P.L; t[i]=P.t
        o[n+'_L']=L; o[n+'_t']=t; info.append((n,str(m),str(loop)))
    np.savez_compressed('clips.npz',**o); np.savez('rig.npz',names=np.array(ORDER),parent=np.array(PAR),J=J,JT=JT,Z=REST[:,:,2],clips=np.array(info)); print('baked',len(info),'clips',sum(int(x[1]) for x in info),'frames')
def table():
    """What Assets/Scripts/World/CampaignHare.cs has to know about the clips. If it does not fit, the feet slide."""
    f=lambda v,n:((f'{v:.{n}f}'.rstrip('0').rstrip('.') if n else f'{v:.0f}') or '0').replace('-0.','-.'); g=lambda v,n:(lambda x:x[1:] if x.startswith('0.') else x)(f(v,n)); c=lambda v,n:g(v,n)+('f' if '.' in g(v,n) else '')
    print('// Metres of one cycle and metres per second of the three gaits.'); print('const float '+','.join(f'{n}Long={c(S/100,4)}' for n,S in (('Hop',HS),('Bound',BS),('Run',RS)))+','+','.join(f'{n}Fast={c(S/100/T,2)}' for n,S,T in (('Hop',HS,HT),('Bound',BS,BT),('Run',RS,RT)))+';')
    print(f'// A hook to the left, sixty times a second: metres to the side and ahead, degrees.  HookTime={int(round(KT*60))}/60f'); r=[K1.at(i/60.) for i in range(int(round(KT*60))+1)]; r=[f'new({c(p[0]/100,3)},{c(p[1]/100,3)},{c(y,1)})' for p,y in r]
    for i in range(0,len(r),6): print('    '+','.join(r[i:i+6])+(',' if i+6<len(r) else ''))
if __name__=='__main__':
    a=sys.argv[1]
    if a=='bend': table()
    elif a=='bake': bake()
    elif a=='check': check(sys.argv[2:])
    elif a=='why': why(sys.argv[2])
    elif a=='tune': tune(int(sys.argv[2]))
    elif a=='above': above(*sys.argv[2:4],int(sys.argv[4]))
    elif a=='strip': o,n,t0,t1,k=sys.argv[2:7]; strip(o,n,float(t0),float(t1),int(k),[tuple(map(float,x.split(','))) for x in sys.argv[7:]] or [(90,4)])
