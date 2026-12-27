# Form changes on the finished mesh (texture and baked detail stay): wolf forehead, clear stop, straight strong muzzle, brow shelf over the eye; more muscle on chest, neck, arms, thighs. body2.npz -> body3r.npz (form.py goes on from there)
import os,sys,numpy as np, scipy.sparse as sp
from scipy.ndimage import gaussian_filter as G, grey_dilation, map_coordinates
from scipy.interpolate import RegularGridInterpolator as RGI
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
import cw,body as B_; from head import JM as H_j,jawi; import mesh2; from groom import ss,un; from skel import UA,FA,TH,SH,J; from coat import coat_ref as coat
XS=np.array([0,12,24,36,48,60,72,85,100])/1000; c=None
PROF={-40:[c]*9,-20:[c]*9,0:[131,130,128,125,121,117,c,c,c],20:[128,127,125,121,117,112,c,c,c],40:[122,121,119,115,111,107,102,c,c],60:[116,115,113,110,107,104,100,96,c],80:[110,109,107,105,103,101,99,96,c],100:[103,102,101,99,98,96,93,88,c],120:[95,94,94,94,93,90,85,75,c],140:[86,86,86,84,81,74,c,c,c],160:[75,75,73,67,c,c,c,c,c],180:[63,62,59,53,44,c,c,c,c],200:[57,56,54,50,43,32,c,c,c],220:[53,52,51,47,40,27,c,c,c],240:[49,48,47,43,37,24,c,c,c],260:[45,44,43,39,32,c,c,c,c],280:[41,40,38,33,23,c,c,c,c],300:[36,35,32,c,c,c,c,c,c],320:[c]*9,340:[c]*9}
def head(v,T,lab,skin):
    h=B_.w2h(v); f=skin&~np.char.startswith(lab,'ear'); tr=cw.Tree(h[T[f]].astype(np.float32)); d=.003; xg=np.arange(-.102,.1021,d); yg=np.arange(-.045,.3451,d); X,Y=np.meshgrid(xg,yg,indexing='ij'); o=np.stack([X.ravel(),Y.ravel(),np.full(X.size,.30)],1); t,_=tr.rays(o,np.tile((0,0,-1.),(len(o),1)),0,.45); z=(.30-t).reshape(X.shape); z=np.where(z>-.02,z,-.02); top=grey_dilation(z,(3,3)); smooth=G(top,1.2)
    ys=np.array(sorted(PROF))/1000; tab=np.array([[np.nan if q is None else q/1000 for q in PROF[k]] for k in sorted(PROF)]); m=(~np.isnan(tab)).astype(float); q=np.stack([Y.ravel(),np.abs(X).ravel()],1); q[:,0]=np.clip(q[:,0],ys[0],ys[-1]); q[:,1]=np.clip(q[:,1],0,.1); near=tab.copy()
    for i in range(len(ys)):
        ok=~np.isnan(tab[i])
        if ok.any(): near[i]=np.interp(XS,XS[ok],tab[i][ok])
    ok=~np.isnan(near[:,0]); near=np.stack([np.interp(ys,ys[ok],near[ok,j]) for j in range(near.shape[1])],1); zt=RGI((ys,XS),near)(q).reshape(X.shape); M=G(RGI((ys,XS),m)(q).reshape(X.shape),1.5); M=np.clip(M,0,1); dz=G(M*(zt-smooth),1.8); at=lambda a:map_coordinates(a,[(h[:,0]-xg[0])/d,(h[:,1]-yg[0])/d],order=1,mode='nearest'); inside=(np.abs(h[:,0])<.10)&(h[:,1]>-.045)&(h[:,1]<.345); zt_,DZ,MM=at(smooth),at(dz),at(M); z0=np.interp(h[:,1],[.14,.185],[.072,-.002]); s=ss(0,1,(h[:,2]-z0)/np.maximum(zt_-.004-z0,.004)); D=np.zeros_like(h); D[:,2]=DZ*s*inside
    ax=np.abs(h[:,0]); D[:,2]-=.0045*np.exp(-(((ax-.054)/.022)**2+((h[:,1]-.132)/.020)**2+((h[:,2]-.081)/.011)**2)); w=MM*s*inside; return D*1.15@B_.HEADR.T,w
