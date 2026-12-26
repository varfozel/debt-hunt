"""Everything that is not a gait: standing, holding, reaching, throwing. A clip sets curves over time, Act builds the body from them:
feet stay where they are put, the hips go where the weight has to be (centre of mass over the feet), the legs follow by IK,
arms hang by gravity and lag, hands go to places by IK. Angles in degrees, lengths in metres scaled by the person's size."""
from core import *
import gait
_f=object.__new__(gait.Gait)
def foot(P,k,p,yaw,pitch,bend=34.): _f.P=P; return gait.Gait.foot(_f,k,p,yaw,pitch,bend)
# how each person stands. pairs = (left, right)
BASE=dict(bal=0.,ahead=.048,drop=.004,kmin=6.,py=0.,pp=1.,pr=0.,ty=0.,tp=8.,tr=0.,hy=0.,hp=4.,hr=0.,ax=0.,ay=0.,az=0.,fore=11.,neck=.5,share=((.40,.62,.45),(.32,.20,.30)),
 fx=(.0,.012),fy=(.015,-.03),fz=(0.,0.),fa=(2.,7.),fp=(0.,0.),kn=(2.,2.),up=(6.,6.),fw=(8.,8.),flex=(0.,0.),abd=(17.,17.),turn=(12.,12.),elbow=(24.,24.),pron=(14.,14.),wrist=(4.,4.),dev=(0.,0.),curl=(.44,.44),breath=1.,alive=1.)
WHO=dict(
 d1=dict(kmin=8.,fx=(.03,.045),fa=(7.,12.),tp=9.,pp=0.,fore=13.,hp=5.,abd=(21.,21.),elbow=(22.,26.),pron=(30.,30.),curl=(.5,.5),breath=1.6,alive=.8,up=(4.,4.)),
 d2=dict(kmin=5.,tp=11.,pp=-2.,fore=17.,hp=6.,fw=(12.,12.),elbow=(18.,22.),flex=(3.,1.),abd=(16.,17.),turn=(16.,14.),breath=1.1,alive=1.2),
 d3=dict(kmin=8.,fx=(.02,.026),fa=(5.,9.),tp=6.,pp=2.,fore=9.,elbow=(34.,58.),flex=(2.,-2.),abd=(19.,24.),turn=(16.,22.),pron=(16.,20.),up=(5.,5.),curl=(.46,.52),breath=1.2,alive=.9),
 d4=dict(kmin=5.,fx=(-.005,.0),fa=(-1.,3.),tp=8.,pp=3.,fore=10.,up=(11.,11.),fw=(12.,12.),flex=(8.,6.),abd=(15.,15.),turn=(44.,40.),elbow=(74.,66.),pron=(20.,24.),wrist=(8.,8.),curl=(.62,.6),breath=1.2,alive=1.15),
 col=dict(kmin=4.,fx=(.012,.02),fa=(4.,9.),tp=2.,pp=-1.,fore=7.,hp=1.,up=(1.,1.),fw=(3.,3.),abd=(21.5,16.),elbow=(20.,18.),pron=(18.,18.),curl=(.4,.4),breath=.8,alive=.55))      # col: the ledger hangs on his left hip, that arm hangs outside it
