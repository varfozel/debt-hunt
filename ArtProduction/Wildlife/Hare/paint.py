"""paint.py [SIZE] : the coat, painted in space (so that no cut of the texture can be seen): every texel knows its place on the animal and which way the hair lies there.
Strands and tufts are streaks of a noise in space along that direction; the same streaks give colour, relief and gloss. -> tex/Hare_BaseColor.png _Normal.png _Mask.png (R metal 0, G shade, A gloss)"""
import sys,cv2,time
from scipy.ndimage import map_coordinates,distance_transform_edt
from scipy.sparse import coo_matrix
from coat import *
R=int(sys.argv[1]) if len(sys.argv)>1 else 2048; t0=time.time(); rng=np.random.default_rng(7); mark=lambda s:print('%-26s %.0f s'%(s,time.time()-t0),flush=True)
l0=np.load('l0.npz'); V,T,TUV,TC=l0['V'],l0['T'],l0['TUV'],l0['TC']; N=tnormals(V,T); nv=len(V); L=V.copy(); L[:,0]=np.abs(L[:,0]); NL=N.copy(); NL[:,0]*=np.where(V[:,0]<0,-1,1)
ch=np.zeros(nv,int)                                                                                             # region of a corner; of several the limb wins
for k in (1,2,3,4): ch[np.unique(T[TC%5==k])]=k
# --- which way the hair lies ----------------------------------------------------------------------------------------------------------
def along(p,C):
    C=np.asarray(C); best=np.full(len(p),1e9); d=np.zeros((len(p),3))
    for a,b in zip(C[:-1],C[1:]): t=unit(b-a); s=np.clip((p-a)@t,0,np.linalg.norm(b-a)); q=np.linalg.norm(p-a-s[:,None]*t,axis=1); k=q<best; best[k]=q[k]; d[k]=t
    return d
y,zz=L[:,1],L[:,2]; hs=(L-OCC)@HD; hu=(L-OCC)@HU; head=smooth(-1.5,1.,hs)*smooth(24,27,zz); D=np.tile([0,-1.,-.10],(nv,1)); mix=lambda w,v:D*(1-w[:,None])+np.asarray(v,float)*w[:,None]
D=mix(smooth(9,16,y),[0,-.62,-.78]); D=mix(smooth(6.5,3.5,np.hypot(y+13.5,(zz-17)*.8))*smooth(1.5,4,L[:,0]),[.05,-.35,-.93]); D=mix(smooth(5.5,3,np.hypot(y-9,(zz-16)*.8))*smooth(1.5,3.5,L[:,0]),[0,-.45,-.89]); D=mix(smooth(-16.5,-19,y)*smooth(20.5,22,zz),[0,-.97,.24]); D=mix(smooth(-15,-18.5,y)*smooth(21,19,zz),[0,-.2,-.98]); D=mix(head,-HD)
k=ch==3; D[k]=along(L[k],[SHO,ELB,WRI,PAW,FTOE]); k=ch==4; D[k]=along(L[k],[HIP,KNEE,HOCK,BALL,HTOE]); k=(ch==1)|(ch==2); t,u,_=ear_uv(L); D[k]=(EART+EARS*(.35*u/np.maximum(EW(np.clip(t,0,1)),.3))[:,None])[k]; D=unit(D-NL*(D*NL).sum(1)[:,None])
e=np.concatenate([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]); A=coo_matrix((np.ones(2*len(e)),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),shape=(nv,nv)).tocsr(); A.data[:]=1; deg=np.asarray(A.sum(1)); m=np.where(V[:,0]<0,-1,1); W=D*np.stack([m,1+0*m,1+0*m],1)
for _ in range(10): W=W+.6*(A@W/deg-W); W=unit(W-N*(W*N).sum(1)[:,None])
# --- shade: how much of the sky each corner sees past the animal itself --------------------------------------------------------------------
i=np.arange(56)+.5; ph=np.pi*(1+5**.5)*i; ct=np.sqrt(1-i/56); st=np.sqrt(i/56); dirs=np.stack([np.cos(ph)*st,np.sin(ph)*st,ct],1); half=np.where(V[:,0]>=-1e-6)[0]; a=unit(np.cross(N[half],np.where(np.abs(N[half,2:3])<.8,[[0,0,1.]],[[1.,0,0]]))); b=np.cross(N[half],a); O=V[half]+N[half]*.12; seen=np.ones((len(half),56))
for j,d in enumerate(dirs):
    w=a*d[0]+b*d[1]+N[half]*d[2]; s=np.full(len(half),.15); alive=np.ones(len(half),bool); near=np.ones(len(half))
    for _ in range(6): q=np.where(alive)[0]; f=hide(O[q]+w[q]*s[q,None]); near[q]=np.minimum(near[q],np.clip(f/(s[q]*.35),0,1)); s[q]+=np.maximum(f,.12); alive[q]=(f>.01)&(s[q]<9)
    seen[:,j]=near
