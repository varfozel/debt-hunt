"""ladder and cart at rest"""
from acts import *
RUNG,LADY=.31,-.34      # rungs of the game's ladder and how far in front of the root their line is (CampaignBodies.Climb)
def palm(tr,k,p,along,back,pole,w=1.):
    """closed or open hand: the middle of the grip at p, along = way out of the thumb side, back = where the palm faces"""
    P=tr.P; n=tr.n; H=np.broadcast_to(grip(P,k,along,back,'HandProp_'),(n,3,3)); place(tr,k,np.broadcast_to(p,(n,3))-mv(H,P.J['HandProp_'+k[0]]-P.J[k+'Hand']),pole,H,w)
def limb(ph,T,v,at,duty,z0,back,over):
    """height and distance from the ladder of a hand or a foot: rides down with the rung, swings up two rungs"""
    x=(ph-at)%1; st=x<duty; u=np.clip((x-duty)/(1-duty),0,1); TS=(1-duty)*T; z1=z0-v*duty*T; k=np.array([0,.30,.72,1.])*TS; Z_=CubicSpline(k,[z1,z1+.20*(z0-z1),z0+over,z0],bc_type=((1,-v),(1,-v)))(u*TS); Y_=CubicSpline(np.array([0,.32,.74,1.]),[0,back,back*.55,0],bc_type=((1,0.),(1,-back*.6)))(u); return np.where(st,z0-v*x*T,Z_),np.where(st,0,np.maximum(Y_,0)),st,u
@clip('Climb',20,True,feet=False)
def climb(a):
    P=a.P; n=a.n; T=a.T; v=2*RUNG/T; ph=a.t/T; q=P.L/.9; tr=Track(P,n); d=.60; dh=.64; c=a.b; sz=P.J['LeftUpperArm'][2]
    zt=.415; hipj=.96*P.L; hy=.035; rel=zt-2*RUNG*d+P.J['LeftFoot'][2]; hz=rel+np.sqrt(hipj**2-(abs(LADY)+hy-.115)**2)-P.hipz      # the lower leg is nearly straight when it leaves the rung
    w=lambda A,at,m=1:wave(ph*m,A,at*m); root=np.stack([w(.022,.32),hy+w(.012,.10,2),hz+w(.012,.42,2)],-1); G=ypr(w(5.,.05),2.+w(1.5,.2,2),w(4.,.30)); C=ypr(w(-6.,.05),4.+w(1.5,.3,2),w(-5.,.28)); H=ypr(w(3.,.05),-15.+w(2.,.3,2),w(-1.5,.3)); tr.hips(root,G); tr.torso(C,c['share']); tr.head(H,c['neck'],6.)
    on={}
    for i,k in enumerate(SIDES):
        g=SG[k]; o=P.sole[k]; J=P.J; z,y,st,u=limb(ph,T,v,.5*i,d,zt,.135,.035); on[k]=st; x=(ph-.5*i)%1; pit=np.where(st,3-11*np.clip(x/d,0,1),curve(u,[(0,-8),(.34,-26),(.74,7),(1,3)])); s=o['heel']*.30+o['ball']*.70; yaw=g*6.-o['yaw']*0; R=rot(Z,yaw-o['yaw']+o['yaw']); Gf=R@rot(o['lat'],-pit); p=np.stack([full(g*.105,n),LADY+y,z+.016],-1); A=p+mv(Gf,J[k+'Foot']-s); Gt=Gf@rot(o['lat'],np.where(st,-5,8.)); pole=mv(rot(Z,g*26.),FWD); tr.leg_ik(k,A,pole); tr.put(k+'Foot',Gf); tr.put(k+'Toes',Gt)
    shz=sz+hz; kk=int(np.round((shz+.24-zt)/RUNG)); kk=max(kk,3); zh0=zt+kk*RUNG
    for i,k in enumerate(SIDES):
        g=SG[k]; at=.5*(1-i)-.045; z,y,st,u=limb(ph,T,v,at%1,dh,zh0+v*.045*T,.075,.045); x=(ph-at)%1; op=np.where(st,0,np.sin(np.pi*np.clip(u,0,1))**1.2); tr.clavicle(k,8+w(6,at+.02),9+w(5,at+.02)); tr.put(k+'UpperArm'); e=np.where(st,np.clip(x/dh,0,1),1-u); b=np.stack([0*e,-np.cos(np.radians(24+36*e)),-np.sin(np.radians(24+36*e))],-1); p=np.stack([full(g*.165,n),LADY+y-.004,z],-1); h=grip(P,k,np.array([-g,0,0.]),b,'HandProp_'); W=p-mv(h,P.J['HandProp_'+k[0]]-P.J[k+'Hand']); tr.fing[k]=(.8,0.,.85); cu=.78-.45*op; tr.arm_ik(k,W,np.array([g*.60,.40,-.70]),h); tr.fingers(k,[cu*.9,cu,cu*1.04,cu*1.06],op*.4,.85-.5*op); a.reach=max(getattr(a,'reach',0),float(tr.reach.max()))
    a.meta=dict(contactL=[],contactR=[],climb=v,ladder=LADY,rung=RUNG,rung0=float(zt%RUNG),handtop=round(float(zh0+v*.045*T),3),steps=[[0,'L'],[a.frames//2,'R']],hands=[[int(round(((.5-.045)%1)*a.frames)),'L'],[int(round((-.045%1)*a.frames))%a.frames,'R']]); gait.loose(tr,a.dt,True); return tr
@clip('PullCartIdle',120,True)
def pullcartidle(a):
    import store
    P=a.P; c=a.b; a.breathe(2,1.3); e=dict(d1=.12,d3=.13).get(P.id,.24); shift(a,[-e,(1.1,1.0,e),(2.9,.9,-e)],2.4 if P.id!='d1' else 1.6); a['tp']=26. if P.id!='col' else 20.; a['pp']=9.; a['fore']=6.; a['hp']=6.; a['kmin']=c['kmin']+(21 if P.id=='d1' else 14); look(a,[(.5,.5,-22,1),(1.7,.6,18,-1),(2.9,.6,0,0)],.10,.03); a['ahead']=.055
    try: back=float(store.load(P.id,'PullCart').root[:,1].mean())
    except Exception: back=.2
    back+=dict(d1=.015,d2=.01,d4=.05).get(P.id,0.); sx=dict(d1=.312,d2=.292).get(P.id,.285); by=.032 if P.id=='d3' else 0.; a.meta=dict(back=round(back,3))
    for k in SIDES: a['fy'+k]=c['fy'+k]-back+(.10 if k=='Left' else -.08); a['curl'+k]=.72
    a['fpRight']=0.
    def h(s,tr):
        s.pull=0
        for k in SIDES:
            g=SG[k]; H=grip(P,k,[0,-.97,.24],[-g,.10,-.12]); W=np.array([g*sx-by,.45,.86])-H@(P.J['HandProp_'+k[0]]-P.J[k+'Hand']); tr.fing[k]=([.62,.7,.74,.76],0.,.95); tr.arm_ik(k,W,np.array([g*(.8 if P.id=='d3' else .5),.8,.15]),np.broadcast_to(H,(s.n,3,3))); s.pull=max(s.pull,float(tr.reach.max()))
    r=a.go(h); a.err=max(a.err,a.pull); d=np.array([by,0,0]); r.root=r.root+d; r.Q={b:q+d for b,q in r.Q.items()}; return r
