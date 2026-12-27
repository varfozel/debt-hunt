# Second pass of form on the finished mesh: wedge-shaped trunk, flat narrow hips, stronger lower legs; the head laid onto the second sculpt (head2.py, wrap.py). body3r.npz -> body3.npz
# vr / nr keep place and normal of every point BEFORE this pass: coat, landmarks, weights and textures are tuned there and are looked up through them. The bones do not move.
import os,sys,numpy as np, scipy.sparse as sp
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
import body as B_,mesh2,cw; from head import JM,JP,jawi,LIPU,LIPL,EYE; from groom import ss,un; from skel import UA,FA,TH,SH,MT,J,TP; from coat import coat_ref
JP=np.array(JP); jawo=lambda q:(q-JP)@JM.T+JP; LU=np.array(LIPU)[::-1]*1000; EY=np.array(EYE)*1000
tb=lambda x,X,Y:np.interp(x,X,Y)
def mikk(v,cn,uv,tri):       # tangents as Unity computes them (MikkTSpace): per corner, weighted by the angle, shared where place, normal, texture point and handedness agree
    T,U=tri[:,:,0],tri[:,:,1]; P=v[T].astype(float); W=uv[U].astype(float); e1,e2=P[:,1]-P[:,0],P[:,2]-P[:,0]; a,b=W[:,1]-W[:,0],W[:,2]-W[:,0]; det=a[:,0]*b[:,1]-a[:,1]*b[:,0]; s=np.where(det>=0,1.,-1.); t=un((e1*b[:,1:2]-e2*a[:,1:2])*s[:,None]); N=cn.astype(float)
    tc=un(t[:,None]-N*(t[:,None]*N).sum(2,keepdims=True)); ang=np.zeros(T.shape)
    for k in range(3): p=P[:,(k+1)%3]-P[:,k]; q=P[:,(k+2)%3]-P[:,k]; n=N[:,k]; p=un(p-n*(p*n).sum(1,keepdims=True)); q=un(q-n*(q*n).sum(1,keepdims=True)); ang[:,k]=np.arccos(np.clip((p*q).sum(1),-1,1))
    ang[np.abs(det)<1e-14]=0; key=np.c_[T.reshape(-1),U.reshape(-1),np.repeat(s>0,3),np.round(N.reshape(-1,3)*2000)].astype(np.int64); _,g=np.unique(key,axis=0,return_inverse=True); g=g.ravel(); o=np.zeros((g.max()+1,3)); np.add.at(o,g,(tc*ang[...,None]).reshape(-1,3)); o=un(o)[g].reshape(-1,3,3); bad=np.linalg.norm(o,axis=2)<.5; o=np.where(bad[...,None],tc,o); return np.concatenate([o,np.broadcast_to(s[:,None,None],(len(T),3,1))],2)
