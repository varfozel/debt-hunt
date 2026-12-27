# fit.py : where the palms of both hands lie on the true surface of every heavy piece. Reads the surfaces that EyeShots wrote.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import numpy as np, glob, os, re, sys, json
D=(DH_WORK + '/people/grips/')
info={}
for l in open(D+'poses.txt',encoding='utf-8'):
    m=re.search(r'SURFACE (\S+) .*?half (\S+) (\S+) (\S+) near (\S+) scale (\S+) \| own (.*?) / (.*?) \| friend (.*?) / (.*?) \| ground',l)
    if m: info[m[1]]=dict(half=np.array([float(m[i]) for i in (2,3,4)]),near=float(m[5]),own=[np.array(list(map(float,m[i].split()))) for i in (7,8)],friend=[np.array(list(map(float,m[i].split()))) for i in (9,10)])
def dense(t,step=.003):
    a,b,c=t[:,0],t[:,1],t[:,2]; out=[]
    l=np.maximum(np.linalg.norm(b-a,axis=1),np.maximum(np.linalg.norm(c-a,axis=1),np.linalg.norm(c-b,axis=1)))
    n=np.clip(np.ceil(l/step).astype(int),1,220)
    for k in np.unique(n):
        s=n==k; i,j=np.meshgrid(np.arange(k+1),np.arange(k+1)); q=(i+j)<=k; u=(i[q]/k)[None,:,None]; v=(j[q]/k)[None,:,None]
        out.append((a[s][:,None]*(1-u-v)+b[s][:,None]*u+c[s][:,None]*v).reshape(-1,3))
    return np.concatenate(out)
G=.005
def frame(into,fingers):
    i=into/np.linalg.norm(into); f=fingers-i*(fingers@i); f/=np.linalg.norm(f); return i,f,np.cross(i,f)
def height(P,into,fingers):
    i,f,w=frame(into,fingers); u=P@f; v=P@w; h=-(P@i)          # h: how far out of the thing, towards the palm
    u0,v0=u.min()-.15,v.min()-.15; nu=int((u.max()+.15-u0)/G)+1; nv=int((v.max()+.15-v0)/G)+1
    H=np.full((nu,nv),-9.); np.maximum.at(H,(((u-u0)/G).astype(int),((v-v0)/G).astype(int)),h); return H,u0,v0,(i,f,w)
U,V=np.meshgrid(np.arange(-.055,.1001,G),np.arange(-.035,.0351,G),indexing='ij'); palm=(U<=.02)
def look(H,u0,v0,cu,cv):
    a=np.clip(((U+cu-u0)/G).astype(int),0,H.shape[0]-1); b=np.clip(((V+cv-v0)/G).astype(int),0,H.shape[1]-1); return H[a,b]
