"""Second half of the clips on the spot: sniffing, searching, stun, door, death, sleep, bait, turns. an_acts2.py [Sleep ...] ; an_acts2.py poses NAME [cols]"""
import sys,os,numpy as np
import an_acts as A
from an_core import *
from an_gait import wave
from an_acts import BASE,FEET,FT_,P,both,full,seq,feet,heels,breath,twitch,shake,tremble,raw
LIE=TORSO+['Thigh_R','Thigh_L','Thigh_Twist_L','Thigh_Twist_R']; LIE_D=TORSO
# ---------------------------------------------------------------- bodies on the ground: pitch lays the back level, roll puts it on its left side (belly to its right, -X), yaw bends it round the belly
GH=dict(gr=1,ik=1,io=1,hz=.05,hb=4,c1=0,c2=0,c3=0,sp=4,th=-10)          # a hand that lies on the ground
SLEEP=P(px=.14,py=-.20,pz=-.90,ppi=70,pro=74,pya=20,cpi=80,cro=58,cya=-36,hpi=50,hro=62,hya=-68,nk=0,ny=0,jaw=-30,brow=0,lid=38,lol=6,lip=0,ear=20,kp=1,fr=1,cl=.6,
  hx_L=-.30,hy_L=.50,ha_L=-66,tw_L=10,hx_R=.66,hy_R=.02,ha_R=40,tw_R=30,su_L=.04,sf_L=.13,so_L=-.07,su_R=.0,sf_R=.07,so_R=0,
  fx_R=.67,fy_R=-.40,fz_R=.09,fa_R=80,fo_R=-72,fp_R=50,tp_R=50,kn_R=0,fx_L=-.58,fy_L=-.22,fz_L=.0,fa_L=-80,fo_L=80,fp_L=30,tp_L=30,kn_L=-20,tl1=-44,tl2=-38,tl3=-30,ty1=0,ty2=0)
SLEEP.update({k+'_'+s:v for k,v in GH.items() for s in 'RL'}); UPH=dict(hr=126,gr=0,c1=16,c2=26,c3=20,sp=6,th=-6,hz=.045); SLEEP.update({k+'_L':v for k,v in UPH.items()}); SLEEP.update(hx_L=-.16,hy_L=.62,ha_L=-80,tw_L=120,hx_R=.80,hy_R=.28,ha_R=34,tw_R=60)      # the left hand lies on its back in front of the muzzle
DEAD=P(px=.06,py=-.10,pz=-.90,ppi=74,pro=66,pya=-14,cpi=84,cro=52,cya=10,hpi=8,hro=66,hya=26,nk=0,ny=30,jaw=-4,brow=-4,lid=22,lol=2,lip=4,ear=26,tng=-14,kp=1,fr=1,cl=.6,
  hx_L=.42,hy_L=1.02,ha_L=6,tw_L=30,sw_R=52,ab_R=-30,ln_R=.95,tw_R=30,hf_R=10,hp_R=30,c1_R=12,c2_R=22,c3_R=16,su_L=.08,sf_L=.08,so_L=-.03,su_R=-.02,sf_R=.05,so_R=0,
  fx_R=.72,fy_R=-.80,fz_R=.05,fa_R=30,fo_R=-60,fp_R=70,tp_R=70,kn_R=0,fx_L=.10,fy_L=-1.46,fz_L=.0,fa_L=-8,fo_L=76,fp_L=92,tp_L=92,kn_L=0,tl1=-14,tl2=-6,tl3=0,ty1=0,ty2=0)
