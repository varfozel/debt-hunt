# All detail levels in final space, ready for the FBX. lods.py in  -> jobs for decim.py;  lods.py out -> data/fbx.npz
import os,sys,time,numpy as np
from scipy.spatial import cKDTree
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
import body as B_, layers, locks, shapes, carry as cy; from fin import fin,dirs; from groom import ss,un
SHAPES=shapes.NAMES; BAD={}; BODY=(None,(5600,8400,4600,1400),(2700,2900,1900,500),(1250,1050,800,100)); COAT=(None,(6000,2600),(3100,1200),(1700,600)); LAY=(None,(2,3,4,6,8),(1,2,3,4,5),(1,1,2,2,2)); LOCK=(None,(.42,1.55,(4,3,2)),(.15,2.5,(3,2,2)),None)          # triangles of the skin (body, head, hands and feet, teeth and claws), of one layer of coat (body, head), layers per thickness class, guard hair (share, width, segments)
def vn(v,t): f=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]); N=np.zeros_like(v); [np.add.at(N,t[:,k],f) for k in range(3)]; return un(N)
def nearest(g,P,N,tri,num=900000,seed=2):       # triangle of the skin and shares in it for free points facing the same way
    v=g['v'].astype(float); T=g['tri'][:,:,0][tri]; r=np.random.default_rng(seed); a,b,c=(v[T[:,i]] for i in range(3)); fn=np.cross(b-a,c-a); ar=np.linalg.norm(fn,axis=1); q=r.choice(len(T),num,p=ar/ar.sum()); s1,s2=np.sqrt(r.random(num)),r.random(num); w=np.c_[1-s1,s1*(1-s2),s1*s2]; C=(v[T[q]]*w[...,None]).sum(1); nn=fn[q]/ar[q][:,None]; d,i=cKDTree(C).query(P,k=6); ok=(nn[i]*N[:,None]).sum(2)>.2; d=np.where(ok,d,d+1); j=i[np.arange(len(P)),d.argmin(1)]; return T[q[j]],w[j]
def dense(k,n): D=np.zeros((n,len(k['names'])),np.float32); r=np.arange(n); [np.add.at(D,(r,k['I'][:,b].astype(int)),k['W'][:,b]) for b in range(4)]; return D
def four(D): J=np.argsort(-D,1)[:,:4]; X=np.take_along_axis(D,J,1); X=np.where(X<.004,0,X); X/=np.maximum(X.sum(1,keepdims=True),1e-9); return J.astype(np.int16),X.astype(np.float32)
def body_arrays(g): p=g['tpart'].astype(str); lab=np.char.rstrip(g['tlabel'].astype(str),'0123456789LR'); return p,lab
def base(): z=np.load(HERE+'data/lite.npz'); o=dict(np.load(HERE+'data/coat0.npz')); O=np.load(HERE+'data/hull0.npy'); p=o['p']+o['n']*z['lift'][o['src']][:,None]; return o,p,O[o['src']],z
def make_in():
    g=np.load(HERE+'data/body3.npz'); k=np.load(HERE+'data/skin.npz'); S=np.load(HERE+'data/shapes.npz'); p,lab=body_arrays(g); v=g['v']; D=dense(k,len(v)); Sh=np.concatenate([S[x] for x in SHAPES],1); h=B_.w2h(v.astype(float))*1000; T=g['tri'][:,:,0]; J=[]; reg=np.zeros(len(v),int); of=lambda m:np.unique(T[m]); reg[of(np.isin(lab,['finger','dorsum','palm','foot','sole']))]=2; reg[of(np.isin(lab,['head','earin','earout','mouth','mouthU','mouthD'])|(p=='lid'))]=1; reg[of(~np.isin(p,['skin','lid']))]=3; print('skin, triangles per region',[int(((reg[T]==k).sum(1)>=2).sum()) for k in range(4)])
    for i in(1,2,3):
        m=p!='drool'; 
        if i==3: m&=~((p=='tooth')&~np.isin(g['tlabel'].astype(str),['tooth3','tooth21','tooth12','tooth30']))
        f=T[m]; u,ix=np.unique(f,return_inverse=True); A=np.concatenate([g['n'][u],D[u],Sh[u]],1); j=HERE+'data/dec_body%d.npz'%i; np.savez(j,v=v[u],t=ix.reshape(-1,3),reg=reg[u],want=BODY[i],A=A,uv=g['uv'][g['tri'][m][:,:,1]]); J.append(j)
    o,P,H,z=base(); sk=np.isin(g['tpart'],['skin','lid']); f,w=nearest(g,z['v'].astype(float),z['n'].astype(float),sk); D_=(D[f]*w[...,None]).sum(1)[o['src']]; Sf=(Sh[f]*w[...,None]).sum(1)[o['src']]; hd=np.linalg.norm(P-np.array((0,.62,1.93)),axis=1)<.36; A=np.concatenate([o['n'],o['uv'],o['uv1'],o['fade'][:,None],o['pid'][:,None],H-P,D_,Sf],1).astype(np.float32)
    for i in(1,2,3): j=HERE+'data/dec_coat%d.npz'%i; np.savez(j,v=P,t=o['f'],reg=hd.astype(int),want=COAT[i],A=A); J.append(j)
    print(' '.join(J))