AO=np.ones(nv); AO[half]=seen.mean(1); tr=cKDTree(V[half]*[1,1,1]); r=np.where(V[:,0]<-1e-6)[0]; AO[r]=AO[half][tr.query(V[r]*[-1,1,1])[1]]
for _ in range(2): AO=.5*AO+.5*(A@AO/deg.ravel())
mark('hair, shade %.2f..%.2f'%(AO.min(),AO.max()))
# --- texels ---------------------------------------------------------------------------------------------------------------------------
TI=np.full((R,R),-1,np.int32); BA=np.zeros((R,R,3),np.float32)
for n,p in enumerate(TUV):
    q=p*R-.5; lo=np.maximum(np.floor(q.min(0)).astype(int)-1,0); hi=np.minimum(np.ceil(q.max(0)).astype(int)+2,R); gx,gy=np.meshgrid(np.arange(lo[0],hi[0]),np.arange(lo[1],hi[1])); a,b,c=q; dt=(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
    if abs(dt)<1e-9: continue
    w1=((gx-a[0])*(c[1]-a[1])-(gy-a[1])*(c[0]-a[0]))/dt; w2=((b[0]-a[0])*(gy-a[1])-(b[1]-a[1])*(gx-a[0]))/dt; w0=1-w1-w2; k=(w0>=-1e-4)&(w1>=-1e-4)&(w2>=-1e-4); ii,jj=gy[k],gx[k]; TI[ii,jj]=n; BA[ii,jj]=np.stack([w0[k],w1[k],w2[k]],-1)
Y,X=np.where(TI>=0); tri=TI[Y,X]; ba=BA[Y,X].astype(float); g=lambda a:(a[T[tri]]*(ba[...,None] if a.ndim==2 else ba)).sum(1); P=g(V); Nm=unit(g(N)); Dm=g(W); Dm=unit(Dm-Nm*(Dm*Nm).sum(1)[:,None]); ao=g(AO); c=TC[tri]%5; side=P[:,0]<0; Q=P.copy(); Q[:,0]=np.abs(Q[:,0]); nn=Nm.copy(); nn[:,0]*=np.where(side,-1,1); del BA; mark('texels %d'%len(Y))
hl=haunch(Q); sl_=shoulder(Q); tl_=TORSO.at(Q); low=smooth(13.2,9.6,Q[:,2]); limb=np.maximum(smooth(-.5,1.3,tl_-np.minimum(hl,sl_)),low)*(Q[:,2]<24); fore=Q[:,1]>1; earw=np.where((c==1)|(c==2),1.,0.)
# --- streaks --------------------------------------------------------------------------------------------------------------------------
vol=rng.random((128,128,128)).astype(np.float32); Ro=[np.linalg.qr(rng.normal(size=(3,3)))[0] for _ in range(5)]
def noise(p,cell,k): return map_coordinates(vol,(p@Ro[k]/cell+k*17.3).T,order=1,mode='grid-wrap')
def streak(p,d,cell,length,k,ramp):
    """mean of the noise along the hair; ramp 1: a tuft rises towards its tip and ends there"""
    n=max(3,int(length/(cell*.95))); s=np.linspace(-.5,.5,n)*length; w=1+ramp*2*np.linspace(-1,1,n); w=np.maximum(w,0); w/=w.sum(); o=np.zeros(len(p))
    for a,b in zip(s,w): o+=b*noise(p+d*a,cell,k)
    return (o-o.mean())/o.std()
warp=np.stack([noise(P,1.1,k)-.5 for k in (0,1,2)],1); d2=unit(Dm+warp*.55); d2=unit(d2-Nm*(d2*Nm).sum(1)[:,None]); short=np.where((c==1)|(c==2),.45,1-.45*low); short=np.where((Q-OCC)@HD>1.5,np.minimum(short,.5),short)      # hair is short on head, ears and legs
def var(f): o=np.zeros(len(P)); 
def two(cell,length,k,ramp): a=streak(P,d2,cell,length,k,ramp); b=streak(P,d2,cell*.8,length*.42,k+1,ramp); w=smooth(.5,.95,short); return a*w+b*(1-w)
fine=two(.045,1.0,0,0.); tuft=two(.17,2.2,2,.9); big=noise(P,1.7,3)+.6*noise(P,.8,4); big=(big-big.mean())/big.std(); mark('streaks')
# --- colours (sRGB 0..1) ---------------------------------------------------------------------------------------------------------------
C=lambda *a:np.array(a,float)/255
back,dark,band,flank,rufous,grey,white,black,cream=C(116,97,74),C(56,45,36),C(170,143,107),C(146,117,83),C(146,112,76),C(126,116,103),C(206,198,186),C(34,30,28),C(186,164,134)
x,yy,z=Q.T; ax=np.interp(yy,[-20,-14,-3,8,14],[20.6,21.2,21.0,19.8,21.0]); rr=np.interp(yy,[-20,-14,-3,8,14],[3.6,5.0,5.5,5.8,5.0]); q=.55*np.clip((z-ax)/rr,-1,1)+.45*nn[:,2]+.05*big; col=np.tile(back,(len(P),1))
def to(w,v):
    global col
    w=np.clip(w,0,1)[:,None]; col=col*(1-w)+np.asarray(v)*w
body=c==0; hs=(Q-OCC)@HD; hu=(Q-OCC)@HU; hd=smooth(-1.,1.,hs)*smooth(23.5,26.,z)*body
to(smooth(.42,-.05,q)*.85*body,flank); to(smooth(-11,-16,yy)*smooth(-.1,.5,q)*.7*body,grey); to(smooth(8.5,13,yy)*smooth(.25,-.25,q)*body*(1-hd)*.75,rufous)            # flanks, grey rump, rusty chest
to(smooth(-.40,-.66,q)*smooth(9.5,5.5,yy)*smooth(-13.5,-10.5,yy)*body*(1-hd)*(1-limb),white)                                                    # belly
to(hd*.35,back*1.02); to(hd*smooth(.6,-1.3,hu)*.65,cream*.90); to(hd*smooth(-1.35,-2.15,hu+.10*(hs-5))*smooth(1.8,4.2,hs)*smooth(.15,-.45,nn@HU),white); to(hd*smooth(7.6,8.9,hs)*smooth(-.4,-1.2,hu)*.8,white*.97); to(hd*smooth(6.6,8.4,hs)*smooth(-.2,.9,hu)*.55,C(112,88,66))   # cheeks, chin, lips, bridge of the nose
ed=np.linalg.norm(Q-EYE,axis=1); ea=(Q-EYE)@HD; to(hd*smooth(2.15,1.35,ed*(1-.12*np.sign(ea)*np.minimum(np.abs(ea),1)))*.75,cream); to(smooth(.99,.86,ed-.17)*body*(ed<1.5)*1.,C(44,33,27))       # light ring, dark lids
no=np.linalg.norm((Q-hp(9.75,.42))*[1.0,1.,1.],axis=1); to(smooth(.62,.40,no)*body,C(92,70,60)); sl=np.abs(Q[:,0]); to(body*(hs>8.7)*smooth(.16,.05,sl)*smooth(.35,.0,hu)*smooth(-2.3,-1.5,hu)*.8,C(70,52,44))          # nose, split lip
nl=np.stack([Q[:,1]-hp(9.55,.42)[1],Q[:,2]-hp(9.55,.42)[2]],1); to(body*smooth(.20,.10,np.hypot(np.abs(Q[:,0])-.36,(hu-.28)*1.7))*(hs>8.6),C(38,28,25))      # nostrils
legs=limb*np.where(fore,1.,1.); out=smooth(-.45,.35,nn[:,0]+.4*np.maximum(nn[:,1],0)); dn=np.clip(low+.45*limb*smooth(17,12,z),0,1)
to(legs*fore*dn*.85,rufous); to(legs*fore*(1-out)*smooth(15,9.5,z)*.65,cream); to(fore*smooth(2.0,.9,z)*smooth(.1,-.6,nn[:,2]),C(118,96,72))                                                      # fore legs
hind=(~fore)*1.; to(legs*hind*dn*.75,rufous*1.02); inner=legs*hind*smooth(.12,-.40,nn[:,0])*smooth(19,14,z); to(inner*.92,white); to(hind*body*smooth(-15.5,-18,yy)*smooth(-.05,-.6,nn[:,2])*.0,white)     # hind legs, white inside of the thighs
to(hind*smooth(4.8,2.,z)*smooth(.0,.6,nn[:,2])*.50,cream); to(hind*smooth(-.2,-.75,nn[:,2])*smooth(7.5,5.5,z)*smooth(-16.5,-15,yy),C(120,98,72))
tl=body*smooth(-17.7,-19.2,yy)*smooth(20.8,21.8,z); to(tl,white*1.02); to(tl*smooth(.38,.62,nn[:,2]*.75+.25*np.clip((z-23.4)/1.5,-1,1)+.06*big),black)                                            # tail: black above, white below
t,u,_=ear_uv(Q); w=np.abs(u)/np.maximum(EW(np.clip(t,0,1)),.2); eb=c==2; ei=c==1; ew=smooth(.085,.20,t); to(eb*ew,lerp(back,grey,.35)); to(eb*ew*smooth(.1,.9,u/np.maximum(EW(np.clip(t,0,1)),.2)*1.)*.6,flank); to(eb*smooth(.62,.95,w)*.75,cream); to(ei*ew,C(158,133,114)); to(ei*ew*smooth(.55,.05,w)*smooth(.75,.2,t)*.6,C(142,108,94)); to(ei*smooth(.70,.95,w)*.8,cream*1.04)
tip=smooth(.735,.80,t+.018*big+.012*tuft); to((eb*1.)*tip,black); to(ei*smooth(.90,.94,t+.012*tuft)*1.,black*1.25); to(body*smooth(.0,.05,t)*smooth(33,32,z)*(np.abs(u)<1.3)*(ed>2)*(hs<3.5)*(hu>2.2)*.35,cream)
lum=col@[.3,.59,.11]; agouti=np.clip(smooth(.16,.24,lum)*smooth(.74,.50,lum),0,1); agouti=agouti*np.where(eb|ei,.6,1-.4*low)                          # ticked hair: dark tips and light bands, not on white and black
to(agouti*smooth(.35,1.9,tuft*.75+fine*.5)*.62,dark); to(agouti*smooth(.45,2.0,-tuft*.7+fine*.55)*.55,band); amp=np.where(lum>.6,.055,np.where(lum<.2,.13,.10)); col=col*(1+amp*fine+.07*tuft+.045*big)[:,None]; col*=(.80+.20*smooth(.25,.85,ao))[:,None]; col=np.clip(col,.02,.93); mark('colour')
gl=np.full(len(P),.24)+.03*fine+.03*tuft; gl=np.where(no<.55,.52,gl); gl+=.06*(lum<.2); lidw=(ed<1.12)&body; gl=np.where(lidw,.55,gl)
# --- relief -----------------------------------------------------------------------------------------------------------------------------
H=np.zeros((R,R),np.float32); H[Y,X]=(.055*fine+.16*tuft*np.where(short<1,.45,1)+.10*big*(c==0))*np.where(no<.6,.15,1)*np.where(ed<1.15,.1,1); ins=TI>=0; ix=distance_transform_edt(~ins,return_distances=False,return_indices=True); fill=lambda a:a[ix[0],ix[1]]; H=fill(H)       # mm
dP=V[T]; e1,e2=dP[:,1]-dP[:,0],dP[:,2]-dP[:,0]; u1,u2=TUV[:,1]-TUV[:,0],TUV[:,2]-TUV[:,0]; mm=10*np.sqrt(np.linalg.norm(np.cross(e1,e2),axis=1).sum()/np.abs(u1[:,0]*u2[:,1]-u1[:,1]*u2[:,0]).sum())/R; hx=cv2.Sobel(H,cv2.CV_32F,1,0,ksize=3,scale=1/8)/mm; hy=cv2.Sobel(H,cv2.CV_32F,0,1,ksize=3,scale=1/8)/mm; n=np.stack([-hx,-hy,np.ones_like(hx)],-1)     # rows run with v
# --- eye --------------------------------------------------------------------------------------------------------------------------------------
E=np.load('eyespot.npz'); cx,cy=E['c']*R-.5; er=E['r']*R; gx,gy=np.meshgrid(np.arange(R),np.arange(R)); ex,ey=(gx-cx)/er,(gy-cy)/er; rad=np.hypot(ex,ey); inside=rad<1.25
an=np.arctan2(ey,ex); iris=C(74,45,22)*(1+.25*np.sin(an*31+3*np.sin(an*7))*smooth(.2,.6,rad))[...,None]; iris=iris*(1-.55*smooth(.50,.72,rad))[...,None]; pup=smooth(.50,.42,np.hypot(ex/1.12,ey)); eye=iris*(1-pup[...,None])+C(9,8,9)*pup[...,None]; lim=smooth(.66,.80,rad)[...,None]; eye=eye*(1-lim)+C(20,15,13)*lim; hi=np.exp(-((ex+.02)**2+(ey-.30)**2)/.0075)*.75+np.exp(-((ex-.18)**2+(ey+.26)**2)/.02)*.10; eye=eye*(1-hi[...,None])+C(214,222,230)*hi[...,None]
BC=np.zeros((R,R,3)); BC[Y,X]=col; BC=fill(BC); G=np.zeros((R,R)); G[Y,X]=.35+.65*smooth(.12,.92,ao); G=fill(G); S=np.zeros((R,R)); S[Y,X]=gl; S=fill(S); BC[inside]=eye[inside]; G[inside]=1; S[inside]=.93; n[inside]=[0,0,1]; n=unit(n); import os; os.makedirs('tex',exist_ok=True); b8=lambda a:np.round(np.clip(a,0,1)*255).astype(np.uint8); fl=lambda a:a[::-1]
cv2.imwrite('tex/Hare_BaseColor.png',fl(b8(BC))[...,::-1]); cv2.imwrite('tex/Hare_Normal.png',fl(b8(n*.5+.5))[...,::-1]); cv2.imwrite('tex/Hare_Mask.png',fl(np.dstack([np.zeros((R,R),np.uint8),b8(G),np.zeros((R,R),np.uint8),b8(S)]))); mark('written, %.2f mm a texel, slope of the relief %.0f deg (95%%)'%(mm,np.degrees(np.arctan(np.percentile(np.hypot(hx,hy)[ins],95)))))
print('mean colour back',(col[(q>.6)&body].mean(0)*255).round(),'flank',(col[(np.abs(q)<.15)&body].mean(0)*255).round(),'belly',(col[(q<-.8)&body].mean(0)*255).round())
