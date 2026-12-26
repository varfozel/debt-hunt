"""Raven wings and tail: every flight feather and covert is a thin curved strip with a face for the upper and one for the lower side."""
from parts import *
# --- outlines: half width in cm along the feather (0 base, 1 tip), o = outer vane (towards the leading edge), i = inner vane ---------
def _o(*p): p=np.array(p,float); return p[:,0],p[:,1]
SHAPE={
 'P9':dict(L=33.4,o=_o((0,.30),(.05,.60),(.2,1.0),(.40,1.05),(.48,.86),(.56,.56),(.8,.47),(.93,.36),(.98,.18),(1,.03)),i=_o((0,.35),(.06,1.0),(.2,2.3),(.42,3.0),(.52,2.95),(.61,2.3),(.70,1.85),(.86,1.55),(.95,1.0),(.985,.5),(1,.03))),
 'P8':dict(L=36.4,o=_o((0,.30),(.05,.62),(.2,1.08),(.44,1.12),(.52,.92),(.60,.60),(.82,.50),(.94,.38),(.98,.2),(1,.03)),i=_o((0,.35),(.06,1.0),(.2,2.4),(.45,3.1),(.56,3.05),(.66,2.35),(.75,1.9),(.88,1.6),(.955,1.05),(.985,.55),(1,.03))),
 'P7':dict(L=36.9,o=_o((0,.30),(.05,.64),(.2,1.15),(.49,1.2),(.57,1.0),(.65,.68),(.84,.55),(.94,.42),(.98,.22),(1,.03)),i=_o((0,.35),(.06,1.0),(.2,2.5),(.48,3.2),(.62,3.1),(.73,2.5),(.82,2.1),(.90,1.75),(.955,1.2),(.985,.65),(1,.03))),
 'P6':dict(L=33.0,o=_o((0,.30),(.05,.68),(.2,1.25),(.54,1.32),(.63,1.12),(.71,.85),(.86,.70),(.94,.55),(.98,.3),(1,.03)),i=_o((0,.35),(.06,1.05),(.2,2.6),(.5,3.3),(.72,3.2),(.84,2.75),(.92,2.05),(.965,1.35),(.99,.6),(1,.03))),
 'P3':dict(L=26.0,o=_o((0,.30),(.05,.70),(.2,1.35),(.6,1.5),(.82,1.42),(.92,1.12),(.97,.7),(.992,.3),(1,.03)),i=_o((0,.35),(.06,1.1),(.2,2.7),(.5,3.4),(.8,3.4),(.91,2.75),(.965,1.8),(.99,.85),(1,.03))),
 'S1':dict(L=22.4,o=_o((0,.30),(.05,.75),(.2,1.5),(.6,1.75),(.85,1.72),(.935,1.35),(.975,.85),(.993,.35),(1,.03)),i=_o((0,.35),(.06,1.2),(.2,2.8),(.5,3.5),(.83,3.5),(.93,2.75),(.973,1.7),(.992,.75),(1,.03))),
 'S7':dict(L=20.0,o=_o((0,.30),(.05,.8),(.2,1.65),(.6,1.95),(.84,1.9),(.93,1.5),(.973,.95),(.992,.4),(1,.03)),i=_o((0,.35),(.06,1.25),(.2,2.8),(.5,3.4),(.82,3.35),(.925,2.6),(.97,1.65),(.992,.75),(1,.03))),
 'S9':dict(L=16.5,o=_o((0,.35),(.06,1.0),(.2,1.95),(.55,2.35),(.8,2.25),(.91,1.7),(.965,1.1),(.99,.5),(1,.03)),i=_o((0,.35),(.06,1.2),(.2,2.5),(.5,3.0),(.78,2.85),(.90,2.15),(.96,1.35),(.99,.6),(1,.03))),
 'T1':dict(L=24.2,o=_o((0,.35),(.06,1.0),(.25,1.95),(.6,2.4),(.80,2.45),(.90,1.85),(.955,1.12),(.987,.48),(1,.03)),i=_o((0,.35),(.06,1.0),(.25,2.05),(.6,2.5),(.80,2.5),(.90,1.85),(.955,1.12),(.987,.48),(1,.03))),
 'T3':dict(L=22.0,o=_o((0,.35),(.06,.95),(.25,1.75),(.6,2.0),(.80,1.95),(.90,1.5),(.955,.95),(.987,.42),(1,.03)),i=_o((0,.35),(.06,1.05),(.25,2.4),(.6,2.95),(.81,2.9),(.905,2.15),(.957,1.3),(.987,.55),(1,.03))),
 'T6':dict(L=18.0,o=_o((0,.35),(.06,.85),(.25,1.45),(.6,1.6),(.84,1.6),(.93,1.25),(.97,.8),(.99,.4),(1,.03)),i=_o((0,.35),(.06,1.05),(.25,2.5),(.6,3.3),(.84,3.3),(.93,2.6),(.97,1.65),(.99,.75),(1,.03)))}
