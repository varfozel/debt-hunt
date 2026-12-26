"""the collector: a tall calm man in a long coat. Hands folded before him, one thing at a time"""
from acts import *
from work import palm
def folded(s,tr,w=1.):
    """right hand round the left wrist, below the belt"""
    P=s.P; A=P.A; C=.5*(tr.at('LeftShoulder',P.J['LeftUpperArm'])+tr.at('RightShoulder',P.J['RightUpperArm'])); br=s['br']; y=-.455*A; z=-.80*A+.003*br; s.C=C
    palm(tr,'Left',C+np.stack([full(-.012,s.n),full(y,s.n),full(z,s.n)],-1),np.array([-.30,-.15,.94]),np.array([-.10,1.,.12]),np.array([.80,.35,-.5])+np.outer(full(s.c.get('elb',0.),s.n),[.6,-.10,.45]),w)      # elb: lifts the left elbow away from the ledger
    palm(tr,'Right',C+np.stack([full(.040,s.n),full(y-.050,s.n),full(z+.052,s.n)],-1),np.array([.42,-.10,.90]),np.array([.10,1.,.15]),np.array([-.80,.35,-.5]),w)
def stand(a,amp=1.):
    a['bal']=-.45; a['fxLeft']=a['fxLeft']+.02; a['fyLeft']=.05; a['faLeft']=14.; e=-.45; a.add('pr',1.1); a.add('tr',-.7); a['curlLeft']=.42; a['curlRight']=.60; a['thumbRight']=.45; a['flexLeft'],a['flexRight']=12.,14.; a['elbowLeft'],a['elbowRight']=40.,44.; a['turnLeft'],a['turnRight']=36.,36.
def watch(s,tr,w,w2):
    P=s.P; A=P.A; C=s.C; n=s.n
    palm(tr,'Left',C+np.stack([full(-.045,n),full(-.60*A,n),full(-.34*A,n)],-1),np.array([.10,.86,.50]),np.array([-.05,-.50,-.86]),np.array([.85,-.10,-.52]),w)
    lw=tr.Q['LeftHand']; palm(tr,'Right',lw+np.array([.010,-.030,.022]),np.array([.35,.55,.65]),np.array([.30,.45,-.85]),np.array([-.80,-.05,-.6]),w2)
@clip('CollectorIdle',180,True)
def cidle(a):
    stand(a); a.breathe(2); T=a.T; shift(a,[-.45,(3.35,1.3,.25),(5.0,.95,-.45)],2.2); a.add('pr',0)
    look(a,[(1.38,.55,5,29),(2.98,.50,0,2),(4.45,.65,27,1),(5.30,.65,0,0)],.12,.03); w=a.d((1.25,.62,1.),(3.02,.75,0.)); w2=a.d((1.50,.42,1.),(2.32,.45,0.)); a.add('tp',5.*w); a.add('upLeft',5*w); a.add('hr',a.d((1.6,.5,-4.),(3.0,.5,0.)))
    a['curlLeft']=.42+.10*w; return a.go(lambda s,tr:(folded(s,tr),watch(s,tr,w,np.minimum(w,w2))))
@clip('CollectorCount',90)
def ccount(a):
    stand(a); T=a.T; w=a.d((.08,.55,1.),(2.40,.55,0.)); b=a.b; a.add('hp',a.d((.15,.5,25.),(2.30,.45,0.))); a.add('tp',4*w); a['upLeft']=b['upLeft']+4*w; a['upRight']=b['upRight']+4*w
    m=.27; x=(a.t-.68)/m; on=(x>0)&(x<6); f=np.where(on,x%1,0.); peel=np.where(f<.45,mj(f/.45),1-mj((f-.45)/.55))*on; tap=np.exp(-((a.t-2.36)/.035)**2)-0.; a.add('hp',1.6*peel); a['curlLeft']=[.42+.12*w,.44+.14*w,.46+.16*w,.48+.18*w]; a['thumbLeft']=.45+.15*w; a['curlRight']=[.60-.08*w-.10*peel*w,.60,.62,.64]; a['thumbRight']=.45+.25*w-.35*peel*w
    def h(s,tr):
        folded(s,tr); C=s.C; A=s.P.A; n=s.n; palm(tr,'Left',C+np.stack([full(.055,n),full(-.60*A,n),-.46*A+.004*peel],-1),np.array([.30,-.45,.84]),np.array([-.86,.30,.40]),np.array([.75,.15,-.64]),w)
        palm(tr,'Right',C+np.stack([-.020-.055*peel+.018*tap,-.62*A-.018*peel,-.43*A+.026*np.sin(np.pi*np.clip(peel,0,1))-.006*tap],-1),np.array([-.25,-.50,.83]),np.array([.88,.28,.38]),np.array([-.75,.15,-.64]),w)
    return a.go(h)