DEAD.update({k+'_'+s:v for k,v in GH.items() for s in 'RL'}); DEAD.update({k+'_L':v for k,v in UPH.items()}); DEAD.update(hx_L=.62,hy_L=1.02,ha_L=14,tw_L=100,hx_R=.86,hy_R=.42,ha_R=30,tw_R=60,knee=1)
HIP=['Pelvis','Spine_01','Thigh_L','Thigh_Twist_L']; RIB=['Spine_02','Spine_03','Breath','Clavicle_L']; TOEL=['Paw_L','Toe_4_L','Toe_1_L']; TOER=['Paw_R','Toe_4_R','Toe_1_R']
def lay(p):                                         # solved once, kept in an_lay.json
    import hashlib,json; p=dict(p); knee=p.pop('knee',0); p=full(p); f=HERE+'an_lay.json'; k=hashlib.md5((json.dumps(p,sort_keys=True)+str(knee)+'12').encode()).hexdigest(); o=json.load(open(f)) if os.path.exists(f) else {}
    if k not in o: o[k]=_lay(p,knee); json.dump(o,open(f,'w'))
    r=dict(o[k]); r.update({'tw_'+s:(r['tw_'+s]-26+180)%360-180+26 for s in 'RL'}); return r
def _lay(p,knee):
    U=lambda s:['Forearm_'+s,'UpperArm_'+s,'UpperArm_Twist_'+s,'Forearm_Twist_'+s]
    p=settle(p,dict(hip=['Pelvis','Spine_01'] if knee else HIP,ribs=RIB),dict(pz=.4,ppi=34,cpi=24,pro=14,cro=18,sf_L=.08,su_L=.08,so_L=.05,tw_L=60),clear=dict(shoulder=(['UpperArm_L','UpperArm_Twist_L'],-.03)),above=dict(Thigh_L=.10),stay=.02,m=1500); p=settle(p,dict(head=['Head','Jaw']),dict(ny=45,nk=14,hro=16,hpi=16),clear=dict(neck=(['Neck_01','Neck_02'],.0)))
    p=settle(p,dict(shinL=['Calf_L','Hock_L'],pawL=TOEL),dict(kn_L=80,kr_L=50,fz_L=.12,fp_L=80,tp_L=80,fa_L=60,fo_L=50,fx_L=.10,fy_L=.10),paw='L',m=1500,clear=dict(thighL=(['Thigh_L','Thigh_Twist_L'],-.012)))
    p=settle(p,dict(pawR=TOER,**(dict(kneeR=['Calf_R','Thigh_R']) if knee else {})),dict(kn_R=50,kr_R=50,fz_R=.14,fp_R=80,tp_R=80,fa_R=60,fo_R=60,fx_R=.10,fy_R=.10),paw='R',m=1800,legs=True,clear=dict(kneeR_=(['Calf_R','Thigh_R'],.0)))
    for s in 'RL': p=settle(p,{},{'tw_'+s:180,'ha_'+s:50,'hx_'+s:.16,'hy_'+s:.16,'hr_'+s:40},m=1500,hand=s,clear={'arm'+s:(U(s),.0)},sag={'Forearm_'+s:.05 if s=='R' else .14})
    return p
DEAD.update(ppi=68,pro=46,cpi=82,cro=36,hro=64,hpi=6)
def keys(c,s,**ch):                                 # hand-made paths of one limb: channel=[(time, value)]
    for k,v in ch.items(): c.key(k+'_'+s,v,'p')