def rate(P,on,into,fingers):
    H,u0,v0,(i,f,w)=height(P,into,fingers); s=look(H,u0,v0,on@f,on@w); d=-(on@i); g=d-s
    return dict(palm=float(np.sort(g[palm])[len(g[palm])//4]),nearest=float(g[palm].min()),deep=float(max(0,-g.min())),tips=float(np.sort(g[U>.07])[len(g[U>.07])//4]))
def cm(x): return '  air' if x>1 else f'{x*100:5.1f}'
def fit(P,name,mode,side,half,start):
    best=None
    if mode=='own': intos=[np.array([-side,t,y]) for t in (.12,.35,-.2) for y in (0,.35,-.35,.7)]; fs=[np.array([0,-.28,.95]),np.array([0,.25,.95]),np.array([0,-.75,.65])]
    else: intos=[np.array([-side*a,1,y]) for a in (.18,.5) for y in (0,.3)]+[np.array([-side,t,y]) for t in (.12,.5) for y in (0,.35)]; fs=[np.array([-side*.5,.05,.85]),np.array([0,-.28,.95]),np.array([0,.1,.95])]
    for into in intos:
        for fi in fs:
            H,u0,v0,(i,f,w)=height(P,into,fi)
            W=np.lib.stride_tricks.sliding_window_view(H,U.shape)[::2,::2]
            nu,nv=W.shape[:2]; cu=u0+.055+np.arange(nu)*2*G; cv=v0+.035+np.arange(nv)*2*G
            F=W.reshape(nu,nv,-1); pm=palm.ravel(); full=(F[:,:,pm]>-1).mean(-1)>=.55
            x,y=np.nonzero(full)
            if not len(x): continue
            F=F[x,y]; top=F.max(1); d=top-.007; g=d[:,None]-F
            on=f[None]*cu[x][:,None]+w[None]*cv[y][:,None]-i[None]*d[:,None]
            ok=(on[:,0]*side>=.05)&(on[:,2]<=-half[2]+(.17 if mode=='own' else .3))&(on[:,2]>=-half[2]-.01)
            ok&=(on[:,1]>=start[1]-.17) if mode=='own' else (on[:,1]<=0)
            c=2*(g[:,pm]<.012).mean(1)+1.2*(g[:,~pm]<.025).mean(1)-(1.2 if mode=='own' else 1.0)*np.linalg.norm((on-start)*np.array([.6,1.6,1]),axis=1)-.25*abs(into[2])-.15*abs(into[1]-.12 if mode=='own' else 0)
            c[~ok]=-9; k=int(c.argmax())
            if c[k]>-9 and (best is None or c[k]>best[0]): best=(c[k],on[k],i,f)
    return best

from scipy.spatial import cKDTree
def arm(T,on,into,f,side,half):
    a=on-f*.09-into*.03; e=np.array([side*.36,-.30,-half[2]-.22]); q=a+(e-a)*np.linspace(0,1,24)[:,None]
    return float(np.maximum(0,.045-T.query(q)[0]).sum())
FOV=float(sys.argv[2])
def seen(T,on,into,f,half):
    w=np.cross(into,f); tan=np.tan(np.radians(FOV/2)); wide=16/9
    part=np.clip(half[0]/(.4*tan*wide),0,1); high=np.clip(.27/max(.01,part),.1,.6); edge=tan*(2*high-1); top=min(-.11,edge*(.4+2*half[2] if edge<0 else .4))
    rest=np.array([0,top-half[1],.4+half[2]]); c,z=np.cos(np.radians(5)),np.sin(np.radians(5))
    R=np.array([[1,0,0],[0,c,z],[0,-z,c]])
    q=np.array([on+f*a+w*b-into*h for a in (.035,.055,.075,.095) for b in (-.03,0,.03) for h in (.012,.028)])
    e=q@R.T+rest; inn=(np.abs(e[:,1])<.94*tan*e[:,2])&(np.abs(e[:,0])<.94*tan*wide*e[:,2])
    eye=-rest@R; L=np.linalg.norm(q-eye,axis=1); ts=np.linspace(.35,1,90)[None,:]*(1-.012/L)[:,None]
    m=eye+(q-eye)[:,None]*ts[:,:,None]; free=(T.query(m.reshape(-1,3))[0].reshape(len(q),-1)>.0065).all(1)
    return float((inn&free).mean())
names=[sys.argv[1]]
old={}
for g in glob.glob(D+'grips?.json'): old.update(json.load(open(g)))
for name in names:
    I=info[name]; k=I['near']; half=I['half']*k; P=dense(np.fromfile(D+name+'.bin','<f4').reshape(-1,3,3).astype(float)*k)
    Q=P[np.unique((P/.004).astype(int),axis=0,return_index=True)[1]]; T=cKDTree(Q)
    for n,side in enumerate((-1,1)):
        o=old[name][f'own{side}']; ws=seen(T,np.array(o[0])*k,np.array(o[1]),np.array(o[2]),half); was=arm(T,np.array(o[0])*k,np.array(o[1]),np.array(o[2]),side,half)
        low=-half[1]*.5
        cand=[]
        for into in [np.array([-side,t,y]) for t in (.12,.35,-.2,.8) for y in (0,.35,-.35)]:
            for fi in [np.array([0,-.28,.95]),np.array([0,.25,.95]),np.array([0,-.75,.65]),np.array([0,.8,.6])]:
                H,u0,v0,(i,f,w)=height(P,into,fi); W=np.lib.stride_tricks.sliding_window_view(H,U.shape)[::2,::2]; nu,nv=W.shape[:2]
                cu=u0+.055+np.arange(nu)*2*G; cv=v0+.035+np.arange(nv)*2*G; F=W.reshape(nu,nv,-1); pm=palm.ravel(); mid=pm&(np.abs(V.ravel())<.02)
                x,y=np.nonzero((F[:,:,mid]>-1).mean(-1)>=.3)
                if not len(x): continue
                F=F[x,y]; d=F.max(1)-.007; g=d[:,None]-F; on=f[None]*cu[x][:,None]+w[None]*cv[y][:,None]-i[None]*d[:,None]
                ok=(on[:,0]*side>=.05)&(on[:,2]<=-half[2]+.2)&(on[:,2]>=-half[2]-.01)&(on[:,1]>=low)&(g[:,mid].min(1)<.004)
                c=1.6*(g[:,pm]<.015).mean(1)+1.*(g[:,~pm]<.03).mean(1)+.6*(g[:,mid]<.012).mean(1)-1.2*np.linalg.norm((on-I['own'][n])*np.array([.3,1.,1]),axis=1)-.2*abs(into[1]-.12)
                for q in np.argsort(-np.where(ok,c,-9))[::4][:30]:
                    if not ok[q]: break
                    A=arm(T,on[q],i,f,side,half)
                    if A>.12: continue
                    S=seen(T,on[q],i,f,half); cand.append((c[q]-6*A+3*min(S,.5),A,on[q],i,f,float((g[q][mid]<.02).mean()),S))
        cand.sort(key=lambda z:-z[0])
        for z in cand[:1]: print(name[5:],side,'arm in it before %.2f seen %.2f'%(was,ws),'| seen %.2f'%z[6]+' score %.2f arm %.2f contact %.2f'%(z[0],z[1],z[5]),json.dumps([[round(float(q)/k,4) for q in z[2]],[round(float(q),3) for q in z[3]],[round(float(q),3) for q in z[4]]]),flush=True)