def layered(q,t,NL):         # like layers.layered, from a lighter base
    A=q['A'].astype(float); P=q['v'].astype(float); n=un(A[:,:3]); uv,uv1,fade,pid,H=A[:,3:5],A[:,5:7],A[:,7],np.round(A[:,8]),P+A[:,9:12]; b=len(np.load(HERE+'data/skin.npz')['names']); W=np.clip(A[:,12:12+b],0,None); Sh=A[:,12+b:]; c=layers.coat(P,n); th=np.linalg.norm(H-P,axis=1); N=layers.volnorm((P+H)/2); sn=un(N*.62+n*.38); F=un(c['F']-sn*(c['F']*sn).sum(1,keepdims=True)); K=c['K']*np.clip(fade,0,1); e=sn*((pid%7)*.00009)[:,None]; P=P+e; H=H+e; tt=th[t].mean(1); ok=K[t].max(1)>.04; R={k:[] for k in('v','uv0','uv1','vn','tg','c','W','S')}; T=[]; TH=[]; m=0; I,X=four(W); R['I']=[]
    for (a,z,_),k in zip(layers.CL,NL):
        f=t[ok&(tt>=a)&(tt<z)]
        if not len(f) or not k: continue
        u,i=np.unique(f,return_inverse=True); i=i.reshape(-1,3)
        for h in (layers.heights(k) if k>2 else np.array([.34,.80])[-k:] if k==2 else np.array([.45])):
            R['v'].append(P[u]+(H[u]-P[u])*h);R['uv0'].append(uv[u]/.24);R['uv1'].append(uv1[u]);R['vn'].append(sn[u]);R['tg'].append(F[u]);R['c'].append(np.c_[np.full(len(u),h),K[u],c['mane'][u],c['amp'][u]]);R['W'].append(X[u]);R['I'].append(I[u]);R['S'].append(Sh[u]);T.append(i+m);TH.append(np.full(len(i),h));m+=len(u)
    R={k:np.concatenate(x) for k,x in R.items()}; T=np.concatenate(T)[np.argsort(np.concatenate(TH),kind='stable')]; return R,T
def pack(o,name,v,n,t,uv0,uv1,c,I,W,S=None,cn=None):     # to final space
    P=np.asarray(v,float); n_=dirs(P,un(np.asarray(n,float))); q=fin(P); o[name+'_v']=q.astype(np.float32); o[name+'_t']=np.asarray(t,np.int32)[:,[0,2,1]]; o[name+'_I']=I; o[name+'_W']=W; o[name+'_uv0']=np.asarray(uv0,np.float32); bad=~(np.linalg.norm(n_,axis=1)>.5); n_[bad]=(0,0,1); n_=un(n_); BAD[name]=int(bad.sum()); o[name+'_n']=n_.astype(np.float32)          # the final space mirrors x and y: two mirrors keep the sense, checked in out()
    if uv1 is not None: o[name+'_uv1']=np.asarray(uv1,np.float32)
    if c is not None: o[name+'_c']=np.asarray(c,np.float32)
    if S is not None:
        for k,x in enumerate(SHAPES):
            d=S[:,3*k:3*k+3].astype(float); m=np.linalg.norm(d,axis=1)>1e-5
            if m.any(): z=np.zeros((len(P),3),np.float32); z[m]=(fin(P[m]+d[m])-q[m]); o[name+'_S_'+x]=z
