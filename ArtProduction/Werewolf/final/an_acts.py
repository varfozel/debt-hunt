"""Clips on the spot: Idle, Alert, Howl, the attacks and the rest. an_acts.py [Idle ...] -> clips/*.npz ; an_acts.py poses NAME -> clips/_poses.npz, still key poses to judge
All of them share one stance (BASE), so nothing slides when one fades into another."""
import sys,numpy as np
from an_core import *
from an_gait import wave
# ---------------------------------------------------------------- the stance everything starts from: right paw ahead, left paw back and turned out, hunched, head low
FEET=dict(R=(.300,.350,8.),L=(.345,.110,18.))
BASE=dict(px=-.012,py=.045,pz=-.075,ppi=7.,pro=-1.5,pya=-4.,cpi=17.,cro=1.5,cya=-3.,hpi=4.,hro=-1.,hya=2.,nk=10.,jaw=-24.,brow=9.,lid=8.,lip=3.,ear=6.,th=-14.,tl1=-2.,tl2=4.,tl3=8.,ty1=3.,ty2=6.,
  sw_R=17.,ab_R=19.,ln_R=.905,tw_R=26.,hf_R=8.,hp_R=14.,c1_R=4.,c2_R=11.,c3_R=9.,sp_R=5.,sf_R=.02,sw_L=10.,ab_L=21.,ln_L=.925,tw_L=24.,hf_L=5.,hp_L=10.,c1_L=1.,c2_L=10.,c3_L=8.,sp_L=5.,sf_L=.01,fr=.35)
for _s in 'RL': BASE['fx_'+_s],BASE['fy_'+_s],BASE['fa_'+_s]=FEET[_s]
def feet(c,moves={},press=()):
    """moves {side: [(lift s, land s, out, fwd, yaw, height)]}; everything else stands still. Heel lifts first, claws last, pads land flat"""
    for s in 'RL':
        x,y,a=FEET[s]; mv=sorted(moves.get(s,[])); kx,ky,ka=[(0,x)],[(0,y)],[(0,a)]; kz=[(0,0)]; kp=[(0,0)]; kt=[(0,0)]; t0=0.; T=c.T
        for l,d,o,f,w,h in mv:
            D=d-l; back=f<y; c.ct.append(('foot_'+s,t0,l)) if l>t0+.05 else None
            kx+=[(l,x),(l+.55*D,x+(o-x)*.62),(d,o)]; ky+=[(l,y),(l+.30*D,y+(f-y)*.22),(l+.72*D,y+(f-y)*.90),(d,f)]; ka+=[(l,a),(d,w)]; kz+=[(l,0),(l+.38*D,h),(l+.74*D,h*.62),(d,0)]
            kp+=[(l-.10 if l>.12 else l*.35,0),(l,34 if not back else 16),(l+.32*D,58 if not back else 34),(l+.78*D,2),(d,2),(d+.05,0)]; kt+=[(l-.05 if l>.12 else l*.6,0),(l,18 if not back else 6),(l+.32*D,54 if not back else 30),(l+.78*D,-8),(d,-3),(d+.05,0)]; x,y,a,t0=o,f,w,d; c.step(s,d)
        c.ct.append(('foot_'+s,t0,T)); cl=lambda k:sorted({round(min(t,T),4):v for t,v in k}.items())
        for ch,k in(('fx',kx),('fy',ky),('fa',ka),('fz',kz),('fp',kp),('tp',kt)): c.key(ch+'_'+s,cl(k),'p')
def heels(c,want=.90,gain=520.,mx=52.,iters=3):          # a leg that is stretched lifts its heel instead of dragging the paw
    for _ in range(iters):
        i={}; solve(c.c,c.n,i)
        for s in 'RL': up=np.clip((i['leg_'+s]-want)*gain,0,14); c.add('fp_'+s,np.minimum(up,np.maximum(mx-c['fp_'+s],0)))
def breath(c,per,amp=.016,ph=0.,deep=1.):               # ribs swell, shoulders ride up, the back opens a little; returns 0..1
    n=max(1,int(round(c.T/per))); b=np.zeros(c.n); p=((c.t/c.T*n+ph)%1.) if c.loop else ((c.t/per+ph)%1.); b=np.where(p<.42,ss(0,.42,p),1-ss(.42,.95,p)); c['br']=c['br']+amp*b
    for s in 'RL': c.add('su_'+s,.011*deep*b); c.add('sw_'+s,-1.2*deep*b)
    c.add('cpi',-1.6*deep*b); c.add('hpi',.5*deep*b); return b
