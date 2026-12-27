"""Animation toolkit for the werewolf: named control channels -> all 93 bones, vectorised over time (numpy, scipy).
World: faces -Y, z up, its left is +X. Side controls use (out, fwd, up): out = away from the middle on that side, fwd = -Y.
Angles in degrees about world axes, right-handed: pitch + bows forward, roll + leans to its left, yaw + turns to its left.
Channels are sampled at FPS*SUB, springs run at that rate, every SUB-th sample is saved. Clip file format: see rigkit.py."""
import os,sys,json,numpy as np
from scipy.interpolate import CubicSpline,PchipInterpolator
from scipy.spatial.transform import Rotation as RR
from scipy import signal
import rigkit
def _low():                                        # the PC is shared: everything of mine runs at idle priority, ffmpeg inherits it
    if os.name=='nt':
        import ctypes; k=ctypes.windll.kernel32; k.GetCurrentProcess.restype=ctypes.c_void_p; k.SetPriorityClass.argtypes=(ctypes.c_void_p,ctypes.c_uint32); k.SetPriorityClass(k.GetCurrentProcess(),0x40)
_low()
from rigkit import un
HERE=rigkit.HERE; RG=rigkit.Rig(); IX=RG.ix; H0=RG.head; T0=RG.tail; R0=RG.R; NB=RG.n; NM=RG.names
FPS=30; SUB=4; HZ=FPS*SUB; SG={'R':-1.,'L':1.}; FG=('Index','Middle','Ring','Pinky')
# ---------------------------------------------------------------- rotations, arrays of shape (n,...)
def _a3(a,i):
    a=np.radians(np.asarray(a,float)); c,s=np.cos(a),np.sin(a); M=np.zeros(a.shape+(3,3)); j,k=(i+1)%3,(i+2)%3
    M[...,i,i]=1; M[...,j,j]=c; M[...,k,k]=c; M[...,j,k]=-s; M[...,k,j]=s; return M
rx=lambda a:_a3(a,0); ry=lambda a:_a3(a,1); rz=lambda a:_a3(a,2)
def wr(yaw,roll,pitch): return rz(yaw)@ry(roll)@rx(pitch)
def lg(M): return RR.from_matrix(M.reshape(-1,3,3)).as_rotvec().reshape(M.shape[:-2]+(3,))
def ex(v): v=np.asarray(v,float); return RR.from_rotvec(v.reshape(-1,3)).as_matrix().reshape(v.shape[:-1]+(3,3))
def qv(M): q=RR.from_matrix(M.reshape(-1,3,3)).as_quat(); return np.c_[q[:,3],q[:,:3]].reshape(M.shape[:-2]+(4,))
def tr(M): return np.swapaxes(M,-1,-2)
def ap(M,v): return np.einsum('nij,nj->ni',M,np.broadcast_to(np.asarray(v,float),(len(M),3)))
def about(axis,deg): deg=np.asarray(deg,float); return ex(np.radians(deg)[...,None]*un(np.asarray(axis,float)))
def al(a,b): a,b=np.broadcast_arrays(un(np.asarray(a,float)),un(np.asarray(b,float))); c=np.cross(a,b); s=np.linalg.norm(c,axis=-1,keepdims=True); an=np.arctan2(s,(a*b).sum(-1,keepdims=True)); return ex(np.where(s>1e-9,c/np.maximum(s,1e-9),0)*an)
def mix(A,B,w): return A@ex(lg(tr(A)@B)*np.asarray(w,float)[...,None])
def ss(a,b,x): t=np.clip((np.asarray(x,float)-a)/(b-a),0,1); return t*t*(3-2*t)
def ss5(a,b,x): t=np.clip((np.asarray(x,float)-a)/(b-a),0,1); return t*t*t*(t*(6*t-15)+10)
def v3(a,b,c): return np.stack([a,b,c],-1)
def fr3(n,y): x=un(n-y*(n*y).sum(-1,keepdims=True)); return np.stack([x,y,np.cross(x,y)],-1)
# ---------------------------------------------------------------- the body in numbers
def P0(n): return H0[IX[n]]
SPW=(.30,.36,.34); NKW=(.36,.30,.34); ARM={}; LEG={}
for _s in 'RL':
    a,b,c,d=(P0(x+_s) for x in('UpperArm_','Forearm_','Hand_','Clavicle_')); h=c-a; dh=un(h); ep=(b-a)-dh*((b-a)@dh)
    ARM[_s]=dict(l1=np.linalg.norm(b-a),l2=np.linalg.norm(c-b),n0=un(np.cross(ep,dh)),y1=un(b-a),y2=un(c-b),c0=a-d,lh=np.linalg.norm(T0[IX['Hand_'+_s]]-c))
    h,k,o,ba=(P0(x+_s) for x in('Thigh_','Calf_','Hock_','Paw_'))
    LEG[_s]=dict(l=[np.linalg.norm(k-h),np.linalg.norm(o-k),np.linalg.norm(ba-o)],y=[un(k-h),un(o-k),un(ba-o)],T=np.array((SG[_s]*.325,-.205,0.)),J=np.array((SG[_s]*.298,-.040,.090)),B=ba)
    n0=rz(SG[_s]*10.)@np.array((1.,0,0)); d0=un(ba-h); LEG[_s]['n0']=un(n0-d0*(n0@d0))
