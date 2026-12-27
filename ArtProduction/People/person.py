# mesh parts of every person: head, eyes, hands, hair; and what the first person arms use
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import os,subprocess,hashlib,numpy as np
import head, faces, geo, skel, body, paint
from handpaint import glove_leather, glove_knit, hand_skin
from geo import BVH, vnormals
from paint import rgb, mix, ss
from meshpart import MP, sampler, norm
from cards import cards, strands, braid, braidpaint
from scipy.spatial import cKDTree
DATA=(DH_WORK + '/people/data/')
def group(b,h,g): d,_=cKDTree(head.ref()['C'][b.z[g]]).query(h.C); return (d<1e-6)*1.
def lods(cid,mp,targets,keep=None,factor=4.):
    """coarser levels through Blender's collapse; weights and normals come from the fine mesh"""
    G=np.zeros(len(mp.V)) if keep is None else np.clip(keep,0,1); key=hashlib.md5(mp.V.tobytes()+mp.F.tobytes()+G.tobytes()+str((targets,factor)).encode()).hexdigest()[:10]; f=f'{DATA}{cid}_dec_{mp.name}.npz'; ok=os.path.exists(f) and str(np.load(f)['key'])==key
    if not ok:
        i=f[:-4]+'_in.npz'; q=f[:-4]+'_q.npz'; np.savez(i,V=mp.V,F=mp.F,UV=mp.UV,I=mp.I,G=G,targets=np.array(targets),factor=factor); r=subprocess.run(['C:/Program Files/Git/usr/bin/bash.exe',(DH_WORK + '/people/one.sh'),os.environ.get('BLENDER','blender'),'-b','--factory-startup','--python',(DH_WORK + '/people/dec.py'),'--',i,q],capture_output=True,text=True); assert os.path.exists(q),r.stdout[-800:]+r.stderr[-800:]; z=dict(np.load(q)); np.savez(f,key=key,**z); os.remove(i); os.remove(q)
    z=np.load(f); B=BVH(mp.V,mp.F); o=[]; lods.maps=[]
    for li in range(len(targets)): V=z[f'V{li}'].astype(float); F=z[f'F{li}']; t,w,_=B.near(V); g=lambda A,w=w,t=t: np.einsum('nk,nkd->nd',w,np.asarray(A,float).reshape(len(mp.V),-1)[mp.F[t]]); lods.maps.append(g); o.append((V,F,z[f'UV{li}'].astype(float),g(mp.W),norm(g(mp.N)),z[f'I{li}']))
    return o
def merge(name,L,W=None):
    """several card parts that use the same painted strips"""
    def cat(A):
        n=0; F=[]
        for a in A: F.append(a[1]+n); n+=len(a[0])
        return tuple(np.concatenate([a[k] for a in A]) if k!=1 else np.concatenate(F) for k in range(5))
    V,F,UV,Wt,N=cat([(m.V,m.F,m.UV,m.W,m.N) for m in L]); p=MP(name,V,F,UV,Wt,N=N,dens=L[0].dens); p.lods=[]
    for li in (0,1): V,F,UV,Wt,N=cat([m.lods[li][:5] for m in L]); p.lods.append((V,F,UV,Wt,N,np.zeros(len(F),int)))
    return p
def tuft(h,S,n,mask,D,L,w,sw,sl,ns,seed=0,segs=(3,2,1),frac=(1,.45,.2),rnd=.3,**k):
    """cards on a region of the skin. D(C,N)-> direction, L(C)-> length (m), w width; with coarser levels"""
    q=S(n,mask); rg=np.random.default_rng(seed); m=len(q['C']); d=D(q['C'],q['N']); l=L(q['C'])*(1-rnd*rg.random(m)); st=rg.integers(0,ns,m); ww=w*(.8+.4*rg.random(m)); W=q['g'](h.W); W=W/W.sum(1,keepdims=True); A=[cards('hair',q['P'],q['N'],d,l,ww,st,sw,sl,W,segs=segs[i],frac=frac[i],seed=seed,**k) for i in range(3)]; p=A[0]; p.lods=[(a.V,a.F,a.UV,a.W,a.N,a.I) for a in A[1:]]; return p
