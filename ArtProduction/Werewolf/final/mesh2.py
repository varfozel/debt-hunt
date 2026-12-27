# Final body mesh in sculpt space: finer fingers, toes, face and ears (snapped to the sculpt), real eyelids around real eyeballs. -> data/body2.npz, data/eyes2.npz
import os,sys,time,numpy as np
from scipy.spatial import cKDTree
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; A=HERE+'../apex/'; sys.path[:0]=[HERE,A]
import body as B, head as H; from groom import ss,un
EY=B.h2w(H.EYE); ER=H.ER*B.HEADS; ED=H.EDIR@B.HEADR.T
def hires():
    P=[];N=[]
    from surf import vnorm
    for nm in('hi_head0','hi_hands0','hi_hands1','hi_feet0','hi_feet1','hi_body0'):
        z=np.load(A+nm+'.npz'); v,f=z['v'],z['f']; n=vnorm(v,f); s=1 if nm!='hi_body0' else 4; P.append(v[::s]); N.append(n[::s])
    P=np.concatenate(P).astype(np.float32); N=np.concatenate(N).astype(np.float32); return P,N,cKDTree(P)
def refine(g,mask,snap):          # split marked triangles 1->4 (neighbours follow so nothing cracks); everything per corner is interpolated
    v,n,uv,tri,tan=g['v'].astype(float),g['n'].astype(float),g['uv'],g['tri'],g['tan']; T=tri[:,:,0]; key=lambda a,b:np.minimum(a,b).astype(np.int64)*len(v)+np.maximum(a,b); E=np.stack([key(T[:,k],T[:,(k+1)%3]) for k in range(3)],1); cut=np.unique(E[mask]); on=np.isin(E,cut)
    e=np.unique(E[on]); a,b=e//len(v),e%len(v); mid=(v[a]+v[b])/2; mn=un(n[a]+n[b]); 
    if snap is not None:
        P,N,K=snap; d,i=K.query(mid,k=6); ok=(N[i]*mn[:,None]).sum(2)>.55; w=np.where(ok,1/(d+2e-4)**2,0); s=w.sum(1); q=(P[i]*w[...,None]).sum(1)/np.maximum(s,1e-9)[:,None]; h=((q-mid)*mn).sum(1); L=np.linalg.norm(v[a]-v[b],axis=1); h=np.where(s>0,np.clip(h,-.16*L,.16*L),0); mid=mid+mn*h[:,None]
    nv=np.concatenate([v,mid]); nn=np.concatenate([n,mn]); idx=dict(zip(e.tolist(),range(len(v),len(v)+len(e)))); U=[uv]; ub=len(uv); O=[];S=[];TN=[];CN=[]; cn=g['cn']
    add=[]
    for t in range(len(T)):
        m=on[t]; c=[(int(T[t,k]),int(tri[t,k,1]),tan[t,k],cn[t,k]) for k in range(3)]
        if not m.any(): O.append([[x[0],x[1]] for x in c]);TN.append([x[2] for x in c]);CN.append([x[3] for x in c]);S.append(t); continue
        M=[None]*3
        for k in range(3):
            if m[k]: p,q=c[k],c[(k+1)%3]; add.append((uv[p[1]]+uv[q[1]])/2); tt=p[2]+q[2]; tt=np.r_[tt[:3]/max(np.linalg.norm(tt[:3]),1e-9),p[2][3]]; cc=p[3]+q[3]; M[k]=(idx[int(E[t,k])],ub+len(add)-1,tt,cc/max(np.linalg.norm(cc),1e-9))
        k=m.sum()
        if k==3: R=[(c[0],M[0],M[2]),(M[0],c[1],M[1]),(M[2],M[1],c[2]),(M[0],M[1],M[2])]
        elif k==2: j=[i for i in range(3) if not m[i]][0]; x,y,z=c[j],c[(j+1)%3],c[(j+2)%3]; p,q=M[(j+1)%3],M[(j+2)%3]; R=[(p,z,q),(x,y,p),(x,p,q)]
        else: j=int(np.nonzero(m)[0][0]); x,y,z=c[j],c[(j+1)%3],c[(j+2)%3]; p=M[j]; R=[(x,p,z),(p,y,z)]
        for r in R: O.append([[x[0],x[1]] for x in r]);TN.append([x[2] for x in r]);CN.append([x[3] for x in r]);S.append(t)
    S=np.array(S); r={k:g[k][S] for k in('tpart','tlabel','tbone')}; r.update(v=nv,n=nn,uv=np.concatenate([uv,np.array(add).reshape(-1,2)]),tri=np.array(O,np.int32),tan=np.array(TN,np.float32),cn=np.array(CN,np.float32)); return r
