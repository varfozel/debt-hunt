"""crouching, jumping, dying, carrying, climbing, working and the collector's clips"""
from acts import *
import json
# ---- low ------------------------------------------------------------------------------------------------------------------
def crouched(a):
    """same body as CrouchWalk, one foot ahead, back heel up"""
    d3=a.P.id=='d3'; a['kmin']=84.; a['drop']=0.; a['pp']=16.; a['tp']=a['tp']*.3+37.; a['hp']=4.; a['fore']=4.; a['ahead']=.055; q=a.P.L/.9
    a['fyLeft'],a['fyRight']=.19*q,-.17*q; a['fpLeft'],a['fpRight']=0.,-26.; a['fxLeft']=a['fxLeft']+.015; a['fxRight']=a['fxRight']+.02; a['knLeft'],a['knRight']=6.,5.
    for k in SIDES: a['flex'+k]=0.; a['elbow'+k]=68.; a['abd'+k]=max(a['abd'+k],18.)+2; a['turn'+k]=12.; a['pron'+k]=25.; a['wrist'+k]=-6.; a['up'+k]=9.; a['fw'+k]=10.; a['curl'+k]=.4
    a['flexRight']=-8.; a['elbowRight']=74.
@clip('CrouchIdle',150,True)
def crouchidle(a):
    crouched(a); a.breathe(2,.9); b=a.m(-.05,(.9,1.1,.12),(3.1,1.2,-.05)); a['bal']=b; w=a.P.id; s=dict(d1=(26,-22),d2=(-36,32),d3=(24,-34),d4=(-42,24),col=(12,-12))[w]; look(a,[(.4,.55,s[0],1),(1.5,.3,s[0]*1.2,-2),(2.3,.7,s[1],3),(3.7,.65,0,0)],.16,.05); a['ahead']=.055+a.m(0.,(1.3,.8,.012),(3.4,.9,0.)); return a.go()
@clip('HoldLightCrouch',90,True,mask='leftarm')
def holdlightcrouch(a):
    crouched(a); a.breathe(1,.7); a['curlLeft']=.74; a['thumbLeft']=.80; a['beam']=a.N(40,1.6,1,3); a['tilt']=1.+a.N(41,.9,1,4); a['px']=.02+a.N(42,.004,1,4); a['pz']=.045+a.N(43,.003,1,5); return a.go(lambda s,tr:torch(s,tr))
@clip('HoldItemCrouch',90,True,mask='rightarm')
def holditemcrouch(a):
    crouched(a); a.breathe(1,.7); a['curlRight']=.76; a['thumbRight']=.82; a['iyaw']=a.N(44,1.6,1,3); a['itilt']=2.+a.N(45,1.,1,4); a['ix']=-.03+a.N(46,.004,1,4); a['iz']=.09+a.N(47,.003,1,5); return a.go(lambda s,tr:item(s,tr))
# ---- death ----------------------------------------------------------------------------------------------------------------
FALLS=os.path.join(HERE,'falls.json')
def fallen(P,frames=48):
    import fall; c=json.load(open(FALLS))[P.id]; tr=fall.make(P,frames,**c); t=np.arange(tr.n)/FPS; w=ss((t-.1)/.6)
    for k in SIDES: b=BASE_CURL(P,k); q=b*(1-w)+w*(.34 if k=='Left' else .42); tr.fingers(k,[q*.8,q,q*1.1,q*1.2],.3,q*.7)
    return tr
def BASE_CURL(P,k): return {**BASE,**WHO[P.id]}['curl'][0 if k=='Left' else 1]
@clip('Death',48,feet=False)
def death(a): a.raw=True; tr=fallen(a.P); a.pushed=apart(tr,1/FPS); unsink(tr,1/FPS,('Hand',)); gait.loose(tr,1/FPS,False); return tr
@clip('LieDead',30,True,feet=False)
def liedead(a):
    a.raw=True; import store; d=store.load(a.P.id,'Death',a.P); return pick(d,np.full(30,d.n-1))

