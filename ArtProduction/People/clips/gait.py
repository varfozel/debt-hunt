"""Locomotion: one generator for walking, running, sneaking, pulling, backing away and side steps.
What is fixed: the planted foot stands still on ground that moves at the game's speed and rolls over heel, ball and toes.
What is physics: the centre of mass moves as the ground forces of the steps push it (vertical, sideways, fore and aft); the hips
are placed so that the whole body, swinging limbs included, obeys that path. What is shaped: swing legs, turns of pelvis and chest,
arms, head; numbers start from published gait data. What is found by a solver: hip height, foot placement, heel-off, push-off, so
that knees and ankles bend as much as wanted for every leg length."""
from core import *
from scipy.optimize import least_squares
SUB=8; DT=1/(FPS*SUB)
DEF=dict(
 speed=4.,dir=0.,strides=4,frames=84,duty=.385,asym=0.,dutyd=0.,                       # dir: where the body goes, degrees to the left of where it looks
 width=.05,toe=11.,toed=0.,kneeout=0.,cross=0.,                                        # half distance between the ankle lines, toe-out
 kic=18.,kto=24.,dors=16.,plant=-14.,                                                  # wanted knee bend at contact and toe-off, ankle bend: most up in stance, at toe-off
 ic=13.,flat=.20,mid=0.,pw=2.,                                                         # foot pitch at contact (+ heel first, - ball first), when it is flat, pitch while standing
 grf=(1.,.10,0.),bounce=1.,sway=1.,surge=1.,fore=0.,
 k=((.28,70.),(.46,88.),(.63,80.),(.79,54.),(.92,28.)),a=((.24,-9.),(.52,27.),(.73,42.),(.88,38.)),f=((.25,-10.),(.60,2.)),circ=2.,land=(.5,.65),clear=.030,toeup=6.,
 pyaw=(6.,-.05),ppitch=(6.,1.3,.10),proll=(4.,.15),pface=0.,
 tyaw=(6.5,.02),tpitch=(9.,1.5,.10),troll=(2.2,.18),tface=0.,share=((.45,.62,.70),(.28,.20,.18)),
 gaze=(4.,1.),hyaw=.15,hroll=.3,fore_neck=5.,hface=0.,
 shrug=(5.,6.),jolt=1.,
 flex=(-6.,25.),flexd=(0.,0.),lag=.03,skew=.25,abd=(15.,3.),abdd=(0.,0.),turn=(9.,9.),elbow=(62.,15.),elag=.09,elbowd=(0.,0.),pron=(8.,10.),wrist=(4.,8.),dev=0.,curl=.42,
 life=1.,seed=1,
 arms='swing',hipoff=0.,follow=.6,shaftx=.285,beside=0.)
def sp(x,w): x=np.asarray(x,float); return w*np.logaddexp(0,x/w)      # soft max(0,x)

