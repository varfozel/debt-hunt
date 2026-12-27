"""The moving clips: Walk, Prowl, Run, Retreat. an_gait.py [Run ...] -> clips/*.npz
Feet: planted paws travel back with the ground exactly, between contacts a spline carries them. Height of the body: ground forces of the contacts, integrated twice, so weight falls and is caught as it must."""
import sys,numpy as np
from scipy.interpolate import CubicSpline
from an_core import *
PI2=2*np.pi
def track(c,hits,via_f,via_z,v,retract=.5,s0=1.2,s1=-1.0):
    """hits [(touch down s, lift off s, fwd at touch down, out)] over the loop; via_f / via_z [(part of the swing, value)] between them -> fwd, up, out, stance 0..1 (or -1), swing 0..1 (or -1)"""
    T=c.T; n=len(hits); F,Z,O=np.zeros(c.n),np.zeros(c.n),np.zeros(c.n); st=np.full(c.n,-1.); sw=np.full(c.n,-1.); no=np.zeros(c.n,int); f_=lambda x,j:x[j] if isinstance(x[0],list) else x
    for j,(a,b,f,o) in enumerate(hits):
        na,_,nf,noo=hits[(j+1)%n]; na=na+(T if j==n-1 else 0); u=(c.t-a)%T; k=u<=b-a+1e-9; F[k]=f-v*u[k]; O[k]=o; st[k]=u[k]/(b-a); no[k]=j; Ts=na-b; w=(c.t-b)%T; k=(w<Ts)&(st<0); x=w[k]/Ts; vf,vz=f_(via_f,j),f_(via_z,j)
        F[k]=CubicSpline([0]+[p for p,_ in vf]+[1],[f-v*(b-a)]+[q for _,q in vf]+[nf],bc_type=((1,-v*Ts),(1,-v*Ts*retract)))(x); Z[k]=np.maximum(CubicSpline([0]+[p for p,_ in vz]+[1],[0]+[q for _,q in vz]+[0],bc_type=((1,s0*Ts),(1,s1*Ts)))(x),0); O[k]=o+(noo-o)*ss(.1,.9,x); sw[k]=x; no[k]=j
    return F,Z,O,st,sw,no
def turn(c,hits,stance,swing,f=16.):         # an angle through stance [(0..1, deg)] and swing [(0..1, deg)] of every contact
    T=c.T; k=[]; n=len(hits)
    for j,h in enumerate(hits):
        a,b=h[:2]; na=hits[(j+1)%n][0]+(T if j==n-1 else 0); k+=[(a+s*(b-a),v) for s,v in stance]+[(b+s*(na-b),v) for s,v in swing if 0<s<1]
    k=sorted(((t%T),v) for t,v in k); return c.flt(c.curve(k,'p'),f,1.,1.)
def wave(c,per,keys,f=None):                 # smooth curve over the phase of one stride
    a=[]; [a.extend([((i+p)*per,v) for p,v in keys]) for i in range(int(round(c.T/per)))]; y=c.curve(a,'c'); return y if f is None else c.flt(y,f)
def rolloff(c,hits,start=.6,ang=62.,lf=.19,decay=.30):       # the hand leaves the ground over its finger tips: shift of the knuckles (fwd, up)
    n=len(hits); th=np.zeros(c.n)
    for j,(a,b,_,_) in enumerate(hits):
        na=hits[(j+1)%n][0]+(c.T if j==n-1 else 0); u=(c.t-a)%c.T; k=u<=b-a+1e-9; th[k]=ang*ss(start,1.12,u[k]/(b-a))/ss(start,1.12,1.); w=(c.t-b)%c.T; k=(w<na-b)&~k; th[k]=ang*ss(decay,0,w[k]/(na-b))
    t=np.radians(th); return lf*(1-np.cos(t)),lf*np.sin(t)
