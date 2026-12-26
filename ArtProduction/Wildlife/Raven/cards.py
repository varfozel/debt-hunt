"""Raven: loose feathers that break the outline: throat hackles, chin, nasal bristles, feathers of the tibia, flank and rump."""
from fold import *
def on_body(k,ang,side=1):
    """point and frame on the plumage: station k, ang degrees from the belly line round the side"""
    v=np.interp(k,np.arange(len(VS)),VS); u=side*ang/360.; p=BODY.at(u,v); du,dv,n=BODY.frame(np.array(u%1),np.array(v)); c=np.array([0,*(np.mean(BODY.at(np.linspace(0,1,9)[:-1],np.full(8,v)),0)[1:])]); n=n*np.sign(n@(p-c)); return p,unit(dv),n
def along_body(k,ang,L):
    """stations reached by going L cm (array) down the plumage from station k"""
    v=np.linspace(np.interp(k,np.arange(len(VS)),VS),1,160); p=BODY.at(np.full(160,ang/360.),v); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]; return st_of_v(np.interp(L,s,v))
def strip(M,isl,p,d,n,L,wd,Wt,nl=3,lift=.10,bow=.0,N0=None,keep=.75,uvs=(0,1),name='card',na=2):
    """soft card: root p sunk below the surface, normals mostly those of the body"""
    d=unit(d-n*(d@n)); t=np.linspace(0,1,nl+1); C=p-n*.12+d*(t*L)[:,None]+n*(np.sin(lift)*L*t*(1-.25*t)+bow*L*t*t)[:,None]; le=np.cross(n,d); q=np.linspace(-1,1,na); P=C[:,None]+le*(q[:,None]*wd/2)-n*(.16*wd*np.abs(q)**2)[:,None]; U,V=np.meshgrid((q+1)/2*(uvs[1]-uvs[0])+uvs[0],t); tu,tv=atlas.uv(isl,U,V); tn=unit(np.gradient(C,axis=0)); g=np.cross(le,tn); g*=np.sign((g@n))[:,None]; N=unit((N0 if N0 is not None else n)*keep+g[:,None]*(1-keep)+le*q[:,None]*.25); N=np.broadcast_to(N,P.shape); Wt=np.asarray(Wt); Wt=np.repeat(Wt,na,0) if Wt.ndim==2 else Wt; M.add(P,grid(nl+1,na),N,np.stack([tu,tv],-1),Wt,name)
def hackles(M,rows=((2.0,3,26,2.8),(2.7,4,38,3.6),(3.4,5,48,4.2),(4.1,5,54,4.7),(4.8,6,58,5.0),(5.5,6,60,5.0),(6.2,6,60,4.8),(6.9,6,58,4.5),(7.6,5,52,4.0)),nl=3):
    rng=np.random.default_rng(21); c=0
    for r,(k,n,sp,L) in enumerate(rows):
        for i in range(n):
            x=(i-(n-1)/2)/max((n-1)/2,.5)*sp+rng.normal(0,2.5)+(3 if r%2 else -3); kk=k+rng.normal(0,.12)+abs(x)/60*.25; p,d,nn=on_body(kk,abs(x),1 if x>=0 else -1); LL=L*rng.uniform(.9,1.12); W1=ring_weights(np.minimum(along_body(kk,abs(x),LL*np.linspace(0,1,nl+1)*.96),9.6),np.full(nl+1,x/360.)); d=d+np.cross(nn,d)*rng.normal(0,.10); strip(M,f'hack{c%4+1}',p,d,nn,LL,1.75*rng.uniform(.9,1.1),W1,nl,lift=rng.uniform(.12,.34)*np.interp(k,[2,4,6,7.6],[.8,1.15,1.0,.5]),bow=rng.uniform(-.10,.0),name='hackle'); c+=1
