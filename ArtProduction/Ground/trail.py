# Wet forest trail, tileable PBR set for a Unity terrain layer. Everything wraps at the border.
import numpy as np, zlib, struct, math, time, sys, os
N=2048; TILE=4.0; K=(TILE/2.6)**2; PX=TILE/N
OUT=sys.argv[1]; t0=time.time()
def say(*a): print(f'{time.time()-t0:5.1f}s',*a,flush=True)
def lin(r,g,b):
    c=np.array([r,g,b],np.float32)/255
    return np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4).astype(np.float32)
def srgb(c): c=np.clip(c,0,1); return np.where(c<=.0031308,c*12.92,1.055*c**(1/2.4)-.055)
def ss(a,b,v): t=np.clip((v-a)/(b-a),0,1); return t*t*(3-2*t)
def mix(a,b,t): return a+(b-a)*t
fy=np.fft.fftfreq(N)*N; fx=np.fft.rfftfreq(N)*N
F=np.sqrt(fy[:,None]**2+fx[None,:]**2).astype(np.float32); F1=np.maximum(F,1e-6)
def spec(seed,beta,lmax,lmin):
    lo,hi=TILE/lmax,TILE/lmin
    S=np.fft.rfft2(np.random.default_rng(seed).standard_normal((N,N)))
    A=F1**(-beta/2)/(1+(F/hi)**8)*(1-1/(1+(F/lo)**8)); A[0,0]=0
    a=np.fft.irfft2(S*A,s=(N,N)); return (a/a.std()).astype(np.float32)
def blur(a,s): return np.fft.irfft2(np.fft.rfft2(a)*np.exp(-2*(math.pi*s/N*F)**2),s=(N,N)).astype(np.float32)
def worley(seed,c):
    r=np.random.default_rng(seed); jx,jy,idv=r.random((3,c,c)).astype(np.float32)
    g=np.arange(N,dtype=np.float32)*(c/N); i=g.astype(np.int32)
    f1=np.full((N,N),9,np.float32); cid=np.zeros((N,N),np.float32)
    for oy in(-1,0,1):
        for ox in(-1,0,1):
            ix=np.ix_((i+oy)%c,(i+ox)%c)
            d=((i+oy)[:,None]+jy[ix]-g[:,None])**2+((i+ox)[None,:]+jx[ix]-g[None,:])**2
            m=d<f1; f1=np.where(m,d,f1); cid=np.where(m,idv[ix],cid)
    return np.sqrt(f1),cid

# ---- ground shape in metres
macro=spec(101,3.2,3.2,.8); mid=spec(102,2.7,.85,.13); lump=spec(103,2.2,.17,.03); fine=spec(104,1.6,.037,.0075); micro=spec(105,.8,.0085,.0042)
low=macro*.0072+mid*.0066
lvl=float(np.quantile(low,.135)); above=low-lvl
silt=ss(.013,-.002,above)                      # smooth silt around water
zone=ss(.1,1.5,spec(106,2.6,1.4,.2))*(1-silt)    # loose crumbly patches
trod=np.where(lump>0,np.tanh(lump*.9)*.75,lump) # feet and wheels press the tops flat
crumbs=np.zeros((N,N),np.float32)
for c,h,s in((118,.0050,107),(232,.0030,108),(450,.0015,109)):
    d,i=worley(s,c); crumbs=np.maximum(crumbs,np.sqrt(np.clip(1-(d/(.25+.27*i))**2,0,1))*h*(.35+i)*(i>.42))
say('noise')
H=low+trod*.0021*(1-.72*silt)+fine*.00055*(1-.75*silt)+micro*.00016*(1-.8*silt)+crumbs*zone
mudH=H.copy(); mudL=blur(H,6)

# ---- mud colour
dark,midc,dry,red=lin(52,39,28),lin(86,64,44),lin(120,95,67),lin(102,69,43)
a=ss(-1.1,1.2,spec(111,2.5,1.4,.07)+.25*spec(112,1.4,.09,.01))[...,None]
C=mix(dark,midc,a); C=mix(C,red,(.32*ss(.2,1.8,spec(113,2.8,1.5,.22)))[...,None])
crust=ss(.2,1.7,trod+.45*fine+.9*(crumbs*zone>.0008))*(1-silt)
C=mix(C,dry,(.46*crust)[...,None])
C*=np.exp(.13*spec(114,.4,.011,.004)+.10*spec(115,1.6,.11,.013))[...,None]
grit=spec(116,0,.0052,.0039); C=mix(C,lin(150,136,116),(.55*ss(2.5,3.2,grit)*(1-silt))[...,None]); C*=1-.45*ss(2.4,3.0,-grit)[...,None]
R=(.88-.10*crust+.04*fine).astype(np.float32)