@clip('CollectorNod',36)
def cnod(a):
    stand(a); f=lambda *k:curve(a.t,k); a.add('hp',f((0,0),(.12,-3),(.38,17),(.62,3),(.80,8),(1.2,0))); a.add('tp',f((0,0),(.14,-1),(.40,3),(.7,1),(1.2,0))); a['ahead']=a.b['ahead']+f((0,0),(.4,.010),(1.2,0)); return a.go(lambda s,tr:folded(s,tr))
POINT=-32.      # the arm points this far to his right, a little down
@clip('CollectorPoint',54,point=POINT)
def cpoint(a):
    stand(a); f=lambda *k:curve(a.t,k,kind='pchip'); w=a.d((.10,.46,1.),(1.16,.52,0.)); jab=f((0,0),(.66,0),(.76,1),(.90,.15),(1.8,0)); a.add('hy',f((0,0),(.08,0),(.40,-27),(.72,-26),(.98,0),(1.8,0))); a.add('hp',f((0,0),(.45,3),(.95,0),(1.10,9),(1.32,1),(1.42,4),(1.8,0))); a.add('ty',-9*w); a.add('py',-3*w); a['fwRight']=a.b['fwRight']+10*w; a['upRight']=a.b['upRight']+7*w; a['bal']=-.45+.30*w; a.add('tr',-1.*w)
    a['curlRight']=[.60-.55*w,.60+.16*w,.62+.18*w,.64+.20*w]; a['thumbRight']=.45+.25*w
    def h(s,tr):
        folded(s,tr); P=s.P; S=tr.at('RightShoulder',P.J['RightUpperArm']); d=mv(rot(Z,POINT),np.array([0,-1,-.13])); r=(.915+.055*jab)*P.A; p=S+unit(d)*r[:,None]; fw=unit(d); H=np.broadcast_to(point_hand(P,fw),(s.n,3,3)); arc=np.sin(np.pi*w)[:,None]*np.array([-.05,-.03,.03]); place(tr,'Right',p+arc,mv(rot(Z,POINT),np.array([-.80,.0,-.6])),H,w)
    return a.go(h)
def point_hand(P,fw):
    """right hand with the fingers along fw, palm down and a little inwards"""
    M=P.M['RightHand']; y=unit(M[:,1]); fz=unit(fw); up=unit(Z-fz*fz[2]); pd=grip(P,'Right',np.cross(fz,up)*-1.,-up,'HandProp_'); fd=pd@y; ax=np.cross(fd,fz); s=np.linalg.norm(ax); return rot(ax/s,np.degrees(np.arctan2(s,fd@fz)))@pd if s>1e-4 else pd
def turn(a,g=1.):
    """a quarter turn on the spot in two steps. The game turns the root by 90*s(t/T), s = 3x^2-2x^3; the clip holds what is left between body and root, so that the boots stand still on the ground"""
    P=a.P; n=a.n; t=a.t; T=a.T; stand(a); near='Left' if g>0 else 'Right'; far=OTHER[near]; q0=Act(P,2); q0.quiet=0.; stand(q0); q0.feet(); st={k:q0.stand[k][0] for k in SIDES}; fa={k:SG[k]*float(np.asarray(q0['fa'+k])) for k in SIDES}
    yr=90*g*ss(t/T); R=rot(Z,-yr); goal=rot(Z,90*g); m=lambda x,u,v:mj((x-u)/(v-u)); sw={near:(.12,.50),far:(.56,.98)}
    foot_={}
    for k in SIDES:
        u,v=sw[k]; x=m(t,u,v); p=st[k]+(goal@st[k]-st[k])*x[:,None]; b=np.sin(np.pi*np.clip((t-u)/(v-u),0,1)); out=unit(st[k]+goal@st[k]*1.); p=p+(out*.05*[1,1,0])*b[:,None]**2; p[:,2]=st[k][2]+.045*b**1.5; yaw=fa[k]+90*g*x; pit=curve(t,[(0,0),(u-.10,0),(u+.04,-20),(u+.5*(v-u),-10),(v-.03,3),(v+.05,0),(T,0)],kind='pchip'); foot_[k]=(p,yaw,pit)
    def feet():
        o={}; a.stand={}
        for k in SIDES: p,yaw,pit=foot_[k]; o[k]=foot(P,k,mv(R,p),yaw-yr,pit)+(yaw-yr+P.sole[k]['yaw'],); a.stand[k]=mv(R,p)
        return o
    a.feet=feet; b1,b2=-.45,0; w1=SG[far]*.80; w2=SG[near]*.80; a['bal']=curve(t,[(0,-.45),(.14,w1),(.44,w1),(.60,w2),(.94,w2),(T,-.45)],kind='pchip')
    a['elb']=np.sin(np.pi*np.clip(t/T,0,1))**2*(1. if g<0 else .4); yh,yt,yp=[90*g*m(t,*x) for x in((.0,.62),(.06,.86),(.10,.98))]; a.add('hy',yh-yr); a.add('ty',yt-yr); a.add('py',yp-yr); a['ahead']=.03; a.add('hp',2*np.sin(np.pi*t/T)); a.meta=dict(turn=90*g,contactL=[],contactR=[],steps=[[int(round(sw['Left'][1]*FPS)),'L'],[int(round(sw['Right'][1]*FPS)),'R']]); return a.go(lambda s,tr:folded(s,tr))