PAIR=('fx','fy','fz','fa','fp','kn','up','fw','flex','abd','turn','elbow','pron','wrist','dev','curl')
class Act:
    def __init__(s,P,frames,loop=False,sub=4):
        s.P=P; s.loop=loop; s.sub=sub; s.dt=1/(FPS*sub); s.frames=frames; s.n=frames*sub+(0 if loop else 1); s.t=np.arange(s.n)*s.dt; s.T=frames/FPS; s.seed=IDS.index(P.id)*17+3; s.size=P.height/1.87; s.after=[]
        b={**BASE,**WHO[P.id]}; s.c={}
        for k,v in b.items():
            if k in PAIR: s.c[k+'Left'],s.c[k+'Right']=v
            else: s.c[k]=v
        s.b=dict(s.c); s.c['br']=0.; s.quiet=None
    def __setitem__(s,k,v): s.c[k]=v
    def __getitem__(s,k): return s.c[k]
    def add(s,k,v): s.c[k]=s.c[k]+v
    def m(s,v0,*st): return moves(s.t,v0,*st,loop=s.loop)
    def d(s,*st): return moves(s.t,0.,*st,loop=s.loop)       # a change that starts at 0
    def N(s,i,a,lo=1,hi=5,p=.8):
        """small living noise; in a clip that plays once it fades in and out"""
        o=noise(s.n,s.seed*100+i,lo,hi,p)*a*s.c['alive']
        return o if s.loop else o*np.minimum(ss(s.t/.15),ss((s.T-s.t)/.15))
    def breathe(s,times,amp=1.,at=0.):
        """breaths per clip: in 40 %, out 60 %"""
        p=(s.t/s.T*times+at)%1; s.c['br']=np.where(p<.4,mj(p/.4),1-mj((p-.4)/.6))*amp*s.c['breath']
    def feet(s):
        c=s.c; o={}; s.stand={}
        for k in SIDES:
            g=SG[k]; J=s.P.J[k+'Foot']; p=np.stack([full(J[0]+g*np.asarray(c['fx'+k]),s.n),full(J[1]-np.asarray(c['fy'+k]),s.n),full(J[2]+np.asarray(c['fz'+k]),s.n)],-1); yaw=full(g*np.asarray(c['fa'+k]),s.n); pit=full(c['fp'+k],s.n); o[k]=foot(s.P,k,p,yaw,pit)+(yaw+s.P.sole[k]['yaw'],); s.stand[k]=p
        return o
    def go(s,hands=None,its=6):
        c=s.c; P=s.P; n=s.n; tr=Track(P,n); s.tr=tr; F=s.feet(); root=np.zeros((n,3)); br=c['br']; al=s.quiet if s.quiet is not None else 1.
        mid=.5*(s.stand['Left']+s.stand['Right']); half=.5*(s.stand['Left']-s.stand['Right']); W=mid+half*np.asarray(c['bal'])[...,None] if np.ndim(c['bal']) else mid+half*c['bal']; want=W[:,:2].copy(); want[:,1]-=c['ahead']; want[:,0]+=c.get('cx',0.); want[:,0]+=s.N(1,.0035,1,6)*al; want[:,1]+=s.N(2,.005,1,6)*al
        G=ypr(c['py']+s.N(3,.5)*al,c['pp']+.5*br,c['pr']+s.N(4,.25)*al)
        for it in range(its):
            z=[]
            for k in SIDES:
                A=F[k][0]; h=root[:,:2]+P.J['Hips'][:2]+mv(G,P.J[k+'UpperLeg']-P.J['Hips'])[:,:2]; q=P.leg[k].dist(np.asarray(c['kmin']))**2-((h-A[:,:2])**2).sum(1); z.append(A[:,2]+np.sqrt(np.maximum(q,.01))-mv(G,P.J[k+'UpperLeg']-P.J['Hips'])[:,2]-P.J['Hips'][2]+(np.asarray(c.get('free'+k,0.))))      # free: this leg does not carry, it may leave the ground
            zz=smooth(np.minimum(*z),s.dt,.03,s.loop)-c['drop']
            if 'z' in c: zz=np.minimum(zz,c['z']) if c.get('zmax',True) else full(c['z'],n)
            root[:,2]=zz; tr.hips(root,G); s.upper(tr,al)
            if hands: hands(s,tr)
            for k in SIDES:
                A,Gf,Gt,yaw=F[k]; tr.leg_ik(k,A,mv(rot(Z,yaw*.75+SG[k]*np.asarray(c['kn'+k])+.25*c['py']),FWD)); tr.put(k+'Foot',Gf); tr.put(k+'Toes',Gt)
            com=tr.com(); e=want-com[:,:2]; s.err=np.abs(e).max()
            if it<its-1: root[:,:2]+=smooth(e,s.dt,.02,s.loop)
        for f in s.after: f(s,tr)
        gait.loose(tr,s.dt,s.loop); return tr
    def upper(s,tr,al):
        c=s.c; br=c['br']; n=s.n; T=ypr(c['ty']+s.N(5,.6)*al,c['tp']-1.5*br+s.N(6,.5)*al,c['tr']+s.N(7,.35)*al); act=ypr(c['az'],c['ax'],c['ay']) if any(np.ndim(c[q]) or c[q] for q in('ax','ay','az')) else None; tr.torso(T,c['share'],act); tr.head(ypr(c['hy']+s.N(8,1.0)*al,c['hp']+.25*br+s.N(9,.8)*al,c['hr']+s.N(10,.7)*al),c['neck'],c['fore']-.8*br)
        ry=full(c['ty']+np.asarray(c['az'])*.9,n); ly=spring(ry,s.dt,1.7,.55,s.loop) if n>8 else ry
        for i,k in enumerate(SIDES):
            tr.clavicle(k,c['up'+k]+2.2*br,c['fw'+k]-.8*br); ref=rot(Z,ly); tr.arm_fk(k,ref,c['flex'+k]+s.N(20+i,.9)*al,c['abd'+k]+1.2*br+s.N(22+i,.5)*al,c['turn'+k]+s.N(24+i,1.2)*al,c['elbow'+k]+s.N(26+i,1.3)*al,c['pron'+k],c['wrist'+k]+s.N(28+i,1.2)*al,c['dev'+k])
            cu=c['curl'+k]; tr.fingers(k,cu if isinstance(cu,(list,tuple)) else [cu*.86,cu,cu*1.06,cu*1.1],c.get('spread'+k,0.),c.get('thumb'+k))
