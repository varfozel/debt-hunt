# Body-wide map of the coat: locks and streaks traced along the hair in 3D. Own atlas made of the hair patches. flow.py SIZE
import os,sys,time,numpy as np
from scipy.signal import fftconvolve
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
import cw; from coat import coat; from groom import ss,un
def un_(v): return v/(np.linalg.norm(v,axis=-1,keepdims=True)+1e-9)
def pack(uv,f,pid,pad=.0065,G=512):         # rotate by quarter turns and drop every patch into the square; returns uv in 0..1 and the scale (1/m)
    n=pid.max()+1; vp=pid; tris=[f[vp[f[:,0]]==k] for k in range(n)]; B=[]
    for k in range(n): u=uv[vp==k]; B.append((u.min(0),u.max(0)-u.min(0)))
    area=sum(np.abs(np.cross(uv[t[:,1]]-uv[t[:,0]],uv[t[:,2]]-uv[t[:,0]])).sum()/2 for t in tris); order=sorted(range(n),key=lambda k:-B[k][1].max()); rot=lambda p,r,wh:[p,np.c_[wh[1]-p[:,1],p[:,0]],wh-p,np.c_[p[:,1],wh[0]-p[:,0]]][r]
    def attempt(sc):
        occ=np.zeros((G,G),np.float32); O={}
        for k in order:
            best=None
            for r in range(4):
                q=rot(uv-B[k][0],r,B[k][1])*sc*G; pp=pad*G+1; T=q[tris[k]]+pp; wh=(B[k][1] if r%2==0 else B[k][1][::-1])*sc*G+2*pp+1; w,h=int(np.ceil(wh[0])),int(np.ceil(wh[1]))
                if w>G or h>G: continue
                m=(cw.raster(T,np.ones((len(T),3,1)),w,h)[1]>=0); p=int(np.ceil(pp))
                from scipy.ndimage import binary_dilation; m=binary_dilation(m,iterations=p).astype(np.float32); c=fftconvolve(occ,m[::-1,::-1],'valid')<.5; 
                if not c.any(): continue
                y,x=np.nonzero(c); e=(np.maximum(y+h,x+w))*3+y+x; j=e.argmin(); 
                if best is None or e[j]<best[0]: best=(e[j],r,x[j],y[j],m,pp)
            if best is None: return None
            _,r,x,y,m,pp=best; occ[y:y+m.shape[0],x:x+m.shape[1]]+=m; O[k]=(r,(x+pp)/G,(y+pp)/G)
        return O
    lo,hi,best=.3/np.sqrt(area),1.0/np.sqrt(area),None
    for _ in range(9):
        mid=(lo+hi)/2; o=attempt(mid)
        if o: best=(mid,o); lo=mid
        else: hi=mid
    sc,O=best; out=np.empty_like(uv)
    for k in range(n): r,x,y=O[k]; m=vp==k; out[m]=rot(uv[m]-B[k][0],r,B[k][1])*sc+[x,y]
    return out,sc,area*sc*sc
def grid(v,n,t,h=.0125,num=500000):         # hair direction in space
    r=np.random.default_rng(2); a,b,c=(v[t[:,i]] for i in range(3)); ar=np.linalg.norm(np.cross(b-a,c-a),axis=1); q=r.choice(len(t),num,p=ar/ar.sum()); r1,r2=np.sqrt(r.random(num)),r.random(num); w=np.c_[1-r1,r1*(1-r2),r1*r2][...,None]; P=(v[t[q]]*w).sum(1); N=un((n[t[q]]*w).sum(1)); F=coat(P,N)['F']; lo=v.min(0)-.12; sh=np.ceil((v.max(0)+.12-lo)/h).astype(int); g=np.zeros((sh.prod(),3)); i=np.floor((P-lo)/h).astype(int); ix=np.ravel_multi_index(i.T,sh)
    for k in range(3): g[:,k]=np.bincount(ix,F[:,k],sh.prod())
    g=g.reshape(*sh,3)
    for _ in range(3):
        for ax in range(3): g=(np.roll(g,1,ax)+g+np.roll(g,-1,ax))/3
    C=np.stack(np.meshgrid(*[np.arange(s) for s in sh],indexing='ij'),-1).reshape(-1,3)*h+lo; wob=np.stack([cw.noise(C,11.,3.3+7*k)+.6*cw.noise(C,27.,1.3+5*k) for k in range(3)],1).reshape(*sh,3); g=g/(np.linalg.norm(g,axis=3,keepdims=True)+1e-9); g+=np.cross(g,wob)*.30; return g.astype(np.float32),lo.astype(np.float32),h