SN=None
def lidcurve(a,close=0.,sq=0.):          # opening of the lids in the plane across the gaze, in eyeball radii; a=0 outer corner, 90 up, 180 inner corner
    c,s=np.cos(a),np.sin(a); x=np.where(c>0,.93*c,1.02*c)*(1-.0*s); up=.44*(1-.42*sq); lo=.46*(1-.30*sq); y=np.where(s>0,up*np.abs(s)**.86,-lo*np.abs(s)**1.02)+.30*x+.045*np.sin(np.pi*np.clip((x+1.02)/1.9,0,1))*(s>0); yl=-lo*np.abs(s)**1.02+.30*x; top=s>0; y=np.where(top,y*(1-close)+(yl+.035)*close,yl+close*.05*np.abs(s)); return x,y
def lids(g,sg):
    m=np.array([sg,1,1.]); C=EY*m; D=un(ED*m); up=un(np.array((0,-.10,1.))-D*(D@np.array((0,-.10,1.)))); X=np.cross(up,D); X=X*np.sign(X[0]*sg); loc=lambda p:np.stack([(p-C)@X,(p-C)@up,(p-C)@D],-1)/ER; v,T=g['v'],g['tri'][:,:,0]; q=loc(v); c=q[T].mean(1); sk=g['tpart']=='skin'; sel=sk&(np.sqrt((np.where(c[:,0]>0,c[:,0]/2.05,c[:,0]/1.80))**2+(np.where(c[:,1]>0,c[:,1]/1.42,c[:,1]/1.55))**2)<1)&(c[:,2]>-2.4)&(c[:,2]<3.0)
    # keep only the piece in front that is connected to the middle, then make its edge simple
    from shells import adj; import scipy.sparse as sp; I=np.nonzero(sel)[0]; a,b=adj(T); w=sel[a]&sel[b]; _,l=sp.csgraph.connected_components(sp.coo_matrix((np.ones(w.sum()),(a[w],b[w])),(len(T),len(T))),False); s0=I[np.argmin((c[I][:,:2]**2).sum(1)-.05*c[I][:,2])]; rem=sel&(l==l[s0])
    core=np.sqrt((c[:,0]/1.45)**2+(c[:,1]/1.05)**2)<1
    for _ in range(8):         # even outline: fill notches, drop single teeth
        cnt=np.bincount(a,rem[b],len(T))+np.bincount(b,rem[a],len(T)); rem=(rem&((cnt>=2)|core))|((cnt>=3)&sk)
    w=rem[a]&rem[b]; _,l=sp.csgraph.connected_components(sp.coo_matrix((np.ones(w.sum()),(a[w],b[w])),(len(T),len(T))),False); rem=rem&(l==l[s0])
    ed=np.concatenate([T[rem][:,[k,(k+1)%3]] for k in range(3)]); k=ed[:,0].astype(np.int64)*10**6+ed[:,1]; r_=ed[:,1].astype(np.int64)*10**6+ed[:,0]; bd=ed[~np.isin(k,r_)]; nx={int(x):int(y) for x,y in bd}; st=int(bd[0,0]); loop=[st]
    while True:
        y=nx[loop[-1]]
        if y==st or len(loop)>400: break
        loop.append(y)
    assert len(loop)==len(bd),('open edge',len(loop),len(bd)); x=v[loop].copy(); nn=g['n'][loop]          # draw the cut as a smooth line on the skin
    for _ in range(14): x=x*.5+(np.roll(x,1,0)+np.roll(x,-1,0))*.25
    if SN is not None:
        P,N,K=SN; d,i=K.query(x,k=12); ok=(N[i]*nn[:,None]).sum(2)>.3; w_=np.where(ok,1/(d+1e-4)**2,0); y_=(P[i]*w_[...,None]).sum(1)/np.maximum(w_.sum(1),1e-9)[:,None]; x=np.where((w_.sum(1)>0)[:,None],y_,x)
    g['v'][loop]=x; q=loc(g['v']); p=q[loop]; ang=np.arctan2(p[:,1],p[:,0]); area=(p[:,0]*np.roll(p[:,1],-1)-np.roll(p[:,0],-1)*p[:,1]).sum(); print('eye',sg,'removed',rem.sum(),'edge',len(loop),'turn',area>0); return dict(C=C,D=D,X=X,U=up,rem=rem,loop=np.array(loop),p=p,ccw=area>0)
