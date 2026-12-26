"""Vault: over a low rail. Planned in the world round a rail that stands still; at the end the way on which the game moves the root is taken off.
Off the left foot, both hands on the rail, the right hand gives way to the legs that swing over on the right side, the left arm carries, down on the right foot. Begins and ends in poses of Run."""
from acts import *
from rise import rsp,psp
from extra import getarm,setarm
RAIL,AT,OVER=1.0,.45,1.0      # top of the rail, its distance from the root at the start, how far the game carries the root
def rootway(u,h=RAIL,d=OVER,drop=.06):
    """PlayerController.Vault: forward by a smoothstep, up to 6 cm over the rail by a sine"""
    s=ss(u); z=drop*s; return np.stack([0*u,-d*s,z+np.maximum(0,h+.06-np.maximum(0,z))*np.sin(np.pi*u)],-1)
def moved(tr,d):
    o=pick(tr,np.arange(tr.n)); o.root=o.root+d; o.Q={b:q+d for b,q in o.Q.items()}; o.meta=getattr(tr,'meta',{}); return o
# lift: hip joints over the rail at the highest point; roll: how far the body lies on its left side; out: how far the feet swing out; lean: more bend of the trunk
HOWV=dict(d1=dict(lift=.31,roll=58.,out=.50,lean=1.,foot=.02),d2=dict(lift=.28,roll=60.,out=.60,lean=0.),d3=dict(lift=.27,roll=56.,out=.50,lean=2.),d4=dict(lift=.26,roll=62.,out=.55,lean=0.),col=dict(lift=.30,roll=52.,out=.60,lean=2.))
ON=(.010,.072); LAST,LET=dict(Left=.330,Right=.150),dict(Left=.080,Right=.090)      # when a hand reaches the rail (s); when it leaves it at the latest (earlier if the arm runs out), and how long that takes
@clip('Vault',15,feet=False,rail=RAIL)
def vault(a):
    import store
    P=a.P; t=a.t; n=a.n; T=a.T; c=a.b; w={**HOWV[P.id],**getattr(a,'how',{})}; R=rootway(t/T); run=store.load(P.id,'Run',P); run.finish(); m=run.meta; N=run.n; Lr=run.L(); q=P.L/.9
    # landing: the foot under the hips, the other one clear of the rail
    cl=[x for x in m['contactL'] if x[0]>2 and x[1]<N-2][0]; f0=cl[1]-1; wR=[x for x in m['contactR'] if x[0]>f0][0]; f1=min(range(wR[0],wR[1]+1),key=lambda f:abs(run.Q['RightFoot'][f,1]-run.Q['Hips'][f,1]-.03)+4*max(0,run.Q['LeftFoot'][f,1]-OVER+AT+.23))
    one=lambda M:np.broadcast_to(M,(n,3,3)); g0=lambda b:run.G[b][f0]; g1=lambda b:run.G[b][f1]; q0=lambda b:run.Q[b][f0]; q1=lambda b:run.Q[b][f1]+R[-1]
    vel=lambda b,f,v:np.clip((run.Q[b][(f+1)%N]-run.Q[b][f-1])*FPS/2+[0,-v,0],-5.5,5.5)
    J=P.J['Hips']; mid=.5*(P.J['LeftUpperLeg']+P.J['RightUpperLeg']); p0=q0('Hips')+g0('Hips')@(mid-J); p1=q1('Hips')+g1('Hips')@(mid-J); top=RAIL+w['lift']; l=w['lean']; ro=w['roll']
    p=curve(t,[(0,p0),(.10,np.array([-.035,-.195,top-.36*(top-p0[2])])),(.235,np.array([-.085,-.470,top])),(.37,np.array([-.055,-.735,top-.25*(top-p1[2])])),(T,p1)],ends=(np.array([0,-1.9,2.6]),np.array([0,-2.6,-1.6])))
    Gh=rsp(t,[(0,g0('Hips')),(.09,ypr(-3,20+l,.28*ro)),(.19,ypr(4,30+l,.92*ro)),(.27,ypr(6,25+l,ro)),(.39,ypr(3,13+.5*l,.34*ro)),(T,g1('Hips'))])
    Gc=rsp(t,[(0,g0('UpperChest')),(.09,ypr(-4,39+l,8)),(.18,ypr(-5,31+l,.66*ro)),(.28,ypr(-3,25+l,.72*ro)),(.40,ypr(0,20+.5*l,.22*ro)),(T,g1('UpperChest'))])
    Gd=rsp(t,[(0,g0('Head')),(.10,ypr(0,25,3)),(.22,ypr(0,15,.28*ro)),(.33,ypr(0,20,.16*ro)),(T,g1('Head'))])
    tr=Track(P,n); tr.hips(p-J-mv(Gh,mid-J),Gh); tr.torso(Gc,c['share']); tr.head(Gd,c['neck'],c['fore'])
    # arms: from the run on to the rail, off it, back into the run
    a.gap={}; a.off={}
    for k in SIDES:
        g=SG[k]; s_=k+'Shoulder'; up=rot(Z,-g*12.)@rot(Y,-g*13.); tr.turn(s_,rsp(t,[(0,Lr[s_][f0]),(.08,up),(.30 if k=='Left' else .18,up),(T,Lr[s_][f1])])); A0,A1=[[one(Lr[k+b][f]) for b in('UpperArm','LowerArm','Hand')] for f in(f0,f1)]
        f_=lambda *v:curve(t,v,kind='pchip')
        if k=='Left': tr.arm_fk(k,I3,f_((0,30),(.30,-10),(.40,-30),(T,-10)),f_((0,20),(.40,34),(T,22)),12.,f_((0,40),(.38,22),(T,50)),10.,0.)
        else: tr.arm_fk(k,I3,f_((0,20),(.20,34),(.29,-6),(T,-30)),f_((0,24),(.20,72),(.29,70),(T,30)),8.,f_((0,50),(.20,62),(.30,44),(T,60)),10.,0.)      # out to the side for balance, over the legs
        M=getarm(tr,k); w0=ss(t/.10); w1=ss((t-(.36 if k=='Left' else .30))/(T-(.36 if k=='Left' else .30))); setarm(tr,k,[mix(mix(x,y,w0),z,w1) for x,y,z in zip(A0,M,A1)])
        on=ss((t-ON[0])/(ON[1]-ON[0])); at=np.array([g*(.25 if k=='Left' else .20)*max(q,.9),-AT,RAIL-.03]); S=tr.at(s_,P.J[k+'UpperArm']); tau=np.degrees(np.arctan2(S[:,1]-at[1],S[:,2]-at[2])); fi=np.radians(np.clip(smooth(tau-90.+60.,a.dt,.02,False),-78,15))      # thumbs inwards: a straight wrist would turn the palm back, 60 degrees of bend lay it on the rail; it turns with the forearm as the body passes over
        H=grip(P,k,np.broadcast_to([-g,0,0.],(n,3)),np.stack([0*t,-np.sin(fi),-np.cos(fi)],-1),'HandProp_'); far=np.linalg.norm(at-mv(H,P.J['HandProp_'+k[0]]-P.J[k+'Hand'])-S,axis=1)/P.arm[k].len; late=(t>.09)&(far>.985); e0=min(LAST[k],float(t[late.argmax()]) if late.any() else 9.); e1=e0+LET[k]; off=ss((t-e0)/(e1-e0)); h=on*(1-off)
        cu=curve(t,[(0,.40),(.05,.12),(.085,.58),(e0,.55),(e1,.22),(T,.42)],kind='pchip'); W=at-mv(H,P.J['HandProp_'+k[0]]-P.J[k+'Hand'])+np.stack([0*t,0*t,.05*np.sin(np.pi*np.clip(on,0,1))+.05*off],-1)
        place(tr,k,W,np.array([g*.65,.60,-.10]),H,h); tr.fingers(k,[cu*.92,cu,cu*1.04,cu*1.08],.3*(1-cu),cu*.9); hold=(t>=ON[1])&(t<=e0); a.gap[k]=float((np.linalg.norm(tr.at(k+'Hand',P.J['HandProp_'+k[0]])-at,axis=1)*hold).max()); a.off[k]=e0
    # legs: the right one leads out and over, the left one pushes off and follows
    bend=lambda f,k:(lambda S,K,A:unit(K-S-(A-S)*((K-S)@(A-S))/((A-S)@(A-S))))(run.Q[k+'UpperLeg'][f],run.Q[k+'LowerLeg'][f],run.Q[k+'Foot'][f]); o_=w['out']
    way=dict(Right=[(0,q0('RightFoot')),(.075,np.array([-.25,.02,.74*q])),(.145,np.array([-.24-.50*o_,-.18,RAIL+.10])),(.215,np.array([-.10-.84*o_,-.45,RAIL+.215+w.get('foot',0.)])),(.285,np.array([-.10-.52*o_,-.76,RAIL+.07])),(.385,np.array([-.17,-1.05,.52])),(T,q1('RightFoot'))],
             Left=[(0,q0('LeftFoot')),(.045,q0('LeftFoot')+[-.004,-.03,.085]),(.12,np.array([-.05,-.10,.58*q])),(.195,np.array([-.06-.36*o_,-.17,RAIL+.02])),(.262,np.array([-.06-.52*o_,-.44,RAIL+.165+w.get('foot',0.)])),(.33,np.array([-.05-.34*o_,-.72,RAIL+.02])),(.42,np.array([-.02,-.86,.66])),(T,q1('LeftFoot'))])
    knee=dict(Right=[(0,bend(f0,'Right')),(.06,(-.75,-.55,.30)),(.13,(-.70,-.55,.50)),(.23,(-.30,-.85,.45)),(.37,(-.05,-1,.10)),(T,bend(f1,'Right'))],Left=[(0,bend(f0,'Left')),(.075,(-.55,-.60,-.20)),(.145,(-.90,-.15,.20)),(.205,(-.60,-.70,.38)),(.30,(-.12,-.90,.40)),(.41,(0,-1,-.05)),(T,bend(f1,'Left'))])
    a.over={}
    for k in SIDES:
        A=curve(t,way[k],ends=(vel(k+'Foot',f0,3.) if k=='Right' else np.zeros(3),vel(k+'Foot',f1,5.5)*(1. if k=='Right' else .35))); b,far=tr.leg_ik(k,A,unit(psp(t,knee[k],'pchip'))); a.over[k]=float(np.maximum(far,0).max()); lat=P.sole[k]['lat']; pt=rot(lat,20.); Lf=[Lr[k+'Foot'][f] for f in(f0,f1)]; Lt=[Lr[k+'Toes'][f] for f in(f0,f1)]
        tr.turn(k+'Foot',rsp(t,[(0,Lf[0]),(.045,Lf[0]),(.15,pt),(.31,pt),(.43,rot(lat,2.)),(T,Lf[1])])); tr.turn(k+'Toes',rsp(t,[(0,Lt[0]),(.05,Lt[0]),(.16,I3),(.44,I3),(T,Lt[1])]))
    # exactly the run at both ends
    z0,z1=1-ss(t/.05),ss((t-(T-.055))/.055); L=tr.L(); o=Track(P,n); o.hips(tr.root,Gh)
    for b in NAMES:
        if b!='Hips': o.turn(b,mix(mix(L[b],one(Lr[b][f0]),z0),one(Lr[b][f1]),z1))
    gait.loose(o,a.dt,False); a.world=o; a.meta=dict(contactL=[],contactR=[],steps=[[a.frames-1,'R']],hands=[[2,'L'],[2,'R']],ahead=AT,over=OVER,runfrom=round(f0/N,3),runto=round(f1/N,3)); a.raw=True; f=np.arange(0,n,a.sub); o=pick(o,f); a.pushed=apart(o,1/FPS,step=.03,s=.03,its=4); return moved(o,-R[f])