# half sections of the skull (x,z in mm) for y in mm: an arch with a frowning ridge over the eye instead of a flat slab with corners
SK={-15:None,0:[(0,130),(30,127),(56,118),(76,105),(91,88),(99,68)],20:[(0,127),(28,123),(53,113),(73,99),(89,81),(97,62)],40:[(0,121),(26,118),(50,108),(70,95),(85,79),(94,62)],70:[(0,112),(25,109),(47,102),(65,91),(79,77),(87,61)],90:[(0,104.5),(22,103),(43,98),(61,90),(75,80),(80.5,71),(80.5,62)],105:[(0,98.5),(20,98),(40,95),(58,89),(70,82),(76.5,75),(74.5,66),(72.5,60)],120:[(0,91),(18,91),(36,89),(52,85),(64,79.5),(70,73),(65,67.5),(61,65)],135:[(0,85.5),(16,85),(31,81),(43,74.5),(52,67.5),(51,62),(46.5,58)],150:[(0,79.5),(14,78),(26,72.5),(35,64.5),(41,57.5),(42.5,51)],165:[(0,72.5),(14,71),(26,65),(35,57),(41,49.5)],178:None}
def skull(v,T,lab,skin):
    h=B_.w2h(v)*1000; f=skin&~np.char.startswith(lab,'ear'); tr=cw.Tree(h[T[f]].astype(np.float32)); ZC=35.; ys=np.arange(-20,186,2.); th=np.radians(np.arange(-90,90.1,1.5)); Y,A_=np.meshgrid(ys,th,indexing='ij'); d=np.stack([np.sin(A_),0*A_,np.cos(A_)],-1).reshape(-1,3); o=np.stack([0*Y,Y,0*Y+ZC],-1).reshape(-1,3)+d*260; t,_=tr.rays(o,-d,0,259.); Rc=(260-t).reshape(Y.shape); Rc=np.where((Rc>5)&(Rc<200),Rc,np.nan)
    k=sorted(SK); real=[y for y in k if SK[y]]; tab=[]; end=[]
    for y in real:
        p=np.array(SK[y],float)-[0,ZC]; a=np.arctan2(p[:,0],p[:,1]); r=np.hypot(p[:,0],p[:,1]); n=400; q=np.concatenate([p[i]+(p[i+1]-p[i])*np.linspace(0,1,n)[:,None] for i in range(len(p)-1)]); aq,rq=np.arctan2(q[:,0],q[:,1]),np.hypot(q[:,0],q[:,1]); g=np.abs(th); row=np.array([rq[np.abs(aq-x)<.02].max() if (np.abs(aq-x)<.02).any() else np.nan for x in g]); row=np.where(np.isnan(row),np.interp(g,a[np.argsort(a)],r[np.argsort(a)]),row); tab.append(row); end.append(a.max())
    tab=np.array(tab); Rt=np.stack([np.interp(ys,real,tab[:,j]) for j in range(len(th))],1); en=np.interp(ys,real,end)[:,None]; w=ss(0,.16,en-np.abs(A_))*ss(-18,2,Y)*ss(177,163,Y); q=np.where(np.isnan(Rc),1,Rt/np.where(np.isnan(Rc),1,Rc)); q=1+(q-1)*w; q=G(np.clip(q,.6,1.4),(1.0,1.2)); at=lambda a:map_coordinates(a,[(h[:,1]+20)/2,(np.degrees(np.arctan2(h[:,0],h[:,2]-ZC))+90)/1.5],order=1,mode='nearest')
    r=np.hypot(h[:,0],h[:,2]-ZC); on=(h[:,1]>-19)&(h[:,1]<184)&(r<170)&(h[:,2]>ZC-1)&~np.isnan(at(np.nan_to_num(Rc,nan=0.))); out=ss(.72,.88,r/np.maximum(at(np.nan_to_num(Rc,nan=1e3)),1)); e=h.copy(); e[:,0]=np.abs(e[:,0]); de=np.linalg.norm((e-np.array((56,108.5,50.)))*[.92,1,1],axis=1); m=on*out*ss(20.5,27.5,de); f_=1+(at(q)-1)*m; D=np.zeros_like(h); D[:,0]=h[:,0]*(f_-1); D[:,2]=(h[:,2]-ZC)*(f_-1); return D/1000*1.15@B_.HEADR.T,m*np.clip(np.abs(at(w)),0,1)