def _sym(L,w,tip=.8): return dict(L=L,o=_o((0,.3*w),(.12,.72*w),(.35,.98*w),(tip-.12,w),(tip,.95*w),(.91,.66*w),(.965,.38*w),(1,.03)),i=_o((0,.3*w),(.12,.72*w),(.35,.98*w),(tip-.12,w),(tip,.95*w),(.91,.66*w),(.965,.38*w),(1,.03)))
SHAPE.update(cov1=_sym(7.5,1.62,.80),cov2=_sym(7.5,1.62,.78),cov3=_sym(4.4,1.30,.76),cov4=_sym(4.4,1.30,.78),cov5=_sym(2.8,1.12,.74),scap1=_sym(10.0,2.05,.78),scap2=_sym(9.0,2.05,.74))
for k,s in SHAPE.items(): s['Wo']=max(s['o'][1])*1.05+.04; s['Wi']=max(s['i'][1])*1.05+.04
def boxuv(b,U,t):
    """far levels: a piece of the mantle on the body map (u0,u1, station0,station1), solid at every mip level"""
    return atlas.uv('body',lerp(b[0],b[1],np.clip(U,0,1)),np.interp(lerp(b[2],b[3],np.clip(t,0,1)),np.arange(len(VS)),VS))
def width(k,t,which): a,b=SHAPE[k][which]; return pc(a,b)(t)
def feather(M,k,base,d,n,L,Wt,nl=8,na=4,two=True,scale=1.0,sweep=.0,arch=.0,lift=.0,roll=0.,camber=.10,lead=None,name='feather',cut=(0,1),blend=None,hull=True,box=None,ts=None,dip=None):
    """dip=(depth, until t): the root dives under what lies in front of it. k outline and island; d direction, n upper side, lead: side of the outer vane. sweep: tip offset back / L, lift: tip offset up / L, arch: bow / L"""
    s=SHAPE[k]; d=unit(np.asarray(d,float)); n=np.asarray(n,float); n=unit(n-d*(n@d)); le=np.cross(n,d) if lead is None else np.asarray(lead,float); le=unit(le-d*(le@d)-n*(le@n))
    if roll: R=rot(d,roll*np.sign(np.cross(d,le)@n)); le,n=R@le,R@n                       # roll>0 raises the outer vane
    t=np.linspace(0,1,nl+1); t=cut[0]+(cut[1]-cut[0])*(1-(1-t)**1.25)
    if ts is not None: t=np.asarray(ts,float); nl=len(t)-1
    r=np.asarray(base,float)+d*(t*L)[:,None]-le*(sweep*L*t**2)[:,None]+n*(lift*L*t**2.2+arch*L*4*t*(1-t)-(dip[0]*(1-smooth(0,dip[1],t)) if dip else 0))[:,None]
    q={2:[-1,1],3:[-1,0,1],4:[-1,-.5,0,1],5:[-1,-.55,0,.5,1],6:[-1,-.66,-.33,0,.5,1]}[na]; m=.05; wo,wi=width(k,t,'o')+m,width(k,t,'i')+m
    if ts is not None: wo[-1],wi[-1]=width(k,.965,'o'),width(k,.965,'i')
    elif hull and nl>1:
        x=np.linspace(0,1,24)[1:]; tt=t[-2]+(t[-1]-t[-2])*x
        for a,c_ in ((wo,'o'),(wi,'i')): a[-1]=max(a[-1],((width(k,tt,c_)+m*.6-a[-2]*(1-x))/x).max())
    e=np.array([wi*-x if x<0 else wo*x for x in q]); sg=np.where(np.array(q)<0,-1,1)[:,None]; X=(e*sg).T; tan=unit(np.gradient(r,axis=0)); nn=unit(n-tan*(tan@n)[:,None]); ll=unit(le-tan*(tan@le)[:,None]); W0=s['Wi']+s['Wo']
    c=camber*(np.abs(X)/2.2)**2*1.0; P=r[:,None]+ll[:,None]*(X*scale)[...,None]-nn[:,None]*(c*scale)[...,None]; sl=np.sign(X)*2*camber*np.abs(X)/2.2**2; N=unit(nn[:,None]+ll[:,None]*sl[...,None]); U=(X+s['Wi'])/W0; tu,tv=atlas.uv(k,U,np.broadcast_to(t[:,None],U.shape)) if box is None else boxuv(box,U,np.broadcast_to(t[:,None],U.shape)); uv=np.stack([tu,tv],-1); F=grid(nl+1,len(q))
    if callable(Wt): Wt=Wt(P.reshape(-1,3),np.repeat(t,len(q)))
    Wt=np.asarray(Wt); Wt=np.repeat(Wt,len(q),0) if Wt.ndim==2 and len(Wt)==nl+1 else Wt
    if blend is not None: N=unit(N*(1-blend[0])+np.asarray(blend[1])*blend[0])
    M.add(P,F,N,uv,Wt,name)
    if two: M.add(P,F,-N,uv,Wt,name+' under')
