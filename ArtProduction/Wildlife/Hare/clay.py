"""clay.py OUT.jpg IN.npz|h=0.3 "az,el[,x,y,z,span]" ..  [cell=WxH] [per=N]: grey pictures without the graphics card. az 0 looks at its face, 90 at its left side."""
import sys,time,cv2
from base import *
def render(V,N,F,view,w,h,col=None,ss=2,ground=True,span=66.,mid=(0,2,19),wire=False):
    az,el=view[:2]; mid=view[2:5] if len(view)>4 else mid; span=view[5] if len(view)>5 else span; A,B=np.radians(az),np.radians(el); to=np.array([np.sin(A)*np.cos(B),np.cos(A)*np.cos(B),np.sin(B)]); right=np.array([np.cos(A),-np.sin(A),0.]); up=np.cross(right,to)*-1; up*=1 if up[2]>=0 else -1
    if abs(el)>85: up=np.array([0,1.,0]); right=np.array([1.,0,0]) if el<0 else np.array([-1.,0,0])
    W_,H_=w*ss,h*ss; sc=W_/span; I=np.full((H_,W_,3),(176,170,162),np.uint8); q=V-np.asarray(mid,float); x=W_/2+(q@right)*sc; y=H_/2-(q@up)*sc; d=V@to; gn=unit(np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]])); n=unit(unit(N[F].mean(1))+.6*gn); k=np.where((gn@to)>0)[0]; k=k[np.argsort(d[F[k]].mean(1))]
    if ground and el<40: gy=int(H_/2+(np.array([0,0,mid[2]])@up)*sc); cv2.line(I,(0,gy),(W_,gy),(120,140,120),2)
    li=unit(to*.45+up*.85-right*.45); s=np.clip(.16+.80*np.clip(n@li,0,1)+.12*np.clip(n@to,0,1)+.18*np.clip(n@unit(to+li),0,1)**18,0,1.2)[:,None]; c=(np.array([.62,.60,.58]) if col is None else col[F].mean(1) if col.ndim==2 else col)*s; c=np.clip(np.broadcast_to(c,(len(F),3))*235,0,255)[:,::-1]; P=np.round(np.stack([x[F],y[F]],-1)*8).astype(np.int32)
    for j in k:
        cv2.fillConvexPoly(I,P[j],c[j].tolist(),cv2.LINE_AA,3)
        if wire: cv2.polylines(I,[P[j]],True,(60,60,60),1,cv2.LINE_AA,3)
    I=cv2.resize(I,(w,h),interpolation=cv2.INTER_AREA); cv2.putText(I,'%g,%g'%(az,el),(6,16),cv2.FONT_HERSHEY_SIMPLEX,.45,(40,40,40),1,cv2.LINE_AA); return I
if __name__=='__main__':
    a=sys.argv[1:]; opt=dict(x.split('=') for x in a[2:] if '=' in x); views=[tuple(map(float,x.split(','))) for x in a[2:] if '=' not in x]; w,h=map(int,opt.get('cell','620x460').split('x')); per=int(opt.get('per',3))
    if a[1][:2]=='h=':
        from shape import *
        lo,hi=(-9.6,-29,-.9),(9.6,30,44.5)
        if opt.get('part')=='head': lo,hi=(-6,8,18),(6,30,44.5)
        V,F=nets(hide,lo,hi,float(a[1][2:])); N=unit(grad(hide,V)); C=np.tile([.62,.60,.58],(len(V),1)); print('field',len(V),'%.0f s'%time.process_time(),'box',V.min(0).round(1),V.max(0).round(1))
        u,v=np.meshgrid(np.linspace(0,2*np.pi,33),np.linspace(0,np.pi,17)); b=np.stack([np.cos(u)*np.sin(v),np.sin(u)*np.sin(v),np.cos(v)],-1).reshape(-1,3); q=np.array([[r*33+c,r*33+c+1,(r+1)*33+c+1,(r+1)*33+c] for r in range(16) for c in range(32)])
        for m in (np.array([1,1,1.]),np.array([-1,1,1.])): F=np.vstack([F,q+len(V)]); V=np.vstack([V,(EYE*m)+b*EYE_R]); N=np.vstack([N,b]); C=np.vstack([C,np.tile([.10,.07,.05],(len(b),1))])
    else: z=np.load(a[1]); V,N,F=z['V'],z['N'],(z['F'] if 'F' in z else z['T']); C=z['C'] if 'C' in z else None
    cells=[render(V,N,F,v,w,h,C,wire=opt.get('wire')=='1') for v in views]; cells+=[np.full((h,w,3),60,np.uint8)]*(-len(cells)%per); cv2.imwrite(a[0],np.vstack([np.hstack(cells[i:i+per]) for i in range(0,len(cells),per)]),[cv2.IMWRITE_JPEG_QUALITY,88]); print(a[0],'%.0f s'%time.process_time())