def plant(c,part,t0,t1): c.ct.append((part,t0,t1))
LIE1=dict(hz_R=.012)                                 # small corrections of the solved sleeping pose, found by an_fix.py Sleep
def asleep(): S=lay(SLEEP); return dict(S,**{k:S.get(k,S.get(base_of(k),DEF[base_of(k)]))+v for k,v in LIE1.items()})
def Sleep():
    """Curled up on its left side, muzzle on the hand, tail round the legs. Two slow breaths, an ear, a dream in the hind paw."""
    c=Clip('Sleep',150,True,0.,asleep()); T=c.T; u=c.t/T; b=0*c.t
    for k,(q,d) in enumerate(((0.,1.),(.5,.82))): p=((u-q)%1.)*2.; b=b+np.where(p<1,d*np.where(p<.42,ss(0,.42,p),1-ss5(.42,.97,p)),0)
    c.add('br',.030*b); c.add('su_R',.016*b); c.add('sf_R',-.008*b); c.add('cpi',-1.3*b); c.add('cro',-.8*b); c.add('hpi',.5*c.shift(b,.12)); c.add('hro',-.5*c.shift(b,.12)); c.add('ny',-.5*b); c.add('jaw',.9*c.shift(b,.9)); c.add('lip',2.*c.shift(b,.9)); c.add('ppi',-.35*c.shift(b,.15))
    twitch(c,'ear_R',[3.30,3.52],16); twitch(c,'eay_R',[1.1],10,.08,.4); w=c.curve([(3.75,0),(3.82,1),(3.92,.2),(3.99,.8),(4.12,0)],'p'); c.add('tp_R',7*w); c.add('fp_R',4*w); c.add('c2_R',9*c.shift(w,.05)); c.add('c1_L',5*c.shift(w,.12)); c.add('ty2',c.curve([(0,0),(2.4,0),(2.7,5),(3.2,0)],'p'))
    [plant(c,p,0,T) for p in('hand_L','hand_R')]; c.note='Curled up asleep. Play at 0.7 so that one breath takes 3.6 s like the breathing sound.'; c.pose(tz=1.,tf=(3.,2.6,2.3,2.,1.8,1.6)); return c