# ---- hands ----------------------------------------------------------------------------------------------------------------
def chestpoint(tr,x): return tr.at('UpperChest',x)
def wrist_cost(P,k,G2,h):
    M=T_(G2)@h; d2=P.arm[k].d2; tw=twist_about(M,d2); sw=log(T_(rot(d2,tw))@M) if M.ndim==2 else log(np.einsum('nij,njk->nik',M,T_(rot(d2,tw)))); return np.linalg.norm(sw,axis=-1),tw
def hold(tr,k,p,along,pole,sock='Hand_',roll=None,w=1.,it=5):
    """puts the socket of the fist at p with its axis `along` (n,3); the turn about that axis is the one that is easiest for the wrist.
    w: 0 leaves the arm where it is, 1 = there. Returns the turn used (give it back as roll to keep a grip)"""
    P=tr.P; n=tr.n; p=np.broadcast_to(p,(n,3)); a=unit(np.broadcast_to(along,(n,3))); pole=np.broadcast_to(pole,(n,3)); off=P.J[sock+k[0]]-P.J[k+'Hand']; S=tr.at(k+'Shoulder',P.J[k+'UpperArm']); c=P.arm[k]; W0,H0,E0=tr.Q[k+'Hand'].copy(),np.array(tr.G[k+'Hand']),tr.Q[k+'LowerArm'].copy()
    def back(E,W): b=E-W; return unit(b-a*(b*a).sum(-1,keepdims=True))
    E=S+[0,.08,-.3]; W=p; b=back(E,W); H=grip(P,k,a,b,sock)
    for q in range(it):
        W=p-mv(H,off); E,G1,G2,_,o=c.solve(S,W,pole,.997); b=back(E,W)
        if roll is None and q<it-1:
            best=None
            for r in np.arange(-180,180,10.):
                h=grip(P,k,a,mv(rot(a,r),b),sock); s_,t_=wrist_cost(P,k,G2,h); co=(s_+.22*np.maximum(np.abs(t_)-50,0)*2+.05*np.abs(t_)).mean()
                if best is None or co<best[0]: best=(co,r)
            r=best[1]
        elif roll is not None: r=roll
        H=grip(P,k,a,mv(rot(a,r),b),sock)
    W=p-mv(H,off); tr.over=np.maximum(o,0).max()
    if np.ndim(w) or w<1:
        w=full(w,n); mid0=.5*(S+W0); po=unit(mix_dir(E0-mid0,pole,w)); H=mix(H0,H,w); W=W0+(W-W0)*w[:,None]; tr.arm_ik(k,W,po,H)
    else: tr.arm_ik(k,W,pole,H)
    return r
