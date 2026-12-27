# texture painting in metric panel space. All arrays: row 0 = bottom (v up), colours linear, heights in metres
import os as _os; DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import numpy as np, cv2, os, functools
from scipy.spatial import cKDTree
from geo import fbm as _fbm, cells as _cells
PH=(DH_LIBRARY + '/polyhaven/textures/'); AC=(DH_LIBRARY + '/ambientcg/materials/')
SIZE=dict(book_pattern=.300,rough_linen=.271,brown_leather=.400,caban=.274,curly_teddy_natural=.333,denim_fabric_03=.271,denim_fabric_04=.271,denim_fabric_05=.271,denim_fabric_06=.254,denmin_fabric_02=.100,fabric_leather_01=.400,fabric_leather_02=.500,jersey_melange=.283,knitted_fleece=.268,polar_fleece=.272,poly_wool_herringbone=.273,ribbed_corduroy=.2665,stretch_poplin=.286)
USED=set()
def lin(c): c=np.asarray(c,np.float32); return np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4).astype(np.float32)
def srgb(c): c=np.clip(c,0,1); return np.where(c<=.0031308,c*12.92,1.055*np.power(np.maximum(c,1e-8),1/2.4)-.055)
def rgb(r,g,b): return lin(np.array([r,g,b])/255.)
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def mix(a,b,t):
    if np.ndim(t) and any(np.ndim(q) and np.shape(q)[-1]==3 and np.shape(q)!=np.shape(t) for q in (a,b)): t=t[...,None]
    return a*(1-t)+b*t
@functools.lru_cache(maxsize=24)
def _load(id,px):
    """tile resampled to px pixels: relative colour (mean 1), slopes (dh/du, dh/dv), roughness"""
    if os.path.isdir(PH+id):
        d=f'{PH}{id}/textures/'; L=os.listdir(d); fd=lambda *k: next(d+f for q in k for f in L if q in f and f.endswith('.jpg')); c,n,r=fd('_diff_','_albedo_','_col_1','_col'),fd('_nor_gl_'),fd('_arm_','_rough_'); ri=1
    else: d=f'{AC}{id}/{id}_2K-JPG_'; c,n,r=d+'Color.jpg',d+'NormalGL.jpg',d+'Roughness.jpg'; ri=0
    def g(f): a=cv2.imread(f,cv2.IMREAD_COLOR); assert a is not None,f; a=cv2.resize(a.astype(np.float32)/255.,(px,px),interpolation=cv2.INTER_AREA if px<a.shape[0] else cv2.INTER_CUBIC); return a[::-1]
    USED.add(id); c=lin(g(c)[...,::-1]); m=c.reshape(-1,3).mean(0); n=g(n)[...,::-1]*2-1; z=np.maximum(n[...,2],.2); s=np.stack([-n[...,0]/z,-n[...,1]/z],-1); s-=s.mean((0,1)); return c/np.maximum(m,1e-4),s,g(r)[...,ri],m