# leg length and lean of the coupled hind leg by knee bend: hock and knee open together, as tendons force them to
_l=LEG['R']['l']; _k=np.linspace(4,152,600); _h=np.clip(78.2+.90*(_k-87.5),3,140); _u=lambda a:np.stack([np.sin(np.radians(a)),-np.cos(np.radians(a))],-1)
_r=_l[0]*_u(0*_k)+_l[1]*_u(-_k)+_l[2]*_u(-_k+_h); LD=np.linalg.norm(_r,axis=1); LA=np.degrees(np.arctan2(_r[:,0],-_r[:,1])); LMAX=sum(_l)
MASS=dict(Pelvis=(20,(0,.19,1.27)),Spine_01=(18,(0,.10,1.46)),Spine_02=(26,(0,.02,1.66)),Spine_03=(36,(0,-.08,1.86)),Breath=(10,(0,-.10,1.58)),Neck_01=(14,(0,-.24,2.0)),Neck_02=(6,(0,-.39,2.0)),Head=(9,(0,-.66,1.97)),Jaw=(2.5,(0,-.62,1.82)),Tail_01=(1.2,None),Tail_02=(.8,None),Tail_03=(.5,None),Tail_04=(.3,None),Tail_05=(.2,None))
for _s in 'RL': MASS.update({'Clavicle_'+_s:(7,None),'UpperArm_'+_s:(9,None),'Forearm_'+_s:(5.5,None),'Hand_'+_s:(2.5,None),'Thigh_'+_s:(16,None),'Calf_'+_s:(6.5,None),'Hock_'+_s:(2.2,None),'Paw_'+_s:(1.6,None)})
_mi=np.array([IX[k] for k in MASS]); _mw=np.array([MASS[k][0] for k in MASS],float); _mc=np.array([(H0[IX[k]]+T0[IX[k]])/2 if MASS[k][1] is None else MASS[k][1] for k in MASS])-H0[_mi]; KG=_mw.sum()
def com(D,X): return ((X[:,_mi]+np.einsum('nbij,bj->nbi',D[:,_mi],_mc))*_mw[:,None]).sum(1)/KG
SOFT=.90
DEF=dict(px=0,py=0,pz=0,ppi=0,pro=0,pya=0,cpi=0,cro=0,cya=0,hpi=0,hro=0,hya=0,nk=0,ny=0,br=0,tl1=0,tl2=0,tl3=0,ty1=0,ty2=0,jaw=-22,brow=0,lid=0,lol=0,tng=0,gzp=0,gzy=0,lock=0,kp=0,
  sf=0,su=0,so=0,wf=0,wu=0,cl=0,sw=12.0,ab=25.8,ln=.919,tw=24.,fr=0,hf=0,hd=0,hp=0,ik=0,io=0,hx=.3,hy=.5,hz=.055,ha=0,hb=60,hr=0,c1=0,c2=0,c3=0,sp=0,th=0,gr=0,
  fx=.325,fy=.205,fz=0,fa=0,fo=0,fp=0,tp=0,kn=10,kr=0,ff=0,hk=0,ts=0,tc=0,lip=0,ear=0,eay=0)
HELP="""px py pz pelvis shift (its left, fwd, up) | ppi pro pya pelvis pitch roll yaw | cpi cro cya chest | hpi hro hya head, all in the world | nk neck lowered, ny neck bent to its left, both under an unchanged head | br ribs out (m)
sf su so shoulder shift in the chest frame, wf wu in the world | cl shoulder blade follows the planted hand | sw ab ln tw arm: swing fwd, away from the body, length 0..1, elbow turned out | fr 0 arm hangs in the world, 1 rides on the chest
hf hd hp wrist bend, sideways, pronation | ik 1 = knuckles at hx hy hz (out fwd up), io weight of the planted turn of the hand (as ik when not given), hand yaw ha, pitch hb (0 flat ahead, 90 straight down), roll hr | c1 c2 c3 finger joints, sp spread, th thumb, gr finger pads find the ground
fx fy fz claw tips of the hind paw, fa toes out, fo sole turned inwards (lying), fp heel up, tp toes up, kn knee out, kr knee falls outwards (lying), ff a paw in the air hangs on its ankle, hk hock, ts toe spread, tc toe curl | tl1..3 ty1 ty2 tail lift and yaw | lock eyes stay on the prey | kp knees follow the pelvis (lying)"""
def base_of(k): return k[:-2] if k[-2:] in('_R','_L') else k
TIPF=('Thumb',)+FG; _tl=dict(Thumb=(.018,.135,0.),Index=(.001,.141,.039),Middle=(0,.140,.047),Ring=(0,.136,.052),Pinky=(0,.133,.043)); TIP={(f,s):R0[IX[f'{f}_03_{s}']]@np.array(_tl[f]) for f in TIPF for s in 'RL'}; PALM={s:[R0[IX['Hand_'+s]]@np.array(o) for o in((0,.165,.036),(0,.02,.034))] for s in 'RL'}      # claw tips and palm, measured on the mesh
SOLT={s:[np.array((SG[s]*x,y,z))-LEG[s]['T'] for x,y,z in((.300,-.140,0.),(.300,-.095,0.))] for s in 'RL'}; SOLP={s:[np.array((SG[s]*.283,y,z))-LEG[s]['J'] for y,z in((.020,0.),(.075,.010),(.105,.045))] for s in 'RL'}      # pads under toes and ball
# outline of every bone's flesh: its outermost skin points in 40 directions, for bodies that lie on the ground
def _hull():
    K=np.load(HERE+'data/rigmesh.npz'); v=K['v'].astype(float); I,W=K['I'].astype(int),K['W'].astype(float); g=np.arange(40)+.5; ph=np.arccos(1-2*g/40); th=np.pi*(1+5**.5)*g; d=np.stack([np.cos(th)*np.sin(ph),np.sin(th)*np.sin(ph),np.cos(ph)],1); o={}
    for i,n in enumerate(NM): k=np.nonzero((W*(I==i)).sum(1)>.55)[0]; o[n]=v[np.unique(k[(v[k]@d.T).argmax(0)])]-H0[i] if len(k)>3 else np.zeros((0,3))
    return o
