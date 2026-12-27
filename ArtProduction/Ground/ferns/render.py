"""Draws the plants without a graphics card, with the light formula of Leaves.hlsl, to judge shape and colour before the game is asked.
   render.py OUT DISTANCE NAMES [EYE] [night]"""
import json,math,os,sys,time
import numpy as np,cv2
H=os.path.dirname(os.path.abspath(__file__))+'/sheet/'; out,dist,names=sys.argv[1],float(sys.argv[2]),sys.argv[3].split(','); eye=float(sys.argv[4]) if len(sys.argv)>4 else 1.62; night='night' in sys.argv; W,HH,Q=1500,800,2; t0=time.time(); cv2.setNumThreads(4)
lin=lambda x: np.where(x<=.04045,x/12.92,((x+.055)/1.055)**2.4).astype(np.float32); srgb=lambda x: np.where(x<=.0031308,x*12.92,1.055*np.clip(x,1e-9,None)**(1/2.4)-.055)
im=cv2.imread(H+'fern_sheet.png',-1).astype(np.float32)/255; T=np.dstack([lin(im[...,2::-1]),im[...,3]]); CUT=.42; mips=[T]; ref=(T[...,3]>CUT).mean()
while mips[-1].shape[0]>4:
    m=cv2.resize(mips[-1],None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA); mips.append(m)
def keep(m):   # what Unity does to keep the cover of the small copies
    lo,hi=.2,6
    for _ in range(14): k=(lo+hi)/2; lo,hi=(k,hi) if (m[...,3]*k>CUT).mean()<ref else (lo,k)
    m=m.copy(); m[...,3]=np.clip(m[...,3]*k,0,1); return m
mips=[mips[0]]+[keep(m) for m in mips[1:]]; nr=cv2.imread(H+'fern_relief.png')[...,::-1].astype(np.float32)/127.5-1
w,h=W*Q,HH*Q; f=w/2/math.tan(math.radians(74/2)); aim=np.array((0,.22 if dist<4 else .5,0.)); cam=np.array((0,eye,-dist)); F=aim-cam; F/=np.linalg.norm(F); Rr=np.cross((0,1,0),F); Rr/=np.linalg.norm(Rr); U=np.cross(F,Rr)
ys,xs=np.mgrid[0:h,0:w].astype(np.float32); ray=((xs+.5-w/2)/f)[...,None]*Rr.astype(np.float32)+(-(ys+.5-h/2)/f)[...,None]*U.astype(np.float32)+F.astype(np.float32)
r=np.random.default_rng(3); g=cv2.resize(r.normal(size=(90,90)).astype(np.float32),(1024,1024),interpolation=cv2.INTER_CUBIC)*.5+cv2.resize(r.normal(size=(400,400)).astype(np.float32),(1024,1024),interpolation=cv2.INTER_CUBIC)*.6; dt=np.where(ray[...,1]<-1e-4,-eye/np.minimum(ray[...,1],-1e-4),1e6); P=cam.astype(np.float32)+ray*dt[...,None]; gx=((P[...,0]*170)%1024).astype(int); gz=((P[...,2]*170)%1024).astype(int); n=np.where(dt<200,g[np.clip(gz,0,1023),np.clip(gx,0,1023)],0)
sun=np.array((.52,.62,-.58)); sun/=np.linalg.norm(sun); SUN,SKY,DARK=(np.array((3.1,2.75,2.2)),np.array((.34,.42,.52)),np.array((.09,.09,.07))) if not night else (np.array((.0,.0,.0)),np.array((.010,.013,.018)),np.array((.003,.003,.003)))
col=np.clip(np.array((.034,.036,.017),np.float32)*(1+.55*n[...,None]),.004,.2); far=np.clip(dt/40,0,1)[...,None]; amb=lambda N: DARK+(SKY-DARK)*(.5+.5*N[...,1:2])
def lamp(p,N,V,alb,thr):
    if not night: return 0
    L=cam+Rr*.18-U*.22-p; d=np.linalg.norm(L,axis=-1,keepdims=True); L=L/d; c=np.clip((-(L@F)-.80)/.14,0,1)[...,None]; return lit(N,L,V,alb,thr)*np.array((9.,8.2,6.6))*c/np.maximum(d*d,.4)
def lit(N,L,V,alb,thr): d=(N*L).sum(-1,keepdims=True); glow=np.clip(-(V*L).sum(-1,keepdims=True),0,1)**5; return alb*np.clip(d*.72+.28,0,1)+thr*(np.clip(.35-d*.65,0,1)*.55+glow*.8)
Ng=np.zeros_like(P); Ng[...,1]=1; Vg=-ray/np.linalg.norm(ray,axis=-1,keepdims=True); image=col*(amb(Ng)+SUN*max(0,sun[1])*.8)+lamp(P,Ng,Vg,col,col*0); image=image*(1-far)+far*(np.array((.10,.13,.11)) if not night else np.array((.002,.003,.004))); depth=dt*1.0
def bil(a,u,v):
    H_,W_=a.shape[:2]; x=np.clip(u*W_-.5,0,W_-1.001); y=np.clip((1-v)*H_-.5,0,H_-1.001); i=x.astype(int); j=y.astype(int); fx=(x-i)[...,None]; fy=(y-j)[...,None]; return (a[j,i]*(1-fx)+a[j,i+1]*fx)*(1-fy)+(a[j+1,i]*(1-fx)+a[j+1,i+1]*fx)*fy
