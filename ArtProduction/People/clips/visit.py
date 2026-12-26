"""the collector's errands: he knocks at a door, takes money or a bar of gold, turns round and walks away. Folded hands at the beginning, and at the end too except when he leaves"""
from acts import *
from boss import folded,stand
from rise import rsp
OPEN=np.array([.516,.60,.636,.66])      # the curl of the folded right hand, finger by finger
# ---- knock ----------------------------------------------------------------------------------------------------------------
DOOR,HITS=.60,(.80,34/30,1.50)      # the door stands this far in front of his root
def strokes(t,hits,back,reb=.55,fly=.13):
    """1 = the knuckles touch the wood. Drawn back, thrown forward faster and faster, thrown back by the door"""
    y=np.zeros(len(t)); u=(t-hits[0]+.32)/(.32-fly); m=(u>0)&(u<1); y[m]=back[0]*ss(u[m])
    for i,h in enumerate(hits):
        last=i+1==len(hits); e=h+.45 if last else hits[i+1]-fly; nb=0. if last else back[i+1]
        for u,f in(((t-h+fly)/fly,lambda u:back[i]+(1-back[i])*u**2),((t-h)/.06,lambda u:1-(1-reb)*(1-(1-u)**2)),((t-h-.06)/(e-h-.06),lambda u:reb+(nb-reb)*ss(u))): m=(u>-1e-9)&(u<1+1e-9); y[m]=f(np.clip(u[m],0,1))
    return y
@clip('CollectorKnock',87,knocks=[24,34,45],door=DOOR)
def knock(a):
    """three slow knocks with the knuckles of the right hand, the last one harder, then one ear to the door"""
    stand(a); P=a.P; a.breathe(1,.6); w=a.d((.14,.50,1.),(1.98,.62,0.)); y=strokes(a.t,HITS,(-.25,-.12,-.42)); g=getattr(a,'how',{})
    look(a,[(.08,.5,3,3),(1.62,.45,27,9),(2.28,.55,0,0)],.16,.04); a.add('hr',-6*a.d((1.66,.45,1.),(2.28,.5,0.)))
    a.add('ty',(5+1.5*y)*w); a.add('tp',(2.5+.9*y)*w); a['fwRight']=a.b['fwRight']+(9+4*y)*w; a['upRight']=a.b['upRight']+6*w; a['ahead']=a['ahead']+.014*w; a['bal']=-.45+.20*w; a['curlRight']=[o+(q-o)*w for o,q in zip(OPEN,(.84,.80,.82,.86))]; a['thumbRight']=.45+(g.get('thumb',1.15)-.45)*w
    def h(s,tr):
        folded(s,tr); j=int(round(HITS[1]/s.dt)); o=P.J['HandProp_R']; r=np.array(tr.G['RightHand'][j]).T@(tr.Q['RightMiddleIntermediate'][j]-tr.at('RightHand',o)[j]); B=rot(X,g.get('bend',-10.)+20*y)
        H=grip(P,'Right',mv(B,[1.,.10,.12]),mv(B,[.04,-.72,-.69]),'HandProp_'); aim=np.stack([full(g.get('x',-.085),s.n),-DOOR+.010+.095*(1-y),g.get('z',1.475)+.012*y],-1); s.knuckle=aim
        place(tr,'Right',aim-mv(H,r)-mv(H,o-P.J['RightHand']),np.array([-.55,.30,-1.]),H,w)
    return a.go(h)
# ---- take -----------------------------------------------------------------------------------------------------------------
def front(P,x,z,r=.025):
    """y of the front of the body there, in the rest pose"""
    import check; V=check.man(P.id)['V']; i=(np.abs(V[:,0]-x)<r)&(np.abs(V[:,2]-z)<r); return float(V[i,1].min())
