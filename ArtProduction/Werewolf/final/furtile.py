# Repeating piece of lying fur as ONE height field with its variance, so every shell layer can be cut out of it with a correctly filtered soft edge.
# u across the hair, v along it (root -> tip = +v). TILE metres square. Output: tex/T_Coat_Strand.png  R mean height, G spread of height (sigma*2), B tone, A sideways slope (.5 = straight)
import sys,os,ctypes,time,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; A_=HERE+'../apex/'; sys.path[:0]=[A_]
L=ctypes.CDLL(A_+'strand.dylib'); fp=lambda a:a.ctypes.data_as(ctypes.c_void_p); sm=lambda t:t*t*(3-2*t)
def build(SZ=2048,W=.24,seed=7,SS=3,RUN=.062,dens=1.0):
    t0=time.time(); r=np.random.default_rng(seed)
    def grid(d,j):           # jittered lattice on the torus, longer along the hair
        nx,ny=max(2,round(W/d)),max(2,round(W/(d*1.7))); g=np.stack(np.meshgrid((np.arange(nx)+.5)/nx*W,(np.arange(ny)+.5)/ny*W,indexing='ij'),-1).reshape(-1,2); return (g+r.uniform(-j,j,g.shape)*[d,d*1.7])%W
    from scipy.spatial import cKDTree
    def near(P,C): s=np.array([1,.5]); t=cKDTree(C*s%(W*s),boxsize=W*s+1e-12); return t.query((P*s)%(W*s))[1]
    wr=lambda d:(d+W/2)%W-W/2
    n1,n2=int(52000*dens*(W/.24)**2),int(60000*dens*(W/.24)**2); n=n1+n2; lon=np.arange(n)<n1; P=r.random((n,2))*W
    C1,C2,C3=grid(.0165,.55),grid(.0058,.5),grid(.0021,.5); i1,i2,i3=near(P,C1),near(P,C2),near(P,C3); m1,m2,m3=len(C1),len(C2),len(C3)
    K=22; s=np.linspace(0,1,K)[None]; h1=r.uniform(.62,1.0,m1); h2=r.uniform(.70,1.0,m2); h3=r.uniform(.86,1.0,m3); l1=r.normal(0,.15,m1); l2=r.normal(0,.13,m2); l3=r.normal(0,.06,m3); t1=r.uniform(.86,1.14,m1); t2=r.uniform(.80,1.20,m2); t3=r.uniform(.82,1.18,m3)
    ln=np.where(lon,r.uniform(.72,1.0,n),r.uniform(.25,.62,n))*h1[i1]*h2[i2]*h3[i3]; run=RUN*(.55+.45*ln)*r.uniform(.8,1.15,n)
    d1,d2,d3=(wr(C[i]-P)[:,:1] for C,i in((C1,i1),(C2,i2),(C3,i3))); k1,k2,k3=((q*r.uniform(.6,1.2,n))[:,None] for q in(.42,.62,.70)); lk=np.where(lon,1,.55)[:,None]
    x=P[:,:1]+(d1*k1*sm(s)+d2*k2*sm(np.minimum(s*1.3,1))+d3*k3*sm(np.minimum(s*1.8,1)))*lk+(l1[i1]+l2[i2]+l3[i3]+r.normal(0,.035,n))[:,None]*run[:,None]*s**1.3
    # soft waves shared by a lock, so strands run side by side instead of crossing
    x=x+(np.sin(s*4.2+r.uniform(0,6.28,m2)[i2][:,None])*r.normal(0,.0009,m2)[i2][:,None]+np.sin(s*7+r.uniform(0,6.28,m3)[i3][:,None])*r.normal(0,.00035,m3)[i3][:,None])*s
    y=P[:,1:]+run[:,None]*(s*.94+.06*s*s); z=ln[:,None]*(1-(1-s)**1.75); rad=np.where(lon,r.uniform(.00014,.00023,n),r.uniform(.00011,.00017,n))[:,None]*(1.04-.86*s**2.4)
    tone=np.where(lon,r.uniform(.78,1.28,n),r.uniform(.60,.95,n))*t1[i1]*t2[i2]*t3[i3]; px=SZ/W; Q=[];R=[];I=[];T=[]
    for ox in(-1,0,1):
        for oy in(-1,0,1):
            X=x+ox*W; Y=y+oy*W; ok=(X.max(1)>-.001)&(X.min(1)<W+.001)&(Y.max(1)>-.001)&(Y.min(1)<W+.001); Q.append(np.stack([X[ok]*px,Y[ok]*px,z[ok]*400],2)); R.append(np.broadcast_to(rad,x.shape)[ok]*px); I.append(np.arange(n)[ok]); T.append(tone[ok])
    Q=np.ascontiguousarray(np.concatenate(Q),np.float32); R=np.ascontiguousarray(np.concatenate(R),np.float32); T=np.ascontiguousarray(np.concatenate(T),np.float32); I=np.ascontiguousarray(np.concatenate(I),np.float32); sd=np.zeros(len(Q),np.float32); S2=SZ*2; o=np.empty((S2,S2,9),np.float32); Q[...,:2]*=2; R*=2
    L.strands(fp(Q),fp(R),len(Q),K,fp(I),fp(T),fp(sd),S2,S2,SS-1,ctypes.c_float(1/400.),fp(o)); cov=o[...,0]; H=np.where(cov>.02,o[...,6],0)*np.minimum(cov*1.5,1); al,tn,tx,ty=o[...,2],np.where(cov>.02,o[...,3],.6),o[...,7],o[...,8]
    f=lambda a:a.reshape(SZ,2,SZ,2).mean((1,3)); H1=f(H); var=np.maximum(f(H*H)-H1*H1,0); tn=f(tn); al=f(al); sl=f(np.where(cov>.02,tx/np.maximum(ty,.25),0))
    print('strand tile %d, %.0f x %.0f mm, %d hairs, mean height %.3f, open %.4f, %.1fs'%(SZ,W*1000,W*1000,n,H1.mean(),(cov<.02).mean(),time.time()-t0)); return dict(H=H1,var=var,tone=tn,along=al,slope=sl)