HULL=_hull(); TORSO=['Pelvis','Spine_01','Spine_02','Spine_03','Breath','Neck_01','Neck_02','Clavicle_R','Clavicle_L']; HEADB=['Head','Jaw','Neck_02']
SIDT={s:[o+P0('Toe_%d_%s'%(j,s))-LEG[s]['T'] for j in(1,4) for o in HULL['Toe_%d_%s'%(j,s)][::3] if abs(o[1])<.11] for s in 'RL'}; SIDP={s:[o+P0('Paw_'+s)-LEG[s]['J'] for o in HULL['Paw_'+s][::2]] for s in 'RL'}
def lowest(D,X,bones): return np.min([(X[:,IX[b],2,None]+np.einsum('nj,kj->nk',D[:,IX[b],2],HULL[b])).min(1) for b in bones if len(HULL[b])],0)
# ---------------------------------------------------------------- pose
def solve(C,n,info=None):
    """channels -> D (n,B,3,3) turn of every bone from its rest pose in world axes, X (n,B,3) joint positions, leaf {bone: local quaternion}, p (n,B,3) shifts"""
    def g(k,s=None):
        a=k if s is None else k+'_'+s; return np.broadcast_to(np.asarray(C[a] if a in C else C[k] if k in C else DEF[k],float),(n,))
    D=np.tile(np.eye(3),(n,NB,1,1)); X=np.tile(H0,(n,1,1))
    def put(b,par,M=None,E=None):
        i,j=IX[b],IX[par]; X[:,i]=X[:,j]+ap(D[:,j],H0[i]-H0[j]); D[:,i]=M if M is not None else (D[:,j] if E is None else D[:,j]@E); return D[:,i]
    Dp,Dc,Dh=wr(g('pya'),g('pro'),g('ppi')),wr(g('cya'),g('cro'),g('cpi')),wr(g('hya'),g('hro'),g('hpi'))
    X[:,IX['Pelvis']]=P0('Pelvis')+v3(g('px'),-g('py'),g('pz')); D[:,IX['Pelvis']]=Dp; r=lg(tr(Dp)@Dc)
    put('Spine_01','Pelvis',E=ex(r*SPW[0])); put('Spine_02','Spine_01',E=ex(r*SPW[1])); put('Spine_03','Spine_02',M=Dc); put('Breath','Spine_02')
    r=lg(tr(Dc)@Dh); put('Neck_01','Spine_03',E=ex(r*NKW[0])@rx(g('nk'))@rz(g('ny'))); put('Neck_02','Neck_01',E=ex(r*NKW[1])); put('Head','Neck_02',M=Dh)
    for b in('Jaw','Ear_01_R','Ear_01_L','Eye_R','Eye_L','LidUp_R','LidUp_L','LidLow_R','LidLow_L','Brow_R','Brow_L','LipUp_R','LipUp_L'): put(b,'Head')
    Hy=rz(g('cya')); A0=np.diag((1.,-1.,-1.))
    for s in 'RL':
        sg=SG[s]; A=ARM[s]; G=lambda k:g(k,s); w3=lambda o,f,u:v3(sg*o,-f,u); mir=np.array((sg,-1.,1.))
        def arm(lift):
            H=mix(Hy,Dc,G('fr')); a=np.radians(G('ab')); b=np.radians(G('sw')); d=ap(H,w3(np.sin(a),np.cos(a)*np.sin(b),-np.cos(a)*np.cos(b))); L=A['l1']+A['l2']; ik=G('ik')
            off=w3(G('so'),G('sf'),G('su'))+ap(tr(Dc),ap(Hy,w3(0*a,G('wf'),G('wu')))); cb=IX['Clavicle_'+s]; Xc=X[:,IX['Spine_03']]+ap(Dc,H0[cb]-P0('Spine_03'))
            Wh=rz(sg*G('ha'))@ry(sg*G('hr'))@rx(G('hb'))@A0; K=w3(G('hx'),G('hy'),G('hz')); wi=K-Wh[:,:,1]*A['lh']; k=G('cl')*ik
            for it in range(3):                                        # the shoulder blade gives way to the hand
                Ec=al(A['c0'],A['c0']+off); sh=Xc+ap(Dc@Ec,A['c0']); wf=sh+d*(G('ln')*L)[:,None]; w=wf+(wi-wf)*ik[:,None]; w[:,2]+=lift; q=w-sh; ql=np.linalg.norm(q,axis=1)
                if it==2 or not k.any(): break
                if it==0: off0=off; sq=0.
                sq=np.clip(sq+np.clip(ql-.90*L,0,.2)*.7+np.clip(ql-.72*L,-.2,0)*.4,-.07,.13)*k; off=off0+ap(tr(Dc),un(q))*sq[:,None]
            put('Clavicle_'+s,'Spine_03',M=Dc@Ec); X[:,IX['UpperArm_'+s]]=sh; qh=q/np.maximum(ql,1e-9)[:,None]; u_=ql/L; qc=np.maximum(L*np.where(u_>SOFT,SOFT+(.9985-SOFT)*(1-np.exp(-np.maximum(u_-SOFT,0)/(.9985-SOFT))),u_),abs(A['l1']-A['l2'])+.02)          # a stretched arm nears its full length softly, the elbow never snaps straight
            if info is not None: info['arm_'+s]=ql/L
            dl=ap(tr(H),qh)*mir; ab_=np.arcsin(np.clip(dl[:,0],-.9999,.9999)); sw_=np.arctan2(dl[:,1],-dl[:,2]); bk=v3(0*ab_,-np.cos(sw_),-np.sin(sw_)); ou=v3(np.cos(ab_),-np.sin(ab_)*np.sin(sw_),np.sin(ab_)*np.cos(sw_)); tw=np.radians(G('tw'))
            pl=ap(H,(bk*np.cos(tw)[:,None]+ou*np.sin(tw)[:,None])*mir); pl=un(pl-qh*(pl*qh).sum(1,keepdims=True)); x=(A['l1']**2-A['l2']**2+qc**2)/(2*qc); h=np.sqrt(np.maximum(A['l1']**2-x*x,0)); el=sh+qh*x[:,None]+pl*h[:,None]; wr_=sh+qh*qc[:,None]; nn=un(np.cross(pl,qh))
            D[:,IX['UpperArm_'+s]]=fr3(nn,un(el-sh))@fr3(A['n0'],A['y1']).T; X[:,IX['Forearm_'+s]]=el; Df=fr3(nn,un(wr_-el))@fr3(A['n0'],A['y2']).T; D[:,IX['Forearm_'+s]]=Df; put('UpperArm_Twist_'+s,'UpperArm_'+s); put('Forearm_Twist_'+s,'Forearm_'+s)
            hi=IX['Hand_'+s]; Rh=R0[hi]; Eh=about(A['y2'],sg*G('hp'))@(Rh@rx(G('hf'))@rz(sg*G('hd'))@Rh.T); io=G('io') if 'io' in C or 'io_'+s in C else ik; DH=mix(Df@Eh,Wh@Rh.T,io); X[:,hi]=wr_; D[:,hi]=DH
            # fingers: one curl axis per finger, + curls to the palm; gr pulls the pads to the ground
            gr=G('gr'); lag=dict(Index=-.06,Middle=0.,Ring=.06,Pinky=.12); zz=Rh[:,2]
            for m,f in enumerate(FG):
                b=[IX[f'{f}_0{j}_{s}'] for j in(1,2,3)]; ax=R0[b[0]][:,0]; c1,c2,c3=G('c1')*(1+lag[f]),G('c2')*(1+lag[f]),G('c3'); spr=G('sp')*(1.5-m)*sg
                if gr.any():
                    k0=ap(DH,H0[b[0]]-H0[hi])+wr_; l1,l2=RG.len[b[0]],RG.len[b[1]]; t0=np.arcsin(np.clip((k0[:,2]-.032)/(l1+l2+.055),-.4,.985)); h_=k0[:,2]-.032-.105*np.sin(np.clip(.55*t0-np.radians(6.),0,2)); tb=np.arcsin(np.clip(h_/(l1+l2),-.4,.985)); i2=tb*.85; si=np.clip((h_-l2*np.sin(i2))/l1,-.5,.985); axw=ap(DH,ax); d0=ap(DH,un(T0[b[0]]-H0[b[0]])); cr=np.cross(axw,d0); A_,B_=-d0[:,2],-cr[:,2]
                    ph=np.arctan2(B_,A_); ac=np.arccos(np.clip(si/np.maximum(np.hypot(A_,B_),1e-6),-1,1)); wp=lambda q_:(q_+np.pi)%(2*np.pi)-np.pi; ca,cb_=wp(ph-ac),wp(ph+ac); fwd=ap(rz(sg*G('ha')),(0,-1.,0)); fo=lambda c:((d0*np.cos(c)[:,None]+cr*np.sin(c)[:,None])*fwd).sum(1)
                    cc=np.clip(np.degrees(np.where(fo(ca)>=fo(cb_),ca,cb_)),-88,75); inc=lambda j:np.degrees(np.arctan2(un(T0[b[j]]-H0[b[j]])@zz,un(T0[b[j]]-H0[b[j]])@Rh[:,1])); g2=np.clip(np.degrees(i2-np.arcsin(si))-(inc(1)-inc(0)),-50,60); g3=np.clip(np.degrees(tb*.55-i2)-6.-(inc(2)-inc(1)),-55,60); c1=c1+(cc-c1)*gr; c2=c2+(g2-c2)*gr; c3=c3+(g3-c3)*gr
                put(f'{f}_01_{s}','Hand_'+s,E=about(zz,spr)@about(ax,c1)); put(f'{f}_02_{s}',f'{f}_01_{s}',E=about(ax,c2)); put(f'{f}_03_{s}',f'{f}_02_{s}',E=about(ax,c3))
            ax=R0[IX['Thumb_01_'+s]][:,0]; t=G('th'); put('Thumb_01_'+s,'Hand_'+s,E=about(ax,t*.7)); put('Thumb_02_'+s,'Thumb_01_'+s,E=about(ax,t*.6)); put('Thumb_03_'+s,'Thumb_02_'+s,E=about(ax,t*.5))
            zz_=[X[:,IX['%s_0%d_%s'%(f,j,s)]][:,2]-.018 for f in FG for j in(2,3)]+[X[:,(j:=IX['%s_03_%s'%(f,s)])][:,2]+ap(D[:,j],TIP[f,s])[:,2]+.008 for f in TIPF]+[wr_[:,2]+ap(DH,o_)[:,2] for o_ in PALM[s]]
            return np.min(zz_,0)
        lift=np.zeros(n); lo=arm(lift); ik=G('ik')
        for _ in range(4):                                         # a planted hand never goes under the ground
            if not (lo<-.001).any(): break
            lift=lift+np.maximum(-lo,0); lo=arm(lift)
        # leg: the paw rolls over the toe joints, the toes over the claw tips; from hip to ball knee and hock open together
        Q=LEG[s]; F=rz(sg*G('fa'))@ry(sg*G('fo')); Dt=F@rx(G('tp')); Dw=F@rx(G('fp')); ff=G('ff'); T0_=w3(G('fx'),G('fy'),G('fz')); hp=X[:,IX['Pelvis']]+ap(Dp,P0('Thigh_'+s)-P0('Pelvis')); l1,l2,l3=Q['l']; flat=np.abs(G('fo')).max()>5
        kp=g('kp'); n1=ap(rz((1-kp)*(.5*g('pya')+.5*sg*G('fa'))+kp*g('pya'))@ry(g('pro')+G('kr'))@rz(sg*G('kn')),(1.,0,0))
        for it in range(4 if ff.any() else 1):
            if it: Lw=D[:,IX['Hock_'+s]]@rx(np.full(n,30.)); Dw=mix(F@rx(G('fp')),Lw,ff); Dt=mix(F@rx(G('tp')),Lw@rx(np.full(n,8.)),ff)          # ff: a paw in the air hangs on its ankle
            Tp=T0_.copy(); J0_=ap(Dt,Q['J']-Q['T']); so=np.min([Tp[:,2]+ap(Dt,o_)[:,2] for o_ in SOLT[s]]+[(Tp+J0_)[:,2]+ap(Dw,o_)[:,2] for o_ in SOLP[s]]+([Tp[:,2]+ap(Dt,o_)[:,2] for o_ in SIDT[s]]+[(Tp+J0_)[:,2]+ap(Dw,o_)[:,2] for o_ in SIDP[s]] if flat else []),0); Tp[:,2]+=np.maximum(-so,0); J=Tp+J0_; Bp=J+ap(Dw,Q['B']-Q['J']); q=Bp-hp; ql=np.linalg.norm(q,axis=1); dn=q/ql[:,None]
            nn=un(n1-dn*(n1*dn).sum(1,keepdims=True)); e=np.cross(dn,nn); kf=np.interp(-ql,-LD,_k); a3=np.radians(-np.interp(kf,_k,LA)-kf+np.interp(kf,_k,_h)+G('hk'))
            ho=Bp-l3*(dn*np.cos(a3)[:,None]+e*np.sin(a3)[:,None]); q2=ho-hp; q2l=np.linalg.norm(q2,axis=1); d2=q2/q2l[:,None]; e2=np.cross(d2,un(nn-d2*(nn*d2).sum(1,keepdims=True))); qc=np.clip(q2l,abs(l1-l2)+.03,(l1+l2)*.9985)
            x=(l1*l1-l2*l2+qc*qc)/(2*qc); h=np.sqrt(np.maximum(l1*l1-x*x,0)); kn=hp+d2*x[:,None]+e2*h[:,None]
            for b,p0,p1,yi in(('Thigh_',hp,kn,0),('Calf_',kn,ho,1),('Hock_',ho,Bp,2)): D[:,IX[b+s]]=fr3(nn,un(p1-p0))@fr3(Q['n0'],Q['y'][yi]).T; X[:,IX[b+s]]=p0
        if info is not None: info['leg_'+s]=ql/LMAX; info['knee_'+s]=q2l/(l1+l2)
        put('Thigh_Twist_'+s,'Thigh_'+s); X[:,IX['Paw_'+s]]=Bp; D[:,IX['Paw_'+s]]=Dw; Rt=Dt@rx(-G('tp'))
        for j in range(4): i=IX['Toe_%d_%s'%(j+1,s)]; X[:,i]=Bp+ap(Dw,H0[i]-Q['B']); D[:,i]=Rt@rz(sg*(j-1.5)*G('ts'))@rx(G('tp')+G('tc'))
    leaf={}; lx=lambda a:rigkit.qaxis((1,0,0),a); leaf['Jaw']=lx(g('jaw'))
    for k,w in((1,.7),(2,1.),(3,1.3)): leaf['Tongue_%02d'%k]=lx(g('tng')*w)
    for s in 'RL':
        leaf['Ear_01_'+s]=rigkit.qmul(rigkit.qaxis((0,1,0),-SG[s]*g('eay',s)),lx(g('ear',s)*.62)); leaf['Ear_02_'+s]=lx(g('ear',s)*.38); leaf['LidUp_'+s]=lx(g('lid')); leaf['LidLow_'+s]=lx(g('lol')); leaf['Brow_'+s]=lx(g('brow')); leaf['LipUp_'+s]=lx(g('lip',s))
        i=IX['Eye_'+s]; lk=g('lock'); py,yy=g('gzp'),g('gzy')
        if lk.any():                                               # the eyes stay on a point 7 m ahead, 1.5 m high, whatever the head does
            t=un(np.array((0,-7.,1.5))-X[:,i]); l=ap(tr(D[:,i]@R0[i]),t); py=py+lk*np.clip(np.degrees(np.arctan2(l[:,2],l[:,1])),-16,16); yy=yy+lk*np.clip(np.degrees(np.arctan2(-l[:,0],l[:,1])),-22,22)
        leaf['Eye_'+s]=rigkit.qmul(rigkit.qaxis((0,0,1),yy),lx(py))
    p=np.zeros((n,NB,3)); p[:,IX['Breath'],1]=g('br'); p[:,IX['Pelvis']]=(X[:,IX['Pelvis']]-P0('Pelvis'))@R0[IX['Pelvis']]
    return D,X,leaf,p