# --- weights along the hand and the forearm ---------------------------------------------------------------------------
def wP(D,s,extra=None):
    d=[P_D[i] for i in PB]; D=np.clip(D,d[0],d[-1]); w=np.zeros(43)
    for k in range(4): w[IDX[f'Prim{k+1}_{s}']]=np.interp(D,d,np.eye(4)[k])
    return w
def wS(D,s):
    w=np.zeros(43); x=np.clip((D-S_D[0])/(S_D[9]-S_D[0]),0,1); w[IDX['Sec1_'+s]]=x; w[IDX['Sec2_'+s]]=1-x; return w
def mix(a,b,t): return a*(1-t)+b*t
# When the wing shuts, the inner vane of a feather goes with the neighbours that lie over it. So the order of the open wing stays, the innermost
# feather ends on top as on every bird. The outer vane, the one that is seen, stays stiff.
def _aside(P,s,F):
    """distance of points from the shafts of all feathers of a row, > 0 towards the leading edge"""
    q=np.asarray(P,float)*[1 if s=='L' else -1,1,1.]-SHO; a=np.radians([f[1] for f in F]); b=np.array([f[0] for f in F],float); return ((q@LX)[:,None]-b[:,0])*np.sin(a)+((q@AX)[:,None]-b[:,1])*np.cos(a)
def wSec(D0,s,down=None):
    """weights of a secondary or covert that belongs at D0 on the forearm; down(t): share that goes with the forearm"""
    def f(P,t):
        g=np.maximum.accumulate(_aside(P,s,SF),1); D=np.maximum([np.interp(0,x,S_D) for x in g],D0); x=np.clip((D-S_D[0])/(S_D[9]-S_D[0]),0,1); q=np.zeros(len(P)) if down is None else down(t); w=np.zeros((len(P),43)); w[:,IDX['Sec1_'+s]]=x*(1-q); w[:,IDX['Sec2_'+s]]=(1-x)*(1-q); w[:,IDX['Forearm_'+s]]=q; return w
    return f
