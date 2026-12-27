import numpy as np, math
from kit import unit,vec,rot
from head import TU,TL,JM,JP,jawp,EYE,ER,EDIR
warp=lambda p:np.asarray(p,float)
def horn(a,d,side,L,r,bend,seg=6,n=8,flat=1.0,p=1.0,fl=.10):
    a=np.array(a,float); d=unit(d); s=np.array(side,float); s=unit(s-d*(s@d)); b=np.cross(d,s); vs=[];fs=[];uv=[]
    for i in range(seg):
        t=(i/seg)**.92; c=a+d*L*t*(1-.18*bend*t)+s*L*bend*t*t; T=unit(d*(1-.36*bend*t)+s*2*bend*t); s2=unit(s-T*(s@T)); q=r*((1-t**1.55*.94)**p)*(1+fl*math.exp(-t*9))
        for k in range(n): w=2*math.pi*k/n; vs.append(c+q*(math.cos(w)*s2+math.sin(w)*b*flat)); uv.append((k/n,t))
    vs.append(a+d*L*(1-.18*bend)+s*L*bend); uv.append((.5,1)); m=len(vs)-1
    for i in range(seg-1):
        for k in range(n): k2=(k+1)%n; fs.append((i*n+k,i*n+k2,(i+1)*n+k2,(i+1)*n+k))
    return np.array(vs),fs+[((seg-1)*n+k,(seg-1)*n+(k+1)%n,m) for k in range(n)],uv
def ball(c,r,ax,nu=24,nv=14):
    ax=unit(ax); u=unit(np.cross(ax,(0,0,1))); w=np.cross(u,ax); vs=[];fs=[];uv=[]
    for i in range(nv+1):
        th=math.pi*(i/nv)**1.15
        for k in range(nu): ph=2*math.pi*k/nu; R=r*(1+.055*math.exp(-(th/.42)**2)); vs.append(np.array(c)+R*(ax*math.cos(th)+math.sin(th)*(u*math.cos(ph)+w*math.sin(ph)))); uv.append((.5+.5*th/math.pi*math.cos(ph),.5+.5*th/math.pi*math.sin(ph)))
    for i in range(nv):
        for k in range(nu): k2=(k+1)%nu; fs.append((i*nu+k,(i+1)*nu+k,(i+1)*nu+k2,i*nu+k2))
    return np.array(vs),fs,uv
def strand(a,b,sag,r0,r1,n=7,m=6):
    a,b=np.array(a),np.array(b); vs=[];fs=[];uv=[]
    for i in range(m+1):
        t=i/m; c=a+(b-a)*t+vec(0,0,-sag*4*t*(1-t)); r=r0*(1-t)**2.2+r1*t**2.6+.00042+(.0011*math.exp(-((t-.62)/.07)**2))
        for k in range(n): w=2*math.pi*k/n; vs.append(c+r*vec(math.cos(w),math.sin(w),0)); uv.append((k/n,t))
    for i in range(m):
        for k in range(n): k2=(k+1)%n; fs.append((i*n+k,i*n+k2,(i+1)*n+k2,(i+1)*n+k))
    return np.array(vs),fs,uv
def tongue_low(rings=10,n=10):
    from head import tongue
    q=np.array([(0,-.030,-.0865),(0,.036,-.0730),(.001,.112,-.0640),(.003,.185,-.0640),(.007,.236,-.0690),(.0085,.266,-.0770),(.009,.277,-.0815)]); ra=[.031,.0385,.0355,.0295,.0225,.0125,.0030]; rb=[.0112,.0118,.0106,.0088,.0068,.0044,.0018]; t=np.linspace(0,len(q)-1,rings+1); f=lambda a:np.interp(t,np.arange(len(q)),a); c=np.stack([f(q[:,i]) for i in range(3)],1); a_,b_=f(ra),f(rb); vs=[];fs=[]
    for i in range(rings+1):
        T=unit(c[min(i+1,rings)]-c[max(i-1,0)]); s=unit(np.cross(T,(0,0,1))); u=np.cross(s,T)
        for k in range(n): w=2*math.pi*k/n; g=1-.24*max(0,math.sin(w))**6; vs.append(jawp(c[i]+s*a_[i]*math.cos(w)+u*b_[i]*math.sin(w)*g))
    for i in range(rings):
        for k in range(n): k2=(k+1)%n; fs.append((i*n+k,i*n+k2,(i+1)*n+k2,(i+1)*n+k))
    m=len(vs); vs.append(jawp(c[-1]+vec(0,.002,-.001))); fs+=[(rings*n+k,rings*n+(k+1)%n,m) for k in range(n)]; return np.array(vs),fs
def hard(seed=4,lod=1):          # lod 0: dense, for baking; 1: preview; 2: game
    """teeth, eyes and drool in head space: (name, bone, material, v, f, uv)"""
    o=[]; rng=np.random.default_rng(seed); jd=JM@vec(0,0,1)
    for s in(1,-1):
        for up,T in((True,TU),(False,TL)):
            for i,(x,y,L,r) in enumerate(T):
                L=L*rng.uniform(.92,1.18)*(1.08 if i==3 else 1.05); r=r*rng.uniform(.95,1.06); j=vec(rng.normal(0,.05),rng.normal(0,.06),0); big=i==3
                if s<0 and up and i==6: L*=.45                                                         # one broken tooth
                d=(vec(s*(.10 if big else .05),(.16 if big else .22 if i<3 else -.02),-1) if up else JM@vec(s*(.17 if big else .08),(.12 if big else .24 if i<3 else -.02),1))+j; a=warp(vec(s*x,y,-.0375 if up else -.0725)); a=a if up else jawp(a)
                g=horn(a,d,vec(0,-1,0) if i>=3 else vec(0,-1,0),L+.009,r,(.24 if big else .10 if i<3 else .12),*(((22,26) if big else (18,20)) if lod==0 else ((7,10) if big else (5,8)) if lod==1 else ((6,8) if big else (4,6))),.86 if big else (1.0 if i<3 else .52),1.0 if big or i<3 else .82); o.append(('Tooth','Head' if up else 'Jaw','tooth',*g))
        c=warp(EYE*[s,1,1]); o.append(('Eye.'+('R' if s>0 else 'L'),'Head','eye',*ball(c,ER,EDIR*[s,1,1]+vec(-s*.16,.05,-.05))))
    # drool from fang to fang, stretched by the jaw
    U=lambda *p:warp(vec(*p)); D_=lambda *p:jawp(warp(vec(*p)))
    for a,b,sg,r in ((U(.0385,.262,-.100),D_(.0335,.250,-.020),.010,.0013),(U(-.0385,.266,-.088),D_(-.0310,.256,-.030),.014,.0010),(U(.0470,.176,-.062),D_(.0460,.168,-.058),.006,.0010),(U(-.0470,.200,-.060),D_(-.0420,.190,-.060),.006,.0009)): o.append(('Drool','Drool','drool',*strand(a,b,sg,r,r*.8,*((14,24) if lod==0 else (7,6) if lod==1 else (5,5)))))
    b=D_(.022,.288,-.079); o.append(('Drool','Jaw','drool',*strand(b,b+vec(.003,.007,-.050),-.0016,.0014,.0016,*((14,24) if lod==0 else (7,8) if lod==1 else (5,5)))))
    return o