def ears(v,T,lab):           # both ears get the clean cupped outline of a wolf's ear, a little shorter, with a rounded tip
    X=v.copy(); m=np.char.startswith(lab,'ear'); al_={}; b=np.array((.0856,-.0836,.1212)); ax=un(np.array((.337,-.543,.769))[None])[0]; e1=np.array((.758,-.329,-.563)); e1=un((e1-ax*(e1@ax))[None])[0]; e2=np.cross(ax,e1); e2=e2*np.sign(e2@np.array((.559,.773,.301))); L=.170; NL=.130; tw,Ww=np.array([0,.15,.3,.45,.6,.72,.82,.9,.95,.98,1.0]),np.array([49,52,51,46.5,39,30.5,22,14.5,9.5,6,2.0])/1000; fit=None
    for sd in(1,-1):
        i=np.unique(T[m]); i=i[v[i,0]*sd>0]; h=B_.w2h(v[i]); h[:,0]*=sd; c=h-b; al=(c@ax)/L; u,d=c@e1,c@e2; top=al.max(); g=np.linspace(0,top,26); lo=np.array([u[np.abs(al-a)<.045].min() if (np.abs(al-a)<.045).any() else np.nan for a in g]); hi=np.array([u[np.abs(al-a)<.045].max() if (np.abs(al-a)<.045).any() else np.nan for a in g]); ok=~np.isnan(lo); lo,hi=np.interp(g,g[ok],lo[ok]),np.interp(g,g[ok],hi[ok]); l_,h_=np.interp(al,g,lo),np.interp(al,g,hi); nu=np.clip((u-(l_+h_)/2)/np.maximum((h_-l_)/2,.003),-1.06,1.06); t=np.clip(al/top,-.4,1.)
        B=np.stack([np.ones_like(t),t,t*t,nu,nu*t,nu**2,nu**2*t,nu**2*t*t],1); k=al>.10; co=np.linalg.lstsq(B[k],d[k],rcond=None)[0]; res=np.clip(d-B@co,-.0045,.0045)
        if fit is None: fit=co
        W=np.interp(np.clip(t,0,1),tw,Ww); cen=.004*np.sin(np.pi*np.clip(t,0,1)); un_=np.sign(nu)*np.minimum(np.abs(nu),1.0); d2=B@fit+res*.8-.010*np.clip(t,0,1)**2; p=b+np.outer(np.where(t>0,t*NL,al*L),ax)+np.outer(un_*W+cen,e1)+np.outer(d2,e2); w=ss(.03,.22,al)[:,None]; q=h*(1-w)+p*w; q[:,0]*=sd; X[i]=B_.h2w(q); al_[sd]=(i,w[:,0])
    return X,al_
PAD=np.array([(0,28.5),(9,28.5),(17,26.5),(23.5,21.5),(27,13.5),(25.5,5),(19.5,-1.5),(12.5,-7.5),(6.5,-12.5),(0,-14.5)])/1000        # outline of the nose leather seen from the front (x,z)
def pad(x,z):                # signed distance to that outline, + inside; depth of the nostrils 0..1; the groove under the nose
    p=np.stack([np.abs(x),z],1); d=np.full(len(p),9.); ins=np.zeros(len(p),bool)
    for a,b in zip(PAD[:-1],PAD[1:]): e=b-a; t=np.clip(((p-a)@e)/(e@e),0,1); d=np.minimum(d,np.linalg.norm(p-a-t[:,None]*e,axis=1)); c=((a[1]>p[:,1])!=(b[1]>p[:,1])); ins^=c&(p[:,0]<a[0]+(p[:,1]-a[1])/((b[1]-a[1]) if b[1]!=a[1] else 1e-9)*(b[0]-a[0]))
    q=p*1000; r=np.hypot((q[:,0]-12.5)/5.6,(q[:,1]-9.5-.18*(q[:,0]-12.5))/4.9); hole=ss(1.15,.55,r); t=np.clip((q[:,0]-14)/11.5,0,1); sl=np.abs(q[:,1]-(7.5-5.2*t**1.3)); slit=ss(2.3,.7,sl)*ss(12.,15.,q[:,0])*ss(27.5,24.,q[:,0]); gr=ss(2.6,.5,q[:,0])*ss(17,9,q[:,1])*ss(-60,-46,q[:,1]); return np.where(ins,d,-d),np.maximum(hole,.62*slit),gr
