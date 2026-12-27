# From the one-layer coat to the layered mesh: smooth outer hull, clearance between limbs, layer heights. Shared by the preview and the FBX.
import os,sys,numpy as np, scipy.sparse as sp
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
import cw; from coat import coat; from groom import ss,un,volnorm
def ring(n,t):
    e=np.concatenate([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]]); A=sp.coo_matrix((np.ones(len(e)*2),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),(n,n)).tocsr(); A.data[:]=1; d=np.asarray(A.sum(1)).ravel(); return sp.diags(1/np.maximum(d,1))@A
def hull(v,n,t,thick=1.0):         # v,n,t: the whole skin. -> outer surface of the coat for every skin vertex
    A=ring(len(v),t); q=coat(v,n); T=q['T']*thick; m=un(n)
    for _ in range(4): m=un(m*.5+(A@m)*.5)
    T1=np.maximum(T,.0)*1.0; body=(1-q['head'])*(q['tail']<.5)*ss(.004,.006,T); Tw=T1.copy()
    for _ in range(70): Tw=np.where(body>.5,Tw*.4+(A@Tw)*.6,T1)
    T=T1=np.maximum(T1,(Tw*1.02-.0005)*body)
    for _ in range(3): T1=T1*.5+(A@T1)*.5
    T1=np.minimum(T1,T*1.15+.0005); tr=cw.Tree(v[t]); f=un(q['F']); lim=np.full(len(v),9.)
    for a in(0,35,-35): d=un(m*np.cos(np.radians(a))+f*np.sin(np.radians(a))); h,_=tr.rays(v+m*.004,d,1e-4,.25); lim=np.minimum(lim,(h+.004)*np.cos(np.radians(a)))
    T1=np.minimum(T1,lim*.47); O=v+m*T1[:,None]; w=ss(.004,.020,T1)[:,None]
    for _ in range(6): O2=A@O; O=O+(O2-O)*w*.45
    h=((O-v)*m).sum(1); lo=T1*.72; O=O+m*np.maximum(lo-h,0)[:,None]; return O,q
def carry(V,N,v,n,O):               # the hull was worked out on the even mesh: bring its thickness vector to other points
    from scipy.spatial import cKDTree
    d,i=cKDTree(v).query(V,k=8); w=np.where((n[i]*N[:,None]).sum(2)>.35,1/(d+.002)**2,1e-9); w/=w.sum(1,keepdims=True); return V+((O-v)[i]*w[...,None]).sum(1)
def heights(N): x=np.linspace(0,1,N); return .10+.90*x**.92
CL=((.0,.0040,.6),(.0040,.0080,.75),(.0080,.0150,1.),(.0150,.0240,1.),(.0240,9.,1.))    # thickness classes, m
def layered(o,O,NL=(4,5,8,11,14)):               # o: coat base (furred patches), O: hull per vertex of the light mesh, NL: layers per thickness class
    p,src=o['p'],o['src']; q=coat(p,o['n']); H=O[src]; th=np.linalg.norm(H-p,axis=1); vn=volnorm((p+H)/2); sn=un(vn*.62+o['n']*.38); F=un(q['F']-sn*(q['F']*sn).sum(1,keepdims=True)); K=q['K']*o['fade']
    e=sn*((o['pid']%7)*.00009)[:,None]; p=p+e; H=H+e; tt=th[o['f']].mean(1); ok=K[o['f']].max(1)>.04; R={k:[] for k in('v','uv0','uv1','vn','tg','c','src','layer')}; T=[]; TH=[]; b=0
    for (a,z,_),N in zip(CL,NL):
        if not N: continue
        f=o['f'][ok&(tt>=a)&(tt<z)]
        if not len(f): continue
        u,i=np.unique(f,return_inverse=True); i=i.reshape(-1,3)
        for h in heights(N):
            R['v'].append(p[u]+(H[u]-p[u])*h);R['uv0'].append(o['uv'][u]/.24);R['uv1'].append(o['uv1'][u]);R['vn'].append(sn[u]);R['tg'].append(F[u]);R['c'].append(np.c_[np.full(len(u),h),K[u],q['mane'][u],q['amp'][u]]);R['src'].append(src[u]);R['layer'].append(np.full(len(u),h));T.append(i+b);TH.append(np.full(len(i),h));b+=len(u)
    R={k:np.concatenate(x) for k,x in R.items()}; T=np.concatenate(T); TH=np.concatenate(TH); T=T[np.argsort(TH,kind='stable')]                  # inner to outer; reversed for the solid core
    return dict(**{k:R[k].astype(np.float32) for k in('v','uv0','uv1','vn','tg','c')},t=T.astype(np.int32),src=R['src'],layer=R['layer'],cnt=np.array([((tt>=a)&(tt<z)&ok).sum() for a,z,_ in CL]))
if __name__=='__main__':
    NL=tuple(int(x) for x in sys.argv[1].split(',')) if len(sys.argv)>1 else (4,5,8,11,14); g=np.load(HERE+'data/body3.npz'); v,n=g['v'].astype(float),g['n'].astype(float); t=g['tri'][np.isin(g['tpart'],['skin','lid'])][:,:,0]; O,q=hull(v,n,t); z=np.load(HERE+'data/lite.npz'); V,N=z['v'].astype(float),z['n'].astype(float); sk=np.unique(t); O=carry(V,N,v[sk],n[sk],O[sk]); O=O+N*z['lift'][:,None]; np.save(HERE+'data/hull0.npy',O); o=dict(np.load(HERE+'data/coat0.npz')); o['p']=o['p']+o['n']*z['lift'][o['src']][:,None]; m=layered(o,O,NL); np.savez(HERE+'data/shell0.npz',**m); print('layers',NL,'base triangles per class',m['cnt'],'triangles',len(m['t']),'vertices',len(m['v']),'thickness mm',np.percentile(np.linalg.norm(O[o['src']]-o['p'],axis=1)*1000,[1,25,50,75,99]).round(1))