def fld(cid,k): z=np.load(f'{DATA}{cid}_f_{k}.npz'); return geo.SDF(z['a'],z['org'],z['h'])
cm=lambda C: (np.abs(C[...,0])*100,C[...,1]*100,C[...,2]*100)
# ---------------------------------------------------------------- hands
HANDS=dict(d1=dict(thick=.0024,smooth=16,paint=lambda: glove_leather(rgb(108,80,54),palm=rgb(64,48,35))),d2=dict(thick=.0018,smooth=5,limit=.55,paint=lambda: hand_skin('d2',.45,glove_knit(rgb(82,84,78),gauge=.0052,row=.0040,depth=.0009))),d3=dict(thick=0,smooth=0,paint=lambda: hand_skin('d3',.6)),d4=dict(thick=.0015,smooth=9,paint=lambda: glove_knit(rgb(98,45,42),gauge=.0045,row=.0035)),col=dict(thick=.0007,smooth=7,paint=lambda: glove_leather(rgb(46,39,35),thread=(.016,.014,.012),worn=.5,rough=.66,seam=.7,palm=rgb(36,31,28))))
def handpart(cid,b,T,dens,arms):
    H=HANDS[cid]; p=head.hands(b,thick=H['thick'],smooth=H['smooth'],limit=H.get('limit'),T=T,dens=dens); J=head.ref()['J']; k=[J['Left'+f+'Proximal'] for f in ('Index','Middle','Ring','Little')]; w=J['LeftHand']; B=head.ref(); Fl=p.F[p.left]; bv=BVH(p.C,Fl); up=body.unit(np.cross(k[1]-w,k[3]-k[0])); up=up if up[0]>0 else -up; backs=[]
    for i in range(3):
        a=(k[i]+k[i+1])/2; e=a*.35+(w+(k[i]-k[1])*.35)*.65; P=np.linspace(a,e,24)+up*.02; t,ww,_=bv.near(P); Q=np.einsum('nk,nkd->nd',ww,p.C[Fl[t]]); backs.append((Q[0],Q[-1]))
    nails=group(b,p,'G_fingernails')
    p.bake=p.left; q=p
    V,F,UV,W,N,I=lods(cid,MP('hands_a' if arms else 'hands0',p.V,p.F,p.UV,p.W,C=p.C,N=p.N),(6400 if arms else 2260,))[0]; g=lods.maps[0]; q=MP('hands',V,F,UV,W,C=g(p.C),N=N,dens=dens); q.fc=head.fingers(q.C); q.glove=g(p.glove)[:,0]; nails=g(nails)[:,0]; q.bake=q.C[F].mean(1)[:,0]>0
    if not arms: q.lods=lods(cid,q,(520,150))
    p=q
    if arms: p.W=arm_weights(b,p.V,p.W if p.W.shape[1]==len(skel.NAMES) else p.W[:,:len(skel.NAMES)],skel.NAMES)
    return p,dict(paint=H['paint'](),extra=dict(fc=p.fc,backs=backs,nails=nails,gl=p.glove))
# ---------------------------------------------------------------- hair
def headless(cid,h): return sampler(h.V,h.F,h.C,11)
def edge(front,back): return lambda C: np.interp(C[:,1]*100,[-14.8,3.5],[front,back])   # lower rim of a hat in canonical cm
def side_hair(cid,front,back,L,n,w=.019,sw=.020,sl=.066,ns=7,seed=3,lift=.10,drop=.3,curl=.18,low=151.0,out=0.,surf=None,centre=None,S=None,h=None,up=.35,**k):
    e=edge(front,back)
    def m(C): x,y,z=cm(C); return faces.scalpmask(C)*(z<e(C)+up)*(z>low)*((y>-2.6)|((z>156)&(y<-5.7)))*noears(C)
    def D(C,N): return np.stack([np.sign(C[:,0])*out,.40*(C[:,1]>-.03)+.08,-np.ones(len(C))],1)
    return tuft(h,S,n,m,D,lambda C: np.full(len(C),L),w,sw,sl,ns,seed=seed,lift=lift,drop=drop,curl=curl,centre=centre,surf=surf,dens=1.6,**k)
