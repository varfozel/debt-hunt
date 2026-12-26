"""Raven textures, painted by rule: every contour feather of the body one by one, tail to head, so that each lies over the next one;
flight feathers, coverts, hackles and bristles with shaft, barbs, splits and worn tips; bill, legs, eye.
Out: tex/Raven_BaseColor.png (alpha = feather outline), Raven_Normal.png (+Y), Raven_Mask.png (R metallic, G occlusion, B 0, A smoothness)."""
import sys,time,os,cv2
from wing import *
from scipy.spatial import cKDTree
NN=atlas.N; rng=np.random.default_rng(11)
MAP={k:np.zeros((NN,NN)+((3,) if k in('col','nrm') else ()),np.float32) for k in('col','nrm','sheen','gloss','ao','a','dif')}
MAP['nrm'][...,2]=1; MAP['ao'][:]=1; MAP['a'][:]=1; MAP['gloss'][:]=.3
def s2l(c): c=np.asarray(c,float)/255; return np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)
def l2s(c): c=np.clip(c,0,1); return np.where(c<=.0031308,c*12.92,1.055*c**(1/2.4)-.055)
# Feathers reflect less than plain horn: a high metallic value with a dark colour lowers the 4 % every dielectric has in URP and
# tints what is left. MATTE and the three sheens are the values the metallic map leans on (linear).
MATTE=np.array([.0085,.0080,.0082]); BLUE=np.array([.0155,.0175,.0272]); VIOLET=np.array([.0200,.0160,.0272]); GREEN=np.array([.0120,.0188,.0212])
MET=(.876,.944)                          # metallic of matte and of glossy plumage (was .38 to .72: silver in the sun)
def noise1(n,pitch,seed,oct=1):
    """callable smooth random function of one variable, about -1..1"""
    r=np.random.default_rng(seed); a=r.normal(0,.5,n).clip(-1.2,1.2)
    def f(x): x=np.asarray(x)/pitch; i=np.floor(x).astype(np.int64); t=x-i; t=t*t*(3-2*t); return a[i%n]*(1-t)+a[(i+1)%n]*t
    return f
_N=np.random.default_rng(5).normal(0,.5,(512,512)).astype(np.float32)
def noise2(x,y):
    """smooth 2d noise, wraps at 512"""
    x=np.mod(x,512).astype(np.float32); y=np.mod(y,512).astype(np.float32); s=x.shape; o=cv2.remap(np.pad(_N,((0,1),(0,1)),'wrap'),x.reshape(s[0],-1),y.reshape(s[0],-1),cv2.INTER_LINEAR); return o.reshape(s)
def normals(H,mx,my):
    """height in mm, mx and my mm per pixel (arrays or numbers) -> tangent normals, +Y up"""
    gx=np.gradient(H,axis=1)/mx; gy=np.gradient(H,axis=0)/my; n=np.stack([-gx,gy,np.ones_like(H)],-1); return n/np.linalg.norm(n,axis=-1,keepdims=True)
def store(isl,ss=1,**k):
    x,y,w,h=atlas.R[isl]
    for n,v in k.items():
        v=np.asarray(v,np.float32)
        if v.shape[:2]!=(h,w): v=cv2.resize(v,(w,h),interpolation=cv2.INTER_AREA)
        if n=='nrm': v=v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-6)
        MAP[n][y:y+h,x:x+w]=v
def tint(hue):
    """hue -1 green .. 0 blue .. 1 violet (array) -> linear colour"""
    h=np.asarray(hue,float)[...,None]; return np.where(h>0,BLUE+(VIOLET-BLUE)*np.clip(h,0,1),BLUE+(GREEN-BLUE)*np.clip(-h,0,1))
# --- barbs --------------------------------------------------------------------------------------------------------
def barbs(x,y,w,ang,curl,seed):
    """x across from the shaft (mm, signed), y along (mm), w local vane width. -> b0 (where the barb leaves the shaft), streak -1..1"""
    ax=np.abs(x); b0=y-ax/np.tan(np.radians(ang))-curl*ax*ax/np.maximum(w,1); off=np.where(x>0,170.,20.)+seed*31.7
    s=.62*noise2(b0/.60+off,ax/7+off)+.38*noise2(b0/1.3+off*1.7,ax/14+3+off)+.16*noise2(b0/3.6+off*.6,ax/20+9+off); return b0,s