def rings(L,bn,close=0.,sq=0.):          # bn: normals of the outline (local). -> list of rings in eye space, finest at the lid
    p=L['p']; n=len(p); 
    if not L['ccw']: p=p[::-1]; bn=bn[::-1]
    s=np.r_[0,np.cumsum(np.linalg.norm(np.roll(p,-1,0)[:,:2]-p[:,:2],axis=1))]; a=np.unwrap(np.arctan2(p[:,1],p[:,0])); a=np.maximum.accumulate(a+np.arange(n)*1e-3); tot=2*np.pi; un_=a[0]+s[:-1]/s[-1]*tot; a=.55*a+.45*un_; a2=np.empty(2*n); a2[0::2]=a; a2[1::2]=(a+np.r_[a[1:],a[0]+tot])/2; b2=np.empty((2*n,3)); b2[0::2]=p; b2[1::2]=(p+np.roll(p,-1,0))/2; nb=np.empty((2*n,3)); nb[0::2]=bn; nb[1::2]=bn+np.roll(bn,-1,0); nb=un(nb)
    x,y=lidcurve(a2,close,sq); on=lambda x,y,r:np.stack([x,y,np.sqrt(np.maximum(r*r-x*x-y*y,.02))],1); ro=1.075; E=on(x,y,ro); E2=on(x*.985,y*.965+0,1.012); d=np.stack([x,y],1); cen=np.stack([-.03*np.ones_like(x),.02+.30*(-.03)*np.ones_like(x)],1); dr=un(d-cen); 
    def out(t,r): q=d+dr*t; k=np.linalg.norm(q,axis=1); lim=r*.93; q=q*np.minimum(1,lim/np.maximum(k,1e-6))[:,None]; return on(q[:,0],q[:,1],r)
    M1=out(.09,1.115); M2=out(.30,1.165); tM=un(M2-M1); W=np.linalg.norm(b2-M2,axis=1,keepdims=True); inw=un(M2-b2); tb=un(inw-nb*(inw*nb).sum(1,keepdims=True)); h=lambda t:(2*t**3-3*t**2+1)*M2+(t**3-2*t**2+t)*tM*W*.85+(-2*t**3+3*t**2)*b2+(t**3-t**2)*(-tb)*W*.75
    R=[h(t) for t in(.70,.42,.18)]+[M2,M1,E,E2,on(x*1.0,y*1.0,.93)]; return p,R,a2