def wPrim(D0,s):
    def f(P,t):
        gp=_aside(P,s,PF); g=np.maximum.accumulate(-gp,1); D=np.minimum([np.interp(0,x,P_D) for x in g],D0); w=np.array([wP(d,s) for d in D])
        a,b=np.maximum(-gp[:,0],0),np.maximum(_aside(P,s,SF)[:,0],0); u=np.where(a>0,a/np.maximum(a+b,1e-6),0)[:,None]; return w*(1-u)+wSec(S_D[0],s)(P,t)*u      # past the first primary: under the secondaries
    return f
def armw(X,Y,s):
    """weights of the skin and of the small feathers on it: X along the open arm, Y forward"""
    e=smooth(-2.5,1.0,Y); h=1-smooth(0,1,(X-lerp(4.6,1.0,e))/lerp(5.6,7.6,e))      # the skin in front of the elbow belongs to both bones, or its edge stands out when they fold
    hd=smooth(15.6,18.6,X); ch=1-smooth(-1.5,2.2,X); w=np.zeros((len(X),43)); w[:,IDX['Humerus_'+s]]=h*(1-ch); w[:,IDX['Chest']]=h*ch; w[:,IDX['Forearm_'+s]]=(1-h)*(1-hd); w[:,IDX['Hand_'+s]]=hd; return w
def wArm(s): return lambda P,t:(lambda q:armw(q@LX,q@AX,s))(P*[1 if s=='L' else -1,1,1.]-SHO)
P_ISL=['P3','P3','P3','P3','P6','P6','P7','P8','P9','P9']; S_ISL=['S1']*5+['S7','S7','S7','S9','S9']
LODF={0:dict(nl=9,na=4),1:dict(nl=3,na=3)}
TUCKED=True
DIVE=dict(share=[0,0,0,.05,.10,.12,.15,.15,.15,.08,.20],until=(.34,.70))        # S1 .. S10 and the last tertial; worked out with tuck.py
def dive(i): A=DIVE['share'][i]; return (lambda t:A*(1-smooth(*DIVE['until'],t))) if A and TUCKED else None
def flight(M,s,lod=0):
    """primaries and secondaries of one side"""
    sg=1 if s=='L' else -1; m=np.array([sg,1,1.]); o=LODF[lod]; v3=lambda xy,z=0:wp(xy[0],xy[1],z)*m; dv=lambda a:(LX*np.cos(np.radians(a))-AX*np.sin(np.radians(a)))*m; lead=lambda a:(LX*np.sin(np.radians(a))+AX*np.cos(np.radians(a)))*m
    for i,(b,a,L) in enumerate(PF):
        isl=P_ISL[i]; f=i/9; feather(M,isl,v3(b,.02*(9-i)),dv(a)-NX*.02,NX,L,wPrim(P_D[i],s),scale=(.80 if i==9 else 1.0),sweep=np.interp(i,[0,4,8,9],[.035,.05,.06,.04]),arch=.012,lift=np.interp(i,[0,4,8,9],[-.02,0,.02,.0]),roll=5.5,camber=.13,lead=lead(a),name='primary',nl=o['nl'],na=o['na'])
    for i,(b,a,L) in enumerate(SF):
        isl=S_ISL[i]; feather(M,isl,v3(b,.02*(9-i)+.18+.03*i),dv(a)-NX*np.interp(i,[0,6,9],[.045,.06,.045]),NX,L,wSec(S_D[i],s,dive(i)),sweep=.02,arch=.02,lift=np.interp(i,[0,5,7,9],[-.01,-.015,-.035,-.06]),roll=5.0,camber=.16,lead=lead(a),name='secondary',nl=max(2,o['nl']-1),na=o['na'])