def mix_dir(a,b,w): return unit(a)*(1-w[:,None])+unit(b)*w[:,None]
grip=gait.grip
def place(tr,k,W,pole,hand=None,w=1.,**kw):
    """wrist to W with weight w over whatever the arm did before; hand: world rotation, None = keep the wrist relaxed"""
    P=tr.P; n=tr.n; W=np.broadcast_to(W,(n,3)); pole=np.broadcast_to(pole,(n,3)); w=full(w,n); W0,H0,E0,S=tr.Q[k+'Hand'].copy(),np.array(tr.G[k+'Hand']),tr.Q[k+'LowerArm'].copy(),tr.Q[k+'UpperArm'].copy(); rel=T_(tr.G[k+'LowerArm'])@H0
    po=mix_dir(E0-.5*(S+W0),pole,w); Wm=W0+(W-W0)*w[:,None]
    if hand is None: tr.arm_ik(k,Wm,po,None,**kw)
    else: tr.arm_ik(k,Wm,po,mix(H0,np.broadcast_to(hand,(n,3,3)),w))
_part={}
def part(P,k,kind):
    """some vertices of a hand or a boot of the preview body"""
    if (P.id,k,kind) not in _part:
        z=mannequin(P.id); W=z['W']; q=(lambda n:n in(k+'Foot',k+'Toes')) if kind=='Foot' else (lambda n:n.startswith(k) and any(x in n for x in('Hand',)+FING)); i=np.where(W[:,[q(n) for n in NAMES]].sum(1)>.9)[0][::3]; _part[P.id,k,kind]=dict(V=z['V'][i],W=W[i])
    return _part[P.id,k,kind]
def unsink(tr,dt,kinds=('Foot','Hand'),tol=.002,s=.035):
    """lifts a hand or a boot that dips under the ground just as much as it needs, softly; knee and elbow follow, nothing else changes"""
    from scipy.ndimage import maximum_filter1d
    from mix import under
    P=tr.P; tr.finish(); o=0.
    for kind in kinds:
        for k in SIDES:
            z=skin(tr,part(P,k,kind))[...,2].min(1); d=np.maximum(-tol-z,0)
            if d.max()<=0: continue
            up=smooth(maximum_filter1d(d,2*int(round(s/dt))+1,mode='nearest'),dt,s*.8,False); o=max(o,up.max()); a,b,e=(k+'UpperLeg',k+'LowerLeg',k+'Foot') if kind=='Foot' else (k+'UpperArm',k+'LowerArm',k+'Hand'); c=P.leg[k] if kind=='Foot' else P.arm[k]; below=under(e)[1:]; L={q:T_(tr.G[PAR[q]])@tr.G[q] for q in below}; Ga,Gb,Ge=[np.array(tr.G[q]) for q in(a,b,e)]; S=tr.Q[a]; W0=np.array(tr.Q[e]); pole=np.cross(unit(W0-S),mv(Ga,c.h)); _,A1,A2,_,_=c.solve(S,W0,pole,.9995); _,B1,B2,_,_=c.solve(S,W0+up[:,None]*Z,pole,.9995); tr.put(a,B1@T_(A1)@Ga); tr.put(b,B2@T_(A2)@Gb); tr.put(e,Ge)
            for q in below: tr.turn(q,L[q])
    return o