def quill(isl,seed,gl=(.62,.52),hue=(.35,.1),sh=(1.,.55),splits=4,ang=(27,41),soft=.35,shaft=(2.3,.35),wear=.035,ss=2,down=.0,cam=.45,cover=(.0,.0,.0)):
    """one flight feather, covert or scapular on its island; the outer vane is on the right"""
    r=np.random.default_rng(seed); s=SHAPE[isl]; x0,y0,w,h=atlas.R[isl]; W_,H_=w*ss,h*ss; X,Y=np.meshgrid((np.arange(W_)+.5)/W_*(s['Wi']+s['Wo'])*10-s['Wi']*10,(np.arange(H_)+.5)/H_*s['L']*10); L=s['L']*10; t=Y/L
    tt=np.linspace(0,1,1200); wo,wi=(np.interp(t,tt,width(isl,tt,c)*10) for c in 'oi'); vane=np.where(X>0,wo,wi); a_=np.where(X>0,ang[0],ang[1]); a_=a_-6*smooth(.6,1,t); b0,st=barbs(X,Y,vane,a_,np.where(X>0,.10,.16),seed)
    n1=noise1(997,.9,seed+1); n2=noise1(997,3.7,seed+2); side=np.where(X>0,1,-1); fr=np.abs(n1(b0+side*400))*.6+np.abs(n2(b0+side*200))*.7; edge=vane*(1-wear*fr*(1+2.2*smooth(.72,1,t)))-.15; d=edge-np.abs(X); al=np.clip(d/soft+.5,0,1)
    for j in range(splits):
        sd=r.choice([-1,1],p=[.72,.28]); bj=r.uniform(.22,.9)*L; x1=r.uniform(.25,.7); wd=r.uniform(.4,1.7); q=np.clip((np.abs(X)/np.maximum(vane,.1)-x1)/(1-x1),0,1); al*=np.where(X*sd>0,1-np.clip((wd*q**.8-np.abs(b0-bj+.6*n1(np.abs(X)*3+j*50)))/.25+.5,0,1)*(q>0),1)
    rw=(shaft[0]*(1-t)**.8+shaft[1])/2; rs=np.clip((rw-np.abs(X))/.18+.5,0,1); rb=np.sqrt(np.clip(1-(X/rw)**2,0,1))*rw*.32
    e=np.clip(np.abs(X)/np.maximum(edge,.1),0,1); H=.075*st*(1-rs)*smooth(0,1.4,np.abs(X)-rw)+rb+cam*(1-e**2)*np.minimum(1,vane/18)-.12*smooth(.8,1,e)-cam*.9*smooth(.80,1,t)**2
    H+=.03*noise2(Y/3.2+seed,np.abs(X)/9+40)                                   # faint growth bars
    N=normals(H.astype(np.float32),(s['Wi']+s['Wo'])*10/W_,L/H_); bar=noise1(997,2.6,seed+3)(Y+.35*np.abs(X))
    g=np.where(X>0,gl[0],gl[1])+.05*st+.03*bar-.10*smooth(.72,1,e)-.06*smooth(.9,1,t); sh_=np.where(X>0,sh[0],sh[1])*(1-.35*smooth(.7,1,e))*(1-.45*smooth(.93,1,t))*(1+.10*bar); hu=np.where(X>0,hue[0],hue[1])+.25*bar+.15*st
    g=g*(1-rs)+.56*rs; sh_=sh_*(1-rs)+.3*rs
    if down>0: q=1-smooth(down*.6,down,t); g=g*(1-q)+.18*q; sh_*=1-q
    dif=1+.16*st+.05*bar; ao=1-.22*(1-smooth(0,2.0,np.abs(X)-rw))*(1-rs)-.12*np.clip(-st,0,1); ao*=1-cover[0]*(1-smooth(cover[1]-.16,cover[1]+.14,t)); ao*=1-cover[2]*(1-smooth(-.15,.55,X/np.maximum(wo,.1))); store(isl,ss,nrm=N,sheen=np.clip(sh_,0,1),gloss=np.clip(g,.05,.85),ao=ao,a=al,dif=dif,col=tint(hu))
