"""Paints the sheet for the ferns and the cowberry: every leaflet is drawn from numbers, nothing is taken from a photograph. Twice as large as
needed, then scaled down. Writes sheet/fern_sheet.png (colour, cut-out in alpha), sheet/fern_relief.png (normals), sheet/outline.json."""
import json,math,os,sys,time
import numpy as np,cv2
cv2.setNumThreads(4); K=2; N=2048; OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'sheet/'); os.makedirs(OUT,exist_ok=True); t0=time.time()
rng=np.random.default_rng(12)
def lin(r,g,b): return ((np.array((r,g,b),np.float32)/255+.055)/1.055)**2.4
def fit(x,a,b): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def noise(h,w,s,seed=0):
    r=np.random.default_rng(seed); f=np.zeros((h,w),np.float32); k=1.
    for i in range(3):
        g=r.normal(size=(int(h/s*2**i)+3,int(w/s*2**i)+3)).astype(np.float32); f+=k*cv2.resize(g,(w,h),interpolation=cv2.INTER_CUBIC); k*=.5
    return f/f.std()

class Cell:
    """One part of the sheet. Colours are kept multiplied by their cover, so that nothing bleeds black."""
    def __init__(s,x,y,w,h): s.box=(x,y,w,h); s.w,s.h=w*K,h*K; s.c=np.zeros((s.h,s.w,3),np.float32); s.a=np.zeros((s.h,s.w),np.float32); s.z=np.zeros((s.h,s.w),np.float32)
    def put(s,x0,y0,c,a,z,shade=.42,reach=3.5):
        h,w=a.shape; u0,v0,u1,v1=max(0,-x0),max(0,-y0),min(w,s.w-x0),min(h,s.h-y0)
        if u1<=u0 or v1<=v0: return
        c,a,z=c[v0:v1,u0:u1],a[v0:v1,u0:u1],z[v0:v1,u0:u1]; at=np.s_[y0+v0:y0+v1,x0+u0:x0+u1]
        # What lies above throws a soft shadow on what lies below.
        if shade: s.c[at]*=(1-shade*cv2.GaussianBlur(a,(0,0),reach))[...,None]
        k=a[...,None]; s.c[at]=s.c[at]*(1-k)+c*k; s.a[at]=s.a[at]*(1-a)+a; s.z[at]=s.z[at]*(1-a)+z*a

def leaflet(cell,x,y,ang,L,W,col,lobes=4,depth=.28,sweep=0.,tip=.55,blunt=.75,fold=.16,vein=.10,rib=.30,z=0.,brown=0.,rust=lin(112,78,42),shade=.42,ribcol=None,rim=0.):
    if L<2 or W<.8: return
    ca,sa=math.cos(ang),math.sin(ang); m=9; px=[x,x+ca*L-sa*sweep*L]; py=[y,y+sa*L+ca*sweep*L]
    for k in (.3,.6): px+=[x+ca*L*k-sa*(sweep*L*k*k+d) for d in (-W,W)]; py+=[y+sa*L*k+ca*(sweep*L*k*k+d) for d in (-W,W)]
    x0,x1,y0,y1=int(min(px))-m,int(max(px))+m,int(min(py))-m,int(max(py))+m
    X,Y=np.meshgrid(np.arange(x0,x1,dtype=np.float32)+.5-x,np.arange(y0,y1,dtype=np.float32)+.5-y); s=(X*ca+Y*sa)/L; q=np.clip(s,0,1); t=-X*sa+Y*ca-sweep*L*q*q
    e=W*np.sin(np.pi*np.clip(q,1e-4,1-1e-4)**tip)**blunt
    if lobes: f=np.modf(q*lobes+(t<0)*.5)[0]; e=e*(1-depth*(1-f)**1.3*(q<.96))
    a=np.clip(e-np.abs(t)+.5,0,1)*np.clip(s*L+1,0,1)*np.clip((1-s)*L+1,0,1); r=np.clip(np.abs(t)/np.maximum(e,.5),0,1)
    k=1+fold*np.sign(t)*np.sqrt(r)-.20*r**3
    if vein and lobes: v=np.modf(q*lobes-.55*r+2)[0]; k=k-vein*np.exp(-((v-.06)/.10)**2)+vein*.6*np.exp(-((v-.55)/.16)**2)
    c=col*k[...,None]; g=np.exp(-(t/max(1.,W*.10))**2)*rib*(1-.6*q); c=c+(col*1.9+.03 if ribcol is None else ribcol-c)*g[...,None]
    if rim: c=c*(1+rim*fit(r,.72,.96)*(1-fit(r,.97,1.)))[...,None]
    if brown>0: b=fit(q*.55+r*.45+.18*np.sin(X*.21+Y*.13+x)+.12*np.sin(Y*.31-X*.17+y),1.15-brown,1.40-brown)[...,None]; c=c*(1-b)+rust*(k[...,None]*b)
    cell.put(x0,y0,c,a,z+W*.42*(1-r*r)-W*.14*np.exp(-(t/max(1.2,W*.12))**2),shade)