_NEXT=dict(LeftUpperLeg='LeftLowerLeg',LeftLowerLeg='LeftFoot',RightUpperLeg='RightLowerLeg',RightLowerLeg='RightFoot',Hips='Spine',Spine='Chest',Chest='UpperChest',UpperChest='Neck',Neck='Head')
def apart(tr,dt,step=.03,s=.05,its=6,loop=False):
    """pushes a hand that has sunk into the trunk or a leg out of it, sideways from the bone it touches, softly in time; the shoulder stays, the elbow follows. Returns the largest move"""
    import check
    from scipy.spatial import cKDTree
    from scipy.ndimage import maximum_filter1d
    from mix import under
    P=tr.P; z=check.man(P.id); tr.finish(); most={k:np.zeros((tr.n,3)) for k in SIDES}
    for it in range(its):
        V=skin(tr,z); D={k:np.zeros((tr.n,3)) for k in SIDES}
        for j in range(tr.n):
            N=check.normals(V[j],z['T']); b=z['trunk']; t=cKDTree(V[j][b])
            for k in SIDES:
                a=z['hand'][k]; d,i=t.query(V[j][a],k=1); q=b[i]; e=V[j][a]-V[j][q]; ins=((e*N[q]).sum(1)<-.7*d)&(d<.14)
                if ins.sum()<2: continue
                w=np.where(ins,d,0); c=(V[j][a]*w[:,None]).sum(0)/w.sum(); o=NAMES[np.bincount(z['W'][q[ins]].argmax(1),minlength=len(NAMES)).argmax()]; A=tr.Q[o][j]; B=tr.Q[_NEXT[o]][j] if o in _NEXT else A+tr.G[o][j]@np.array([0,0,.2]); u=B-A; x=A+u*np.clip((c-A)@u/(u@u),0,1); D[k][j]=unit(c-x)*min(w.max()+.01,step)
        go=False
        for k in SIDES:
            m=np.linalg.norm(D[k],axis=1)
            if m.max()<=0: continue
            go=True; r=int(round(s/dt)); M=smooth(maximum_filter1d(m,2*r+1,mode='wrap' if loop else 'nearest'),dt,s*.7,loop); u=unit(smooth(D[k],dt,s,loop)+1e-9); move=u*M[:,None]; most[k]+=move; S=tr.Q[k+'UpperArm']; W0=np.array(tr.Q[k+'Hand']); c=P.arm[k]; Ga,Gb,Ge=[np.array(tr.G[k+x]) for x in('UpperArm','LowerArm','Hand')]; below=under(k+'Hand')[1:]; L={x:T_(tr.G[PAR[x]])@tr.G[x] for x in below}; pole=np.cross(unit(W0-S),mv(Ga,c.h)); _,A1,A2,_,_=c.solve(S,W0,pole,.9995); _,B1,B2,_,_=c.solve(S,W0+move,pole,.9995); tr.put(k+'UpperArm',B1@T_(A1)@Ga); tr.put(k+'LowerArm',B2@T_(A2)@Gb); tr.put(k+'Hand',Ge)
            for x in below: tr.turn(x,L[x])
        if not go: break
    return max(np.linalg.norm(v,axis=1).max() for v in most.values())
# ---- clips ----------------------------------------------------------------------------------------------------------------
CLIPS={}
def clip(name,frames,loop=False,mask='full',**meta):
    def d(f): CLIPS[name]=dict(f=f,frames=frames,loop=loop,mask=mask,meta=meta); return f
    return d