def fair(r,lp,base,m,rg=3):              # thin plate between the lid and the face: no groove, no fold at the seam
    import scipy.sparse as sp, scipy.sparse.linalg as sl
    T=r['tri'][:,:,0].astype(int); V=r['v'].astype(float).copy(); n=len(V); e=np.concatenate([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]); A=sp.coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(n,n)).tocsr(); A=((A+A.T)>0).astype(float).tocsr(); ix=np.arange(n); old=ix<base
    sk=np.zeros(n,bool); sk[T[r['tpart']=='skin']]=True; out=np.zeros(n); out[lp]=1; ring=np.where(out>0,0,99)
    for k in range(rg): o2=np.minimum(1,out+A@out); ring[(o2>0)&(ring==99)]=k+1; out=o2
    free=(out>0)&old&sk; free[base:base+3*m]=True; ff=free.astype(float); row=np.nonzero(free|((A@ff)>0))[0]; F=np.nonzero(free)[0]; X=np.nonzero(~free)[0]; w=np.where(old[F],np.array([.03,.10,.22,.5])[np.minimum(ring[F],3)],0)**2; V0=V[F].copy(); C_=A.tocoo(); ln_=np.linalg.norm(V[C_.row]-V[C_.col],axis=1); med=np.median(ln_)
    W=sp.coo_matrix((1/(ln_+.10*med),(C_.row,C_.col)),(n,n)).tocsr(); D=np.asarray(W.sum(1)).ravel(); L=(sp.eye(n)-sp.diags(1/np.maximum(D,1e-9))@W).tocsr()[row]; Lf=L[:,F]; M=(Lf.T@Lf+sp.diags(w)).tocsc(); rhs=-(Lf.T@(L[:,X]@V[X]))+w[:,None]*V0; V[F]=sl.splu(M).solve(np.asarray(rhs)); r['v']=V
    tch=free|((A@ff)>0); fn=np.cross(V[T[:,1]]-V[T[:,0]],V[T[:,2]]-V[T[:,0]]); N=np.zeros((n,3)); [np.add.at(N,T[:,k],fn) for k in range(3)]; N=un(N); r['n']=np.where(tch[:,None],N,r['n']); cn=r['cn'].astype(float); t3=tch[T]; cn=np.where(t3[...,None],r['n'][T],cn); tn=r['tan'].astype(float); tt=un(tn[...,:3]-cn*(tn[...,:3]*cn).sum(2,keepdims=True)); r['cn']=cn.astype(np.float32); r['tan']=np.concatenate([tt,tn[...,3:]],2).astype(np.float32); r['tre']=r.get('tre',np.zeros(len(T),bool))|t3.any(1)|(r['tpart']=='lid'); return r
