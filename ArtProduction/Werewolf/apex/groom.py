# Where fur grows on the apex werewolf, how long and in which direction, and the three tiers of hair cards.
import numpy as np, math
from kit import *; import body as B, head as H
from skel import *
ss=lambda a,b,v:(lambda t:t*t*(3-2*t))(np.clip((v-a)/(b-a),0,1))
un=lambda v:v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-9)
def seg(P,a,b): a=np.array(a,float); b=np.array(b,float); ba=b-a; t=np.clip(((P-a)@ba)/(ba@ba),0,1); return np.linalg.norm(P-a-t[:,None]*ba,axis=1),t
def lim(d,p,a=26,w=None,b=9):          # a ribbon bends over its flat side (a degrees a joint) and hardly at all sideways (b degrees)
    if w is not None: k=(d*w).sum(1,keepdims=True); m=math.sin(math.radians(b)); d=un(d+w*(np.clip(k,-m,m)-k))
    c=(d*p).sum(1,keepdims=True); k,s=math.cos(math.radians(a)),math.sin(math.radians(a)); return np.where(c<k,p*k+un(d-p*c)*s,d)
def patch(P,f,s=0.): x,y,z=P.T*f; return .5*(np.sin(x+2.1*np.sin(y*.8+s))*np.sin(y*.9+1.7*np.sin(z*.65+s))+np.sin(z*.55+x*.4+s*2))
def field(P0,N0):
    """growth direction, length, lift in degrees, coverage 0..1 and region weights for surface points"""
    s=np.sign(P0[:,0]); s[s==0]=1; M=np.c_[s,np.ones((len(s),2))]; P=P0*M; N=N0*M; x,y,z=P.T; n=len(P); W=np.full(n,1e-6); F=np.zeros((n,3)); L=np.zeros(n); Li=np.zeros(n); K=np.zeros(n); pa=patch(P,46); pb=patch(P,21,1.3)
    def add(w,d,l,li,k):
        nonlocal W,F,L,Li,K; w=np.broadcast_to(np.asarray(w,float),n); W=W+w; F=F+w[:,None]*(d if np.ndim(d)==2 else np.tile(unit(d),(n,1))); L=L+w*l; Li=Li+w*li; K=K+w*k
    # ---- trunk and neck. T runs 0 at the pelvis to 10 at the skull
    pts=np.c_[np.zeros(len(TP)),TP]; best=np.full(n,9.); T=np.zeros(n); D=np.zeros((n,3))
    for i in range(len(pts)-1): d,t=seg(P,pts[i],pts[i+1]); m=d<best; best[m]=d[m]; T[m]=i+t[m]; D[m]=unit(pts[i]-pts[i+1])
    dors=np.c_[np.zeros(n),D[:,2],-D[:,1]]; a=(N*dors).sum(1); r=np.interp(T,np.arange(len(TW)),TW); hc=np.zeros(n); c=np.stack([np.zeros(n),np.interp(T,np.arange(len(TP)),TP[:,0]),np.interp(T,np.arange(len(TP)),TP[:,1])],1); ang=np.degrees(np.arctan2(x,((P-c)*dors).sum(1)))      # 0 spine, 90 flank, 180 belly
    w=np.exp(-(best/(r*1.30))**2*1.5)*ss(.44,.30,x)
    neck=ss(6.5,7.7,T); mane=ss(4.2,7.2,T); crest=np.exp(-(x/.170)**2)*ss(105,50,ang); bk=ss(88,62,ang); fl=1-bk
    kb=bk; ks=ss(104,76,ang+pa*13)*ss(5.6,5.0,T)*(.55+.45*ss(2.7,1.8,T)); fr=ss(96,112,ang)*ss(166,152,ang); chest=np.maximum(ss(.080,.030,x+pa*.012)*ss(150,166,ang)*ss(4.15,4.9,T),ss(6.55,7.15,T+pa*.18-fr*.55)); hip=ss(1.75,1.25,T+pa*.22); trail=ss(.030,.012,x+pa*.006)*ss(150,166,ang)*ss(2.05,1.70,T)*.55
    k=np.maximum.reduce([kb,ks,chest,hip,trail])
    l=bk*(.140+.095*mane+.120*crest*mane)+fl*(.080+.185*neck+.070*hip); l=l*(1-.52*ss(95,125,ang)*neck); l=np.where((ang>140)&(T<7.1)&(T>2),.080+.060*ss(4.6,6.6,T),l)
    li=11+40*crest*ss(4.2,7.0,T)+19*mane*bk*(1-crest)+21*neck*fl*ss(150,95,ang)+8*neck*fl
    side=np.c_[np.ones(n),np.zeros((n,2))]; g=np.array((0,0,-1.)); d=D+g*(.30*fl+.25*hip+.35*neck*fl)[:,None]+side*(.85*neck*np.clip(x/.13,0,1)+.22*mane*bk)[:,None]+np.array((0,0,1.))*(crest*neck*.55)[:,None]; add(w*1.0,un(d),l,li,k)
    def limb(gm,sg,fn,u0=-.1,u1=1.1,wt=1.0):
        d,t=seg(P,gm.a,gm.b); w=np.exp(-(d/sg)**2*1.9)*wt*(1 if u0<0 else ss(u0-.1,u0+.05,t)); fa=N@gm.f; oa=N@gm.o; an=np.degrees(np.arctan2(oa,fa))%360; l,li,k,dr=fn(t,fa,oa,an); add(w,un(gm.t[None]+dr),l,li,k)
    z3=np.zeros((n,3)); gv=np.tile(g,(n,1)); arc=lambda an,a0,a1,so:ss(a0-so,a0+so,an+pa*16)*ss(a1+so,a1-so,an+pa*16)        # soft angular window
    out=lambda gm:np.tile(gm.o,(n,1))
    limb(UA,.150,lambda t,f,o,an:(.150-.030*t,11+5*ss(.3,0,t),np.maximum(arc(an,62-26*(1-ss(.10,.50,t)),236,16),ss(.10,-.02,t)*ss(-.5,.0,o)),gv*.25))
    gl=lambda t:np.sin(np.clip(t*1.02+.04,0,1)*np.pi)**.55
    limb(FA,.120,lambda t,f,o,an:(.105+.075*gl(t),13,arc(an,34,268,15)*ss(1.03,.93,t+pa*.03)*ss(-.12,.0,t+(an<120)*(t-.10)*1.0),gv*.30+un(N)*.0-np.tile(FA.t,(n,1))*(ss(.16,.0,t)*ss(120,170,an)*ss(260,210,an)*1.7)[:,None]))
    limb(TH,.175,lambda t,f,o,an:(.135+.030*ss(-.1,.8,-f),10,np.maximum(ss(.34,.18,t+pa*.05),arc((an-300)%360,96,282,16)*ss(1.05,.90,t)),gv*.45))
    limb(SH,.115,lambda t,f,o,an:(.115+.060*np.sin(np.clip(t,0,1)*np.pi),11,ss(.02,.17,t+pa*.035)*np.maximum(ss(-.9,-.45,o),ss(.45,.6,t)),gv*.70))
    limb(MT,.100,lambda t,f,o,an:(.100-.035*t,10,np.ones(n),gv*.25))
    for i in range(6): u,v=J['tail%d'%i],J['tail%d'%(i+1)]; d,t=seg(P,u,v); add(np.exp(-(d/.105)**2*2)*1.6*ss(.16,.09,x)*ss(-.21,-.29,y),(v-u),.150+.050*math.sin((i+.5)/6*3.14)+.05*(i==5),8,1.0)
    # ---- hands and paws
    hd=(P-W0)@HT; hand=ss(-.015,.020,hd)*(x>.50)*(z<1.12); kh=ss(.115,.030,hd+pa*.02)*ss(.0,.45,N@HD); F=F*(1-hand)[:,None]+np.tile(HT,(n,1))*hand[:,None]*W[:,None]; L=L*(1-hand)+.058*hand*W; Li=Li*(1-hand)+20*hand*W; K=K*(1-hand)+kh*hand*W
    F=un(F); L=L/W; Li=Li/W; K=K/W; fo=ss(.165,.110,z)*(x<.45)*(y>-.12); yb=y-J['ball'][1]; F=F*(1-fo)[:,None]+np.array((.12,1,-.35))*fo[:,None]; L=L*(1-fo)+(.050-.020*ss(.02,.12,yb))*fo; Li=Li*(1-fo)+15*fo; K=K*(1-fo)+fo*ss(.135,.070,yb+pa*.02)*ss(.018,.045,z)*ss(-.35,.05,N[:,2])
    # ---- head
    h=B.w2h(P); hN=N@B.HEADR; hx,hy,hz=h.T; ax=np.abs(hx); hw=ss(-.185,-.105,hy)*ss(.40,.32,np.sqrt(ax**2+(np.maximum(hy,0)*.72)**2+hz**2))*(P[:,1]>.42)
    q=H.jawi(h); low=(hz<np.interp(hy,(-.05,.07,.30),(-.10,-.075,-.075))); under=low*ss(-.092,-.112,q[:,2])*ss(.262,.225,q[:,1])*ss(.35,-.10,hN[:,2])         # underside of the lower jaw only
    crown=ss(.118,.050,hy)*ss(.045,.085,hz); ruff=ss(.078,.010,hy)*ss(.050,.078,ax)*ss(.085,.030,hz)*(1-low*ss(.0,.045,hy)); jaw=under*ss(.21,.06,q[:,1]); beard=under*ss(.060,.035,ax)*ss(.02,.10,q[:,1])
    de,te=seg(h,(.080,-.050,.098),(.158,-.168,.262)); ear=ss(.078,.066,de)*ss(.05,.16,te); d=np.zeros((n,3)); d[:,1]=-1; d[:,2]=.95*crown-.25*ruff-.75*jaw-1.9*beard; d[:,0]=.95*ruff+.75*crown*np.clip(ax/.08,0,1)
    bk=ss(.085,-.09,hy); ne=ss(.120,.070,np.linalg.norm(np.c_[ax-.080,(hy+.035)*.8,(hz-.110)*.5],axis=1)); bk=ss(.030,-.13,hy)*(1-.80*ne*ss(-.12,-.06,hy)); l=.024+crown*(.018+.270*bk)+ruff*(.030+.180*bk)+jaw*(.050+.080*ss(.12,-.02,hy))+beard*.080; li=18+46*crown*bk+30*ruff*bk+16*jaw+18*beard; eye=np.linalg.norm(np.c_[ax,hy,hz]-H.EYE,axis=1); k=np.clip(crown+ruff+jaw+beard,0,1)*ss(.034,.050,eye)
    inn=ear*ss(.0,.3,hN[:,1]*.8+hN[:,0]*.5); d=np.where((ear>.5)[:,None],np.tile(unit((.078,-.118,.164)),(n,1)),un(d)); l=np.where(ear>.5,.030+.032*inn*ss(.75,.2,te),l); li=np.where(ear>.5,14,li); k=np.where(ear>.5,(1-ss(.2,.5,inn)*np.clip(te*1.7,.15,1))*ss(1.0,.84,te),k); hw=np.maximum(hw,ear)
    k=np.where((hy>.040)&(ear<.5)&(np.maximum(jaw,beard)<.3)&(hz<np.interp(hy,(.04,.12),(-.020,.0))),0,k)
    F=F*(1-hw)[:,None]+(d@B.HEADR.T)*hw[:,None]; L=L*(1-hw)+l*hw; Li=Li*(1-hw)+li*hw; k=np.where((ear>.5)&(te>.30),0,k); K=K*(1-hw)+k*hw; F=un(F-N*(F*N).sum(1,keepdims=True)); mn=np.clip(mane*ss(110,60,ang)*(1-hw)*(x<.42)+hw*np.maximum(crown,ruff)+neck*(1-hw)*.8,0,1)
    return F*M,L,Li,np.clip(K,0,1),dict(crest=np.clip(crest*ss(5.2,6.8,T)*(1-hw)+hw*crown*bk*2.2,0,1),mane=mn,head=hw,ear=ear,tail=(z<1.3)*(y<-.33)*1.0,T=T,ang=ang)
