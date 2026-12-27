# Stone for the boulders of the forest, on the UV layout the meshes Rock_1..3 were made with: granite with lichen, moss where the surface
# looks up, soil at the foot. Sources: PolyHaven mossy_rock, ambientCG Moss001 (both CC0), normals and occlusion of the pack's own maps.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import numpy as np,sys,time
from PIL import Image
Image.MAX_IMAGE_PIXELS=None
S=2048; HERE=(DH_WORK + '/work/picture_lab/rock/'); OUT=HERE+'out/'
PACK=(DH_PROJECT + '/Assets/ZNS3D/FREE_VEGETATION_PACK/TEXTURES/ROCKS/')
ROCK=(DH_LIBRARY + '/polyhaven/textures/mossy_rock/'); MOSS=(DH_LIBRARY + '/ambientcg/materials/Moss001/Moss001_2K-JPG_')
t0=time.time(); say=lambda *a: print('%5.1f s'%(time.time()-t0),*a,flush=True)
def lin(a): return np.where(a<=.04045,a/12.92,((a+.055)/1.055)**2.4).astype(np.float32)
def srgb(a): a=np.clip(a,0,1); return np.where(a<=.0031308,a*12.92,1.055*a**(1/2.4)-.055)
def load(p,size=None,mode='RGB'):
    i=Image.open(p)
    if i.mode.startswith('I'): a=np.asarray(i,np.float32); a=a/65535 if a.max()>255 else a/255; i=Image.fromarray(a); i=i.resize((size,size),1) if size else i; return np.asarray(i,np.float32)
    i=i.convert(mode); i=i.resize((size,size),1) if size else i
    return np.asarray(i,np.float32)/255
def fit(x,a,b): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def mix(a,b,t): return a+(b-a)*(t[...,None] if a.ndim>t.ndim else t)
def lum(c): return c@np.array([.2126,.7152,.0722],np.float32)

# --- which point of which stone lies under each texel -------------------------------------------------------------
d=np.load(HERE+'rocks.npz')
P=np.zeros((S,S,3),np.float32); N=np.zeros_like(P); T=np.zeros_like(P); B=np.zeros_like(P); ID=np.zeros((S,S),np.uint8)
for k in (1,2,3):
    p=d['p%d'%k]*.01; n=d['n%d'%k]; u=d['u%d'%k]
    for q in range(len(p)):
        x=u[q,:,0]*S-.5; y=(1-u[q,:,1])*S-.5
        x0,x1=max(int(x.min())-1,0),min(int(x.max())+2,S-1); y0,y1=max(int(y.min())-1,0),min(int(y.max())+2,S-1)
        X,Y=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1)); det=(y[1]-y[2])*(x[0]-x[2])+(x[2]-x[1])*(y[0]-y[2])
        if abs(det)<1e-9: continue
        a=((y[1]-y[2])*(X-x[2])+(x[2]-x[1])*(Y-y[2]))/det; b=((y[2]-y[0])*(X-x[2])+(x[0]-x[2])*(Y-y[2]))/det; c=1-a-b
        e=-.75/np.sqrt(abs(det)); m=(a>=e)&(b>=e)&(c>=e)
        if not m.any(): continue
        inside=(a>=0)&(b>=0)&(c>=0); m&=inside|(ID[y0:y1+1,x0:x1+1]==0)
        w=np.stack([a,b,c],-1)[m]; ys,xs=Y[m],X[m]
        P[ys,xs]=w@p[q]; N[ys,xs]=w@n[q]; ID[ys,xs]=k
        du=u[q,1:]-u[q,0]; dp=p[q,1:]-p[q,0]; tb=np.linalg.solve(du.astype(np.float64)+1e-12*np.eye(2),dp.astype(np.float64)); T[ys,xs]=tb[0]; B[ys,xs]=tb[1]
on=ID>0; I=np.nonzero(on); say('texels',on.mean().round(3))
p=P[I]; n=N[I]; n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-6); t=T[I]; b=B[I]; who=ID[I]
lt=np.linalg.norm(t,axis=1); lb=np.linalg.norm(b,axis=1); th=t/np.maximum(lt,1e-6)[:,None]; bh=b/np.maximum(lb,1e-6)[:,None]
pn=load(PACK+'Rocks_Rocks_Normal.png',S)[I]*2-1; pn/=np.maximum(np.linalg.norm(pn,axis=1,keepdims=True),1e-6)
full=th*pn[:,:1]+bh*pn[:,1:2]+n*pn[:,2:]; full/=np.maximum(np.linalg.norm(full,axis=1,keepdims=True),1e-6)
ao=load(PACK+'Rocks_Rocks_MaskMap.png',S)[I][:,1]; pack=lum(lin(load(PACK+'Rocks_Rocks_BaseMap.png',S)[I])); pack/=np.median(pack)
say('pack',ao.mean().round(2))