TB=[IX['Tail_%02d'%k] for k in range(1,7)]; TD0=un(T0[TB]-H0[TB]); TL=RG.len[TB]
def tail(C,D,X,n,loop,f=(4.2,3.4,2.8,2.4,2.1,1.9),z=.42,cyc=4,floor=.03):
    """the tail as a whip: every joint is pulled to its muscle pose, mass makes it late, the ground stops it"""
    g=lambda k:np.broadcast_to(np.asarray(C.get(k,DEF[k]),float),(n,)); i0=IX['Pelvis']; base=X[:,i0]+ap(D[:,i0],H0[TB[0]]-H0[i0]); l1,l2,l3,y1,y2=(g(k) for k in('tl1','tl2','tl3','ty1','ty2'))
    lift=np.stack([l1,.3*l1+.7*l2,l2,.5*l2+.5*l3,l3,l3],1); yaw=np.stack([y1,.6*y1+.4*y2,y2,y2,y2,y2],1); E=rz(-yaw)@rx(lift); dt=1./HZ; w=2*np.pi*np.array(f); idx=np.concatenate([np.arange(n)]*(cyc if loop else 1)); x=None; oX,oD=np.empty((n,6,3)),np.empty((n,6,3,3))
    if not loop: idx=np.r_[np.zeros(HZ,int),idx]
    lb=base[idx[0]]
    for q,k in enumerate(idx):
        P=D[k,i0]; b=base[k]; vb=(b-lb)/dt; lb=b
        if x is None:
            x=np.empty((6,3)); v=np.zeros((6,3)); a=b; M=P
            for j in range(6): M=M@E[k,j]; x[j]=a+M@TD0[j]*TL[j]; a=x[j]
        a=b; M=P; va=vb
        for j in range(6):
            Mt=M@E[k,j]; t=Mt@TD0[j]; v[j]+=dt*(w[j]**2*(a+t*TL[j]-x[j])-2*z*w[j]*(v[j]-va)); xn=x[j]+dt*v[j]; r=.035-.004*j+floor*0
            if xn[2]<r: xn[2]=r
            dr=xn-a; dr/=np.linalg.norm(dr); c=np.cross(t,dr); s_=np.linalg.norm(c); an=min(np.arctan2(s_,t@dr),.80)      # a joint of the tail does not fold
            if s_>1e-9: u=c/s_; K=np.array([[0,-u[2],u[1]],[u[2],0,-u[0]],[-u[1],u[0],0]]); Q=np.eye(3)+np.sin(an)*K+(1-np.cos(an))*K@K
            else: Q=np.eye(3)
            M=Q@Mt; xn=a+M@TD0[j]*TL[j]; v[j]=(xn-x[j])/dt; x[j]=xn; a=xn; va=v[j]; oD[k,j]=M
        oX[k]=x
    for j,b in enumerate(TB): D[:,b]=oD[:,j]; X[:,b]=base if j==0 else oX[:,j-1]
    return D,X