noears=lambda C: faces.noear(C)*1.
def hair_d1(b,h):
    S=headless('d1',h); sw,sl,ns=.020,.066,7; J=fld('d1','jacket'); c=b.J['Head']+[0,-.02,.0]; surf=lambda q: J.push(q,.0025,1)
    def L(C): x,y,z=cm(C); l=np.interp(z,[148,150,151.5,153.2,155,157],[.040,.054,.048,.033,.022,.014]); l=np.where((z>153.1)&(x<2.9),.028,l); return l*np.interp(x,[0,3,6,7.5],[1.08,1.,.74,.55])
    def D(C,N): x,y,z=cm(C); s=np.sign(C[:,0]); m=(z>153.1)&(x<2.9); return np.where(m[:,None],np.stack([s*(.25+x*.38),-.25+0*x,-.95+0*x],1),np.stack([-s*.05*x/4,-.12*np.clip(1-x/5,0,1),-1+0*x],1))
    low=lambda C: faces.beardmask(C,.75,shift=.75)*(.35+.65*(cm(C)[2]<153)); A=tuft(h,S,440,low,D,L,.0165,sw,sl,ns,seed=2,segs=(2,2,1),lift=.30,drop=1.0,curl=.26,centre=c,surf=surf,dens=1.7,rnd=.30)
    B=side_hair('d1',163.4,156.0,.024,120,w=.015,lift=.05,seed=3,surf=surf,centre=c,S=S,h=h,segs=(2,1,1)); return merge('hair',[A,B]),lambda sh,isl: strands(sh,isl,ns,sw,sl,faces.SKIN['d1']['hair'],seed=1,n=74,wid=.00026,wave=.0026,clump=.36,short=.66,rough=.76,pw=.75,root=.82,ragged=.28)
def hair_d2(b,h):
    """uncombed fringe and temples that show in the opening of the hood"""
    S=headless('d2',h); sw,sl,ns=.020,.080,7; J=fld('d2','boots'); c=b.J['Head']+[0,-.02,.0]; surf=lambda q: J.push(q,.002,2)
    fr=lambda C: faces.scalpmask(C)*(cm(C)[2]>161.5)*(cm(C)[1]<-3.5); d=lambda C,N: np.stack([.55+C[:,0]*4,-.55+0*C[:,0],-.35-6*np.abs(C[:,0])],1)
    A=tuft(h,S,210,fr,d,lambda C: np.interp(cm(C)[2],[161,164,168],[.048,.062,.074]),.021,sw,sl,ns,seed=2,lift=.34,drop=1.5,curl=.34,centre=c,surf=surf,dens=1.5)
    sd=lambda C: faces.scalpmask(C)*(cm(C)[2]<162.5)*(cm(C)[2]>155.5)*(cm(C)[1]<0)*noears(C); B=tuft(h,S,120,sd,lambda C,N: np.stack([np.sign(C[:,0])*.05,.18+0*C[:,0],-1+0*C[:,0]],1),lambda C: np.full(len(C),.038),.020,sw,sl,ns,seed=3,lift=.14,drop=.5,curl=.24,centre=c,surf=surf,dens=1.5)
    return merge('hair',[A,B]),lambda sh,isl: strands(sh,isl,ns,sw,sl,faces.SKIN['d2']['hair'],seed=4,n=62,wid=.00029,wave=.0024,clump=.55,short=.55,rough=.55,pw=.9)
def hair_d3(b,h):
    """greying bob that falls out from under the hat"""
    S=headless('d3',h); sw,sl,ns=.024,.170,7; J=fld('d3','jacket'); c=b.J['Head']+[0,-.02,.0]; surf=lambda q: J.push(q,.004,2); e=edge(164.6,157.6)
    def m(C): x,y,z=cm(C); return faces.scalpmask(C)*(z<e(C)+1.2)*(z>151.5)*noears(C)
    def D(C,N): x,y,z=cm(C); s=np.sign(C[:,0]); return np.stack([s*.10,np.where(y>-3,.10,.02),-1+0*x],1)
    L=lambda C: np.clip((cm(C)[2]-146.0)/100*1.06,.05,.165); A=tuft(h,S,250,m,D,L,.026,sw,sl,ns,seed=2,segs=(5,3,2),lift=.34,drop=1.5,curl=.12,centre=c,surf=surf,dens=1.,rnd=.12,spin=24)
    B=tuft(h,S,110,m,D,lambda C: L(C)*.92,.024,sw,sl,ns,seed=5,segs=(4,2,1),lift=.12,drop=1.2,curl=.08,centre=c,surf=surf,dens=1.,rnd=.1,spin=15); return merge('hair',[A,B]),lambda sh,isl: strands(sh,isl,ns,sw,sl,faces.SKIN['d3']['hair'],seed=6,n=60,wid=.00031,wave=.0032,clump=.42,short=.38,rough=.58,root=.6,pw=1.)
def at(h,C):
    from scipy.spatial import cKDTree
    i=cKDTree(h.C).query(np.asarray(C)/100)[1]; return h.V[i],h.N[i]