def cap(k,o): return dict(nl=min(k['nl'],o.get('nlmax',99)),na=min(k['na'],o.get('namax',99)))
def humeral(M,s,o=dict(nl=5,na=4)):
    sg=1 if s=='L' else -1; m=np.array([sg,1,1.]); dv=lambda a:(LX*np.cos(np.radians(a))-AX*np.sin(np.radians(a)))*m; lead=lambda a:(LX*np.sin(np.radians(a))+AX*np.cos(np.radians(a)))*m; b=SF[9][0]
    feather(M,'S9',wp(b[0]-1.35,b[1]+.25,.62)*m,dv(113)-NX*.06,NX-LX*sg*.22,11.2,wSec(S_D[9],s,dive(10)),scale=.88,sweep=.02,arch=.03,lift=-.045,roll=4,camber=.2,lead=lead(113),name='secondary',**o)
# How far the coverts of a row go down with the forearm, which lies deeper in the shut wing: share of the root, share of each whole feather
# from the wrist to the elbow. Rows then rise out of each other and end under the shoulder feathers (worked out with tuck.py).
TUCK=dict(gsc=(.2,[0,0,0,0,0,0,.10,.12,.15,.15]),msc=(.35,[0,0,0,0,0,0,0,.05,.07,.10]),lsc1=(.55,[0]*10+[.05]),lsc2=(.9,[0]*11))
def coverts(M,s,rows=('gsc','msc','lsc1','lsc2','pat','pc','mpc','alula'),two=False,o=dict(nl=3,na=3)):
    sg=1 if s=='L' else -1; m=np.array([sg,1,1.]); dv=lambda a:(LX*np.cos(np.radians(a))-AX*np.sin(np.radians(a)))*m; lead=lambda a:(LX*np.sin(np.radians(a))+AX*np.cos(np.radians(a)))*m; rng=np.random.default_rng(5)
    F0=W(**{'Forearm_'+s:1})
    def put(k,xy,z,a,L,Wt,pit,sc,roll=5,arch=.03,sink=None,**kw):
        """sink=(root, whole): how far the root and the whole feather go with the forearm, which lies deeper in the shut wing: rows then rise out of each other"""
        c=cap(o|kw,o); j=rng.normal(0,1,3)
        if sink: Wt=wSec(Wt,s,(lambda t:sink[1]+(1-sink[1])*sink[0]*(1-smooth(0,.8,t))) if TUCKED else None)       # Wt: place on the forearm
        feather(M,k,wp(xy[0],xy[1],z)*m,dv(a+j[0]*1.4)-NX*pit,NX,L*(1+.03*j[1]),Wt,two=two,scale=sc*(1+.02*j[2]),roll=roll,arch=arch,camber=.10,lead=lead(a),name='covert',**c)
    if 'gsc' in rows:
        for i in range(10): D=np.interp(i,[0,9],[.4,10.4]); b=along(WRI,ELB,D,.55); a=np.interp(D,S_D,S_A)-5; put(('cov1','cov2')[i%2],b,.92+.02*i,a,np.interp(i,[0,9],[7.6,6.6]),D,.085,1.0,sink=(TUCK['gsc'][0],TUCK['gsc'][1][i]),nl=3,na=3)
    if 'msc' in rows:
        for i in range(10): D=np.interp(i,[0,9],[1.2,10.8]); b=along(WRI,ELB,D,1.55); a=np.interp(D,S_D,S_A)-6; put(('cov3','cov4')[i%2],b,1.08+.02*i,a,4.6,D,.075,1.0,sink=(TUCK['msc'][0],TUCK['msc'][1][i]))
    if 'lsc1' in rows:
        for i in range(11): D=np.interp(i,[0,10],[2.1,10.7]); b=along(WRI,ELB,D,2.35); a=np.interp(D,S_D,S_A)-7; put(('cov4','cov3')[i%2],b,1.12+.02*i,a,3.5,D,.07,.86,sink=(TUCK['lsc1'][0],TUCK['lsc1'][1][i]))
    if 'lsc2' in rows:
        for i in range(11): D=np.interp(i,[0,10],[2.7,10.5]); b=along(WRI,ELB,D,3.05); a=np.interp(D,S_D,S_A)-8; put('cov5',b,1.10+.02*i,a,2.8,D,.06,1.0,sink=(TUCK['lsc2'][0],TUCK['lsc2'][1][i]))
    if 'pat' in rows:                       # marginal coverts: two rows between the lesser coverts and the leading edge
        for r,(x0,x1,n,f,L) in enumerate(((2.4,12.6,9,.50,3.6),(1.8,14.6,11,1.0,3.5))):
            for i in range(n):
                X=np.interp(i,[0,n-1],[x0,x1]); D=(WRI[0]-X)/.891; yb=min(np.interp(X,[ELB[0],WRI[0]],[ELB[1],WRI[1]])+3.42,9) if X>5.4 else np.interp(X,[0,5.4],[-2.4,-1.57]); y=yb+(float(ARM[0](X))-.42-yb)*f; z=armtop(X,y)-.08; zt=(1.35 if r==0 else 1.55)-.35*smooth(9,14.6,X)
                j=rng.normal(0,1,3); a=np.interp(D,S_D,S_A)-6; feather(M,('cov4','cov3')[i%2] if r==0 else 'cov5',wp(X,y,z)*m,dv(a+j[0]*2)+NX*(zt-z)/L,NX,L*(1+.04*j[1]),wArm(s),two=two,scale=.92 if r==0 else 1.05,roll=4,arch=.055,camber=.12,lead=lead(a),name='covert',nl=2,na=3)
    if 'pc' in rows:
        for i in range(9): D=np.interp(i,[0,8],[.6,8.6]); b=along(WRI,TIP,D,-.35); a=np.interp(D,P_D,P_A)-3; put(('cov1','cov2')[i%2],b,.55-.02*i,a,np.interp(i,[0,5,8],[7.4,8.0,6.0]),wP(D,s),.03,.62,nl=3,na=3)
    if 'mpc' in rows:
        for i in range(7): D=np.interp(i,[0,6],[.3,8.4]); b=along(WRI,TIP,D,-1.0); a=np.interp(D,P_D,P_A)-6; put('cov5',b,.62-.03*i,a,3.0,mix(W(**{'Hand_'+s:1}),wP(D,s),.7),.04,.85)
    if 'alula' in rows:
        for i,(D,L,a) in enumerate(((1.3,8.6,13),(1.0,7.0,18),(.8,5.2,24))): b=along(WRI,TIP,D,-1.15+.25*i); put('P9',b,.60+.12*i,a,L,mix(W(**{'Hand_'+s:1}),wP(6,s),.25),.015,.55,nl=4,na=3)