def volnorm(P):          # shading normal of the coat as a volume: away from the bone axis, smooth everywhere, so single cards never read as plates
    s=np.sign(P[:,0]); s[s==0]=1; M=np.c_[s,np.ones((len(s),2))]; Q=P*M; A=np.zeros((len(P),3)); W=np.full(len(P),1e-9)
    def ax(a,b,r0,r1,k=1.0):
        nonlocal A,W; a=np.array(a,float); b=np.array(b,float); d,t=seg(Q,a,b); c=a+t[:,None]*(b-a); v=Q-c; r=r0+(r1-r0)*t; w=k*np.exp(-1.6*(d/r)**2)+k*.02*np.exp(-d/.10); A+=un(v)*w[:,None]; W+=w
    for i in range(len(TP)-1): ax((0,*TP[i]),(0,*TP[i+1]),TW[i]*1.15,TW[i+1]*1.15,1.0)
    for g_,r0,r1 in((UA,.105,.085),(FA,.080,.055),(TH,.140,.085),(SH,.080,.050),(MT,.055,.050)): ax(g_.a,g_.b,r0,r1,1.0)
    for i in range(6): ax(J['tail%d'%i],J['tail%d'%(i+1)],.06,.05,1.0)
    hc=B.h2w(np.array([[0.,-.03,.015],[0.,.10,-.01]])); ax(hc[0],hc[1],.13,.10,1.2); ax(J['ball'],J['ball']+np.array((0,.12,-.02)),.06,.05,.8); return un(A)*M