@clip('CollectorTurn',36,feet=False)
def cturn(a): return turn(a,1.)
@clip('CollectorTurnRight',36,feet=False)
def cturnr(a): return turn(a,-1.)
BOOK=np.array([.25,-.015,1.11])      # middle of the outer cover of the ledger on his left hip, in the rest pose (rides on Hips)
@clip('CollectorLedger',78,taps=[29,40])
def cledger(a):
    """a glance down, the left hand goes to the ledger, two slow taps of the fingers on the cover while he looks at the player again"""
    stand(a); a.breathe(1,.8); w=a.d((.10,.56,1.),(1.78,.60,0.)); f=lambda *k:curve(a.t,k,kind='pchip'); look(a,[(.12,.42,26,21),(.70,.45,0,1),(1.75,.5,0,0)],.16,.04); lift=f((0,0),(.60,0),(.80,1),(.965,0),(1.02,0),(1.18,1),(1.335,0),(2.6,0)); hit=np.exp(-((a.t-1.335)/.09)**2); a.add('hp',2.5*hit); a.add('tr',2.*w); a.add('upLeft',3*w); a['bal']=-.45+.12*w
    z_=getattr(a,'how',{}); c1=z_.get('curl',.045); cu=.42+(c1-.42)*w; a['curlLeft']=[cu-.10*lift*w,cu+.04*(1-w)-.12*lift*w,cu+.08*(1-w)-.10*lift*w,cu+.14*(1-w)-.06*lift*w]; a['thumbLeft']=.45+(z_.get('thumb',-.55)-.45)*w
    def h(s,tr):
        """round the front edge of the ledger, not through it: the hand swings out to the side and comes to the cover from there"""
        folded(s,tr); P=s.P; k='Left'; off=P.J['HandProp_L']-P.J['LeftHand']; H0=np.array(tr.G['LeftHand']); W0,E0,S=tr.Q['LeftHand'].copy(),tr.Q['LeftLowerArm'].copy(),tr.Q['LeftUpperArm'].copy(); p0=W0+mv(H0,off); u=np.clip(w,0,1)[:,None]
        p1=tr.at('Hips',BOOK+[z_.get('out',.008),z_.get('back',.03),-.055])+np.outer(lift*w,[.034,-.004,.014]); via=tr.at('Hips',BOOK+[.20,-.27,-.02]); p=(1-u)**2*p0+2*u*(1-u)*via+u*u*p1; Hp=grip(P,k,np.array([.06,-.78,.62]),np.array([-1.,z_.get('tilt',0.),-.10])+np.outer(lift,[0,0,-.10]),'HandProp_'); H=mix(H0,Hp,ss(w)); tr.arm_ik(k,p-mv(H,off),mix_dir(E0-.5*(S+W0),np.broadcast_to([.72,.68,-.10],(s.n,3)),w),H)
    return a.go(h)
@clip('CollectorWait',240,True)
def cwait(a):
    """stands by a door and has time: looks along it to his left, down at his boots, over to the player, and rocks on his feet once"""
    stand(a); a.breathe(3,1.1); shift(a,[-.45,(1.7,1.5,.30),(6.3,1.2,-.45)],2.4); look(a,[(.70,.80,40,4),(2.55,.60,12,24),(3.75,.75,-14,1),(6.40,.80,0,0)],.16,.05)
    r=ss((a.t-4.55)/.55)*ss((5.75-a.t)/.60); [a.add('fp'+k,-6.5*r) for k in SIDES]; a['ahead']=a['ahead']+.022*r; a.add('tp',-1.5*r); return a.go(lambda s,tr:folded(s,tr))
