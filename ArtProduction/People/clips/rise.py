"""GetUp: from the last pose of Death to standing at the root. Hands push the chest up, the hips swing up over the knees,
one foot is set under the body, the hands leave the ground (or push on the knee), the body rises and staggers back to its place."""
from acts import *
from scipy.spatial.transform import RotationSpline
def rsp(t,ks):
    """rotation keys (time, matrix): goes through all of them, rests at equal neighbours, never swings past a key"""
    T=np.array([k[0] for k in ks],float); M=np.stack([np.asarray(k[1],float) for k in ks]); m=len(T); h=np.diff(T); v=np.stack([log(M[i].T@M[i+1])/h[i] for i in range(m-1)]); w=np.zeros((m,3))
    for i in range(1,m-1):
        a,b=np.linalg.norm(v[i-1]),np.linalg.norm(v[i])
        if a>1e-6 and b>1e-6: c=max(0.,v[i-1]@v[i]/(a*b)); w1,w2=2*h[i]+h[i-1],h[i]+2*h[i-1]; w[i]=unit(v[i-1]/a+v[i]/b)*(w1+w2)/(w1/a+w2/b)*c
    t=np.clip(t,T[0],T[-1]); k=np.clip(np.searchsorted(T,t,side='right')-1,0,m-2); u=(t-T[k])/h[k]; P0_=M[k]; P3=M[k+1]; P1=P0_@exp(w[k]*(h[k]/3)[:,None]); P2=P3@exp(-w[k+1]*(h[k]/3)[:,None]); a,b,c=mix(P0_,P1,u),mix(P1,P2,u),mix(P2,P3,u); return mix(mix(a,b,u),mix(b,c,u),u)
def psp(t,ks,kind='cubic'): return curve(t,[(a,np.array(b,float)) for a,b in ks],kind=kind)
def heading(G): u=G@Z; return float(np.degrees(np.arctan2(u[0],-u[1])))
def yawR(h,v): return mv(rot(Z,h),np.asarray(v,float))
def floorpole(c,H,A,ref,K0,kz,dt,tau=.11,free=None):
    """where the knee (elbow) points: starts where it lies (K0), turns towards ref with the time tau, and slides along the ground instead of sinking under kz"""
    n=len(H); ref=np.broadcast_to(ref,(n,3)); o=np.zeros((n,3)); z=np.zeros(n); p=K0-H[0]; fr=np.ones(n) if free is None else free
    for i in range(n):
        d=A[i]-H[i]; r=np.linalg.norm(d); u=d/r; m=min(max(r,abs(c.l1-c.l2)*1.01+1e-4),c.len*.9995); a=(c.l1**2+m*m-c.l2**2)/(2*m); b=np.sqrt(max(c.l1**2-a*a,1e-9)); C=H[i]+u*a; q=lambda x:unit(x-u*(x@u)); p=q(p); e=q(ref[i]); ang=np.arctan2(np.cross(p,e)@u,p@e); p=mv(rot(u,np.degrees(ang*(1-np.exp(-dt/tau*fr[i])))),p)
        if C[2]+b*p[2]<kz:
            e2=np.cross(u,p); R=np.hypot(p[2],e2[2]); f0=np.arctan2(e2[2],p[2]); w=np.arccos(np.clip((kz-C[2])/max(b*R,1e-9),-1,1)); f=[(x+np.pi)%(2*np.pi)-np.pi for x in(f0+w,f0-w)]; f=min(f,key=abs); p=p*np.cos(f)+e2*np.sin(f)
        o[i]=p; z[i]=C[2]+b*p[2]
    return o,z
TOES=56.      # how far the toes bend in a boot when a person kneels on them
HOW=dict(      # hand: which hand pushes on which knee; steps: when the second and the first foot go back; pace of the push
 d1=dict(knee=1.,hz=.0,high=.60,lag=.05,half=.30),d2=dict(knee=0.,hz=.0,high=.66,lag=.03),d3=dict(knee=1.,hz=.0,high=.62,lag=.04,half=.25),d4=dict(knee=0.,hz=.0,high=.68,lag=.02,out=.17,half=.25),col=dict(knee=1.,hz=0.,high=.62,lag=.05))
