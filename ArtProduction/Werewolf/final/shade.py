# Where the wolf's own body keeps the sky off his coat: under the jaw, in the armpits, between the legs. Averaged over his main poses, written on the coat's own map.
# shade.py [SIZE=512]    writes tex/T_Coat_Shade.png (R: share of the sky that reaches the hair) and data/shade.npy (per point of coat0)
import sys,os,time,numpy as np
from PIL import Image
import cw,rigkit; from fin import fin,dirs; from scipy.spatial import cKDTree; from scipy.ndimage import gaussian_filter,maximum_filter
HERE=rigkit.HERE; t0=time.time(); SZ=int(sys.argv[1]) if len(sys.argv)>1 else 512
POSES=[('Alert',15),('Alert',45),('Idle',0),('Idle',60),('Prowl',0),('Prowl',14),('Prowl',29),('Walk',0),('Walk',38),('Run',0),('Run',8),('Run',16),('Run',24),('Search',30),('Search',90),('Stare',60),('BackOff',20),('AttackSwipe',9),('Retreat',30),('StunnedLoop',30)]
g=np.load(HERE+'data/body3.npz'); v=g['v'].astype(float); T=g['tri'][:,:,0]; k=np.load(HERE+'data/skin.npz'); I,W=k['I'].astype(int),k['W'].astype(float); o=dict(np.load(HERE+'data/coat0.npz')); p,n=o['p'].astype(float),o['n'].astype(float); use=np.unique(T); use=use[np.isfinite(W[use]).all(1)]; print('points without weights that a triangle uses:',len(np.unique(T))-len(use)); W=np.nan_to_num(W); j=use[cKDTree(v[use]).query(p,k=3)[1]]
P,(N,)=fin(p),(dirs(p,n),); B=fin(v); rig=rigkit.Rig(); m=96; i=np.arange(m)+.5; z=1-2*i/m; a=np.pi*(1+5**.5)*i; D=np.c_[np.cos(a)*np.sqrt(1-z*z),np.sin(a)*np.sqrt(1-z*z),z]; sky=np.where(z>0,.215+(.285-.215)*np.abs(z)**.7,.215+(.060-.215)*np.abs(z)**.6); h=.016; R=[]
print('points of the coat',len(P),'of the body',len(B),'triangles',len(T),'%.1fs'%(time.time()-t0))
for nm,f in POSES:
    c=np.load(HERE+'clips/%s.npz'%nm,allow_pickle=True); f=min(f,len(c['q'])-1); M=rig.fk(c['q'][f].astype(float),c['p'][f].astype(float))@rig.inv; b=rigkit.skin(B,I,W,M); b=np.r_[b[use],b[T].mean(1)]; Q=0;NN=0
    for q in range(3): x,(y,)=rigkit.skin(P,I[j[:,q]],W[j[:,q]],M,[N]); Q=Q+x/3; NN=NN+y/3
    NN/=np.linalg.norm(NN,axis=1,keepdims=True); s=Q+NN*.045; up=np.zeros(len(P)); al=np.zeros(len(P))
    for d,w in zip(D,sky):
        u=np.cross(d,(0,0,1.) if abs(d[2])<.9 else (1.,0,0)); u/=np.linalg.norm(u); q=np.cross(d,u); E=np.stack([u,q,d]); X=b@E.T; lo=X[:,:2].min(0)-.1; G=np.ceil((X[:,:2].max(0)+.1-lo)/h).astype(int); c_=((X[:,:2]-lo)/h).astype(int); Z=np.full(G[0]*G[1],-9.); np.maximum.at(Z,c_[:,0]*G[1]+c_[:,1],X[:,2]); Y=s@E.T; e=np.clip(((Y[:,:2]-lo)/h).astype(int),0,G-1); t=Z[e[:,0]*G[1]+e[:,1]]; vis=np.clip((Y[:,2]+.03-t)/.03+1,0,1); c0=np.maximum(NN@d,0)*w; up+=c0*vis; al+=c0
    R.append(up/np.maximum(al,1e-6))
R=np.array(R); A=.6*R.mean(0)+.4*np.percentile(R,25,0); f=o['f']; e=np.unique(np.sort(np.r_[f[:,[0,1]],f[:,[1,2]],f[:,[2,0]]],1),axis=0)
for _ in range(3): s_=np.zeros(len(A)); c_=np.zeros(len(A)); np.add.at(s_,e[:,0],A[e[:,1]]); np.add.at(s_,e[:,1],A[e[:,0]]); np.add.at(c_,e.ravel(),1); A=.5*A+.5*s_/np.maximum(c_,1)
near=cKDTree(P); A=.5*A+.5*A[near.query(P,k=8)[1]].mean(1)          # no steps where two patches of the map meet
print('sky that reaches the coat, percentiles 1 5 25 50 75 95',np.percentile(A,[1,5,25,50,75,95]).round(2),'%.1fs'%(time.time()-t0)); np.save(HERE+'data/shade.npy',A.astype(np.float32))
im,ids=cw.raster((o['uv1'][f]*SZ).astype(np.float32),A[f][...,None].astype(np.float32),SZ,SZ); fl=cw.flood(ids); y=im.reshape(-1)[fl.ravel()].reshape(SZ,SZ); Image.fromarray((np.clip(y,0,1)*255+.5).astype(np.uint8)[::-1]).save(HERE+'tex/T_Coat_Shade.png'); Image.fromarray((np.clip(y,0,1)*255+.5).astype(np.uint8)[::-1]).save(HERE+'../look/shade_map.jpg')
for nm,c0,r in(('throat',(0,.52,1.60),.12),('armpit',(.30,.10,1.45),.12),('crotch',(0,.0,.95),.12),('back',(0,-.2,1.6),.2),('belly',(0,.25,1.15),.12)): q=near.query(fin(np.array([c0],float)),k=60)[1][0]; print(nm,'%.2f'%A[q].mean(),end='  ')
print('\nshade ok %.1fs'%(time.time()-t0))