def hair_d4(b,h):
    """dark hair pulled back into a braid over the left shoulder, loose strands at the face"""
    S=headless('d4',h); sw,sl,ns=.018,.110,7; J=fld('d4','scarf'); H=fld('d4','boots'); c=b.J['Head']+[0,-.02,.0]; surf=lambda q: H.push(q,.0025,2); e=edge(164.0,156.6); root=np.array([.048,.028,1.535])
    def m(C): x,y,z=cm(C); return faces.scalpmask(C)*(z<e(C)+.6)*(z>151.0)*noears(C)
    A=tuft(h,S,190,m,lambda C,N: (root-C)-N*((root-C)*N).sum(1,keepdims=True),lambda C: np.clip(np.linalg.norm(root-C,axis=1)*.75,.03,.085),.020,sw,sl,ns,seed=2,lift=.05,drop=.10,curl=.08,centre=c,surf=surf,dens=1.3,spin=12)
    f=lambda C: faces.scalpmask(C)*(cm(C)[2]<163.5)*(cm(C)[2]>158.5)*(cm(C)[1]<-6.6); B=tuft(h,S,46,f,lambda C,N: np.stack([np.sign(C[:,0])*.25,-.10+0*C[:,0],-1+0*C[:,0]],1),lambda C: np.full(len(C),.105),.015,sw,sl,ns,seed=3,segs=(5,3,2),lift=.30,drop=1.2,curl=.16,centre=c,surf=lambda q: H.push(q,.004,2),dens=1.3,rnd=.35,spin=25)
    n=b.J['Neck']; u=b.J['UpperChest']; g=b.J['LeftUpperArm']; r,_=at(h,root*100); P=np.array([r+[0,0,.004],[.074,n[1]+.030,n[2]+.055],[.088,n[1]-.045,n[2]+.030],[.086,g[1]-.12,g[2]-.055],[.078,g[1]-.16,g[2]-.15],[.072,g[1]-.17,g[2]-.235]])
    from scipy.interpolate import CubicSpline; k=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; Q=CubicSpline(k,P)(np.linspace(0,k[-1],90)); Q[2:]=J.push(Q[2:],.013,20)
    for _ in range(30): Q[1:-1]=.5*Q[1:-1]+.25*(Q[:-2]+Q[2:]); Q[2:]=J.push(Q[2:],.013,2)
    N=J.grad(Q,.02); l=np.linspace(0,1,len(Q)); W=np.zeros((len(Q),b.W.shape[1])); X=skel.IX; W[:,X['Head']]=np.interp(l,[0,.18,.42,1],[1,.75,0,0]); W[:,X['Neck']]=np.interp(l,[0,.18,.42,.62],[0,.25,.45,0]); W[:,X['UpperChest']]=1-W.sum(1); br=braid('braid',Q,N,W); br.end=(Q[-1],Q[-1]-Q[-4],W[-1])
    d=norm(Q[-1]-Q[-4]); n0=24; rg=np.random.default_rng(8); C=[cards('hair',np.repeat(Q[-1:],n0,0)+rg.normal(size=(n0,3))*.0035-d*.012,norm(rg.normal(size=(n0,3))+N[-1]),np.repeat(d[None],n0,0),np.full(n0,.055)*(1-.3*rg.random(n0)),np.full(n0,.013),rg.integers(0,ns,n0),sw,sl,np.repeat(W[-1:],n0,0),segs=(3,2,1)[i],lift=.10,drop=.4,curl=.18,taper=.45,embed=0.,frac=(1,.5,.25)[i],seed=9,surf=lambda q: J.push(q,.004,1)) for i in range(3)]; T=C[0]; T.lods=[(a.V,a.F,a.UV,a.W,a.N,a.I) for a in C[1:]]
    col=faces.SKIN['d4']['hair']; return merge('hair',[A,B,T]),(lambda sh,isl: strands(sh,isl,ns,sw,sl,col,seed=7,n=54,wid=.00027,wave=.0022,clump=.5,short=.45,rough=.50,root=.6,pw=1.)),[(br,dict(paint=braidpaint(col)))]