def twitch(c,ch,times,amp,up=.035,down=.16):             # quick flick of an ear, a lid, a finger
    for t in times: u=c.t-t; u=(u+c.T/2)%c.T-c.T/2 if c.loop else u; c.add(ch,amp*np.where(u<0,0,ss(0,up,u)*(1-ss(up,up+down,u))))
def shake(c,ch,t0,t1,amp,hz,seed=0):                     # tremble with soft ends
    r=np.random.default_rng(seed); w=ss(t0,t0+.12*(t1-t0),c.t)*ss(t1,t1-.2*(t1-t0),c.t); c.add(ch,amp*w*(np.sin(2*np.pi*hz*c.t+r.uniform(0,6))*.7+.5*np.sin(2*np.pi*hz*1.37*c.t+r.uniform(0,6))))
def P(**k): return k
def both(**k): return {a+'_'+s:v for a,v in k.items() for s in 'RL'}
def Idle():
    """Heavy breathing out of the ribs, the weight wanders from paw to paw, an ear turns, a claw flexes."""
    c=Clip('Idle',120,True,0.,BASE); T=c.T; feet(c); u=c.t/T; w=lambda k:c.curve([(a*T,b) for a,b in k],'c')
    s=w([(0,-.2),(.20,-1),(.45,-.3),(.68,1),(.88,.45)]); c.add('px',.034*s); c.add('pro',-2.4*s); c.add('pya',1.6*s); c.add('pz',-.008*np.abs(s)); c.add('cro',c.flt(2.6*s,1.2,.6)); c.add('cya',c.flt(-2.2*s,1.,.6)); c.add('py',.008*w([(.1,0),(.4,1),(.8,-1)]))
    b=breath(c,2.,.019); h=w([(0,0),(.14,.1),(.24,1),(.44,.9),(.56,-.25),(.80,-.7),(.92,-.1)]); c.add('hya',6.5*h); c.add('hro',-2.*h); c.add('hpi',1.4*w([(.05,0),(.3,-1),(.6,.9),(.85,.2)])); c.add('nk',2.5*w([(.1,0),(.35,-1),(.62,1),(.9,0)]))
    c.add('jaw',2.+3.2*(1-b)+c.noise(.5,1,3,1)); c.add('gzy',4.*w([(0,0),(.19,1.),(.26,-.2),(.52,-.9),(.6,.2),(.9,.0)])); twitch(c,'lid',[.92,2.95],26,.05,.13); twitch(c,'lol',[.92,2.95],9,.05,.13)
    twitch(c,'ear_R',[1.18,1.33],22); twitch(c,'ear_L',[2.62],24); c.add('eay_R',14*w([(.05,0),(.3,1),(.6,-.6),(.9,0)])); c.add('eay_L',12*w([(.1,-.5),(.4,.4),(.7,1),(.95,-.3)]))
    for s_,k in(('R',0.),('L',.09)): v=c.shift(w([(0,0),(.22,.5),(.40,-.6),(.60,.2),(.78,1),(.92,.3)]),k*T); c.add('c1_'+s_,7*v); c.add('c2_'+s_,9*v); c.add('c3_'+s_,5*v); c.add('sw_'+s_,2.2*c.flt(-s,.9,.5)); c.add('hf_'+s_,3.5*c.flt(s,.8,.4)); c.add('ab_'+s_,1.2*SG[s_]*c.flt(-s,.9,.5))
    twitch(c,'c1_R',[3.15],16,.07,.25); twitch(c,'c2_R',[3.17],14,.07,.25); c['ty1']=3+9*w([(0,-.6),(.25,.5),(.5,1),(.75,-.4)]); c['ty2']=6+14*w([(.08,-.8),(.33,.4),(.58,1),(.83,-.5)]); c.add('tl2',5*w([(.1,0),(.5,1),(.8,-.6)])); c.note='Rest.'; c.pose(tz=.85,tf=(3.2,2.7,2.3,2.,1.8,1.7)); return c
