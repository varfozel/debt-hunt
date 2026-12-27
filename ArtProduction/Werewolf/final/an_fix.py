"""Small corrections found by least squares: short soft bumps on chosen channels, so that joints stay inside their limits, limbs outside each other and above the ground.
an_fix.py Clip ...   reads SPEC, writes an_fix.json; Clip.pose() adds them. Same limits and capsules as an_check.py, with a little more margin.
SPEC: clip -> list of (channels, (from, to) seconds in which they may change, number of bumps (0 = one constant value))"""
import sys,json,os
import numpy as np
import an_core as A
from an_core import *
import an_check as K
REACH=dict(fx=.07,fy=.07,fz=.05,fa=14.,fo=12.,fp=16.,tp=14.,kn=14.,kr=12.,hk=8.,hx=.06,hy=.06,hz=.04,ha=16.,hb=16.,hr=20.,tw=30.,ab=10.,sw=10.,hf=14.,hd=14.,px=.035,py=.035,pz=.035,ppi=6.,pro=6.,pya=8.,cya=7.,cro=5.,cpi=5.,ny=8.,nk=6.,hya=6.,hro=6.,su=.03,so=.03,sf=.03,c1=12.,c2=12.,c3=12.,ff=.4)
LEGS=lambda s:['fx_'+s,'fy_'+s,'fz_'+s,'fa_'+s,'fp_'+s,'tp_'+s]
ARMS=lambda s:['hx_'+s,'hy_'+s,'hz_'+s,'tw_'+s]
SPEC=dict(
  WakeUp=[(LEGS('R')+['fo_R'],(.38,.66),3),(LEGS('L')+['fo_L'],(.54,.98),4),(['kn_R','kr_R','kn_L','kr_L'],(.30,1.20),5),(['px','py','pz','pro','pya'],(.40,1.05),3),(ARMS('R'),(.40,.62),2),(['ny','nk'],(.10,.45),2)],
  Death=[(LEGS('L')+['fo_L'],(.98,1.54),5),(LEGS('R')+['fo_R'],(1.10,1.58),4),(['kn_R','kr_R','kn_L','kr_L','hk_L','hk_R'],(.80,1.56),5),(ARMS('R')+['hb_R','ha_R'],(1.15,1.48),4),(['pz','pro','px'],(1.16,1.62),4)],
  TurnLeft90=[(LEGS('L')+['fo_L'],(.07,.35),3),(LEGS('R')+['fo_R'],(.33,.61),3),(['kn_R','kn_L'],(.02,.68),4),(['px','py','pro','pya','ppi'],(.03,.67),3)],
  TurnRight90=[(LEGS('R')+['fo_R'],(.07,.35),3),(LEGS('L')+['fo_L'],(.33,.61),3),(['kn_R','kn_L'],(.02,.68),4),(['px','py','pro','pya','ppi'],(.03,.67),3)],
  Retreat=[(['ny','nk','cya'],(.85,1.75),4),(ARMS('R'),(1.30,1.62),3),(ARMS('L'),(1.36,1.72),3),(['kn_L','fp_L','tp_L'],(2.05,2.30),2)],
  StunnedLoop=[([k+'_'+s for s in 'RL' for k in('hx','hy','hz','ha','hb','hr','tw')],(0,0),0),([k+'_'+s for s in 'RL' for k in('hx','hy','hz','hb','hr')],(.35,2.35),6)],
  StunRecover=[([k+'_'+s for s in 'RL' for k in('hx','hy','hz','hb')],(-.1,.34),3)],
  Sleep=[(['fx_L','fy_L','fz_L','fp_L','tp_L','kn_L','kr_L','hz_R'],(0,0),0)],
  DoorBash=[(['tw_R','ab_R','hx_R'],(.36,.78),3),(['hx_L','hz_L','tw_L'],(.40,.95),3)],
)
def limb(D,X):
    """how far everything is outside its limits: (n, items), 1 = 4 degrees or 8 mm; labels"""
    o=[]; lab=[]; N=len(D)
    for n in WATCH:
        i=IX[n]; a,b,sd,tw=K.LIM[n[:-2] if n[-2:] in('_R','_L') else n]; M=R0[i].T@tr(D[:,PAR[i]])@D[:,i]@R0[i]; y=M[:,:,1]; be=np.degrees(np.arctan2(y[:,2],y[:,1])); s=np.degrees(np.arcsin(np.clip(-y[:,0],-1,1))); q=qv(M); t=np.abs(rigkit.ytwist(q*np.sign(q[:,:1]+1e-12)))
        for nm,v in(('bend+',be-b+2),('bend-',a+2-be),('side',np.abs(s)-sd+2),('twist',t-tw+2)): o.append(np.clip(v,0,60)/4.); lab.append(n+' '+nm)
    J=lambda n:X[:,IX[n]]; T=lambda n:X[:,IX[n]]+(D[:,IX[n]]@R0[IX[n]])[:,:,1]*RG.len[IX[n]]; z=lambda n,k:(D[:,IX[n]]@R0[IX[n]])[:,:,2]*k; ch=(J('Spine_02')+z('Spine_02',-.05),T('Spine_03')+z('Spine_03',-.08)); be=(J('Pelvis'),ch[0]); H=lambda a,b,s:(J(a+s),J(b+s))
    def hit(nm,A_,B_,r,al): o.append(np.maximum(r-segd(*A_,*B_)-al,0)/.008); lab.append(nm)
    for s in 'RL':
        p='L' if s=='R' else 'R'
        for a,A_,ra in(('forearm_',H('Forearm_','Hand_',s),.05),('hand_',(J('Hand_'+s),T('Middle_01_'+s)),.045)):
            for b,B_,rb in(('chest',ch,.20),('belly',be,.17),('thigh',H('Thigh_','Calf_',s),.115),('thigh2',H('Thigh_','Calf_',p),.115),('shin',H('Calf_','Hock_',s),.075),('shin2',H('Calf_','Hock_',p),.075),('meta',H('Hock_','Paw_',s),.05),('head',(J('Head'),T('Head')),.11),('hand2',(J('Hand_'+p),T('Middle_01_'+p)),.045),('fore2',H('Forearm_','Hand_',p),.05)): hit(a+s+' '+b,A_,B_,ra+rb,.013)
    hit('feet',H('Hock_','Paw_','R'),H('Hock_','Paw_','L'),.10,0.); hit('shins',H('Calf_','Hock_','R'),H('Calf_','Hock_','L'),.15,.002)
    for s in 'RL':
        for n in('Calf_','Hock_','Paw_','Toe_1_','Toe_4_','Forearm_','Hand_','Pinky_03_','Middle_03_','Pinky_01_'): o.append(np.maximum(-.008-lowest(D,X,[n+s]),0)/.008); lab.append('ground '+n+s)
        o.append(np.maximum(-.020-lowest(D,X,['Thigh_'+s]),0)/.008); lab.append('ground Thigh_'+s)          # a thigh that lies is flattened a little
    return np.stack(o,1),lab