def build(name,who):
    q=CLIPS[name]; P=Person(who); fr=q['frames'][who] if isinstance(q['frames'],dict) else q['frames']; a=Act(P,fr,q['loop']); tr=q['f'](a); tr=tr if getattr(a,'raw',False) else pick(tr,np.arange(0,a.n,a.sub)); N=fr; flat=q['meta'].get('feet',True)
    meta=dict(loop=q['loop'],mask=q['mask'],speed=0.,dir=0.); meta.update({k:v for k,v in q['meta'].items() if k!='feet'}); meta.update({k:v for k,v in getattr(a,'meta',{}).items()})
    if flat and 'contactL' not in meta: meta.update(contactL=[[0,N-1 if q['loop'] else N]],contactR=[[0,N-1 if q['loop'] else N]])
    return a,tr,meta

def look(a,seq,follow=.24,hip=.07):
    """turns of the head: (time, how long, yaw, pitch). The chest follows late and less, the head nods a little on the way"""
    y0,p0=a['hy'],a['hp']; y=np.zeros(a.n); p=np.zeros(a.n); cy=cp=0.
    for t,d,yy,pp in seq: x=mj((a.t-t)/d); y+=(yy-cy)*x; p+=(pp-cp)*x+min(abs(yy-cy)*.07,3.)*np.sin(np.pi*np.clip((a.t-t)/d,0,1))**2; cy,cp=yy,pp
    if a.loop: assert abs(cy)<1e-6 and abs(cp)<1e-6,'the look must return'
    a['hy']=y0+y; a['hp']=p0+p; a.add('hr',-.10*y); f=spring(y,a.dt,.85,.95,a.loop); a.add('ty',follow*f); a.add('py',hip*f)
def shift(a,seq,roll=3.2):
    """weight from foot to foot: (time, how long, -1 right .. +1 left). Hip of the free leg sinks, shoulders answer"""
    b=a.m(seq[0],*seq[1:]); a['bal']=b; e=spring(b,a.dt,1.3,.8,a.loop); a.add('pr',-roll*e); a.add('tr',.55*roll*e); a.add('hr',-.2*roll*e); a.add('py',-1.6*e)

@clip('Idle',150,True)
def idle(a):
    w=a.P.id; T=a.T
    if w=='d1':      # stands on his right leg, breathes hard, turns slowly as one piece
        a.breathe(2); shift(a,[-.52,(1.5,1.35,.42),(3.75,1.2,-.52)],3.); look(a,[(.35,.75,24,3),(1.55,.3,29,1),(2.6,.95,-20,5),(4.05,.7,0,0)],.32,.12); a.add('elbowRight',a.d((1.2,.8,7.),(3.4,1.,0.))); a.add('curlLeft',a.d((2.2,.5,.14),(3.2,.7,0.)))
    if w=='d2':      # cannot stand still: quick looks, shoulders pulled up, hands open and close
        a.breathe(2,at=.2); shift(a,[.5,(.55,.8,-.46),(3.2,.85,.5)],3.6); look(a,[(.25,.42,-34,2),(1.25,.26,-26,6),(1.95,.55,30,-2),(3.0,.25,37,1),(4.1,.55,0,0)],.20,.06); a.add('upLeft',a.d((2.7,.4,5.),(3.5,.8,0.))); a.add('upRight',a.d((2.75,.4,5.),(3.5,.8,0.))); a.add('curlRight',a.d((.9,.3,.2),(1.7,.5,0.))); a.add('elbowLeft',a.d((2.5,.5,9.),(3.7,.8,0.))); a.add('elbowRight',a.d((2.6,.5,6.),(3.8,.8,0.)))
    if w=='d3':      # square and firm, chin down, hand near the satchel; listens
        a.breathe(2,at=.1); shift(a,[-.32,(2.0,1.1,.30),(4.0,.95,-.32)],2.4); look(a,[(.55,.55,22,4),(1.9,.6,-28,1),(2.75,.3,-33,3),(3.9,.7,0,0)],.28,.10); a.add('hr',a.d((1.0,.4,5.),(1.85,.5,0.))); a.add('elbowRight',a.d((1.1,.5,8.),(2.4,.8,0.)))
    if w=='d4':      # cold: weight on one leg, arms close, a shiver, looks over the shoulder
        a.breathe(2,at=.35); shift(a,[.60,(1.75,.95,-.40),(3.7,.95,.60)],4.); look(a,[(.45,.45,-38,1),(1.3,.28,-46,-1),(2.1,.6,18,7),(3.4,.7,0,0)],.26,.08)
        e=ss((a.t-2.75)/.12)*ss((3.45-a.t)/.35); q=e*np.sin(2*np.pi*9.5*a.t); a.add('ty',.9*q); a.add('upLeft',6*spring(e,a.dt,3.,.7)+.8*q); a.add('upRight',6*spring(e,a.dt,3.,.7)-.8*q); a.add('elbowLeft',4*e+1.2*q); a.add('elbowRight',5*e-1.2*q); a.add('hy',-.6*q)
    if w=='col': return a_col_idle(a)
    return a.go()