def stem(cell,P,r0,r1,col,col1=None,z=3.,shade=.35):
    """A round stalk along the points P."""
    d=np.r_[0,np.cumsum(np.hypot(*np.diff(P,axis=0).T))]; n=max(2,int(d[-1]/2)); u=np.linspace(0,d[-1],n); Q=np.stack([np.interp(u,d,P[:,0]),np.interp(u,d,P[:,1])],1); m=int(max(r0,r1))+9
    x0,y0=(Q.min(0)-m).astype(int); x1,y1=(Q.max(0)+m).astype(int); h,w=y1-y0,x1-x0; best=np.full((h,w),1e9,np.float32); off=np.zeros((h,w),np.float32); al=np.zeros((h,w),np.float32); T=np.gradient(Q,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True)+1e-9
    for i in range(n):
        r=r0+(r1-r0)*i/(n-1); cx,cy=Q[i]-(x0,y0); b=int(r+4); a0,a1,b0,b1=max(0,int(cy)-b),min(h,int(cy)+b+1),max(0,int(cx)-b),min(w,int(cx)+b+1); Y,X=np.mgrid[a0:a1,b0:b1].astype(np.float32); X+=.5-cx; Y+=.5-cy; e=np.hypot(X,Y)/r; w_=e<best[a0:a1,b0:b1]
        best[a0:a1,b0:b1][w_]=e[w_]; off[a0:a1,b0:b1][w_]=((-X*T[i,1]+Y*T[i,0])/r)[w_]; al[a0:a1,b0:b1][w_]=i/(n-1)
    R=r0+(r1-r0)*al; a=np.clip((1-best)*R+.5,0,1); c1=col if col1 is None else col1; c=(col*(1-al[...,None])+c1*al[...,None])*(1.12-.50*np.clip(off,-1,1)**2+.20*np.clip(off,-1,1)-.18*np.exp(-(off/.22)**2))[...,None]
    cell.put(x0,y0,c,a,z+R*np.sqrt(np.clip(1-np.minimum(best,1)**2,0,1)),shade)

class Path:
    def __init__(s,pts):
        # A smooth line through the points, by arc length 0..1.
        p=np.array(pts,np.float64); t=np.linspace(0,1,len(p)); u=np.linspace(0,1,400)
        if len(p)>2: from scipy.interpolate import CubicSpline; q=CubicSpline(t,p)(u)
        else: q=p[0]+(p[1]-p[0])*u[:,None]
        s.set(q)
    def set(s,q): s.q=q; d=np.r_[0,np.cumsum(np.hypot(*np.diff(q,axis=0).T))]; s.L=d[-1]; s.u=d/d[-1]; g=np.gradient(q,axis=0); s.g=np.unwrap(np.arctan2(g[:,1],g[:,0]))
    def at(s,u): return np.interp(u,s.u,s.q[:,0]),np.interp(u,s.u,s.q[:,1]),np.interp(u,s.u,s.g)
    def part(s,a,b,n=60): u=np.linspace(a,b,n); return np.stack(s.at(u)[:2],1)

def pinna(cell,x,y,ang,L,W,side,col,tipcol,brown=0.,low=1.,dead=0.,z=0.,sweep=.10):
    """One branch of a frond with its lobed leaflets. side: +1 or -1, to which side the tip of the frond lies."""
    if L<26*K/2 or W<5: leaflet(cell,x,y,ang,L,max(1.4,W*.80),col,lobes=max(3,int(L/9)),depth=.46,sweep=side*sweep,tip=.60,z=z,brown=brown); return
    m=max(5,int(L/(W*.50))); f=np.linspace(0,1,40); mid=np.stack([L*f,side*sweep*L*f*f+(dead*L*.10*np.sin(f*5+x))],1); ca,sa=math.cos(ang),math.sin(ang); M=np.stack([x+mid[:,0]*ca-mid[:,1]*sa,y+mid[:,0]*sa+mid[:,1]*ca],1); p=Path(M[::4]) if len(M)>8 else Path(M)
    order=[(k,d) for k in range(m) for d in (-1,1)]; rng.shuffle(order)
    for k,d in order:
        v=(k+.55+(.22 if d>0 else 0))/(m+.6); X,Y,g=p.at(v); fall=(1-v)**.62; l=W*1.06*fall*(low if d!=side else 1+.25*(low-1))**(1-v)**2*rng.uniform(.90,1.08); w=L/m*.56*(.62+.38*fall)*rng.uniform(.92,1.08)
        if dead and rng.random()<.16*dead: continue
        turn=math.radians(66-22*v+rng.normal(0,3+9*dead)); c=(col*(1-.35*v)+tipcol*.35*v)*rng.uniform(.90,1.10)*(1-.10*(1-v)**3)
        if l<9: leaflet(cell,X,Y,g+d*turn,l,max(1.3,w),c,lobes=3,depth=.30,sweep=-d*.10,tip=.62,z=z,brown=brown*(.4+.6*v))
        else: leaflet(cell,X,Y,g+d*turn,l,w*(1-.38*dead),c,lobes=int(np.clip(l/8,3,6)),depth=.36,sweep=-d*(.10+.25*dead*rng.uniform(-1,1)),tip=.62,z=z+rng.uniform(0,2),brown=brown*(.35+.75*v)*rng.uniform(.6,1.3))
    leaflet(cell,*p.at(.93)[:2],p.at(.93)[2],L*.09+4,max(1.6,W*.10),tipcol,lobes=3,z=z)
    stem(cell,p.part(0,.93,24),max(1.5,W*.060),.8,col*1.45+lin(70,74,40)*.25,tipcol*1.2,z=z+2,shade=.18)

