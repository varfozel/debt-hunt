"""Clips for the stalking state (added to the game after the first 21): Stare, BackOff. an_acts4.py [Stare ...]"""
import sys,numpy as np
from an_core import *
from an_gait import wave,legs,grf
from an_acts import BASE,P,seq,feet,heels,breath,twitch,tremble,WHIP
def Stare():
    """He stands at the edge of the light and looks at you. Only the ribs move. The head tilts slowly, as if it listened to your heart; the claws open and close; once the lip rises, and he is still again."""
    c=Clip('Stare',240,True,0.,BASE); T=c.T; feet(c); q=lambda *k:c.curve(k,'p')
    A=P(px=-.022,py=.055,pz=-.115,ppi=10,pro=-2,pya=-7,cpi=27,cro=2,cya=-6,hpi=9,hro=-1,hya=0,nk=15,jaw=-27,brow=17,lid=5,lip=4,ear=4,sw_R=22,ab_R=30,ln_R=.875,tw_R=38,hf_R=-6,hp_R=20,c1_R=-6,c2_R=22,c3_R=18,sp_R=9,sw_L=4,ab_L=32,ln_L=.905,tw_L=36,hf_L=-8,hp_L=16,c1_L=-8,c2_L=22,c3_L=18,sp_L=9,th=-24,su=.022,sf=.0,tl1=2,tl2=5,tl3=8)
    G=P(py=.085,pz=-.145,ppi=12,cpi=32,hpi=13,nk=20,jaw=-17,brow=24,lid=3,lip=17,ear=30,ab_R=35,ab_L=37,c1_R=-14,c1_L=-14,c2_R=32,c2_L=32,c3_R=26,c3_L=26,su=.034)
    seq(c,{0.:A,2.10:A,3.15:(A,dict(hro=15,hpi=7,nk=13,cro=3.5,px=.012,pro=1)),4.95:(A,dict(hro=16,hpi=7,nk=13,cro=3.5,px=.016,pro=1.5)),5.28:(A,dict(hro=-2,px=.010)),5.75:(A,dict(px=.006)),6.20:(A,G,dict(hro=-3)),6.85:(A,G,dict(hro=-2,cpi=31)),7.55:A},late=dict(hro=0,px=.10,pro=.10,cro=.12,nk=.02,su=.04,ab=.05,c1=.05,c2=.07,c3=.07,ear=-.05,jaw=.02))
    b=breath(c,T/3.,.015,.10); c.add('cpi',-1.3*b); c.add('su',.010*b); c.add('hpi',.5*b); c.add('ab',1.1*b)                   # three slow breaths, the shoulders ride on them, the head does not
    f=q((3.55,0),(3.80,1),(4.05,.2),(4.30,.9),(4.60,0)); c.add('c1_R',22*f); c.add('c2_R',17*f); c.add('c3_R',12*f); f=q((1.15,0),(1.45,1),(1.85,0)); c.add('c1_L',18*f); c.add('c2_L',15*f); c.add('c3_L',10*f)
    twitch(c,'ear_R',[1.02,4.18],24); twitch(c,'ear_L',[2.62],26); c['eay_R']=q((.2,0),(.95,14),(2.0,2),(4.1,16),(5.2,0)); c['eay_L']=q((.3,2),(2.5,16),(3.9,8),(5.2,0)); twitch(c,'lid',[1.92,5.12],30,.05,.10)      # he blinks twice, slowly for a beast
    w=q((5.80,0),(6.15,1),(6.80,.9),(7.30,0)); tremble(c,.7*w,1.,91); c.add('px',c.noise(.004,.1,.4,92)); c.add('hya',c.noise(1.1,.12,.5,93)); c['ty1']=3+c.noise(9,.12,.5,94); c['ty2']=6+c.noise(13,.12,.6,95); c['lock']=1.
    c.blur(.016); c.phys(up=2.,lo=.4,mu=.5); heels(c,.90,500,30); c.ev['growl']=[6.15]; c.note='Stands and stares. The growl of the clip lasts from 6.1 to 6.9 s.'; c.pose(tz=.9,tf=(3.2,2.7,2.3,2.,1.8,1.6)); return c