def mirrored(tr):
    """left and right exchanged; the rest poses are the same on both sides"""
    S=np.diag([-1.,1.,1.]); other=lambda b:b.replace('Left','#').replace('Right','Left').replace('#','Right') if ('Left' in b or 'Right' in b) else b[:-1]+dict(L='R',R='L')[b[-1]] if b[-2:] in('_L','_R') else b; L=tr.L(); o=Track(tr.P,tr.n); o.hips(tr.root*[-1.,1.,1.],S@np.broadcast_to(tr.G['Hips'],(tr.n,3,3))@S)
    for b in NAMES:
        if b!='Hips': o.turn(b,S@np.broadcast_to(L[other(b)],(tr.n,3,3))@S)
    return o
@clip('VaultLight',15,feet=False,rail=RAIL)
def vaultlight(a):
    """the same the other way round, for somebody with a lit torch in the left hand: the right hand carries, the legs swing over on the left, down on the left foot"""
    o=mirrored(vault(a)); m=a.meta; gait.loose(o,1/FPS,False); f=lambda x:round((x+.125)%1,3); a.meta={**m,'steps':[[a.frames-1,'L']],'runfrom':f(m['runfrom']),'runto':f(m['runto'])}; a.off={k:a.off[OTHER[k]] for k in SIDES}; a.gap={k:a.gap[OTHER[k]] for k in SIDES}; a.over={k:a.over[OTHER[k]] for k in SIDES}; return o
def clear(who,tr,h=RAIL,at=AT,parts=False):
    """per frame, in cm: how high the lowest part of the body is over the rail where it passes it (hands and forearms aside), and over the ground"""
    import check
    z=check.man(who); u=np.linspace(0,1,tr.n); V=skin(tr,z)+rootway(u)[:,None]; W=z['W']; arm=W[:,[('Hand' in b or 'LowerArm' in b or any(f in b for f in FING)) for b in NAMES]].sum(1)>.4; o=[]
    low=[]
    for v in V: x=np.where((np.abs(v[:,1]+at)<.045)&~arm&(np.abs(v[:,0])<1.2))[0]; i=x[v[x,2].argmin()] if len(x) else None; o.append((float(v[i,2]-h)*100 if len(x) else 99.,float(v[:,2].min())*100)); low.append(NAMES[W[i].argmax()] if len(x) else '')
    return (np.array(o),low) if parts else np.array(o)