class Gait:
    def __init__(s,P,**c):
        s.P=P; s.c={**DEF,**c}; c=s.c; s.sol=None
    # -- timing, forces and the path of the centre of mass
    def plan(s,K,frames,life):
        c=s.c; s.n=n=int(round(frames*SUB)); s.K=K; s.T=T=n*DT/K; s.ph=np.arange(n)*DT/T; r=np.random.default_rng(c['seed']); d=np.radians(c['dir']); s.et=np.array([np.sin(d),-np.cos(d),0]); h=np.radians(c['pface']); hl=np.array([np.cos(h),np.sin(h),0]); e=hl-s.et*(hl@s.et); s.el=unit(e); s.kd=float(np.cos(d-h))
        s.steps={}; F=np.zeros(n); s.force={}; even=np.zeros(n)
        for k in SIDES:
            g=SG[k]; o=[]; f=np.zeros(n)
            for j in range(K):
                q=r.normal(size=5)*life; a=int(round((j+(0 if g>0 else .5+c['asym'])+.004*q[0])*T/DT)); m=int(round((c['duty']+g*c['dutyd']+.004*q[1])*T/DT)); w=np.arange(m+1)/m; sh=sum(b*np.sin((i+1)*np.pi*w) for i,b in enumerate(c['grf'])); f[(a+np.arange(m+1))%n]+=np.maximum(sh,0); a_=int(round((j+(0 if g>0 else .5+c['asym']))*T/DT)); m_=int(round((c['duty']+g*c['dutyd'])*T/DT)); w=np.arange(m_+1)/m_; even[(a_+np.arange(m_+1))%n]+=np.maximum(sum(b*np.sin((i+1)*np.pi*w) for i,b in enumerate(c['grf'])),0)
                o.append(dict(i0=a,m=m,dl=.008*q[2],dw=.007*q[3],dy=1.6*q[4]))
            s.steps[k]=o; s.force[k]=f; F+=f
        q=n/F.sum(); s.F=F*q; s.force={k:v*q for k,v in s.force.items()}; s.az=s.F-1; s.path=np.zeros((n,3)); s.path[:,2]=integrate2(GRAV*(even*n/even.sum()-1),DT)*c['bounce']
    def flow(s,root):
        """sideways and fore-aft path: an inverted pendulum pushed by the feet that carry"""
        c=s.c; h=s.P.hipz*1.08; w2=GRAV/h; p=np.zeros((s.n,2))
        for k in SIDES:
            f=s.force[k]; x=s.cop[k]; p[:,0]+=f*(x@s.el); p[:,1]+=f*(x@s.et)
        cm=np.array([0,c['fore']-.02,0]); q=np.zeros((s.n,2)); base=np.array([cm@s.el,cm@s.et]); w=2*np.pi*np.fft.fftfreq(s.n,DT); kf=(-1/(w*w+w2))[:,None]
        for _ in range(6): a=w2*(s.F[:,None]*(q+base)-p); a=a-w2*q; q=np.real(np.fft.ifft(np.fft.fft(a-a.mean(0),axis=0)*kf,axis=0))
        s.path[:,:2]=q[:,:1]*s.el[:2]*c['sway']+q[:,1:]*s.et[:2]*c['surge']
    # -- the planted foot
    def rock(s,w,ho,to):
        """pitch of the sole over the stance, + toes up"""
        c=s.c; x=c['ic']; f=np.clip(w/c['flat'],0,1); p=(x-c['mid'])*(1-f)**2*(1+.6*f)+c['mid']; u=np.clip((w-ho)/(1-ho),0,1); return p+(to-c['mid'])*u**c['pw']
    def foot(s,k,p,yaw,pitch,bend=34.):
        """ankle, foot and toe rotation for a sole that stands flat at p (its ankle point) and is tipped by pitch about heel, ball or toe tip"""
        P=s.P; o=P.sole[k]; J=P.J; A,B=J[k+'Foot'],J[k+'Toes']; R=rot(Z,yaw); up=np.maximum(pitch,0); dn=np.maximum(-pitch,0); zt=sp(dn-bend,3.)-sp(-bend,3.); zt=np.minimum(zt,dn); Gt=R@rot(o['lat'],zt-up); G=R@rot(o['lat'],dn-up)
        h=p+mv(R,o['heel']-A)+mv(G,A-o['heel']); t=p+mv(R,o['toe']-A)+mv(Gt,B-o['toe'])+mv(G,A-B); return np.where((pitch>0)[:,None],h,t),G,Gt
    def coords(s,k,H,A):
        """leg as thigh angle (+ along the way), knee bend, sideways angle"""
        c=s.P.leg[k]; d=A-H; f,l,v=d@s.et,d@s.el,-d[...,2]; r=np.linalg.norm(d,axis=-1); b=c.bend_at(np.minimum(r,c.len*.9995)); return np.stack([np.degrees(np.arctan2(f,v))+s.kd*c.gamma(b),b,np.degrees(np.arctan2(l,np.hypot(f,v)))],-1)
    def ankle(s,k,H,q):
        c=s.P.leg[k]; r=c.dist(q[...,1])[...,None]; f=np.radians(q[...,0]-s.kd*c.gamma(q[...,1]))[...,None]; l=np.radians(q[...,2])[...,None]; return H+r*(np.cos(l)*(np.sin(f)*s.et-np.cos(f)*Z)+np.sin(l)*s.el)
    def legs(s,tr,sol,lift=0.):
        c=s.c; P=s.P; n=s.n; hh,mm,ho,to=sol; v=c['speed']*s.et; out={}; s.cop={}; s.on={}; rm=tr.root.mean(0); yp=s.pel[0]; s.m={}
        for k in SIDES:
            g=SG[k]; H=tr.at('Hips',P.J[k+'UpperLeg']); J=P.J[k+'Foot']; hc=.5*(P.J['LeftUpperLeg']+P.J['RightUpperLeg'])+rm; ch=P.leg[k]; rest=P.sole[k]['yaw']; q=np.zeros((n,3)); rho=np.zeros((n,3)); toe=np.zeros(n); ky=np.zeros(n); on=np.zeros(n,bool); cop=np.zeros((n,3)); st=[]
            fy=c['pface']+(c['toe']+g*c['toed'])*g      # direction of the foot on the ground, degrees to the left
            for j,x in enumerate(s.steps[k]):
                i=np.arange(x['i0']-3,x['i0']+x['m']+1); ii=i%n; w=(i-x['i0'])/x['m']; D=x['m']*DT; a0=c['speed']*D/2+mm+x['dl']+c['hipoff']*(mv(rot(Z,c['pface']),P.J[k+'UpperLeg']-P.J['Hips'])@s.et); lat=c['width']+x['dw']; p=np.zeros((len(i),3)); tm=(i-x['i0'])*DT; p+=(a0-c['speed']*tm)[:,None]*s.et+g*lat*s.el; p[:,:2]+=hc[:2]
                p[:,2]=J[2]; yaw=fy+x['dy']-rest; pit=s.rock(np.clip(w,0,1),ho,to); A,G,Gt=s.foot(k,p,yaw,pit); Hh=H[ii]; kk=.5*(fy+x['dy'])+.5*yp[ii]+c['kneeout']*g; pole=mv(rot(Z,kk),FWD); K_,G1,G2,b,o=ch.solve(Hh,A,pole); qq=s.coords(k,Hh,A); rr=log(T_(G2)@G); tt=(T_(G)@Gt); ta=log(tt)@P.sole[k]['lat']
                st.append(dict(i=i,q=qq,rho=rr,toe=ta,ky=kk,A=A,G=G,H=Hh,over=o,pit=pit,b=b)); f=i>=x['i0']; q[ii[f]]=qq[f]; rho[ii[f]]=rr[f]; toe[ii[f]]=ta[f]; ky[ii[f]]=kk[f]; on[ii[f]]=True
                so=P.sole[k]; e=np.clip(1.15*w,0,1); R=rot(Z,yaw); hp,tp=mv(R,so['heel']-J),mv(R,so['ball']-J); cop[ii[f]]=(p+hp+(tp-hp)*e[:,None])[f]
            s.air=getattr(s,'air',{}); s.air[k]=[]
            for j,x in enumerate(st):
                y=st[(j+1)%s.K]; e=y['i'][3]+(n if j+1==s.K else 0); b=x['i'][-1]; i=np.arange(b,e+1); ii=i%n; TS=(e-b)*DT; u=(i-b)*DT; r0=lambda z:(1.5*z[-1]-2*z[-2]+.5*z[-3])/DT
                q0,q1=x['q'][-1],y['q'][3]; d0=r0(x['q']); vg=-v+s.et*c['land'][0]-Z*c['land'][1]; hv=(H[(e)%n]-H[(e-1)%n])/DT; qa=s.coords(k,y['H'][3]-hv*DT,y['A'][3]-vg*DT); d1=(q1-qa)/DT
                def line(v0,v1,s0,s1,ks): a=np.array([0]+[z[0] for z in ks]+[1.])*TS; return CubicSpline(a,[v0]+[z[1] for z in ks]+[v1],bc_type=((1,s0),(1,s1)))(u)
                bump=np.sin(np.pi*np.clip(u/TS,0,1))**2; al=line(q0[0],q1[0],d0[0],d1[0],c['a']); kn=line(q0[1],q1[1],d0[1],d1[1],c['k']); la=line(q0[2],q1[2],d0[2],d1[2],())+g*c['circ']*bump
                q[ii]=np.stack([al,np.maximum(kn,3.),la],-1); f0,f1=x['rho'][-1],y['rho'][3]; g0=r0(x['rho']); R=np.stack([line(f0[0],f1[0],g0[0]*c['follow'],0.,[(z,-w_) for z,w_ in c['f']]),line(f0[1],f1[1],g0[1]*.3,0.,()),line(f0[2],f1[2],g0[2]*.3,0.,())],-1); rho[ii]=R
                t0,t1=x['toe'][-1],y['toe'][3]; toe[ii]=t0*(1-ss(u/TS/.42))+t1*ss((u/TS-.62)/.38)-c['toeup']*np.sin(np.pi*np.clip(u/TS,0,1))**2; ky[ii]=x['ky'][-1]+(y['ky'][3]-x['ky'][-1])*ss(u/TS); s.air[k].append((ii,u/TS))
            A=s.ankle(k,H,q); pole=mv(rot(Z,ky),FWD); lat=P.sole[k]['lat']
            for it in range(3 if lift else 1):
                K_,G1,G2,b,o=ch.solve(H,A,pole); G=G2@exp(rho); Gt=G@rot(lat,toe)
                if not lift or it==2: break
                B=A+mv(G,P.J[k+'Toes']-J); so=P.sole[k]; low=np.min([(A+mv(G,so['heel']-J))[:,2],(A+mv(G,so['ball']-J))[:,2],(B+mv(Gt,so['toe']-P.J[k+'Toes']))[:,2]],0); d=np.zeros(n); wd=np.zeros(n)
                for i,u in s.air[k]: d[i]=np.maximum(c['clear']*ss(u/.35)*ss((1-u)/.16)+.002*np.sin(np.pi*u)-low[i],0); wd[i]=np.minimum(1,np.sin(np.pi*u)*3)
                w_=int(.035/DT); d=np.max([np.roll(d,j) for j in range(-w_,w_+1,2)],0); A=A+(smooth(d,DT,.022)*wd)[:,None]*Z; s.up=max(getattr(s,'up',0),d.max())
            tr.put(k+'UpperLeg',G1); tr.put(k+'LowerLeg',G2); tr.put(k+'Foot',G); tr.put(k+'Toes',Gt); s.cop[k]=cop; s.on[k]=on
            f=[z for z in st]; s.m[k]=dict(kic=np.mean([z['b'][3] for z in f]),kto=np.mean([z['b'][-1] for z in f]),dors=np.mean([(-z['rho'][:,0]).max() for z in f]),plant=np.mean([-z['rho'][-1,0] for z in f]),over=max(z['over'].max() for z in f)); s.q=getattr(s,'q',{}); s.q[k]=q; s.rho=getattr(s,'rho',{}); s.rho[k]=rho
    # -- the body above the legs
    def curves(s,life):
        c=s.c; ph=s.ph; n=s.n; K=s.K; N=lambda i,a,lo=1,hi=7:(noise(n,c['seed']*100+i,lo,hi,.8)*a*life if K>1 else np.zeros(n)); s.N=N; ac=spring(s.az*c['bounce'],DT,3.4,.38)*c['jolt']; s.ac=ac; s.ac2=spring(ac,DT,4.,.5)
        s.pel=(c['pface']-wave(ph,*c['pyaw'])+N(1,.7),c['ppitch'][0]+wave(2*ph,c['ppitch'][1],2*c['ppitch'][2])+N(2,.4),-wave(ph,*c['proll'])+N(3,.4))
        s.tho=(c['tface']+wave(ph,*c['tyaw'])+N(4,1.1),c['tpitch'][0]+wave(2*ph,c['tpitch'][1],2*c['tpitch'][2])+1.3*ac+N(5,.8),wave(ph,*c['troll'])+N(6,.7))
        s.hea=(c['hface']+(s.tho[0]-c['tface'])*c['hyaw']+N(7,3.),c['gaze'][0]+c['gaze'][1]*s.ac2+N(8,1.6),s.tho[2]*c['hroll']+N(9,1.1))
    def upper(s,tr):
        c=s.c; n=s.n; ph=s.ph; ac=s.ac; N=s.N; P=s.P; G=ypr(*s.tho); tr.torso(G,c['share']); tr.head(ypr(*s.hea),.5,c['fore_neck']); ref=rot(Z,s.tho[0]*.9+c['tface']*.1)
        if c['arms']=='cart':
            for k in SIDES:
                g=SG[k]; tr.clavicle(k,c['shrug'][0]-1.5*ac,c['shrug'][1]); h=grip(P,k,[0,-.97,.24],[-g,.10,-.12]); W=s.shaft(k)-h@(P.J['HandProp_'+k[0]]-P.J[k+'Hand']); tr.arm_ik(k,W,mv(ref,np.array([g*.45,.85,.25])),np.broadcast_to(h,(n,3,3))); tr.fingers(k,c['curl'],0.,.95)
                S=tr.at(k+'Shoulder',P.J[k+'UpperArm']); s.pull=max(getattr(s,'pull',-9) if g<0 else -9,(np.linalg.norm(W-S,axis=1)-.985*P.A).max())
            return
        for k in SIDES:
            g=SG[k]; p=ph-(.5 if g>0 else 0); i=10 if g>0 else 30; am=1+.05*N(i,1.); fl=c['flex'][0]+g*c['flexd'][0]+wave(p,c['flex'][1]+g*c['flexd'][1],c['lag'],c['skew'])*am+N(i+1,1.5); fw=(fl-c['flex'][0])/max(c['flex'][1],1)
            tr.clavicle(k,c['shrug'][0]-1.8*ac+N(i+2,.6),c['shrug'][1]+3.5*fw)
            el=c['elbow'][0]+g*c['elbowd'][0]+wave(p,c['elbow'][1],c['lag']+c['elag'],c['skew'])-3.*ac+N(i+3,2.); ab=c['abd'][0]+g*c['abdd'][0]-c['abd'][1]*fw+1.2*ac+N(i+4,.8); tu=c['turn'][0]+c['turn'][1]*wave(p,1.,c['lag']+.02)+N(i+5,1.5); pr=c['pron'][0]+c['pron'][1]*wave(p,1.,c['lag']+.05); wr=c['wrist'][0]-c['wrist'][1]*spring(wave(p,1.,c['lag']+.12),DT,6.,.6)+2.*ac
            tr.arm_fk(k,ref,fl,ab,tu,el,pr,wr,c['dev']); cu=c['curl']+.03*wave(p,1.,.1); tr.fingers(k,[cu*.88,cu,cu*1.06,cu*1.1],0.)
    def run(s,sol,K=1,frames=None,life=0.,it=4,lift=0.):
        c=s.c; frames=c['frames']/c['strides'] if frames is None else frames; s.plan(K,frames,life); n=s.n; s.curves(life); P=s.P; tr=Track(P,n); root=np.zeros((n,3)); root[:,2]=sol[0]; c0=None
        for i in range(it):
            tr.hips(root,ypr(*s.pel))
            if i==0: s.upper(tr); up=None
            else: s.upper(tr)
            s.legs(tr,sol,lift); s.flow(root); com=tr.com(); want=s.path.copy(); want[:,2]+=P0(P)+sol[0]; want[:,1]+=c['fore']-.02; root=smooth(root+(want-com),DT,.010)
            if i==it-1: break
        s.tr=tr; s.err=np.abs(want-com).max(); return tr
    def solve(s):
        """hip height, stance offset, heel-off time and push-off angle for the wanted knee and ankle bends"""
        c=s.c; W=np.array([1.,1.,.7,.7]); tg=np.array([c['kic'],c['kto'],c['dors'],c['plant']]); L=s.P.L; cr=c.get('start',(-.06,-.22,.5,-50.)); x0=np.array([cr[0]/.05,cr[1]/.05,cr[2]/.1,cr[3]/10])
        U=lambda x:(x[0]*.05,x[1]*.05,x[2]*.1,x[3]*10)
        def f(x):
            s.run(U(x)); m=[np.mean([s.m[k][q] for k in SIDES]) for q in('kic','kto','dors','plant')]; o=max(s.m[k]['over'] for k in SIDES); return np.r_[(np.array(m)-tg)*W,o*2000,(x-x0)*.12]
        r=least_squares(f,x0,bounds=([-12,-12,2.6,-8.],[2,8,8.5,-.1]),diff_step=1e-3,max_nfev=c.get('nfev',14)); s.sol=U(r.x); s.res=r.fun; return s.sol
    def shaft(s,k): return np.stack([full(SG[k]*s.c['shaftx']-s.c['beside'],s.n),.45+0*s.ph,.86-.006*s.ac],-1)      # where the cart's shaft lies in the hand (CampaignScenery.MoveCart)
    def make(s):
        c=s.c
        if s.sol is None: s.solve()
        if c['arms']=='cart':       # stand back just as far as the arms need to reach the shafts
            for _ in range(6):
                if -.004<s.pull<.0: break
                c['fore']+=np.clip(s.pull+.002,-.08,.08)*1.25; s.run(s.sol)
            s.solve()
        s.up=0; tr=s.run(s.sol,K=c['strides'],frames=c['frames'],life=c['life'],it=6,lift=1); s.loose(tr)
        if c['beside']: d=np.array([c['beside'],0,0]); tr.root=tr.root+d; tr.Q={b:q+d for b,q in tr.Q.items()}      # walks that much to the left between the shafts
        return tr
    def loose(s,tr): loose(tr,DT,True,s.c.get('packk',1.))
    def events(s):
        """frames at 30 fps: windows with a foot on the ground, and the frames of the steps for the sound"""
        N=s.n//SUB; o={}
        for k in SIDES: o['contact'+k[0]]=[[int(np.ceil(x['i0']/SUB-1e-9)),int(np.floor((x['i0']+x['m'])/SUB))] for x in s.steps[k]]
        o['steps']=sorted([[int(round(x['i0']/SUB))%N,k[0]] for k in SIDES for x in s.steps[k]]); return o