def win(cx,cy,r):
    xs=np.arange(int(cx-r)-1,int(cx+r)+2); ys=np.arange(int(cy-r)-1,int(cy+r)+2)
    return np.ix_(ys%N,xs%N),((xs-cx)*PX)[None,:].astype(np.float32),((ys-cy)*PX)[:,None].astype(np.float32)
def put(ix,z,cov,col,rough,soft=.0005):
    h=H[ix]; a=cov*np.clip((z-h)/soft+.5,0,1); H[ix]=h+np.maximum(z-h,0)*cov
    C[ix]=C[ix]*(1-a[...,None])+col*a[...,None]; R[ix]=R[ix]*(1-a)+rough*a
rng=np.random.default_rng(77)
rockN=spec(121,1.7,.043,.004); rockM=spec(122,2.4,.13,.016); spots=spec(123,1.2,.022,.004)
tones=[lin(118,114,108),lin(138,131,121),lin(92,90,90),lin(126,106,90),lin(108,112,110),lin(146,126,104)]
def stone(r):
    cx,cy=rng.random(2)*N; ix,X,Y=win(cx,cy,r*1.25/PX); q=rng.random()*6.283
    u=X*math.cos(q)+Y*math.sin(q); v=-X*math.sin(q)+Y*math.cos(q); b=r*rng.uniform(.62,.95); h=r*rng.uniform(.55,.9)
    e=1-(np.abs(u)/r)**2.3-(np.abs(v)/b)**2.3; z=h*np.sqrt(np.clip(e,0,1))
    for _ in range(rng.integers(4,8)):
        f=rng.random()*6.283; z=np.minimum(z,h*rng.uniform(.5,.95)-(u*math.cos(f)+v*math.sin(f))*rng.uniform(.15,.95))
    z=z+rockM[ix]*r*.022+rockN[ix]*min(r*.012,.00022)
    base=float(mudL[int(cy)%N,int(cx)%N]); top=base+h*rng.uniform(.46,.86)+.0012; z=z-h+top
    t=tones[rng.integers(len(tones))]*rng.uniform(.62,1.05)
    col=t*np.exp(.13*rockN[ix]+.16*rockM[ix])[...,None]; col=mix(col,lin(188,182,170),(.35*ss(1.5,2.4,spots[ix]))[...,None])
    mud=ss(.0035,.0004,z-mudH[ix]); col=mix(col,C[ix],(.75*mud)[...,None])      # soil creeps up the sides
    put(ix,z,(e>-.05).astype(np.float32),col,.66)
for r in np.sort(np.r_[rng.uniform(.034,.058,9),rng.uniform(.012,.034,120)])[::-1]: stone(float(r))
for r in rng.uniform(.0050,.012,620): stone(float(r))
for r in rng.uniform(.0026,.0050,3600): stone(float(r))
say('stones')

# ---- water and wetness
depth=lvl-H; water=ss(-.0003,.0004,depth)
wet=np.clip(ss(.017,.001,above+.0015*lump)+.20+.24*ss(-.6,1.3,spec(131,2.8,1.4,.17)),0,1)
wet=np.maximum(wet*ss(.012,.002,H-low-.002),wet*.55)
g=C.mean(-1,keepdims=True); C=np.clip(mix(C,(g+(C-g)*1.14)*.46,wet[...,None]),0,1)
R=mix(R,.40+.06*fine,wet**1.2); film=ss(.0006,.0030,blur(H,6)-H)*ss(.62,1,wet); R=mix(R,.15,film*.7)
T=np.exp(-np.clip(depth,0,1)*120)[...,None]; C=mix(C,C*T+lin(33,30,21)*(1-T),water[...,None]); R=mix(R,.045,water)
H=np.maximum(H,lvl); S=blur(H,5); damp=np.clip(wet+.15,0,1)
say('water %.1f%%'%(water.mean()*100))