def hair_col(b,h):
    S=headless('col',h); sw,sl,ns=.020,.046,7; J=fld('col','jacket'); c=b.J['Head']+[0,-.02,.0]; q=side_hair('col',163.2,157.0,.030,230,w=.014,sl=sl,seed=3,lift=.05,drop=.3,curl=.16,segs=(2,1,1),surf=lambda q: J.push(q,.0025,1),centre=c,S=S,h=h); return merge('hair',[q]),lambda sh,isl: strands(sh,isl,ns,sw,sl,faces.SKIN['col']['hair'],seed=8,n=58,wid=.00026,wave=.0014,clump=.35,short=.6,rough=.66,root=.85,pw=.8,ragged=.22)
HAIR=dict(d1=hair_d1,d2=hair_d2,d3=hair_d3,d4=hair_d4,col=hair_col)
BOOK=(.222,.300,.040)      # width, height, thickness of the ledger
def ledger(cid,b):
    """the book of debts: leather spine and corners, worn pages, two straps round it; hangs on the left hip"""
    z=np.load(f'{DATA}{cid}_ledger.npz'); w,h,t=BOOK; V=[];F=[];U=[];I=[];N=[]; n=[0]
    def quad(P,uv,k,nn=None):
        P=np.asarray(P,float); q=np.cross(P[1]-P[0],P[3]-P[0]); q=q/np.linalg.norm(q) if nn is None else None; V.append(P); N.append(np.tile(q,(4,1)) if nn is None else np.asarray(nn,float)); F.append(np.array([[0,1,2],[0,2,3]])+n[0]); U.append(np.asarray(uv,float)[[[0,1,2],[0,2,3]]]); I.append([k,k]); n[0]+=4
    def slab(x0,x1,y0,y1,z0,z1,k,c=.0012,sides='xXzZ',uy=0):
        """board: big face towards +y (or -y) with a small bevel, and its narrow sides"""
        for s_ in (1,-1):
            y=y1 if s_>0 else y0; a=[(x0+c,z0+c),(x1-c,z0+c),(x1-c,z1-c),(x0+c,z1-c)]; b_=[(x0,z0),(x1,z0),(x1,z1),(x0,z1)]; P=[(q[0],y,q[1]) for q in a]; uv=[(q[0]+(0 if s_>0 else .30),q[1]) for q in a]; o=[0,3,2,1] if s_>0 else [0,1,2,3]; quad([P[i] for i in o],[uv[i] for i in o],k)
            for i in range(4):
                j=(i+1)%4; E=[(a[i][0],y,a[i][1]),(a[j][0],y,a[j][1]),(b_[j][0],y-s_*c,b_[j][1]),(b_[i][0],y-s_*c,b_[i][1])]; e=[(q[0]+(0 if s_>0 else .30),q[1]) for q in (a[i],a[j],b_[j],b_[i])]; o=[0,1,2,3] if s_>0 else [3,2,1,0]; quad([E[m] for m in o],[e[m] for m in o],k)
        for i in range(4):
            j=(i+1)%4; q=[(x0,z0),(x1,z0),(x1,z1),(x0,z1)]; P=[(q[i][0],y0+c,q[i][1]),(q[j][0],y0+c,q[j][1]),(q[j][0],y1-c,q[j][1]),(q[i][0],y1-c,q[i][1])]; quad(P,[(P[m][0]*(1 if i%2==0 else 0)+P[m][1],P[m][2]*(1 if i%2 else 0)+P[m][1]*(0 if i%2 else 1)) for m in range(4)],k)
    T=.0034; r=t/2+.001; slab(-w/2,w/2,t-T,t,-h/2,h/2,0); slab(-w/2,w/2,0,T,-h/2,h/2,1)
    px0,px1,pz=-w/2+.006,w/2-.004,h/2-.005; y0,y1=T-.0003,t-T+.0003      # pages: top, bottom and front edge
    quad([(px0,y0,pz),(px0,y1,pz),(px1,y1,pz),(px1,y0,pz)],[(px0,y0),(px0,y1),(px1,y1),(px1,y0)],2); quad([(px0,y0,-pz),(px1,y0,-pz),(px1,y1,-pz),(px0,y1,-pz)],[(px0,y0+.05),(px1,y0+.05),(px1,y1+.05),(px0,y1+.05)],2); quad([(px1,y0,-pz),(px1,y0,pz),(px1,y1,pz),(px1,y1,-pz)],[(-pz,y0+.10),(pz,y0+.10),(pz,y1+.10),(-pz,y1+.10)],2)
    a=np.linspace(0,np.pi,7); X=-w/2-np.sin(a)*.010+.0008; Y=t/2-np.cos(a)*t/2; L=np.r_[0,np.cumsum(np.hypot(np.diff(X),np.diff(Y)))]
    for i in range(6):
        m=lambda j: np.array([-np.sin(a[j])*1.,-np.cos(a[j])*.6,0]); nn=[m(i),m(i+1),m(i+1),m(i)]; nn=[q/np.linalg.norm(q) for q in nn]; quad([(X[i],Y[i],-h/2),(X[i],Y[i],h/2),(X[i+1],Y[i+1],h/2),(X[i+1],Y[i+1],-h/2)],[(L[i],-h/2),(L[i],h/2),(L[i+1],h/2),(L[i+1],-h/2)],3,[nn[0],nn[0],nn[1],nn[1]])
    for x in (-.072,.072):  # straps round the book and the tongue that goes up to the sling
        for (ya,za),(yb,zb),l in (((t+.0022,-h/2-.002),(t+.0022,h/2+.002),0.),((t+.0022,h/2+.002),(t*.5,h/2+.012),.31),((t*.5,h/2+.012),(-.0015,h/2+.002),.33),((t+.0022,-h/2-.002),(-.0015,-h/2-.002),.36)):
            q=np.hypot(yb-ya,zb-za); P=[(x-.012,ya,za),(x-.012,yb,zb),(x+.012,yb,zb),(x+.012,ya,za)]; P=P if l<.35 else P[::-1]; uv=[(-.012,l),(-.012,l+q),(.012,l+q),(.012,l)]; uv=uv if l<.35 else uv[::-1]; quad(P,[(u+(.03 if x>0 else 0),v) for u,v in uv],4)
        for sg in (-1,1): quad([(x+sg*.012,t-.0004,-h/2),(x+sg*.012,t+.0022,-h/2),(x+sg*.012,t+.0022,h/2),(x+sg*.012,t-.0004,h/2)][::sg],[(x*.0+.06,-h/2),(.063,-h/2),(.063,h/2),(.06,h/2)][::sg],4)
    V,F,U,N=[np.concatenate(q) for q in (V,F,U,N)]; I=np.concatenate(I); f=lambda q: q[:,0:1]*z['x']+q[:,1:2]*z['y']+q[:,2:3]*z['z']; fn=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); bad=(fn*N[F].mean(1)).sum(1)<0; F[bad]=F[bad][:,[0,2,1]]; U[bad]=U[bad][:,[0,2,1]]
    g=f(fn/np.maximum(np.linalg.norm(fn,axis=1,keepdims=True),1e-12)); P=z['o']+f(V); G=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); s_=np.sign((G*f(fn)).sum()); F=F if s_>0 else F[:,[0,2,1]]; U=U if s_>0 else U[:,[0,2,1]]
    W=np.zeros((len(V),len(skel.NAMES))); W[:,skel.IX['Hips']]=1; p=MP('ledger',P,F,U,W,I=I,C=V,N=f(N),dens={0:1.,1:.35,2:.7,3:.9,4:.8}); k=np.isin(I,(0,1,2,3)); p.lods=[(P,F,U,W,p.N,I),(P,F[k],U[k],W,p.N,I[k])]; return p,dict(paint=ledger_paint)
