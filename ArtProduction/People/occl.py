"""occl.py d1.. [out=DIR]: the baked occlusion of the clothes was made with the arms and legs at rest. Where a limb uncovers the cloth (armpit, side, inside of the thigh) it stayed black.
New: openness over the poses of running, walking, standing and working; the bright quarter of them counts, and no cloth is darker than a floor (the engine adds its own contact shadow).
The creases painted into the colour near the armpit (they were folds only at rest) get lighter; a crease loses its shine, or it mirrors the sky.
Writes Debtor_N_Body_Mask.png and _Albedo.png, without out=... over those that deliver.py has just copied (it calls this script itself); metal and detail stay bit for bit."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people'),(DH_WORK + '/people/rig')]
import numpy as np,cv2,geo,json
from geo import BVH,raster
from posed import posed
from scipy.ndimage import distance_transform_edt
S=(DH_WORK + '/people/tex/');      # always from the sheets as they were painted, never from the repaired ones in the project
A=dict(a.split('=') for a in sys.argv[1:] if '=' in a); OUT=A.get('out',(DH_WORK + '/work/people/Assets/Art/Production/People/Source/')).rstrip('/')+'/'; os.makedirs(OUT,exist_ok=True)
FLOOR=dict(jacket=.62,trousers=.52,sweater=.45); POSES=[f'{c}@{p}' for c,n in (('Run',8),('Walk',6),('Idle',1),('CrouchWalk',3),('HoldLight',1),('Swing',3)) for p in [(k+.5)/n for k in range(n)]]
def ao(V,F,N,ids): return BVH(V,F).ao(V[ids]+N[ids]*.0012,N[ids],rays=64,dist=.16,bias=.0012)
def norm(v): return v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
for i in [a for a in sys.argv[1:] if '=' not in a]:
    z=np.load(f'{DH_WORK}/people/data/{i}_game.npz'); names=[str(n) for n in z['names']]; V,N,F,G,UV,W=z['V0'].astype(float),z['N0'].astype(float),z['F0'],z['G0'],z['UV0'],z['W0']; B=[str(b) for b in z['bones']]; M=z['M0']
    parts=[p for p in FLOOR if p in names]; f='Debtor_'+i[1]+'_Body_'; mask=cv2.imread(S+i+'_body_mask.png',-1); alb=cv2.imread(S+i+'_body_albedo.png',-1); H,Wd=mask.shape[:2]; print(i,'mask',mask.shape,'albedo',alb.shape)
    ids=np.unique(F[np.isin(G,[names.index(p) for p in parts])&(M==0)]); rest=ao(V,F,N,ids); O=[]
    for s in POSES:
        try: P,Q=posed(i,s)(V,N,W,B)
        except Exception as e: print('no pose',s,str(e)[:60]); continue
        O.append(ao(P,F,norm(Q),ids))
    O=np.array(O); goal=np.quantile(O,.75,axis=0); full=np.zeros(len(V)); full[ids]=goal; r0=np.zeros(len(V)); r0[ids]=rest
    # smooth over the cloth, points that lie on each other together
    ux,ix=np.unique(np.round(V*1e5).astype(np.int64),axis=0,return_inverse=True); ix=ix.reshape(-1); on=np.isin(G,[names.index(p) for p in parts])&(M==0); E=np.concatenate([F[on][:,[0,1]],F[on][:,[1,2]],F[on][:,[2,0]]]); E=ix[E]; E=np.concatenate([E,E[:,::-1]]); a=np.zeros(len(ux)); a[ix[ids]]=full[ids]
    for _ in range(3): s=np.zeros(len(ux)); k=np.zeros(len(ux)); np.add.at(s,E[:,0],a[E[:,1]]); np.add.at(k,E[:,0],1); a=np.where(k>0,.4*a+.6*s/np.maximum(k,1),a)
    full=a[ix]; fl=np.zeros(len(V)); 
    for p in parts: fl[np.unique(F[G==names.index(p)])]=FLOOR[p]
    goal=np.maximum(full,fl); add=np.maximum(goal-r0,0)
    q=np.nonzero(on)[0]; uv=UV[F[q]].astype(float).copy(); uv[...,0]*=Wd; uv[...,1]=(1-uv[...,1])*H; t,b=raster(uv/np.array([Wd,H]),Wd,H); cov=t>=0; y,x=np.nonzero(cov); fc=F[q[t[y,x]]]; bb=b[y,x].astype(float); I=lambda c: np.einsum('nk,nk->n',bb,c[fc])
    d=np.zeros((H,Wd)); d[y,x]=I(add); g=np.zeros((H,Wd)); g[y,x]=I(goal); P=np.einsum('nk,nkd->nd',bb,V[fc])
    # everything around the islands takes the value of the nearest texel, if that is cloth: the smaller levels of the picture need it
    allq=np.nonzero(M==0)[0]; uva=UV[F[allq]].astype(float).copy(); uva[...,0]*=Wd; uva[...,1]=(1-uva[...,1])*H; ta,_=raster(uva/np.array([Wd,H]),Wd,H); other=(ta>=0)&~cov; far,(iy,ixx)=distance_transform_edt(~((ta>=0)),return_indices=True); near=cov[iy,ixx]&~other&(far<40)
    # every piece of the cutting pattern for itself: beside a blue sleeve may lie a brown cuff
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    fj=F[q]; e=np.concatenate([fj[:,[0,1]],fj[:,[1,2]]]); _,lab=connected_components(coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),(len(V),len(V))),directed=False); piece=np.full((H,Wd),-1); piece[y,x]=lab[fj[t[y,x]][:,0]]; jk=G[q[t[y,x]]]==names.index('jacket'); isj=np.zeros((H,Wd),bool); isj[y,x]=jk
    X=V[F[q]]; ar=np.linalg.norm(np.cross(X[:,1]-X[:,0],X[:,2]-X[:,0]),axis=1).sum(); e1,e2=uv[:,1]-uv[:,0],uv[:,2]-uv[:,0]; ppm=np.sqrt(np.abs(e1[:,0]*e2[:,1]-e1[:,1]*e2[:,0]).sum()/ar)
    J=json.load(open((DH_WORK + '/people/rig/skeleton.json')))['people'][i]['head']; w=np.zeros((H,Wd)); zone=np.zeros((H,Wd)); sleeve=I(W[:,[k for k,n in enumerate(B) if n.split('Arm')[0] in('LeftUpper','RightUpper','LeftLower','RightLower')]].sum(1).astype(float))
    for sd in ('Left','Right'): c=np.array(J[sd+'UpperArm']); e=np.array(J[sd+'LowerArm']); u=np.clip(((P-c)@(e-c))/((e-c)@(e-c)),0,.45); D=np.linalg.norm(P-(c+u[:,None]*(e-c)+np.array([0,0,-.07])),axis=1); v=np.clip((.35-D)/.10,0,1); v=v*v*(3-2*v); D2=np.linalg.norm(P-(c+np.array([-.02 if sd=='Left' else .02,0,-.08])),axis=1); k=np.clip((.17-D2)/.07,0,1); k=k*k*(3-2*k); g_=np.clip((.15-D2)/.07,0,1); zone[y,x]=np.maximum(zone[y,x],g_*g_*(3-2*g_)*jk); w[y,x]=np.maximum(w[y,x],np.where(sleeve>.5,k,v)*jk)      # on the sleeve only the armpit itself: its folds at the elbow are always there
    old=mask[...,1].astype(float)/255; smo=mask[...,3].astype(float)/255; new=old.copy(); sm=smo.copy(); r=np.ones((H,Wd)); r[y,x]=I(r0); C=alb[...,:3].astype(np.float32)/255; lin=np.where(C<=.04045,C/12.92,((C+.055)/1.055)**2.4); L=np.log(lin+.004); lift=np.zeros((H,Wd,3),np.float32); done=0; step=lambda v: (lambda k: k*k*(3-2*k))(np.clip(v,0,1))
    for c in np.unique(piece[piece>=0]):
        yy,xx=np.nonzero(piece==c)
        if len(yy)<60: continue
        k=int(.2*ppm); bx=slice(max(yy.min()-k,0),yy.max()+k+1),slice(max(xx.min()-k,0),xx.max()+k+1); jt=(piece[bx]==c).astype(np.float32)
        def blur(a,sg,m=jt): R=int(sg*3)|1; a=a.astype(np.float32); m=m.astype(np.float32); mm=m if a.ndim==2 else m[...,None]; q1=cv2.GaussianBlur(a*mm,(R,R),sg); q2=np.maximum(cv2.GaussianBlur(m,(R,R),sg),1e-3); return q1/(q2 if a.ndim==2 else q2[...,None])
        o=old[bx]; low=blur(o,.012*ppm); fine=np.clip(o/np.maximum(low,.03),.55,1.08); go=blur(g[bx],.006*ppm); t1=step((go-low-.03)/.14); n1=np.maximum(o,np.minimum(go*fine,1)); n1=o+(n1-o)*t1
        deep=step((.22-blur(r[bx],.004*ppm))/.18)*t1; n1=n1*(1-.35*deep)+np.minimum(o,n1)*.0      # the very bottom of the crease stays the darkest place
        new[bx]=np.where(jt>0,np.maximum(n1,np.minimum(o,n1)),new[bx]); dull=np.maximum(step((.55-blur(r[bx],.008*ppm))/.35)*t1,zone[bx]); sm[bx]=np.where(jt>0,smo[bx]*(1-.95*dull),sm[bx])      # at a flat angle a smooth crease mirrors the sky: white specks. In the armpit the folds turn every way, so all of it is matt, 8 cm round, fading out to 15
        if w[yy,xx].max()<.02 or len(yy)<400 or not isj[yy,xx].any(): continue
        l=L[bx].astype(np.float32); done+=1; fi=blur(l,.006*ppm); wi=blur(l,.07*ppm)
        for _ in range(3): keep=((fi-wi).mean(2)>-.10)*jt; wi=np.where((cv2.GaussianBlur(keep.astype(np.float32),(int(.21*ppm)|1,)*2,.07*ppm)>.02)[...,None],blur(l,.07*ppm,keep),wi)      # what the cloth looks like beside its creases
        dip=-np.minimum(fi-wi+.05,0); m=dip.mean(2,keepdims=True); dip=np.clip(dip,.6*m,1.4*m); lift[bx]+=dip*.88*w[bx][...,None]*jt[...,None]
    m2=mask.copy(); m2[...,1]=np.where(near,(np.clip(new,0,1)[iy,ixx]*255+.5).astype(np.uint8),mask[...,1]); m2[...,3]=np.where(near,(np.clip(sm,0,1)[iy,ixx]*255+.5).astype(np.uint8),mask[...,3]); m2[...,1]=np.where(cov|~near|(far<40),m2[...,1],mask[...,1])
    was,now=old[y,x],m2[y,x,1]/255.; print('   occlusion of the cloth: below .35 before %.1f %%, now %.1f %%; median %.2f -> %.2f; smoothness changed on %.1f %%; metal and detail as before: %s'%(100*(was<.35).mean(),100*(now<.35).mean(),np.median(was),np.median(now),100*(np.abs(sm-smo)[y,x]>.02).mean(),bool((m2[...,[0,2]]==mask[...,[0,2]]).all())))
    print('   texels per metre %.0f; %d pieces near the armpits; creases lifted by up to %.2f (log), over 0.1 on %.1f %% of the coat'%(ppm,done,lift.max(),100*((lift.max(2)>.1)&isj).sum()/isj.sum()))
    lf=np.where(near[...,None],lift[iy,ixx],0); N2=np.exp(L+lf)-.004; N2=np.clip(N2,0,1); c2=np.where(N2<=.0031308,N2*12.92,1.055*N2**(1/2.4)-.055); a2=alb.copy(); ch=lf.max(2)>.004; a2[...,:3]=np.where(ch[...,None],(c2*255+.5).astype(np.uint8),alb[...,:3])
    cv2.imwrite(OUT+f+'Mask.png',m2,[cv2.IMWRITE_PNG_COMPRESSION,9]); cv2.imwrite(OUT+f+'Albedo.png',a2,[cv2.IMWRITE_PNG_COMPRESSION,9])
    s=700; cv2.imwrite(f'{DH_WORK}/people/look/occ{i[1]}.jpg',np.hstack([cv2.resize(cv2.cvtColor(k,cv2.COLOR_GRAY2BGR) if k.ndim==2 else k,(s,s),interpolation=cv2.INTER_AREA) for k in (mask[...,1],m2[...,1],alb[...,:3],a2[...,:3])]),[1,88])
