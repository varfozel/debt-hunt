# skin, brows, beard and hair of every person. Lengths in centimetres of the canonical head unless noted
import numpy as np, cv2
import paint, head, geo, skel
from paint import rgb, mix, ss, lin
from head import Face, curve, blob, strokes, grow, norm
from meshpart import MP, dense, sampler
FC=None
def face():
    global FC
    if FC is None: FC=Face()
    return FC
SKIN=dict(
 d1=dict(tone=rgb(170,129,101),red=.85,age=1.0,under=1.05,sock=1.,veins=.8,spots=.5,brow=dict(n=330,l=1.15,col=(rgb(62,52,44),rgb(128,120,110)),thick=1.25,wild=.6,z=-.25),beard=1.,shadow=.55,hair=(rgb(70,60,52),rgb(150,144,136)),lips=.55),
 d2=dict(tone=rgb(184,144,121),red=.55,age=.12,under=.95,sock=.7,veins=.1,spots=.15,brow=dict(n=300,l=.95,col=(rgb(38,27,20),rgb(60,42,30)),thick=1.05,wild=.25,z=0),stubble=1.,shadow=.75,hair=(rgb(40,28,21),rgb(66,46,33)),lips=.8),
 d3=dict(tone=rgb(178,133,108),red=.85,age=.72,under=.85,sock=.75,veins=.6,spots=.6,brow=dict(n=190,l=.8,col=(rgb(92,72,52),rgb(138,116,90)),thick=.7,wild=.2,z=.1),shadow=0,hair=(rgb(104,84,62),rgb(164,148,124)),lips=.8),
 d4=dict(tone=rgb(158,111,84),red=.45,age=.05,under=.65,sock=.5,veins=0,spots=.1,freckles=.8,brow=dict(n=280,l=.85,col=(rgb(26,18,14),rgb(48,33,24)),thick=.85,wild=.12,z=.05),shadow=0,hair=(rgb(30,20,15),rgb(70,46,32)),lips=1.),
 col=dict(tone=rgb(158,130,112),red=.40,age=1.15,under=1.35,sock=1.5,veins=.5,spots=.9,brow=dict(n=300,l=1.05,col=(rgb(70,66,62),rgb(150,146,140)),thick=1.0,wild=.45,z=-.2),stubble=.45,shadow=.6,hair=(rgb(84,82,80),rgb(160,158,154)),lips=.35))
def beardmask(C,soft=.35,low=147.0,shift=0.):
    x,y,z=np.abs(C[...,0])*100,C[...,1]*100,C[...,2]*100; zu=np.interp(x,[0,1.2,2.0,2.7,3.4,4.6,5.8,6.6,7.3],[154.35,154.4,154.3,153.75,153.5,153.8,154.9,156.3,158.4]); m=ss(-soft,soft,zu-shift-z)*ss(low-.8,low+.9,z)*ss(-4.9,-5.7,y); lip=np.hypot(x/2.35,(z-152.35)/1.12); m=m*ss(.92,1.12,lip); return m
def scalpmask(C,soft=.5):
    x,y,z=np.abs(C[...,0])*100,C[...,1]*100,C[...,2]*100; yl=np.interp(z,[149.5,151,153,155,156.2,157,158,160,162,163.5,165,166.5,167.5],[2.2,1.2,-1.6,-2.8,-2.8,-7.0,-7.3,-7.5,-8.0,-9.4,-11.4,-14.0,-30]); return ss(-soft,soft,y-yl)
noear=lambda q: ~((np.abs(q[...,0])>.074)&(q[...,2]>1.538)&(q[...,2]<1.600)&(q[...,1]>-.066)&(q[...,1]<-.026))
def brows(c,f,p,seed=3):
    b=p['brow']; rg=np.random.default_rng(seed); n=b['n']; u=rg.random(n)**.9; xs=np.interp(u,[0,.35,.75,1],[1.25,2.7,4.4,5.5]); zc=np.interp(u,[0,.35,.75,1],[160.72,161.12,161.28,160.55])+b['z']; th=np.interp(u,[0,.2,.6,1],[.42,.40,.30,.10])*b['thick']; v=(rg.random(n)*2-1); zs=zc+v*th
    a=0
    for sg in (1,-1):
        y=f.y(np.c_[xs*sg,zs]/100); k=np.isfinite(y); C=np.c_[xs*sg/100,y,zs/100][k]; ang=np.interp(u[k],[0,.12,.35,.8,1],[78,52,24,-6,-24])+18*rg.standard_normal(k.sum())*(.5+b['wild'])-14*v[k]; an=np.radians(ang); D=np.c_[np.cos(an)*sg,0*an,np.sin(an)]; L=b['l']/100*(.65+.5*rg.random(k.sum()))*np.interp(u[k],[0,.1,.7,1],[.6,.9,1,.7]); P=grow(f,dict(C=C),D,L,6,curl=6*b['wild']+2,drop=10,seed=seed); a=np.maximum(a,strokes(c,P,.00016,np.stack(b['col']),h=.00022,seed=seed+sg,op=.95,shade=.42))
    return a
