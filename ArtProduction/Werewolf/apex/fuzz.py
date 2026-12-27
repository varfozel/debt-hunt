# Real short hair as thin ribbons: muzzle, cheeks, edges of the fur and a dark undercoat. Used for close views and baked into the skin texture.
import sys,numpy as np
from kit import *; import groom, body as B
ss=groom.ss; un=groom.un
def nrm(v,f):
    c=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]); n=np.zeros((len(v),3))
    for k in range(3):
        for a in range(3): n[:,a]+=np.bincount(f[:,k],c[:,a],len(v))
    return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12)
def grow(z,seed=5):
    rng=np.random.default_rng(seed); v,f=z['v'].astype(float),z['f']; hl=z['hairless']; n0=nrm(v,np.concatenate([f[:,[0,1,2]],f[:,[0,2,3]]])); f3=np.concatenate([f[:,[0,1,2]],f[:,[0,2,3]]]); a,b,c=(v[f3[:,i]] for i in range(3)); ar=np.linalg.norm(np.cross(b-a,c-a),axis=1)/2; A=ar.sum()
    N=int(A*1.05e6); t=rng.choice(len(f3),N,p=ar/A); r1,r2=np.sqrt(rng.random(N)),rng.random(N); w=np.c_[1-r1,r1*(1-r2),r1*r2]; P=(v[f3[t]]*w[...,None]).sum(1); h=(hl[f3[t]]*w).sum(1); hv=B.w2h(P); face=ss(-.17,-.10,hv[:,1])*(np.linalg.norm(hv*[1,.8,1],axis=1)<.33); u=rng.random(N); pre=(u<np.maximum(.30,face))&(h<rng.random(N)); P,t,w,h,face,hv,u=P[pre],t[pre],w[pre],h[pre],face[pre],hv[pre],u[pre]
    nn=un((n0[f3[t]]*w[...,None]).sum(1)); F,L,Li,K,inf=groom.field(P,nn); n=len(P); from wide import wide; Kw=np.maximum(wide(P),K*.9)*(1-np.minimum(h,1)); fu=ss(.05,.60,Kw)        # fu: how furry this spot is, fading out over a few centimetres
    front=ss(.05,.22,hv[:,1]); dface=.95*(1-.35*front)*(1-.45*fu); dbody=.016+.150*fu; d=dbody*(1-face)+dface*face; k=u<d; P,nn,F,L,K,face,front,hv,fu=P[k],nn[k],F[k],L[k],K[k],face[k],front[k],hv[k],fu[k]; n=len(P)
    sh_=.0115-.0060*front; lf=((.0070*(1-face)+sh_*face)*(1-fu)+(.0270-.0060*face)*fu)*rng.uniform(.60,1.30,n); wd=(.00030*(1-fu)+.00066*fu)*rng.uniform(.8,1.25,n)
    S=np.cross(nn,F); tw=rng.normal(0,.15,n)+.30*np.sin(P[:,1]*90+P[:,2]*70)*np.sin(P[:,0]*110)+.22*np.sin(P[:,1]*33+P[:,2]*41+2*np.sin(P[:,0]*37)); F=un(F*np.cos(tw)[:,None]+S*np.sin(tw)[:,None]); S=un(np.cross(nn,F)); ro=rng.normal(0,.45,n)[:,None]; W=S*np.cos(ro)+nn*np.sin(ro); li=np.radians(16-6*fu+rng.normal(0,4,n))[:,None]; l=lf[:,None]; h=.00035
    p0=P-nn*.0004; p1=P+F*np.cos(li)*l*.5+nn*(np.sin(li)*l*.5+h); p2=P+F*l*.97+nn*(np.sin(li)*l*.62+h); wd=wd[:,None]; V=np.stack([p0-W*wd,p0+W*wd,p1-W*wd*.85,p1+W*wd*.85,p2],1).reshape(-1,3); T=(np.arange(n)[:,None,None]*5+np.array([[0,3,1],[0,2,3],[2,4,3]])[None]).reshape(-1,3)
    M=np.stack([nn-W*.55,nn+W*.55,nn-W*.55,nn+W*.55,nn],1).reshape(-1,3); M=un(M); g=rng.uniform(.6,1.5,n)*(1+.35*np.sin(P[:,0]*170+4*np.sin(P[:,1]*60))*np.sin(P[:,2]*150)); grey=face*(1-fu)*ss(.02,.16,hv[:,1])*rng.random(n)*.7; root=np.array((.0135,.0125,.0128)); tip=np.array((.046,.043,.0435))[None]*(1-grey[:,None])+np.array((.120,.108,.099))*grey[:,None]; er=ss(.120,.150,hv[:,2])*ss(-.03,-.06,hv[:,1])*ss(.068,.082,np.abs(hv[:,0])); tip=tip*(g*(1-.62*er))[:,None]; C=np.stack([np.tile(root,(n,1))]*2+[root*.5+tip*.5]*2+[tip],1).reshape(-1,3); return V.astype(np.float32),T.astype(np.int32),M.astype(np.float32),C.astype(np.float32),n
if __name__=='__main__':
    o=dict(v=[],f=[],n=[],col=[]); b=0
    for nm in sys.argv[2:]: V,T,M,C,n=grow(np.load(D+nm)); o['v'].append(V); o['f'].append(T+b); o['n'].append(M); o['col'].append(C); b+=len(V); print('FUZZ',nm,n)
    np.savez(D+sys.argv[1],**{k:np.concatenate(v) for k,v in o.items()})