def ledger_paint(c):
    import looks; w,h,t=BOOK; x,y,z=c.C[...,0],c.C[...,1],c.C[...,2]; k=c.key; n1=c.noise(30,4,.55,1); n2=c.noise(160,4,.55,2); rg=lambda *q: np.array([((v/255+.055)/1.055)**2.4 for v in q],np.float32); lea=rg(66,40,30)
    if k==2:
        l=c.noise(2600,2,.5,5,an=(.004,1.,1.)) if False else np.sin(y*2*np.pi/.0011+2.5*c.noise(70,3,.5,6)+1.6*c.noise(9,2,.5,7)); c.alb=rg(126,112,86)*(1+.16*l+.22*n1)[...,None]*np.ones_like(c.alb); c.h+=.00035*l+.0006*c.noise(45,3,.5,8); c.rough=np.full_like(c.u,.92); g=np.clip(.35+.9*n1,0,1); c.alb=mix(c.alb,rg(84,40,34)*np.ones_like(c.alb),g*.45); c.cav*=np.clip(.75+.25*l,.4,1)
    else:
        al,ro=looks.leather(c,lea,.8,rough=.52); c.alb,c.rough=al,ro
        if k in (0,1):
            q=c.fabric('rough_linen',.8,.6,scale=.7,colour=False); cl=rg(38,43,38)*q*(1+.2*n1)[...,None]; fx=w/2-np.abs(x); cor=(x>0)&((w/2-x)+(h/2-np.abs(z))<.052); sp=x<-w/2+.046; e=np.where(x>0,(w/2-x)+(h/2-np.abs(z))-.052,9.); e2=x-(-w/2+.046); on=~(cor|sp); c.alb=np.where(on[...,None],cl,c.alb); c.rough=np.where(on,.88,c.rough); c.h+=np.where(on,0,.0006); d=np.minimum(np.abs(e),np.abs(e2)); c.cav*=1-.55*np.exp(-(d/.0016)**2); c.h-=.0005*np.exp(-(np.abs(e2+.006)/.0009)**2)
            if k==0:    # paper label with ruled lines and a few written ones
                lx,lz=(x-.030)/.043,(z-.062)/.026; lab=np.maximum(np.abs(lx),np.abs(lz)); m=1-ss(.965,1.,lab+.03*n2); pa=rg(122,108,82)*(1+.18*n1+.08*n2)[...,None]; c.alb=mix(c.alb,pa,m); c.rough=mix(c.rough,.9,m); c.h+=.0003*m; c.cav*=1-.4*np.exp(-((lab-1)/.03)**2); ink=0
                for j,(z0,l0,l1) in enumerate(((.38,-.80,.55),(-.12,-.80,.75),(-.58,-.80,.1))):
                    f=np.sin(lx*58+3*np.sin(lx*17+j))*(.13+.10*np.sin(lx*9+j*2)); ink=np.maximum(ink,np.exp(-((lz-z0-f)/.045)**2)*(lx>l0)*(lx<l1)*(np.sin(lx*21+j*1.7)>-.82)); ink=np.maximum(ink,.35*np.exp(-((lz-z0+.20)/.018)**2)*(np.abs(lx)<.88))
                c.alb=mix(c.alb,rg(30,28,38)*np.ones_like(c.alb),np.clip(ink*m,0,1)*.85)
            ed=np.exp(-(np.minimum(w/2-np.abs(x),h/2-np.abs(z))/.0035)**2)*ss(-.3,.4,n1+.5*n2); c.alb=mix(c.alb,rg(122,96,70)*np.ones_like(c.alb),ed*.55); sc=np.exp(-((c.noise(14,3,.5,9))/.012)**2)*ss(.1,.5,c.noise(6,2,.5,10)); c.alb*=(1+.7*sc)[...,None]
        if k==3: b_=np.minimum.reduce([np.abs(z-q) for q in (-.105,-.045,.045,.105)]); c.h+=.0022*np.exp(-(b_/.0045)**2); c.cav*=1-.4*np.exp(-((b_-.008)/.003)**2); c.alb=mix(c.alb,rg(112,82,58)*np.ones_like(c.alb),np.exp(-(b_/.003)**2)*.35)
        if k==4: d=.012-np.abs(np.where(c.u>.015,c.u-.03,c.u)); th=c.stitch(d,c.v,.0025); c.alb=mix(c.alb,rg(120,92,62)*np.ones_like(c.alb),np.clip(th*.7,0,1)); v=c.v; bk=(np.abs(v+.06)<.016)&(np.abs(d)<.0125)&(c.u<.045); r_=np.maximum(np.abs(np.where(c.u>.015,c.u-.03,c.u))-.0095,np.abs(v+.06)-.013); m=(np.abs(r_)<.0022)*bk*1.; c.metal=np.maximum(c.metal,m); c.alb=mix(c.alb,np.array([.40,.34,.24],np.float32)*np.ones_like(c.alb),m); c.rough=mix(c.rough,.4,m); c.h+=.0018*m
    g=np.clip((1-c.ao)*.9+(1-c.cav)*.6+.25*n1,0,1)*.6; c.alb=mix(c.alb,np.array([.020,.015,.011],np.float32)*np.ones_like(c.alb),g*.7); c.rough=np.clip(c.rough,.3,.95)