def full(*ds):
    o=dict(BASE)
    for d in ds:
        for k,v in d.items():
            if k+'_R' in o and k not in('fr',): o[k+'_R']=v; o[k+'_L']=v
            elif base_of(k) in DEF and k in('su','sf','hp','lip','ear'): o[k+'_R']=v; o[k+'_L']=v
            else: o[k]=v
    return o
FT_=('fx','fy','fz','fa','fp','tp')
def seq(c,P,late={},mode='p',skip=()):               # whole-body key poses {time: pose or (pose, changes)}; the paws are not touched
    F={t:full(*(d if isinstance(d,tuple) else (d,))) for t,d in P.items()}; K=sorted({k for f in F.values() for k in f if base_of(k) not in FT_+tuple(skip)}); c.poses({t:{k:f.get(k,DEF[base_of(k)]) for k in K} for t,f in F.items()},mode,late)
# ---------------------------------------------------------------- key poses of the big clips, changes against BASE
ALERT=P(th=-28,px=-.02,py=-.02,pz=.0,ppi=2,pro=1,pya=-5,cpi=7,cro=1,cya=-5,hpi=-6,hro=2,hya=1,nk=-14,jaw=-27,brow=14,lid=-1,ear=-16,sw_R=4,ab_R=35,ln_R=.87,tw_R=44,hf_R=-12,hp_R=22,c1_R=-12,c2_R=28,c3_R=22,sp_R=11,sw_L=-9,ab_L=33,ln_L=.905,tw_L=40,hf_L=-14,hp_L=18,c1_L=-12,c2_L=28,c3_L=22,sp_L=11,su=.035,sf=-.02,tl1=12,tl2=4,tl3=-4)
HOWL_IN=P(th=-4,px=0,py=.02,pz=-.17,ppi=20,cpi=40,cro=2,cya=0,hpi=34,hya=0,nk=22,jaw=-29,brow=14,lid=26,ear=26,sw_R=24,ab_R=15,ln_R=.78,tw_R=36,hf_R=34,c1_R=30,c2_R=34,c3_R=20,sw_L=20,ab_L=16,ln_L=.80,tw_L=36,hf_L=32,c1_L=30,c2_L=34,c3_L=20,su=.03,sf=.05,tl1=-10,tl2=-6)
HOWL_UP=P(th=-28,px=0,py=.045,pz=.03,ppi=-10,cpi=-24,cro=0,cya=1,hpi=-76,hro=3,hya=2,nk=-14,jaw=-2,brow=-6,lid=24,ear=44,sw_R=-20,ab_R=44,ln_R=.94,tw_R=20,hf_R=-26,hp_R=10,c1_R=-20,c2_R=34,c3_R=26,sp_R=11,sw_L=-16,ab_L=47,ln_L=.95,tw_L=20,hf_L=-24,hp_L=10,c1_L=-20,c2_L=34,c3_L=26,sp_L=11,su=-.03,sf=-.075,fr=.6,tl1=-14,tl2=8,tl3=14,lip=0)
SW_WIND=P(th=-30,px=-.075,py=-.01,pz=-.13,ppi=6,pro=3,pya=-24,cpi=10,cro=9,cya=-52,hpi=2,hro=6,hya=-6,nk=4,jaw=0,brow=20,lid=2,lip=13,ear=48,sw_R=138,ab_R=66,ln_R=.70,tw_R=88,hf_R=-34,hp_R=30,c1_R=-26,c2_R=40,c3_R=30,sp_R=12,su_R=.07,sf_R=-.07,sw_L=52,ab_L=16,ln_L=.80,tw_L=40,hf_L=10,c1_L=-10,c2_L=34,c3_L=24,sp_L=9,sf_L=.05,fr=1.,tl1=-1,ty1=-14,ty2=-20)
SW_HIT=P(th=-24,px=.03,py=.33,pz=-.17,ppi=24,pro=-5,pya=16,cpi=33,cro=-9,cya=12,hpi=4,hro=-5,hya=0,nk=0,jaw=7,brow=24,lid=2,lip=16,ear=56,sw_R=86,ab_R=12,ln_R=.985,tw_R=60,hf_R=6,hp_R=42,c1_R=-18,c2_R=30,c3_R=26,sp_R=12,su_R=.03,sf_R=.11,sw_L=-12,ab_L=34,ln_L=.84,tw_L=34,hf_L=12,c1_L=-8,c2_L=36,c3_L=26,sp_L=9,sf_L=-.04,fr=1.,tl1=-12,ty1=8,ty2=14)
SW_THRU=P(th=-10,px=.045,py=.37,pz=-.235,ppi=30,pro=-7,pya=28,cpi=45,cro=-13,cya=54,hpi=9,hro=-8,hya=9,nk=4,jaw=-25,lip=14,sw_R=44,ab_R=-34,ln_R=.93,tw_R=62,hf_R=40,hp_R=44,c1_R=4,c2_R=38,c3_R=28,sp_R=8,sf_R=.10,sw_L=-34,ab_L=30,ln_L=.86,tw_L=30)
LU_DOWN=P(th=-24,px=0,py=-.09,pz=-.20,ppi=37,pro=0,pya=0,cpi=54,cro=0,cya=0,hpi=0,hro=0,hya=0,nk=6,jaw=-20,brow=22,lid=4,lip=12,ear=58,sw_R=-44,ab_R=30,ln_R=.86,tw_R=40,hf_R=22,c1_R=-8,c2_R=40,c3_R=28,sp_R=8,sw_L=-40,ab_L=32,ln_L=.86,tw_L=40,hf_L=22,c1_L=-8,c2_L=40,c3_L=28,sp_L=8,su=.05,sf=-.03,fr=.2,tl1=-16,tl2=2)
LU_HIT=P(th=-28,px=0,py=.62,pz=.02,ppi=48,pro=0,pya=3,cpi=36,cro=-3,cya=5,hpi=-10,hro=-3,hya=0,nk=-10,jaw=13,brow=24,lid=0,lip=17,ear=62,sw_R=92,ab_R=17,ln_R=.985,tw_R=48,hf_R=-16,hp_R=44,c1_R=-28,c2_R=34,c3_R=30,sp_R=14,sw_L=84,ab_L=20,ln_L=.96,tw_L=50,hf_L=-14,hp_L=44,c1_L=-28,c2_L=34,c3_L=30,sp_L=14,su=.02,sf=.11,fr=.0,tl1=-30,tl2=0,tl3=4)
LU_LAND=P(th=-6,px=0,py=.50,pz=-.33,ppi=36,pro=-2,pya=5,cpi=58,cro=-4,cya=8,hpi=14,hro=-6,hya=4,nk=6,jaw=-26,lip=15,sw_R=42,ab_R=6,ln_R=.80,tw_R=54,hf_R=44,hp_R=36,c1_R=26,c2_R=44,c3_R=30,sp_R=4,sw_L=36,ab_L=10,ln_L=.80,tw_L=54,hf_L=44,hp_L=36,c1_L=26,c2_L=44,c3_L=30,sp_L=4,su=.02,sf=.07,fr=.0,tl1=-16)
# the hips lead, the chest follows, then arm, wrist and claws: seconds behind the key
WHIP=dict(px=-.022,py=-.020,pz=-.015,ppi=-.020,pro=-.02,pya=-.026,cpi=-.004,cro=-.006,cya=-.008,hpi=-.012,hro=.0,hya=-.02,hf=.018,hp=.006,c1=.022,c2=.026,c3=.030,sp=.01,th=.022,ear=-.03,tl1=.03)
def Alert():
    """Something moved: the head shoots up out of the hunch, the whole body stops dead, only the ears still work. A growl straight at what it saw, then short bird-like turns of the head, and it sinks into the crouch again."""
    c=Clip('Alert',75,True,0.,BASE); T=c.T; feet(c); LOW=P(py=.02,pz=-.13,ppi=11,cpi=26,hpi=3,nk=15,jaw=-27,brow=16,lid=4,lip=7,ear=2,sw_R=20,sw_L=12,ab=22,ln_R=.86,ln_L=.89,tw_R=32,tw_L=30,c1=-2,c2=20,c3=16,su=.012,tl1=4)
    A=ALERT; S=P(jaw=-17,lip=15)                 # snarl while it freezes
    seq(c,{0.:LOW,.15:(A,dict(pz=.03,py=-.045,cpi=1,ppi=-1,hpi=-14,nk=-20,su_R=.055,su_L=.055,jaw=-20,lip=10)),.27:(A,S,dict(pz=-.01,cpi=9,hpi=-3,nk=-11,su_R=.032,su_L=.032)),.36:(A,S,dict(cpi=7,hpi=-5)),.48:(A,S,dict(cpi=8,hpi=-4,nk=-11,brow=18)),.66:(A,dict(pz=-.05,py=.015,ppi=5,cpi=16,hpi=1,nk=3,su_R=.03,su_L=.03,jaw=-13,lip=18,brow=23,lid=2,ab_R=38,ab_L=36,c2_R=34,c2_L=34)),.84:(A,dict(pz=-.045,py=.01,ppi=5,cpi=15,hpi=0,nk=1,jaw=-17,lip=15,brow=21,lid=2,ab_R=37,ab_L=35,c2_R=32,c2_L=32)),1.05:(A,dict(cpi=8,hpi=-5,jaw=-28,lip=4)),1.62:(A,dict(cpi=9,hpi=-4,nk=-11,jaw=-28,lip=3,py=-.01)),1.98:(A,dict(cpi=13,hpi=-1,nk=-3,pz=-.03,py=.0,jaw=-27,lip=6,sw_R=9,sw_L=-2)),2.26:(LOW,dict(cpi=23,pz=-.11,nk=12))},
        late=dict(px=-.03,py=-.03,pz=-.02,ppi=-.02,cpi=0,hpi=-.015,nk=-.01,su=.03,sw=.035,ab=.035,ln=.04,tw=.03,hf=.05,c1=.05,c2=.06,c3=.06,sp=.05,jaw=.05,lip=.03,ear=-.05,tl1=.05))
    q=lambda k:c.curve(k,'p'); hy=q([(0,2),(.10,0),(.92,0),(1.02,-19),(1.44,-17),(1.55,15),(1.92,13),(2.03,0),(2.45,2)]); c['hya']=hy; c['hro']=1.+q([(0,-2),(.10,0),(.94,1),(1.06,8),(1.42,7),(1.58,-9),(1.90,-7),(2.06,0)]); c.add('hpi',q([(.9,0),(.98,-2.5),(1.08,0),(1.46,0),(1.51,-3),(1.62,0),(1.95,0)])); c['cya']=c.flt(BASE['cya']-1.+.24*hy,1.8,.7); c.add('cro',c.flt(-.10*hy,1.6,.7)); c['pya']=BASE['pya']+c.flt(.10*hy,1.4,.8); c['gzy']=-c.dv(c.flt(hy,9))*.02+0*hy
    c['ear_R']=c['ear_R']+q([(.45,0),(.52,20),(.70,16),(.78,0),(1.22,0),(1.28,24),(1.36,2),(1.7,0)]); c['ear_L']=c['ear_L']+q([(.60,0),(.67,26),(.88,20),(.96,0),(1.66,0),(1.72,22),(1.80,0)]); c['eay_R']=q([(.40,0),(.52,26),(.72,22),(.82,-6),(1.5,-6),(1.6,20),(1.85,16),(2.0,0)]); c['eay_L']=q([(.55,0),(.67,24),(.90,20),(1.0,-8),(1.16,-6),(1.26,18),(1.48,0)])
    w=c.curve([(.16,0),(.24,1),(.48,.6),(.60,1.25),(.84,1.1),(1.0,.25),(1.9,.2),(2.1,0)],'p'); tremble(c,w,1.,3); b=c.curve([(0,.2),(.13,1),(.70,.92),(1.02,.15),(1.25,.05),(1.75,.75),(2.05,.35),(2.3,.1)],'p'); c['br']=.020*b; c.blur(.010); c.phys(up=2.4); c.note='Freezes, raises the head, listens. The first 0.8 s carry the state.'; c.pose(tz=.9,tf=(5.,4.3,3.7,3.2,2.8,2.5)); return c