ROAR=P(px=.0,py=.17,pz=-.13,ppi=13,cpi=20,cro=0,cya=0,hpi=-9,hro=0,hya=0,nk=-4,jaw=13,brow=24,lid=3,lip=18,lol=6,ear=60,tng=-12,th=-30,sw_R=12,ab_R=54,ln_R=.92,tw_R=44,hf_R=-32,hp_R=28,c1_R=-22,c2_R=38,c3_R=30,sp_R=13,sw_L=5,ab_L=58,ln_L=.94,tw_L=44,hf_L=-30,hp_L=28,c1_L=-22,c2_L=38,c3_L=30,sp_L=13,su=.03,sf=-.03,fr=.5,tl1=2)
def WakeUp():
    """An eye, an ear, then the head is up before the body knows. Pushes off the ground, gathers the hind legs, rears up with a deep breath and throws the roar forward."""
    S=asleep(); c=Clip('WakeUp',66,False,0.,BASE); T=c.T; UP=dict(S,cpi=47,hpi=-4,hro=16,hya=-18,ny=-16,nk=-6,lid=0,lol=0,jaw=-26,lip=8,brow=12,ear=-14)
    PUSH=dict(S,px=.09,py=-.09,pz=-.53,ppi=42,pro=28,pya=12,cpi=44,cro=14,cya=-14,hpi=-6,hro=6,hya=-6,ny=-4,nk=-10,lid=0,lol=0,jaw=-24,lip=11,brow=18,ear=20,su_L=.02,sf_L=.06,so_L=0,sf_R=.05,tl1=-10,tl2=-6,tl3=0,kp=.6)
    CR=P(px=.01,py=-.02,pz=-.36,ppi=40,pro=4,pya=4,cpi=60,cro=2,cya=-2,hpi=2,hro=0,hya=0,nk=4,jaw=-24,brow=20,lid=2,lip=12,ear=44,su=.04,sf=.05,fr=1,kp=0,cl=1,tl1=-20,tl2=0); IN=P(px=0,py=-.03,pz=-.15,ppi=14,cpi=26,cro=2,cya=-4,hpi=16,hya=0,nk=15,jaw=-28,brow=18,lid=4,lip=8,ear=40,sw_R=6,ab_R=30,ln_R=.82,tw_R=36,sw_L=0,ab_L=32,ln_L=.82,tw_L=36,c1=8,c2=26,c3=20,su=.05,sf=-.02,fr=.5,tl1=-10)
    REAR=P(px=0,py=-.045,pz=-.04,ppi=0,cpi=2,cro=0,cya=0,hpi=-18,hya=0,nk=-4,jaw=-14,brow=22,lid=4,lip=14,ear=56,sw_R=-22,ab_R=46,ln_R=.84,tw_R=40,hf_R=-10,sw_L=-24,ab_L=48,ln_L=.84,tw_L=40,hf_L=-10,c1=-12,c2=34,c3=26,sp=10,th=-26,su=.06,sf=-.06,fr=.6,tl1=2)
    sk=('ik','io','hx','hy','hz','ha','hb','hr','gr'); seq(c,{0.:S,.10:(S,dict(lid=6,ear=-6,eay=8)),.19:(S,dict(cpi=50,hpi=30,hro=44,hya=-46,nk=-7,lid=2,jaw=-29,ear=-10)),.30:UP,.42:(UP,dict(hya=-12,hpi=-6)),.68:PUSH,.92:(CR,dict(pz=-.38)),1.02:(CR,dict(pz=-.34)),1.26:IN,1.44:REAR,1.60:ROAR,1.90:(ROAR,dict(jaw=9,cpi=18,hpi=-7,pz=-.11,py=.14)),2.05:(BASE,dict(py=.09,pz=-.09,jaw=-14,lip=10,cpi=20,ab_R=30,ab_L=32,brow=16,ear=28)),2.2:BASE},late=dict(ppi=.02,pro=.03,pya=.02,hya=-.02,sw=.03,ab=.03,hf=.04,c1=.05,c2=.06,c3=.07,jaw=.0,tl1=.05,ear=-.02),skip=sk)
    for s in 'RL':
        x,y,a=FEET[s]; f=lambda k:S.get(k+'_'+s,S.get(k,DEF[k])); l,d=((.38,.66) if s=='R' else (.54,.98)); D=d-l; pr=lambda k,*v:[(0,f(k)),(l,f(k))]+list(v)       # the upper leg steps under first, outside the body; the lower one is dragged through once the hips are high enough
        W=[(l+.22*D,.70,-.32,.17),(l+.55*D,.60,.05,.16),(d,x,y,0)] if s=='R' else [(l+.13*D,-.52,-.32,.08),(l+.36*D,-.26,-.52,.09),(l+.68*D,.18,-.30,.09),(d,x,y,0)]
        keys(c,s,fx=pr('fx',*[(t,p) for t,p,_,_ in W]),fy=pr('fy',*[(t,p) for t,_,p,_ in W]),fz=pr('fz',*[(t,p) for t,_,_,p in W]),fa=pr('fa',(l+.7*D,a),(d,a)),fo=pr('fo',(l+.6*D,0),(d,0)),fp=pr('fp',(l+.5*D,62),(d,14),(d+.10,24),(1.26,0)),tp=pr('tp',(l+.5*D,60),(d,2),(d+.06,0)),kn=pr('kn',(l+.4*D,f('kn')*.4),(d,4),(1.3,10)),kr=pr('kr',(l+.4*D,0),(T,0)),ff=[(0,0),(l,0),(l+.22*D,1),(l+.66*D,1),(d,0),(T,0)]); c.step(s,d); plant(c,'foot_'+s,d,T)
        u0,u1=((.98,1.26) if s=='R' else (.94,1.24)); g=lambda k:S.get(k+'_'+s,DEF[k]); hx,hy,ha=((.44,.56,14) if s=='R' else (.49,.69,10)); m0,m1=((.36,.52) if s=='R' else (.52,.72))       # hands: lie, step under the shoulders, push, let go
        keys(c,s,ik=[(0,1),(u0,1),(u1,0)],io=[(0,1),(u0,1),(u0+.12,0)],gr=[(0,g('gr')),(m0,g('gr')),(m1-.05,.2),(m1+.01,1),(u0-.03,1),(u0+.05,0)],hx=[(0,g('hx')),(m0,g('hx')),(m1-.025,hx),(u1,hx)],hy=[(0,g('hy')),(m0,g('hy')),(m1-.025,hy),(u0,hy),(u1,hy+.05)],hz=[(0,g('hz')),(m0,g('hz')),((m0+m1)/2,.15),(m1,.05),(u0,.05),(u1,.30)],ha=[(0,g('ha')),(m0,g('ha')),(m1,ha),(u1,ha)],hb=[(0,4),(m0,4),((m0+m1)/2,50),(m1,8),(u0-.12,20),(u0,58),(u1,90)],hr=[(0,g('hr')),(m0,g('hr')),(m1-.03,0),(u1,0)]); plant(c,'hand_'+s,0,m0); plant(c,'hand_'+s,m1,u0-.12)
    w=ss(1.54,1.64,c.t)*(1-ss(1.88,2.0,c.t)); tremble(c,w,1.6,9,(8,12)); c.add('hya',6*w*np.sin(2*np.pi*(c.t-1.56)/.40)); c['br']=c['br']+c.curve([(0,0),(.35,.0),(1.0,.006),(1.44,.040),(1.62,.028),(1.95,-.014),(2.2,0)],'p'); c.blur(.012); c.ground(LIE,1-ss(.34,.54,c.t)); c.phys(up=2.6,lo=.05,only=(.5,2.2)); heels(c,.88,500,44); c.headup(-.012,12.); c.ev['roar']=[1.56]; c.note='From Sleep to Idle, the roar is thrown at 1.56 s and holds to 1.95 s.'; c.pose(tz=.9,tf=(4.6,4.,3.5,3.1,2.7,2.4)); return c