def pin(c,H,s,v,start=.45,iters=4,fade=.35):   # while the palm rolls off, the last finger joints stay on their spot of the moving ground
    n=len(H); ids=[IX['%s_03_%s'%(f,s)] for f in('Index','Middle','Ring')]
    for _ in range(iters):
        X=solve(c.c,c.n)[1][:,ids].mean(1); e=np.zeros((c.n,2))
        for j,(a,b,_1,_2) in enumerate(H):
            u=(c.t-a)%c.T; k=np.nonzero((u<=b-a+1e-9)&(u>=start*(b-a)))[0]; k=k[np.argsort(u[k])]; r=k[0]; e[k,0]=X[r,0]-X[k,0]; e[k,1]=X[r,1]+v*(u[k]-u[r])-X[k,1]; na=H[(j+1)%n][0]+(c.T if j==n-1 else 0); w=(c.t-b)%c.T; q=(w<fade*(na-b))&(u>b-a); e[q]=e[k[-1]]*ss(fade,0,w[q]/(na-b))[:,None]
        c.add('hx_'+s,SG[s]*e[:,0]); c.add('hy_'+s,-e[:,1])
def Run():
    """Chase on all fours: a rotary gallop. Hind paws hit almost together, the back unrolls, a stretched flight, the hands catch and pull, the body folds in the air."""
    st=16; c=Clip('Run',2*st,True,8.3); v=c.speed; T=st/30.; k=lambda p,i:(i+p)*T; HH={}
    hd={'R':(0.,.345),'L':(.10,.445)}; fo={'L':(.49,.745),'R':(.635,.885)}; hits=[]
    for s in 'RL':
        a,b=hd[s]; H=[(k(a,i),k(b,i),.29+.03*(s=='R')+[.0,-.03][i],.225+[0,.02][i]) for i in(0,1)]
        F,Z,O,_,_,_=track(c,H,[[(.17,-1.42),(.49,-.70),(.83,.31)],[(.17,-1.44),(.49,-.72),(.83,.29)]],[[(.18,.15),(.48,.185),(.80,.160)],[(.18,.155),(.48,.150),(.80,.13)]],v,.30,1.4,-2.0)
        c['fy_'+s]=F; c['fz_'+s]=Z; c['fx_'+s]=O; c['fp_'+s]=turn(c,H,[(0,10),(.16,0),(.42,3),(.72,32),(1,66)],[(.14,90),(.34,98),(.58,74),(.80,14),(.92,-4)]); c['tp_'+s]=turn(c,H,[(0,-2),(.14,0),(.66,0),(1,38)],[(.18,92),(.38,116),(.6,92),(.82,16),(.93,-12)])
        for a_,b_,_,_ in H: c.step(s,a_); c.ct.append(('foot_'+s,a_,b_)); hits.append((a_,b_,.235))
        a,b=fo[s]; H=[(k(a,i),k(b,i),(.95 if s=='L' else .915)+[0,.02][i],.375+[0,.015][i]) for i in(0,1)]
        HH[s]=H; F,Z,O,_,_,_=track(c,H,[(.26,-.20),(.56,.32),(.84,1.04)],[(.22,.21),(.52,.36),(.80,.38)],v,.35,1.0,-4.6); df,dz=rolloff(c,H)
        c['ik_'+s]=1; c['cl_'+s]=1; c['gr_'+s]=turn(c,H,[(0,1),(1,1)],[(.14,0),(.84,0),(.95,.6)]); c['hy_'+s]=F+df; c['hz_'+s]=.050+Z+dz; c['hx_'+s]=O; c['hb_'+s]=turn(c,H,[(0,16),(.2,35),(.55,66),(1,104)],[(.2,126),(.42,112),(.66,66),(.86,20)]); c['io_'+s]=turn(c,H,[(0,1),(1,1)],[(.22,0),(.66,0),(.95,1)]); c['hf_'+s]=turn(c,H,[(0,-20),(1,10)],[(.2,56),(.42,66),(.64,22),(.86,-22)]); c['hp_'+s]=48; c['ha_'+s]=8
        c['c1_'+s]=turn(c,H,[(0,-14),(1,10)],[(.2,46),(.6,16),(.85,-32),(.94,-34)]); c['c2_'+s]=turn(c,H,[(0,5),(1,14)],[(.2,40),(.6,22),(.85,-6)]); c['c3_'+s]=turn(c,H,[(0,0),(.3,5),(1,10)],[(.3,24),(.85,8)]); c['sp_'+s]=turn(c,H,[(0,10),(.5,11),(1,6)],[(.4,0),(.85,10)]); c['th_'+s]=turn(c,H,[(0,-34),(1,-30)],[(.3,20),(.85,-20)]); c['tw_'+s]=turn(c,H,[(0,34),(.5,40),(1,30)],[(.4,48),(.8,30)],8.)
        for a_,b_,_,_ in H: c.ev.setdefault('hand_'+s,[]).append(a_); c.ct.append(('hand_'+s,a_,b_-.018)); hits.append((a_,b_,.265))     # the last half frame only the claws scrape the ground
    z,f=grf(c,hits); c.force=f
    # the back: pelvis tucks under when the hind legs reach (phase 0), whips open as they push (phase .45)
    c['cpi']=wave(c,T,[(0,53),(.20,49),(.40,58),(.56,69),(.73,71),(.90,61)]); c['ppi']=wave(c,T,[(0,19),(.18,31),(.43,60),(.60,57),(.78,36),(.92,19)])
    c['hpi']=wave(c,T,[(0,3),(.30,-1),(.58,2),(.80,5)])+c.flt(2.2*(f-1),7,.45)+c.noise(1.2,.8,3,4); c['nk']=wave(c,T,[(0,0),(.4,-6),(.65,8),(.85,6)])
    c['pya']=wave(c,T,[(0,3.5),(.35,-3.5),(.7,0)]); c['pro']=wave(c,T,[(.05,3),(.25,-3),(.6,1)]); c['cro']=wave(c,T,[(0,1),(.32,-2),(.52,7),(.74,-7),(.92,-2)]); c['cya']=wave(c,T,[(.2,-2),(.5,-6),(.74,6),(.95,2)]); c['hro']=c.flt(c['cro']*.35,4)+c.noise(1.5,.8,2,8); c['hya']=c['cya']*.2+c.noise(1.6,.8,2,9)
    c.fly(.955+z*1.1,4); c.fly(np.full(c.n,-.06),3,'py',1,-1.); hz=solve(c.c,c.n)[1][:,IX['Head'],2]; c.hold(1.09+.35*(hz-hz.mean())); [pin(c,HH[s],s,v) for s in 'RL']
    c['jaw']=wave(c,T,[(0,-15),(.35,-17),(.62,-5),(.8,-3)]); c['jaw']=c.flt(c['jaw']+2.5*(f-1),7,.5); c['lip']=9+3*wave(c,T,[(.2,0),(.65,1)]); c['brow']=20; c['lid']=7; c['lol']=6; c['lock']=1; c['ear']=46+c.flt(4*(f-1),6,.3); c['eay']=10; c['br']=wave(c,T,[(0,.004),(.35,.020),(.75,-.006)]); c['tng']=wave(c,T,[(.1,-6),(.6,10)])
    c['tl1']=-14-.85*(c['ppi']-c['ppi'].mean()); c['tl2']=8; c['tl3']=10; c['ty1']=c.noise(6,.8,2,3); c['ty2']=c.noise(5,.8,2,6)
    c.note='Chase on all fours, rotary gallop, two different strides.'; c.add('hz_R',.007); c.add('hz_L',.003); c.pose(tz=.8,tf=(6.,5.,4.2,3.6,3.1,2.8)); return c