def cluster(isl,seed,n,length,wid,mm,kind):
    """several narrow feathers or hairs on one card, roots at the top. mm: card size (w,h)"""
    r=np.random.default_rng(seed); ss=3; x0,y0,w,h=atlas.R[isl]; W_,H_=w*ss,h*ss; X,Y=np.meshgrid((np.arange(W_)+.5)/W_*mm[0]-mm[0]/2,(np.arange(H_)+.5)/H_*mm[1]); A=np.zeros((H_,W_)); Hh=np.zeros_like(A); G=np.full_like(A,.3); S=np.zeros_like(A); D=np.ones_like(A); HU=np.zeros_like(A)
    for j in range(n):
        f=(j+.5)/n*2-1; cx=f*(mm[0]/2-wid*.55)*(.55 if kind=='hack' else .85)+r.normal(0,.3); L=length*r.uniform(.78,1)*(1-.14*abs(f)); lean=f*mm[0]*.16+r.normal(0,.6); bow=r.normal(0,.8); t=np.clip(Y/L,0,1.2); c=cx+lean*t+bow*t*t; x=X-c
        if kind=='hack': hw=wid/2*np.interp(t,[0,.12,.4,.62,.8,.92,1,1.01],[.55,.85,1,.92,.62,.34,.08,0]); ang,cu=20,.05
        elif kind=='shag': hw=wid/2*np.interp(t,[0,.1,.45,.7,.88,1,1.01],[.7,.95,1,.8,.42,.06,0]); ang,cu=13,.04
        else: hw=wid/2*np.interp(t,[0,.15,.7,1,1.01],[1,1,.72,.22,0]); ang,cu=20,.0
        if kind=='bris': al=np.clip((hw-np.abs(x))/.10+.5,0,1); hgt=np.sqrt(np.clip(1-(x/np.maximum(hw,.02))**2,0,1))*hw; st=0*x; g=.34; sh=0.
        else:
            b0,st=barbs(x,Y,np.maximum(hw,.3),ang,cu,seed*7+j); n1=noise1(997,.8 if kind=='hack' else .45,seed*13+j); fr=np.abs(n1(b0+np.sign(x)*300)); loose=.10 if kind=='hack' else .20; edge=hw*(1-loose*fr*(1+2*smooth(.6,1,t))); al=np.clip((edge-np.abs(x))/(.25 if kind=='hack' else .3)+.5,0,1); hgt=.55*(1-np.clip(np.abs(x)/np.maximum(hw,.2),0,1)**2)+.09*st+.25*np.exp(-(x/.35)**2)+.5*t; g=.63 if kind=='hack' else .42; sh=.85 if kind=='hack' else .2
        al=al*(t<1.0)*(Y>0); A=A*(1-al)+al if kind!='x' else A; lift=j%3*.35; Hh=Hh*(1-al)+(hgt+lift)*al; G=G*(1-al)+al*(g+.05*st+r.normal(0,.02)); S=S*(1-al)+al*(sh*(1-.4*smooth(.75,1,t))); D=D*(1-al)+al*(1+.18*st+r.normal(0,.05)); HU=HU*(1-al)+al*(.25+r.normal(0,.3)+.2*st)
    N=normals(cv2.GaussianBlur(Hh.astype(np.float32),(0,0),1.1),mm[0]/W_,mm[1]/H_); store(isl,ss,nrm=N,sheen=np.clip(S,0,1),gloss=np.clip(G,.05,.8),a=np.clip(A,0,1),dif=D,col=tint(HU) if kind!='bris' else np.broadcast_to(MATTE*.9,HU.shape+(3,)),ao=np.clip(.72+.28*Hh/np.maximum(np.percentile(Hh,97),.1),.4,1))