ARMSHEET={}        # first person arms: width and height of the sheet, 2048 x 2048 when nothing is said
GLOVES={'d1','d2','d3','d4'}      # hands made by glove.py
def meshes(cid,b,arms=False):
    T=head.topo(b); o=[]
    if arms and cid in GLOVES: import glove,handkinds; return glove.parts(cid,b,T,dict(HANDS[cid],**handkinds.KINDS.get(cid,{})))
    p,l=handpart(cid,b,T,.62 if not arms else 1.,arms); o.append((p,l))
    if arms: return o
    h=head.headpart(b,T); fc=np.exp(-((np.abs(h.C[:,0])/.052)**4+((h.C[:,1]+.145)/.035)**4+((h.C[:,2]-1.565)/.055)**4)); L=lods(cid,h,(5600,2000,560),keep=fc,factor=3.); g=lods.maps[0]; q=MP('head',L[0][0],L[0][1],L[0][2],L[0][3],I=L[0][5],C=g(h.C),N=L[0][4],dens=h.dens); q.lods=L[1:]; o.append((q,dict(paint=faces.skin(cid,g(group(b,h,'G_lips')[:,None])[:,0],g(group(b,h,'G_ears')[:,None])[:,0]),hide=.013,extra=dict(lids=h.lids,lips=h.lips,samp=sampler(h.V,h.F,h.C,1)))))
    e=head.eyes(b); e.lods=[(lambda q: (q.V,q.F,q.UV,q.W,q.N,q.I))(head.eyes(b,10,(0,14,28,50,96))),None]; o.append((e,dict(paint=faces.EYES[cid] if cid in getattr(faces,'EYES',{}) else faces.eye(),lod=(1,1,0))))
    if cid=='col' and os.path.exists(f'{DATA}{cid}_ledger.npz'): o.append(ledger(cid,b))
    if cid in HAIR:
        q,raw,*more=HAIR[cid](b,h); o.append((q,dict(raw=raw,noao=1)))
        for z in (more[0] if more else ()): o.append(z)
    return o
