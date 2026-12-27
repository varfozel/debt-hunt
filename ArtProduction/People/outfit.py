
"""cuts and drapes the clothes: outfit.py d1 [parts...]  -> data/<id>_<part>.npz"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people')]
import numpy as np, body, geo, wear, panels, boots, time, chars, hats, bags
from wear import top,collar,cuffs,hemband,drape,wearmove,layer,stiff,save,pitthin,trousers
cid=sys.argv[1]; parts=sys.argv[2:]; b=body.Body(cid); s=b.sdf(); np.savez(f'{DH_WORK}/people/data/q_{cid}_body.npz',V=b.P,F=b.Fb); t0=time.time()
CANVAS=dict(rho=.45,ks=8e3,kd=3e2,kb=1.1e-4); KNIT=dict(rho=.40,ks=2.5e3,kd=60,kb=3e-5); WORK=dict(rho=.42,ks=8e3,kd=3e2,kb=7e-5); DENIM=dict(rho=.44,ks=8e3,kd=3e2,kb=1.3e-4); OIL=dict(rho=.36,ks=8e3,kd=4e2,kb=1.6e-4); WOOL=dict(rho=.62,ks=6e3,kd=2e2,kb=2.6e-4)
def fld(k,S): S and np.savez(f'{DH_WORK}/people/data/{cid}_f_{k}.npz',a=S.a,org=S.org,h=S.h); return S
def get(k): z=np.load(f'{DH_WORK}/people/data/{cid}_f_{k}.npz'); return geo.SDF(z['a'],z['org'],z['h'])
toprow=lambda g,s_,t: (np.asarray(t)[None,:]>g.cv-1e-6)*np.ones((len(s_),1))
D3=(2,3,4); F3=(60,60,60); S3=(14,14,20); DS=(.016,.010,.0055)
def feet(**k):
    G=panels.Garment('boots'); S=s
    for sd in ('Left','Right'): pos,m=boots.upper(b,s,sd,top=chars.SHAFT[cid],**k); g=G.add(boots.grid3('U'+sd[0],6,5,pos)); G.weld(g,'L',g,'R'); q=G.add(boots.sole(b,m,'S'+sd[0])); G.weld(q,'L',q,'R'); S=boots.join(S,m['F'],chars.SHAFT[cid])
    m=G.mesh(4); save(cid,'boots',G,m,G.first(m)); return S
def legs(S,fab,poses=1.,name='trousers',**k):
    G=trousers(b,s,**k); c,a,z=wear.legposes(poses); m,X=wear.dress(G,S,b,fab,.007,[(40,c),(35,a),(30,z),(40,{})],pin=toprow,mum=.25,keep=.4); save(cid,name,G,m,X); return layer(S,m,X)
def tuck(m,X,gap=.0085,blouse=.030,up=.085):
    """trouser legs stay inside the boot shafts and blouse a little above the rim"""
    top_=chars.SHAFT[cid]
    for sd in ('Left','Right'):
        F,_=boots.last(b,s,sd,top_,**BOOT[cid]); k=np.nonzero((np.sign(X[:,0])==(1 if sd=='Left' else -1))&(X[:,2]<top_+up)&(X[:,2]>.03))[0]
        for _ in range(12):
            P=X[k]; d=F(P); lim=-gap+(gap+blouse)*wear.ss(top_-.004,top_+up,P[:,2]); e=.002; g=np.stack([F(P+[e,0,0])-F(P-[e,0,0]),F(P+[0,e,0])-F(P-[0,e,0]),0*d],1); g/=np.maximum(np.linalg.norm(g,axis=1,keepdims=True),1e-9); X[k]=P-g*np.clip(d-lim,0,.02)[:,None]
    return X
BOOT=dict(d2=dict(shaft=.022,bulk=.003,toe=.016),d3=dict(shaft=.020,bulk=.002,toe=.012))
LEATHER=dict(rho=.8,ks=9e3,kd=5e2,kb=6e-4); DUCK=dict(rho=.55,ks=8e3,kd=3e2,kb=2.4e-4)
def fixed(G,name,level=4): m=G.mesh(level); save(cid,name,G,m,G.first(m))
def sling(S,L,w,th,name,wf=None,cu=8,off=.003):
    """straps: L = list of (grid name, list of rough paths whose joints stay in place)"""
    G=panels.Garment('straps')
    for n,segs in L:
        Q=np.concatenate([bags.tape(S,P,off,n=49)[(0 if i==0 else 1):] for i,P in enumerate(segs)])
        for _ in range(24): Q[1:-1]=.5*Q[1:-1]+.25*(Q[:-2]+Q[2:]); Q[1:-1]=S.push(Q[1:-1],off,1)
        G.add(bags.ribbon(n,S,Q,w,th,cu,wf=wf))
    fixed(G,name)
def soft(G,m,amp=.004,f=13,seed=1,an=(1,1,.6)):
    """bag at rest: broad dents and a few sharp creases instead of a simulation"""
    X=G.first(m); N=geo.vnormals(X,m['F']); q=X*np.array(an); n1=geo.fbm(q,f,3,.5,seed); n2=geo.fbm(q+3.1,f*1.7,3,.55,seed+1); n3=geo.fbm(q*[.7,.7,1.]+7.7,f*.55,2,.5,seed+2); return X+N*(amp*(1.1*n1+1.3*n3-.45*np.exp(-(n2/.10)**2)*(n3>-.1)+.2))[:,None]
def rucksack(S,f,w,d,h,prof,pocket=None,flap=.45,name='pack',seed=1,n=3.6,cu=12,amp=.0045):
    """stuffed bag, front pocket and lid"""
    G=panels.Garment('pack'); g=G.add(bags.sack('PB',f,w,d,h,prof,n=n,cu=cu,seed=seed)); bags.closed(G,g); m=G.mesh(4); save(cid,name,G,m,soft(G,m,amp,seed=seed))
    if pocket:
        pw,pd,ph,pz=pocket; G=panels.Garment('pocket'); g2=bags.Frame(f([0,d*1.02,pz]),f.y,f.z); g=G.add(bags.sack('PP',g2,pw,pd,ph,[(0,0,0,.9),(1,.93,0,.95),(2,1,.12,1.1),(3,1,.5,1.05),(4,.96,.9,.85),(5,0,1.,.8)],n=4,cu=8,seed=seed+4)); bags.closed(G,g); m=G.mesh(4); save(cid,name+'pocket',G,m,soft(G,m,amp*.7,17,seed+5))
    if flap:
        G=panels.Garment('flap'); P0=np.array([[.004,h*.90],[.010,h*1.012],[d*.5,h*1.050],[d*1.02,h*1.0],[d*1.15,h*(1-flap*.5)],[d*1.17,h*(1-flap)]]); a=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P0,axis=0),axis=1))]
        def pos(s_,t):
            x=(np.asarray(s_,float)/6-.5)*w*1.16; r=np.asarray(t,float)/5*a[-1]; from scipy.interpolate import PchipInterpolator as Pc; y,z=Pc(a,P0[:,0])(r),Pc(a,P0[:,1])(r); hw=w*.5+.006; o=np.maximum(np.abs(x)-hw*.90,0); q=np.zeros((len(x),len(r),3)); q[...,0]=(np.sign(x)*(np.minimum(np.abs(x),hw*.90)+hw*.10*np.sin(np.clip(o/(hw*.10*1.57),0,1)*np.pi/2)))[:,None]; dr=np.maximum(o-hw*.05,0); top_=np.interp(r,[0,a[1],a[3],a[4],a[5]],[1,1,1,.15,0]); q[...,1]=y-dr[:,None]*(1-top_)*.9; q[...,2]=z-dr[:,None]*top_*1.0; return f(q)
        G.add(boots.grid3('PF',6,5,pos)); m=G.mesh(4); save(cid,name+'flap',G,m,soft(G,m,amp*.6,12,seed+7))
def do(k): return not parts or k in parts
def d1():
    if do('boots'): fld('boots',feet())
    if do('trousers'): fld('legs',legs(get('boots'),WORK,poses=.62,stack=.02,hem=.088,ease=.09,waist=.10,knee=.50,cuff=.45))
    a,t,l=wear.poses(.55)
    if do('sweater'):
        S=get('legs'); G=top(b,s,ease=.10,hem=.95,off=.010,sleeve=-.01,cuff=.24,cap=.12,frontlen=.02,backlen=.01,neckf=.055,neckw=-.004); collar(G,2,stand=.075,up=True,name='CO',cv=2,lean=.008,spread=.97); th=pitthin(.007,G)
        m,X=wear.dress(G,S,b,KNIT,th,[(25,wear.poses(.5)[0]),(25,{})],kf=stiff(CO=3)); save(cid,'sweater',G,m,X); fld('sweater',layer(S,m,X,G,('CO',)))
    if do('jacket'):
        S=get('sweater'); G=top(b,s,ease=.23,hem=.88,off=.024,sleeve=-.004,cuff=.32,open_=1,zipto=4,frontlen=.075,backlen=.055,neckw=.008,waist=.035); collar(G,2,stand=.036,fall=.054,point=.010); cuffs(G,h=.055,girth=.27); hemband(G,b,s,h=.055,off=.010,open_=False); th=pitthin(.006,G)
        m,X=wear.dress(G,S,b,CANVAS,th,[(35,a),(30,t),(30,l),(45,{})],kf=stiff(CO=6,H=4,C=4),mum=.25,fold=('CO',)); save(cid,'jacket',G,m,X); fld('jacket',layer(S,m,X))
def topper(ease,hem,off,fab,movek=.5,cuffw=None,cuffh=.05,coll=None,hood=None,band=None,seq=(35,30,30,45),kf=None,keep=.45,mum=.25,name='jacket',S=None,thick=.006,fold=('CO',),pin=None,**k):
    """outer garment: body, sleeves, optional collar, hood, cuffs, hem band; worn for a while"""
    G=top(b,s,ease=ease,hem=hem,off=off,**k); nf=k.get('nf',2)
    if coll: collar(G,nf,**coll)
    if hood: hats.hood(G,b,S,nf,**hood)
    if cuffw: cuffs(G,h=cuffh,girth=cuffw)
    if band: hemband(G,b,s,**band)
    a,t,l=wear.poses(movek); sq=[(seq[0],a),(seq[1],t),(seq[2],l),(seq[3],{})] if movek else []
    m,X=wear.dress(G,S,b,fab,pitthin(thick,G),sq,kf=stiff(**(kf or dict(CO=6,H=4,C=4))),mum=mum,keep=keep,fold=fold,pin=pin); save(cid,name,G,m,X); F=layer(S,m,X); fld(name,F); return F
def under(S,name='sweater',ease=.10,hem=.95,stand=.075,fab=None,**k):
    """what shows at the neck"""
    G=top(b,s,**{**dict(ease=ease,hem=hem,off=.010,sleeve=-.01,cuff=.24,cap=.12,frontlen=.02,backlen=.01,neckf=.055,neckw=-.004),**k}); collar(G,k.get('nf',2),stand=stand,up=True,name='CO',cv=2,lean=.008,spread=.97); m,X=wear.dress(G,S,b,fab or KNIT,pitthin(.007,G),[(25,wear.poses(.5)[0]),(25,{})],kf=stiff(CO=3)); save(cid,name,G,m,X); F=layer(S,m,X,G,('CO',)); fld(name,F); return F
def wristband(r=.0058,l0=-.020,l1=.060,cu=6,cv=2,name='gcuff'):
    """knitted cuff of a glove: a woollen tube around the wrist, over the glove and under the sleeve"""
    G=panels.Garment('gcuff'); J=b.J
    for a,x in (('L','Left'),('R','Right')):
        w=J[x+'Hand']; d=body.unit(J[x+'LowerArm']-w); u=body.unit(np.cross(d,[0,1,.1])); v=np.cross(d,u)
        def pos(s_,t,w=w,d=d,u=u,v=v):
            an=np.asarray(s_,float)/cu*2*np.pi; q=np.asarray(t,float)/cv; h=l0+(l1-l0)*q; D=np.cos(an)[:,None]*u+np.sin(an)[:,None]*v; aa=np.linspace(0,2*np.pi,49)[:-1]; DD=np.cos(aa)[:,None]*u+np.sin(aa)[:,None]*v; P=np.zeros((len(an),len(h),3))
            for j,hh in enumerate(h):
                c=w+d*hh; rr=s.march(np.tile(c,(48,1)),DD,0.,.10,.002); rr=np.where(np.isfinite(rr),rr,np.nanmedian(rr)); rr=np.convolve(np.r_[rr[-3:],rr,rr[:3]],np.ones(7)/7,'valid'); rr=np.minimum(rr,np.median(rr)*1.22); R=np.interp(an%(2*np.pi),np.r_[aa,2*np.pi],np.r_[rr,rr[0]]); P[:,j]=c+D*(R+r+.0016*np.sin(np.pi*np.clip(q[j]*1.6,0,1)))[:,None]
            return P
        g=G.add(boots.grid3('C'+a,cu,cv,pos)); G.weld(g,'L',g,'R')
    fixed(G,name)
def d2():
    if do('boots'): fld('boots',feet(**BOOT[cid]))
    if do('trousers'): G=trousers(b,s,stack=.02,hem=.30,ease=.06,waist=.09,knee=.42,cuff=.37); c,a,z=wear.legposes(.55); m,X=wear.dress(G,s,b,DENIM,.005,[(40,c),(35,a),(30,z),(40,{})],pin=toprow,mum=.25,keep=.4); X=tuck(m,X); save(cid,'trousers',G,m,X); fld('legs',layer(get('boots'),m,X))
    if do('sweater'): under(get('legs'),stand=.07,hem=1.0)
    if do('jacket'): topper(.26,.64,.026,dict(CANVAS,kb=1.6e-4),.5,cuffw=None,hood=dict(off=.024),S=get('sweater'),sleeve=.03,cuff=.29,flare=.03,open_=0,frontlen=.03,backlen=.02,neckw=.012,nf=3,waist=.05,kf=dict(HD=2.5),fold=(),pin=lambda g,s_,t: ((g.name=='HD')&(np.asarray(t)[None,:]<1e-6))*np.ones((len(s_),1)))
def d3():
    if do('boots'): fld('boots',feet(**BOOT[cid]))
    if do('trousers'): G=trousers(b,s,stack=.02,hem=.20,ease=.08,waist=.09,knee=.46,cuff=.40); c,a,z=wear.legposes(.55); m,X=wear.dress(G,s,b,WORK,.005,[(40,c),(35,a),(30,z),(40,{})],pin=toprow,mum=.25,keep=.4); X=tuck(m,X); save(cid,'trousers',G,m,X); fld('legs',layer(get('boots'),m,X))
    if do('sweater'): under(get('legs'),stand=.06,hem=.85)
    if do('jacket'): topper(.26,.47,.026,OIL,.45,cuffw=.30,cuffh=.06,coll=dict(stand=.032,fall=.070),S=get('sweater'),sleeve=.01,cuff=.32,flare=.085,open_=0,frontlen=.03,backlen=.02,neckw=.010,kf=dict(CO=6,C=4))
def d4():
    if do('boots'): fld('boots',feet())
    if do('trousers'): fld('legs',legs(get('boots'),WORK,poses=.6,stack=.020,hem=.065,ease=.075,waist=.075,knee=.41,cuff=.335))
    if do('sweater'): under(get('legs'),stand=.05,hem=.88)
    if do('jacket'): topper(.13,.965,.018,DENIM,.5,cuffw=.205,cuffh=.05,coll=dict(stand=.034,fall=.066),band=dict(h=.05,off=.010,open_=False),S=get('sweater'),sleeve=.0,cuff=.25,open_=1,zipto=4,frontlen=.035,backlen=.025,neckw=.010,waist=.022,bic=.10,shw=.008)
def col():
    if do('boots'): fld('boots',feet(shaft=.006,toe=.018))
    if do('trousers'): fld('legs',legs(get('boots'),WOOL,poses=.5,stack=.02,hem=.045,ease=.10,waist=.10,knee=.44,cuff=.42))
    if do('sweater'): under(get('legs'),stand=.055,hem=1.0)
    if do('jacket'): topper(.20,.53,.024,WOOL,.4,coll=dict(stand=.042,fall=.075),S=get('sweater'),sleeve=.015,cuff=.29,flare=.055,open_=0,frontlen=.02,backlen=.015,neckw=.010,waist=.035,kf=dict(CO=7))
def d2_things():
    J=b.J; do('gcuff') and wristband(.0052)
    if do('pack'):
        S=get('jacket'); z0,z1=J['Spine'][2]+.03,J['UpperChest'][2]+.10; o,up=bags.backplane(S,z0,z1,.28,J['Chest'][1]); f=bags.Frame(o,(0,1,0),up); h=(z1-z0)*1.05
        rucksack(S,f,.29,.15,h,[(0,0,0,.95),(1,.92,0,.95),(1.5,.99,.03,1.),(2,1,.10,1.06),(3,1,.36,1.08),(4,.97,.66,.95),(5,.90,.88,.74),(5.6,.78,.97,.60),(6,.55,1.,.5),(7,0,1.,.45)],pocket=(.22,.045,h*.42,h*.05),flap=0,n=3.0,seed=6)
        straps2(S,f,h,.07,.046,.012)
def d3_things():
    J=b.J
    if do('hat'): fixed(hats.brimhat(b,s),'hat')
    if do('pack'):
        S=get('jacket'); H=J['RightUpperLeg']; z=H[2]-.02; x=S.march([[0,H[1],z]],[[-1,0,0.]],0,.6)[0]; o=np.array([.004-x,H[1]+.03,z-.13]); f=bags.Frame(o,(-1,0,0),(-.03,0,1.)); h=.25
        rucksack(S,f,.31,.085,h,[(0,0,0,.95),(1,.94,0,.95),(1.5,.99,.03,1.),(2,1,.12,1.05),(3,1,.42,1.05),(4,.99,.74,.95),(5,.96,.95,.8),(6,.8,1.,.7),(7,0,1.,.7)],pocket=None,flap=.68,n=4.2,seed=8)
        n=J['Neck']; r=J['LeftUpperArm']; T=S.onto([.115,n[1]+.01,n[2]+.05])[0]; fr=S.onto([.02,-.25,r[2]-.17])[0]; bk=S.onto([.02,.25,r[2]-.13])[0]; a=f([.150,.040,h*.93]); c=f([-.150,.040,h*.93]); front,rear=(a,c) if a[1]<c[1] else (c,a)
        sling(S,[('TA',[[front,fr],[fr,T]]),('TB',[[T,bk],[bk,rear]])],.042,.004,'straps')
def straps2(S,f,h,x0,w,th,lo=(.120,.03,.08),top_=(.120,.05),side=(.195,-.09,-.33),ch=(.145,-.16,-.13)):
    J=b.J; n=J['Neck']; sh=J['LeftUpperArm']; L=[]
    for k,x in (('L',1),('R',-1)):
        q=lambda a: np.array(a)*[x,1,1]; P=lambda a: S.onto(q(a))[0]; t_=P([top_[0],n[1]+.015,n[2]+top_[1]]); c=P([ch[0],sh[1]+ch[1],sh[2]+ch[2]]); l=P([side[0],sh[1]+side[1],sh[2]+side[2]]); L.append(('T'+k,[[q(f([x0,.004,h*.90])),q([top_[0]*.9,n[1]+.07,n[2]+.03]),t_],[t_,q([ch[0],sh[1]-.09,sh[2]+.02]),c],[c,l,q(f([lo[0],lo[1],h*lo[2]]))]]))
    sling(S,L,w,th,'straps',wf=lambda x: 1-.45*wear.ss(.55,.70,x))
def d4_things():
    J=b.J; do('gcuff') and wristband(.0050,-.012,.055)
    if do('hat'): fixed(hats.beanie(b,s,front=164.0,back=156.6,crown=.034,lean=.022,cuff=.070,lump=.006,seed=9,pom=.034),'hat')
    if do('pack'):
        S=get('jacket'); z0,z1=J['Spine'][2]+.05,J['UpperChest'][2]+.09; o,up=bags.backplane(S,z0,z1,.24,J['Chest'][1]); f=bags.Frame(o,(0,1,0),up); h=(z1-z0)*1.0
        rucksack(S,f,.25,.12,h,[(0,0,0,.95),(1,.90,0,.95),(1.5,.98,.04,1.),(2,1,.12,1.06),(3,1,.38,1.08),(4,.98,.68,.98),(5,.92,.90,.82),(5.6,.80,.98,.66),(6,.55,1.,.5),(7,0,1.,.45)],pocket=(.17,.04,h*.38,h*.07),flap=.42,n=3.2,seed=11)
        G=panels.Garment('scarf'); g=G.add(hats.scarf(b,S)); G.weld(g,'L',g,'R'); fixed(G,'scarf'); m_=G.mesh(4); fld('scarf',layer(S,m_,G.first(m_))); straps2(S,f,h,.06,.036,.005,top_=(.105,.045),ch=(.125,-.15,-.13),side=(.17,-.08,-.31),lo=(.10,.03,.08))
def col_things():
    J=b.J
    if do('hat'): fixed(hats.flatcap(b,s),'hat')
    if do('pack'):
        # the ledger hangs flat on the left hip, under the arm: a plane that touches the coat
        S=get('jacket'); H=J['LeftUpperLeg']; z=H[2]+.045; Y=np.linspace(-.115,.075,7)+H[1]; Z_=np.linspace(z-.13,z+.13,7); g=np.array([[q,r] for q in Y for r in Z_]); x=S.march(np.c_[0*g[:,0],g],np.tile([1.,0,0],(len(g),1)),0,.6); A=np.c_[g,np.ones(len(g))]; k=np.linalg.lstsq(A,x,rcond=None)[0]; k[1]=np.clip(k[1],-.25,.05); k[0]=np.clip(k[0],-.35,.35); k[2]=(x-g@k[:2]).max()-.004; n_=body.unit([1,-k[0],-k[1]]); c_=np.array([0,H[1]-.020,z]); c_[0]=c_[1:]@k[:2]+k[2]; f=bags.Frame(c_,n_,(k[1],0,1.)); np.savez(f'{DH_WORK}/people/data/{cid}_ledger.npz',o=f.o,x=f.x,y=f.y,z=f.z); print('  ledger',np.round(f.o,3),'away',np.round(f.y,2))
        n=J['Neck']; r=J['RightUpperArm']; T=S.onto([-.110,n[1]+.01,n[2]+.05])[0]; fr=S.onto([-.02,-.25,r[2]-.17])[0]; bk=S.onto([-.02,.25,r[2]-.13])[0]; a_=f([.072,.020,.158]); c=f([-.072,.020,.158]); front,rear=(a_,c) if a_[1]<c[1] else (c,a_)
        sling(S,[('TA',[[front,fr],[fr,T]]),('TB',[[T,bk],[bk,rear]])],.026,.0034,'straps')
def d1_things():
    J=b.J; do('gcuff') and wristband()
    if do('hat'): fixed(hats.beanie(b,s),'hat')
    if do('pack'):
        S=get('jacket'); z0,z1=J['Spine'][2]+.02,J['UpperChest'][2]+.12; o,up=bags.backplane(S,z0,z1,.34,J['Chest'][1]); f=bags.Frame(o+up*.0,(0,1,0),up); h=(z1-z0)*1.02; print('  pack from',np.round(o,3),'height %.3f'%h)
        rucksack(S,f,.35,.165,h,[(0,0,0,.92),(1,.90,0,.92),(1.5,.985,.035,.98),(2,1,.12,1.05),(3,1,.36,1.10),(4,1,.64,1.04),(5,.97,.87,.92),(5.5,.92,.965,.86),(6,.78,1.,.8),(7,0,1.,.8)],pocket=(.21,.055,h*.40,h*.06))
        G=panels.Garment('roll'); g=G.add(bags.roll('PR',bags.Frame(f([0,.074,h*1.045+.050]),f.y,f.z),r=.066,L=.45)); bags.closed(G,g); fixed(G,'roll')
        n=J['Neck']; sh=J['LeftUpperArm']; L=[]
        for k,x in (('L',1),('R',-1)):
            q=lambda a: np.array(a)*[x,1,1]; top_=q([.146,n[1]+.015,n[2]+.05]); ch=q([.166,sh[1]-.16,sh[2]-.13]); lo=q([.205,sh[1]-.10,sh[2]-.33]); L.append(('T'+k,[[q(f([.085,.004,h*.90])),q([.120,n[1]+.07,n[2]+.03]),S.onto(top_)[0]],[S.onto(top_)[0],q([.158,sh[1]-.09,sh[2]+.02]),S.onto(ch)[0]],[S.onto(ch)[0],S.onto(lo)[0],q(f([.165,.03,h*.10]))]]))
        sling(S,L,.050,.006,'straps',wf=lambda x: 1-.42*wear.ss(.55,.70,x))
THINGS=('hat','pack','gcuff')
if any(k not in THINGS for k in (parts or ['x'])): globals()[cid]()
if any(k in THINGS for k in (parts or THINGS)): globals()[cid+'_things']()
print('OUTFIT',cid,parts,'%.0f s'%(time.time()-t0))