def blur(a,w,it=3):      # wrap-around box blur, three passes, w = half width in px (per axis)
    w=(w,w) if np.ndim(w)==0 else w
    for _ in range(it):
        for ax in(0,1):
            k=int(w[ax]); 
            if k<1: continue
            c=np.cumsum(np.concatenate([a.take(range(-k-1,0),ax),a,a.take(range(0,k),ax)],ax),ax,dtype=np.float64); m=a.shape[ax]; a=((c.take(range(2*k+1,2*k+1+m),ax)-c.take(range(0,m),ax))/(2*k+1)).astype(np.float32)
    return a
if __name__=='__main__':
    SZ=int(sys.argv[1]) if len(sys.argv)>1 else 2048; t=build(SZ); os.makedirs(HERE+'tex',exist_ok=True); os.makedirs(HERE+'data',exist_ok=True); k=SZ/2048
    cav=np.clip(1-1.9*np.clip(blur(t['H'],(14*k,5*k))-t['H'],0,1),.25,1)           # a hair below its neighbours is in their shade
    np.savez(HERE+'data/tile.npz',cav=cav,**t); from PIL import Image
    im=np.stack([t['H'],np.sqrt(t['var'])*2,np.clip(t['tone']*cav*.5,0,1),np.clip(t['slope']*.5+.5,0,1)],-1); Image.fromarray((np.clip(im,0,1)*255+.5).astype(np.uint8)[::-1]).save(HERE+'tex/T_Coat_Strand.png',compress_level=4)
    c=(np.array((.016,.015,.0155))*(1-t['along'][...,None])+np.array((.062,.057,.056))*t['along'][...,None])*(t['tone']*cav)[...,None]*2.2; c=np.where(c<.0031308,c*12.92,1.055*np.maximum(c,1e-6)**(1/2.4)-.055); q=Image.fromarray((np.clip(c,0,1)*255).astype(np.uint8)); o=Image.new('RGB',(1640,820)); o.paste(q.crop((0,0,820,820)),(0,0)); o.paste(q.resize((512,512),Image.LANCZOS).resize((820,820)),(820,0)); o.save(HERE+'../look/tile2.jpg',quality=85)