class Ctx:
    """one island: u,v metric panel coordinates (m), s,t cells, P,N fine world position and normal, ao, ppm; paints alb,h,rough,metal"""
    def __init__(self,**k):
        s=self; s.__dict__.update(k); H,W=s.u.shape; s.H,s.W=H,W; s.alb=np.full((H,W,3),.2,np.float32); s.h=np.zeros((H,W),np.float32); s.rough=np.full((H,W),.8,np.float32); s.metal=np.zeros((H,W),np.float32); s.slope=np.zeros((H,W,2),np.float32); s.cav=np.ones((H,W),np.float32); s._e={}
    def noise(s,f,o=4,g=.5,seed=1,sp='uv',an=(1,1)):
        if sp=='uv': p=np.stack([s.u*an[0]+seed*3.17,s.v*an[1]-seed*1.71,np.full_like(s.u,seed*.77)],-1)
        else: p=s.P
        return _fbm(p.reshape(-1,3),f,o,g,seed+s.seed).reshape(s.H,s.W)
    def cells(s,f,seed=1,jit=.9,an=(1,1)): p=np.stack([s.u*an[0],s.v*an[1],np.full_like(s.u,.37)],-1); r=_cells(p.reshape(-1,3),f,seed+s.seed,jit); return r.reshape(s.H,s.W,3)
    def fabric(s,id,col=.8,bump=1.,rot=0,off=0,scale=1.,colour=True):
        """returns relative colour; adds slopes of the weave"""
        size=SIZE.get(id,.30)*scale; px=max(8,int(round(size*s.ppm))); c,n,r,m=_load(id,px); u,v=(s.u,s.v) if not rot else (s.v,-s.u); i=np.floor((u+off*.137)*px/size).astype(int)%px; j=np.floor((v+off*.291)*px/size).astype(int)%px; q=c[j,i]; g=n[j,i]*bump
        if rot: g=np.stack([-g[...,1],g[...,0]],-1)
        s.slope+=g.astype(np.float32); s.frough=r[j,i]; q=q if colour else np.repeat(q.mean(-1,keepdims=True),3,-1); return 1+(q-1)*col
    # distances
    def border(s,e):
        """distance to a border of the panel (B,T,L,R) and position along it, metres"""
        if e not in s._e:
            R=s.R; q={'B':R[:,0],'T':R[:,-1],'L':R[0,:],'R':R[-1,:]}[e]; s._e[e]=s.line(q)
        return s._e[e]
    def line(s,q,closed=False):
        q=np.asarray(q,float); q=np.concatenate([q,q[:1]]) if closed else q; d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(q,axis=0),axis=1))]; n=max(2,int(d[-1]/.0012)); a=np.linspace(0,d[-1],n); p=np.stack([np.interp(a,d,q[:,k]) for k in(0,1)],1); dd,i=cKDTree(p).query(np.stack([s.u,s.v],-1).reshape(-1,2),workers=6); return dd.reshape(s.H,s.W).astype(np.float32),a[i].reshape(s.H,s.W).astype(np.float32)
    # construction details: every function adds height and returns masks
    def stitch(s,d,a,at,w=.0011,pitch=.0034,h=.00035,sink=.0004):
        """a row of thread at distance `at` from a line (d distance, a position along it)"""
        k=np.exp(-((d-at)/w)**2); ph=(a/pitch)%1; th=k*ss(.10,.22,ph)*ss(.90,.78,ph); s.h+=th*h-k*sink*(1-ss(.10,.22,ph)*ss(.90,.78,ph))-np.exp(-((d-at)/(w*3))**2)*sink*.6; return th
    def pucker(s,d,a,amp=.0007,reach=.016,wl=.011,seed=1):
        n=_fbm(np.stack([a/wl*.5,d*18,np.full_like(a,seed*3.3)],-1).reshape(-1,3),1.,2,.5,seed+s.seed).reshape(s.H,s.W); s.h+=amp*n*np.exp(-(d/reach)**1.5)*2; return n
    def seam(s,d,a,kind='felled',thread=None,amp=1.,seed=1,width=.0085):
        """kind: plain (groove with a pressed edge), felled (raised lap with two rows), edge (turned hem with one row), top (one row)"""
        th=0*d; s.pucker(d,a,.0006*amp,.014 if kind!='edge' else .02,seed=seed)
        if kind=='plain': s.h-=.0007*np.exp(-(d/.0014)**2); s.h+=.0005*np.exp(-((d-.004)/.004)**2)
        if kind=='felled': s.h+=.0011*(1-ss(width*.92,width*1.12,d)); s.h-=.0006*np.exp(-(d/.0012)**2); th=np.maximum(s.stitch(d,a,.0016),s.stitch(d,a,width-.0016))
        if kind=='edge': s.h+=.0012*(1-ss(width*1.6,width*1.75,d)); th=s.stitch(d,a,width*1.6-.0017); s.h-=.0012*np.exp(-(d/.0014)**2)
        if kind=='top': th=s.stitch(d,a,width)
        s.wear=np.maximum(getattr(s,'wear',0*d),np.exp(-(d/.0035)**2)*.7)
        if thread is not None: s.alb=mix(s.alb,np.asarray(thread,np.float32),np.clip(th*.85,0,1))
        s.cav*=1-.35*np.exp(-(d/.0016)**2); return th
    def box(s,x0,x1,y0,y1,r=.008,slant=0.):
        """signed distance to a rounded rectangle in panel space (negative inside); x mirrored for right hand panels"""
        x=s.u*s.sx; cx,cy=(x0+x1)/2,(y0+y1)/2; qx=np.abs(x-cx)-(x1-x0)/2+r; qy=np.abs(s.v-cy-slant*(x-cx))-(y1-y0)/2+r; return np.hypot(np.maximum(qx,0),np.maximum(qy,0))+np.minimum(np.maximum(qx,qy),0)-r
    def around(s,x0,x1,y0,y1): x=s.u*s.sx; return np.where(np.abs((x-(x0+x1)/2)/(x1-x0))>np.abs((s.v-(y0+y1)/2)/(y1-y0)),s.v,x)
    def patch(s,x0,x1,y0,y1,h=.0016,r=.008,bulge=.003,thread=None,slant=0.,seed=5,open_top=True):
        """sewn on pocket: raised, a little puffed, two rows of stitches, gaping top edge"""
        d=s.box(x0,x1,y0,y1,r,slant); a=s.around(x0,x1,y0,y1); i=-d; s.h+=h*ss(-.0006,.0008,i)+bulge*ss(.004,.05,i)*(.7+.6*s.noise(14,2,.5,seed)); s.pucker(np.abs(d),a,.0006,.012,seed=seed); th=np.maximum(s.stitch(i,a,.0022),s.stitch(i,a,.0085)); s.cav*=1-.45*np.exp(-(np.maximum(d,0)/.0022)**2)*(d>-.0005)
        if thread is not None: s.alb=mix(s.alb,np.asarray(thread,np.float32),np.clip(th*.85,0,1)*(d<0))
        s.wear=np.maximum(getattr(s,'wear',0*d),np.exp(-(i/.003)**2)*.8); return d
    def flap(s,x0,x1,y0,y1,h=.0032,r=.012,thread=None,slant=0.,seed=6):
        d=s.box(x0,x1,y0,y1,r,slant); a=s.around(x0,x1,y0,y1); i=-d; top=ss(y1-.006,y1-.001,s.v-slant*(s.u*s.sx-(x0+x1)/2)); s.h+=h*ss(-.0008,.0010,i)*(1-top*.6)+.0014*ss(.006,.03,i)*s.noise(22,2,.5,seed); th=s.stitch(i,a,.0065); s.cav*=1-.6*np.exp(-(np.maximum(d,0)/.0045)**2)*(d>-.0003)*(s.v<(y0+y1)/2+.4*(y1-y0))
        if thread is not None: s.alb=mix(s.alb,np.asarray(thread,np.float32),np.clip(th*.85,0,1)*(d<0))
        s.wear=np.maximum(getattr(s,'wear',0*d),np.exp(-(i/.0035)**2)); return d
    def button(s,x,y,r=.0085,col=(.03,.025,.02),metal=0.,rough=.4,holes=True,h=.0028):
        q=np.hypot(s.u*s.sx-x,s.v-y); m=1-ss(r*.92,r*1.04,q); s.h=s.h*(1-m)+m*(h-.0009*ss(r*.75,r*.55,q)); s.alb=mix(s.alb,np.asarray(col,np.float32),m); s.rough=mix(s.rough,rough,m); s.metal=mix(s.metal,metal,m); s.slope*=(1-m)[...,None]; s.cav*=1-.55*np.exp(-(np.maximum(q-r,0)/.0025)**2)*(q>r)
        if holes:
            for ax,ay in ((1,1),(1,-1),(-1,1),(-1,-1)): k=np.exp(-((np.hypot(s.u*s.sx-x-ax*r*.24,s.v-y-ay*r*.24))/(r*.13))**2); s.alb*=(1-.8*k)[...,None]; s.h-=.0008*k
        return m
    def zipper(s,x,y0,y1,w=.0065,tape=.013,metal=(.45,.38,.24),tcol=(.02,.018,.016)):
        """metal teeth on a dark tape along v"""
        q=np.abs(s.u*s.sx-x); on=ss(y0-.001,y0,s.v)*(1-ss(y1,y1+.001,s.v)); t=(1-ss(tape*.94,tape,q))*on; s.alb=mix(s.alb,np.asarray(tcol,np.float32),t); s.rough=mix(s.rough,.85,t); s.h=mix(s.h,s.h*0-.0006,t); ph=(s.v/.0026)%1; sd=np.sign(s.u*s.sx-x+1e-9); ph2=(ph+.25*sd)%1; k=(1-ss(w*.40,w*.5,q))*(.25+.75*ss(.08,.2,ph2)*ss(.62,.5,ph2))*on; s.h+=k*.0016; s.alb=mix(s.alb,np.asarray(metal,np.float32),k); s.metal=mix(s.metal,1.,k); s.rough=mix(s.rough,.42,k); return t
    # weather
    def folds(s,amp=.0035,f=7.,an=(1.,.5),seed=61,where=1.):
        """broad soft folds the drape is too calm for: ridges with a valley beside them"""
        n=s.noise(f,3,.45,seed,an=an)+.30*s.noise(f*.6,2,.5,seed+3); r=np.clip(1-np.abs(n)*2.4,-.35,1); w=where*ss(-.35,.30,s.noise(f*.35,2,.5,seed+1)); s.h+=amp*w*r; s.cav*=1-.30*w*np.clip(.15-r,0,.5)*2; s.alb*=(1+w*(.10*np.clip(r,0,1)-.30*np.clip(.1-r,0,.45)))[...,None]
    def grease(s,m,k=.75,rough=.72,seed=81):
        """hands, sweat and oil: darker, smoother, broken up"""
        n=s.noise(16,4,.55,seed); n2=s.noise(90,3,.55,seed+1); m=np.clip(m*(1.+1.0*n+.5*n2),0,1)*k; s.alb=mix(s.alb,s.alb*.34+np.array([.010,.0075,.0052],np.float32),m); s.rough=mix(s.rough,np.minimum(s.rough,rough),m*.8)
    def bleach(s,m,k=.5,to=.55):
        """sun and rain take the colour out"""
        n=s.noise(6,4,.55,87); l=s.alb.mean(-1,keepdims=True); m=np.clip(m*(1+.9*n),0,1)*k; s.alb=mix(s.alb,(s.alb*(1-to)+l*to)*np.array([1.32,1.26,1.18],np.float32),m)
    def finish(s,dirt=(.045,.032,.021),mud=(.075,.055,.036),hem=0.,hemz=(0.,.35),grime=.35,wet=.5,wetz=.35,worn=(1.5,1.4,1.3),wearamt=.6,cav=1.,streak=.5,wrough=.42,drywear=True,edge=None,fold=.24,film=.35):
        """wear on edges and folds, dirt in the seams, mud from below, rain from above"""
        n1=s.noise(7,5,.55,31,'P'); n2=s.noise(38,4,.55,32,'P'); n3=s.noise(130,3,.55,33,'P'); wr=getattr(s,'wear',0*s.u)
        cv=getattr(s,'curv',0*s.u); ed=np.clip(wr*(.6+.9*n2)+np.clip(cv,0,1)*.8,0,1)*ss(-.35,.45,n1+.6*n2); s.alb*=1+(np.asarray(worn,np.float32)-1)*(ed*wearamt)[...,None]
        s.alb*=(1+.16*n1+.10*n2)[...,None]; s.alb*=(1+fold*(.45*np.clip(cv,0,1)-1.15*np.clip(-cv,0,1)))[...,None]; s.cav*=1-fold*1.2*np.clip(-cv,0,1); ca=(1-s.cav)*cav+np.clip(-cv,0,1)*.35+(1-s.ao)*.30; g=np.clip(ca*(1.0+.8*n2)+grime*ss(.05,.75,n1+.45*n2)*.55,0,.92); s.alb=mix(s.alb,s.alb*np.asarray(dirt,np.float32)/.09+np.asarray(dirt,np.float32)*.18,g)
        if hem>0:
            z=s.P[...,2]; k=1-ss(hemz[0],hemz[1],z+.10*n1+.05*n2); spl=ss(.15,.5,s.noise(75,3,.6,41,'P')+k*.75-.28)*ss(0,.25,k); m=np.clip(k**1.5*1.15+spl*.65,0,1)*hem; s.alb=mix(s.alb,np.asarray(mud,np.float32)*(1+.35*n3+.2*n2)[...,None],np.clip(m,0,.94)); s.rough=mix(s.rough,.88,m*.6); s.h+=m*.0004*np.maximum(n3,0); s.mudm=m
        if wet>0:
            up=s.N[...,2]; k=ss(wetz-.35,wetz+.55,up+.38*n1+.22*n2); st=ss(.15,.6,s.noise(26,3,.5,51,'P',)+.35*up)*ss(-.35,.2,up)*streak; w=np.clip(k+st*.5,0,1)*wet; s.alb*=(1-.42*w)[...,None]; s.rough=mix(s.rough,np.minimum(s.rough,wrough+.12*n3),w); s.slope*=(1-film*w)[...,None]; s.wetm=w
        s.alb=np.clip(s.alb,.002,.85); s.rough=np.clip(s.rough,.12,1)