def rise(a):
    import store
    P=a.P; t=a.t; n=a.n; c=a.b; w=HOW[P.id]; L=P.L; D=store.load(P.id,'Death',P); D.finish(); q0=lambda b:D.Q[b][-1]; R0=lambda b:D.G[b][-1]; s=Act(P,2); s.quiet=0.; I=s.go(); I.finish(); st=s.stand; mid=.5*(P.J['LeftUpperLeg']+P.J['RightUpperLeg']); J=P.J['Hips']
    h0=heading(R0('UpperChest')); hp=lambda b,G,r:J+r+G@(mid-J); p0=hp(0,R0('Hips'),D.root[-1]); pE=hp(0,I.G['Hips'][0],I.root[0]); fd=yawR(h0,FWD); K0={k:q0(k+'LowerLeg') for k in SIDES}; A0={k:q0(k+'Foot') for k in SIDES}; km=.5*(K0['Left']+K0['Right']); km[2]=.065
    first=max(SIDES,key=lambda k:A0[k]@fd); second=OTHER[first]; hy=psp(t,[(0,h0),(.45,h0),(.8,h0*.82),(1.1,h0*.45),(1.42,h0*.10),(1.62,0),(1.8,0)],'pchip'); H=lambda x:float(np.interp(x,t,hy))
    # hips: swing about the knees, then back over the feet
    d0=p0-km; r0=np.linalg.norm(d0); l1=P.leg['Left'].l1; up=unit(Z*1.-fd*.10); ang=np.degrees(np.arccos(np.clip(unit(d0)@up,-1,1))); ax=unit(np.cross(unit(d0),up)); arc=lambda f:km+rot(ax,ang*f)@unit(d0)*(r0+(l1*.985-r0)*f)
    g1,g2=SG[first],SG[second]; side=lambda h,g:yawR(h,[g,0,0]); feetmid=.5*(A0['Left']+A0['Right'])*[1,1,0]; f1=A0[first]*[1,1,0]*.55+(feetmid+side(h0*.5,g1)*.115)*.45; f2=A0[second]*[1,1,0]; e1,e2=st[first][0]*[1,1,0],st[second][0]*[1,1,0]
    squat=.6*f1+.4*f2; ks=[(0,p0),(.12,p0+[0,0,.004]),(.30,arc(.20)),(.50,arc(.66)),(.70,arc(.99)),(.98,squat*[1,1,0]+fd*.13+Z*w['high']*L),(1.22,f1*.75+e2*.25+Z*L*.80),(1.44,f1*.25+e2*.75-Z*0+Z*(pE[2]-.055)),(1.66,pE-[0,0,.004]),(1.8,pE)]; p=psp(t,ks)
    Gh=rsp(t,[(0,R0('Hips')),(.28,ypr(h0,84,0)),(.68,ypr(H(.68),76,0)),(.98,ypr(H(.98),70,0)),(1.22,ypr(H(1.22),44,0)),(1.46,ypr(H(1.46),15,0)),(1.7,I.G['Hips'][0]),(1.8,I.G['Hips'][0])])
    Gc=rsp(t,[(0,R0('UpperChest')),(.28,ypr(h0,80,0)),(.52,ypr(H(.52),70,g1*4)),(.80,ypr(H(.80),74,g1*3)),(1.02,ypr(H(1.02)*.9,74,g1*5)),(1.26,ypr(H(1.26)*.8,56,g1*3)),(1.48,ypr(H(1.48),25,-g1*2)),(1.70,I.G['UpperChest'][0]),(1.8,I.G['UpperChest'][0])])
    Gd=rsp(t,[(0,R0('Head')),(.25,ypr(h0,70,0)),(.55,ypr(H(.55)*.9,42,g2*3)),(.9,ypr(H(.9)*.6,48,0)),(1.2,ypr(H(1.2)*.3,38,0)),(1.45,ypr(0,16,0)),(1.7,I.G['Head'][0]),(1.8,I.G['Head'][0])])
    # feet: toes tucked under, then flat, then one after the other to where the person stands
    def feet(kn):
        F={}
        for k in SIDES:
            g=SG[k]; o=P.sole[k]; fa=g*np.asarray(c['fa'+k]); tk=-68.; v=kn[k]-A0[k]; y0=np.degrees(np.arctan2(v[:,0],-v[:,1])); y0=smooth(np.unwrap(np.radians(y0))*180/np.pi,a.dt,.03,False); y0=y0-o['yaw']*0; An,_,_=foot(P,k,np.zeros((n,3)),y0,np.full(n,tk),TOES); pt=A0[k]*[1,1,0]-An*[1,1,0]; fin=st[k][0]*[1,1,0]; z0=P.J[k+'Foot'][2]
            if k==first: t0,t1=.72,.96; tg=f1; yg=h0*.45+g*8; pi=[(0,tk),(.70,tk),(.86,-52),(1.0,-35),(1.14,-19),(1.28,-5),(1.37,-2),(1.45,-24),(1.56,2),(1.64,0),(1.8,0)]; sw=[(.72,.96,.05),(1.40,1.63,.055)]
            else: t0,t1=1.13,1.37; tg=fin; yg=fa; pi=[(0,tk),(.75,tk),(1.05,-44),(1.15,-40),(1.28,-14),(1.38,-4),(1.46,0),(1.8,0)]; sw=[(1.13,1.37,.055)]
            i0=np.argmin(np.abs(t-(t0-.10))); x=ss((t-t0)/(t1-t0)); hold_=np.minimum(np.arange(n),i0); y_=y0[hold_]; p_=pt[hold_]; ya=y_+(yg-y_)*x; pp=p_+(tg-p_)*x[:,None]
            if k==first: x=ss((t-1.40)/.23); ya=ya+(fa-ya)*x; pp=pp+(fin-pp)*x[:,None]
            pp=pp*[1,1,0]+[0,0,z0]
            for u,v_,hh in sw: x=np.clip((t-u)/(v_-u),0,1); pp[:,2]+=hh*np.sin(np.pi*x**.85)**2
            pt_=psp(t,pi,'pchip'); pt_=np.minimum(pt_,smooth(np.minimum(pt_,37.-lean[k]),a.dt,.012,False)) if k in lean else pt_; F[k]=foot(P,k,pp,ya,pt_,TOES)+(ya+o['yaw'],pp)      # the shin leans over the boot: the heel stays up as long as the ankle needs it
        return F
    kn={k:np.broadcast_to(K0[k],(n,3)) for k in SIDES}; lean={}
    # hands: beside the chest under the shoulders of the crawling body
    tr=Track(P,n); root=p-J-mv(Gh,mid-J); pin={}; k1=np.argmin(np.abs(t-.68))
    W0={k:q0(k+'Hand') for k in SIDES}; hw={k:np.zeros(n) for k in SIDES}; near={}
    for it in range(6):
        F=feet(kn); a.stand={k:F[k][4] for k in SIDES}; tr.hips(root,Gh); tr.torso(Gc,c['share']); tr.head(Gd,c['neck'],c['fore'])
        for i,k in enumerate(SIDES):
            g=SG[k]; e=c; td=.34+w['lag']*(1 if k==first else -1); bend=ss((1.62-t)/.35); tr.clavicle(k,c['up'+k]+5*bend,c['fw'+k]+6*bend); tr.arm_fk(k,rot(Z,hy),c['flex'+k]+bend*8,c['abd'+k]+bend*7,c['turn'+k]+bend*8,c['elbow'+k]+bend*20,c['pron'+k],c['wrist'+k],c['dev'+k])
            if it==0 or k not in pin:
                S=tr.at(k+'Shoulder',P.J[k+'UpperArm'])[k1]; pin[k]=S*[1,1,0]+yawR(h0*.85,[g*.045,-.045,0])+[0,0,.072]
                # the trunk also moves sideways until it is over the knees: where that place is still under the chest, the hand first goes to the ground beside the chest and steps in later
                kd=np.argmin(np.abs(t-td)); C=.5*(tr.Q['Chest'][kd]+tr.Q['UpperChest'][kd]); hc=heading(tr.G['UpperChest'][kd]); o_=yawR(hc,[g,0,0]); need=w.get('half',.27)
                if (pin[k]-C)@o_<need-.03: near[k]=(C*[1,1,0]+o_*need+yawR(hc,FWD)*w.get('ahead',.06)+[0,0,.072],o_)
            tl=.98+(.05 if k==first else -.06); W=W0[k]; X=pin[k]; out=side(h0,g); via=.5*(W+X)+out*w.get('out',.09)+[0,0,.165]; path=psp(t,[(0,W),(.07,W+[0,0,.004]),(td*.58,via),(td,X),(1.8,X)],'pchip')
            if k in near: N,o_=near[k]; path=psp(t,[(0,W),(.06,W+[0,0,.004]),(td*.56,.5*(W+N)+o_*w.get('round',.13)+[0,0,.12]),(td-.03,N),(.45,N),(.535,.5*(N+X)+[0,0,.055]),(.62,X),(1.8,X)],'pchip')
            path[:,2]=np.where(t<td,np.maximum(path[:,2],.05),path[:,2]); flat=grip(P,k,yawR(h0*.85+g*14,[-g,0,0]),[0,0,-1.],'HandProp_'); Gp=rsp(t,[(0,R0(k+'Hand')),(td*.95,flat),(1.8,flat)]); po=yawR(h0*.85,[g*.62,.62,.35]); wl=1-ss((t-tl)/.36)
            if w['knee'] and k==first:
                kp=tr.at(first+'UpperLeg',P.J[first+'LowerLeg']) if it else np.broadcast_to(f1+[0,-.2,.45],(n,3)); th=unit(kp-tr.at('Hips',P.J[first+'UpperLeg'])) if it else np.broadcast_to(unit(np.array([0,-1.,0])),(n,3)); tgt=kp-th*.07+mv(rot(Z,hy),np.array([g*.035,.03,.125])); on=ss((t-1.02)/.16)*ss((1.50-t)/.20); path=path*(1-ss((t-.95)/.25))[:,None]+tgt*ss((t-.95)/.25)[:,None]; kg=grip(P,k,mv(rot(Z,hy),np.array([-g*.9,-.35,0.])),np.stack([0*t,0*t-.35,0*t-.94],-1),'HandProp_'); Gp=mix(Gp,kg,ss((t-.95)/.25)); wl=1-ss((t-1.40)/.26)
            hw[k]=wl; Wm=tr.Q[k+'Hand']+(path-tr.Q[k+'Hand'])*wl[:,None]; po,_=floorpole(P.arm[k],tr.at(k+'Shoulder',P.J[k+'UpperArm']),Wm,mix_dir(tr.Q[k+'LowerArm']-.5*(tr.at(k+'Shoulder',P.J[k+'UpperArm'])+tr.Q[k+'Hand']),np.broadcast_to(po,(n,3)),wl),q0(k+'LowerArm'),.045,a.dt,.07); tr.arm_ik(k,Wm,po,mix(tr.G[k+'Hand'],Gp,wl)); rl=T_(tr.G[k+'LowerArm'])@tr.G[k+'Hand']; lv=log(rl); lm=np.linalg.norm(lv,axis=1); tr.put(k+'Hand',tr.G[k+'LowerArm']@exp(lv*np.minimum(1,(88+12*np.tanh((lm-88)/24))/np.maximum(lm,88))[:,None])); [tr.G.pop(q,None) for q in ('HandProp_'+k[0],'Hand_'+k[0])]; cu=psp(t,[(0,.34 if k=='Left' else .42),(td,.10),(tl,.12),(1.5,c['curl'+k]),(1.8,c['curl'+k])],'pchip'); tr.fingers(k,[cu*.86,cu,cu*1.06,cu*1.1],.5*ss((t-.2)/.2)*ss((1.2-t)/.3),cu*.9)
        a.knee={}
        for k in SIDES:
            A,Gf,Gt,yaw,_=F[k]; g=SG[k]; H_=tr.at('Hips',P.J[k+'UpperLeg']); low=ss((1.05-t)/.35)[:,None]; kn_=yaw*.75+g*(np.asarray(c['kn'+k]))+.25*log(Gh)[:,2]*0; po=mv(rot(Z,kn_+g*6*low[:,0]),FWD)-Z*low*1.2; po,kz=floorpole(P.leg[k],H_,A,po,K0[k],.062,a.dt,.10); a.knee[k]=kz; b,o=tr.leg_ik(k,A,po); a.over=max(getattr(a,'over',0),float(o.max())); tr.put(k+'Foot',Gf); tr.put(k+'Toes',Gt); kn[k]=tr.Q[k+'LowerLeg'].copy(); v=kn[k]-tr.Q[k+'Foot']; u=mv(rot(Z,yaw),FWD); lean[k]=np.degrees(np.arctan2((v*u).sum(1),v[:,2]))
        com=tr.com(); wc=ss((t-1.02)/.2); cE=I.com()[0]; want=psp(t,[(0,com[np.argmin(np.abs(t-1.02))][:2]),(1.02,com[np.argmin(np.abs(t-1.02))][:2]),(1.20,(f1+yawR(H(1.2),[0,-.06,0]))[:2]*.85+e2[:2]*.15),(1.42,(e2+yawR(0,[0,-.04,0]))[:2]*.72+f1[:2]*.28),(1.62,cE[:2]),(1.8,cE[:2])],'pchip'); want=smooth(want,a.dt,.03,False)
        if it<5: root=root.copy(); root[:,:2]+=smooth((want-com[:,:2])*wc[:,None],a.dt,.02,False)
    # the first moments are still the dead pose
    z=mj(t/.30); L1=tr.L(); L0=D.L(); o=Track(P,n); o.hips(D.root[-1]*(1-z)[:,None]+root*z[:,None],mix(np.broadcast_to(R0('Hips'),(n,3,3)),np.asarray(Gh),z))
    for b in NAMES:
        if b!='Hips': o.turn(b,mix(np.broadcast_to(L0[b][-1],(n,3,3)),np.broadcast_to(L1[b],(n,3,3)),z))
    a.lifted=unsink(o,a.dt); a.info=dict(h0=h0,first=first,over=a.over,com=np.abs((want-com[:,:2])*wc[:,None]).max()); gait.loose(o,a.dt,False); return o