# ---- leaves, twigs, needles
keep=ss(-1.2,1.3,spec(141,2.4,1.4,.15)+.8*silt)
def spot():
    while True:
        cx,cy=rng.random(2)*N
        if rng.random()<keep[int(cy),int(cx)]: return cx,cy
def wetcol(col,ix,k=.55): return col*(1-k*damp[ix])[...,None]
def leaf(L):
    cx,cy=spot(); q=rng.random()*6.283; ix,X,Y=win(cx,cy,L*.95/PX)
    u=(X*math.cos(q)+Y*math.sin(q))/L+.5; v=(-X*math.sin(q)+Y*math.cos(q))/L; bend=rng.uniform(-.25,.25); v=v-bend*(u-.5)**2
    t=np.clip(u,1e-4,1-1e-4); w=.62*t**.62*(1-t)**.95*(1+.07*np.abs((u*17)%1*2-1)); cov=ss(1.0,-.6,(np.abs(v)-w)*L/PX)*((u>0)&(u<1))
    pal=[(178,132,52),(150,92,42),(112,72,40),(76,53,36),(148,139,66),(196,152,66)]; b=lin(*pal[rng.integers(len(pal))])*rng.uniform(.6,.95)
    vein=ss(.012,.002,np.abs(v))*.8+.5*ss(.10,.0,np.abs(((u-np.abs(v)*.85)*7.5)%1-.5)*2-.0)*(np.abs(v)<w)
    col=b*np.exp(.20*rockM[ix]+.08*rockN[ix])[...,None]; col=mix(col,b*.55,np.clip(vein,0,1)[...,None]*.6); col=mix(col,lin(48,33,24),(.75*ss(.7,1.8,rockM[ix]+.5*spots[ix]))[...,None])
    c1,c2=rng.uniform(-.2,.9),rng.uniform(-.1,.55); z=S[ix]+.0012+L*(c1*v*v+c2*.35*(u-.5)**2)-vein*.00025
    put(ix,np.maximum(z,H[ix]+.0004),cov,wetcol(col,ix),mix(.52,.24,damp[ix]))
    p=((u>-.36)&(u<=.03)); d=np.abs(v-.10*(u*3)**2*np.sign(bend+.01))*L; put(ix,S[ix]+.0011+np.sqrt(np.clip(.0007**2-d*d,0,None)),ss(.0011,.0004,d)*p,wetcol(np.broadcast_to(b*.6,col.shape),ix),.5)
def stick(cx,cy,q,L,r0,b,kids=0):
    ix,X,Y=win(cx,cy,(L*.56+r0*3)/PX); u=X*math.cos(q)+Y*math.sin(q); v=-X*math.sin(q)+Y*math.cos(q); t=np.clip(u/L+.5,0,1)
    k1,k2,p=rng.uniform(-.10,.10),rng.uniform(.004,.016),rng.random()*6.283
    f=lambda t:L*(k1*(t-.5)**2*4+k2*np.sin(t*9+p)); r=r0*(1-.55*t)*(1+.10*np.sin(t*37+p)); d=np.abs(v-f(t)+0)
    end=(np.abs(u)<L*.5); cov=ss(.9,-.7,(d-r)/PX)*end; bark=np.exp(.22*rockN[ix]+.18*rockM[ix])
    col=b*bark[...,None]; col=mix(col,lin(168,138,98),(((t<.012)|(t>.985))*.7)[...,None])
    put(ix,S[ix]+r*.75+np.sqrt(np.clip(r*r-d*d,0,None))+rockN[ix]*.00012,cov,wetcol(col,ix),mix(.78,.36,damp[ix]))
    for _ in range(kids):
        a=rng.uniform(.25,.8); s=rng.choice((-1,1)); q2=q+s*rng.uniform(.5,.95); l2=L*rng.uniform(.22,.42)
        ox=(a-.5)*L; oy=float(f(np.float32(a))); bx=cx+(ox*math.cos(q)-oy*math.sin(q))/PX; by=cy+(ox*math.sin(q)+oy*math.cos(q))/PX
        stick(bx+math.cos(q2)*l2*.5/PX,by+math.sin(q2)*l2*.5/PX,q2,l2,r0*(1-.55*a)*.72,b)