@clip('GetUp',54,feet=False)
def getup(a): import rise; a.raw=True; tr=pick(rise.rise(a),np.arange(0,a.n,a.sub)); a.pushed=apart(tr,1/FPS,s=.04); unsink(tr,1/FPS,('Hand',)); return tr      # hands that lie under the body come out beside it, not through it
# ---- off the ground -------------------------------------------------------------------------------------------------------
def leg_fk(tr,k,thigh,knee,side,ankle,out=8.):
    """thigh: degrees forward from the vertical, knee bend, side: away from the other leg, ankle: + toes up"""
    P=tr.P; g=SG[k]; n=tr.n; c=P.leg[k]; H=tr.at('Hips',P.J[k+'UpperLeg']); thigh,knee,side,ankle=[full(x,n) for x in(thigh,knee,side,ankle)]; f=np.radians(thigh-c.gamma(knee)); l=np.radians(side); r=c.dist(knee); d=np.stack([g*np.sin(l)*1.,-np.sin(f)*np.cos(l),-np.cos(f)*np.cos(l)],-1)
    K,G1,G2,b,o=c.solve(H,H+d*r[:,None],np.broadcast_to(mv(rot(Z,g*out),FWD),(n,3))); tr.put(k+'UpperLeg',G1); tr.put(k+'LowerLeg',G2); tr.put(k+'Foot',G2@rot(P.sole[k]['lat'],-ankle)); tr.put(k+'Toes',tr.G[k+'Foot']@rot(P.sole[k]['lat'],-np.maximum(-ankle-10,0)*.4))
def airborne(a,L,R,rise=0.):
    """body in the air: legs by angles, hips where the centre of mass stays with the capsule. L, R = (thigh, knee, side, ankle)"""
    P=a.P; n=a.n; c=a.c; c0=start_com(P); tr=Track(P,n); root=np.zeros((n,3)); G=ypr(c['py'],c['pp'],c['pr'])
    for it in range(4):
        tr.hips(root,G); a.upper(tr,1.); leg_fk(tr,'Left',*L); leg_fk(tr,'Right',*R); com=tr.com(); w=c0+np.stack([np.zeros(n),np.zeros(n),full(rise,n)],-1); root=root+(w-com)
    gait.loose(tr,a.dt,a.loop); return tr
_lift={}
def airlift(P):
    """how much higher the falling body hangs so that its lower boot is just at the root (the bottom of the capsule), not under it"""
    if P.id not in _lift: _lift[P.id]=0.; tr=pick(fall_(Act(P,30,True)),np.arange(0,120,8)); _lift[P.id]=-min(skin(tr,part(P,k,'Foot'))[...,2].min() for k in SIDES)-.012
    return _lift[P.id]
_com={}
def start_com(P):
    if P.id not in _com: s=Act(P,2); s.quiet=0.; _com[P.id]=s.go().com()[0]
    return _com[P.id]
AIR=dict(L=(24.,32.,8.,-14.),R=(4.,34.,9.,-20.))
def armsair(a,fl,ab,el): 
    for i,k in enumerate(SIDES): a['flex'+k]=fl[i]; a['abd'+k]=ab[i]; a['elbow'+k]=el[i]; a['curl'+k]=.30; a['spread'+k]=.7; a['turn'+k]=16.; a['pron'+k]=22.; a['wrist'+k]=-6.