@clip('CollectorTake',102,take=21,weigh=[37,45],pocket=75)
def take(a):
    """holds out the open right hand, closes it round the money, weighs it twice, nods and puts it into the coat"""
    stand(a); P=a.P; a.breathe(1,.7); f=lambda *k:curve(a.t,k,kind='pchip'); T=a.T; w=a.d((.06,.46,1.),(2.72,.58,0.)); u=a.d((1.70,.62,1.)); g=getattr(a,'how',{})
    dz=f((0,0),(.66,0),(.80,-.034),(1.02,-.010),(1.13,-.024),(1.245,.030),(1.37,-.018),(1.50,.020),(1.66,-.003),(1.85,0),(T,0)); near=f((0,0),(2.26,0),(2.47,1),(2.56,1),(2.76,0),(T,0)); c=f((0,0),(.10,0),(.42,-1),(.64,-1),(.80,0),(2.30,0),(2.50,-.45),(2.76,-.45),(3.12,0),(T,0))
    look(a,[(.05,.42,-5,21),(1.46,.36,0,0)],.16,.04); a.add('hp',f((0,0),(1.86,0),(2.05,11),(2.28,1),(2.48,0),(T,0))); a.add('ty',(6-9*u)*w); a.add('tp',2.5*w*(1-u)); a['ahead']=a['ahead']+.012*w; a['bal']=-.45+.22*w; a['fwRight']=a.b['fwRight']+8*w; a['upRight']=a.b['upRight']+(2+4*u+60*dz)*w
    a['curlRight']=[o+c*q for o,q in zip(OPEN,(.42,.50,.51,.50))]; a['thumbRight']=.45+.45*c; y2=front(P,.07,1.40)-g.get('off',.062)
    def h(s,tr):
        folded(s,tr); n=s.n; o=P.J['HandProp_R']; C=s.C; p1=C+np.stack([full(g.get('x',-.145),n),full(g.get('y',-.535),n),g.get('z',-.35)+dz],-1); p2=tr.at('UpperChest',np.array([.07,y2,1.40]))+np.outer(near,[.045,.022,-.02]); q=u[:,None]; p=p1+(p2-p1)*q+np.outer(np.sin(np.pi*u),[-.03,-.05,.0])
        H1=grip(P,'Right',np.array([-1.,-.05,.10]),np.array([.16,.06,.98]),'HandProp_'); H2=tr.G['UpperChest']@grip(P,'Right',np.array([.12,-.12,.98]),np.array([.20,.97,.10]),'HandProp_'); H=mix(np.broadcast_to(H1,(n,3,3)),H2,u); place(tr,'Right',p-mv(H,o-P.J['RightHand']),mix_dir(np.broadcast_to([-.42,.55,-1.],(n,3)),np.broadcast_to([-.95,.12,-.60],(n,3)),u),H,w)
    return a.go(h)