def arm_weights(b,V,W,names,hand=True):
    """first person arms, as the game bends them: the forearm rolls as one piece (100 % LowerArm from 5 cm below the elbow to the wrist crease), blends of 5 cm at the elbow and 2.5 cm at the wrist"""
    X={n:i for i,n in enumerate(names)}; o=np.zeros_like(np.asarray(W,float)); J=b.J; st=lambda a,c,x: (lambda t: t*t*(3-2*t))(np.clip((x-a)/(c-a),0,1))
    for q,sg in (('Left',1),('Right',-1)):
        m=V[:,0]*sg>0; P=V[m]; E,H,S=[np.asarray(J[q+k],float) for k in ('LowerArm','Hand','UpperArm')]; lo=(H-E)/np.linalg.norm(H-E); up=(E-S)/np.linalg.norm(E-S); u=(lo+up)/np.linalg.norm(lo+up); a=st(-.05,.05,(P-E)@u); h=st(-.025,.025,(P-H)@lo)*(1 if hand else 0)
        k=[X[q+'Hand']]+[X[q+f+g] for f in skel.FING for g in skel.SEG]; w=np.asarray(W,float)[m][:,k]; w[:,0]+=1e-6; w/=w.sum(1,keepdims=True); r=np.zeros((len(P),len(names))); r[:,k]=w*(a*h)[:,None]; r[:,X[q+'UpperArm']]=1-a; r[:,X[q+'LowerArm']]+=a*(1-h); o[m]=r
    return o
def along(b,P):
    """metres below the elbow, for the arm on the side of the point"""
    o=np.zeros(len(P))
    for q,sg in (('Left',1),('Right',-1)): m=P[:,0]*sg>0; E,H,S=[np.asarray(b.J[q+k],float) for k in ('LowerArm','Hand','UpperArm')]; lo=(H-E)/np.linalg.norm(H-E); up=(E-S)/np.linalg.norm(E-S); t=(P[m]-E); o[m]=np.where(t@(lo+up)>0,t@lo,t@up)
    return o
def armlook(cid,L):
    """first person: only the sleeves and cuffs of the outer garment, cut off 21 cm above the elbow; the inside of an open cuff goes 3 cm deep"""
    o={}
    for n,l in L.items():
        if not l.get('arms'): continue
        cuff=n=='gcuff'; r=[q if q[6]>=.9 or q[1][0]!='S' else (*q[:6],.75,*q[7:]) for q in l.get('rims',())]
        o[n]=dict(l,only=l['arms']+(() if cuff else ('U',)),lod=(4 if cuff else 6,0,0),sheet='arms',keep=9.,open=-1.,rims=r,cut=.21,split=0 if cuff else 1,dens={'S':.95,'C':.95,'r':.8,'U':.42,'*':1.},weights=lambda b,p,W,names,c=cuff: arm_weights(b,p.Xw,W,names,c))
    return o