def under(M,s,o=dict(nl=3,na=3)):
    """lining of the lower side: greater under coverts and the axillaries that close the gap to the body"""
    sg=1 if s=='L' else -1; m=np.array([sg,1,1.]); dv=lambda a:(LX*np.cos(np.radians(a))-AX*np.sin(np.radians(a)))*m; lead=lambda a:(LX*np.sin(np.radians(a))+AX*np.cos(np.radians(a)))*m
    for i in range(9): D=np.interp(i,[0,8],[.4,10.4]); b=along(WRI,ELB,D,.1); a=np.interp(D,S_D,S_A)-3; feather(M,('cov2','cov1')[i%2],wp(b[0],b[1],-.42)*m,dv(a)+NX*.02,-NX,7.4,wS(D,s),two=False,roll=-4,arch=.01,camber=.1,lead=lead(a),name='under covert',**o)
    for i in range(7): D=np.interp(i,[0,6],[.6,8.0]); b=along(WRI,TIP,D,.0); a=np.interp(D,P_D,P_A)-2; feather(M,('cov2','cov1')[i%2],wp(b[0],b[1],-.3)*m,dv(a)+NX*.015,-NX,7.0,wP(D,s),two=False,scale=.75,roll=-4,arch=.01,camber=.1,lead=lead(a),name='under covert',**o)
    # long feathers of the armpit: they stay with the flank and close the gap to the tertials
    for i in range(4): x=np.interp(i,[0,3],[1.7,.5]); y=np.interp(i,[0,3],[-2.8,-1.2]); feather(M,('scap2','scap1')[i%2],wp(x,y,-1.1-.05*i)*m,dv(99+2*i)+NX*.02,-NX,np.interp(i,[0,3],[12.0,11.0]),mix(W(**{'Body':1}),W(Chest=1),.6),two=True,scale=.9,roll=-3,arch=.0,camber=.1,lead=lead(99),name='axillary',**(o|dict(nl=min(2,o['nl']))))