barks=[lin(84,64,50),lin(104,84,66),lin(66,52,44),lin(120,104,88)]
for L in rng.uniform(.05,.34,int(30*K)): stick(*spot(),rng.random()*6.283,float(L),float(.0014+L*.0105),barks[rng.integers(4)]*rng.uniform(.75,1.1),kids=int(rng.integers(0,4)) if L>.11 else 0)
for L in rng.uniform(.034,.066,int(46*K)): leaf(float(L))
say('leaves, twigs')
npal=[lin(150,96,48),lin(122,76,42),lin(92,62,40),lin(168,118,62),lin(108,108,58)]
def needle(cx,cy,q,L,b):
    ix,X,Y=win(cx,cy,(L*.53)/PX+2); u=X*math.cos(q)+Y*math.sin(q); v=-X*math.sin(q)+Y*math.cos(q); t=u/L+.5
    d=np.abs(v-L*rng.uniform(-.10,.10)*(2*t-1)**2); r=.00095*np.clip(np.minimum(t,1-t)*9+.35,0,1)
    cov=ss(1.05,-.35,(d-r)/PX)*((t>0)&(t<1)); put(ix,S[ix]+.0009+np.sqrt(np.clip(r*r-d*d,0,None)),cov,wetcol(np.broadcast_to(b,cov.shape+(3,)),ix,.45),mix(.62,.33,damp[ix]),.0003)
for k in range(int(2300*K)):
    cx,cy=spot(); q=rng.random()*6.283; L=float(rng.uniform(.016,.046)); b=npal[rng.choice(5,p=[.32,.28,.2,.14,.06])]*rng.uniform(.6,1.1); needle(cx,cy,q,L,b)
    if rng.random()<.45: needle(cx+rng.uniform(-1,1),cy+rng.uniform(-1,1),q+rng.uniform(.10,.32),L*rng.uniform(.9,1.05),b*rng.uniform(.85,1.1))   # pine needles fall in pairs
say('needles')

# ---- derived maps
gx=(np.roll(H,-1,1)-np.roll(H,1,1))/(2*PX); gy=(np.roll(H,-1,0)-np.roll(H,1,0))/(2*PX)
k=1/np.sqrt(gx*gx+gy*gy+1); nrm=np.stack([-gx*k,gy*k,k],-1)                    # +Y green, V up
ao=np.ones((N,N),np.float32)
for s,w in((2.5,.55),(7,.5),(18,.45),(45,.35)): ao*=1-w*np.clip((blur(H,s)-H)/(s*PX*.55),0,1)
ao=np.clip(ao,.12,1); C=C*mix(.80,1,ao)[...,None]
hh=np.clip((H-np.quantile(H,.001))/(np.quantile(H,.999)-np.quantile(H,.001)),0,1)
def png(name,a):
    a=(np.clip(a,0,1)*255+.5).astype(np.uint8); ch=a.shape[2]; raw=np.zeros((a.shape[0],a.shape[1]*ch+1),np.uint8); raw[:,1:]=a.reshape(a.shape[0],-1)
    ck=lambda t,d:struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d))
    open(os.path.join(OUT,name),'wb').write(b'\x89PNG\r\n\x1a\n'+ck(b'IHDR',struct.pack('>IIBBBBB',a.shape[1],a.shape[0],8,{3:2,4:6}[ch],0,0,0))+ck(b'IDAT',zlib.compress(raw.tobytes(),4))+ck(b'IEND',b''))
png('WetTrail_BaseColor.png',srgb(C)); png('WetTrail_Normal.png',nrm*.5+.5)
png('WetTrail_Mask.png',np.stack([np.zeros_like(ao),ao,hh,1-np.clip(R,.03,1)],-1))   # metallic, occlusion, height, smoothness
png('WetTrail_Rough.png',np.repeat(np.clip(R,.03,1)[...,None],3,-1)); png('WetTrail_AO.png',np.repeat(ao[...,None],3,-1))
seam=lambda m:float(np.abs(m[:,0]-m[:,-1]).mean()/np.abs(np.diff(m,axis=1)).mean())
say('saved; border step vs inner step (1 = no seam): colour %.2f, height %.2f'%(seam(C.mean(-1)),seam(H)),'mean colour',np.round(srgb(C.mean((0,1)))*255))
