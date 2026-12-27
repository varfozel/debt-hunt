# Baked layers -> game textures.  maps.py PREFIX outname
import sys,time,ctypes as ct,numpy as np
from imgs import *; from surf import ss,fbm; import body as B
from dobake import L,F,D
def C3(*c): c=np.array(c,np.float32)/255; return np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4).astype(np.float32)
def nearest(m): S=m.shape[0]; o=np.empty((S,S),np.int32); q=np.ascontiguousarray(m,np.uint8); L.nearest(q.ctypes.data_as(ct.c_void_p),S,o.ctypes.data_as(ct.c_void_p)); return o.ravel()
def load(P):
    r=lambda k:np.load(D+f'bake/{P}_{k}.npy'); cov=r('cov')[...,0]; S=cov.shape[0]; m=cov>0; ix=nearest(m); g=lambda k:r(k).reshape(S*S,-1)[ix].reshape(S,S,-1); return S,m,ix,g,r
def layers(P):
    S,m,ix,g,r=load(P); sm=m[2::4,2::4]&m[1::4,1::4]; pos=r('pos'); s4=S//4; j=nearest(np.linalg.norm(pos,axis=2)>.02); pos=pos.reshape(-1,3)[j].reshape(s4,s4,3)
    oc=r('occ').astype(np.float32); so=oc.shape[0]; j=nearest(oc[...,3]>0); oc=oc.reshape(-1,4)[j].reshape(so,so,4)[...,:3]
    if so>1024:       # few rays per texel: average the neighbours, they were cast at other angles
        for _ in range(2): oc=(oc*2+np.roll(oc,1,0)+np.roll(oc,-1,0)+np.roll(oc,1,1)+np.roll(oc,-1,1))/6
    return S,m,g,pos,oc
def masks(pos):       # blood reach and soft translucent zones, from position
    p=pos.reshape(-1,3).astype(np.float64); h=B.w2h(p); a=np.abs(h[:,0]); d=np.linalg.norm(np.c_[a*1.0,(h[:,1]-np.clip(h[:,1],.12,.27)),h[:,2]+.035],axis=1); mz=ss(.150,.045,d); M=np.c_[np.abs(p[:,0]),p[:,1],p[:,2]]; hd=ss(.10,.27,(M-B.W0)@B.HT)*(M[:,0]>.4)*(p[:,2]<1.2); ch=ss(.24,.02,np.abs(p[:,0]))*ss(1.10,1.45,p[:,2])*ss(1.95,1.70,p[:,2])*ss(.10,.30,p[:,1])*.55; f=fbm(p,38,4,51); f2=fbm(p*np.array([1,1,.25]),60,3,52); bl=np.clip(np.maximum.reduce([mz,hd,ch])*(.72+.42*f+.34*f2),0,1); ear=ss(.105,.150,h[:,2])*ss(-.02,-.06,h[:,1])*ss(.055,.085,a); lip=ss(.055,.018,d); nos=ss(.27,.30,h[:,1])*ss(.06,.03,a); s=pos.shape[:2]; return bl.reshape(s).astype(np.float32),np.maximum.reduce([ear,lip,nos*.8]).reshape(s).astype(np.float32),ear.reshape(s).astype(np.float32)
def main(P,O):
    t0=time.time(); S,m,g,pos,oc=layers(P); at=g('att').astype(np.float32)/255; rough,curv,hl,vein,scar,cre,kk=np.moveaxis(at,2,0); hard=(hl>.99)&(np.abs(curv-.5)<.003)&(cre==0)&(scar==0)&(kk==0); rel=g('rel').astype(np.float32)/255; c1,c2,n2=rel[...,0],rel[...,1],rel[...,2]*2-1; fz=g('fz').astype(np.float32)/255; cv=np.minimum(fz[...,3],1)
    q=pos.reshape(-1,3); mot=up(fbm(q.astype(np.float64),16,5,61).reshape(pos.shape[:2]).astype(np.float32),S); long_,short,thin=[up(oc[...,k],S) for k in range(3)]; bl,sof,ear=[up(x,S) for x in masks(pos)]
    wet=ss(.34,.20,rough)*(~hard); C=(g('col').astype(np.float32)/255)**2; k=np.interp(mot,[-.55,.55],[.66,1.34]).astype(np.float32)*(.70+.32*c1)*(.87+.13*c2)*(1+.30*n2); k=np.where(hard,1,1+(k-1)*(1-.60*wet)*(1-.45*kk)); C*=k[...,None]; C*=np.where(hard,1,(.42+.58*np.clip(short,0,1)**1.3)*(.78+.22*long_))[...,None]
    from wide import wide; q4=pos.reshape(-1,3); kw=wide(q4).reshape(pos.shape[:2]); st=.5+.5*np.sin(0)+0*kw; fur_=up((ss(.10,.75,kw)).astype(np.float32),S)*(1-np.minimum(hl,1))*(1-wet); C=C*(1-.80*fur_[...,None])+C3(37,34,35)*(.72+.34*c1+.35*n2)[...,None]*.80*fur_[...,None]      # skin under the coat goes dark well before the first card
    a=(cv*.88)[...,None]; C=C*(1-a)+(fz[...,:3]**2)*1.05*a; C=np.clip(C,.0131,.72)
    R=np.where(hard,np.clip(rough,.30,.46),np.where(rough>.36,np.clip(rough+.16*n2+.08*(1-c1)+.05,.46,.85),np.clip(rough+.05*n2,.10,.36))); R=R*(1-a[...,0])+.64*a[...,0]
    ao=np.clip(long_*(.55+.45*short)*(1-.38*kk),0,1); ss_=np.clip(np.clip(thin*2.4,0,1)*(.25+.75*sof)+.55*sof*(rough<.34),0,1)*(1-.8*kk)*(~hard); det=np.where(hard,0,(1-wet)*(1-.75*kk)); u=lambda x:(np.clip(x,0,1)*255+.5).astype(np.uint8)
    N=g('nrm').astype(np.float32); N/=np.linalg.norm(N,axis=2,keepdims=True)+1e-9; print('layers %.1fs'%(time.time()-t0)); np.savez(D+f'bake/{P}_mix.npz',kk=u(kk),cv=u(cv),wet=u(wet),hard=hard,scar=u(scar),bl=u(half(bl) if 0 else bl)); T=D+'tex/T_Body_'
    from concurrent.futures import ThreadPoolExecutor as X
    with X(5) as x: [x.submit(png,*z) for z in((T+f'Obsidian_BaseColor{O}.png',u(srgb(C))),(T+f'Normal{O}.png',u(N*.5+.5)),(T+f'MaskMap{O}.png',u(np.dstack([np.zeros_like(R),ao,ss_,1-R]))),(T+f'SubsurfaceMask{O}.png',u(np.dstack([ss_,det,bl,kk]))))]
    l=(C@np.array([.2126,.7152,.0722],np.float32))[m]; print('MAPS %d %.1fs'%(S,time.time()-t0),'albedo sRGB p1/p50/p99',(srgb(np.percentile(l,[1,50,99]))*255).round(),'roughness skin',np.percentile(R[m&~hard&(wet<.2)],[5,50,95]).round(2),'wet',np.percentile(R[m&(wet>.8)],[5,50,95]).round(2),'hard',np.percentile(R[m&hard],[5,95]).round(2))
if __name__=='__main__': main(sys.argv[1],sys.argv[2] if len(sys.argv)>2 else '')