def skin(cid,lipmask,earmask=None):
    p=SKIN[cid]
    def f_(c):
        f=face(); k=c.key; C=c.C; T=np.asarray(p['tone'],np.float32); age=p['age']; x,y,z=np.abs(C[...,0])*100,C[...,1]*100,C[...,2]*100
        n1=c.noise(42,4,.55,1); n2=c.noise(170,4,.55,2); n3=c.noise(800,3,.6,3); n4=c.noise(16,3,.5,4)
        if k==8: c.alb[:]=rgb(70,22,20); c.rough[:]=.35; c.cav*=.35; return
        c.alb=T*(1+.06*n1+.07*n2+.05*n3)[...,None]; c.rough=np.full_like(c.u,.56)
        red=.60*blob(c,4.3,-12.2,156.0,(2.3,2.6,1.9))+.75*blob(c,0,-16.4,155.7,(1.7,1.9,1.4),False)+.12*blob(c,0,-14.4,149.6,(1.6,1.6,1.1),False)+.60*ss(7.2,7.9,x)*(z<160.5)*(y>-6.5)+.25*blob(c,3.1,-13.8,159.2,(2.0,1.6,.9)); red=np.clip(red*(1+.7*n1+.5*n2),0,1.3)*p['red']; c.alb*=1-np.clip(red,0,1)[...,None]*np.array([.02,.27,.30],np.float32)
        c.alb*=1+np.clip(n4*.10+.05*n1,-.2,.2)[...,None]*np.array([1.,1.1,1.3],np.float32); c.alb*=1-(ss(156.5,150.5,z)*(y<-4))[...,None]*np.array([.10,.09,.05],np.float32); so=np.clip(blob(c,2.95,-13.0,158.75,(2.5,2.4,1.55)),0,1)*p.get('sock',.7); c.alb*=1-np.clip(so,0,1.3)[...,None]*np.array([.24,.29,.24],np.float32)
        yel=blob(c,0,-15.0,164.0,(4.5,3.2,2.2),False)*.5; c.alb*=1-yel[...,None]*np.array([-.03,.02,.12],np.float32)
        if p['veins']>0: v=np.abs(c.noise(260,3,.5,9,an=(1,1,.7))); vm=np.clip(np.exp(-(v/.035)**2)*(red>.18)*np.clip(red,0,1),0,1)*p['veins']; c.alb*=1-vm[...,None]*np.array([.02,.30,.28],np.float32)
        ue=blob(c,2.75,-13.7,157.75,(1.75,1.7,.72))*p['under']; c.alb*=1-np.clip(ue,0,1)[...,None]*np.array([.22,.33,.25],np.float32)
        lid=blob(c,3.15,-13.4,159.55,(1.8,1.6,.55))*(.45+.4*p['under']); c.alb*=1-np.clip(lid,0,1)[...,None]*np.array([.12,.24,.22],np.float32)
        ie=blob(c,1.5,-13.4,159.1,(.7,1.2,1.1))*.5; c.alb*=1-ie[...,None]*np.array([.16,.24,.22],np.float32)
        if p['spots']>0: q=c.cells(75,5); s=(q[...,2]>1-.10*p['spots'])*(1-ss(.10,.26,q[...,0]+.06*n2)); c.alb*=1-s[...,None]*np.array([.16,.26,.34],np.float32)*.8
        if p.get('freckles'): q=c.cells(420,6); fm=np.clip(blob(c,3.2,-14.2,156.6,(3.4,3.4,1.5))+blob(c,0,-15.6,157.0,(2.0,2.2,1.6),False),0,1)*ss(-.3,.4,n1); s=(q[...,2]>.62)*(1-ss(.18,.42,q[...,0]))*fm*p['freckles']; c.alb*=1-s[...,None]*np.array([.18,.28,.36],np.float32)
        # pores and fine relief
        pz=np.clip(.35+.9*blob(c,0,-15.8,156.0,(2.0,2.4,1.7),False)+.6*blob(c,3.6,-13.0,156.2,(2.0,2.4,1.6))+.35*blob(c,0,-14.8,164,(4,3,2),False),0,1.3); q=c.cells(820,11); q2=c.cells(1500,12); c.h-=.00010*np.exp(-(q[...,0]/.26)**2)*pz*(.7+.6*age); c.h-=.00004*np.exp(-(q2[...,0]/.3)**2); c.h+=.00006*n3+.00010*(.4+age)*c.noise(330,3,.55,13); r=np.abs(c.noise(420,2,.5,14,an=(.8,.8,1.6))); c.h-=.00009*age*np.exp(-(r/.07)**2)
        c.alb*=(1-.10*np.exp(-(q[...,0]/.24)**2)*pz)[...,None]
        # wrinkles
        a=age; dk=(.72,.58,.56)
        for z0,am in ((163.0,.8),(164.05,1.),(165.1,.8),(166.0,.45)):
            if a>.3: curve(c,f,[[-4.7,z0-.55],[-3.2,z0-.05],[-1.4,z0+.12],[0,z0-.10],[1.6,z0+.10],[3.3,z0+.02],[4.6,z0-.5]],.00042*a*am,.0011,dk,.30*a*am,False,(.2,.2))
        curve(c,f,[[.62,160.1],[.72,160.9],[.95,161.9]],.00050*min(a+.15,1.2),.0010,dk,.35*a+.08); curve(c,f,[[-.75,159.35],[0,159.15],[.75,159.35]],.00045*a,.0009,dk,.3*a,False)
        for e,l in (((6.25,160.25),.9),((6.55,159.45),1.),((6.5,158.55),1.),((6.1,157.7),.75)): curve(c,f,[[4.55,158.95],[5.3,158.95+(e[1]-158.95)*.45],list(e)],.00036*a*l,.0008,dk,.28*a*l,True,(.25,.4))
        curve(c,f,[[1.75,158.35],[2.5,157.75],[3.4,157.55],[4.4,157.95]],.00030*(.35+a),.0010,(.72,.60,.62),.30*(.4+a)); curve(c,f,[[1.65,157.9],[2.4,157.0],[3.4,156.55],[4.5,156.95]],.00042*(.15+a),.0016,(.75,.62,.62),.30*(.2+a))
        curve(c,f,[[1.85,159.55],[2.5,159.95],[3.3,160.08],[4.2,159.80],[4.75,159.3]],.00045,.0008,(.62,.48,.46),.55)
        curve(c,f,[[1.75,156.0],[2.35,155.2],[2.95,154.0],[3.3,152.8],[3.35,152.0]],.00055*(.18+a),.0017,dk,.35*(.25+a)); curve(c,f,[[2.75,151.9],[3.0,150.9],[2.95,149.9]],.00045*a,.0014,dk,.3*a)
        curve(c,f,[[-1.4,150.75],[0,150.6],[1.4,150.75]],.00030*(.4+a),.0013,dk,.2,False)
        if a>.5:
            for z0 in (147.6,146.4,145.0): d=np.abs(z-z0-.25*np.sin(x*.7)-.25*n1); g=np.exp(-(d/.11)**2)*(y<-1)*(.6+.6*n4); c.h-=.0006*a*g; c.alb*=1-(g*.22*a)[...,None]
        # lips
        lm=c.interp(lipmask)[...,0]; lm=ss(.30,.75,lm)*(z>151.1)*(z<153.7)*(x<2.75); c.alb=mix(c.alb,c.alb*np.array([.84,.56,.55],np.float32),lm*p['lips']); lw=np.abs(c.noise(620,2,.5,15,an=(1.8,.25,.25))); c.h-=.00016*np.exp(-(lw/.10)**2)*lm; c.rough=mix(c.rough,.44,lm)
        dl,_=c.dist(c.lips,.006); c.alb*=(1-.55*np.exp(-(dl/.0011)**2))[...,None]; c.cav*=1-.4*np.exp(-(dl/.0016)**2)
        # lids: wet red rim and the dark line of the lashes
        de,_=c.dist(c.lids,.006); c.alb=mix(c.alb,rgb(150,78,70)*np.ones_like(c.alb),.55*np.exp(-(de/.0009)**2)); up=(z>158.9); c.alb*=(1-(.78*up+.42*(1-up))*np.exp(-((de-.0007)/.0007)**2))[...,None]; c.rough=mix(c.rough,.25,np.exp(-(de/.0010)**2))
        c.alb*=(1-.75*blob(c,.78,-15.15,154.95,(.42,.75,.38)))[...,None]
        # shine
        tz=np.clip(blob(c,0,-15.4,157.5,(1.6,3,3.0),False)+.7*blob(c,0,-14.8,164,(4.2,3,2),False)+.5*blob(c,4.2,-12.4,157.0,(1.6,2,.9)),0,1); c.rough=np.clip(c.rough-.13*tz+.05*n2+.03*n3,.24,.8)
        # hair on the skin
        bm=beardmask(C)*(1-(0 if earmask is None else ss(.2,.8,c.interp(earmask)[...,0]))); hc=np.stack(p['hair'])
        if p['shadow']: c.alb*=1-(bm*p['shadow']*.30*(1+.3*n2))[...,None]*np.array([1.05,.95,.80],np.float32)
        S=c.samp
        if p.get('stubble'):
            q=S(int(9000*p['stubble']),lambda q: beardmask(q,.5)*.95*noear(q)); d=np.c_[q['C'][:,0]*3,0*q['C'][:,0],-np.ones(len(q['C']))]; P=grow(f,q,d,np.full(len(d),.0022),4,curl=60,seed=5); strokes(c,P,.00011,hc,h=.00012,seed=6,op=.85,shade=.18)
        if p.get('beard'):
            side=lambda q: scalpmask(q)*ss(-4.6,-5.6,q[...,1]*100)*ss(152.5,154.,q[...,2]*100)*ss(166.5,164.5,q[...,2]*100); bs=np.maximum(beardmask(C,1.0),.85*side(C))*(1-(0 if earmask is None else ss(.2,.8,c.interp(earmask)[...,0]))); c.alb*=(1-.50*bs*(1+.35*n2))[...,None]*np.ones(3,np.float32); q=S(17000,lambda q: np.maximum(beardmask(q,1.0),side(q))*noear(q)); d=np.c_[q['C'][:,0]*6,0*q['C'][:,0],-np.ones(len(q['C']))]; P=grow(f,q,d,.0035+.0085*beardmask(q['C'],.6,shift=.5),6,curl=34,seed=5); strokes(c,P,.00019,hc*np.array([[.8],[.75]]),h=.00030,seed=6,op=.85,shade=.30)
        em=0 if earmask is None else ss(.2,.8,c.interp(earmask)[...,0]); sm=scalpmask(C)*(z>150)*(1-em)
        if k==7 or k==0:
            c.alb*=(1-.55*sm)[...,None]; q=S(16000,lambda q: scalpmask(q)*(q[...,2]<1.668)*noear(q)); r=q['C']; d=np.c_[0*r[:,0],np.where(r[:,2]>1.56,.8,.25),-np.ones(len(r))]; P=grow(f,q,d,np.full(len(d),.014),6,curl=14,seed=8); strokes(c,P,.00020,hc,h=.0003,seed=9,op=.95,shade=.3)
        brows(c,f,p)
        c.cav*=1-.25*np.clip(-n2*.5,0,1)
    return f_