def Death():
    """The blow throws the chest back, one leg catches, then the knees go. A hand tries to hold the weight and slips, the shoulder strikes, the head last. One more breath, and nothing."""
    E=lay(DEAD); c=Clip('Death',90,False,0.,BASE); T=c.T; sk=('ik','io','hx','hy','hz','ha','hb','hr','gr')
    HIT=P(px=.03,py=-.10,pz=-.05,ppi=-4,pro=3,pya=8,cpi=-12,cro=8,cya=22,hpi=-34,hro=10,hya=16,nk=-10,jaw=8,brow=-10,lid=20,lip=14,ear=50,sw_R=60,ab_R=54,ln_R=.80,tw_R=30,sw_L=30,ab_L=62,ln_L=.84,tw_L=30,c1=-20,c2=20,c3=16,sp=10,th=-26,tl1=20)
    REEL=P(px=.07,py=-.03,pz=-.16,ppi=14,pro=6,pya=2,cpi=22,cro=12,cya=10,hpi=16,hro=14,hya=12,nk=10,jaw=-12,brow=0,lid=14,ear=40,sw_R=62,ab_R=4,ln_R=.62,tw_R=30,hf_R=30,sw_L=20,ab_L=40,ln_L=.90,tl1=0)
    KNEE=P(px=.06,py=.06,pz=-.44,ppi=34,pro=8,pya=0,cpi=52,cro=10,cya=4,hpi=36,hro=12,hya=8,nk=16,jaw=-16,lid=22,ear=30,sw_R=70,ab_R=10,ln_R=.86,sw_L=74,ab_L=26,ln_L=.86,kp=.2,fr=.4,su=.02,sf=.04)
    FOLD=dict(E,px=.05,py=-.02,pz=-.62,ppi=52,pro=26,pya=-6,cpi=62,cro=20,cya=6,hpi=18,hro=30,hya=10,ny=0,nk=-6,jaw=-10,lid=18,kp=.7,ab_R=0,sw_R=60,ln_R=.86,sf_L=.03,su_L=.04,so_L=0)
    seq(c,{0.:BASE,.075:HIT,.14:(HIT,dict(cpi=-9,hpi=-24)),.42:REEL,.56:(REEL,dict(pz=-.20,cpi=30,hpi=26,cro=14)),.86:KNEE,1.02:(KNEE,dict(pz=-.50,cpi=58,cro=14,pro=14,hpi=30)),1.20:FOLD,1.36:(E,dict(ny=E['ny']-16,hpi=-4,hro=52)),1.50:(E,dict(jaw=2)),1.58:(E,dict(ny=E['ny']-4,hro=E['hro']-4)),1.70:E,2.9:E,3.:E},late=dict(hpi=.02,hro=.03,ny=0,jaw=.03,sw=.03,ab=.03,c1=.05,c2=.06,c3=.06,tl1=.06),skip=sk)
    # hind legs: the left one catches the reeling body, later both slide out from under it
    f=lambda k,s:E.get(k+'_'+s,E.get(k,DEF[k])); x,y,a=FEET['L']; p=(.44,-.16,24); g=lambda k:f(k,'L')
    keys(c,'L',fx=[(0,x),(.12,x),(.34,p[0]),(.98,p[0]),(1.22,.38),(1.56,g('fx'))],fy=[(0,y),(.12,y),(.34,p[1]),(.96,p[1]),(1.12,-.46),(1.30,-1.02),(1.54,g('fy'))],fz=[(0,0),(.12,0),(.22,.09),(.34,0),(1.0,0),(1.24,.03),(1.50,g('fz')),(3,g('fz'))],fa=[(0,a),(.12,a),(.34,p[2]),(1.0,p[2]),(1.5,g('fa'))],fo=[(0,0),(1.0,0),(1.42,g('fo')),(3,g('fo'))],fp=[(0,0),(.12,20),(.22,40),(.34,24),(.5,20),(.9,46),(1.12,74),(1.5,g('fp'))],tp=[(0,0),(.12,6),(.22,30),(.34,0),(.92,0),(1.12,44),(1.5,g('tp'))],kn=[(0,10),(.9,16),(1.2,g('kn')*.6),(1.45,g('kn'))],kr=[(0,0),(.98,0),(1.42,g('kr'))],ff=[(0,0),(1.0,0),(1.14,1),(1.32,1),(1.54,0),(3,0)]); c.step('L',.34); plant(c,'foot_L',0,.12); plant(c,'foot_L',.34,.95)
    x,y,a=FEET['R']; g=lambda k:f(k,'R'); keys(c,'R',fx=[(0,x),(1.10,x),(1.28,.58),(1.52,g('fx'))],fy=[(0,y),(1.10,y),(1.28,.0),(1.44,-.50),(1.60,g('fy'))],fz=[(0,0),(1.10,0),(1.24,.11),(1.42,.09),(1.58,g('fz')),(3,g('fz'))],fa=[(0,a),(1.10,a),(1.3,30),(1.58,g('fa'))],fo=[(0,0),(1.10,0),(1.48,g('fo')),(3,g('fo'))],fp=[(0,0),(.3,0),(.86,34),(1.10,50),(1.55,g('fp'))],tp=[(0,0),(1.0,0),(1.18,36),(1.55,g('tp'))],kn=[(0,10),(.9,2),(1.1,2),(1.48,g('kn'))],kr=[(0,0),(1.08,0),(1.48,g('kr'))],ff=[(0,0),(1.10,0),(1.24,1),(1.42,1),(1.60,0),(3,0)]); plant(c,'foot_R',0,1.06)
    # right hand: catches the fall, slips away to the side; left hand is thrown ahead and stays
    # the shoulder is low enough for the arm only from 1.04 s on: there the hand lands, takes the weight for a tenth of a second and slides away
    g=lambda k,s='R':E.get(k+'_'+s,DEF[k]); keys(c,'R',ik=[(0,0),(.50,0),(.98,1),(3,1)],io=[(0,0),(.42,0),(.84,1),(3,1)],gr=[(0,0),(.62,0),(.80,1),(1.15,1),(1.25,.2),(1.46,1),(3,1)],hx=[(0,.47),(1.15,.47),(1.33,.84),(1.46,g('hx')),(3,g('hx'))],hy=[(0,.72),(1.15,.72),(1.46,g('hy')),(3,g('hy'))],hz=[(0,.30),(.70,.26),(.88,.15),(1.04,.05),(1.18,.05),(1.33,.10),(1.47,.06),(3,.05)],ha=[(0,24),(1.18,24),(1.46,g('ha')),(3,g('ha'))],hb=[(0,14),(1.02,8),(1.18,34),(1.32,30),(1.46,4),(3,4)],hr=[(0,0),(1.18,0),(1.46,g('hr')),(3,g('hr'))]); plant(c,'hand_R',1.04,1.15); plant(c,'hand_R',1.50,T)
    g=lambda k:E.get(k+'_L',DEF[k]); keys(c,'L',ik=[(0,0),(.90,0),(1.28,1),(3,1)],io=[(0,0),(1.0,0),(1.30,1),(3,1)],gr=[(0,0),(3,0)],hx=[(0,g('hx')),(3,g('hx'))],hy=[(0,g('hy')),(3,g('hy'))],hz=[(0,g('hz')),(3,g('hz'))],ha=[(0,g('ha')),(3,g('ha'))],hb=[(0,40),(1.05,40),(1.30,4),(3,4)],hr=[(0,g('hr')),(3,g('hr'))]); plant(c,'hand_L',1.38,T)
    c['br']=c['br']+c.curve([(0,0),(.08,-.02),(.5,.012),(1.3,.01),(1.38,-.022),(1.7,-.006),(2.15,.020),(2.75,-.016),(3,-.016)],'p')
    b=c.curve([(0,0),(1.75,0),(2.15,1),(2.72,0),(3,0)],'p'); c.add('jaw',-7*b); c.add('su_R',.012*b); c.add('hpi',-1.6*b); c.add('lid',c.curve([(0,0),(2.2,0),(2.9,6),(3,6)],'p')); w=ss(1.5,1.6,c.t)*(1-ss(1.75,2.5,c.t)); c.add('c2_L',9*w*raw(c,(5,8),3)); c.add('c1_L',5*w*raw(c,(5,8),4)); c.add('tp_R',4*w*raw(c,(4,7),5))
    c.blur(.010); c.phys(up=3.4,lo=.0,mu=1.2,only=(0.,1.34)); c.ground(LIE_D,ss(1.20,1.40,c.t),iters=5); c.ground(LIE_D+['Head','Jaw'],1.,up_only=True,iters=3); c.ev['fall']=[1.36]; c.ev['head_down']=[1.50]; c.note='Falls on its left side and stays. Body strikes the ground at 1.36 s, head at 1.50 s.'; c.pose(tz=.95,tf=(4.2,3.6,3.1,2.7,2.4,2.1)); return c
