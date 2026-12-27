# Thin guard-hair locks that start inside the layered coat and come out of it: mane, hackles, cheeks, elbows, haunches, tail. Also draws their texture.
import os,sys,time,ctypes,numpy as np
from scipy.spatial import cKDTree
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
from coat import coat; import groom; from groom import ss,un,volnorm
from skel import J
def texture(SZ=1024,V=8,seed=4,SS=3):        # V locks side by side, root at v=0. R coverage, G shade between hairs, B tone, A sideways slope
    L=ctypes.CDLL(HERE+'../apex/strand.dylib'); fp=lambda a:a.ctypes.data_as(ctypes.c_void_p); r=np.random.default_rng(seed); S2=SZ*2; w=S2/V; Q=[];R=[];T=[];K=26; s=np.linspace(0,1,K)[None]
    for k in range(V):
        n=[95,75,110,60,85,48,100,38][k%8]; sub=r.integers(4,8); cx=np.sort(r.uniform(-.27,.27,sub)); cl=r.uniform(.55,1.0,sub); cl[r.integers(sub)]=1.0; g=r.integers(0,sub,n); u0=cx[g]*1.05+r.normal(0,.075,n); fly=r.random(n)<.22; tip=cx[g]*.85+r.normal(0,.022,n)+np.where(fly,r.normal(0,.17,n),0); ln=cl[g]*r.uniform(.74,1.0,n)**.7*np.where(fly,r.uniform(.5,.95,n),1); ph=r.uniform(0,6.28,sub)[g][:,None]; am=r.uniform(.02,.06,sub)[g][:,None]
        x=u0[:,None]*(1-s)**1.1+tip[:,None]*(1-(1-s)**1.1)+am*np.sin(ph+s*3.4)*s+(np.sin(s*6+r.uniform(0,6.28,(n,1)))*r.normal(0,.010,(n,1)))*s; x=np.clip(x,-.46,.46); y=ln[:,None]*s*.985+.004; z=r.uniform(0,1,(n,1))*np.ones_like(s)*.7+s*.3; rad=(r.uniform(.70,1.15,n)*np.where(fly,.8,1))[:,None]*(1.05-.85*s**2)*(S2/2048)*1.25; tone=r.uniform(.70,1.30,n)*r.uniform(.88,1.12,sub)[g]
        Q.append(np.stack([(k+.5+x)*w,y*S2,z*60],2)); R.append(rad); T.append(tone)
    Q=np.ascontiguousarray(np.concatenate(Q),np.float32); R=np.ascontiguousarray(np.concatenate(R),np.float32); T=np.ascontiguousarray(np.concatenate(T),np.float32); z0=np.zeros(len(Q),np.float32); o=np.empty((S2,S2,9),np.float32); L.strands(fp(Q),fp(R),len(Q),K,fp(z0),fp(T),fp(z0),S2,S2,SS-1,ctypes.c_float(1/60.),fp(o)); f=lambda a:a.reshape(SZ,2,SZ,2).mean((1,3)); cov=o[...,0]; c=f(cov); wt=lambda a:np.where(c>1e-3,f(a*cov)/np.maximum(c,1e-3),0); sh=.55+.45*wt(np.clip(o[...,6],0,1)); tn=wt(o[...,3]); sl=wt(o[...,7]/np.maximum(np.abs(o[...,8]),.3))
    for a,d in((sh,.8),(tn,.9),(sl,0.)):           # carry the colour past the hair edge, so mip levels stay clean
        m=c>.05; import cw; i=np.where(m,0,-1).astype(np.int32); j=cw.flood(i); a[...]=np.where(m,a,a.ravel()[j])
    from PIL import Image; Image.fromarray((np.clip(np.stack([c,sh,tn*.5,sl*.5+.5],-1),0,1)*255+.5).astype(np.uint8)[::-1]).save(HERE+'tex/T_Coat_Lock.png',compress_level=4); Image.fromarray((np.clip(c*tn*sh*.8,0,1)*255).astype(np.uint8)).save(HERE+'../look/lock.jpg',quality=85); print('lock texture, covered %.2f'%(c>.5).mean())