def relax(D,s):                                    # how far the ankle of a lying paw is outside its easy range, degrees
    i,j=IX['Hock_'+s],IX['Paw_'+s]; M=R0[j].T@R0[j]*0+np.einsum('ji,njk->nik',R0[j]*1.,tr(D[:,i])@D[:,j]@R0[j]); y=M[:,:,1]; b=np.degrees(np.arctan2(y[:,2],y[:,1])); d=np.degrees(np.arcsin(np.clip(-y[:,0],-1,1))); t=np.degrees(np.arctan2(M[:,0,2],M[:,2,2])); return np.hypot(np.hypot(np.maximum(b-62,0)+np.maximum(-10-b,0),np.maximum(np.abs(d)-9,0)),np.where(np.abs(b)<80,np.maximum(np.abs(t)-14,0),20))
def wrist(D,s):                                    # how far the wrist and the shoulder are outside their easy range, degrees
    f=lambda a,b:np.einsum('ji,njk->nik',R0[IX[a+s]],tr(D[:,IX[a+s]])@D[:,IX[b+s]]@R0[IX[b+s]]); M=f('Forearm_','Hand_'); y=M[:,:,1]; b=np.degrees(np.arctan2(y[:,2],y[:,1])); d=np.degrees(np.arcsin(np.clip(-y[:,0],-1,1))); q=qv(M); t=2*np.degrees(np.arctan2(np.abs(q[:,2]),np.abs(q[:,0]))); U=f('Clavicle_','UpperArm_'); ub=np.degrees(np.arctan2(U[:,2,1],U[:,1,1]))
    return np.sqrt(np.maximum(np.abs(b)-70,0)**2+np.maximum(np.abs(d)-32,0)**2+np.maximum(t-80,0)**2+np.maximum(ub-150,0)**2)