def patch(g,sg,free,TX=4096):
    L=lids(g,sg); ln=lambda q:L['C']+(q[:,0:1]*L['X']+q[:,1:2]*L['U']+q[:,2:3]*L['D'])*ER; B3=np.stack([L['X'],L['U'],L['D']],1); bn=g['n'][L['loop']]@B3; p,R,a2=rings(L,bn); lp=L['loop'] if L['ccw'] else L['loop'][::-1]; n=len(lp); m=2*n; base=len(g['v']); V=np.concatenate([ln(r) for r in R]); F=[]; id_=lambda r,k:base+r*m+k%m
    flip=(sg<0)
    for k in range(n): a,b=int(lp[k]),int(lp[(k+1)%n]); x,y,z=id_(0,2*k),id_(0,2*k+1),id_(0,2*k+2); F+=[(a,y,x),(a,b,y),(b,z,y)]
    for r in range(len(R)-1):
        for k in range(m): a,b,c,d=id_(r,k),id_(r,k+1),id_(r+1,k),id_(r+1,k+1); F+=[(a,b,d),(a,d,c)] if (k+r)%2 else [(a,b,c),(b,d,c)]
    F=np.array(F); keep=~L['rem']; 
    # room in the body texture: u runs around the eye, v from the outline to the back of the lid
    x0,y0,w,h=free; vv=np.r_[0.,.16,.32,.46,.58,.70,.80,.90,1.0]; UV=[];
    for r in range(len(R)+1):
        for k in range(m+1): UV.append(((x0+w*(k/m))/TX,(y0+h*vv[r])/TX))
    ub=len(g['uv']); uid=lambda r,k:ub+r*(m+1)+k; T=[]
    for k in range(n): T+=[(uid(0,2*k),uid(1,2*k+1),uid(1,2*k)),(uid(0,2*k),uid(0,2*k+2),uid(1,2*k+1)),(uid(0,2*k+2),uid(1,2*k+2),uid(1,2*k+1))]
    for r in range(len(R)-1):
        for k in range(m): a,b,c,d=uid(r+1,k),uid(r+1,k+1),uid(r+2,k),uid(r+2,k+1); T+=[(a,b,d),(a,d,c)] if (k+r)%2 else [(a,b,c),(b,d,c)]
    T=np.array(T); vn=np.zeros((base+len(V),3)); P=np.concatenate([g['v'],V]); fn=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); o=(fn[:3*n]@L['D']).sum()
    if o<0: F=F[:,[0,2,1]]; T=T[:,[0,2,1]]; fn=-fn
    for k in range(3): np.add.at(vn,F[:,k],fn)
    vn=un(vn); nn=np.concatenate([g['n'],vn[base:]]); f0=g['n'][lp]; nn[base:base+m:2]=un(nn[base:base+m:2]*.6+f0*.4); tri=np.stack([F,T],2).astype(np.int32); new=len(F); tn=[]
    U=np.concatenate([g['uv'],np.array(UV)]); a,b,c=(P[F[:,k]] for k in range(3)); d1,d2=U[T[:,1]]-U[T[:,0]],U[T[:,2]]-U[T[:,0]]; dt=d1[:,0]*d2[:,1]-d2[:,0]*d1[:,1]; dt=np.where(np.abs(dt)<1e-14,1e-14,dt); tg=((b-a)*d2[:,1:2]-(c-a)*d1[:,1:2])/dt[:,None]; tv=np.zeros((len(P),3)); [np.add.at(tv,F[:,k],un(tg)) for k in range(3)]; cn=nn[F]; tt=un(tv)[F]; tt=un(tt-cn*(tt*cn).sum(2,keepdims=True)); bt=((c-a)*d1[:,0:1]-(b-a)*d2[:,0:1])/dt[:,None]; sgn=np.sign((np.cross(cn,tt)*bt[:,None]).sum(2)); sgn[sgn==0]=1
    r=dict(v=P,n=nn,uv=U,tri=np.concatenate([g['tri'][keep],tri]),tan=np.concatenate([g['tan'][keep],np.concatenate([tt,sgn[...,None]],2).astype(np.float32)]),cn=np.concatenate([g['cn'][keep],cn.astype(np.float32)]),tpart=np.concatenate([g['tpart'][keep],np.full(new,'lid')]),tlabel=np.concatenate([g['tlabel'][keep].astype('U8'),np.full(new,'lid'+'RL'[sg<0])]),tbone=np.concatenate([g['tbone'][keep].astype('U9'),np.full(new,'Head')]))
    r['tre']=np.concatenate([g['tre'][keep] if 'tre' in g else np.zeros(keep.sum(),bool),np.ones(new,bool)]); r=fair(r,lp,base,m)
    keys={}
    for nm,(cl,sq) in dict(blink=(1.,0.),squint=(0.,1.)).items(): _,Q,_=rings(L,bn,cl,sq); keys[nm]=np.concatenate([ln(x) for x in Q])-V; w_=np.repeat(np.r_[.22,.5,.78,np.ones(len(R)-3)],m)[:,None]; w_[:3*m]*=1; q3=ln(Q[3])-ln(R[3]); keys[nm][:3*m]=np.concatenate([q3*k for k in(.72,.42,.16)])
    return r,keys,(base,len(V)),L
def ball(sg,L,seg=28,uv0=0):            # front of the eye with a cornea dome; uv = polar map, centre .5,.5, edge of the iris at r=.25
    th=np.radians([0,5,10,15,20,25,29,32.5,36,43,52,63,76,90,104]); r=[]; 
    for t in th: c=.115*max(0,1-(t/np.radians(34))**2)**1.35 if t<np.radians(34) else 0; r.append(1+c)
    V=[(0,0,r[0])];UV=[(.5,.5)]
    for t,q in zip(th[1:],r[1:]):
        for k in range(seg): a=2*np.pi*k/seg; V.append((q*np.sin(t)*np.cos(a),q*np.sin(t)*np.sin(a),q*np.cos(t))); rr=np.degrees(t)/104*.80 if False else np.interp(np.degrees(t),[0,33,104],[0,.25,.49]); UV.append((.5+rr*np.cos(a),.5+rr*np.sin(a)))
    F=[(0,1+k,1+(k+1)%seg) for k in range(seg)]
    for j in range(len(th)-2):
        for k in range(seg): a,b=1+j*seg+k,1+j*seg+(k+1)%seg; F+=[(a,a+seg,b),(b,a+seg,b+seg)]
    V=np.array(V); F=np.array(F); f_=un(np.array((sg*.075,.975,-.215))); u_=un(L['U']-f_*(L['U']@f_)); x_=np.cross(u_,f_); x_=x_*np.sign(x_@L['X']); P=L['C']+(V@np.stack([x_,u_,f_],0))*ER; fn=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); 
    if ((P[F].mean(1)-L['C'])*fn).sum()<0: F=F[:,[0,2,1]]; fn=-fn
    n=np.zeros_like(P); [np.add.at(n,F[:,k],fn) for k in range(3)]; return P,un(n),np.array(UV),F