def scapulars(M,s,o=dict(nl=5,na=4)):
    sg=1 if s=='L' else -1; m=np.array([sg,1,1.]); dv=lambda a:(LX*np.cos(np.radians(a))-AX*np.sin(np.radians(a)))*m; lead=lambda a:(LX*np.sin(np.radians(a))+AX*np.cos(np.radians(a)))*m; w=W(**{'Scapular_'+s:1})
    #          X    Y    Z    ang  L    out-tilt  rise
    for i,(x,y,z,a,L,tl,k,ri) in enumerate(((3.1,-4.6,1.15,93,9.6,.0,1,-.03),(1.9,-4.2,1.32,95,10.2,.05,2,-.03),(.7,-3.9,1.40,97,10.0,-.08,1,-.03),(-.6,-3.6,1.36,98,9.4,-.22,2,-.03),
                                         (3.4,-1.9,1.25,91,8.0,.10,2,.03),(2.2,-1.6,1.42,93,8.4,.05,1,.03),(.9,-1.3,1.50,95,8.4,-.10,2,.03),(-.4,-1.0,1.45,97,8.0,-.25,1,.03))):
        n=NX+LX*tl*sg; feather(M,('scap1','scap2')[k-1],wp(x,y,z)*m,dv(a)+NX*ri,n,L,w,two=False,scale=.92,roll=3,arch=.025,camber=.11,lead=lead(a),name='scapular',dip=(1.5,.50) if i>3 else (.95,.42),**o)
ARM_X=[-1.5,1.5,4.5,7.6,10.5,13.5,17.0,19.5,23.0,27.2]
ARM=[pc(ARM_X,y) for y in ([2.6,2.9,3.0,3.0,3.0,2.95,2.35,1.55,.85,.10],[-7.6,-8.0,-7.0,-5.4,-4.1,-2.7,-1.3,-1.0,-.85,-.35],[1.75,1.85,1.8,1.7,1.6,1.45,1.12,.82,.5,.12],[1.3,1.35,1.15,.98,.82,.7,.55,.44,.32,.08])]
def prof(c): c=np.clip(c,0,1); return 2.6*(np.sqrt(c)*.62*(1-c)+.16*c*(1-c))
def armtop(X,Y): le,te,tp=(float(g(X)) for g in ARM[:3]); return tp*prof((le-Y)/(le-te))
def arm(M,s,ns=11,nc=4):
    """flesh, patagium and marginal coverts of the arm: a thin closed profile from the body to the finger tip"""
    sg=1 if s=='L' else -1; m=np.array([sg,1,1.]); x=np.r_[np.linspace(-1.5,17,ns-4),[18.6,21,24.2,27.2]]; c=(1-np.cos(np.linspace(0,np.pi,nc+1)))/2; le,te,tp,bt=(g(x) for g in ARM)
    top=np.stack([np.broadcast_to(x[:,None],(len(x),nc+1)),le[:,None]+(te-le)[:,None]*c,tp[:,None]*prof(c)],-1); bot=np.stack([top[...,0],top[...,1],-bt[:,None]*prof(c)+.0],-1); ring=np.concatenate([top[:,::-1],bot[:,1:]],1); P=wp(ring[...,0],ring[...,1],ring[...,2])*m
    N=grid_normals(P); c0=P.mean(1,keepdims=True); N*=np.sign((N*(P-c0)).sum(-1).mean()); w=armw(ring[...,0].ravel(),ring[...,1].ravel(),s)
    d=np.linalg.norm(np.diff(P,axis=1),axis=2); up_=np.concatenate([np.cumsum(d[:,:nc][:,::-1],1)[:,::-1],np.zeros((len(x),1)),np.cumsum(d[:,nc:],1)],1); U=np.repeat(lerp(.22,.78,(x+1.5)/28.7)[:,None],ring.shape[1],1); K=7.5+3.1*np.clip(up_/9.5,0,1); tu,tv=atlas.uv('body',U,np.interp(K,np.arange(len(VS)),VS)); M.add(P,grid(len(x),ring.shape[1]),N,np.stack([tu,tv],-1),w,'arm')