def segd(p1,q1,p2,q2):                             # closest distance of two segments
    d1,d2,r=q1-p1,q2-p2,p1-p2; a,e,f=(d1*d1).sum(1),(d2*d2).sum(1),(d2*r).sum(1); c,b=(d1*r).sum(1),(d1*d2).sum(1); den=a*e-b*b; s=np.clip(np.where(den>1e-9,(b*f-c*e)/np.maximum(den,1e-9),0),0,1); t=np.clip((b*s+f)/e,0,1); s=np.clip((b*t-c)/a,0,1); return np.linalg.norm(p1+d1*s[:,None]-p2-d2*t[:,None],axis=1)
def inside(X,s):                                   # how deep a lying arm is inside chest, neck, head and thighs (m)
    J=lambda n:X[:,IX[n]]; o=0.
    for a,b,ra in((J('Forearm_'+s),J('Hand_'+s),.05),(J('Hand_'+s),J('Middle_02_'+s),.04)):
        for c,d,rb in((J('Spine_02'),J('Spine_03'),.17),(J('Spine_03'),J('Neck_01'),.15),(J('Neck_01'),J('Head'),.12),(J('Head'),2*J('Head')-J('Neck_02'),.10),(J('Thigh_'+s),J('Calf_'+s),.09)): o=o+np.maximum(ra+rb-segd(a,b,c,d),0)
    return o
def shins(X):                                      # how deep one lying leg is inside the other (m)
    J=lambda n:X[:,IX[n]]; S=(('Thigh_','Calf_',.10),('Calf_','Hock_',.07),('Hock_','Paw_',.05)); return sum(np.maximum(ra+rb-segd(J(a+'R'),J(b+'R'),J(c+'L'),J(d+'L')),0) for a,b,ra in S for c,d,rb in S if not(a==c=='Thigh_'))
def settle(pose,touch,free,stay=.02,sink=.012,clear={},rounds=11,m=600,seed=1,say=True,paw='',hand='',above={},sag={},legs=False):
    """finds the pose nearest to the given one in which these parts really lie on the ground: many tries at once, the best forty steer the next round.
    touch {name: bones}, free {channel: reach in its own units}, clear {name: (bones, least height)}"""
    k=list(free); K=len(k); sc=np.array([free[x] for x in k],float); x0=np.array([pose.get(x,pose.get(base_of(x),DEF[base_of(x)])) for x in k],float); r=np.random.default_rng(seed); mu,sd=np.zeros(K),np.full(K,.55); best=(1e9,None,None); base={a:np.asarray(v,float) for a,v in pose.items()}
    for it in range(rounds):
        u=np.clip(mu+sd*r.standard_normal((m,K)),-1,1); u[0]=mu
        if best[1] is not None: u[1]=best[1]
        D,X,_a,_b=solve(dict(base,**{a:x0[q]+u[:,q]*sc[q] for q,a in enumerate(k)}),m); e=[lowest(D,X,b)+sink for b in touch.values()]+[np.minimum(lowest(D,X,b)-h,0) for b,h in clear.values()]+([3e-3*relax(D,paw)] if paw else [])+([2e-3*wrist(D,hand),.6*inside(X,hand)] if hand else [])+([.6*shins(X)] if legs else [])+[np.minimum(X[:,IX[b],2]-h,0) for b,h in above.items()]+[w*X[:,IX[b],2] for b,w in sag.items()]; c=sum(x*x for x in e)+(stay**2)*(u*u).sum(1)/K; o=np.argsort(c)[:40]
        if c[o[0]]<best[0]: best=(c[o[0]],u[o[0]],[x[o[0]] for x in e])
        mu,sd=u[o].mean(0),np.maximum(u[o].std(0)*1.1,.004)
    o=dict(pose,**{a:round(float(v),4) for a,v in zip(k,x0+best[1]*sc)}); say and print('  settled:',' '.join('%s %+.0fmm'%(a,1000*v) for a,v in zip(list(touch)+list(clear),best[2])),'|',' '.join('%s %.4g'%(a,o[a]) for a in k)); return o
# ---------------------------------------------------------------- a clip
NOFIX=False
def bumps(t,free,n):                               # (n, len(t)) shapes, silent outside the free time
    if n==0: return np.ones((1,len(t)))
    a,b=free; e=min(.05,(b-a)/4); m=ss(a,a+e,t)*(1-ss(b-e,b,t)); h=(b-a)/n; c=a+h*(np.arange(n)+.5); return np.exp(-((t[None]-c[:,None])/(.8*h))**2)*m
def fixes():
    import json,os; p=HERE+'an_fix.json'; return json.load(open(p)) if os.path.exists(p) else {}