over=np.zeros((h,w),np.uint8)
def plant(name,x,z,yaw,s=1.,tint=1.):
    q=np.load(H+name+'.npz'); v,t=q['v'].astype(np.float64),q['t']; c,s_=math.cos(yaw),math.sin(yaw); M=np.array(((c,0,s_),(0,1,0),(-s_,0,c))); p=v[:,:3]@M.T*s+(x,0,z); no=v[:,3:6]@M.T; ta=v[:,6:9]@M.T; e=p-cam; Z=e@F; X=w/2+f*(e@Rr)/Z; Y=h/2-f*(e@U)/Z
    for tri in t:
        zz=Z[tri]
        if zz.min()<.05: continue
        px,py=X[tri],Y[tri]; x0,x1,y0,y1=max(0,int(px.min())),min(w,int(px.max())+2),max(0,int(py.min())),min(h,int(py.max())+2)
        if x0>=x1 or y0>=y1: continue
        A=(px[1]-px[0])*(py[2]-py[0])-(px[2]-px[0])*(py[1]-py[0])
        if abs(A)<1e-6: continue
        gy,gx_=np.mgrid[y0:y1,x0:x1]+.5; b=((px[1]-gx_)*(py[2]-gy)-(px[2]-gx_)*(py[1]-gy))/A; cc=((px[2]-gx_)*(py[0]-gy)-(px[0]-gx_)*(py[2]-gy))/A; B=np.stack([b,cc,1-b-cc],-1); inside=(B>=0).all(-1)
        if not inside.any(): continue
        jy,jx=np.nonzero(inside); B=B[jy,jx]/zz; iz=B.sum(1); B/=iz[:,None]; d=1/iz; jy+=y0; jx+=x0; over[jy,jx]+=1; front=d<depth[jy,jx]
        if not front.any(): continue
        jy,jx,B,d=jy[front],jx[front],B[front],d[front]; uv=B@v[tri,14:16]; area=abs(np.cross(v[tri[1],14:16]-v[tri[0],14:16],v[tri[2],14:16]-v[tri[0],14:16]))*2048**2; lod=max(0,.5*math.log2(max(area/abs(A),1e-9))); m=bil(mips[min(len(mips)-1,int(lod+.5))],uv[:,0],uv[:,1]); k=m[:,3]>CUT
        if not k.any(): continue
        jy,jx,B,d,uv,m=jy[k],jx[k],B[k],d[k],uv[k],m[k]; N=B@no[tri]; N/=np.linalg.norm(N,axis=1,keepdims=True); Ta=B@ta[tri]; Ta/=np.linalg.norm(Ta,axis=1,keepdims=True); R=bil(nr,uv[:,0],uv[:,1]); pos=B@p[tri]; V=cam-pos; V/=np.linalg.norm(V,axis=1,keepdims=True)
        g=np.cross(p[tri[1]]-p[tri[0]],p[tri[2]]-p[tri[0]]); up_=np.dot(g,cam-p[tri[0]])>0; N=(Ta*R[:,:1]+np.cross(N,Ta)*v[tri[0],9]*R[:,1:2]+N*R[:,2:3])*(1 if up_ else -1); N=N+(0,.45,0); N/=np.linalg.norm(N,axis=1,keepdims=True)
        alb=m[:,:3]*(B@v[tri,10:13])*tint*(1 if up_ else np.array((1.08,1.10,1.28))); thr=alb*np.array((1.35,1.45,.5))*.7; op=(.62+.38*np.clip(pos[:,1:2]*2.2,0,1)); image[jy,jx]=amb(N)*alb*op+amb(-N)*thr*.5*op+lit(N,sun,V,alb,thr)*SUN+lamp(pos,N,V,alb,thr); depth[jy,jx]=d
rr=np.random.default_rng(8)
if names[0]=='wide':
    for i in range(70): z=rr.uniform(-dist+1.0,14); x=rr.uniform(-1,1)*(z+dist)*.8; plant(['wood','oak','wood','oak','berry'][i%5],x,z,rr.uniform(0,6.28),rr.uniform(.58,1.34),(.78+.44*rr.random()))
else:
    for i,q in enumerate(names): plant(q,(i-(len(names)-1)/2)*(1.15 if dist<3 else 1.5),0,.6+i*1.9)
img=cv2.resize(image.astype(np.float32),(W,HH),interpolation=cv2.INTER_AREA); ex=.92 if not night else 1.3; img=1-np.exp(-img*ex*1.25); cv2.imwrite(out,(np.clip(srgb(img),0,1)[...,::-1]*255).astype(np.uint8),[1,92]); print(os.path.basename(out),'%.1f s, drawn over each other at most %d times, mean %.2f where there is a card'%(time.time()-t0,over.max(),over[over>0].mean()))
