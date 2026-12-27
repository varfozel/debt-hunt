"""make.py d1 [quick]: all parts of a person -> LOD meshes, two atlases (body, head), textures.   make.py d1 arms: first person arms
   data/<id>_game.npz (V,N,UV,W,F,M,G per LOD), tex/<id>_<sheet>_{albedo,normal,mask}.png"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os,time,json; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people')]
import numpy as np, body, geo, skel, wear, piece, atlas, paint, looks, chars, head, person
from piece import Piece,BL
from geo import BVH
from meshpart import bakemesh, sampler
T0=time.time(); say=lambda *a: print('%5.0fs'%(time.time()-T0),*a,flush=True)
ARM=[skel.IX[s+k] for s in skel.SIDE for k in('UpperArm','LowerArm','Hand')]; DATA=piece.DATA; TEX=(DH_WORK + '/people/tex/')
def garment_weights(b,p,kind,smooth=26):
    """bone weights of a garment on its fine welded points: sleeves look only at arms, the body only at the trunk"""
    F=geo.tri(b.Fb); wa=b.W[:,ARM].sum(1); W=np.zeros((p.nw,b.W.shape[1])); n=np.zeros(p.nw); side={}
    for q in ('Left','Right'): side[q]=b.W[:,[skel.IX[k] for k in skel.NAMES if k.startswith(q) and (k[len(q):] in('UpperArm','LowerArm','Hand') or any(f in k for f in skel.FING))]].sum(1)
    leg={q:b.W[:,[skel.IX[q+k] for k in('UpperLeg','LowerLeg','Foot','Toes')]].sum(1) for q in('Left','Right')}; hd=b.W[:,[skel.IX[k] for k in('Head','Jaw')]].sum(1); arms=(side['Left']+side['Right']); legs=leg['Left']+leg['Right']
    for k,g in enumerate(p.g):
        nm=g['name']; base=g.get('src',nm)
        if kind=='top':
            if base[0]=='S' or base in('CL','CR'): m=side['Left' if base.endswith('L') else 'Right'][F].min(1)>.35
            else: m=(arms[F].max(1)<.55)&(hd[F].max(1)<.5)&(legs[F].max(1)<p.look.get('legs',.6))
        elif kind=='legs': q='Left' if nm.endswith('L') else 'Right'; m=(leg['Right' if q=='Left' else 'Left'][F].max(1)<.45)&(arms[F].max(1)<.2)
        elif kind=='chest': m=(arms[F].max(1)<.3)&(hd[F].max(1)<.3)&(legs[F].max(1)<.2)
        else: m=np.ones(len(F),bool)
        ids=np.unique(p.iw[p.off[k]:p.off[k]+(g['cu']*p.N+1)*(g['cv']*p.N+1)]); f=F[m]; t,w,d=BVH(b.P,f).near(p.Xw[ids]); W[ids]+=(b.W[f[t]]*w[...,None]).sum(1); n[ids]+=1
    W/=np.maximum(n,1)[:,None]; X=W
    for _ in range(smooth): X=.5*X+.5*(p.S@X)
    return X/X.sum(1,keepdims=True)
def boot_weights(b,p):
    W=np.zeros((p.nw,len(skel.NAMES))); J=b.J
    for k,g in enumerate(p.g):
        sd='Left' if g['name'].endswith('L') else 'Right'; ids=np.unique(p.iw[p.off[k]:p.off[k]+(g['cu']*p.N+1)*(g['cv']*p.N+1)]); P=p.Xw[ids]; A,T=J[sd+'Foot'],J[sd+'Toes']; fw=body.unit((b.E[sd+'Toes']-A)*[1,1,0]); f=(P-T)@fw
        t=paint.ss(-.022,.022,f)*(P[:,2]<A[2]+.05); sh=paint.ss(A[2]-.005,A[2]+.075,P[:,2]); W[ids,skel.IX[sd+'Toes']]=t; W[ids,skel.IX[sd+'LowerLeg']]=sh*(1-t); W[ids,skel.IX[sd+'Foot']]=(1-sh)*(1-t)
    return W
def more_weights(b,p,W):
    """coat skirts on their four bones, scarf at the neck, strap of the satchel"""
    l=p.look; B=bones(); J=b.J; P=p.Xw; ss=paint.ss; ix=B.index; one=lambda **k: np.stack([k.get(n,0*P[:,0]) for n in B],1)
    if l.get('skirt'):   # (share of the thigh, share of the skirt bone) in front and at the back, the rest stays with the hips
        H=J['LeftUpperLeg']; o=l['skirt'] if isinstance(l['skirt'],dict) else {}; fl,fs=o.get('front',(.58,.42)); bl,bs=o.get('back',(.38,.62)); z0,z1=o.get('z',(.06,-.13)); on=np.zeros(p.nw,bool)
        for k,g in enumerate(p.g):
            q=g.get('src',g['name'])
            if q[0] in 'FBH' and q!='HD': on[p.iw[p.off[k]:p.off[k]+(g['cu']*p.N+1)*(g['cv']*p.N+1)]]=True
        s=ss(H[2]+z0,H[2]+z1,P[:,2])*on; L=ss(-.06,.06,P[:,0]); f=ss(.05,-.05,P[:,1]-H[1]); leg=fl*f+bl*(1-f); hip=1-leg-fs*f-bs*(1-f)
        T=one(SkirtFront_L=fs*L*f,SkirtFront_R=fs*(1-L)*f,SkirtBack_L=bs*L*(1-f),SkirtBack_R=bs*(1-L)*(1-f),LeftUpperLeg=leg*L,RightUpperLeg=leg*(1-L),Hips=hip); W=W*(1-s)[:,None]+T*s[:,None]
    if l.get('hood'):
        on=np.zeros(p.nw,bool); z=J['Neck'][2]
        for k,g in enumerate(p.g):
            if g.get('src',g['name'])=='HD': on[p.iw[p.off[k]:p.off[k]+(g['cu']*p.N+1)*(g['cv']*p.N+1)]]=True
        s=ss(z+.015,z+.125,P[:,2])*on; W=W*(1-s)[:,None]+one(Head=s)
    if l.get('neck'): z=J['Neck'][2]; s=.65*ss(z-.01,z+.06,P[:,2]); W=W*(1-s)[:,None]+one(Neck=s)
    if l.get('bag'): z=J['RightUpperLeg'][2]+.10; s=ss(z+.17,z+.01,P[:,2]); W=W*(1-s)[:,None]+one(Bag=s)
    return W
EXTRA=['HandProp_R','HandProp_L','Hand_R','Hand_L','Pack','Bag','SkirtFront_L','SkirtFront_R','SkirtBack_L','SkirtBack_R']; ALL=None
def bones():
    global ALL
    if ALL is None: ALL=json.load(open((DH_WORK + '/people/rig/skeleton.json')))['names']
    return ALL
def tris(o,V):
    """quads -> triangles along the shorter diagonal; returns node ids"""
    q=o['Q']; v=V[o['ix'][q]]; a=np.linalg.norm(v[:,0]-v[:,2],axis=1)<=np.linalg.norm(v[:,1]-v[:,3],axis=1); T=np.concatenate([np.where(a[:,None],q[:,[0,1,2]],q[:,[0,1,3]]),np.where(a[:,None],q[:,[0,2,3]],q[:,[1,2,3]])]); g=np.r_[o['gq'],o['gq']]; v=V[o['ix'][T]]; ok=np.linalg.norm(np.cross(v[:,1]-v[:,0],v[:,2]-v[:,0]),axis=1)>1e-9; return T[ok],g[ok]
class Grid_:
    """clothes made of grids"""
    def __init__(s,cid,b,name,l): s.cid,s.b,s.name,s.l=cid,b,name,l; s.p=Piece(cid,name,mv=l.get('mv'),rims=l.get('rims',()),split=l.get('split',0),iron=l.get('iron',0)); s.p.look=l; s.sheet=l.get('sheet','body'); s.V,s.F=s.p.Xw,s.p.Fw
    def orient(s,bvh):
        """every surface must look away from what it covers: the open side sees more than the covered one"""
        p=s.p; bad=[]
        for k,g in enumerate(p.g[:p.nmain]):
            ids=np.unique(p.iw[p.off[k]:p.off[k]+(g['cu']*p.N+1)*(g['cv']*p.N+1)]); ids=ids[::max(1,len(ids)//500)]; P,N=p.Xw[ids],p.Nw[ids]; f=lambda q: bvh.ao(P+q*N*.0015,q*N,rays=48,dist=.9,bias=.0015).mean()
            if f(-1.)>f(1.)+.02: bad.append(g['name'])
        if bad: say('turned round:',s.name,bad); s.p=Piece(s.cid,s.name,mv=s.l.get('mv'),rims=s.l.get('rims',()),flips=bad,split=s.l.get('split',0),iron=s.l.get('iron',0)); s.p.look=s.l
    def prepare(s,bvh):
        s.orient(bvh); p,l,b=s.p,s.l,s.b; o=bvh.ao(p.Xw+p.Nw*.0008,p.Nw,rays=96,dist=.9,bias=.0012); a=bvh.ao(p.Xw+p.Nw*.0008,p.Nw,rays=96,dist=.16,bias=.0012); p.ao=p.low(1,a[:,None])[:,0]; q=p.low(8); p.curv=np.clip(((p.Xw-q)*p.Nw).sum(1)/.0022,-1,1); vis=o>l.get('open',.03)
        if 'zmin' in l: vis&=p.Xw[:,2]>l['zmin'](b)
        p.keep=p.blocks(vis,l.get('keep',.05)); k=l.get('kind','top')
        if 'only' in l: p.keep=[q if g['name'].startswith(l['only']) or g.get('src','').startswith(l['only']) else q&False for q,g in zip(p.keep,p.g)]
        if 'cut' in l:   # first person: nothing further up than this above the elbow
            t=person.along(b,p.Xw); n=p.N//BL
            for i,g in enumerate(p.g): a=p.fine(i,t[:,None])[...,0]; bu,bv=p.keep[i].shape; p.keep[i]&=a[n//2:bu*n:n,n//2:bv*n:n]>-l['cut']
        W=boot_weights(b,p) if k=='boots' else None
        if k=='rigid': W=np.zeros((p.nw,len(bones()))); W[:,bones().index(l['bone'])]=1
        elif W is None: W=garment_weights(b,p,k,l.get('wsmooth',26))
        if W.shape[1]<len(bones()): W=np.c_[W,np.zeros((len(W),len(bones())-W.shape[1]))]
        W=more_weights(b,p,W)
        if 'weights' in l: W=l['weights'](b,p,W,bones())
        p.W=W
    def islands(s):
        p=s.p; p.isl={}; d=s.l.get('dens',{})
        for k,g in enumerate(p.g):
            m=p.keep[k]
            if not m.any(): continue
            i,j=np.nonzero(m); n=p.N//BL; R=g['R'][i.min()*n:(i.max()+1)*n+1,j.min()*n:(j.max()+1)*n+1].reshape(-1,2); p.isl[k]=atlas.Island((p.name,g['name']),R.min(0),R.max(0),d.get(g['name'],d.get(g['name'][:1],d.get('*',1.)))*(1 if g['name'] not in p.isrim else .55))
        return list(p.isl.values())
    def mesh(s,li):
        m=s.l.get('lod',(5,3,2))[li]; p=s.p
        if not m: return None
        o=p.lod(m,s.l.get('low',(3,10,36))[li] if s.l.get('kind')!='boots' else 1,p.keep,p.W); T,gt=tris(o,o['V']); vi=o['ix'][T]; N=geo.vnormals(o['V'],vi); return o,T,gt,vi,N
    def bake(s,sheet,S,seed):
        p=s.p; o,T,gt,vi,N=s.mesh(0); uv=s.uv(o,S); R3=o['R'][T]; Tn,sg=atlas.mikk(o['V'],vi,N,uv[T])
        for k,q in p.isl.items():
            g=p.g[k]; t=gt==k
            if not t.any(): continue
            fine=dict(P=p.fine(k,p.Xw),N=p.fine(k,p.Nw),ao=p.fine(k,p.ao[:,None])[...,0],curv=p.fine(k,p.curv[:,None])[...,0],R=g.get('R0',g['R']),n=p.N); nm=g.get('as',g['name']); atlas.bake(sheet,q,dict(V=o['V'],N=N[vi[t]],T=Tn[t],sg=sg[t],R=R3[t],st=o['st'][T][t]),fine,looks.painter(s.cid,p,nm),seed=seed+p.ix[nm],sx=-1 if fine['R'][...,0].mean()<0 else 1,extra=dict(piece=p,grid=dict(g,name=nm)))
    def uv(s,o,S):
        uv=np.zeros((len(o['R']),2))
        for k,q in s.p.isl.items(): m=o['gn']==k; uv[m]=q.uv(o['R'][m],S)
        return uv
    def level(s,li,S):
        r=s.mesh(li)
        if r is None: return None
        o,T,gt,vi,N=r; uv=s.uv(o,S); u,inv=np.unique(T,return_inverse=True); w=o['ix'][u]; return o['V'][w],N[w],uv[u],o['W'][w],inv.reshape(-1,3)
class Mesh_:
    """head, hands, hair"""
    def __init__(s,mp,l): s.mp,s.l=mp,l; s.name=mp.name; s.sheet=l.get('sheet','head'); s.V,s.F=mp.V,mp.F
    def prepare(s,bvh):
        s.bvh=bvh; m=s.mp
        if m.W.shape[1]<len(bones()): m.W=np.c_[m.W,np.zeros((len(m.W),len(bones())-m.W.shape[1]))]
        if s.l.get('hide'):
            from scipy.spatial import cKDTree
            o=bvh.ao(m.V+m.N*.0008,m.N,rays=96,dist=.9,bias=.0012); v=o>s.l.get('open',.02); d,_=cKDTree(m.V[v]).query(m.V); k=(d<s.l['hide'])[m.F].any(1); m.F,m.UV,m.I=m.F[k],m.UV[k],m.I[k]
            for i,L in enumerate(m.lods):
                if L is not None: V,F,UV,W,N,I=L; d,_=cKDTree(m.V[v]).query(V); k=(d<s.l['hide'])[F].any(1); m.lods[i]=(V,F[k],UV[k],W,N,I[k])
    def islands(s): return s.mp.islands()
    def bake(s,sheet,S,seed):
        ao=lambda P,N: .55*s.bvh.ao(P+N*.0006,N,rays=48,dist=.12,bias=.0012)+.45*s.bvh.ao(P+N*.0006,N,rays=48,dist=.02,bias=.0008)
        if 'bake' in s.l: s.l['bake'](s,sheet,S,seed); return
        if 'raw' in s.l: s.l['raw'](sheet,s.mp.isl[0]); return
        for k in s.mp.isl: bakemesh(sheet,s.mp,k,s.l['paint'],S,seed=seed,ao=ao if s.l.get('ao',1) else None,extra=dict(key=k,**s.l.get('extra',{})),alpha=s.l.get('alpha',False))
    def level(s,li,S):
        if s.l.get('lod',(1,1,1))[li]==0: return None
        m=s.mp
        if li and m.lods[li-1] is not None and m.lods[li-1][2].shape[1]!=3: return None
        V,N,uv,W,F=m.level(li,S); W=W if W.shape[1]==len(bones()) else np.c_[W,np.zeros((len(W),len(bones())-W.shape[1]))]; return V,N,uv,W,F
ARR='cnmao'
def frames(I): return np.array([[i.x,i.y,i.w,i.h,i.r,i.ppm,*i.lo,*i.hi] for i in I],float).reshape(-1,10)
def region(sheet,i,k): return getattr(sheet,'op' if k=='o' else k)[i.y:i.y+i.h,i.x:i.x+i.w]
def keep(sheet,I,f):
    os.makedirs(os.path.dirname(f),exist_ok=True); np.savez(f,frames=frames(I),**{f'{k}{j}':region(sheet,i,k).astype(np.float16) for j,i in enumerate(I) for k in ARR})
def paste(sheet,I,f):
    """the finished islands of a part from the last run, when nothing moved in the sheet"""
    if not os.path.exists(f): return False
    z=np.load(f); q=frames(I)
    if z['frames'].shape!=q.shape or not np.allclose(z['frames'],q,atol=1e-5): return False
    for j,i in enumerate(I):
        for k in ARR: region(sheet,i,k)[...]=z[f'{k}{j}']
    return True
def tuck(cid,out,names):
    """first person arms: hand and knitted cuff never come out through the sleeve"""
    V,F,W,G=(out[k+'0'] for k in('V','F','W','G')); V=V.astype(float); B=bones(); J=json.load(open((DH_WORK + '/people/rig/skeleton.json')))['people'][cid]['head']; cloth=np.isin(G,[i for i,n in enumerate(names) if n=='jacket']); b=BVH(V,F[cloth]); vc=np.zeros(len(V),bool); vc[F[cloth]]=1
    for n,gap in (('hands',.0036),('gcuff',.0018)):
        if n not in names: continue
        on=np.zeros(len(V),bool); on[F[G==names.index(n)]]=1
        for side in('Left','Right'):
            w,e=np.array(J[side+'Hand'],float),np.array(J[side+'LowerArm'],float); ax=(e-w)/np.linalg.norm(e-w); near=(V[:,0]>0)==(w[0]>0); s=(V-w)@ax; s0=s[vc&near&(W[:,B.index(side+'LowerArm')]>.9)].min(); q=np.nonzero(on&near&(s>s0+.001)&(s<s0+.20))[0]
            if not len(q): continue
            C=w+ax*s[q][:,None]; d=V[q]-C; l=np.linalg.norm(d,axis=1); u=d/np.maximum(l,1e-6)[:,None]; t,i,_=b.ray(C,u,1e-4,.25); bad=(i>=0)&(l>t-gap); V[q[bad]]=(C+u*np.maximum(t-gap,.004)[:,None])[bad]; say('tuck',n,side,'%d of %d corners moved, at most %.1f mm'%(bad.sum(),len(q),1000*(l-t+gap)[bad].max() if bad.any() else 0))
    out['V0']=V.astype(np.float32)
def posed(cid,V,N,W):
    """the arms at rest and in every position that the game takes (arms_poses: bones as the hands lab wrote them down)"""
    import glob; B=bones(); yield 'rest',V,N
    for f in sorted(glob.glob(f'{DH_WORK}/people/arms_poses/{cid}_*.txt')):
        M={q[1]:np.array(q[2:],float).reshape(4,4) for q in (l.split() for l in open(f)) if q[0]=='bone'}; A=np.einsum('nb,bij->nij',W.astype(float),np.stack([M.get(b,np.eye(4)) for b in B])); yield os.path.basename(f)[len(cid)+1:-4],np.einsum('nij,nj->ni',A[:,:3,:3],V*[-1,1,1])+A[:,:3,3],np.einsum('nij,nj->ni',A[:,:3,:3],N*[-1,1,1])
def undercuff(cid,out,names,most=.0042):
    """first person arms: what the knitted cuff covers of the glove draws in, so that no fold comes out through the cuff when the wrist bends. Says how many corners of the glove still stand outside in every position"""
    if 'gcuff' not in names or 'hands' not in names: return
    V,N,F,W,G=(out[k+'0'] for k in 'VNFWG'); V=V.astype(float); N=N.astype(float); J=json.load(open((DH_WORK + '/people/rig/skeleton.json')))['people'][cid]['head']; cf=F[G==names.index('gcuff')]; cv=np.unique(cf); hv=np.unique(F[G==names.index('hands')]); k=np.zeros(len(hv)); Dr=np.zeros((len(hv),3))
    for side in ('Left','Right'):
        w,e=np.array(J[side+'Hand'],float),np.array(J[side+'LowerArm'],float); ax=(e-w)/np.linalg.norm(e-w); u=np.cross(ax,[0,0,1.]); u/=np.linalg.norm(u); v=np.cross(ax,u)
        def co(P): d=P-w; q=d-ax*(d@ax)[:,None]; return d@ax,np.arctan2(d@v,d@u),q/np.maximum(np.linalg.norm(q,axis=1,keepdims=True),1e-6)
        c=cv[(V[cv][:,0]>0)==(w[0]>0)]; m=(V[hv][:,0]>0)==(w[0]>0); sc,ac,_=co(V[c]); sh,ah,rh=co(V[hv[m]]); d=np.abs((ah[:,None]-ac[None]+np.pi)%(2*np.pi)-np.pi); front=np.where(d<.30,sc[None],9.).min(1); k[m]=paint.ss(.0035,.0110,sh-front); Dr[m]=rh
    V[hv]-=Dr*(most*k)[:,None]; line=[]
    for n,X,Y in posed(cid,V,N,W):
        Y=Y/np.maximum(np.linalg.norm(Y,axis=1,keepdims=True),1e-9); q=hv[k>.55]; t,i,_=BVH(X,cf).ray(X[q],Y[q],0,.016); line.append('%s %d'%(n,(i<0).sum()))
    out['V0']=V.astype(np.float32); say('glove under the cuff: %d corners drawn in; without a cuff over them'%(k>.05).sum(),', '.join(line),'of',(k>.55).sum())
def cuffs(cid,out,names,gap=.0014):
    """first person arms: the knitted cuff stretches round the hand wherever the glove would come through it, at rest and in every position that the game takes (arms_poses: bones as the hands lab wrote them down)"""
    if 'gcuff' not in names or 'hands' not in names: return
    from scipy.spatial import cKDTree
    V,N,F,W,G=(out[k+'0'] for k in 'VNFWG'); V=V.astype(float); hf=F[G==names.index('hands')]; cv=np.unique(F[G==names.index('gcuff')]); need=np.zeros(len(cv)); line=[]
    for _,X,Y in posed(cid,V,N.astype(float),W):
        Y=Y/np.maximum(np.linalg.norm(Y,axis=1,keepdims=True),1e-9); fn=np.cross(X[hf[:,1]]-X[hf[:,0]],X[hf[:,2]]-X[hf[:,0]]); fn*=np.sign((fn*Y[hf[:,0]]).sum()); t,i,_=BVH(X,hf).ray(X[cv]-Y[cv]*.0002,Y[cv],1e-5,.011); on=i>=0; on[on]&=(fn[i[on]]*Y[cv][on]).sum(1)>0; need=np.maximum(need,np.where(on,t+gap,0)); line.append('%d'%on.sum())
    J=json.load(open((DH_WORK + '/people/rig/skeleton.json')))['people'][cid]['head']; P=V[cv]; tr=cKDTree(P); d,j=tr.query(P,k=60); s_=(need[j]*np.exp(-(d/.0085)**2)).max(1); s_=(s_[j[:,:24]]*np.exp(-(d[:,:24]/.004)**2)).sum(1)/np.exp(-(d[:,:24]/.004)**2).sum(1); s_=np.minimum(np.maximum(s_,0),.0075)
    for side in ('Left','Right'):
        w,e=np.array(J[side+'Hand'],float),np.array(J[side+'LowerArm'],float); ax=(e-w)/np.linalg.norm(e-w); m=(P[:,0]>0)==(w[0]>0); r=P[m]-w; r-=ax*(r@ax)[:,None]; P[m]+=r/np.maximum(np.linalg.norm(r,axis=1,keepdims=True),1e-6)*s_[m][:,None]
    V[cv]=P; out['V0']=V.astype(np.float32); say('cuff: corners under the glove at rest and in the positions',' '.join(line),'stretched by at most %.1f mm'%(1000*s_.max()))
def lids(out):
    """first person arms: closes the open upper end of every sleeve with a plain disc of its own cloth, in some poses it comes into the picture"""
    V,N,UV,W,F,M,G=(out[k+'0'] for k in('V','N','UV','W','F','M','G')); B=bones(); up=W[:,[B.index('LeftUpperArm'),B.index('RightUpperArm')]].sum(1)>.99
    _,w=np.unique(np.round(V,5),axis=0,return_inverse=True); w=w.ravel(); D=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); T=np.tile(np.arange(len(F)),3); E=np.sort(w[D],1); _,inv,c=np.unique(E,axis=0,return_inverse=True,return_counts=True); m=(c[inv.ravel()]==1)&up[D].all(1); D,T=D[m],T[m]
    nx={}; rep={}
    for (a,b),t in zip(D,T): nx[w[a]]=w[b]; rep[w[a]]=(a,t)
    left=set(nx); n=0
    while left:
        k=next(iter(left)); loop=[]
        while k in left: left.discard(k); loop.append(k); k=nx.get(k,-1)
        if len(loop)<8: continue
        I=np.array([rep[k][0] for k in loop]); P=V[I]; c=P.mean(0); side='Left' if c[0]>0 else 'Right'; t=rep[loop[0]][1]; u=UV[F[t]].mean(0); nn=np.zeros(3)
        for a,b in zip(P,np.roll(P,-1,0)): nn+=np.cross(b-c,a-c)      # the edges run round the sleeve, so the lid turns the other way
        nn/=np.linalg.norm(nn); k0=len(V); v=np.concatenate([P,c[None]]).astype(V.dtype); ww=np.zeros((len(v),W.shape[1]),W.dtype); ww[:,B.index(side+'UpperArm')]=1; j=np.arange(len(I)); f=np.stack([np.full(len(I),k0+len(I)),k0+(j+1)%len(I),k0+j],1).astype(F.dtype)
        V=np.concatenate([V,v]); N=np.concatenate([N,np.tile(nn,(len(v),1)).astype(N.dtype)]); UV=np.concatenate([UV,np.tile(u,(len(v),1)).astype(UV.dtype)]); W=np.concatenate([W,ww]); F=np.concatenate([F,f]); M=np.concatenate([M,np.zeros(len(f),M.dtype)]); G=np.concatenate([G,np.full(len(f),G[t],G.dtype)]); n+=1
        e=V[W[:,B.index(side+'LowerArm')]>.9].mean(0); say('lid',side,len(I),'corners, outward' if np.dot(nn,c-e)>0 else 'corners, INWARD')
    for k,a in zip(('V','N','UV','W','F','M','G'),(V,N,UV,W,F,M,G)): out[k+'0']=a
    return n
def main(cid,mode='body',quick=False,only=()):
    open((DH_WORK + '/people/log/pid_make'),'w').write(str(os.getpid()))
    b=body.Body(cid); L=looks.LOOK[cid]; P=[]; arms=mode=='arms'; looks.FIRST=arms; sizes=dict(arms=np.array(person.ARMSHEET.get(cid,(2048,2048)))) if arms else dict(body=2048,head=2048); sizes={k:v//2 if quick else v for k,v in sizes.items()}; out={}; tot=[0,0,0]
    for n,l in (person.armlook(cid,L) if arms else L).items():
        if not os.path.exists(f'{DATA}/{cid}_{n}.npz'): say('missing',n); continue
        P.append(Grid_(cid,b,n,l))
    for mp,l in person.meshes(cid,b,arms=arms): P.append(Mesh_(mp,l))
    V=[];F=[];k=0
    for p in P:
        if p.l.get('noao'): continue
        V.append(p.V); F.append(p.F+k); k+=len(p.V)
    bvh=BVH(np.concatenate(V),np.concatenate(F)); say('parts',[p.name for p in P])
    for p in P: p.prepare(bvh)
    say('visibility')
    for sh,S in sizes.items():
        Q=[p for p in P if p.sheet==sh or arms]; own={id(p):p.islands() for p in Q}; isl=[i for p in Q for i in own[id(p)]]; atlas.layout(isl,S); sheet=atlas.Sheet(S)
        for i,p in enumerate(Q):
            f=f'{DATA}/cache/{cid}_{mode}_{sh}_{"x".join(str(x) for x in np.atleast_1d(S))}_{p.name}.npz'; I=own[id(p)]
            if only and p.name not in only and paste(sheet,I,f): say('kept',p.name); continue
            p.bake(sheet,S,100*(i+1)); keep(sheet,I,f); say('painted',p.name)
        sheet.fill(); os.makedirs(TEX,exist_ok=True); sheet.save(f'{TEX}{cid}_{sh}',alpha=sh!='body')
    names=[p.name for p in P]
    for li in range(1 if arms else 3):
        A=[[],[],[],[],[],[],[]]; n=0; line=[]
        for i,p in enumerate(P):
            r=p.level(li,sizes['arms' if arms else p.sheet])
            if r is None or not len(r[4]): continue
            v,nn,uv,w,f=r
            for a,q in zip(A,(v,nn,uv,w,f+n,np.full(len(f),0 if p.sheet=='body' or arms else 1),np.full(len(f),i))): a.append(q)
            n+=len(v); tot[li]+=len(f); line.append(f'{p.name} {len(f)}')
        for q,a in zip(('V','N','UV','W','F','M','G'),A):
            a=np.concatenate(a)
            if q=='W': np.put_along_axis(a,np.argsort(-a,1)[:,4:],0,1); a=a/a.sum(1,keepdims=True)   # four bones for a vertex, as the engine takes them
            out[q+str(li)]=a.astype(np.float32) if a.dtype.kind=='f' else a
        say('LOD',li,tot[li],', '.join(line))
    if arms: undercuff(cid,out,names); cuffs(cid,out,names); tuck(cid,out,names); lids(out); tot[0]=len(out['F0'])
    np.savez(f'{DATA}/{cid}_{"arms" if arms else "game"}.npz',names=np.array(names),bones=np.array(bones()),**out); u=f'{DATA}/{cid}_{mode}_used.json'; used=sorted(set(paint.USED)|set(json.load(open(u)) if only and os.path.exists(u) else ())); json.dump(used,open(u,'w')); say('MADE',cid,mode,tot,used)
    if not arms and cid!='col': import trim; trim.repair(cid)     # the sweater in the neck: outward, without its hidden sleeves
if __name__=='__main__': main(sys.argv[1],'arms' if 'arms' in sys.argv else 'body','quick' in sys.argv,[n for a in sys.argv if a.startswith('only=') for n in a[5:].split(',')])