def eye(iris=(rgb(86,98,96),rgb(120,112,84)),tired=.6,pup=.0021):
    def f(c):
        r=np.hypot(c.u,c.v); a=np.arctan2(c.v,c.u); R=.0060; n=geo.fbm(np.stack([np.cos(a)*7,np.sin(a)*7,r*300],-1).reshape(-1,3),1.,3,.55,3).reshape(r.shape); q=geo.fbm(np.stack([np.cos(a)*30,np.sin(a)*30,r*120],-1).reshape(-1,3),1.,2,.5,4).reshape(r.shape)
        w=rgb(206,190,178)*(1-.25*ss(.006,.013,r))[...,None]; v=np.abs(geo.fbm(np.stack([c.u*160,c.v*420,0*r],-1).reshape(-1,3),1.,4,.55,5).reshape(r.shape)); vm=np.exp(-(v/.03)**2)*ss(.0068,.0105,r)*tired; w=mix(w,rgb(150,52,42)*np.ones_like(w),np.clip(vm*.55+.25*tired*ss(.0085,.013,r),0,1))
        i=mix(np.asarray(iris[0]),np.asarray(iris[1]),np.exp(-((r-.0030)/.0011)**2)*(.7+.5*n)); i=i*(1+.55*q+.25*n)[...,None]; i=i*(1-.72*ss(.0048,.0061,r))[...,None]; i=mix(i,rgb(8,7,7)*np.ones_like(i),1-ss(pup*.92,pup*1.08,r)); c.alb=mix(i,w,ss(R*.955,R*1.03,r)); c.alb*=(1-.35*ss(.0002,.0095,c.v)*1.)[...,None]; c.rough=np.full_like(r,.10); c.cav=np.ones_like(r); c.h*=0
    return f

EYES=dict(d1=eye((rgb(92,106,110),rgb(126,122,96)),.8),d2=eye((rgb(74,50,30),rgb(104,72,40)),.5),d3=eye((rgb(84,92,62),rgb(124,100,58)),.65),d4=eye((rgb(46,30,20),rgb(70,46,28)),.35),col=eye((rgb(128,138,140),rgb(146,148,138)),1.,.0017))
