# Apex werewolf, new design. World metres: x its right, y forward, z up. Rest pose: hunched, arms out, digitigrade legs.
import numpy as np, math
from kit import *
J=dict(pelvis=(0,-.100,1.190),spine1=(0,-.075,1.330),spine2=(0,-.005,1.510),spine3=(0,.105,1.690),neck1=(0,.270,1.850),neck2=(0,.410,1.915),head=(0,.535,1.945),
 clav=(.055,.330,1.820),shoulder=(.365,.200,1.800),elbow=(.600,.115,1.450),wrist=(.715,.350,1.090),
 hip=(.150,-.085,1.165),knee=(.262,.225,.805),hock=(.246,-.175,.430),ball=(.268,.030,.095),toe=(.292,.235,.030),
 tail0=(0,-.235,1.235),tail1=(0,-.405,1.130),tail2=(0,-.560,.965),tail3=(0,-.680,.775),tail4=(0,-.765,.575),tail5=(0,-.830,.385),tail6=(0,-.900,.220))
J={k:np.array(v,float) for k,v in J.items()}
HEADP=vec(0,.625,1.925); HEADR=rot('x',-14); HEADS=1.15
def h2w(p): return (np.asarray(p,float)*HEADS)@HEADR.T+HEADP
def w2h(p): return (np.asarray(p,float)-HEADP)@HEADR/HEADS
class Seg:      # limb coordinates: s along, angle 0 front, 90 outside, 180 back, 270 inside, r from the axis
    def __init__(s,a,b,front): s.a,s.b=np.array(a,float),np.array(b,float); s.L=np.linalg.norm(s.b-s.a); s.t=unit(s.b-s.a); f=np.array(front,float); s.f=unit(f-s.t*(f@s.t)); o=np.cross(s.t,s.f); s.o=o if o[0]>0 else -o
    def d(s,ang): a=math.radians(ang); return s.f*math.cos(a)+s.o*math.sin(a)
    def __call__(s,u,ang,r): return s.a+(s.b-s.a)*u+s.d(ang)*r
UA=Seg(J['shoulder'],J['elbow'],J['wrist']-J['elbow']); FA=Seg(J['elbow'],J['wrist'],J['shoulder']-J['elbow']); TH=Seg(J['hip'],J['knee'],(0,1,.55)); SH=Seg(J['knee'],J['hock'],(0,1,-1)); MT=Seg(J['hock'],J['ball'],(.05,1,.55))
# hand frame: along the fingers, back of the hand, toward the index finger
HT=unit(vec(.10,.47,-.88)); HD=vec(.74,.50,.45); HD=unit(HD-HT*(HD@HT)); HS=np.cross(HT,HD); HS*=np.sign(HS[1]-HS[0])
W0=J['wrist']
def fingers():
    out=[]
    for o,fw,L,sp,c,r in ((.0560,-.002,(.088,.062,.046),15,(14,30,26),.0205),(.0190,.008,(.097,.068,.050),4,(16,33,28),.0213),(-.0190,.004,(.092,.065,.048),-7,(20,36,30),.0205),(-.0545,-.012,(.075,.052,.041),-19,(24,38,32),.0182)):
        p=W0+HT*(.168+fw)+HS*o+HD*.004; a=0; P=[p]
        for l,cc in zip(L,c): a+=cc; d=HT*math.cos(math.radians(a))-HD*math.sin(math.radians(a)); s=math.radians(sp); d=unit(d*math.cos(s)+HS*math.sin(s)); P.append(P[-1]+d*l)
        out.append((np.array(P),r))
    b=W0+HT*.030+HS*.040-HD*.012; d1=unit(HT*.66+HS*.70-HD*.26); d2=unit(HT*.84+HS*.44-HD*.32); d3=unit(HT*.93+HS*.10-HD*.36); P=[b,b+d1*.088]; P.append(P[-1]+d2*.070); P.append(P[-1]+d3*.055); return [(np.array(P),.0232)]+out
FN=fingers()
YAW=math.radians(9)
def toes():
    b=J['ball']; o=[]; f=vec(math.sin(YAW),math.cos(YAW),0); s=vec(math.cos(YAW),-math.sin(YAW),0)
    for bx,back,L,r in ((-.078,-.030,.142,.0275),(-.0270,.004,.180,.0295),(.0290,.002,.178,.0295),(.0800,-.032,.140,.0272)):
        q=lambda u,x,z:vec(b[0],b[1],0)+f*u+s*x+vec(0,0,z); o.append((np.array([q(.004+back*.3,bx*.55,.105),q(.066+back*.6,bx*.98,.104),q(.066+L*.58,bx*1.10,.076),q(.055+L,bx*1.14,.034)]),r))
    return o
TS=toes()
TP=np.array([(-.095,1.055),(-.090,1.180),(-.060,1.310),(-.010,1.430),(.050,1.550),(.120,1.670),(.195,1.772),(.288,1.848),(.388,1.898),(.482,1.926),(.562,1.940)])
TW=np.array([.120,.178,.166,.160,.196,.238,.250,.215,.168,.142,.122]); TD=np.array([.105,.130,.112,.108,.126,.146,.152,.148,.136,.120,.104]); TV=np.array([.080,.112,.114,.122,.160,.194,.200,.180,.156,.140,.128])
def torso(t,ang,out=1.0):       # ang 0 = spine, 90 = side, 180 = belly; returns point and outward normal
    i=np.arange(len(TP)); f=lambda a,t:np.interp(t,i,a); c=vec(0,f(TP[:,0],t),f(TP[:,1],t)); T=unit((0,f(TP[:,0],t+.3)-f(TP[:,0],t-.3),f(TP[:,1],t+.3)-f(TP[:,1],t-.3))); B=vec(0,-T[2],T[1]); a=math.radians(ang); w=f(TW,t); h=f(TD,t) if math.cos(a)>0 else f(TV,t)
    return c+vec(w*math.sin(a)*out,0,0)+B*(h*math.cos(a)*out),unit(vec(math.sin(a)/w,0,0)+B*math.cos(a)/h)
if __name__=='__main__':
    for a,b in (('shoulder','elbow'),('elbow','wrist'),('hip','knee'),('knee','hock'),('hock','ball')): print(a,b,round(float(np.linalg.norm(J[a]-J[b])),3))
    print('finger tips',[F[-1].round(2).tolist() for F,r in FN]); print('HS',HS.round(2),'HD',HD.round(2)); print('frames UA.o',UA.o.round(2),'FA.f',FA.f.round(2),'FA.o',FA.o.round(2),'TH.f',TH.f.round(2),'SH.f',SH.f.round(2))