def legs(c,st,n,v,duty,td,out,sf,sz,fp,fs,tp,ts,late=(0,.5),var=None,retract=.6,s0=.8,s1=-1.):
    """two hind legs in turn: st frames a stride, n strides, td fwd of the claws at touch down. Returns the contacts per side"""
    T=st/30.; R_={}; var=var or {}
    for q,s in enumerate('RL'):
        H=[((i+late[q])*T+var.get(('t',s,i),0),(i+late[q]+duty)*T+var.get(('l',s,i),0),td+var.get(('f',s,i),0),out+var.get(('o',s,i),0)) for i in range(n)]
        F,Z,O,_,_,_=track(c,H,sf,sz,v,retract,s0,s1); c['fy_'+s]=F; c['fz_'+s]=Z; c['fx_'+s]=O; c['fp_'+s]=turn(c,H,fp,fs); c['tp_'+s]=turn(c,H,tp,ts); R_[s]=H
        for a,b,_,_ in H: c.step(s,a); c.ct.append(('foot_'+s,a,b))
    return R_
def Prowl():
    """Patrol: a long, low, silent lope. The back stays level, the claws of the hands comb the ground, the head hangs in front like on a rail and searches."""
    st=22; n=2; c=Clip('Prowl',st*n,True,4.6); v=c.speed; T=st/30.
    H=legs(c,st,n,v,.43,.72,.205,[(.20,-.98),(.50,-.30),(.84,.80)],[(.20,.13),(.50,.17),(.82,.15)],[(0,6),(.14,0),(.45,2),(.75,30),(1,62)],[(.16,80),(.36,80),(.60,54),(.82,8),(.93,-7)],[(0,-5),(.13,0),(.68,0),(1,34)],[(.2,86),(.40,104),(.62,72),(.84,6),(.94,-14)],var={('f','L',0):.03,('f','R',1):-.03,('o','R',1):.03},s0=.9,s1=-1.4)
    hits=[(a,b,1.) for s in 'RL' for a,b,_,_ in H[s]]; z,f=grf(c,hits); c.force=f; p=(c.t/T)%1; w=lambda k,o=0.:wave(c,T,[((q+o),x) for q,x in k])
    c['cpi']=33+w([(0,1.5),(.13,-1.5),(.27,0),(.5,1.5),(.63,-1.5),(.77,0)])+c.noise(1.,.6,2,21); c['ppi']=22+w([(0,-3),(.25,3),(.5,-3),(.75,3)])
    c['pya']=w([(0,9),(.25,2),(.5,-9),(.75,-2)]); c['cya']=c.flt(-.75*c['pya'],3.2,.7); c['pro']=w([(.02,1),(.20,-4.5),(.45,0),(.52,-1),(.70,4.5),(.95,0)]); c['cro']=c.flt(-.7*c['pro'],3.,.7)+c.noise(1.2,.6,2,22)
    c['kn']=5; c['hpi']=0+c.noise(2.2,.6,1.6,23); c['hya']=c.noise(6.5,.6,1.5,24); c['hro']=c.flt(c['hya']*-.35,3)+c.noise(1.2,.6,2,25); c['px']=w([(.05,0),(.24,-.028),(.5,0),(.74,.028)])
    for s,o in(('R',.5),('L',0.)):         # each hand goes with the opposite paw and combs the ground
        d={'R':(.05,-.035),'L':(-.045,.01)}[s]; q=[((i+o+.03)*T,(i+o+.47)*T,.86+d[i],.47+(.03 if d[i]<0 else 0)) for i in range(n)]; F,_,O,_,_,_=track(c,q,[(.24,-.25),(.55,.28),(.86,.90)],[(.2,.1),(.8,.1)],v*.82,.5)
        c['ik_'+s]=1; c['cl_'+s]=.8; c['hy_'+s]=F; c['hx_'+s]=O+.02; c['hz_'+s]=turn(c,q,[(0,.30),(.25,.225),(.7,.225),(1,.30)],[(.25,.43),(.55,.50),(.82,.42)],9.)+{'R':-.028,'L':.020}[s]*np.cos(PI2*(c.t/c.T-(o+.25)/n))+{'R':.0,'L':.006}[s]; c['hb_'+s]=turn(c,q,[(0,48),(.5,72),(1,100)],[(.25,118),(.5,104),(.8,58)],9.); c['io_'+s]=turn(c,q,[(0,.8),(1,.8)],[(.3,.2),(.7,.3)],8.); c['hf_'+s]=turn(c,q,[(0,-8),(1,16)],[(.3,40),(.55,34),(.85,-6)],8.); c['hp_'+s]=30; c['ha_'+s]=6
        c['c1_'+s]=turn(c,q,[(0,-8),(.6,-12),(1,8)],[(.4,24),(.85,-6)],8.); c['c2_'+s]=turn(c,q,[(0,14),(1,18)],[(.4,30)],8.); c['c3_'+s]=16; c['sp_'+s]=6; c['th_'+s]=-8; c['tw_'+s]=30; c['wf_'+s]=.03; c['wu_'+s]=-.02
    c.fly(1.075+z*.8,4); c.fly(np.full(c.n,-.055),3,'py',1,-1.); hz=solve(c.c,c.n)[1][:,IX['Head'],2]; c.hold(np.full(c.n,1.27)+.15*(hz-hz.mean()),gain=-120.)
    c['jaw']=-23+3*wave(c,c.T,[(0,0),(.4,1),(.75,.2)])+c.flt(1.5*(f-1),5,.4); c['lip']=5; c['brow']=13; c['lid']=9; c['ear']=14+c.flt(5*(f-1),5,.3)+c.noise(4,.6,2,26); c['ear_L']=c['ear']+c.noise(6,.6,2,27); c['eay']=c.noise(12,.6,1.4,28); c['br']=wave(c,T,[(.05,.0),(.3,.012),(.55,.0),(.8,.012)]); c['tng']=4; c['lock']=0; c['gzy']=-c['hya']*.4
    c['tl1']=-6-.7*(c['ppi']-c['ppi'].mean()); c['tl2']=9; c['tl3']=16; c['ty1']=-c['pya']*.5; c['ty2']=c.shift(-c['pya'],.12)*.7; c.note='Patrol lope, hands comb the ground.'; c.pose(tz=.7,tf=(5.,4.2,3.6,3.1,2.7,2.4)); return c