PAR=RG.par; WATCH=[n for n in NM if (n[:-2] if n[-2:] in('_R','_L') else n) in('Neck_01','Neck_02','Head','Hand','Thigh','Calf','Hock','Paw')]
WATCHUP=dict(DoorBash=['UpperArm_R','UpperArm_L'],Death=['UpperArm_R'])
def tune(name,fn,keep=.22,rounds=9,fps=30):
    global WATCH; w0=WATCH; WATCH=WATCH+WATCHUP.get(name,[]); c=fn(); sp=SPEC[name]; q=HZ//fps; ts=[f for a,f,n in sp if n]; lo=max(min(a for a,b in ts)-.06,0) if not any(n==0 for *_,n in sp) else 0; hi=min(max(b for a,b in ts)+.06,c.T) if not any(n==0 for *_,n in sp) else c.T
    k=np.arange(int(round(lo*HZ/q))*q,min(int(hi*HZ)+1,c.n),q); t=c.t[k]; C={a:np.asarray(v)[k] if np.ndim(v)==1 and len(v)==c.n else v for a,v in c.c.items()}
    for chs,_,_ in sp:
        for a in chs: C[a]=np.asarray(c[a])[k]
    V=[(a,b,REACH[base_of(a)]) for chs,f,n in sp for a in chs for b in bumps(t,f,n)]; d=len(V); m=len(k)
    def res(Xs):                                    # (P,d) -> (P,residuals)
        out=[]; step=max(1,2400//m)
        for u in range(0,len(Xs),step):
            Y=Xs[u:u+step]; P=len(Y); Q={a:np.tile(v,P) if np.ndim(v)==1 and len(v)==m else v for a,v in C.items()}
            for j,(a,b,r) in enumerate(V): Q[a]=Q[a]+(Y[:,j,None]*r*b[None]).ravel()
            D,X,_a,_b=solve(Q,P*m); e,lab=limb(D,X); res.lab=lab; out.append(np.c_[e.reshape(P,-1),keep*Y])
        return np.concatenate(out)
    x=np.zeros(d); r=res(x[None])[0]; e0=r[:-d].reshape(m,-1); say=lambda e:', '.join('%s %.0f%s(f%d)'%(res.lab[j],e[:,j].max()*(4 if ' bend' in res.lab[j] or 'side' in res.lab[j] or 'twist' in res.lab[j] else 8),'' ,round(t[e[:,j].argmax()]*30)) for j in np.argsort(-e.max(0))[:9] if e[:,j].max()>.15); print(name,d,'values,',m,'frames | before %.1f:'%(r@r),say(e0),flush=True)
    for it in range(rounds):
        h=.06; J=(res(x[None]+h*np.eye(d))-r)/h; g=J@r; H=J@J.T; tr_=[x-np.linalg.solve(H+l*np.diag(np.diag(H)+.02),g) for l in(.01,.05,.2,.8,3.,12.)]; tr_=[np.clip(y,-1.6,1.6) for y in tr_]+[x+.5*(np.clip(y,-1.6,1.6)-x) for y in tr_[:3]]; R=res(np.array(tr_)); s=(R*R).sum(1); j=int(s.argmin())
        if s[j]>=(r@r)*.997: break
        x,r=tr_[j],R[j]
    print('   after %.1f (%d rounds):'%(r@r,it+1),say(r[:-d].reshape(m,-1)) or 'clean','| largest change',', '.join('%s %.3g'%(V[j][0],x[j]*V[j][2]) for j in np.argsort(-np.abs(x))[:6]),flush=True); WATCH=w0
    out=[]; j=0
    for chs,f,n in sp:
        for a in chs: u=max(n,1); out.append([a,list(f),n,[round(float(v*REACH[base_of(a)]),4) for v in x[j:j+u]]]); j+=u
    return out
if __name__=='__main__':
    A.NOFIX=True
    import an_gait,an_acts,an_acts2,an_acts3
    P=A.HERE+'an_fix.json'; F=json.load(open(P)) if os.path.exists(P) else {}
    for n in sys.argv[1:] or SPEC:
        fn=next(getattr(m,n) for m in(an_gait,an_acts,an_acts2,an_acts3) if hasattr(m,n)); F[n]=tune(n,fn); F=dict(json.load(open(P)) if os.path.exists(P) else {},**{n:F[n]}); json.dump(F,open(P,'w'),indent=0)