def key(a,ks,ends=None): return curve(a.t,ks,ends=ends)
@clip('Jump',21,feet=False)
def jump(a):
    b=a.b; hv=1.12 if a.P.id=='d1' else 1.; f=lambda *k:key(a,k); s=.85 if a.P.id=='d1' else .9 if a.P.id=='d3' else 1.
    L=(f((0,10),(.07,4),(.21,46*s),(.36,54*s),(.55,34),(.7,24)),f((0,18),(.07,12),(.21,74*s),(.36,82*s),(.55,46),(.7,32)),f((0,4),(.3,9),(.7,8)),f((0,0),(.08,-34),(.22,-26),(.45,-8),(.7,-14))); R=(f((0,4),(.07,-13),(.21,-9),(.36,8),(.55,6),(.7,4)),f((0,14),(.07,9),(.21,46),(.36,68*s),(.55,44),(.7,34)),f((0,4),(.3,9),(.7,9)),f((0,0),(.08,-38),(.22,-34),(.45,-16),(.7,-20)))
    a['pp']=b['pp']+f((0,0),(.08,4),(.3,12),(.7,7)); a['tp']=b['tp']+f((0,4),(.09,2),(.3,16),(.7,9)); a['hp']=b['hp']+f((0,0),(.12,-6),(.4,8),(.7,14)); a['ty']=f((0,0),(.12,-7),(.35,5),(.7,0)); a['py']=-.6*a['ty']
    d4=a.P.id=='d4'      # her hands come from before the belly: out first, no swing to the back
    for i,k in enumerate(SIDES): q=(1,-1)[i]; a['flex'+k]=f((0,b['flex'+k]),(.08,10-q*3 if d4 else -16-q*8),(.24,30-q*18),(.42,26-q*6),(.7,16)); a['abd'+k]=f((0,b['abd'+k]),(.1,38 if d4 else 26),(.3,44),(.7,46)); a['elbow'+k]=f((0,b['elbow'+k]),(.1,48),(.26,72),(.7,54)); a['turn'+k]=curve(a.t,[(0,b['turn'+k]),(.09 if d4 else .3,14),(.7,16)],kind='pchip'); a['curl'+k]=f((0,b['curl'+k]),(.2,.42),(.7,.30)); a['spread'+k]=f((0,0),(.7,.7)); a['pron'+k]=f((0,b['pron'+k]),(.7,22)); a['wrist'+k]=f((0,b['wrist'+k]),(.7,-6)); a['up'+k]=b['up'+k]+f((0,0),(.15,7),(.7,8))
    a.meta=dict(contactL=[],contactR=[]); return airborne(a,L,R,rise=f((0,-.01),(.07,.03),(.3,.0),(.7,0))+airlift(a.P)*ss((a.t-.05)/.5))
@clip('Fall',30,True,feet=False)
def fall_(a):
    b=a.b; p=a.t/a.T; w=lambda A,at:wave(p,A,at); L=(24+w(8,0),32+w(7,.15),8+w(1.5,.3),-14+w(5,.2)); R=(4+w(-8,0)+0*p,34+w(-7,.15),9+w(1.5,.8),-20+w(-5,.2)); o=w(1,0)[0]
    a['pp']=b['pp']+7+w(1.5,.3); a['tp']=b['tp']+9+w(2.,.4); a['hp']=b['hp']+14+w(2,.6); a['ty']=w(3.5,.25); a['py']=-.5*a['ty']; a['tr']=w(2.,.5)
    for i,k in enumerate(SIDES): q=(1,-1)[i]; a['flex'+k]=16+q*w(10,.1); a['abd'+k]=46+w(6,.35+.25*i); a['elbow'+k]=54+w(6,.5+.3*i); a['curl'+k]=.30; a['spread'+k]=.7; a['turn'+k]=16.+q*w(6,.3); a['pron'+k]=22.; a['wrist'+k]=-6.; a['up'+k]=b['up'+k]+8
    a.meta=dict(contactL=[],contactR=[]); return airborne(a,L,R,rise=airlift(a.P))
@clip('Land',17)
def land(a):
    b=a.b; h=dict(d1=1.15,d3=1.05).get(a.P.id,1.); f=lambda *k:curve(a.t,k,kind='pchip'); q=a.P.L/.9; T=a.T
    a['drop']=f((0,.05*q),(.05,.115*q),(.13,.225*q*h),(.19,.215*q*h),(.36,.07*q),(T-.04,.004),(T,.004)); a['kmin']=b['kmin']+f((0,6),(.1,10),(.4,3),(T,0)); a['fxLeft']=b['fxLeft']; k_=f((0,.3),(.07,.65),(.17,1.),(.24,.95),(.45,.12),(T,0)); a['pp']=b['pp']+13*k_; a['tp']=b['tp']+25*k_; a['hp']=b['hp']+f((0,12),(.12,20),(.2,17),(.42,2),(T,0)); a['ahead']=b['ahead']+.012*k_; a['bal']=f((0,.05),(.15,-.18),(.4,-.05),(T,0))
    for i,k in enumerate(SIDES): r=(1,-1)[i]; e=.02*i; a['flex'+k]=f((0,16),(.10+e,2),(.22+e,14+r*6),(.40,6),(T,b['flex'+k])); a['abd'+k]=f((0,44),(.12+e,30),(.24+e,27),(T,b['abd'+k])); a['elbow'+k]=f((0,54),(.12+e,34),(.24+e,52),(T,b['elbow'+k])); a['curl'+k]=f((0,.3),(.2,.5),(T,b['curl'+k])); a['up'+k]=b['up'+k]+f((0,8),(.09,-3),(.2,5),(T,0)); a['turn'+k]=f((0,16),(.2,20),(T,b['turn'+k])); a['pron'+k]=f((0,22),(T,b['pron'+k])); a['wrist'+k]=f((0,-6),(.13,12),(T,b['wrist'+k]))
    return a.go()