def Walk():
    """Slow and heavy: every step takes the whole weight, hip sinks, shoulders answer late, arms hang and drag behind."""
    st=38; n=2; c=Clip('Walk',st*n,True,1.8); v=c.speed; T=st/30.
    H=legs(c,st,n,v,.63,.80,.262,[(.22,-.80),(.52,-.10),(.86,.84)],[(.22,.065),(.52,.095),(.84,.10)],[(0,-3),(.10,0),(.55,3),(.80,26),(1,58)],[(.18,84),(.40,80),(.66,40),(.86,0),(.95,-6)],[(0,-9),(.08,0),(.74,0),(1,30)],[(.2,74),(.42,88),(.68,46),(.88,-4),(.95,-13)],late=(0,.515),var={('f','L',0):.03,('f','R',1):-.035,('o','L',1):.02,('l','R',0):.02},s0=.5,s1=-.8)
    w=lambda k,o=0.:wave(c,T,[((q+o),x) for q,x in k]); L_=.515
    c['pz']=-.092+w([(.03,-.012),(.115,-.030),(.32,.018),(.47,.002),(.03+L_,-.014),(.115+L_,-.034),(.32+L_,.016),(.47+L_-.01,.0)]); c['px']=w([(.06,.01),(.30,-.078),(.52,-.024),(.06+L_,-.010),(.30+L_,.078),(.98,.022)]); c['py']=.0+w([(.10,-.010),(.30,.004),(.48,.012),(.10+L_,-.010),(.30+L_,.004),(.98,.012)])
    c['ppi']=5+w([(.02,3),(.18,-1),(.42,1),(.02+L_,3),(.18+L_,-1),(.93,1)]); c['pro']=w([(.02,-1),(.17,6.),(.42,1.5),(.02+L_,1),(.17+L_,-6.),(.93,-1.5)]); c['pya']=w([(0,8.5),(.27,1),(L_,-8.5),(.27+L_,-1)])
    c['cpi']=c.flt(17+1.15*(c['ppi']-5),2.6,.55)+c.noise(.8,.3,1.,31); c['cro']=c.flt(-1.05*c['pro'],2.2,.5)+c['px']*18; c['cya']=c.flt(-1.15*c['pya'],2.3,.55)
    c['hpi']=c.flt(4+.9*(c['cpi']-17),1.9,.5)+c.noise(1.4,.3,1.,32); c['hya']=.25*c['cya']+c.noise(4.,.3,.9,33); c['hro']=c.flt(c['cro']*.6,2.)-.25*c['hya']; c['nk']=12+c.flt(2.*(c['pz']-c['pz'].mean())*-60,1.8,.45)
    for s,o in(('R',L_),('L',0.)):
        a=wave(c,T,[(o,1),(o+.5,-1)]); a=c.flt(a,1.9,.55); sg=SG[s]; c['sw_'+s]=13+15*a+c.noise(1.5,.3,1.2,34+int(sg)); c['ab_'+s]=20+1.5*a+sg*c['cro']*.4; c['ln_'+s]=.930-.030*c.shift(a,-.05); c['tw_'+s]=26; c['hf_'+s]=c.flt(12-16*a,2.2,.4); c['hp_'+s]=12; c['fr_'+s]=.35
        c['c1_'+s]=8+c.flt(-9*a,2.4,.4); c['c2_'+s]=8+c.flt(-7*a,2.,.4); c['c3_'+s]=8; c['sp_'+s]=3; c['su_'+s]=.012*c.shift(-sg*c['pro']/5,.10); c['sf_'+s]=.02+.018*c.shift(a,.05)
    c['jaw']=-24+4.5*wave(c,c.T,[(0,0),(.22,1),(.5,.1),(.73,1.),(.9,.2)]); br=wave(c,c.T,[(0,0),(.20,1),(.5,0),(.70,1)]); c['br']=.014*br; c['lip']=3; c['brow']=9; c['lid']=8; c['ear']=6+c.noise(4,.3,1.4,36); c['ear_L']=9+c.noise(6,.3,1.4,37); c['eay_R']=c.noise(14,.3,1.,38); c['eay_L']=c.noise(14,.3,1.,39); c['gzy']=-c['hya']*.5
    c['tl1']=6-.5*(c['ppi']-5); c['tl2']=10; c['tl3']=16; c['ty1']=c['pya']*.9+c['px']*60; c['ty2']=c.shift(c['pya'],.16)*1.1; c.note='Heavy walk on two legs.'; c.pose(tz=.5,tf=(3.4,2.8,2.4,2.1,1.9,1.7)); return c