class Clip:
    def __init__(s,name,frames,loop,speed=0.,base=None): s.name=name; s.loop=loop; s.speed=speed; s.F=frames if loop else frames+1; s.T=frames/FPS; s.n=frames*SUB+(0 if loop else 1); s.t=np.arange(s.n)/HZ; s.c=dict(base or {}); s.ev={}; s.ct=[]; s.note=''
    def __getitem__(s,k):
        v=s.c[k] if k in s.c else s.c[base_of(k)] if base_of(k) in s.c else DEF[base_of(k)]; s.c[k]=np.broadcast_to(np.asarray(v,float),(s.n,)).copy(); return s.c[k]
    def __setitem__(s,k,v): assert base_of(k) in DEF,k; s.c[k]=np.broadcast_to(np.asarray(v,float),(s.n,)).copy()
    def add(s,k,v): s[k]=s[k]+v
    def curve(s,keys,mode='c',t=None):       # (time, value) pairs; c = smooth through all keys, p = never overshoots a key
        t=s.t if t is None else t; k=sorted(keys); a=np.array([x[0] for x in k],float); b=np.array([x[1] for x in k],float)
        if len(a)==1: return np.full(len(t),b[0])
        if s.loop:
            u=(t-a[0])%s.T+a[0]
            if mode=='c': return CubicSpline(np.r_[a,a[0]+s.T],np.r_[b,b[0]],bc_type='periodic')(u)
            return PchipInterpolator(np.r_[a-s.T,a,a+s.T,a[0]+2*s.T],np.r_[b,b,b,b[0]])(u)
        u=np.clip(t,a[0],a[-1]); return (CubicSpline(a,b,bc_type='clamped') if mode=='c' else PchipInterpolator(a,b))(u)
    def key(s,ch,keys,mode='p',add=False): v=s.curve(keys,mode); (s.add if add else s.__setitem__)(ch,v)
    def poses(s,P,mode='p',late={}):         # {time: {channel: value}}; a channel moves only between the poses that name it; late = seconds a channel drags behind
        ch={}
        for t,d in P.items():
            for k,v in d.items(): ch.setdefault(k,[]).append((t,v))
        for k,v in ch.items():
            q=late.get(k,late.get(base_of(k),0.)); e=s.T; s.key(k,[(t if not s.loop and (t<=0 or t>=e-1e-6) else (t+q if s.loop else min(t+q,e-1e-3)),x) for t,x in v],mode)
    def flt(s,x,f,z=1.,r=0.):                # answer of a mass on a spring (f Hz, damping z) to a pull; r=1 gives less delay
        x=np.asarray(x,float); w=2*np.pi*f
        if s.loop: k=2j*np.pi*np.fft.rfftfreq(s.n,1./HZ); return np.fft.irfft(np.fft.rfft(x)*(r*2*z*w*k+w*w)/(k*k+2*z*w*k+w*w),s.n)
        b,a=signal.bilinear([r*2*z*w,w*w],[1,2*z*w,w*w],HZ); return signal.lfilter(b,a,x,zi=signal.lfilter_zi(b,a)*x[0])[0]
    def soft(s,k,f,z=1.,r=0.): s[k]=s.flt(s[k],f,z,r)
    def blur(s,sig=.012,skip=('fx','fy','fz','fa','fp','tp','ik','io')):      # rounds the corners of all keyed curves without delay
        from scipy.ndimage import gaussian_filter1d
        for k,v in list(s.c.items()):
            if np.ndim(v)==1 and len(v)==s.n and base_of(k) not in skip: s.c[k]=gaussian_filter1d(v,sig*HZ,mode='wrap' if s.loop else 'nearest')
    def phys(s,flight=(),up=2.6,lo=.08,mu=1.1,lam=2e-5,iters=5,g=9.81,rest=True,only=None):
        """the keyed poses say where the body wants to be; the ground can only push (lo..up body weights, mu sideways) and a body in the air just falls. Finds the nearest path of the
        centre of mass that obeys, and moves the pelvis along it. This is what makes 245 kg look like 245 kg. only=(t0,t1): changes nothing outside"""
        from scipy.optimize import lsq_linear
        q=HZ//60; h=q/HZ; m=com(*solve(s.c,s.n)[:2]); d=m[::q]; N=len(d); K=N if s.loop else N-1; I=np.eye(N); Z=np.zeros((K+1,N+2)); V=np.zeros((K+1,N+2)); Z[0,0]=1; V[0,1]=1
        for k in range(K): a0=np.r_[0,0,I[k]]; a1=np.r_[0,0,I[(k+1)%N]]; V[k+1]=V[k]+h*(a0+a1)/2; Z[k+1]=Z[k]+h*V[k]+h*h*(2*a0+a1)/6
        t=np.arange(N)*h; fl=np.zeros(N,bool)
        for a,b in flight: fl|=(t>=a-1e-6)&(t<=b+1e-6)
        J=np.zeros((N if s.loop else N-1,N+2)); [J.__setitem__((k,2+(k+1)%N),1/h) or J.__setitem__((k,2+k),-1/h) for k in range(len(J))]; want=np.empty((s.n,3)); W=30.
        for ax in(0,1,2):
            A=[Z[:N],lam*J]; b=[d[:,ax],np.zeros(len(J))]
            if s.loop: A+=[W*(Z[K]-Z[0])[None],W*.05*(V[K]-V[0])[None]]; b+=[[0],[0]]
            else: A+=[W*Z[[0,K]],W*.05*V[[0,K]],2e-3*np.eye(N+2)[[2,N+1]]]; b+=[W*d[[0,K],ax],[0,0],[0,0]]
            lo_=np.full(N+2,-np.inf); hi=np.full(N+2,np.inf); lo_[2:]=np.where(fl,-g-1e-3 if ax==2 else -1e-3,-g*(1-lo) if ax==2 else -mu*g); hi[2:]=np.where(fl,-g+1e-3 if ax==2 else 1e-3,g*(up-1) if ax==2 else mu*g)
            x=lsq_linear(np.concatenate(A),np.concatenate(b),(lo_,hi),lsq_solver='exact',tol=1e-9).x; z,v=Z@x,V@x; f=np.empty(2*K+1); f[::2]=z; f[1::2]=(z[:-1]+z[1:])/2+h*(v[:-1]-v[1:])/8; want[:,ax]=f[:s.n]
        if only: u=ss(only[0],only[0]+.08,s.t)*(1-ss(only[1]-.08,only[1],s.t)); want=m+(want-m)*u[:,None]
        for _ in range(iters):
            e=want-com(*solve(s.c,s.n)[:2]); s.add('px',e[:,0]); s.add('py',-e[:,1]); s.add('pz',e[:,2])
        s.phd=np.abs(want-m).max(0); return want
    def ground(s,bones,w=1.,sink=.012,iters=4,up_only=False):      # puts the lowest flesh of these bones on the ground (a body that lies)
        for _ in range(iters):
            D,X,_a,_b=solve(s.c,s.n); e=-sink-lowest(D,X,bones); s.add('pz',w*(np.maximum(e,0) if up_only else e))
    def attach(s,side,bone,pos,fing,palm,w=1.):          # the hand holds on to a part of the body: knuckles at pos (rest coordinates), fingers and palm along these rest directions; arrays (n,3) or one triple
        i=IX[bone]; f=lambda a:np.broadcast_to(np.asarray(a,float),(s.n,3)); m=np.array((1.,1,1)); D,X,_a,_b=solve(s.c,s.n); K=X[:,i]+np.einsum('nij,nj->ni',D[:,i],f(pos)-H0[i]); y=np.einsum('nij,nj->ni',D[:,i],un(f(fing))); z=np.einsum('nij,nj->ni',D[:,i],un(f(palm))); z=un(z-y*(z*y).sum(1,keepdims=True)); Wm=np.stack([np.cross(y,z),y,z],-1)@np.diag((1.,-1.,-1.)); sg=SG[side]
        a=np.degrees(np.unwrap(RR.from_matrix(Wm).as_euler('ZYX'),axis=0)); w=np.broadcast_to(np.asarray(w,float),(s.n,)).copy()
        for ch,v in(('hx',sg*K[:,0]),('hy',-K[:,1]),('hz',K[:,2]),('ha',sg*a[:,0]),('hr',sg*a[:,1]),('hb',a[:,2]),('ik',w),('io',w)): s.c[ch+'_'+side]=v
    def shift(s,x,d):                        # the same curve d seconds later
        if s.loop: return np.interp((s.t-d)%s.T,np.r_[s.t,s.T],np.r_[x,x[0]])
        return np.interp(s.t-d,s.t,x)
    def dv(s,x):
        if s.loop: return (np.roll(x,-1,0)-np.roll(x,1,0))*HZ/2
        return np.gradient(x,1./HZ,axis=0)
    def noise(s,amp,lo,hi,seed):             # quiet life: a band of slow waves, periodic in a loop, silent at both ends of a single action
        r=np.random.default_rng(seed); T=s.T if s.loop else s.T*2.; a=max(1,int(np.ceil(lo*T))); b=max(a,int(hi*T)); k=np.arange(a,b+1); y=amp*sum(np.sin(2*np.pi*j*s.t/T+r.uniform(0,6.283))*r.uniform(.6,1)/np.sqrt(len(k)) for j in k)
        return y if s.loop else y*ss(0,.15,s.t/s.T)*ss(1,.85,s.t/s.T)
    def step(s,foot,t): s.ev.setdefault('step_'+foot,[]).append(t)
    def pose(s,tails=True,tz=.42,tf=(4.2,3.4,2.8,2.4,2.1,1.9)):
        if not NOFIX:                            # corrections found by an_fix.py
            for ch,free,n,am in fixes().get(s.name,[]):
                s.add(ch,(np.array(am)[:,None]*bumps(s.t,free,n)).sum(0))
        s.info={}; D,X,leaf,p=solve(s.c,s.n,s.info)
        if tails: D,X=tail(s.c,D,X,s.n,s.loop,tf,tz)
        s.D,s.X,s.leaf,s.p=D,X,leaf,p; return D,X
    def fly(s,want,iters=3,ch='pz',ax=2,sg=1.):         # moves the pelvis so that the centre of mass follows the wanted curve
        for _ in range(iters): D,X,_a,_b=solve(s.c,s.n); s.add(ch,sg*(want-com(D,X)[:,ax]))
    def hold(s,want,b='Head',ch='nk',gain=-130.,iters=5,lim=26.):      # bends the neck so that the head keeps the wanted height (or any joint another curve)
        b0=s[ch].copy()
        for _ in range(iters): D,X,_a,_b=solve(s.c,s.n); s[ch]=np.clip(s[ch]+gain*(want-X[:,IX[b],2]),b0-lim,b0+lim)
    def headup(s,least,f=12.,gain=150.,iters=5):          # the neck keeps head and jaw at least this high above the ground
        for _ in range(iters): D,X,_a,_b=solve(s.c,s.n); s.add('nk',s.flt(gain*np.minimum(lowest(D,X,['Head','Jaw'])-least,0),f))
    def save(s,out=None):
        if not hasattr(s,'D'): s.pose()
        k=slice(None,None,SUB); D,X=s.D[k],s.X[k]; F=len(D); q=np.zeros((F,NB,4)); q[...,0]=1
        for i in range(NB):
            j=RG.par[i]
            if NM[i] in s.leaf: q[:,i]=np.broadcast_to(s.leaf[NM[i]],(s.n,4))[k]; continue
            if j>=0: q[:,i]=qv(R0[i].T@tr(D[:,j])@D[:,i]@R0[i])
        q=rigkit.fill_twist(RG,q); sgn=np.sign((q[1:]*q[:-1]).sum(-1)); sgn[sgn==0]=1; q[1:]*=np.cumprod(sgn,0)[...,None]; f=lambda t:round(float(t)*FPS,2); ev={a:sorted(int(round(t*FPS))%(F if s.loop else 10**6) for t in v) for a,v in s.ev.items()}
        meta=dict(loop=bool(s.loop),speed=float(s.speed),fps=FPS,frames=F,seconds=round(s.T,4),events=ev,events_s={a:[round(float(t),3) for t in v] for a,v in s.ev.items()},contacts=[[a,f(b),f(c)] for a,b,c in s.ct],note=(s.note+(' Loop: frame %d equals frame 0 and is not stored, add it on export.'%F if s.loop else '')).strip())
        meta.update(getattr(s,'meta',{}))
        os.makedirs(HERE+'clips',exist_ok=True); np.savez(out or HERE+'clips/%s.npz'%s.name,names=np.array(NM),q=q.astype(np.float32),p=s.p[k].astype(np.float32),meta=json.dumps(meta)); s.q=q; return s