def tremble(c,w,a=1.,seed=0,hz=(7,11)):          # muscles under full tension
    for i,(k,x) in enumerate(dict(cpi=.28,cro=.30,hpi=.38,hro=.34,hya=.26,jaw=.9,sw_R=.8,sw_L=.8,ab_R=.6,ab_L=.6,hf_R=1.,hf_L=1.,c2_R=2.2,c2_L=2.2,lip=1.4).items()): c.add(k,a*x*w*c.noise(1.,hz[0],hz[1],seed*31+i) if c.loop else a*x*w*raw(c,hz,seed*31+i))
def raw(c,hz,seed): r=np.random.default_rng(seed); return sum(np.sin(2*np.pi*r.uniform(*hz)*c.t+r.uniform(0,6.28)) for _ in range(4))/2.
def Howl():
    """Curls up around a deep breath, rises out of the legs, throws the head to the sky and pours the breath out for three seconds, shaking with strain."""
    c=Clip('Howl',150,False,0.,BASE); T=c.T; feet(c); U=HOWL_UP; E=P(px=0,py=.06,pz=-.115,ppi=10,cpi=25,cro=1,cya=-2,hpi=15,hro=-2,hya=3,nk=16,jaw=-27,brow=8,lid=14,lip=4,ear=14,sw_R=24,sw_L=18,ab=20,ln=.90,c1=12,c2=14,c3=10,su=-.012,sf=.03,fr=.35)
    seq(c,{0.:BASE,.10:(BASE,dict(pz=-.085,hpi=1,nk=8)),.46:HOWL_IN,.56:(HOWL_IN,dict(pz=-.185,cpi=39,hpi=36)),.86:(U,dict(pz=.045,cpi=-22,hpi=-70,jaw=-8,su_R=.01,su_L=.01)),1.02:(U,dict(pz=.022,cpi=-28,hpi=-81,jaw=2,su_R=-.035,su_L=-.035)),1.30:U,2.0:(U,dict(cpi=-25.5,hpi=-78,pz=.034,jaw=0,ab_R=47,ab_L=50)),3.1:(U,dict(cpi=-22,hpi=-74,pz=.022,jaw=-4,ab_R=42,ab_L=45)),3.9:(U,dict(cpi=-18,hpi=-69,pz=.0,jaw=-9,ab_R=37,ab_L=40,ln_R=.92,ln_L=.93)),4.14:(U,dict(cpi=-14,hpi=-62,pz=-.02,jaw=-15,ab_R=34,ab_L=36)),4.52:E,4.70:(E,dict(pz=-.10,cpi=22,hpi=11)),5.:BASE},
        late=dict(px=-.05,py=-.05,pz=-.05,ppi=-.05,cpi=0,hpi=.035,nk=.02,jaw=.02,sw=.05,ab=.06,ln=.05,tw=.04,su=.03,sf=.03,hf=.10,c1=.10,c2=.12,c3=.12,sp=.10,ear=.02,tl1=.08,lid=.03))
    w=ss(.78,1.0,c.t)*(1-ss(4.0,4.2,c.t)); tremble(c,w*(.55+.45*ss(1.5,3.8,c.t)),1.1,5,(6.5,9.5)); s=np.sin(2*np.pi*(c.t-1.)/2.9)*w; c.add('px',.022*s); c.add('pro',-1.3*s); c.add('cro',c.flt(2.4*s,1.2,.7)); c.add('hya',c.flt(6.*s,.9,.7)); c.add('hro',c.flt(-3.*s,.8,.7)); c.add('jaw',2.2*w*np.sin(2*np.pi*(c.t-.9)/1.45)); [c.add('sw_'+k,2.6*w*np.sin(2*np.pi*(c.t-1.)/2.9+o)) for k,o in(('R',.6),('L',2.4))]
    c['br']=c.curve([(0,0),(.12,.0),(.62,.040),(.86,.034),(1.6,.016),(4.1,-.018),(4.22,-.018),(4.55,.022),(5.,.0)],'p'); c['tng']=c.curve([(.7,0),(1.,-10),(4.,-8),(4.2,0)],'p'); c.key('lol',[(0,0),(.5,6),(.9,9),(4.1,9),(4.5,0)]); c.blur(.012); c.phys(up=2.2,mu=.5); heels(c,.86,500,40); c.ev['howl_start']=[.8]; c.ev['howl_end']=[4.2]; c.note='Sound starts at 0.8 s and holds to 4.2 s. From 2.8 s on it may be left with a fade of 0.25 s (paws never move).'; c.pose(tz=.95,tf=(4.6,4.,3.4,3.,2.6,2.3)); return c