def freerect(cov,w,h,S):               # empty place in the body texture
    c=np.cumsum(np.cumsum(np.pad(cov.astype(np.int64),((1,0),(1,0))),0),1); s=c[h:,w:]-c[:-h,w:]-c[h:,:-w]+c[:-h,:-w]; y,x=np.nonzero(s==0); return (int(x[0]),int(y[0])) if len(x) else None
if __name__=='__main__':
    t0=time.time(); g=dict(np.load(A+'game1.npz',allow_pickle=True)); g.pop('part',None); lb=g['tlabel'].astype(str); fine=np.char.startswith(lb,'finger')|np.char.startswith(lb,'dorsum')|np.char.startswith(lb,'earout')|np.char.startswith(lb,'earin')|np.char.startswith(lb,'mouth'); C=g['v'][g['tri'][:,:,0]].mean(1); h=B.w2h(C); face=(lb=='head')&(h[:,1]>.02); toes=np.char.startswith(lb,'foot')&(C[:,1]>.10); snap=hires(); SN=snap; print('sculpt points',len(snap[0]),'%.1fs'%(time.time()-t0)); g=refine(g,fine|face|toes,snap); print('refined',len(g['tri']),'%.1fs'%(time.time()-t0))
    S=4096; u=g['uv'][g['tri'][:,:,1]]*S; import cw; _,i=cw.raster(u,np.zeros((len(u),3,1)),S,S); from scipy.ndimage import binary_dilation; cov=binary_dilation(i>=0,iterations=10); print('texture used %.3f'%(i>=0).mean()); K={}; E=dict(v=[],n=[],uv=[],tri=[],side=[]); b=0; rect=[]
    for sg in(1,-1):
        for w,hh in((720,190),(620,170),(520,150),(420,130),(340,110)):
            r=freerect(cov,w+20,hh+20,S)
            if r: break
        x,y=r[0]+10,r[1]+10; cov[r[1]:r[1]+hh+20,r[0]:r[0]+w+20]=True; rect.append((x,y,w,hh)); g,k,(o,c),L=patch(g,sg,(x,y,w,hh)); K['R' if sg>0 else 'L']=(o,c,k); P,n,uv,F=ball(sg,L); E['v'].append(P);E['n'].append(n);E['uv'].append(uv);E['tri'].append(F+b);E['side'].append(np.full(len(P),sg)); b+=len(P)
    keys={}
    for s,(o,c,k) in K.items():
        for nm,d in k.items(): z=np.zeros_like(g['v']) ; z[o:o+c]=d; keys[f'key_{nm}_{s}']=z.astype(np.float32)
    n=len(g['v']); keys={k:np.concatenate([z,np.zeros((n-len(z),3),np.float32)]) for k,z in keys.items()}
    use=np.zeros(n,bool); use[g['tri'][:,:,0]]=True; mp=np.cumsum(use)-1; g['tri'][:,:,0]=mp[g['tri'][:,:,0]]; g['v']=g['v'][use].astype(np.float32); g['n']=g['n'][use].astype(np.float32); keys={k:z[use] for k,z in keys.items()}; os.makedirs(HERE+'data',exist_ok=True); np.savez(HERE+'data/body2.npz',lidrect=np.array(rect),**g,**keys); E={k:np.concatenate(z) for k,z in E.items()}; np.savez(HERE+'data/eyes2.npz',**E); print('body2',len(g['tri']),'triangles',len(g['v']),'vertices; eyes',len(E['tri']),'; lids in texture at',rect,'%.1fs'%(time.time()-t0))