def grf(c,hits,g=9.81):
    """height of the centre of mass that the ground forces of these contacts give: hits = [(touch down s, lift off s, share)], half-sine pushes. Loops only. Returns (height around 0, force in body weights)"""
    a=np.zeros(c.n)
    for t0,t1,w in hits: u=((c.t-t0)%c.T)/(t1-t0); a+=np.where(u<1,np.sin(np.pi*np.clip(u,0,1)),0)*w*np.pi/2/(t1-t0)
    a*=1./a.mean(); f=np.fft.rfft((a-1)*g); k=2j*np.pi*np.fft.rfftfreq(c.n,1./HZ); k[0]=1; f=f/(k*k); f[0]=0; return np.fft.irfft(f,c.n),a
if __name__=='__main__':
    D,X,leaf,p=solve({},1); e=np.linalg.norm(X[0]-H0,axis=1); a=np.degrees(np.linalg.norm(lg(D[0]),axis=1)); print('mass',KG,'rest centre',com(D,X)[0].round(3),'leg max',round(LMAX,3)); print('rest pose rebuilt from the controls, worst place',NM[e.argmax()],e.max().round(4),'worst turn',NM[a.argmax()],a.max().round(2)); print([(NM[i],round(float(e[i]),3),round(float(a[i]),1)) for i in np.argsort(-a)[:8]]); print('leg table falls',bool((np.diff(LD)<0).all()),LD[0].round(3),LD[-1].round(3))
