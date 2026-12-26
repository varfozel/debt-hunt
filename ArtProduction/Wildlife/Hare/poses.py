"""poses.py OUT.jpg NAME[@az,el] .. : single postures as quick pictures"""
import cv2
from rig import *
from clay import render
def both(**k): return {a+s:v for a,v in k.items() for s in 'LR'}
def trunk(h,s1,s2,c,n1,n2,hd): return {b+'p':float(v) for b,v in zip(TRUNK,(h,s1,s2,c,n1,n2,hd))}
STAND=dict()
SIT={**trunk(46,38,10,-20,14,14,4),**both(hy=-6.6,hx=4.4,hp=0,fy=6.0,fx=2.2,ep=4),'y':-2.2,'z':-8.6,'tp':46}
FEED={**trunk(34,22,-10,-40,-60,-58,-34),**both(hy=-6.6,hx=4.6,hp=0,fy=9.4,fx=3.4,ep=30),'y':-2.8,'z':-9.0,'tp':46}
ALERT={**trunk(54,68,78,74,40,18,2),**both(hy=-6.6,hx=4.2,hp=0,hang=1,gy=-10.5,gz=5.0,gx=-.4,gp=112,sc=-22,ep=-14),'y':1.0,'z':-6.6,'tp':50}
LIE={**trunk(26,22,2,-16,-20,-24,-4),**both(hy=-6.2,hx=5.4,hp=0,fy=8.2,fx=2.6,fp=0,ep=84,es=6),'y':-2.0,'z':-11.2,'tp':44}
if __name__=='__main__':
    D=seen(0); out=[]
    if sys.argv[2]=='weights':
        c=np.random.default_rng(3).random((NB,3))*.9+.1; D['C']=D['W']@c; sys.argv.pop(2)
    for a in sys.argv[2:]:
        n,_,v=a.partition('@'); v=tuple(map(float,v.split(','))) if v else (90,4); q=globals()[n]; info={}; P=solve(q,info); V,N=posed(D,P); lo=V[D['src']>=0]; print(n,'lowest %.2f'%lo[:,2].min(),'top %.1f'%lo[:,2].max(),'length %.1f'%np.ptp(lo[:,1]),'com',com(P).round(1),{k:[np.round(x,2).tolist() for x in w[-1:]] for k,w in info.items()} if len(v)<3 else ''); out.append(render(V,N,D['T'],v[:2],620,520,D['C'],span=66,mid=(0,2,22)))
    per=3; out+=[np.zeros_like(out[0])]*(-len(out)%per); cv2.imwrite(sys.argv[1],np.vstack([np.hstack(out[i:i+per]) for i in range(0,len(out),per)]),[cv2.IMWRITE_JPEG_QUALITY,88])