def chin(M):
    rng=np.random.default_rng(22)
    for i,(x,h) in enumerate(((-.62,-.75),(-.25,-1.1),(.25,-1.1),(.62,-.75),(-.45,-1.0),(.45,-1.0))):
        p=bill(-.55-.1*(i>3),h); P0=np.array([x,p[0],p[1]]); n=unit(np.array([x*1.2,0,0])+np.array([0,-BH[0],-BH[1]])*1.0); d=np.array([rng.normal(0,.08),BA[0],BA[1]]); strip(M,f'bris{i%2+1}',P0+n*.16,d,n,1.9+.3*(i>3),.75,W(Jaw=1),2,lift=.05,name='bristle')
def bristles(M,nl=3):
    """stiff feathers that cover the nostrils and the first half of the upper bill"""
    rng=np.random.default_rng(23); c=0
    for a0,qs,L in ((-.75,(.12,.30,.48,.66,.82),3.3),(-.30,(.06,.21,.39,.57,.74),3.4),(.25,(.14,.32,.50,.66),3.3)):
        for s in (1,-1):
            for q in qs:
                Q=-s*q+0.; h=lambda a,q:mandible(np.array(a),np.array(np.clip(q,-1,1)),True); w1=(1-abs(Q))
                t=np.linspace(0,1,nl+1); drift=rng.normal(.05,.05)*np.sign(Q) if abs(Q)>.1 else rng.normal(0,.04); L1=L*rng.uniform(.88,1.08)*(1-.18*abs(q-.45)); P=[]; NN_=[]
                for i,x in enumerate(t):
                    a=a0+L1*x; qq=Q+drift*x; p=h(a,qq); e=.01; tu=h(a,qq+e)-h(a,qq-e); tv=h(a+e,qq)-h(a-e,qq); n=unit(np.cross(tu,tv)); c0=np.array([0,*bill(a,(CUL(a)+TOM(a))/2)]); n=n*np.sign(n@(p-c0)); off=.12+.20*np.sin(np.pi*min(1,x*.95))+(.07 if a0>0 else .0); le=unit(tu); wd=.78*(1-.30*x); P.append([p+n*(off-.05)-le*wd/2*1.,p+n*off,p+n*(off-.05)+le*wd/2]); NN_.append([unit(n-le*.35),n,unit(n+le*.35)])
                U,V=np.meshgrid([0,.5,1],t); tu,tv=atlas.uv(f'bris{c%2+1}',U,V); M.add(np.array(P),grid(nl+1,3),np.array(NN_),np.stack([tu,tv],-1),W(Head=1),'bristle'); c+=1
def tibia(M,rows=((.10,7,4.2),(.30,7,4.0),(.52,6,3.3),(.74,5,2.1)),nl=2):
    rng=np.random.default_rng(24); c=0
    for s,sg in (('L',1),('R',-1)):
        a,b=J[IDX['Shin_'+s]],J[IDX['Tarsus_'+s]]; ax=unit(b-a); up=unit(np.array([0,.85,.5])-ax*(ax@np.array([0,.85,.5]))); sd=np.cross(ax,up)
        for t0,n,L in rows:
            for i in range(n):
                g=2*np.pi*(i+.5*(t0>.1)+rng.normal(0,.08))/n; r=np.interp(t0,[-.05,.15,.3,.5,.72,.9],[1.15,1.65,1.82,1.60,1.12,.74]); o=a+(b-a)*t0+np.array([0,1,0.])*(-.5*np.sin(np.clip(t0,0,1)*np.pi)); nn=unit(sd*np.cos(g)*1.15+up*np.sin(g)*.8); p=o+sd*np.cos(g)*r*.80+up*np.sin(g)*r*1.15; strip(M,f'shag{c%2+1}',p,ax-nn*.05,nn,L*rng.uniform(.9,1.1),1.7 if t0<.7 else 1.2,W(**{'Shin_'+s:1}) if t0>.1 else W(**{'Shin_'+s:.6,'Thigh_'+s:.4}),nl,lift=.10,name='tibia'); c+=1