def AttackSwipe():
    """Weight back on the right leg, the arm cocked behind the ear, then hips, chest, arm and claws go through one after the other; the left paw stamps down as the claws arrive."""
    c=Clip('AttackSwipe',27,False,0.,BASE); H=SW_HIT; TH=SW_THRU
    feet(c,{'L':[(.09,.255,.300,.640,4,.10),(.52,.74,.345,.110,18,.09)]})
    seq(c,{0.:BASE,.07:(BASE,dict(px=-.045,pz=-.10,cya=-20,cpi=14,sw_R=48,ab_R=46,ln_R=.80,hf_R=-6,hya=0,jaw=-16)),.17:SW_WIND,.215:(SW_WIND,dict(px=-.055,py=.08,pz=-.15,pya=-14,cya=-46,cpi=14,sw_R=140,ab_R=58)),.30:(H,dict(sw_R=100,ab_R=20)),.335:(H,dict(sw_R=86,ab_R=-6,cya=30,pya=21,cpi=37,hf_R=20)),.42:TH,.50:(TH,dict(pz=-.225,cya=50,sw_R=40,ab_R=-30,hf_R=34,cpi=43)),.70:(BASE,dict(py=.15,pz=-.14,cpi=26,cya=12,pya=4,ppi=12,sw_R=24,ab_R=6,ln_R=.88,hpi=6,nk=8,brow=14,lip=8,ear=26,ab_L=26,sw_L=-8)),.9:BASE},late=WHIP)
    c['lock']=c.curve([(0,.3),(.1,1),(.6,1),(.9,.3)],'p'); c['br']=c.curve([(0,0),(.18,.03),(.31,-.012),(.5,-.008),(.7,.014),(.9,0)],'p'); c.blur(.008); c.phys(up=3.4,lo=.02,mu=1.5); heels(c,.86,600,58); c.ev['hit']=[.30]; c.ev['windup']=[.17]; c.note='Contact 0.30 s, right hand.'; c.pose(tz=.85,tf=(6.5,5.6,4.8,4.2,3.7,3.3)); return c