class Surf:                # nearest point of the skin through a dense cloud
    def __init__(s,v,n,t,num=420000,seed=1): r=np.random.default_rng(seed); a,b,c=(v[t[:,i]] for i in range(3)); ar=np.linalg.norm(np.cross(b-a,c-a),axis=1); q=r.choice(len(t),num,p=ar/ar.sum()); r1,r2=np.sqrt(r.random(num)),r.random(num); w=np.c_[1-r1,r1*(1-r2),r1*r2][...,None]; s.P=(v[t[q]]*w).sum(1); s.N=un((n[t[q]]*w).sum(1)); s.f=q; s.w=w[...,0]; s.T=cKDTree(s.P); s.area=ar.sum()/2
    def near(s,x,ref=None): d,i=s.T.query(x,k=1); N=s.N[i]; h=((x-s.P[i])*N).sum(1); return x-N*h[:,None],N,h,i
def spec(q,P):             # per point: spacing, length, width, lift (deg) ; spacing 9 = none
    I=q; x,y,z=np.abs(P[:,0]),P[:,1],P[:,2]; n=len(P); K=I['K']; mane=I['mane']; hd=I['head']; hk=I['hack']; el=np.exp(-(np.linalg.norm(np.c_[x,y,z]-(J['elbow']+[.012,-.045,-.03]),axis=1)/.10)**2); ho=np.exp(-(np.linalg.norm(np.c_[x,y,z]-(J['hock']+[0,-.03,.07]),axis=1)/.09)**2); tail=(I['tail']>.5); h=I['h']; hy,hz=h[:,1],h[:,2]
    sp=np.full(n,.0168); L=np.clip(I['L']*.74,.052,.100); W=np.full(n,.0088); li=np.full(n,12.); fr=(1-hd)*ss(2.5,3.3,I['Tt'])*ss(5.4,4.5,I['Tt'])*ss(96,126,I['ang'])*(x<.30)*(z>1.05)*(~tail)*(x<.26); sp=sp*(1-fr)+.0112*fr; L=L*(1-fr)+.112*fr; W=W*(1-fr)+.0112*fr; li=li*(1-fr)+16*fr
    m=np.clip(mane,0,1); sp=sp*(1-m)+.0105*m; L=L*(1-m)+np.clip(I['L']*.72,.080,.170)*m; W=W*(1-m)+.0115*m; li=li*(1-m)+12*m; sp=sp*(1-.25*hk); L=L+.020*hk; li=li+13*hk
    sp=np.where(el>.25,.0125,sp); L=L+.045*el; li=li+9*el; sp=np.where(ho>.3,.0135,sp); L=L+.020*ho; li=li+7*ho; tu=np.clip((1.235-z)/1.02,0,1); tb=ss(.0,.40,tu)*ss(1.25,.75,tu); sp=np.where(tail,.0115,sp); L=np.where(tail,.090+.085*tb,L); W=np.where(tail,.0120,W); li=np.where(tail,11+13*tb,li)
    crown=hd*ss(.10,.02,hy)*ss(.045,.085,hz); sp=np.where(crown>.3,.0098,sp); L=np.where(hd>.5,np.where(crown>.3,.034+.055*ss(.05,-.10,hy),np.clip(I['L']*.7,.028,.12)),L); W=np.where(hd>.5,np.clip(L*.12,.0055,.012),W); li=np.where((crown>.3)&(hd>.5),13+9*ss(.05,-.08,hy),li)
    rf=hd*ss(.065,.02,hy)*ss(-.16,-.10,hy)*ss(.05,.075,np.abs(h[:,0]))*ss(.10,.05,hz); sp=np.where(rf>.3,.0095,sp); L=np.where(rf>.3,.060+.065*ss(.05,-.08,hy),L); W=np.where(rf>.3,.0095,W); li=np.where(rf>.3,16,li)
    e=I['rim']*(I['ear']>.05); lowr=ss(.205,.125,hz); sp=np.where(e>.35,.0056,sp); L=np.where(e>.35,.020+.034*lowr,L); W=np.where(e>.35,.0062,W); li=np.where(e>.35,12+8*lowr,li); inn=(I['ear']>.05)&(I['ei']>0)&(hz<.175); sp=np.where(inn,.0085,sp); L=np.where(inn,.050,L); W=np.where(inn,.0075,W); li=np.where(inn,24,li)                 # loose fringe on the edge of the ear, longer at its root
    ny=hy+.013*groom.patch(P,62.,.9)+.009*groom.patch(P,150.,2.6); fc=(hd>.5)&(I['ear']<.05)&(hy>.040)&(ny<.100); sp=np.where(fc,.0088,sp); L=np.where(fc,np.interp(ny,[.045,.100],[.036,.013]),L); W=np.where(fc,.0052,W); li=np.where(fc,11,li)
    ok=((K>.50)&(I['ear']<.45)&~((hd>.5)&(ny>.100)))|(e>.35)|inn; return np.where(ok,sp,9.),L*(.55+.45*ss(.45,.95,K)),W,li
