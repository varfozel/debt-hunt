# Dense teeth, claws, drool and tongue with ridges, cracks and stains, for baking.
from surf import *; import body as B, skinpaint as SP, teeth
from teeth import *
lin=lambda *c:np.array(c,float)
def ramp(t,st): x=[s[0] for s in st]; return np.stack([np.interp(t,x,[s[1][k] for s in st]) for k in range(3)],1)
def tris(f): return np.array([q for x in f for q in ([x] if len(x)==3 else [(x[0],x[1],x[2]),(x[0],x[2],x[3])])],np.int32)
def nrm(v,t): n=np.zeros_like(v); c=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]); [np.add.at(n,t[:,k],c) for k in range(3)]; return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12)
def go():
    V=[];T=[];N=[];A=[]; b=0; i=0; seg0=teeth.horn
    dense=lambda a,d,side,L,r,bend,seg=6,n=8,flat=1.0,p=1.0,fl=.10:seg0(a,d,side,L,r,bend,64,56,flat,p,fl); teeth.horn=dense; hs=[x for x in teeth.hard(lod=0) if x[2]!='eye']; hs=[(a,bn,m,B.h2w(v),f,uv) for a,bn,m,v,f,uv in hs]; teeth.horn=seg0; cl=SP.claws(96,64)
    for nm,bn,mt,v,f,uv in hs+cl:
        i+=1; v=np.asarray(v,float); uv=np.asarray(uv,float); t=tris(f); n=nrm(v,t); u,s=uv[:,0],uv[:,1]; ph=np.c_[np.cos(u*6.2832)*.5,np.sin(u*6.2832)*.5,s]+i*3.7
        if mt=='claw':
            r=fbm(ph*[8.5,8.5,1.1],1.6,4,3); g=fbm(ph*[2,2,9],2.2,3,9); v=v+n*((r*.0012+g*.0003)*(1-.5*s))[:,None]; C=ramp(s+.10*r,[(0,(.040,.027,.019)),(.10,(.022,.017,.0145)),(.55,(.0145,.0135,.0132)),(.9,(.034,.029,.025)),(1,(.070,.058,.046))])*(1+.35*np.clip(r,-1,1))[:,None]; R=np.clip(.36+.16*r,.26,.55)
        elif mt=='tooth':
            r=fbm(ph*[5,5,.8],1.8,4,5); g=fbm(ph*[1.4,1.4,3.2],1.7,4,8); cr=np.exp(-(fbm(ph*[3.2,3.2,.7],1.3,3,12)/.035)**2)*ss(.75,.35,s); v=v+n*(r*.00035-cr*.00025-np.clip(g-.45,0,1)*.0014*ss(.5,.9,s))[:,None]; C=ramp(np.clip(s+.16*g+.05*r,0,1),[(0,(.060,.022,.012)),(.12,(.105,.050,.022)),(.30,(.27,.175,.080)),(.66,(.46,.37,.22)),(1,(.50,.43,.29))]); C=C*(1-.55*cr)[:,None]*(1+.16*r)[:,None]; R=np.clip(.33+.12*g+.10*cr,.24,.50)
        else: C=np.tile(lin(.50,.47,.42),(len(v),1)); R=np.full(len(v),.06)
        n=nrm(v,t); V.append(v);T.append(t+b);N.append(n);A.append(np.c_[np.clip(C,.0132,.85),R,np.full(len(v),.5),np.ones(len(v)),np.zeros((len(v),3))]); b+=len(v)
    z=np.load(D+'hi_tongue.npz'); f=z['f']; v=z['v'].astype(float); V.append(v); T.append(np.concatenate([f[:,[0,1,2]],f[:,[0,2,3]]])+b); N.append(vnorm(v,f)); A.append(np.c_[z['col'],z['rough'],np.full(len(v),.5),np.ones(len(v)),np.zeros((len(v),3))]); return [np.ascontiguousarray(np.concatenate(x),y) for x,y in ((V,np.float32),(T,np.int32),(N,np.float32),(A,np.float32))]
if __name__=='__main__': V,T,N,A=go(); np.savez(D+'hi_hard.npz',v=V,t=T,n=N,a=A); print('hard hi',len(V),len(T))