def AttackLunge():
    """Drops into the hind legs, arms back, then the whole beast flies at the throat: claws and jaws arrive together."""
    c=Clip('AttackLunge',33,False,0.,BASE); t0,t1=.265,.475
    feet(c,{'R':[(t0,t1,.31,.86,6,.17),(.74,.88,.300,.350,8,.10)],'L':[(t0-.015,t1+.065,.31,.46,12,.15),(.88,1.04,.345,.110,18,.09)]})
    for s,l,d,y0,o0,y1,o1,back,hi in(('R',t0,t1,.35,.300,.86,.31,-.10,.31),('L',t0-.015,t1+.065,.11,.345,.46,.31,-.46,.42)):       # in the air: kicked out behind, then thrown ahead to catch the fall
        u=(c.t>=l-.16)&(c.t<=d+.06); D=d-l; f=lambda k:c.curve(k,'p')
        for ch,k in(('fy',[(l,y0),(l+.24*D,y0-.10),(l+.50*D,back),(l+.74*D,back+.52*(y1-back)),(d,y1)]),('fz',[(l,0),(l+.28*D,.13),(l+.52*D,hi),(l+.80*D,.55*hi),(d,0)]),('fp',[(l-.13,0),(l,50),(l+.3*D,74),(l+.55*D,72),(l+.85*D,14),(d,3),(d+.05,0)]),('tp',[(l-.07,0),(l,30),(l+.3*D,88),(l+.55*D,84),(l+.86*D,-10),(d,-5),(d+.05,0)])): c[ch+'_'+s]=np.where(u,f(k),c[ch+'_'+s])
    seq(c,{0.:BASE,.06:(BASE,dict(pz=-.14,cpi=26,ppi=13,sw_R=2,sw_L=-4,jaw=-20)),.165:LU_DOWN,.20:(LU_DOWN,dict(py=-.02,pz=-.33,cpi=50)),t0:(LU_HIT,dict(py=.24,pz=-.05,ppi=40,cpi=40,hpi=-4,sw_R=36,sw_L=22,ab_R=38,ab_L=40,ln_R=.84,ln_L=.84,jaw=-4,hf_R=-26,hf_L=-24)),.42:LU_HIT,.48:(LU_LAND,dict(py=.66,pz=-.10,cpi=44,ppi=40,sw_R=78,sw_L=70,ab_R=8,ab_L=10,ln_R=.90,ln_L=.88,hpi=2,jaw=-26)),.60:LU_LAND,.70:(LU_LAND,dict(py=.44,pz=-.30,cpi=54,sw_R=36,sw_L=30)),.90:(BASE,dict(py=.17,pz=-.15,cpi=28,ppi=14,sw_R=22,sw_L=6,hpi=7,nk=9,brow=14,lip=8,ear=24)),1.1:BASE},late=dict(px=-.01,py=0,pz=0,cpi=.006,hf=.018,c1=.02,c2=.024,c3=.026,ear=-.03,tl1=.03,jaw=-.012))
    c['lock']=c.curve([(0,.3),(.1,1),(.7,1),(1.1,.3)],'p'); c['br']=c.curve([(0,0),(.18,.032),(.43,-.01),(.6,-.008),(.82,.015),(1.1,0)],'p'); u=ss(.45,.50,c.t)*(1-ss(.62,.76,c.t)); c.add('hya',11*u*np.sin(2*np.pi*(c.t-.45)/.145)); c.add('hro',8*u*np.sin(2*np.pi*(c.t-.47)/.145)); c.add('cya',3*u*np.sin(2*np.pi*(c.t-.49)/.145)); c.blur(.008); c.phys([(t0,t1-.005)],up=3.8,lo=.02,mu=1.7); heels(c,.88,600,58); c.ev['hit']=[.42]; c.ev['launch']=[t0]; c.note='Contact 0.42 s with both hands and jaws; in the air 0.27-0.47 s.'; c.pose(tz=.85,tf=(6.5,5.6,4.8,4.2,3.7,3.3)); return c