STILLS=dict(lie=[SLEEP,DEAD])
def stills(name):
    L=STILLS[name]; F=[lay(x) if name=='lie' else full(*(x if isinstance(x,tuple) else (x,))) for x in L]; K=sorted(set(k for f in F for k in f)); c=Clip('_poses',len(F),True); c.n=len(F)*SUB; c.t=np.arange(c.n)/HZ
    for k in K: c.c[k]=np.repeat([f.get(k,DEF[base_of(k)]) for f in F],SUB).astype(float)
    D,X,leaf,p=solve(c.c,c.n,i:={}); c.D,c.X,c.leaf,c.p,c.info=D,X,leaf,p,i
    for j in range(len(F)): k=j*SUB; d,x=tail({a:np.repeat(b[k],200) for a,b in c.c.items()},np.repeat(D[k:k+1],200,0),np.repeat(X[k:k+1],200,0),200,False); D[k:k+SUB],X[k:k+SUB]=d[-1],x[-1]
    c.save(); print(name,len(F),'stills'); print({k:v[::SUB].round(2) for k,v in i.items()}); print('lowest: torso',lowest(D,X,TORSO)[::SUB].round(3),'head',lowest(D,X,HEADB)[::SUB].round(3))
if __name__=='__main__':
    if sys.argv[1:2]==['poses']: stills(sys.argv[2])
    else:
        for n in sys.argv[1:] or['Sleep']: c=globals()[n](); c.save(); i=c.info; print(n,'frames',c.F,'reach',{k:'%.2f..%.2f'%(v.min(),v.max()) for k,v in i.items()})