T_A=[1.6,4.4,7.4,10.8,14.4,18.4]; T_L=[24.6,23.9,22.6,20.9,18.9,16.5]; T_ISL=['T1','T1','T3','T3','T3','T6']
def tail(M,o=dict(nl=6,na=4),two=True):
    b0=J[IDX['Tail']]+TD*.9
    for i in range(5,-1,-1):
        for s,sg in (('L',1),('R',-1)):
            a=np.radians(T_A[i]); d=TD*np.cos(a)+LX*np.sin(a)*sg; le=LX*sg*np.cos(a)-TD*np.sin(a); x=i/5; w=np.zeros(43); w[IDX['Tail']]=1-x; w[IDX['TailFan_'+s]]=x; b=b0+LX*sg*(.08+.16*i)+TN*(.42-.10*i+(.05 if sg>0 else 0))
            feather(M,T_ISL[i],b,d,TN+LX*sg*.30*x,T_L[i],w,two=two,roll=-3.0-4*x,arch=.012,lift=-.012-.012*x,camber=.14,lead=le,name='rectrix',**o)
def tailcoverts(M,o=dict(nl=3,na=3)):
    """long feathers that let the body run out into the tail, above and below"""
    rng=np.random.default_rng(3); k=IDX['Tail']
    for up,n,L,at,z,ws,an in ((1,7,10.6,7.2,1.05,1.55,7,),(1,6,9.6,4.2,1.45,1.75,8),(1,5,8.6,1.6,1.85,1.8,9),(-1,7,10.8,6.6,-.95,1.6,7),(-1,6,9.6,3.6,-1.25,1.8,8)):
        for i in range(n):
            x=(i-(n-1)/2)/((n-1)/2); r=np.radians(x*an+rng.normal(0,1.2)); base=J[k]+TD*(at-.8*x*x+rng.normal(0,.25))+TN*(z-.40*x*x*np.sign(z))+LX*x*ws; d=TD*np.cos(r)+LX*np.sin(r)-TN*up*(abs(z)-.55)/L*1.05; nn=TN*up+LX*x*.45
            w=np.zeros((o['nl']+1,43)); f=np.linspace(0,1,o['nl']+1)*abs(x)*.55; w[:,k]=1-f; w[:,IDX['TailFan_L' if x>0 else 'TailFan_R']]=f
            feather(M,('cov1','cov2')[i%2],base,d,nn,L*(1-.10*x*x)*rng.uniform(.95,1.05),w,two=False,scale=.98,roll=0,arch=.012,camber=.12,lead=np.cross(nn,d),name='tail covert',**o)