STILLS=dict(first=[BASE,ALERT,HOWL_IN,HOWL_UP,SW_WIND,(SW_HIT,dict(fy_L=.62,fx_L=.30,fa_L=4,fp_R=20)),(SW_THRU,dict(fy_L=.62,fx_L=.30,fa_L=4,fp_R=34,tp_R=8)),LU_DOWN,(LU_HIT,dict(fy_R=-.30,fz_R=.16,fp_R=84,tp_R=96,fy_L=-.42,fz_L=.14,fp_L=88,tp_L=100)),(LU_LAND,dict(fy_R=.80,fy_L=.52))])
H_=lambda **k:(BASE,{x+'_'+s:v for x,v in k.items() for s in 'RL'})
STILLS['hand']=[H_(),H_(th=-16,c1=10,c2=16,c3=14,sp=6),H_(th=-30,c1=4,c2=22,c3=18,sp=8),H_(th=-30,c1=-6,c2=26,c3=22,sp=10,hp=30),H_(th=-24,c1=14,c2=6,c3=6,sp=4,hp=30,hf=14),H_(th=-36,c1=-14,c2=34,c3=28,sp=12,hp=24,hf=-8)]
def stills(name):
    L=STILLS[name]; F=[full(*(x if isinstance(x,tuple) else (x,))) for x in L]; K=sorted(set(k for f in F for k in f)); c=Clip('_poses',len(F),True); c.loop=False
    c.n=len(F)*SUB; c.t=np.arange(c.n)/HZ
    for k in K: c.c[k]=np.repeat([f.get(k,DEF[base_of(k)]) for f in F],SUB).astype(float)
    c.loop=True; D,X,leaf,p=solve(c.c,c.n,i:={}); c.D,c.X,c.leaf,c.p,c.info=D,X,leaf,p,i
    for j in range(len(F)):                      # still tails
        k=j*SUB; d,x=tail({a:np.repeat(b[k],2) for a,b in c.c.items()},np.repeat(D[k:k+1],2,0),np.repeat(X[k:k+1],2,0),2,False); D[k:k+SUB],X[k:k+SUB]=d[0],x[0]
    c.save(); m=com(D,X)[::SUB]; print(name,len(F),'stills; centre fwd',(-m[:,1]).round(2),'height',m[:,2].round(2)); print({k:v[::SUB].round(2) for k,v in i.items()})
if __name__=='__main__':
    if sys.argv[1:2]==['poses']: stills(sys.argv[2])
    else:
        for n in sys.argv[1:] or['Idle']: c=globals()[n](); c.save(); i=c.info; print(n,'frames',c.F,'reach',{k:'%.2f..%.2f'%(v.min(),v.max()) for k,v in i.items()})