# ---- both hands -----------------------------------------------------------------------------------------------------------
def spear(a,tr,push=0.,yaw=0.,lift=0.,side=0.):
    """long weapon in two fists before the ribs, the shaft looks where the person looks (Hand_R, the game turns the right arm by it), the chest is turned to the right so that the left arm reaches"""
    s=a.size; P=a.P; w=lambda x:full(x,a.n); br=a['br']; belly=dict(d1=.085,d3=.035).get(P.id,0.); y=np.asarray(0.+yaw); e=np.asarray(2.+lift); al=np.stack([w(np.sin(np.radians(y))*np.cos(np.radians(e))),w(-np.cos(np.radians(y))*np.cos(np.radians(e))),w(np.sin(np.radians(e)))],-1)
    C=.5*(tr.at('LeftShoulder',P.J['LeftUpperArm'])+tr.at('RightShoulder',P.J['RightUpperArm'])); p=C+np.stack([w(-.135*s-.3*belly+side),w(-.105*s-belly),w(-.265*s+.004*br)],-1)+al*w(push)[:,None]; a.r1=hold(tr,'Right',p,al,np.array([-.75,.55,-.35]),roll=getattr(a,'r1',None)); gap=w(a.c.get('gap',.315*s))[:,None]; p2=p+al*gap; a.r2=hold(tr,'Left',p2,al,np.array([.55,.05,-.85]),roll=getattr(a,'r2',None)); a.o2=tr.over; return p,al
def fists(a,k,c=.76): a['curl'+k]=c; a['thumb'+k]=.82
SPEAR=-38.      # how far the chest is turned away while the spear is held
@clip('HoldSpear',90,True,mask='upper')
def holdspear(a):
    a.breathe(1,.8); a['az']=SPEAR; a['ax']=3.; a.add('upLeft',3.); a.add('fwLeft',9.); fists(a,'Left',.72); fists(a,'Right'); y=a.N(50,1.2,1,3); l=a.N(51,1.,1,3); return a.go(lambda s,tr:spear(s,tr,yaw=y,lift=l))
def box(a,tr,lift=0.,out=0.):
    s=a.size; belly=dict(d1=.10,d3=.05,d4=.02).get(a.P.id,0.); C=.5*(tr.at('LeftShoulder',a.P.J['LeftUpperArm'])+tr.at('RightShoulder',a.P.J['RightUpperArm'])); w=.235 if a.P.id!='d1' else .255
    for k in SIDES: g=SG[k]; p=C+np.stack([full(g*w,a.n),full(-.29*s-belly-out,a.n),full(-.385*s+lift,a.n)],-1); h=grip(a.P,k,[-g*.12,-.93,.36],[-g,.0,.30]); W=p-mv(h,a.P.J['HandProp_'+k[0]]-a.P.J[k+'Hand']); tr.arm_ik(k,W,np.array([g*.8,.5,-.5]),np.broadcast_to(h,(a.n,3,3)))
@clip('Carry',90,True,mask='upper')
def carry(a):
    a.breathe(1,1.); a['ax']=-10.; a['pp']=a['pp']-3; a['ahead']=.03; a['kmin']=a['kmin']+4; 
    for k in SIDES: a['curl'+k]=[.62,.6,.58,.56]; a['thumb'+k]=.35; a['up'+k]=a['up'+k]-2; a['fw'+k]=a['fw'+k]+4
    z=a.N(52,.003,1,4); return a.go(lambda s,tr:box(s,tr,z+.004*s['br']))