def grow(v,n,t,o,seed=3,dens=1.0,say=print,wide=1.0,seg=(6,4,3)):
    t0=time.time(); r=np.random.default_rng(seed); S=Surf(v,n,t); num=90000; j=r.permutation(len(S.P))[:num]; P,N=S.P[j],S.N[j]; q=coat(P,N); sp,L,W,li=spec(q,q['Pr']); sp=sp/np.sqrt(dens); k=np.nonzero(sp<1)[0]; P,N,sp,L,W,li=P[k],N[k],sp[k],L[k],W[k],li[k]; q={a:b[k] for a,b in q.items()}; T=cKDTree(P); dead=np.zeros(len(P),bool); acc=[]; nb=T.query_ball_point(P,sp)
    for i in range(len(P)):
        if dead[i]: continue
        acc.append(i); dead[nb[i]]=True
    a=np.array(acc); P,N,sp,L,W,li=P[a],N[a],sp[a],L[a],W[a],li[a]; q={x:b[a] for x,b in q.items()}; m=len(P); L0=L.copy(); L=L*r.uniform(.70,1.22,m); W=W*r.uniform(.8,1.25,m)*wide; li=li+r.normal(0,3.0,m)+3.5*q['mane']*r.normal(0,1,m); b=cKDTree(o['p']); bi=b.query(P)[1]; uv1=o['uv1'][bi]; vid=r.integers(0,8,m); flip=r.random(m)<.5; rnd=r.random(m); import cw; nz=lambda f,o_:cw.noise(P,f,o_); tw=r.normal(0,.055,m)+.34*nz(19.,2.)+.16*nz(44.,5.); L=np.minimum(L*np.clip(1+.55*nz(14.,8.)+.25*nz(37.,3.),.55,1.35),.190); L=np.minimum(L,L0*np.where(q['head']>.4,1.12,1.45)); wa=.20*nz(23.,11.)+r.normal(0,.05,m); wp=3.0*nz(9.,4.); dep=np.clip(.5+.55*nz(52.,7.)+r.normal(0,.22,m),0,1)
    out=dict(v=[],t=[],uv0=[],uv1=[],vn=[],tg=[],c=[],src=[]); base=0; g=np.array((0,0,-1.)); tot=0
    for ns,sel in((seg[0],L>.125),(seg[1],(L>.075)&(L<=.125)),(seg[2],L<=.075)):
        z=np.nonzero(sel)[0]; c=len(z)
        if not c: continue
        p=P[z].copy(); nn=N[z].copy(); Tk=q['T'][z]; Ls=L[z][:,None]; st=Ls/ns; mn=q['mane'][z][:,None]; hk=q['hack'][z][:,None]; th=np.radians(li[z])[:,None]; x=p+nn*(Tk*.42)[:,None]; d=q['F'][z]; sd=np.cross(nn,d); d=un(d*np.cos(tw[z])[:,None]+sd*np.sin(tw[z])[:,None]); pd=None; X=[];D=[];M=[]
        for i in range(ns+1):
            e=i/ns
            if i>0:
                y=x+dr*st; s0,fn,h,ix=S.near(y); qf=coat(s0,fn); f=qf['F']; aw=tw[z]+wa[z]*np.sin(e*4.2+wp[z])*np.minimum(L[z]/.09,1.5); f=un(f*np.cos(aw)[:,None]+np.cross(fn,f)*np.sin(aw)[:,None]); hull=qf['T'][:,None]; rise=Ls*np.sin(th)*e*(1-.30*e)*(.55+.45*hk); tgt=np.where(e<.45,hull*(.42+.62*ss(0,.45,e)),hull*1.04)+rise*(.35+.65*dep[z][:,None])+.0010+.0035*dep[z][:,None]; tgt=np.maximum(tgt,h[:,None]*.55*(e>.3)); on=np.clip(1.25-h[:,None]/.05,.0,1)*(1-.75*hk*e); y=y+fn*(tgt-h[:,None])*on; y=y+g*st*.10*e*(1-hk)*(h[:,None]>hull*.9); nd=un(y-x)
                k0=.62 if i>1 else .35; nd=un(dr*k0+nd*(1-k0)); x=x+nd*st; d=f; nn=un(nn*.5+fn*.5); dr=nd; dn=un(d-dr*(d*dr).sum(1,keepdims=True)*0+0); dr=un(dr*.82+dn*.18*(1-hk))
            else: dr=un(d*np.cos(th*1.1)+nn*np.sin(th*1.1)); nd=dr
            X.append(x.copy()); D.append(nd.copy()); M.append(nn.copy())
        for i in range(ns+1):
            e=i/ns; tt=un(X[min(i+1,ns)]-X[max(i-1,0)]); w0=un(np.cross(tt,M[i])); hw=W[z][:,None]*.5*np.interp(e,[0,.25,.7,1],[.80,1.0,.95,.72]); vn=un(volnorm(X[i])*.58+M[i]*.42)
            for sg,u in((-1,.03),(1,.97)):
                uu=np.where(flip[z],1-u,u); out['v'].append((X[i]+w0*hw*sg).astype(np.float32)); out['uv0'].append(np.c_[(vid[z]+uu)/8,np.full(c,.002+.996*e)]); out['uv1'].append(uv1[z]); out['vn'].append(un(vn+w0*sg*.16)); out['tg'].append(tt); out['c'].append(np.c_[np.full(c,e),dep[z],mn[:,0],rnd[z]]); out['src'].append(S.f[S.T.query(P[z])[1]])
        ord_=(np.arange(2*(ns+1))[None]*c+np.arange(c)[:,None]); f=[]
        for i in range(ns): A,B,C_,D_=(ord_[:,2*i+k] for k in range(4)); f+=[np.c_[A,B,D_],np.c_[A,D_,C_]]
        out['t'].append(np.concatenate(f)+base); base+=2*(ns+1)*c
    R={k:np.concatenate(x) for k,x in out.items()}; R['root']=None; del R['root']; R={k:(x.astype(np.int32) if k in('t','src') else x.astype(np.float32)) for k,x in R.items()}; say('locks',m,'triangles',len(R['t']),'mean length %.0f mm width %.1f mm, %.1fs'%(L.mean()*1000,W.mean()*1000,time.time()-t0)); return R
if __name__=='__main__':
    texture() if '-t' in sys.argv or not os.path.exists(HERE+'tex/T_Coat_Lock.png') else 0; g=np.load(HERE+'data/body3.npz'); v,n=g['v'].astype(float),g['n'].astype(float); t=g['tri'][np.isin(g['tpart'],['skin','lid'])][:,:,0]; o=dict(np.load(HERE+'data/coat0.npz')); R=grow(v,n,t,o,dens=float(sys.argv[1]) if len(sys.argv)>1 else 1.0); np.savez(HERE+'data/locks0.npz',**R)