def a_col_idle(a):
    a.breathe(2); shift(a,[-.45,(1.6,1.6,.2),(3.6,1.3,-.45)],2.2); look(a,[(.6,.8,12,2),(2.7,.9,-9,0),(4.1,.8,0,0)],.15,.04); return a.go()

ROOM=dict(d1=(.055,.055),d2=(-.01,-.01),d3=(.03,.035),d4=(.0,.0),col=(.0,.0))      # how far outside the shoulder joint a held thing must stay to clear belly and coat
def torch(a,tr,down=0.,**kw):
    """flashlight in the left fist: in front of the lower ribs, beam forward"""
    s=a.size; S=tr.at('LeftShoulder',a.P.J['LeftUpperArm']); y=a.c.get('beam',0.); p=S+np.stack([full(ROOM[a.P.id][0],a.n),full(-.315*s+a.c.get('px',0.),a.n),full(-.43*s+a.c.get('pz',0.),a.n)],-1); al=mv(rot(Z,y),np.array([0,-1,0.])); al=mv(rot(np.cross(al,Z),-np.asarray(a.c.get('tilt',down))),al)
    a.roll=hold(tr,'Left',p,al,np.array([.75,.55,-.45]),roll=getattr(a,'roll',None)); return p,al
@clip('HoldLight',90,True,mask='leftarm')
def holdlight(a):
    a.breathe(1,.8); a['curlLeft']=.74; a['thumbLeft']=.80; a['fwLeft']=a['fwLeft']+3; a['beam']=a.N(40,1.6,1,3); a['tilt']=1.+a.N(41,.9,1,4); a['px']=a.N(42,.004,1,4); a['pz']=.006*a['br']+a.N(43,.003,1,5); return a.go(lambda s,tr:torch(s,tr))

def item(a,tr,k='Right',w=1.):
    """a lamp, a can, a box with a handle in the right fist, forward axis level"""
    s=a.size; g=SG[k]; S=tr.at(k+'Shoulder',a.P.J[k+'UpperArm']); p=S+np.stack([full(g*(ROOM[a.P.id][1]+.02),a.n),full(-.245*s+a.c.get('ix',0.),a.n),full(-.515*s+a.c.get('iz',0.),a.n)],-1); al=mv(rot(Z,a.c.get('iyaw',0.)),np.array([0,-1,0.])); al=mv(rot(np.cross(al,Z),-np.asarray(a.c.get('itilt',2.))),al)
    a.roll2=hold(tr,k,p,al,np.array([g*.75,.65,-.35]),roll=getattr(a,'roll2',None),w=w); return p,al
@clip('HoldItem',90,True,mask='rightarm')
def holditem(a):
    a.breathe(1,.8); a['curlRight']=.76; a['thumbRight']=.82; a['iyaw']=a.N(44,1.6,1,3); a['itilt']=2.+a.N(45,1.,1,4); a['ix']=a.N(46,.004,1,4); a['iz']=-.004*wave(a.t/a.T*2,1.,.1)+a.N(47,.003,1,5); a['trRight']=0.; return a.go(lambda s,tr:item(s,tr))