# ---- short actions, right hand. Everything above the Spine bone, so that legs may do something else --------------------------
def hammer(tr,k,W,pole,plane,slant,w=1.):
    """wrist to W, the fist as round a hammer: the handle stays in the plane of the blow (normal `plane`), `slant` degrees ahead of square to the forearm (25 = straight wrist, less = cocked, more = laid out)"""
    P=tr.P; n=tr.n; c=P.arm[k]; W=np.broadcast_to(W,(n,3)); pole=np.broadcast_to(pole,(n,3)); S=tr.at(k+'Shoulder',P.J[k+'UpperArm']); W0,H0,E0=tr.Q[k+'Hand'].copy(),np.array(tr.G[k+'Hand']),tr.Q[k+'LowerArm'].copy(); E,G1,G2,_,o=c.solve(S,W,pole,.997); q=mv(G2,c.d2); th=unit(np.cross(q,np.broadcast_to(plane,(n,3)))); sl=np.radians(full(slant,n))[:,None]; H=grip(P,k,th*np.cos(sl)+q*np.sin(sl),-q,'Hand_'); w=full(w,n); po=mix_dir(E0-.5*(S+W0),pole,w); tr.arm_ik(k,W0+(W-W0)*w[:,None],po,mix(H0,H,w))
def vkeys(a,ks,kind='pchip'): return curve(a.t,[(t,np.array(v,float)) for t,v in ks],kind=kind)
def reachpath(a,tr,k,ks,wks,poles,hand=None,curl=None):
    """wrist path given from the shoulder joint in arm lengths: (time, (outward, forward, up)); wks: how much it rules over the hanging arm; poles: (time, (outward, forward, up))"""
    P=a.P; g=SG[k]; S=tr.at(k+'Shoulder',P.J[k+'UpperArm']); A=P.A; o=curve(a.t,[(t,np.array(v,float)) for t,v in ks]); W=S+np.stack([g*o[:,0],-o[:,1],o[:,2]],-1)*A; p=curve(a.t,[(t,np.array(v,float)) for t,v in poles],kind='pchip'); place(tr,k,W,np.stack([g*p[:,0],-p[:,1],p[:,2]],-1),hand,w=curve(a.t,wks,kind='pchip')); return W
@clip('Use',18,mask='upper')
def use(a):
    f=lambda *k:curve(a.t,k); a['ax']=f((0,0),(.24,8),(.34,7),(.6,0)); a['az']=f((0,0),(.22,13),(.34,12),(.6,0)); a['ay']=f((0,0),(.24,2),(.6,0)); a.add('hp',f((0,0),(.18,11),(.36,10),(.6,0))); a.add('hy',f((0,0),(.2,-5),(.6,0))); a.add('fwRight',f((0,0),(.24,9),(.6,0))); a['curlRight']=f((0,a.b['curlRight']),(.17,.18),(.25,.2),(.33,.55),(.6,a.b['curlRight'])); a['ahead']=a.b['ahead']+f((0,0),(.25,.018),(.6,0))
    return a.go(lambda s,tr:reachpath(s,tr,'Right',[(0,(.15,.2,-.85)),(.13,(.12,.52,-.60)),(.24,(-.02,.88,-.26)),(.33,(-.02,.87,-.27)),(.45,(.08,.55,-.62)),(.6,(.15,.2,-.85))],[(0,0),(.10,.75),(.18,1),(.36,1),(.5,.5),(.6,0)],[(0,(.5,-.6,-.4)),(.6,(.5,-.6,-.4))]))
ARM3=('UpperArm','LowerArm','Hand')
def getarm(tr,k):
    """the arm as three turns relative to its parents"""
    g=[np.array(tr.G[k+'Shoulder'])]+[np.array(tr.G[k+b]) for b in ARM3]; return [T_(g[q])@g[q+1] for q in range(3)]
def setarm(tr,k,A,B=None,w=0.):
    """the arm from A to B by the turns of its bones: no elbow ever flips on the way"""
    for q,b in enumerate(ARM3): tr.turn(k+b,A[q] if B is None else mix(A[q],B[q],full(w,tr.n)))
    for q in ('HandProp_'+k[0],'Hand_'+k[0]): tr.G.pop(q,None); tr.Q.pop(q,None)
    if k in tr.fing: tr.fingers(k,*tr.fing[k])