def Retreat():
    """Struck and gone: a hurried, uneven lope on two legs, one hand helps on the ground, ears flat. Once in the loop it looks back over the right shoulder to see whether you follow, and steps wide while it does."""
    st=20; n=4; c=Clip('Retreat',st*n,True,5.5); v=c.speed; T=st/30.; L2=.46
    H=legs(c,st,n,v,.40,.74,.205,[(.20,-1.00),(.50,-.28),(.84,.83)],[(.20,.15),(.50,.195),(.82,.17)],[(0,6),(.14,0),(.45,2),(.75,32),(1,62)],[(.16,77),(.36,74),(.60,53),(.82,8),(.93,-7)],[(0,-5),(.13,0),(.68,0),(1,36)],[(.2,88),(.40,106),(.62,74),(.84,6),(.94,-14)],late=(0,L2),var={('f','L',0):.03,('f','R',1):-.05,('f','R',2):-.03,('f','L',2):.02,('f','L',3):-.03,('o','R',2):.05,('o','L',1):.04,('o','L',2):.03,('t','L',2):.012},s0=1.,s1=-1.6)
    hits=[(a,b,1.) for s in 'RL' for a,b,_,_ in H[s]]; z,f=grf(c,hits); c.force=f; w=lambda k,o=0.:wave(c,T,[((q+o),x) for q,x in k]); k=lambda *q:c.curve(q,'p')
    K=k((.70,0),(1.02,1),(1.56,.96),(1.90,0)); K2=c.shift(k((.70,0),(1.02,1),(1.56,1),(1.90,0)),.05)                                      # the look back: head, then chest
    c['cpi']=37+w([(0,2),(.13,-1.5),(.25,0),(L2,2),(L2+.13,-1.5),(.75,0)])+c.noise(1.3,.6,2.,41)-7*K2; c['ppi']=25+w([(0,-3),(.24,3.5),(L2,-3),(.73,3.5)])-3*K2
    c['pya']=w([(0,10),(.24,2),(L2,-10),(.73,-2)])-9*K2; c['cya']=c.flt(-.75*w([(0,10),(.24,2),(L2,-10),(.73,-2)]),3.2,.7)-40*K2; c['pro']=w([(.02,1),(.19,-5),(.42,0),(L2+.02,-1),(L2+.20,5),(.95,0)]); c['cro']=c.flt(-.7*c['pro'],3.,.7)+c.noise(1.5,.6,2,42)+5*K2
    c['kn']=5; nod=1.6*wave(c,2.*T/2,[(.1,-1),(.35,1),(.6,-1),(.85,1)]); c['hpi']=-2+c.noise(2.2,.6,1.6,43)+nod*(1-K)+5*K; c['hya']=c.noise(5.,.6,1.5,44)*(1-K)-116*K+K*k((1.02,0),(1.20,-10),(1.40,6),(1.56,0)); c['hro']=c.noise(1.5,.6,2,45)+13*K; c['ny']=-5*K; c['nk']=-4*K; c['px']=w([(.05,0),(.22,-.030),(L2,0),(.71,.030)])
    for s,o in(('R',L2),('L',0.)):
        d={'R':(.02,-.03,-.10,.0),'L':(.05,-.01,.03,-.04)}[s]; e={'R':(.02,-.03,.05,-.05),'L':(-.05,.03,.0,.02)}[s]; q=[((i+o+.03)*T,(i+o+.45)*T,.76+d[i],.48+(.05 if i>=2 else 0)) for i in range(n)]; F,_,O,_,_,_=track(c,q,[(.24,-.25),(.55,.26),(.86,.80)],[(.2,.1),(.8,.1)],v*.78,.5)
        c['ik_'+s]=1; c['cl_'+s]=.8; c['hy_'+s]=F; c['hx_'+s]=O+(.09*np.exp(-((c.t*30-43.5)/3.)**2) if s=='R' else .12*np.exp(-((c.t*30-47.)/3.2)**2)); c['hz_'+s]=turn(c,q,[(0,.32),(.25,.245),(.7,.245),(1,.33)],[(.25,.47),(.55,.55),(.82,.46)],9.)+c.curve([((i+o+.25)*T,e[i]) for i in range(n)],'c'); c['hb_'+s]=turn(c,q,[(0,48),(.5,72),(1,102)],[(.25,120),(.5,104),(.8,56)],9.); c['io_'+s]=turn(c,q,[(0,.8),(1,.8)],[(.3,.2),(.7,.3)],8.)
        c['hf_'+s]=turn(c,q,[(0,-8),(1,18)],[(.3,42),(.55,34),(.85,-8)],8.); c['hp_'+s]=30; c['ha_'+s]=6; c['c1_'+s]=turn(c,q,[(0,-10),(.6,-12),(1,8)],[(.4,24),(.85,-8)],8.); c['c2_'+s]=turn(c,q,[(0,15),(1,18)],[(.4,30)],8.); c['c3_'+s]=16; c['sp_'+s]=7; c['th_'+s]=-10; c['tw_'+s]=30; c['wf_'+s]=.03; c['wu_'+s]=-.02
    c.fly(1.095+z*.8,4); c.fly(np.full(c.n,-.055),3,'py',1,-1.); hz=solve(c.c,c.n)[1][:,IX['Head'],2]; c.hold(np.full(c.n,1.30)+.15*(hz-hz.mean())+.05*K2,gain=-120.)
    c['jaw']=-19+c.flt(2.*(f-1),5,.4)+6*K; c['lip']=6+8*K; c['brow']=14+6*K; c['lid']=7-3*K; c['ear']=42+c.flt(5*(f-1),5,.3); c['ear_L']=c['ear']+c.noise(5,.6,2,46); c['eay']=8+14*K; c['br']=w([(.05,.0),(.28,.014),(.5,.0),(.78,.014)]); c['tng']=4; c['lock']=0; c['gzy']=np.clip(c.shift(c.dv(c['hya']),-.08)*.05,-18,18)
    c['tl1']=-16-.7*(c['ppi']-c['ppi'].mean()); c['tl2']=6; c['tl3']=12; c['ty1']=-.5*w([(0,10),(.24,2),(L2,-10),(.73,-2)])+8*K2; c['ty2']=c.shift(-w([(0,10),(.24,2),(L2,-10),(.73,-2)]),.12)*.7+10*K2; c.ev['look_back']=[1.02]; c.note='Two legs, uneven steps, looks back over the right shoulder from 0.95 to 1.65 s.'; c.pose(tz=.75,tf=(5.4,4.6,3.9,3.3,2.9,2.6)); return c
if __name__=='__main__':
    for n in sys.argv[1:] or['Run']:
        c=globals()[n](); c.save(); i=c.info; print(n,'frames',c.F,'reach',{k:'%.2f..%.2f'%(v.min(),v.max()) for k,v in i.items()}); m=com(c.D,c.X); print('  centre height %.3f..%.3f  shoulders %.2f..%.2f hips %.2f..%.2f head %.2f..%.2f | fwd: centre %.2f shoulders %.2f hips %.2f'%(m[:,2].min(),m[:,2].max(),*[g(c.X[:,IX[b],2]) for b in('UpperArm_R','Thigh_R','Head') for g in(np.min,np.max)],-m[:,1].mean(),-c.X[:,IX['UpperArm_R'],1].mean(),-c.X[:,IX['Thigh_R'],1].mean()))