# --- body plumage ------------------------------------------------------------------------------------------------
def region(k,c):
    """station k, c=1 belly .. -1 back -> feather length, width (mm), exposed share, point (0 round 1 lance), gloss, sheen, hue, looseness, step height mm, wander deg"""
    #            front of face  head top   head side  nape      throat     breast     belly      flank      mantle     back       up.tail    un.tail
    T=dict(L=   [5.0,   7.5,   7.5,   16,   30,   26,   36,   34,   25,   27,   36,   36],
           Wd=  [1.9,   3.8,   3.8,   7.5,  6.4,  12,   19,   18,   15.5, 17,   18,   18],
           ex=  [.40,   .36,   .36,   .36,  .34,  .36,  .36,  .36,  .40,  .38,  .38,  .36],
           pt=  [.8,    .35,   .35,   .45,  1.0,  .5,   .55,  .5,   .12,  .12,  .15,  .45],
           gl=  [.36,   .53,   .51,   .53,  .62,  .53,  .38,  .44,  .62,  .58,  .62,  .42],
           sh=  [.05,   .55,   .50,   .55,  .85,  .55,  .10,  .28,  .80,  .70,  .80,  .20],
           hu=  [0,     .3,    .1,    .5,   -.1,  .2,   .0,   .1,   .55,  .45,  .3,   .1],
           lo=  [.6,    .30,   .30,   .35,  .22,  .42,  .85,  .75,  .12,  .22,  .16,  .70],
           st=  [.22,   .20,   .20,   .40,  .60,  .42,  .20,  .28,  .55,  .50,  .55,  .25],
           wa=  [10,    8,     8,     9,    8,    8,    12,   11,   5,    6,    5,    9])
    b=np.clip(-c,0,1); f=np.clip(c,0,1); s=1-np.abs(c); w=np.zeros((12,)+np.shape(k)); face=1-smooth(.5,1.5,k); hd=(1-smooth(3.6,5.0,k))*(1-face); w[0]=face; thr=smooth(1.4,2.7,k)*(1-smooth(7.6,9.4,k))*smooth(.12,.55,c)
    w[1]=hd*(1-thr)*smooth(-.1,.5,b); w[2]=hd*(1-thr)*(1-smooth(-.1,.5,b)); nk=smooth(3.6,5.0,k)*(1-smooth(7.0,8.6,k)); w[3]=nk*(1-thr); w[4]=thr*(1-face); to=smooth(7.0,8.6,k)*(1-smooth(13.6,14.8,k))
    up=smooth(-.15,.35,-c); br=1-smooth(10.2,11.8,k); w[5]=to*(1-thr)*(1-up)*br; w[6]=to*(1-up)*(1-br)*smooth(.2,.6,c); w[7]=to*(1-up)*(1-br)*(1-smooth(.2,.6,c)); m=1-smooth(10.4,11.8,k); w[8]=to*up*m; w[9]=to*up*(1-m); tl=smooth(13.6,14.8,k); w[10]=tl*up; w[11]=tl*(1-up); w/=np.maximum(w.sum(0),1e-9)
    return {n:np.tensordot(np.array(v,float),w,1) for n,v in T.items()}