def sweep(a,tr,k,ks,poles,pron=0.,wrist=0.,dev=0.):
    """wrist path from the shoulder joint in arm lengths (outward, forward, up) with elbow directions, the wrist by angles"""
    P=a.P; g=SG[k]; S=tr.at(k+'Shoulder',P.J[k+'UpperArm']); o=vkeys(a,ks,'cubic'); p=vkeys(a,poles); tr.arm_ik(k,S+np.stack([g*o[:,0],-o[:,1],o[:,2]],-1)*P.A,np.stack([g*p[:,0],-p[:,1],p[:,2]],-1),None,pron=pron,wrist=wrist,dev=dev)
def opens(a,on,off):
    """d4 stands with the left forearm before the belly: when the trunk whips round, that arm opens first and comes back last"""
    if a.P.id!='d4': return
    k='Left'; b=a.b; o=curve(a.t,[(0,0),(on,1),(off,1),(a.T,0)],kind='pchip'); a['turn'+k]=b['turn'+k]+(14-b['turn'+k])*o; a['abd'+k]=a['abd'+k]+12*o; a['elbow'+k]=a['elbow'+k]+(58-b['elbow'+k])*o
@clip('Throw',21,mask='upper',release=.34)
def throw(a):
    f=lambda *k:curve(a.t,k); b=a.b; a['az']=f((0,0),(.17,-34),(.24,-24),(.34,20),(.42,30),(.7,0)); a['ax']=f((0,0),(.17,-9),(.25,-4),(.34,14),(.43,19),(.7,0)); a['ay']=f((0,0),(.18,-7),(.34,9),(.45,6),(.7,0)); a['ty']=b['ty']; a.add('hp',f((0,0),(.17,-3),(.36,5),(.7,0))); a.add('hy',f((0,0),(.34,2),(.7,0))); a['bal']=f((0,0),(.17,-.45),(.36,.45),(.5,.3),(.7,0)); a.add('py',f((0,0),(.18,-9),(.36,9),(.7,0))); a['fpRight']=f((0,0),(.22,0),(.38,-22),(.5,-12),(.7,0)); a['freeRight']=f((0,0),(.25,0),(.38,.03),(.7,0))
    a.add('fwRight',f((0,0),(.17,-14),(.34,10),(.7,0))); a.add('upRight',f((0,0),(.2,9),(.34,10),(.7,0))); a['curlRight']=curve(a.t,[(0,.72),(.27,.66),(.34,.14),(.45,.30),(.7,b['curlRight'])],kind='pchip'); a['spreadRight']=f((0,0),(.3,0),(.36,.8),(.7,0)); a['thumbRight']=curve(a.t,[(0,.8),(.27,.7),(.34,.15),(.7,b['curlRight']*.8)],kind='pchip')
    a['flexLeft']=b['flexLeft']+f((0,0),(.18,42),(.34,8),(.45,-12),(.7,0)); a['abdLeft']=b['abdLeft']+f((0,0),(.18,14),(.36,16),(.7,0)); a['elbowLeft']=b['elbowLeft']+f((0,0),(.18,22),(.36,40),(.7,0)); wr=f((0,0),(.20,-26),(.26,-34),(.34,6),(.42,26),(.7,4)); pr=f((0,10),(.18,0),(.34,24),(.45,40),(.7,14)); w1=mj(a.t/.13); w2=mj((a.t-.46)/.24)
    opens(a,.10,.46)
    fl=f((0,2),(.09,36),(.18,96),(.25,116),(.34,88),(.42,44),(.52,20),(.7,6)); ab=f((0,24),(.09,46),(.18,76),(.25,74),(.34,34),(.42,8),(.52,6),(.7,14)); el=f((0,52),(.09,78),(.18,98),(.25,102),(.34,26),(.42,20),(.52,34),(.7,30)); tu=f((0,10),(.18,-4),(.34,8),(.45,34),(.7,16))      # an arm is thrown from the shoulder: flex swings the forearm up and over, abd brings the elbow out and to the front
    def h(s,tr):
        C=getarm(tr,'Right'); item(s,tr); A=getarm(tr,'Right'); v=mv(tr.G['UpperChest'],FWD); tr.arm_fk('Right',rot(Z,np.degrees(np.arctan2(v[:,0],-v[:,1]))),fl,ab,tu,el,pr,wr,0.); B=getarm(tr,'Right'); setarm(tr,'Right',[mix(mix(x,y,w1),z,w2) for x,y,z in zip(A,B,C)])
    return a.go(h)