def shoulder(M,nl=2,na=3):
    """body feathers that lie over the front edge of the shut wing and over the root of the open one"""
    rng=np.random.default_rng(25); c=0
    for s in (1,-1):
        for k,a0,a1,n,L,up in ((7.35,60,174,13,3.7,.12),(7.95,55,168,12,3.9,.12),(8.5,52,86,4,4.2,.10)):
            for i in range(n):
                a=lerp(a0,a1,i/(n-1))+rng.normal(0,1.6); e=np.sin(np.pi*(i+.7)/(n+.4)); p,d,nn=on_body(k-.10*min(a-90,45)/45+rng.normal(0,.09),a,s); d=d+np.cross(nn,d)*rng.normal(0,.08); LL=L*rng.uniform(.92,1.12); w=ring_weights(along_body(k,a,LL*np.linspace(0,1,nl+1)),np.full(nl+1,s*a/360.)); nb=np.array([on_body(x,a,s)[2] for x in along_body(k,a,LL*np.linspace(0,1,nl+1))])[:,None]; feather(M,('cov3','cov4')[c%2],p-nn*.12,d+nn*up*(.35+.65*e)*(1-.6*smooth(95,130,a)),nn,LL,w,two=False,scale=rng.uniform(.92,1.08),roll=rng.normal(0,3),arch=.03,lift=-.06,camber=.16,lead=np.cross(nn,d)*s,name='shoulder',blend=(.7,nb),nl=nl,na=na); c+=1      # shaded like the body they grow from
MANTLE_ROWS=((7.0,111,176,8,3.3,.12,('cov5','cov5'),.98,2),(7.6,114,173,7,4.3,.17,('cov3','cov4'),1.02,3),(8.3,116,170,5,4.9,0.,('cov4','cov3'),1.15,3))      # the slope of the last row follows the shoulder feathers it has to cover
def mantle(M,rows=MANTLE_ROWS,nl=2,namax=3):
    """rows on the upper back, each a little bigger, between the small feathers of the neck and the big ones of the shoulder; they stay on the body when the wing opens"""
    rng=np.random.default_rng(27); c=0
    for s in (1,-1):
        for k,a0,a1,n,L,up,isl,sc,na in rows:
            for i in range(n):
                a=lerp(a0,a1,i/(n-1))+rng.normal(0,1.2); p,d,nn=on_body(k+rng.normal(0,.05),a,s); d=d+np.cross(nn,d)*rng.normal(0,.06); LL=L*rng.uniform(.93,1.08); w=ring_weights(along_body(k,a,LL*np.linspace(0,1,nl+1)),np.full(nl+1,s*a/360.)); feather(M,isl[c%2],p-nn*.14,d+nn*(up or np.interp(a,[120,130,140,160,172],[.37,.34,.26,.215,.185])),nn,LL,w,two=False,scale=sc*rng.uniform(.95,1.05),roll=rng.normal(0,1.5),arch=.03,lift=-.02,camber=.13,lead=np.cross(nn,d)*s,name='shoulder',nl=nl,na=min(na,namax)); c+=1
def flankfeathers(M,nl=2):
    """hang from the belly over the top of the tibia"""
    rng=np.random.default_rng(26); c=0
    for s in (1,-1):
        for k,a,L in ((9.7,34,5.0),(10.0,43,5.2),(10.4,51,5.4),(10.9,57,5.4),(11.4,60,5.2),(9.9,25,4.6),(11.9,54,5.0),(10.6,42,4.8),(11.2,48,5.0)):
            p,d,n=on_body(k,a+rng.normal(0,2),s); d=unit(d*.75+np.array([0,-.05,-.55])+np.cross(n,d)*rng.normal(0,.1)); strip(M,f'shag{c%2+1}',p,d,n,L*rng.uniform(.92,1.08),2.1,np.array([mix(W(Body=1),W(**{('Shin_L' if s>0 else 'Shin_R'):1}),x) for x in np.linspace(0,.62,nl+1)]),nl,lift=.10,bow=-.04,name='flank'); c+=1