def plumage(scale=1):
    x0,y0,w,h=atlas.R['body']; W_,H_=w-1,h; u=np.arange(W_)/W_; v=np.arange(H_)/(H_-1); U,V=np.meshgrid(u,v); P=np.stack([BODY.at(U[j],V[j]) for j in range(H_)]).astype(np.float32)*10      # mm
    Pu=(np.roll(P,-1,1)-np.roll(P,1,1))/2; Pv=np.gradient(P,axis=0); mu=np.linalg.norm(Pu,axis=-1); mv=np.linalg.norm(Pv,axis=-1); Nn=np.cross(Pv,Pu); Nn/=np.linalg.norm(Nn,axis=-1,keepdims=True); mid=P.mean(1,keepdims=True); Nn*=np.sign((Nn*(P-mid)).sum(-1).mean()); area=mu*mv
    print('body px/mm along %.1f..%.1f around %.1f..%.1f area cm2 %.0f'%(1/mv.max(),1/mv.min(),1/mu.max(),1/mu.min(),area.sum()/100))
    st=st_of_v(v)[:,None]*np.ones((1,W_)); c=np.cos(2*np.pi*U); R=region(st,c)
    # roots: random points thinned out to the local spacing
    exL,exW=R['L']*R['ex'],R['Wd']*.60; dens=area/(exL*exW); p=(dens/dens.sum()).ravel(); want=int(dens.sum()*1.05); cand=rng.choice(p.size,size=want*14,p=p); print('feathers wanted',want); CP=P.reshape(-1,3)[cand]; CL=exL.ravel()[cand]; CW=exW.ravel()[cand]; fl=Pv.reshape(-1,3)[cand]; fl/=np.linalg.norm(fl,axis=1,keepdims=True); la=np.cross(Nn.reshape(-1,3)[cand],fl)
    keep=[]; cell={}; cs_=6.0; key=np.floor(CP/cs_).astype(int)
    for i in range(len(cand)):
        rr=max(CL[i],CW[i]); m=int(np.ceil(rr/cs_)); a,b,d=key[i]; ok=True
        for da in range(-m,m+1):
            for db in range(-m,m+1):
                for dd in range(-m,m+1):
                    q=cell.get((a+da,b+db,d+dd))
                    if q:
                        D=CP[q]-CP[i]
                        if (((D@fl[i])/CL[i])**2+((D@la[i])/CW[i])**2).min()<.62: ok=False; break
                if not ok: break
            if not ok: break
        if ok: keep.append(i); cell.setdefault((a,b,d),[]).append(i)
    ids=cand[keep]; print('feathers placed',len(ids)); rows,cols=np.unravel_index(ids,(H_,W_)); order=np.argsort(-(rows+rng.normal(0,2,len(rows))))
    H=np.zeros((H_,W_),np.float32); G=np.full_like(H,.25); S=np.zeros_like(H); HU=np.zeros_like(H); D=np.ones_like(H); E=np.zeros_like(H); t0=time.time()
    for q in order:
        r0,c0=rows[q],cols[q]; g=lambda n:float(R[n][r0,c0]); L=g('L')*rng.uniform(.9,1.12); Wd=g('Wd')*rng.uniform(.88,1.1); pt=g('pt'); lo=g('lo'); p0=P[r0,c0]; n=Nn[r0,c0]; f=Pv[r0,c0]/mv[r0,c0]; l=np.cross(n,f); an=np.radians(rng.normal(0,g('wa'))); f,l=f*np.cos(an)+l*np.sin(an),l*np.cos(an)-f*np.sin(an)
        back=.12*L; r1=min(H_,int(r0+L*1.05/mv[r0:min(H_,r0+int(L/mv[r0,c0])+2),c0].min())+2); ra=max(0,int(r0-back/mv[r0,c0])-1); cw=int((Wd*.62+L*abs(np.sin(an)))/mu[max(0,r0-3):r1:4,c0].min())+3; cw=min(cw,W_//2-1); ci=np.arange(c0-cw,c0+cw+1)%W_; dP=P[ra:r1][:,ci]-p0; x=dP@f; y=dP@l; z=dP@n; rho=np.sqrt(x*x+y*y)+1e-6; k=np.sqrt(rho*rho+z*z)/rho; x=x*k; y=y*k; s=x/L
        s0=.55-.25*pt; prof=np.where(s<s0,np.interp(s,[-.15,0,s0],[.3,.55,1]),np.clip(1-((s-s0)/(1-s0)).clip(0,1)**(2.4-1.0*pt),0,1)**(.62+.38*pt)); hw=Wd/2*prof; seed=int(rng.integers(1,900)); b0,sk=barbs(y,x,np.maximum(hw,.5),34-10*pt,.08,seed); n1=noise1(997,.8,seed); fr=np.abs(n1(b0+np.sign(y)*200+seed))
        ed=hw*(1-lo*.42*fr)-.05; soft=.35+.5*lo; al=np.clip((ed-np.abs(y))/soft+.5,0,1)*(s<1)*(s>-.12)
        if lo>.15: al*=1-lo*.55*smooth(.80,1.0,np.maximum(s,np.abs(y)/np.maximum(hw,.3)))*(sk>.05)
        big=min(1,Wd/9); e=np.clip(np.abs(y)/np.maximum(hw,.3),0,1); hh=g('st')*(.10+.9*np.clip(s,0,1))+.16*big*Wd/12*(1-e*e)+(.050+.02*lo)*sk*min(1,Wd/5)+.10*big*np.exp(-(y/.30)**2)-.10*g('st')*smooth(.6,1,e)
        sub=np.ix_(np.arange(ra,r1),ci); a=al.astype(np.float32); H[sub]=H[sub]*(1-a)+(hh+rng.normal(0,.05))*a; gl=g('gl')*rng.uniform(.94,1.05)+.05*sk-.09*smooth(.55,1,e)-.10*smooth(.86,1,s); G[sub]=G[sub]*(1-a)+gl*a; S[sub]=S[sub]*(1-a)+g('sh')*rng.uniform(.90,1.05)*(1-.45*smooth(.55,1,np.maximum(e,(s-.5)*2)))*a; HU[sub]=HU[sub]*(1-a)+(g('hu')+rng.normal(0,.15)+.18*sk)*a; D[sub]=D[sub]*(1-a)+(1+.20*sk+rng.normal(0,.03))*a
    print('painted %.0f s'%(time.time()-t0)); np.savez_compressed('plumage.npz',H=H,G=G,S=S,HU=HU,D=D,mu=mu,mv=mv,st=st,c=c)
def body_maps():
    z=np.load('plumage.npz'); H,G,S,HU,D,mu,mv,st,c=(z[k] for k in ('H','G','S','HU','D','mu','mv','st','c')); pad=lambda a:np.concatenate([a[:,-8:],a,a[:,:8]],1)
    # belly, flank and vent are loose and hairy: no feather has an edge there, only soft tufts and fine strands
    sb=smooth(.36,.80,region(st,c)['lo'])*(st>2.5); wr=lambda a,s1,s2:cv2.GaussianBlur(np.concatenate([a[:,-40:],a,a[:,:40]],1),(0,0),sigmaX=s1,sigmaY=s2)[:,40:-40]; hh_,ww_=H.shape; X_=np.cumsum(mu,1); X_=X_/X_[:,-1:]*400; Y_=np.cumsum(mv,0); wd=3.0*noise2(X_*.05,Y_*.035); strand=noise2((X_+wd)*1.25,Y_*.085+7)*.6+noise2((X_+wd*1.4)*2.3+50,Y_*.16)*.4; ed=np.minimum(np.arange(ww_),np.arange(ww_)[::-1]); strand=strand*smooth(0,14,ed)[None]
    H=(H*(1-sb)+(wr(H,6,8)+.085*strand)*sb).astype(np.float32); G=G*(1-sb)+(wr(G,6,8)+.05*strand)*sb; S=S*(1-sb)+wr(S,6,8)*sb; HU=HU*(1-sb)+wr(HU,8,8)*sb; D=D*(1-sb)+(1+.16*strand)*sb
    Hp,mp,vp=pad(H),pad(mu),pad(mv); N=normals(Hp,mp,vp)[:,8:-8]; N[...,:2]*=1.0; bl=cv2.GaussianBlur(Hp,(0,0),5)[:,8:-8]; ao=np.clip(1-.85*np.clip(bl-H,-.2,.6)/.42,.22,1.05).clip(0,1)
    d=lambda a:np.concatenate([a,a[:,:1]],1); lo=tint(HU); store('body',1,nrm=d(N),sheen=np.clip(d(S),0,1),gloss=np.clip(d(G),.05,.80),ao=d(ao),dif=d(D),col=d(lo.astype(np.float32)))
# --- horn, skin, eye ---------------------------------------------------------------------------------------------
def grids(isl,ss=1): x,y,w,h=atlas.R[isl]; return np.meshgrid((np.arange(w*ss)+.5)/(w*ss),(np.arange(h*ss)+.5)/(h*ss))
def plain(isl,col,gl,N=None,ao=None,ss=1):
    """surface without sheen: colour is final (linear)"""
    x,y,w,h=atlas.R[isl]; sh=(h*ss,w*ss); store(isl,ss,col=np.broadcast_to(col,sh+(3,)),gloss=np.broadcast_to(gl,sh),sheen=np.full(sh,-1.),dif=np.ones(sh),nrm=N if N is not None else np.broadcast_to([0,0,1.],sh+(3,)),ao=ao if ao is not None else np.ones(sh),a=np.ones(sh))
def billtex():
    for isl,up in (('billU',True),('billL',False)):
        ss=2; U,V=grids(isl,ss); A=-1.6+V*(8.91 if up else 8.19); q=np.clip(U/.72,0,1)*2-1; ins=U>.73; mm=(38/U.shape[1]/.72 if up else 30/U.shape[1]/.72,(89 if up else 82)/V.shape[0]); r=noise2(U*60,V*9+3)*.5+noise2(U*140,V*22)*.35; pit=noise2(U*210,V*330); grow=noise2(U*6+20,V*70)*.6+noise2(U*9,V*150+7)*.4; edge=smooth(.80,1.,np.abs(q)); tip=smooth(5.4,7.2,A); ridge=np.exp(-(q/.16)**2)
        H=.055*r+.016*pit+.05*grow*(1-.5*tip)-.10*smooth(.86,1,np.abs(q))+.16*np.exp(-((np.abs(q)-.93)/.035)**2)
        for j in range(16): x=rng.uniform(-1,1); a=rng.uniform(.5,6.6); L=rng.uniform(.3,1.2); s=rng.normal(0,.16); H-=.05*rng.uniform(.4,1)*np.exp(-(((q-x)-s*(A-a))/.012)**2)*np.exp(-((A-a)/L)**2)
        N=normals(cv2.GaussianBlur(H.astype(np.float32),(0,0),1.0),*mm); base=s2l([23,23,25]); wear=np.clip(.55*edge*(.5+.8*r)+.5*tip*(.35+.6*grow)+.25*ridge*(.2+r),0,1); C=base+(s2l([62,60,58])-base)*(wear*.45)[...,None]; C=C*(1+.18*grow+.10*r)[...,None]; mth=s2l([64,42,44]); C=np.where(ins[...,None],mth*(.55+.45*smooth(.0,.7,V))[...,None],C); gl=np.where(ins,0.5,.50+.05*r-.12*wear+.04*grow); plain(isl,C,np.clip(gl,.1,.8),N,np.where(ins,.75,1-.12*np.clip(-r,0,1)),ss)
def scales(isl,rowsmm,size,seed,ss=2,front=(.25,.17)):
    """scutes across the front (u=front centre), small scales elsewhere"""
    U,V=grids(isl,ss); w,h=size; X,Y=U*w,V*h; r=np.random.default_rng(seed); du=np.abs(((U-front[0]+.5)%1)-.5); fr=1-smooth(front[1]*.8,front[1],du); b=Y+1.2*(du/front[1])**2; k=b/rowsmm; ph=k-np.floor(k); H1=.42*(1-np.exp(-ph*9))*(1-.55*ph)+.05*noise2(X*1.5,Y*.8)
    n=int(w*h/1.6); pts=np.stack([r.uniform(0,w,n),r.uniform(0,h,n)],1); P2=np.concatenate([pts,pts+[w,0],pts-[w,0]]); d,_=cKDTree(P2).query(np.stack([X.ravel(),Y.ravel()],1),k=2,workers=4); g=(d[:,1]-d[:,0]).reshape(X.shape); H2=.22*smooth(0,.42,g); H=H1*fr+H2*(1-fr); N=normals(cv2.GaussianBlur(H.astype(np.float32),(0,0),.9),w/U.shape[1],h/V.shape[0]); cre=1-np.clip(H/.25,0,1); C=s2l([25,24,26])*(1+.25*noise2(X*.8,Y*.5))[...,None]+(s2l([62,59,56])-s2l([25,24,26]))*(.28*cre)[...,None]; plain(isl,C,np.clip(.50+.06*noise2(X,Y)-.18*cre,.1,.8),N,1-.35*cre,ss)
def eyetex():
    U,V=grids('eye',4); r=np.hypot(U-.5,V-.5)*2; a=np.arctan2(V-.5,U-.5); R_=r*np.sin(np.radians(66))/np.sin(np.radians(54)); fib=noise2(a*18+80,R_*3)*.6+noise2(a*40+80,R_*5)*.4; iris=s2l([42,26,18])*(1+.55*fib)[...,None]; pup=s2l([5,4,5]); k=smooth(.40,.46,R_+.0*fib)[...,None]; C=pup+(iris-pup)*k; lim=smooth(.80,.98,R_)[...,None]; C=C*(1-lim*.88); plain('eye',C,.93,None,None,4)
    U,V=grids('skin',2); n=noise2(U*40,V*26); H=.10*n+.12*np.sin(V*2*np.pi*9+n*3)*(V<.5)+.05*noise2(U*110,V*80); plain('skin',s2l([22,21,22])*(1+.3*n)[...,None],np.where(V<.5,.42,.36)+.04*n,normals(cv2.GaussianBlur(H.astype(np.float32),(0,0),1.),22/U.shape[1],12/V.shape[0]),None,2)
    U,V=grids('mouth',2); n=noise2(U*20,V*30); C=np.where((V<.48)[...,None],s2l([44,24,26])*(.25+.75*V/.48)[...,None],s2l([70,46,48])*(.8+.3*n)[...,None]); plain('mouth',C,.62,None,np.where(V<.48,.35+.5*V/.48,.8),2)
def small():
    """plumage for the arm and the tibia: rows of little feathers, taken from the finished body picture"""
    x,y,w,h=atlas.R['small']; X,Y,W_,H_=atlas.R['body']; j=int(H_*.52); i=int(W_*.20); s=2
    for k in MAP: MAP[k][y:y+h,x:x+w]=cv2.resize(MAP[k][j:j+h*s,i:i+w*s],(w,h),interpolation=cv2.INTER_AREA)
def all_feathers():
    a=dict(gl=(.66,.58),hue=(.35,.0),sh=(.95,.45),cam=.6,cover=(.35,.24,.30))
    quill('P9',21,splits=3,**a); quill('P8',22,splits=2,**a); quill('P7',23,splits=2,**a); quill('P6',24,splits=3,**a); quill('P3',25,splits=2,**a); quill('S1',26,cam=.9,cover=(.45,.34,.40),splits=3,gl=(.67,.59),hue=(.5,.2),sh=(1.,.6)); quill('S7',27,cam=.9,cover=(.45,.36,.40),splits=2,gl=(.67,.60),hue=(.55,.3),sh=(1.,.7)); quill('S9',28,cam=1.1,cover=(.45,.38,.25),splits=1,gl=(.66,.64),hue=(.6,.5),sh=(1.,.95),ang=(34,38))
    quill('T1',31,cam=.9,cover=(.4,.32,.0),splits=3,gl=(.65,.65),hue=(.35,.3),sh=(.95,.95),ang=(36,36)); quill('T3',32,cam=.8,cover=(.4,.32,.25),splits=3,gl=(.65,.60),hue=(.35,.15),sh=(1,.7)); quill('T6',33,cam=.8,cover=(.4,.32,.25),splits=4,gl=(.65,.58),hue=(.3,.0),sh=(1,.5))
    for i,(n,sd) in enumerate((('cov1',41),('cov2',42),('cov3',43),('cov4',44),('cov5',45),('scap1',46),('scap2',47))): quill(n,sd,cam=.85,cover=(.62,.42,.45) if n[:3]=='cov' else (.55,.40,.25),splits=1 if n in('cov1','cov2','scap1') else 0,gl=(.64,.63),hue=(.45,.4),sh=(.85,.82),ang=(38,38),soft=.6,shaft=(.55,.15),wear=.07,down=.10)
    for i in range(4): cluster(f'hack{i+1}',60+i,4,42,6.2,(18,44),'hack')
    for i in range(2): cluster(f'shag{i+1}',70+i,7,46,4.2,(15,48),'shag'); cluster(f'bris{i+1}',80+i,21,31,.55,(11,33),'bris')
def horn(): billtex(); scales('tarsus',6.4,(26,66),3); scales('toe',3.0,(24,46),4,front=(.25,.2)); U,V=grids('claw',2); n=noise2(U*30,V*6); plain('claw',s2l([22,21,22])*(1+.3*n)[...,None]+(s2l([70,66,62])*.25*smooth(.6,1,V)[...,None]),.60,normals((.06*n).astype(np.float32),20/U.shape[1],16/V.shape[0]),None,2); eyetex()
def write(out='tex'):
    os.makedirs(out,exist_ok=True); sh=MAP['sheen']; f=sh<0; s=np.clip(sh,0,1)[...,None]; C=np.where(f[...,None],MAP['col'],(MATTE*(1-s)+MAP['col']*s)*MAP['dif'][...,None]); M=np.where(f,0,MET[0]+(MET[1]-MET[0])*np.clip(sh,0,1))
    # colour runs on under the cut edge so that no light fringe can appear in the small mips
    rgb=(l2s(C)*255+.5).clip(0,255).astype(np.uint8); a=(MAP['a']*255+.5).clip(0,255).astype(np.uint8); cv2.imwrite(out+'/Raven_BaseColor.png',np.dstack([rgb[...,::-1],a]),[cv2.IMWRITE_PNG_COMPRESSION,6]); n=MAP['nrm']; cv2.imwrite(out+'/Raven_Normal.png',((n[...,::-1]*.5+.5)*255+.5).clip(0,255).astype(np.uint8),[cv2.IMWRITE_PNG_COMPRESSION,6])
    mk=np.dstack([np.zeros_like(M),MAP['ao']*.6,M,np.clip(MAP['gloss'],0,1)]); cv2.imwrite(out+'/Raven_Mask.png',(mk*255+.5).clip(0,255).astype(np.uint8),[cv2.IMWRITE_PNG_COMPRESSION,6]); print('textures written')
if __name__=='__main__':
    t=time.time()
    if 'plum' in sys.argv or not os.path.exists('plumage.npz'): plumage()
    body_maps(); all_feathers(); horn(); small(); write(); print('%.0f s'%(time.time()-t))
    prev=cv2.imread('tex/Raven_BaseColor.png',-1); nn=cv2.imread('tex/Raven_Normal.png'); mk=cv2.imread('tex/Raven_Mask.png',-1); g=(np.clip(prev[...,:3].astype(float)*2.2,0,255)*(prev[...,3:]/255)+np.array([90,40,90])*(1-prev[...,3:]/255)).astype(np.uint8); cv2.imwrite('look/tex.jpg',np.hstack([cv2.resize(x,(1024,1024),interpolation=cv2.INTER_AREA) for x in (g,nn,np.repeat(mk[...,3:],3,2))]),[cv2.IMWRITE_JPEG_QUALITY,88])