VIS=dict(p=(.02,-.215,.085),f=(-.74,-.20,.62),n=(-.10,-.95,-.30))        # the raised right hand: knuckles from the brow (out, ahead, up), fingers, palm
def BackOff():
    """The lamp drives him back and he hates it: step by step backwards, the right forearm up against the light, the eyes on you under it, the other claws open and low."""
    st=30; n=2; c=Clip('BackOff',st*n,True,-2.2); v=c.speed; T=st/30.; L_=.49
    legs(c,st,n,v,.60,-.53,.275,[(.20,.83),(.52,.16),(.84,-.55)],[(.20,.050),(.50,.115),(.82,.085)],[(0,50),(.14,40),(.40,13),(.60,3),(.86,0),(1,-3)],[(.16,4),(.42,36),(.68,60),(.90,57)],[(0,14),(.10,0),(.88,0),(1,-8)],[(.16,-4),(.42,40),(.68,62),(.90,30)],late=(0,L_),var={('f','L',0):-.05,('f','R',1):.05,('o','L',1):.04,('o','R',1):.02,('t','L',1):.025},retract=.5,s0=.5,s1=-.8)
    w=lambda k,o=0.:wave(c,T,[((q+o),x) for q,x in k])
    c['pz']=-.150+w([(.03,-.010),(.13,-.034),(.33,.016),(.47,.002),(.03+L_,-.012),(.13+L_,-.038),(.33+L_,.014),(.47+L_-.01,.0)]); c['px']=w([(.06,.008),(.30,-.060),(.52,-.018),(.06+L_,-.008),(.30+L_,.060),(.98,.018)]); c['py']=.03+w([(.10,.014),(.32,-.004),(.48,-.012),(.10+L_,.014),(.32+L_,-.004),(.97,-.012)])+c.noise(.008,.4,1.2,101)
    c['ppi']=13+w([(.03,-2),(.20,2),(.42,-1),(.03+L_,-2),(.20+L_,2),(.93,-1)]); c['pro']=w([(.02,-1),(.18,5.),(.42,1.),(.02+L_,1),(.18+L_,-5.),(.93,-1.)]); c['pya']=w([(0,-7.5),(.27,-1),(L_,7.5),(.27+L_,1)])
    c['cpi']=c.flt(29+1.1*(c['ppi']-13),2.8,.6)+c.noise(1.2,.4,1.2,102); c['cro']=-3+c.flt(-1.0*c['pro'],2.4,.55)+c['px']*16; c['cya']=12+c.flt(-.7*c['pya'],2.5,.6)
    c['hpi']=8+c.flt(.35*(c['cpi']-29),2.2,.5)+c.noise(1.6,.4,1.4,103); c['hya']=7+c.noise(3.,.4,1.2,104); c['hro']=-9+c.flt(c['cro']*.4,2.2)+c.noise(2.,.4,1.2,105); c['nk']=16+c.flt(2.*(c['pz']-c['pz'].mean())*-50,2.,.5)
    a=c.flt(wave(c,T,[(.0,1),(.5,-1)]),2.1,.55); c['sw_L']=2+7*a+c.noise(2.,.4,1.4,106); c['ab_L']=41+3*a+c.noise(1.5,.4,1.4,107); c['ln_L']=.86; c['tw_L']=40; c['hf_L']=c.flt(-14-9*a,2.4,.45); c['hp_L']=18; c['fr_L']=.3; c['c1_L']=-13+c.flt(-6*a,2.4,.4); c['c2_L']=33; c['c3_L']=27; c['sp_L']=11; c['th']=-28; c['su_L']=.030; c['sf_L']=-.02
    c['tw_R']=44; c['c1_R']=-6+c.noise(6,.5,1.6,108); c['c2_R']=20+c.noise(5,.5,1.6,109); c['c3_R']=16; c['sp_R']=12; c['su_R']=.045; c['sf_R']=.06
    c['jaw']=-15+5*wave(c,c.T,[(0,0),(.20,1),(.42,.2),(.70,.8),(.90,0)])+c.noise(1.5,2,5,110); c['lip']=15+3*wave(c,c.T,[(.1,0),(.5,1)]); c['brow']=24; c['lid']=15+c.noise(4,.5,2.,111); c['ear']=50+c.noise(5,.5,1.8,112); c['ear_L']=c['ear']+c.noise(6,.5,1.8,113); c['br']=.014*wave(c,c.T,[(0,0),(.20,1),(.5,0),(.70,1)]); c['lock']=1.
    k=c.curve([(1.02,0),(1.14,1),(1.30,.75),(1.62,0)],'p')                       # once a loop the light bites: the head ducks away behind the arm, the jaws snap at it
    for a_,v_ in dict(hya=9,hro=-8,hpi=6,nk=6,cya=6,cpi=3,pz=-.018,lid=9,lip=4,ab_L=7,sw_L=-7,c1_L=-6).items(): c.add(a_,v_*k)
    c.add('jaw',c.curve([(1.04,0),(1.16,-8),(1.30,13),(1.44,2),(1.66,0)],'p'))
    c['tl1']=-16-.5*(c['ppi']-13); c['tl2']=-2; c['tl3']=8; c['ty1']=c['pya']*.8+c['px']*50; c['ty2']=c.shift(c['pya'],.14)*1.1; tremble(c,.35+0*c.t,1.,114); c.blur(.012)
    e=np.array((-.125,-.672,2.020))+np.array((-VIS['p'][0],VIS['p'][1],VIS['p'][2])); r=c.noise(.010,.5,1.8,115); c.attach('R','Head',e+np.stack([r,.6*r,c.noise(.010,.5,1.8,116)],1),np.array((-VIS['f'][0],VIS['f'][1],VIS['f'][2])),np.array((-VIS['n'][0],VIS['n'][1],VIS['n'][2])),1.)
    c.note='Walks backwards, eyes on the lamp, right forearm raised against the light. The root moves against its facing at 2.2 m/s.'; c.pose(tz=.6,tf=(4.,3.4,2.9,2.5,2.2,2.)); return c
if __name__=='__main__':
    for n in sys.argv[1:] or['Stare','BackOff']:
        c=globals()[n](); c.save(); print(n,'frames',c.F,'reach',{k:'%.2f..%.2f'%(v.min(),v.max()) for k,v in c.info.items()})