def rank(x,m): s=np.sort(x[m][::7]); return np.interp(x,s,np.linspace(0,1,len(s))).astype(np.float32)       # flat spread 0..1
if __name__=='__main__':
    t0=time.time(); SZ=int(sys.argv[1]) if len(sys.argv)>1 else 2048; g0=np.load(HERE+'data/body3.npz'); v,n=g0['v'].astype(float),g0['n'].astype(float); T=g0['tri'][np.isin(g0['tpart'],['skin','lid'])][:,:,0]; o=dict(np.load(HERE+'data/coat0.npz')); u1,sc,fill=pack(o['uv'],o['f'],o['pid'],G=512); print('coat atlas: filled %.0f%%, %.2f mm per texel at scale 1, %.1fs'%(fill*100,1000/sc/SZ,time.time()-t0)); o['uv1']=u1; np.savez(HERE+'data/coat0.npz',**o)
    G,lo,h=grid(v,n,T); f=o['f']; q=coat(o['p'],o['n']); A=np.concatenate([o['p'],o['n'],q['S'][:,None],q['mane'][:,None],q['Z'][:,None],q['head'][:,None],q['F']],1); im,ids=cw.raster(u1[f]*SZ,A[f],SZ,SZ); m=ids>=0; P=im[m]; S=np.clip(P[:,6],.3,2.); print('texels',m.sum(),'%.1fs'%(time.time()-t0))
    #            wide locks, locks, wisps, fine
    sc_=[.050,.020,.0088,.0042]; ln=[.30,.135,.062,.030]; sk=[.55,.55,.45,.2]; l=cw.lic(P[:,:3],S,G,lo,h,sc_,ln,sk,30); l2=cw.lic(P[:,:3]+.37,S,G,lo+.37,h,[.075,.016],[.15,.05],[0.,.3],30); print('streaks %.1fs'%(time.time()-t0)); al=np.ones(len(l),bool); r=[rank(l[:,k],al) for k in range(4)]; r2=[rank(l2[:,k],al) for k in range(2)]
    H=rank(.30*r[0]+.36*r[1]+.24*r[2]+.10*r[3],al); tone=rank(.34*r2[0]+.30*r2[1]+.22*r[2]+.14*r[3],al); tint=np.clip(P[:,8]+.20*(r2[0]-.5)+.13*(r[2]-.5),0,1); gap=np.full(len(P),.5,np.float32)
    k=np.nonzero(P[:,9]>.5)[0]; import wrap,body as B_       # folds of the head: slope of the sculpt along the hair against the smooth skin (.5 = flat), and dark creases
    if len(k):
        S_=wrap.S_(); Q=B_.w2h(P[k,:3].astype(float)); rt=lambda n:un_(n.astype(float)@B_.HEADR); D,Ns=rt(P[k,10:13]),rt(P[k,3:6]); p=Q.copy()
        for _ in range(3): d=S_.points(p); g_=S_.grad(p,.0010); p=p-g_*np.clip(d,-.003,.003)[:,None]*.95*(np.abs(d)<.02)[:,None]
        nf=S_.grad(p,.0009); ok=(np.linalg.norm(p-Q,axis=1)<.007)&((nf*Ns).sum(1)>.25); D=un_(D-Ns*(D*Ns).sum(1,keepdims=True)); sl=np.where(ok,-(nf*D).sum(1)/np.maximum((nf*Ns).sum(1),.35),0); gap[k]=np.clip(.5+sl/3.,0,1); oc=sum(w_*np.clip(1-S_.points(p+nf*d_)/d_,0,1) for d_,w_ in((.002,.35),(.004,.4),(.008,.35))); tint[k]=tint[k]*(1-.80*np.clip(np.where(ok,oc,0)*1.3,0,1)); print('fold texels',int(ok.sum()),'of',len(k),'slope p1/p99',np.percentile(sl[ok],[1,99]).round(2),'%.1fs'%(time.time()-t0))
    I=cw.flood(ids); out=np.zeros((SZ*SZ,4),np.float32); out[m.ravel()]=np.stack([H,tone,tint,gap],1); out=out[I.ravel()].reshape(SZ,SZ,4); np.save(HERE+'data/flow.npy',(out*255+.5).astype(np.uint8)); from PIL import Image; Image.fromarray((out*255+.5).astype(np.uint8)[::-1]).save(HERE+'tex/T_Coat_Flow.png',compress_level=3); Image.fromarray((out[...,:3]*255).astype(np.uint8)).resize((1024,1024),Image.LANCZOS).save(HERE+'../look/flow.jpg',quality=80); print('done %.1fs'%(time.time()-t0))