def body(v,q):
    """trunk as a wedge, flat narrow hips and buttocks, stronger lower legs. Everything is a smooth push away from (or towards) the axis of a part"""
    s=np.sign(v[:,0]); s[s==0]=1; P=v*np.c_[s,np.ones((len(v),2))]; x,y,z=P.T; hw=q['head']; T_,an=q['Tt'],q['ang']; O=np.zeros_like(P)
    TT=[0,1,1.5,2,2.5,3,3.5,4,4.5,5,5.5,6,6.5,7,7.5,8,8.5,9,10]
    TB=np.array([[0,0,.5,1.2,1.6,1.7,1.7,1.5,1.2,1.0,.8,.5,.5,.5,1.0,1.5,1.0,0,0],[0,0,1.6,3.2,4.0,4.4,4.4,4.0,3.2,2.6,2.0,1.5,1.2,1.0,1.0,1.0,1.0,0,0],[0,.2,1.6,5.0,7.6,8.6,8.4,6.0,4.4,3.4,1.8,1.0,.8,.8,1.5,2.4,2.0,0,0],[0,.5,1.6,3.2,4.8,5.6,5.6,5.2,4.6,3.6,2.6,2.0,1.5,1.2,1.5,1.6,1.0,0,0],[0,1.0,2.2,3.2,4.6,5.2,5.6,5.8,5.2,4.6,3.6,2.8,2.0,1.0,1.0,1.2,.8,0,0]])/100
    from scipy.interpolate import RegularGridInterpolator as R; a=R(([0,45,90,135,180],TT),TB)(np.c_[np.clip(an,0,180),np.clip(T_,0,10)])
    i=np.clip(T_.astype(int),0,len(TP)-2); A=np.c_[np.zeros(len(TP)),TP]; c=A[i]+(A[i+1]-A[i])*(T_-i)[:,None]; r=P-c; t=A[i+1]-A[i]; t=t/np.linalg.norm(t,axis=1,keepdims=True); r=r-t*(r*t).sum(1,keepdims=True); d=(P-UA.a)@(UA.b-UA.a)/((UA.b-UA.a)@(UA.b-UA.a)); ra=np.linalg.norm(P-UA.a-np.clip(d,0,1)[:,None]*(UA.b-UA.a),axis=1); w=(1-hw)*ss(.43,.29,x)*(1-ss(.140,.108,ra)*ss(1.73,1.62,z))*ss(1.02,1.16,z)*ss(-.36,-.27,y); O+=un(r)*(a*w)[:,None]
    leg=ss(.48,.42,x)*(1-hw)*(z<1.45); dx=tb(z,[.62,.68,.74,.80,.86,.92,.98,1.04,1.10,1.16,1.22,1.28,1.33],[0,-.4,-1.8,-3.8,-5.6,-7.2,-8.0,-8.0,-7.0,-5.2,-2.6,-.5,0])/100; xi=tb(z,[.70,.80,1.0,1.17,1.3],[.23,.215,.165,.120,.10]); O[:,0]+=dx*ss(0,1,(x-xi)/.17)*leg
    def limb(S,sg_): dd=S.b-S.a; t=((P-S.a)@dd)/(dd@dd); e=P-S.a-np.clip(t,0,1)[:,None]*dd; rr=np.linalg.norm(e,axis=1); an=np.degrees(np.arctan2(e@S.o,e@S.f))%360; return t,un(e),rr,an
    t,e,rr,an_=limb(TH,0); back=ss(95,150,an_)*ss(265,215,an_); O+=e*(-(.026*ss(-.35,-.05,t)*ss(.72,.40,t)*back+.010*ss(.42,.62,t)*ss(1.02,.86,t))*leg*(y>-.32)*ss(.24,.19,rr))[:,None]
    t,e,rr,an_=limb(SH,0); k=1+.35*ss(110,165,an_)*ss(250,200,an_); O+=e*(tb(t,[-.02,.10,.25,.40,.60,.80,1.0],[-.2,.2,1.2,1.6,1.4,1.1,.6])/100*k*leg*(z<.84)*ss(.17,.13,rr))[:,None]
    t,e,rr,an_=limb(MT,0); O+=e*(tb(t,[0,.2,.7,.9],[.5,.8,.6,0])/100*leg*(z<.52)*ss(.14,.10,rr))[:,None]
    O[:,0]*=s; return O