def nose(v,T,lab,skin):      # flat, wide, wet nose with comma nostrils instead of a ball; slimmer muzzle
    h=B_.w2h(v); on=(h[:,1]>.283)&(h[:,1]<.37)&(np.abs(h[:,0])<.07)&(h[:,2]>-.062)&(h[:,2]<.06); s,ho,gr=pad(h[:,0],h[:,2]); D=np.zeros_like(h); f=ss(.300,.316,h[:,1])*on; fr=.3365-.0009*np.clip((.012-h[:,2])/.01,-2,3)**2-6.0*h[:,0]**2; flat=np.minimum(fr-h[:,1],0)*ss(-.004,.004,s)*f; D[:,1]+=flat*.75
    rim=.0026*ss(-.0008,.0022,s)-.0016*np.exp(-((s+.0022)/.0016)**2); n=un(np.stack([h[:,0]*.9,np.full(len(h),.030),(h[:,2]-.008)*.55],1)); D+=n*(rim*f)[:,None]; D+=np.array((0,-1.,.10))*((ho*.0095*ss(-.001,.003,s)+gr*.0024)*f)[:,None]; return D@B_.HEADR.T*1.0,f
def slim(v,T,tb):            # muzzle and lower jaw 12 % narrower towards the front, teeth and tongue go along
    h=B_.w2h(v); jaw=np.zeros(len(v),bool); jaw[np.unique(T[np.isin(tb,['Jaw','Tongue'])])]=True; y=np.where(jaw,jawi(h)[:,1],h[:,1]); k=1-.12*ss(.135,.200,y); D=np.zeros_like(h); D[:,0]=h[:,0]*(k-1)*(h[:,1]>.10); return D@B_.HEADR.T*1.0
def mass(v,n,A):
    s=np.sign(v[:,0]); s[s==0]=1; P=v*np.c_[s,np.ones((len(v),2))]; q=coat(v,n); T,ang=q['Tt'],q['ang']; m=un(n)
    for _ in range(14): m=un(m*.4+(A@m)*.6)
    def sg(S): d=S.b-S.a; t=((P-S.a)@d)/(d@d); r=np.linalg.norm(P-S.a-np.clip(t,0,1)[:,None]*d,axis=1); return r,t
    x=np.abs(v[:,0]); hw=1-q['head']; tr=hw*ss(.43,.33,x)*(v[:,2]>1.05); a=np.zeros(len(v)); a+=tr*(.013*ss(4.2,5.4,T)*ss(8.2,6.9,T)*ss(45,95,ang)*ss(178,140,ang)+.015*ss(5.0,6.4,T)*ss(9.0,7.8,T)*ss(95,55,ang)+.006*ss(3.2,4.6,T)*ss(70,40,ang))
    r,t=sg(UA); w=np.exp(-(r/.15)**4)*hw*(x>.28); a=np.maximum(a,w*(.014*ss(.45,-.05,t)+.008*ss(-.05,.25,t)*ss(1.05,.8,t))); r,t=sg(FA); w=np.exp(-(r/.12)**4)*(x>.45); a=np.maximum(a,w*.011*ss(-.08,.18,t)*ss(.98,.55,t)); r,t=sg(TH); w=np.exp(-(r/.19)**4)*(v[:,2]<1.25)*(x<.45)*(v[:,1]>-.30); a=np.maximum(a,w*.014*ss(-.12,.12,t)*ss(1.0,.62,t)); r,t=sg(SH); w=np.exp(-(r/.13)**4)*(v[:,2]<.95)*(x<.45); a=np.maximum(a,w*.007*ss(.0,.2,t)*ss(.95,.5,t))
    for _ in range(8): a=a*.5+(A@a)*.5
    return m*a[:,None],a