# --- help: soft noise in space, and pictures laid on from three sides ---------------------------------------------
lattice=np.random.default_rng(8651).random((32,32,32),dtype=np.float32)
def noise(q,f,octaves=4):
    s=0; w=1; total=0
    for o in range(octaves):
        g=q*f+o*17.3; i=np.floor(g).astype(int); r=g-i; r=r*r*(3-2*r); i&=31; j=(i+1)&31
        L=lambda a,b,c: lattice[a,b,c]
        x=[mixs(mixs(L(i[:,0],yy,zz),L(j[:,0],yy,zz),r[:,0]),0,0) if False else L(i[:,0],yy,zz)*(1-r[:,0])+L(j[:,0],yy,zz)*r[:,0] for yy in (i[:,1],j[:,1]) for zz in (i[:,2],j[:,2])]
        v=(x[0]*(1-r[:,2])+x[1]*r[:,2])*(1-r[:,1])+(x[2]*(1-r[:,2])+x[3]*r[:,2])*r[:,1]
        s=s+v*w; total+=w; w*=.5; f*=2.03
    return s/total
def tap(tex,u,v):
    h,w=tex.shape[:2]; x=(u%1)*w-.5; y=((1-v)%1)*h-.5; x0=np.floor(x).astype(int); y0=np.floor(y).astype(int); fx=(x-x0).astype(np.float32); fy=(y-y0).astype(np.float32)
    if tex.ndim==3: fx=fx[:,None]; fy=fy[:,None]
    g=lambda yy,xx: tex[yy%h,xx%w]
    return (g(y0,x0)*(1-fx)+g(y0,x0+1)*fx)*(1-fy)+(g(y0+1,x0)*(1-fx)+g(y0+1,x0+1)*fx)*fy
def three(tex,metres,sharp=6,shift=None):
    q=p/metres; q=q+who[:,None]*np.array([.37,.21,.59],np.float32); w=np.abs(n)**sharp; w/=w.sum(1,keepdims=True)
    r=0
    for k,(a,c) in enumerate(((2,1),(0,2),(0,1))):
        v=tap(tex,q[:,a],q[:,c]); r=r+v*(w[:,k:k+1] if tex.ndim==3 else w[:,k])
    return r

# --- the two materials ---------------------------------------------------------------------------------------------
rc=three(lin(load(ROCK+'textures/mossy_rock_diff_2k.jpg')),1.25); rh=three(load(ROCK+'mossy_rock_disp_2k.png',mode='L'),1.25); say('stone',rc.mean(0).round(3),'height',rh.min().round(2),rh.max().round(2))
mc=three(lin(load(MOSS+'Color.jpg')),.62); mh=three(load(MOSS+'Displacement.jpg',mode='L'),.62); say('moss',mc.mean(0).round(3),'height',mh.min().round(2),mh.max().round(2))
grey=lum(rc)[:,None]; rc=mix(grey*np.array([1.0,1.0,.97],np.float32),rc,np.full(len(p),.62,np.float32)); rc*=.080/lum(rc).mean()
rc*=(np.clip(pack,.4,1.8)**1.15)[:,None]*(.72+.56*noise(p,1.7,3))[:,None]
grey=lum(mc)[:,None]; mc=mix(grey*np.array([.96,1.03,.55],np.float32),mc,np.full(len(p),.6,np.float32)); mc*=.060/lum(mc).mean()
mc*=(.6+.8*noise(p+5,2.6,3))[:,None]