def grip(P,k,along,back,sock='HandProp_'):
    """hand rotation for a thing in the fist. HandProp_: along = out of the thumb side, back = where the palm faces.
    Hand_: along = forward axis of the item (beam of the torch), back = its top"""
    M=P.M[sock+k[0]]; a=unit(along); b=np.asarray(back,float); b=unit(b-a*(b*a).sum(-1,keepdims=True)); i,j=(1,2) if sock=='HandProp_' else (2,1); F=np.zeros(np.broadcast_shapes(a.shape,b.shape)+(3,)); F[...,:,i]=a; F[...,:,j]=b; F[...,:,0]=np.cross(F[...,:,1],F[...,:,2]); return F@M.T
def P0(P): return sum(w*q for b,q,w in P.mass)[2]
def loose(tr,dt,loop,amount=1.):
    """pack, bag and coat skirts: springs driven by the body that carries them"""
    P=tr.P; tr.finish(); b=tr.at('UpperChest',P.J['Pack']+[0,.10,-.15]); a=np.clip(ddt(ddt(b,dt,loop),dt,loop)/GRAV,-3,3); s_=spring(a,dt,3.6,.30,loop); u=tr.G['UpperChest']; tr.loc['Pack']=u[:,:,2]*0+np.stack([0*s_[:,0],0*s_[:,1],np.clip(-.011*s_[:,2]*amount,-.016,.014)],-1); tr.turn('Pack',rot(X,np.clip(3.2*s_[:,2]*amount,-6,7))@rot(Y,np.clip(-2.*s_[:,0]*amount,-4,4))); tr.Q['Pack']=tr.Q['Pack']+tr.loc['Pack']
    h=tr.at('Hips',P.J['Bag']); a=np.clip(ddt(ddt(h,dt,loop),dt,loop)/GRAV,-3,3); g=tr.G['Hips']; ac=mv(T_(g),a); d=log(g); s_=spring(np.stack([ac[:,1]*9-d[:,0]*.7,ac[:,0]*5-d[:,1]*.5],-1),dt,1.35,.22,loop); tr.turn('Bag',rot(X,np.clip(s_[:,0],-24,24))@rot(Y,np.clip(s_[:,1],-10,3)))
    for k in SIDES:
        L=log(T_(tr.G['Hips'])@tr.G[k+'UpperLeg'])[:,0]; f=spring(.62*-np.minimum(L+4,0)*1.,dt,2.6,.55,loop); r=spring(.62*np.maximum(L-2,0),dt,2.6,.55,loop); sd=log(T_(tr.G['Hips'])@tr.G[k+'UpperLeg'])[:,1]*.5
        tr.turn('SkirtFront_'+k[0],rot(X,-np.maximum(f,-2))@rot(Y,sd)); tr.turn('SkirtBack_'+k[0],rot(X,np.maximum(r,-2)+np.clip(-.12*np.minimum(L,0),0,8)*0)@rot(Y,sd))