def main():
    g=dict(np.load(HERE+'data/body2.npz')); keys={k:g.pop(k) for k in list(g) if k.startswith('key')}; ex={k:g.pop(k) for k in list(g) if k not in('v','n','uv','tri','tan','cn','tpart','tlabel','tbone','tre')}; print({k:np.shape(z) for k,z in {**keys,**ex}.items()}); nv0=len(g['v'])
    for k_ in range(2):          # finer mesh on the nose
        C=B_.w2h(g['v'][g['tri'][:,:,0]].astype(float).mean(1)); e_=g['v'][g['tri'][:,:,0]]; el=np.linalg.norm(e_-np.roll(e_,1,1),axis=2).max(1); m_=(C[:,1]>.302-.004*k_)&(np.abs(C[:,0])<.036)&(C[:,2]>-.030)&(C[:,2]<.042)&(g['tpart']=='skin')&(el>.0028); g.pop('tre',None); g=mesh2.refine(g,m_,None); print('nose refined',int(m_.sum()),'->',len(g['tri']))
    v,n=g['v'].astype(float),g['n'].astype(float); T=g['tri'][:,:,0].astype(int); lab=g['tlabel'].astype(str); skin=np.isin(g['tpart'],['skin','lid']); e=np.concatenate([T[skin][:,[0,1]],T[skin][:,[1,2]],T[skin][:,[2,0]]]); A=sp.coo_matrix((np.ones(len(e)*2),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),(len(v),len(v))).tocsr(); A.data[:]=1; A=sp.diags(1/np.maximum(np.asarray(A.sum(1)).ravel(),1))@A
    on=np.zeros(len(v),bool); on[np.unique(T[skin])]=True; D,w=head(v,T,lab,skin); x=v+D*on[:,None]; D2,w2=skull(x,T,lab,skin); x=x+D2*on[:,None]; D=D+D2; w=np.maximum(w,w2*.9); w=np.clip(w,0,1)*on; lid=np.zeros(len(v),bool); lid[np.unique(T[np.char.startswith(lab,'lid')])]=True; w[lid]=0
    for _ in range(10): x=x+((A@x)-x)*(w*.5)[:,None]; x=x-((A@x)-x)*(w*.20)[:,None]         # rounds off what is left of the steps
    br=B_.w2h(x)*1000; br[:,0]=np.abs(br[:,0]); de=np.linalg.norm(br-np.array((56,108.5,50.)),axis=1); bw=ss(21,28,de)*ss(62,40,de)*ss(54,62,br[:,2])*ss(80,96,br[:,1])*on
    for _ in range(16): x=x+((A@x)-x)*(bw*.55)[:,None]; x=x-((A@x)-x)*(bw*.30)[:,None]          # brow edge: a rounded ridge, no thin lip
    mz=B_.w2h(x)*1000; mw=ss(128,146,mz[:,1])*ss(306,292,mz[:,1])*ss(12,30,mz[:,2])*ss(24,30,np.linalg.norm(np.c_[np.abs(mz[:,0]),mz[:,1:]]-[56,108.5,50],axis=1))*on
    for _ in range(26): x=x+((A@x)-x)*(mw*.6)[:,None]                          # the old wrinkles lay over each other after flattening: iron them out, then set the profile again
    Dh,_=head(x,T,lab,skin); x=x+Dh*(mw*on)[:,None]
    for _ in range(4): x=x+((A@x)-x)*(mw*.4)[:,None]
    x=x+slim(x,T,g['tbone'].astype(str))*1.0; Dn,nf=nose(x,T,lab,skin); x=x+Dn*on[:,None]
    for _ in range(3): x=x+((A@x)-x)*(nf*on*.45)[:,None]
    x,ea=ears(x,T,lab); ew=np.zeros(len(v)); [ew.__setitem__(i_,w_*.6) for i_,w_ in ea.values()]
    for _ in range(6): x=x+((A@x)-x)*(ew*.5)[:,None]; x=x-((A@x)-x)*(ew*.42)[:,None]
    M,a=mass(v,n,A); x=x+M*on[:,None]; mv=np.linalg.norm(x-v,axis=1); fn=np.cross(x[T[:,1]]-x[T[:,0]],x[T[:,2]]-x[T[:,0]]); N=np.zeros_like(x); [np.add.at(N,T[:,k],fn) for k in range(3)]; N=un(N); fo=np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]]); No=np.zeros_like(x); [np.add.at(No,T[:,k],fo) for k in range(3)]; No=un(No)
    # teeth of a real animal: uneven length and lean; fewer and thinner threads of spittle
    import scipy.sparse.csgraph as cg; pt=g['tpart'].astype(str); E=np.concatenate([T[:,[0,1]],T[:,[1,2]]]); _,cl=cg.connected_components(sp.coo_matrix((np.ones(len(E)),(E[:,0],E[:,1])),(len(v),len(v))),False); r=np.random.default_rng(21); drop=np.zeros(len(T),bool); h=B_.w2h(x); jaw=g['tbone'].astype(str)
    for c_ in np.unique(cl[T[pt=='tooth']]):
        q=np.nonzero(cl==c_)[0]; p=h[q]; up=jaw[pt=='tooth'][np.isin(T[pt=='tooth'][:,0],q)][0]=='Head'; ax_=np.array((0,0,1.)) if up else H_j@np.array((0,0,-1.)); t=p@ax_; root=p[t>np.percentile(t,72)].mean(0); L_=np.ptp(t); big=L_>.030; f=r.uniform(.94,1.06) if big else r.uniform(.70,1.22); tilt=np.radians(r.normal(0,3 if big else 7,2)); d=p-root; d=d+np.outer(d@ax_,ax_)*(f-1); d[:,0]+=-(d@ax_)*np.tan(tilt[0]); d[:,1]+=-(d@ax_)*np.tan(tilt[1]); x[q]=B_.h2w(root+d)
    dr=[np.nonzero(cl==c_)[0] for c_ in np.unique(cl[T[pt=='drool']])]; dr.sort(key=lambda q:-np.ptp(x[q],axis=0).max())
    for k_,q in enumerate(dr):
        if k_ in(1,3,4,6): drop|=np.isin(T[:,0],q); continue
        p=x[q]; ax_=np.linalg.svd(p-p.mean(0),full_matrices=False)[2][0]; t=p@ax_; cen=np.array([p[np.abs(t-a)<.0035].mean(0) for a in t]); x[q]=cen+(p-cen)*.42
    # carry every normal and tangent by the turn between the old and the new smooth surface
    def turn(vec,i): a_,b_=No[i],N[i]; c_=(a_*b_).sum(-1,keepdims=True); k=np.cross(a_,b_); return vec*c_+np.cross(k,vec)+k*(k*vec).sum(-1,keepdims=True)/(1+np.maximum(c_,-.9))
    on_=(mv>1e-6)&on; keep=~drop; g['n']=np.where(on_[:,None],un(turn(n,np.arange(len(v)))),n).astype(np.float32); cn=g['cn'].astype(float); tn=g['tan'].astype(float); k=on_[T]; g['cn']=np.where(k[...,None],un(turn(cn,T)),cn).astype(np.float32); g['tan']=np.concatenate([np.where(k[...,None],un(turn(tn[...,:3],T)),tn[...,:3]),tn[...,3:]],2).astype(np.float32); g['v']=x.astype(np.float32); g={k_:(z[keep] if k_ in('tri','cn','tan','tpart','tlabel','tbone') else z) for k_,z in g.items()}; pad3=lambda z:np.concatenate([z,np.zeros((len(x)-len(z),3),np.float32)]); np.savez(HERE+'data/body3r.npz',**g,**{k_:pad3(z) for k_,z in keys.items()},**ex); print('moved: head max %.1f mm, muscle max %.1f mm'%(np.linalg.norm(D,axis=1).max()*1000,a.max()*1000))
if __name__=='__main__': main()