STRIP=dict(wide=((0,900),(900,900)),jag=((1800,520),(2320,520),(2840,520)),wisp=((3360,200),(3560,200)),tail=((3760,336),))
def cards(verts,faces,normals,near,budget=26000,seed=3,tiers=(1,2,3),share=(.53,.36,.11),wide=1.0):
    """returns dict v,f(tri),n,uv,col(R along,G id,B layer,A mane),root,tier"""
    rng=np.random.default_rng(seed); a,b,c=(verts[faces[:,i]] for i in range(3)); ar=np.linalg.norm(np.cross(b-a,c-a),axis=1)/2; A=ar.sum(); n=int(A*30000); f=rng.choice(len(faces),n,p=ar/A); r1,r2=np.sqrt(rng.random(n)),rng.random(n); bc=np.c_[1-r1,r1*(1-r2),r1*r2]; P=(verts[faces[f]]*bc[...,None]).sum(1); N=un((normals[faces[f]]*bc[...,None]).sum(1)); F,L,Li,K,I=field(P,N); da=A/n
    o=dict(v=[],f=[],n=[],uv=[],col=[],root=[],tier=[]); base=0; g=np.array((0,0,-1.)); rep=[]
    for tier in tiers:
        long=L>.10
        if tier==1: crw=I['crest']>.45; w=np.where(crw,np.clip(.10*L,.014,.028),np.where(I['mane']>.4,np.clip(.36*L,.030,.092),np.clip(.50*L,.011,.056)))*wide; cost=np.where(crw|(I['mane']>.4),8,np.where(L>.125,6,4)); lay=np.where(crw,7.5,np.where(I['mane']>.4,5.0,6.2)); el=np.full(n,1.0); dl=-5.; kmin=.46
        elif tier==2: w=np.where(crw,np.clip(.10*L,.014,.028),np.where(I['mane']>.4,np.clip(.22*L,.020,.055),np.clip(.36*L,.010,.042)))*wide; cost=np.where(crw,8,np.where(L>.125,6,4)); lay=np.where(crw,7.0,np.where(I['mane']>.4,4.2,4.0)); el=np.full(n,1.12); dl=4.; kmin=.30
        else: w=np.clip(.10*L,.009,.018)*wide; cost=np.full(n,4); lay=np.where(I['mane']>.4,.9,.6); el=np.full(n,1.22); dl=9.; kmin=.16
        ok=(K>kmin)&(L>(.054 if tier==1 else .048 if tier==2 else .036)*(1-.35*(I['head']<.5))); den=np.where(ok,lay*np.clip(K,.0,1)**.5/(w*L),0); den=np.where(I['ear']>.5,den*.8,den); tri=(den*cost).sum()*da; sc=budget*share[tier-1]/max(tri,1); den=den*sc
        # weighted dart throwing with a local spacing
        sp=.80/np.sqrt(np.maximum(den,1e-3)); sp=np.where(den>0,sp,9); key=rng.random(n)/np.maximum(den,1e-9); od=np.argsort(key)[:int((den>0).sum()*.9)]; ce=.05; G={}; acc=[]; want=(den.sum()*da); kq=np.floor(P/ce).astype(int)
        for i in od:
            if den[i]<=0: continue
            r=sp[i]; q=r*r; gx,gy,gz=kq[i]; m=int(r/ce)+1; p0,p1,p2=P[i]; bad=False
            for dx in range(-m,m+1):
                for dy in range(-m,m+1):
                    for dz in range(-m,m+1):
                        for e in G.get((gx+dx,gy+dy,gz+dz),()):
                            if (p0-e[0])**2+(p1-e[1])**2+(p2-e[2])**2<q: bad=True; break
                        if bad: break
                    if bad: break
                if bad: break
            if not bad: G.setdefault((gx,gy,gz),[]).append((p0,p1,p2)); acc.append(i)
            if len(acc)>=want*1.02: break
        S=np.array(acc); m=len(S); p,nn,fl,l,k=P[S],N[S],F[S],L[S]*el[S]*rng.uniform(.82,1.20,m)*(.42+.58*ss(.25,.85,K[S])),K[S]; wd=w[S]*rng.uniform(.86,1.16,m); mn=I['mane'][S]; li=np.radians(np.clip(Li[S]+dl*np.where(I['mane'][S]>.4,1,.4)+rng.normal(0,1.0 if tier==1 else np.where(I['mane'][S]>.4,2.5,1.6) if tier==2 else 5,m)+2.5*np.sin(p[:,0]*31+2*np.sin(p[:,2]*23))*np.sin(p[:,1]*27+p[:,2]*19),4,74)); tw=rng.normal(0,.045 if tier==1 else .085 if tier==2 else .20,m)+.27*np.sin(p[:,1]*31+p[:,2]*22+2*np.sin(p[:,0]*27))*np.sin(p[:,2]*37-p[:,0]*19); tw=tw+(I['crest'][S]>.45)*rng.normal(0,.13,m); sd=np.cross(nn,fl); fl=un(fl*np.cos(tw)[:,None]+sd*np.sin(tw)[:,None]); roll=np.radians(rng.normal(0,1,m)*np.where(mn>.5,3 if tier==1 else 8,1.5 if tier==1 else 4)); curl=rng.normal(0,.06 if tier==1 else .12 if tier==2 else .24,m)[:,None]+.12*np.sin(p[:,2]*33+p[:,1]*21+2*np.sin(p[:,0]*17))[:,None]; rank=rng.random(m); stf=rng.uniform(.75,1.05,m)[:,None]; idv=rng.random(m); lon=l>.125; crs=I['crest'][S]>.45
        tail=(I['tail'][S]>.5)&(p[:,2]<.42)&(tier<3); kind=np.where(tier==1,0,np.where(tier==2,2,5))+np.where(tier==1,rng.integers(0,2,m),np.where(tier==2,rng.integers(0,3,m),rng.integers(0,2,m))); edge_=(K[S]<.90)&(rng.random(m)<ss(.88,.55,K[S])); kind=np.where(edge_,rng.integers(5,7,m),kind); wd=np.where(edge_,np.minimum(wd,.015),wd); kind=np.where(crs&(tier<3),np.where(rng.random(m)<.42,rng.integers(5,7,m),rng.integers(2,5,m)),kind); kind=np.where(tail,7,kind); X0=np.array([0,900,1800,2320,2840,3360,3560,3760])[kind]/4096; XW=np.array([900,900,520,520,520,200,200,336])[kind]/4096; flip=rng.random(m)<.5; layer=np.clip({1:.22,2:.62,3:1.0}[tier]+rng.uniform(-.12,.12,m),0,1)
        big=(mn>.4)&(tier==1)
        for ns,cols in (((4,2),(3,2),(2,2)) if tier<3 else ((2,2),)):
            lng=crs|((mn>.4)&(tier==1)); q=np.nonzero(np.ones(m,bool) if tier==3 else lng if ns==4 else (lon&~lng) if ns==3 else (~lon&~lng))[0]; kq_=len(q)
            if kq_==0: continue
            ps=p[q]-nn[q]*(.005+.42*wd[q]*np.abs(np.sin(roll[q])))[:,None]; n_=nn[q].copy(); f_=fl[q].copy(); Ls=l[q][:,None]; st=Ls/ns; th=li[q][:,None]; ro=roll[q][:,None]; rows=[]; cr=curl[q]; mm=mn[q][:,None]
            for i in range(ns+1):
                t=i/ns
                if i>0:
                    an=th*(1-.55*(t-1/ns)*(1-.55*mm)); dr=lim(un(f_*np.cos(an)+n_*np.sin(an)*stf[q]+g*(.10+.30*t*t)*np.minimum(Ls/.16,1.3)*(1-.45*mm)+np.cross(n_,f_)*cr*t),dr,{2:26,3:21,4:15}[ns],wv); fr=ps+dr*st; q2,fn=near(fr); n_=un(n_*.55+volnorm(fr)*.27+fn*.18); h=((fr-q2)*n_).sum(1,keepdims=True); lo=({1:.0035+.016*t,2:.0065+.026*t,3:.010+.040*t}[tier]+rank[q][:,None]*(.004+.010*t))*np.minimum(Ls/.10,1.5); h2=np.maximum(h,lo)
                    if tier==1: hi=lo+Ls*(.16+.55*mm)*t+.35*np.sin(th)*Ls*t; h2=np.where(h2>hi,hi+(h2-hi)*.35,h2)
                    nw=fr+n_*(h2-h); dr=lim(un(nw-ps),pd,{2:26,3:21,4:15}[ns],wv); pd=dr; ps=ps+dr*st; f_=un(f_*.6+dr*.4-n_*((f_*.6+dr*.4)*n_).sum(1,keepdims=True))
                else: dr=un(f_*np.cos(th)+n_*np.sin(th)); pd=dr
                wn=un(np.cross(dr,n_)); wn=un(wn*np.cos(ro)+np.cross(dr,wn)*np.sin(ro)); wv=wn if i==0 else un(un(wo-dr*(wo*dr).sum(1,keepdims=True))*.62+wn*.38); wo=wv; ww=wd[q][:,None]*.5*(.80+.36*math.sin(min(t*1.25,1)*math.pi*.62))
                vn_=un(volnorm(ps)*(.80 if tier<3 else .6)+n_*(.20 if tier<3 else .4)); nb=vn_
                if cols==3:         # shallow V that wraps the limb
                    le,ri=ps-wv*ww,ps+wv*ww
                    for sgn,e in((-1,le),(1,ri)): e2,en=near(e); hh=((e-e2)*en).sum(1,keepdims=True); hc=((ps-near(ps)[0])*n_).sum(1,keepdims=True); tgt=np.clip(hc*.72,.0015,None); e+=en*np.where(hh<tgt,tgt-hh,np.where(hh>hc*1.5+.004,(hc*1.5+.004-hh)*.8,0));
                    rows+=[le,ps+n_*ww*.07,ri]; o['n']+=[]; nl=un(nb-wv*.14); nr=un(nb+wv*.14); rows_n=(un(vn_-wv*.12+dr*.10),un(vn_+dr*.10),un(vn_+wv*.12+dr*.10))
                else:
                    le,ri=ps-wv*ww,ps+wv*ww
                    if t<.99 and i>0:          # the sides follow the body instead of cutting into it
                        for e in(le,ri): e2,en=near(e); hh=((e-e2)*en).sum(1,keepdims=True); tg=.0012+.0075*t; e+=en*np.where((hh<tg)&(~crs[q])[:,None]&((en*n_).sum(1,keepdims=True)>.3),np.minimum(tg-hh,.022),0)
                    rows+=[le,ri]; rows_n=(un(vn_-wv*.14+dr*.12),un(vn_+wv*.14+dr*.12))
                if i==0: NR=[]
                NR+=list(rows_n)
            R_=cols*(ns+1); V=np.stack(rows,1).reshape(-1,3); NN=np.stack(NR,1).reshape(-1,3); uc=np.linspace(.015,.985,cols); U=[]
            for i in range(ns+1):
                for j in range(cols): uu=np.where(flip[q],1-uc[j],uc[j]); U.append(np.c_[X0[q]+XW[q]*uu,np.full(kq_,.004+.990*i/ns)])
            U=np.stack(U,1).reshape(-1,2); tt=np.repeat(np.arange(ns+1)/ns,cols); C=np.stack([np.tile(tt,kq_),np.repeat(idv[q],R_),np.repeat(layer[q],R_),np.repeat(mn[q],R_)],1)
            tr=[]
            for i in range(ns):
                for j in range(cols-1): a0=i*cols+j; tr+=[(a0,a0+1,a0+cols+1),(a0,a0+cols+1,a0+cols)] if (i+j)%2==0 else [(a0,a0+1,a0+cols),(a0+1,a0+cols+1,a0+cols)]
            o['f'].append((np.arange(kq_)[:,None,None]*R_+np.array(tr)[None]).reshape(-1,3)+base); base+=len(V); o['v'].append(V);o['n'].append(NN);o['uv'].append(U);o['col'].append(C);o['root'].append(np.repeat(p[q],R_,0));o['tier'].append(np.full(kq_*len(tr),tier))
        rep.append((tier,m,sum(len(x) for x in o['f']),'scale %.2f'%sc,'mane %d'%(I['mane'][S]>.4).sum()))
    o={k:np.concatenate(v) for k,v in o.items()}; o['report']=rep; return o