# ---- leave ----------------------------------------------------------------------------------------------------------------
NODDED,TURN,STEP1,STEP2,LIFT,SIDE=.42,1.62,(.46,.94),(1.12,1.62),1.71,.29      # the turn begins and how long it takes; the left foot steps out; the right one comes round; the left one leaves for the first step of the walk; he gets this far to his left while he turns
@clip('CollectorLeave',66,feet=False)
def leave(a):
    """a curt nod, about turn over his left shoulder in two steps, and the first step of CollectorWalk: ends in its first frame and at its speed.
    Planned on the ground that stands still; the way of the root (a half turn with a little step aside, then faster and faster forward) is taken off at the end"""
    import store
    P=a.P; t=a.t; n=a.n; T=a.T; stand(a); w_=dict(lx=.075,ly=.17,y1=108.,y2=158.,short=-.055,lift=.062); w_.update(getattr(a,'how',{})); walk=store.load(P.id,'CollectorWalk',P); walk.finish(); m=walk.meta; N=walk.n; v=m['speed']; assert m['steps'][0]==[0,'L']
    f_=lambda *k:curve(t,k,kind='pchip'); q0=Act(P,2); q0.quiet=0.; stand(q0); q0.feet(); st={k:q0.stand[k][0] for k in SIDES}; fa={k:SG[k]*float(np.asarray(q0['fa'+k])) for k in SIDES}; half=rot(Z,180.); side=np.array([SIDE,0,0])
    # the walk that he ends in, frame by frame before its first contact, on the still ground (he then goes along +Y)
    x=(t-T)*FPS; i0=np.floor(x).astype(int); fr=x-i0; at=lambda u:u[i0%N]*(1-fr)[:,None]+u[(i0+1)%N]*fr[:,None]; rt=lambda G:mix(np.asarray(G)[i0%N],np.asarray(G)[(i0+1)%N],fr)
    mid=N-9; flat=walk.Q['RightFoot'][mid]+[0,v*9/FPS,0]; D=float(flat[1]-st['Right'][1]-w_['short']); go=D+v*(t-T); W={k:mv(half,at(walk.Q[k+'Foot']))+np.outer(go,[0,1,0])+side for k in SIDES}; WG={k:(half@rt(walk.G[k+'Foot']),half@rt(walk.G[k+'Toes'])) for k in SIDES}
    t1=T-2*D/v; s=np.clip((t-t1)/(T-t1),0,1); way=np.outer(D*(2*s**3-s**4),[0,1,0])+np.outer(ss((t-NODDED)/TURN),side); yr=180*ss((t-NODDED)/TURN); R=rot(Z,-yr); spot=half@flat+[0,D,0]+side; spot[2]=st['Right'][2]
    d=half@walk.G['RightFoot'][mid]@P.sole['Right']['fwd']; yawR_=float(np.degrees(np.arctan2(d[0],-d[1])))%360-P.sole['Right']['yaw']
    def pivot(k,p,y0,yaw):
        """the sole turns on its ball"""
        b=P.sole[k]['ball']-P.J[k+'Foot']; return p+rot(Z,y0)@b-mv(rot(Z,yaw),b)
    def swing(p0,p1,u,h,out): x_=mj(u); b=np.sin(np.pi*np.clip(u,0,1)); return p0+(p1-p0)*x_[:,None]+np.outer(b**2,out)+np.outer(h*b**1.4,[0,0,1])
    F={}; (l0,l1),(r0,r1)=STEP1,STEP2
    # left: out and round to the side, turns on its ball, first step
    pL=np.array([w_['lx'],w_['ly'],st['Left'][2]]); y1,y2=w_['y1'],w_['y2']; yaw=f_((0,fa['Left']),(l0,fa['Left']),(l1,y1),(1.18,y1),(LIFT,y2),(T,180.)); p=np.where((t<l1)[:,None],swing(st['Left'],pL,(t-l0)/(l1-l0),.045,[.05,-.01,0]),pivot('Left',pL,y1,yaw)); pit=f_((0,0),(l0-.10,0),(l0+.05,-20),(l0+.22,-8),(l1-.04,4),(l1+.04,0),(1.22,0),(LIFT,-32),(LIFT+.08,-34),(LIFT+.24,-10),(T-.09,14),(T,18))
    A,Gf,Gt=foot(P,'Left',p,yaw,pit); e=(t-LIFT)/(T-LIFT); up=t>=LIFT; j=int(np.argmax(up)); A=np.where(up[:,None],swing(A[j],W['Left'][-1],e,w_['lift'],[0,0,0]),A); z=ss((t-(T-.18))/.16); F['Left']=(A+(W['Left']-A)*z[:,None],mix(Gf,WG['Left'][0],z),mix(Gt,WG['Left'][1],z))
    # right: turns on its ball, comes round, stands as the walk stands
    y1=38.; yaw=f_((0,fa['Right']),(.74,fa['Right']),(r0,y1),(r1,yawR_),(T,yawR_)); pB=pivot('Right',st['Right'],fa['Right'],np.array([y1]))[0]; pit=f_((0,0),(.76,0),(r0,-28),(r0+.26,-12),(r1-.05,5),(r1+.04,0),(T,0)); A,Gf,Gt=foot(P,'Right',np.where((t<r0)[:,None],pivot('Right',st['Right'],fa['Right'],yaw),swing(pB,spot,(t-r0)/(r1-r0),.055,[.0,-.07,0])),yaw,pit); z=ss((t-(T-.44))/.10); F['Right']=(A+(W['Right']-A)*z[:,None],mix(Gf,WG['Right'][0],z),mix(Gt,WG['Right'][1],z))
    F={k:(mv(R,A-way),R@Gf,R@Gt) for k,(A,Gf,Gt) in F.items()}
    def feet():
        a.stand={k:F[k][0]*[1,1,0]+[0,0,st[k][2]] for k in SIDES}; o={}
        for k in SIDES: d=mv(F[k][1],P.sole[k]['fwd']); o[k]=F[k]+(np.degrees(np.unwrap(np.arctan2(d[:,0],-d[:,1]))),)
        return o
    a.feet=feet; yp,yt,yh=[f_((0,0),*q,(T,180)) for q in(((.36,0),(.96,58),(1.60,142),(2.06,180)),((.30,0),(.88,66),(1.46,148),(1.94,180)),((.32,0),(.68,56),(1.22,138),(1.64,178)))]
    a['bal']=f_((0,-.45),(.10,-.45),(.42,-.84),(.68,-.72),(1.18,.66),(1.42,.70),(1.78,-.60),(T,-.60)); a.add('hy',yh-yr); a.add('ty',yt-yr); a.add('py',yp-yr); a.add('hp',f_((0,0),(.10,-2),(.27,14),(.44,2),(.58,0),(T,0))); a.add('tp',f_((0,0),(.27,2),(.5,0),(1.3,3),(T,3)))
    w=1-ss((t-.52)/.62)
    for k in SIDES:
        for q in('elbow','turn','flex','thumb'): a[q+k]=(a.b.get(q+k) if a.b.get(q+k) is not None else .35)*(1-w)+(a[q+k] if a.c.get(q+k) is not None else .35)*w
        a['curl'+k]=a.b['curl'+k]*(1-w)+a['curl'+k]*w
    def h(s,tr):
        folded(s,tr,w); b=np.sin(np.pi*w)[:,None]*np.array([.09,-.07,.0]); S,E,Q=tr.Q['LeftUpperArm'],tr.Q['LeftLowerArm'].copy(),tr.Q['LeftHand'].copy(); place(tr,'Left',Q+b,E-.5*(S+Q)+np.array([.05,0,0]),np.array(tr.G['LeftHand']))      # the left hand goes round the front of the ledger
    tr=a.go(h); z=ss((t-1.62)/(T-.05-1.62)); L=tr.L(); Lw=walk.L(); o=Track(P,n); o.hips(tr.root*(1-z)[:,None]+at(walk.root)*z[:,None],mix(L['Hips'],rt(Lw['Hips']),z)); a.far={}
    for b in NAMES:
        if b!='Hips': o.turn(b,mix(np.broadcast_to(L[b],(n,3,3)),rt(np.broadcast_to(Lw[b],(N,3,3))),z))
    for k in SIDES:
        H,K,A=o.Q[k+'UpperLeg'],o.Q[k+'LowerLeg'],o.Q[k+'Foot']; d=unit(A-H); bow=K-H-d*((K-H)*d).sum(1,keepdims=True); b_,far=o.leg_ik(k,F[k][0],bow); a.far[k]=(float(np.maximum(far,0).max()),int(np.argmax(far))/a.sub); o.put(k+'Foot',F[k][1]); o.put(k+'Toes',F[k][2])
    gait.loose(o,a.dt,False)
    a.meta=dict(contactL=[],contactR=[],turn=180,turnfrom=NODDED,turntime=TURN,side=SIDE,ahead=round(D,3),movefrom=round(t1,3),speed=v,steps=[[int(round(l1*FPS)),'L'],[int(round(r1*FPS)),'R'],[a.frames,'L']]); return o
def ground(tr,m):
    """the track of CollectorLeave with the way of the root put on again, as the game shows it"""
    t=np.arange(tr.n)/FPS; T=t[-1]; s=np.clip((t-m['movefrom'])/(T-m['movefrom']),0,1); q=ss((t-m['turnfrom'])/m['turntime']); d=np.outer(m['ahead']*(2*s**3-s**4),[0,1,0])+np.outer(q*m['side'],[1,0,0]); R=rot(Z,m['turn']*q); o=Track(tr.P,tr.n); o.hips(mv(R,tr.P.J['Hips']+tr.root)-tr.P.J['Hips']+d,R@tr.G['Hips']); L=tr.L()
    for b in NAMES:
        if b!='Hips': o.turn(b,L[b])
    o.meta=m; return o