@clip('Thrust',15,mask='upper')
def thrust(a):
    f=lambda *k:curve(a.t,k); a.quiet=0.; fists(a,'Left',.72); fists(a,'Right'); p=f((0,0),(.09,-.075),(.20,.27),(.26,.26),(.5,0))*a.size; a['az']=SPEAR+f((0,0),(.09,-7),(.20,25),(.27,24),(.5,0)); a['ax']=3+f((0,0),(.09,-3),(.20,14),(.27,13),(.5,0)); a.add('upLeft',3.); a.add('fwLeft',9.); a.add('hp',f((0,0),(.2,-5),(.5,0))); a.add('fwRight',f((0,0),(.2,12),(.5,0))); a['bal']=f((0,0),(.09,-.2),(.21,.35),(.5,0)); a['ahead']=a.b['ahead']+f((0,0),(.21,.05),(.5,0)); a['drop']=a.b['drop']+f((0,0),(.2,.035),(.5,0))
    l=f((0,0),(.09,1),(.20,-4),(.28,-3),(.5,0)); a['gap']=(.315+f((0,0),(.09,0),(.2,-.055),(.28,-.05),(.5,0)))*a.size; return a.go(lambda s,tr:spear(s,tr,push=p,lift=l))
@clip('Swing',18,mask='upper',hit=.30)
def swing(a):
    f=lambda *k:curve(a.t,k); b=a.b; fists(a,'Right',.8); a['az']=f((0,0),(.15,-30),(.22,-22),(.30,16),(.38,27),(.6,0)); a['ax']=f((0,0),(.15,-10),(.22,-6),(.30,17),(.38,25),(.6,0)); a['ay']=f((0,0),(.15,-6),(.31,9),(.6,0)); a.add('hp',f((0,0),(.15,2),(.33,7),(.6,0))); a['bal']=f((0,0),(.15,-.35),(.32,.4),(.6,0)); a.add('py',f((0,0),(.15,-7),(.32,8),(.6,0))); a['drop']=b['drop']+f((0,0),(.15,0),(.33,.05),(.6,0)); a.add('upRight',f((0,0),(.15,12),(.31,0),(.6,0))); a.add('fwRight',f((0,0),(.15,-8),(.31,11),(.6,0)))
    a['flexLeft']=b['flexLeft']+f((0,0),(.15,24),(.32,-14),(.6,0)); a['abdLeft']=b['abdLeft']+f((0,0),(.16,10),(.34,18),(.6,0)); a['elbowLeft']=b['elbowLeft']+f((0,0),(.16,20),(.34,34),(.6,0))
    opens(a,.09,.40)
    po=vkeys(a,[(0,(-.75,.65,-.35)),(.10,(-.75,.1,-.65)),(.16,(-.75,-.25,-.5)),(.24,(-.75,-.1,-.55)),(.30,(-.7,.25,-.65)),(.42,(-.7,.5,-.5)),(.6,(-.75,.65,-.35))]); pl=unit(vkeys(a,[(0,(1,0,0)),(.16,(1.,.12,.10)),(.32,(1.,.22,.28)),(.6,(1,0,0))])); sl=f((0,25),(.16,6),(.24,2),(.31,46),(.38,58),(.6,25)); w=curve(a.t,[(0,0),(.085,1),(.42,1),(.6,0)],kind='pchip')
    def h(s,tr):
        s.c['itilt']=2.; item(s,tr); S=tr.at('RightShoulder',s.P.J['RightUpperArm']); q=vkeys(s,[(0,(-.20,-.40,-.65)),(.085,(-.34,-.40,-.12)),(.16,(-.32,.20,.70)),(.225,(-.26,-.36,.82)),(.30,(.06,-.96,-.12)),(.37,(.28,-.80,-.62)),(.47,(.08,-.58,-.80)),(.6,(-.12,-.45,-.75))],'cubic'); hammer(tr,'Right',S+q*s.P.A,po,pl,sl,w)
    return a.go(h)