def make_out():
    t0=time.time(); g=np.load(HERE+'data/body3.npz'); k=np.load(HERE+'data/skin.npz'); S=np.load(HERE+'data/shapes.npz'); o={}; info={}; Sh=np.concatenate([S[x] for x in SHAPES],1); T,U=g['tri'][:,:,0],g['tri'][:,:,1]; b=len(k['names'])
    # skin, level 0: one point per corner group (place, texture, normal)
    cn=np.round(g['cn'].reshape(-1,3)*4000); key=np.c_[T.reshape(-1),U.reshape(-1),cn].astype(np.int64); _,i,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); vi=T.reshape(-1)[i]; pack(o,'Body_LOD0',g['v'][vi],g['cn'].reshape(-1,3)[i],inv.reshape(-1,3),g['uv'][U.reshape(-1)[i]],None,None,k['I'][vi],k['W'][vi],Sh[vi]); info['Body_LOD0']=len(T)
    for j in(1,2,3):
        q=np.load(HERE+'data/dec_body%d_out.npz'%j); t=q['t']; uv=q['uv'].reshape(-1,2); key=np.c_[t.reshape(-1),np.round(uv*16384)].astype(np.int64); _,i,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); vi=t.reshape(-1)[i]; A=q['A']; I,W=four(np.clip(A[:,3:3+b],0,None)); n=un(A[:,:3].astype(float)); pack(o,'Body_LOD%d'%j,q['v'][vi],n[vi],inv.reshape(-1,3),uv[i],None,None,I[vi],W[vi],A[vi,3+b:] if j==1 else None); info['Body_LOD%d'%j]=len(t)
    s=np.load(HERE+'data/shell0.npz'); w=np.load(HERE+'data/shellw.npz'); z=np.load(HERE+'data/lite.npz'); sk=np.isin(g['tpart'],['skin','lid']); f,x=nearest(g,z['v'].astype(float),z['n'].astype(float),sk); Sl=(Sh[f]*x[...,None]).sum(1); pack(o,'Fur_LOD0',s['v'],s['vn'],s['t'],s['uv0'],s['uv1'],s['c'],w['I'],w['W'],Sl[s['src']]); info['Fur_LOD0']=len(s['t'])
    for j in(1,2,3): q=np.load(HERE+'data/dec_coat%d_out.npz'%j); R,t=layered(q,q['t'],LAY[j]); pack(o,'Fur_LOD%d'%j,R['v'],R['vn'],t,R['uv0'],R['uv1'],R['c'],R['I'],R['W'],R['S'] if j==1 else None); info['Fur_LOD%d'%j]=len(t)
    l=np.load(HERE+'data/locks0.npz'); w=np.load(HERE+'data/locksw.npz'); Ts=T[sk]; pack(o,'Locks_LOD0',l['v'],l['vn'],l['t'],l['uv0'],l['uv1'],l['c'],w['I'],w['W'],Sh[Ts[l['src']]].mean(1)); info['Locks_LOD0']=len(l['t']); v,n=g['v'].astype(float),g['n'].astype(float); c0=dict(np.load(HERE+'data/coat0.npz'))
    for j in(1,2):
        d,wd,sg=LOCK[j]; R=locks.grow(v,n,Ts,c0,seed=3,dens=.8*d,wide=wd,seg=sg); I,X=cy.bary(k,Ts[R['src']],np.full((len(R['src']),3),1/3)); pack(o,'Locks_LOD%d'%j,R['v'],R['vn'],R['t'],R['uv0'],R['uv1'],R['c'],I,X,Sh[Ts[R['src']]].mean(1) if j==1 else None); info['Locks_LOD%d'%j]=len(R['t'])
    e=np.load(HERE+'data/eyes2.npz'); I=np.zeros((len(e['v']),4),np.int16); I[:,0]=k['eye']; W=np.zeros((len(e['v']),4),np.float32); W[:,0]=1; pack(o,'Eyes',e['v'],e['n'],e['tri'],e['uv'],None,None,I,W); info['Eyes']=len(e['tri'])
    P,N,Uv,C=[],[],[],[]; 
    for s_ in(1,-1):          # the shader blows the cards up around the middle of the eye; one millimetre of real size keeps the importer from dropping them as empty
        m=e['side']==s_; c=e['v'][m].mean(0); nn=e['n'][m].mean(0); nn=nn/np.linalg.norm(nn); ax=np.cross((0,0,1.),nn); ax/=np.linalg.norm(ax); ay=np.cross(nn,ax); q=[(0,0),(1,0),(1,1),(0,1)]; P+=[c+(ax*(a*2-1)+ay*(b_*2-1))*.0005 for a,b_ in q]; N+=[nn]*4; Uv+=q; C+=[int(k['eye'][np.nonzero(m)[0][0]])]*4
    I=np.zeros((8,4),np.int16); I[:,0]=C; W=np.zeros((8,4),np.float32); W[:,0]=1; pack(o,'EyeGlow',np.array(P),np.array(N),np.array([(0,1,2),(0,2,3),(4,5,6),(4,6,7)]),np.array(Uv,float),None,None,I,W)
    o['names']=k['names']; o['shapes']=np.array(SHAPES)
    for x in [y[:-2] for y in o if y.endswith('_t')]:          # normals and winding must agree in the final space (skin and coat; the glow cards have no size)
        if x=='EyeGlow': continue
        v,t,n=o[x+'_v'],o[x+'_t'],o[x+'_n']; fn=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]); a=(fn*n[t].sum(1)).sum(1); share=(a>0).mean(); 
        if share<.5 and 'Locks' not in x: o[x+'_t']=t[:,[0,2,1]]; share=1-share
        info[x]=(info.get(x,0),len(v),round(float(share),3),'normals of no length: %d, flat triangles: %d'%(BAD[x],(np.linalg.norm(fn,axis=1)<1e-12).sum()))
    np.savez(HERE+'data/fbx.npz',**o); print('levels: triangles, points, share of faces along the normal'); [print('  ',a,b) for a,b in info.items()]; print('%.1fs'%(time.time()-t0))
if __name__=='__main__': make_in() if sys.argv[1]=='in' else make_out()