def main():
    g=dict(np.load(HERE+'data/body3r.npz')); keys={k:g.pop(k) for k in list(g) if k.startswith('key')}; ex={k:g.pop(k) for k in list(g) if k not in('v','n','uv','tri','tan','cn','tpart','tlabel','tbone')}; nv0=len(g['v'])
    # finer triangles on muzzle, lips, brow and round the eyes, where the new sculpt has its folds
    P=g['v'][g['tri'][:,:,0]].astype(float); el=np.linalg.norm(P-np.roll(P,1,1),axis=2).max(1); C=B_.w2h(P.mean(1))*1000; lb=g['tlabel'].astype(str); de=np.linalg.norm(np.c_[np.abs(C[:,0]),C[:,1:]]-EY,axis=1); zl=np.interp(C[:,1],LU[:,1],LU[:,2]); up_=(lb=='head')&(C[:,1]>138)&(C[:,2]>zl-9); mc=(lb=='head')&(C[:,1]>12)&(C[:,1]<=138)&(np.abs(C[:,2]-zl)<26)&(np.abs(C[:,0])>45); br=(lb=='head')&(de>17)&(de<50); ok=(up_|br|mc|np.char.startswith(lb,'ear'))&(el>.0066); g=mesh2.refine(g,ok,None); print('muzzle, lips, brow refined',int(ok.sum()),'->',len(g['tri']))
    v,n=g['v'].astype(float),g['n'].astype(float); T=g['tri'][:,:,0].astype(int); lab,part,bone=(g[k].astype(str) for k in('tlabel','tpart','tbone')); skin=np.isin(part,['skin','lid']); nv=len(v)
    def fnorm(p): f=np.cross(p[T[:,1]]-p[T[:,0]],p[T[:,2]]-p[T[:,0]]); N=np.zeros_like(p); [np.add.at(N,T[:,k],f) for k in range(3)]; return un(N)
    e=np.concatenate([T[skin][:,[0,1]],T[skin][:,[1,2]],T[skin][:,[2,0]]]); A=sp.coo_matrix((np.ones(len(e)*2),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),(nv,nv)).tocsr(); A.data[:]=1; A=sp.diags(1/np.maximum(np.asarray(A.sum(1)).ravel(),1))@A
    on=np.zeros(nv,bool); on[np.unique(T[skin])]=True; Nr=fnorm(v); q=coat_ref(v,Nr); O=body(v,q)*on[:,None]
    print('asked at the flank, cm',{t_:round(float(np.abs(O[(np.abs(q['Tt']-t_)<.12)&(np.abs(q['ang']-90)<12)&on&(np.abs(v[:,0])<.33)][:,0]).max()*100),1) for t_ in(1.5,2,2.5,3,3.5,4,4.5,5)})
    for _ in range(20): O=np.where(on[:,None],O*.5+(A@O)*.5,O)
    # share of the lower jaw: hard for teeth and mouth, soft over the cheek
    h=B_.w2h(v); a=np.degrees(np.arctan2(h[:,2]-JP[2],h[:,1]-JP[1])); far=ss(.045,.115,h[:,1]); m=ss(-6,-52,a)*(1-far)+ss(-26,-32,a)*far; m=np.where(h[:,1]<-.03,0,m); par=lambda x:np.unique(T[x]); mu,ml=np.char.startswith(lab,'mouthU'),np.char.startswith(lab,'mouthD'); m[par(ml)]=np.maximum(m[par(ml)],ss(.03,.08,h[par(ml),1])); m[par(mu)]=np.minimum(m[par(mu)],1-ss(.03,.08,h[par(mu),1])); m[par((bone=='Jaw')|(part=='tongue'))]=1; m[par((bone=='Head')&(part=='tooth'))]=0
    lids=np.zeros(nv,bool); lids[par(part=='lid')]=True; soft_=on&~lids
    for _ in range(3): m=np.where(soft_,m*.5+(A@m)*.5,m)
    dr=np.zeros(nv,bool); dr[par(part=='drool')]=True
    if dr.any():                      # a thread hangs from the upper to the lower jaw
        import scipy.sparse.csgraph as cg; E=np.concatenate([T[:,[0,1]],T[:,[1,2]]]); _,cl=cg.connected_components(sp.coo_matrix((np.ones(len(E)),(E[:,0],E[:,1])),(nv,nv)),False)
        for c in np.unique(cl[dr]): i=np.nonzero(cl==c)[0]; z=h[i,2]; m[i]=1-(z-z.min())/max(np.ptp(z),1e-6)
    from wrap import wrap; hn,wh=wrap(h,T,lab,part,bone,m,A,on,lids); hs=np.zeros(nv,bool); hs[par(np.isin(np.char.rstrip(lab,'0123456789LRUD'),['head','mouth','earin','earout','lid','tooth','tongue','drool']))]=True; x=v+O+(B_.h2w(hn)-v)*hs[:,None]; wh=wh*hs
    if 'key_blink_R' in keys:        # openings of the eyes 10 % smaller; the closing move shrinks by the same share
        pad=lambda z:np.concatenate([z,np.zeros((nv-len(z),3),z.dtype)]); keys={k:pad(z).astype(np.float32) for k,z in keys.items()}
        for s_ in 'RL': x=x+.13*keys['key_blink_'+s_]; keys['key_blink_'+s_]=keys['key_blink_'+s_]*.87; keys['key_squint_'+s_]=keys['key_squint_'+s_]*.87
    base=fnorm(x); near=hs.astype(float); wn=np.where(hs&~np.isin(np.arange(nv),par(np.isin(part,['tooth','tongue','drool']))),ss(-105,-75,h[:,1]*1000),0.)
    def turn(vec,i): a_,b_=Nr[i],base[i]; c_=(a_*b_).sum(-1,keepdims=True); k=np.cross(a_,b_); return vec*c_+np.cross(k,vec)+k*(k*vec).sum(-1,keepdims=True)/(1+np.maximum(c_,-.9))
    cn,tn=g['cn'].astype(float),g['tan'].astype(float); w_=wn[T][...,None]; cn2=un(un(turn(cn,T))*(1-w_)+base[T]*w_); g['cn']=cn2.astype(np.float32); tk=mikk(x,cn2,g['uv'],g['tri']); tr_=un(turn(tn[...,:3],T)); hd=(w_.max(1)>0)[...,None]; print('tangents: angle to the turned ones on the body, degrees p50/p95',np.percentile(np.degrees(np.arccos(np.clip((tk[...,:3]*tr_).sum(2)[~hd[:,0,0]],-1,1))),[50,95]).round(1)); g['tan']=np.where(hd,tk,np.concatenate([tr_,tn[...,3:]],2)).astype(np.float32); g['n']=un(un(turn(n,np.arange(nv)))*(1-wn[:,None])+base*wn[:,None]).astype(np.float32); d=np.linalg.norm(x-v,axis=1); print('moved, mm: trunk and legs %.0f, head %.0f'%(np.linalg.norm(O,axis=1).max()*1000,d[near>.5].max()*1000)); g['v']=x.astype(np.float32); np.savez(HERE+'data/body3.npz',**g,**keys,**ex,vr=v.astype(np.float32),nr=Nr.astype(np.float32),wh=np.maximum(wh,wn).astype(np.float32),mj=m.astype(np.float32))
if __name__=='__main__': main()