@clip('Hit',12)
def hit(a):
    f=lambda *k:curve(a.t,k,kind='pchip'); b=a.b; k_=f((0,0),(.07,1),(.12,.92),(.26,.25),(.4,0)); a['ax']=13*k_; a['az']=-11*k_; a['ay']=6*k_; a.add('hp',f((0,0),(.045,-10),(.12,15),(.25,5),(.4,0))); a.add('hy',f((0,0),(.05,9),(.14,-12),(.4,0))); a.add('hr',f((0,0),(.07,-8),(.2,3),(.4,0))); a['drop']=b['drop']+f((0,0),(.10,.055),(.17,.05),(.4,0)); a['bal']=f((0,0),(.10,.35),(.4,0)); a.add('pp',5*k_); a['ahead']=b['ahead']-.012*k_
    for i,k in enumerate(SIDES): e=.015*i; q=f((0,0),(.09+e,1),(.17+e,.85),(.3,.25),(.4,0)); a['elbow'+k]=b['elbow'+k]+min(46,110-b['elbow'+k])*q; a['flex'+k]=b['flex'+k]+(16-9*i)*q; a['up'+k]=b['up'+k]+13*q; a['fw'+k]=b['fw'+k]+6*q; a['turn'+k]=b['turn'+k]+14*q; a['curl'+k]=b['curl'+k]+.2*q; a['abd'+k]=b['abd'+k]+5*q
    return a.go()
# ---- warmth ---------------------------------------------------------------------------------------------------------------
@clip('Warm',180,True)
def warm(a):
    a.breathe(2 if a.P.id!='d4' else 3,1.); b=a.b; shift(a,[-.35,(2.1,1.2,.35),(4.6,1.1,-.35)],2.6); a['tp']=b['tp']+12; a['pp']=b['pp']+6; a['kmin']=b['kmin']+7; a['hp']=b['hp']+17; a['ahead']=.05; T=a.T; a['fyLeft'],a['fyRight']=.085,-.075; a['fpRight']=0.
    look(a,[(.7,.6,8,3),(2.9,.5,-34,-17),(3.75,.3,-26,-14),(4.4,.6,0,0)],.10,.03); r=ss((a.t-1.55)/.35)*ss((3.0-a.t)/.35); w=np.sin(2*np.pi*3.*a.t)*r; tn=a.m(0.,(3.6,.5,1.),(5.1,.5,0.)); s=a.size; bel=dict(d1=.09,d3=.04).get(a.P.id,0.)
    for i,k in enumerate(SIDES): a['curl'+k]=.16+.10*r+a.N(60+i,.02); a['spread'+k]=.5*(1-r); a['up'+k]=b['up'+k]+4; a['fw'+k]=b['fw'+k]+6; a['thumb'+k]=.12
    def h(q,tr):
        C=.5*(tr.at('LeftShoulder',q.P.J['LeftUpperArm'])+tr.at('RightShoulder',q.P.J['RightUpperArm']))
        for i,k in enumerate(SIDES):
            g=SG[k]; x=g*((.135+.012*i)*(1-r)+.022*r); y=-((.55-.03*i)*q.P.A+bel)*(1-.08*r)-g*.030*w+.012*wave(a.t/T*2,1.,.2*i); z=-(.50+.05*i)*q.P.A-.02*r+a.N(62+i,.006); W=C+np.stack([x,y,z],-1)
            H1=ypr(0,0,0)@grip(q.P,k,np.array([-g*.95,.20,.10]),np.array([-g*.10,-.38,-.92]),'HandProp_'); H2=grip(q.P,k,np.array([g*.75,-.6,.2]),np.array([.0,-.35,.93]),'HandProp_'); H3=grip(q.P,k,np.array([0,-.35,.93]),np.array([-g*1.,-.05,0]),'HandProp_'); H=mix(np.broadcast_to(H1,(q.n,3,3)),np.broadcast_to(H2,(q.n,3,3)),tn*.55); H=mix(H,np.broadcast_to(H3,(q.n,3,3)),r); tr.arm_ik(k,W,np.array([g*.8,.45,-.55]),H)
    return a.go(h)
import work,boss,arms,vault,visit