# --- where the moss grows: on top, in hollows, a little at the foot, more on one stone than on another ---------------
top=.62*full[:,1]+.38*n[:,1]; want=np.array([0,.53,.44,.60],np.float32)[who]; low=p[:,1]
grow=top+.62*(noise(p,1.9,4)-.5)+.20*(noise(p,9,3)-.5)+.22*(1-ao)+.20*(1-fit(low,.05,.34))*fit(n[:,1],-.5,.1)
edge=(grow-want)*3.2+(mh-mh.mean())*1.1-(rh-rh.mean())*1.6
moss=fit(edge,-.10,.34); thick=fit(grow-want,0,.30); say('moss on',moss.mean().round(2),'of the stone, per stone',[moss[who==k].mean().round(2) for k in (1,2,3)])
soil=(1-fit(low+.16*(noise(p,5,3)-.5),.00,.20))*.8
col=mix(rc,mc,moss); col=mix(col,np.broadcast_to(np.array([.046,.036,.025],np.float32),col.shape)*(.6+.8*noise(p,14,2))[:,None],soil)
col*=(.55+.45*ao)[:,None]*(1-.35*fit(moss*(1-moss)*4,.3,1)*(1-thick))[:,None]     # a dark seam where the carpet ends

# --- relief ------------------------------------------------------------------------------------------------------------
height=np.zeros((S,S),np.float32); height[I]=(rh-.5)*.020*(1-moss)+(moss*.012+(mh-.5)*.016*moss)      # metres
def fill(a,m):
    # Spread what lies inside the islands over the gaps, so that no far picture mixes the background in.
    a=a.astype(np.float32); m=m.astype(np.float32); one=a.ndim==2
    if one: a=a[...,None]
    levels=[(a*m[...,None],m)]
    while levels[-1][1].shape[0]>1:
        c,w=levels[-1]; h=c.shape[0]//2; levels.append((c.reshape(h,2,h,2,-1).mean((1,3)),w.reshape(h,2,h,2).mean((1,3))))
    c,w=levels[-1]; out=c/np.maximum(w,1e-6)[...,None]
    for c,w in levels[-2::-1]:
        up=out.repeat(2,0).repeat(2,1); f=np.clip(w,0,1)[...,None]; out=np.where(f>0,c/np.maximum(w,1e-6)[...,None]*np.minimum(f*1.0,1)+up*(1-np.minimum(f,1)),up)
    return out[...,0] if one else out
H=fill(height,on); gx=(np.roll(H,-1,1)-np.roll(H,1,1))/2*S; gy=-(np.roll(H,-1,0)-np.roll(H,1,0))/2*S       # per unit of u and v
gx=gx[I]/np.maximum(lt,.1); gy=gy[I]/np.maximum(lb,.1); keep=(1-.72*moss*(.4+.6*thick))
nx=pn[:,0]/np.maximum(pn[:,2],.2)*keep*1.05-np.clip(gx,-1.6,1.6)*.9; ny=pn[:,1]/np.maximum(pn[:,2],.2)*keep*1.05-np.clip(gy,-1.6,1.6)*.9
nn=np.stack([nx,ny,np.ones_like(nx)],1); nn/=np.linalg.norm(nn,axis=1,keepdims=True); say('steepness',np.abs(nn[:,:2]).mean().round(3))
shade=(.35+.65*ao)*(.50+.50*fit(low,-.02,.26))*(1-.22*fit(.5-mh,0,.4)*moss)
def back(v,c): a=np.zeros((S,S)+v.shape[1:],np.float32); a[I]=v; return fill(a,on)
A=back(srgb(col),3); Z=back(nn*.5+.5,3); O=back(shade,1); say('albedo linear',col.mean(0).round(3),'shade',shade.mean().round(2))
import os; os.makedirs(OUT,exist_ok=True)
im=lambda a: Image.fromarray((np.clip(a,0,1)*255+.5).astype(np.uint8))
im(A).save(OUT+'Boulder_Albedo.jpg',quality=93,subsampling=0); im(Z).save(OUT+'Boulder_Normal.jpg',quality=94,subsampling=0); im(O).resize((1024,1024),1).convert('RGB').save(OUT+'Boulder_Occlusion.jpg',quality=92)
s=Image.new('RGB',(2048,2048)); [s.paste(im(x).convert('RGB').resize((1024,1024),1),q) for x,q in ((A,(0,0)),(Z,(1024,0)),(O,(0,1024)))]; m=np.zeros((S,S),np.float32); m[I]=moss; s.paste(im(m).convert('RGB').resize((1024,1024),1),(1024,1024)); s.save(HERE+'baked.jpg',quality=88)
say('written',[ (f,os.path.getsize(OUT+f)//1024) for f in os.listdir(OUT)])