def frond(cell,path,n,wide,col,tipcol,stalk,blade=.26,first=.84,peak=.16,angles=(80,46),low=1.35,brown=.0,dead=0.,lost=0.,r=(6.5,1.2),until=1.,power=.92,full=.76):
    L=path.L; order=[]
    for i in range(n):
        u=i/n; s=blade+(until-blade)*(1-(1-u)**1.30); gap=(until-blade)*L*1.30*(1-u)**.30/n
        prof=min(1,first+(1-first)*u/peak)*(1-max(0,u-peak)/(1-peak))**power+.03
        for d in (-1,1): order.append((u,s+(.010 if d>0 else 0)*(1-u),gap,prof,d))
    order.sort(key=lambda o:-o[0]+rng.uniform(-.06,.06))
    for u,s,gap,prof,d in order:
        if lost and rng.random()<lost: continue
        x,y,g=path.at(s); l=wide*prof*rng.uniform(.93,1.05)*(1-.35*dead*rng.random()); a=angles[0]+(angles[1]-angles[0])*u**1.2+rng.normal(0,1.6+9*dead); c=(col*(1-u*.55)+tipcol*u*.55)*rng.uniform(.88,1.12)
        pinna(cell,x,y,g+d*math.radians(a),l,gap*(full-.24*dead),-d,c,tipcol,brown=brown*rng.choice([0,.5,1,1.8],p=[.35,.3,.25,.1]),low=1+(low-1)*max(0,1-u*5),dead=dead,z=8*(1-u))
    stem(cell,path.part(0,until,140),r[0],r[1],stalk,tipcol*1.35 if not dead else stalk,z=5)

def scales(cell,path,a,b,k,col,size=(12,26)):
    for i in range(k):
        x,y,g=path.at(a+(b-a)*rng.random()**1.4); d=rng.choice((-1,1)); leaflet(cell,x+rng.normal(0,2),y,g+d*rng.uniform(.25,1.0),rng.uniform(*size),rng.uniform(2.2,4.2),col*rng.uniform(.6,1.35),lobes=0,tip=.7,rib=0,z=12,shade=.3)

def holes(cell,k,size=(3,11),rust=lin(120,84,44)):
    """Eaten by slugs and beetles: small holes with a brown edge."""
    ys,xs=np.nonzero(cell.a[::8,::8]>.9); pick=rng.integers(0,len(xs),k)
    for x,y in zip(xs[pick]*8,ys[pick]*8):
        r=rng.uniform(*size); b=int(r*2.4)+6; x0,x1,y0,y1=max(0,x-b),min(cell.w,x+b),max(0,y-b),min(cell.h,y+b); Y,X=np.mgrid[y0:y1,x0:x1].astype(np.float32); X-=x; Y-=y; an=np.arctan2(Y,X); p=rng.uniform(0,6.28,3)
        d=np.hypot(X*rng.uniform(.8,1.3),Y)/(r*(1+.24*np.sin(an*2+p[0])+.16*np.sin(an*3+p[1])+.10*np.sin(an*5+p[2]))); at=np.s_[y0:y1,x0:x1]; m=fit((1.9-d),0,.75)[...,None]; A=cell.a[at][...,None]; cell.c[at]=cell.c[at]*(1-m*.75)+rust*A*m*.75; keep=np.clip((d-1)*r+.5,0,1); cell.c[at]*=keep[...,None]; cell.a[at]*=keep

def mottle(cell,seed,amount=.13,spots=0,rust=lin(116,80,44)):
    n=noise(cell.h,cell.w,150,seed)*.6+noise(cell.h,cell.w,22,seed+1)*.4; k=np.clip(1+amount*n,.55,1.5); hue=noise(cell.h,cell.w,260,seed+2)[...,None]*.06; cell.c*=k[...,None]*(1+hue*np.array((1,.15,-.6),np.float32))
    if spots: m=(fit(noise(cell.h,cell.w,15,seed+3)+.55*noise(cell.h,cell.w,120,seed+4),2.4-spots,3.1-spots)*.8)[...,None]; cell.c=cell.c*(1-m)+rust*cell.a[...,None]*m
