"""strip.py OUT.jpg CLIP LOD "t1 t2 ..|n=8" VIEW [VIEW ..] [cell=WxH] [z=.2] [span=1.0] [per=N]: quick shaded picture of a clip without the GPU.
VIEW = az,el ; every view is one row (or several, when per= limits the pictures in a row); a line marks the ground."""
import sys,time,cv2
from clips import *
from model import part_colours
a=sys.argv[1:]; opt=dict(x.split('=') for x in a[4:] if '=' in x); views=[tuple(map(float,x.split(','))) for x in a[4:] if '=' not in x]; f,T,loop=CLIPS[a[1]]; D=load(int(a[2])); C=np.clip(part_colours(D)*1.6+.12,0,1)[D['T'][:,0]]
ts=[T*i/int(a[3][2:]) for i in range(int(a[3][2:]))] if a[3][:2]=='n=' else list(map(float,a[3].split())); w,h=map(int,opt.get('cell','300x260').split('x')); span=float(opt.get('span',1.0))*100; zc=float(opt.get('z',.2))*100; per=int(opt.get('per',len(ts))); ss=2; W_,H_=w*ss,h*ss; sc=W_/span
rows=[]
P=[pose(f(t)) for t in ts]; S=[skin(D['V'],D['N'],D['W'],*p.fk()) for p in P]
for az,el in views:
    A,B=np.radians(az),np.radians(el); to=np.array([np.sin(A)*np.cos(B),np.cos(A)*np.cos(B),np.sin(B)]); right=np.array([np.cos(A),-np.sin(A),0]); up=np.cross(to,right); up*=np.sign(up[2]) if abs(up[2])>1e-6 else 1; li=unit(to*.55+up*.75-right*.35); cells=[]
    for t,(V,N) in zip(ts,S):
        I=np.full((H_,W_,3),(178,170,160),np.uint8); x=W_/2+(V@right)*sc; y=H_/2-((V-[0,0,zc])@up)*sc; d=V@to; F=D['T']; n=unit(N[F].mean(1)); vis=(n@to)>-.02; gy=int(H_/2+zc*up[2]*sc)
        if el<40: cv2.line(I,(0,gy),(W_,gy),(120,140,120),1)
        k=np.where(vis)[0]; k=k[np.argsort(d[F[k]].mean(1))]; q=np.stack([x[F],y[F]],-1); sh=np.clip(.20+.75*np.clip(n@li,0,1)+.25*np.clip(n@unit(to+li),0,1)**12,0,1.15)[:,None]; col=np.clip(C*sh*235,0,255)[:,::-1]
        for j in k: cv2.fillConvexPoly(I,np.round(q[j]*8).astype(np.int32),col[j].tolist(),cv2.LINE_AA,3)
        I=cv2.resize(I,(w,h),interpolation=cv2.INTER_AREA); cv2.putText(I,f'{t:.2f}',(4,12),cv2.FONT_HERSHEY_SIMPLEX,.38,(30,30,30),1,cv2.LINE_AA); cells.append(I)
    for i in range(0,len(cells),per): r=cells[i:i+per]; r+=[np.full((h,w,3),60,np.uint8)]*(per-len(r)); rows.append(np.hstack(r))
cv2.imwrite(a[0],np.vstack(rows),[cv2.IMWRITE_JPEG_QUALITY,88]); print(a[0],np.vstack(rows).shape,'%.0f s'%time.process_time())
