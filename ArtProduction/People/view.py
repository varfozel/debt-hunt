"""view.py ID[_arms] OUT.jpg [res=WxH] [lod=0] [aa=2] [fov=27] [tex=1] [crop=..] view=MODE,az,el,cx,cy,cz,dist[,H px] ...
   own ray caster on the CPU with the shading of URP Lit, so pictures need neither Blender nor the graphics card
   MODE day | cold (low sun, blue sky) | torch (night, flashlight next to the eye) | hand (the lamp of the game with its dimming) | night | clay ; game=1: pixels as on a 1080 line screen with 60 degrees"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import sys,os,time; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people')]
import numpy as np, cv2, geo
from geo import BVH, fbm
from atlas import mikk
def norm(v): return v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
D=(DH_WORK + '/people/data/'); T=(DH_WORK + '/people/tex/')
class Tex:
    def __init__(s,f,srgb,alpha=False):
        a=cv2.imread(f,cv2.IMREAD_UNCHANGED); assert a is not None,f; a=a[::-1].astype(np.float32)/255; a=a[...,[2,1,0,3]] if a.shape[2]==4 else a[...,::-1]
        if srgb: c=a[...,:3]; a=np.dstack([np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)]+([a[...,3:]] if a.shape[2]==4 else []))
        s.m=[a.astype(np.float32)]
        while min(s.m[-1].shape[:2])>4: s.m.append(cv2.resize(s.m[-1],None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA))
    def at(s,uv,lod):
        lod=np.clip(lod,0,len(s.m)-1.001); i=lod.astype(int); f=(lod-i)[:,None]; o=np.zeros((len(uv),s.m[0].shape[2]),np.float32)
        for k in np.unique(np.r_[i,i+1]):
            w=np.where(i==k,1-f[:,0],0)+np.where(i+1==k,f[:,0],0); q=w>0
            if not q.any() or k>=len(s.m): continue
            a=s.m[k]; H,W=a.shape[:2]; x=(uv[q,0]%1)*W-.5; y=(uv[q,1]%1)*H-.5; x0=np.floor(x).astype(int); y0=np.floor(y).astype(int); fx=(x-x0)[:,None]; fy=(y-y0)[:,None]; g=lambda j,l: a[(y0+j)%H,(x0+l)%W]; o[q]+=((g(0,0)*(1-fx)+g(0,1)*fx)*(1-fy)+(g(1,0)*(1-fx)+g(1,1)*fx)*fy)*w[q][:,None]
        return o
class Scene:
    def __init__(s,cid,lod=0,arms=False,clay=False,pose=None,at=(0,0,0),turn=0.):
        z=np.load(f'{D}{cid}_{"arms" if arms else "game"}.npz'); g=lambda k: z[k+str(lod)]; s.V,s.N,s.UV,s.F,s.M=g('V').astype(float),g('N').astype(float),g('UV').astype(float),g('F'),g('M')
        if pose is not None: s.V,s.N=pose(s.V,s.N,g('W'),[str(b) for b in z['bones']])
        c,q=np.cos(np.radians(turn)),np.sin(np.radians(turn)); R=np.array([[c,-q,0],[q,c,0],[0,0,1.]]); s.V=s.V@R.T+np.asarray(at,float); s.N=s.N@R.T
        s.T,s.sg=mikk(s.V,s.F,norm(s.N),s.UV[s.F]); s.b=BVH(s.V,s.F); s.fn=norm(np.cross(s.V[s.F[:,1]]-s.V[s.F[:,0]],s.V[s.F[:,2]]-s.V[s.F[:,0]])); s.clay=clay; nm=['arms'] if arms else ['body','head']; s.tx=[[Tex(f'{T}{cid}_{n}_albedo.png',True),Tex(f'{T}{cid}_{n}_normal.png',False),Tex(f'{T}{cid}_{n}_mask.png',False)] for n in nm]; s.cull=[True] if arms else [True,False]
        e=s.V[s.F]; a=np.linalg.norm(np.cross(e[:,1]-e[:,0],e[:,2]-e[:,0]),axis=1); u=s.UV[s.F]; d1,d2=u[:,1]-u[:,0],u[:,2]-u[:,0]; b=np.abs(d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0]); s.dens=np.sqrt(np.maximum(b,1e-14)/np.maximum(a,1e-12))     # uv per metre
    def cast(s,O,Dr,tmax=1e3,layers=14,any_=False,px=0.):
        """first hit that is neither culled nor cut out by alpha"""
        n=len(O); t=np.full(n,np.inf); tri=np.full(n,-1); ba=np.zeros((n,3)); act=np.arange(n); t0=np.zeros(n)
        for _ in range(layers):
            if not len(act): break
            tt,i,b=s.b.ray(O[act]+Dr[act]*t0[act][:,None],Dr[act],1e-5,1e3); ok=(i>=0)&(tt+t0[act]<(tmax if np.isscalar(tmax) else tmax[act])); act,tt,i,b=act[ok],tt[ok],i[ok],b[ok]
            if not len(act): break
            m=s.M[i]; back=(s.fn[i]*Dr[act]).sum(1)>0; thru=back&np.array(s.cull)[m] if not any_ else np.zeros(len(act),bool)
            for k in range(len(s.tx)):
                if s.cull[k] or s.clay and False: continue
                q=np.nonzero(m==k)[0]
                if len(q): uv=np.einsum('nk,nkd->nd',b[q],s.UV[s.F[i[q]]]); a=s.tx[k][0].at(uv,np.zeros(len(q)))[:,3] if s.tx[k][0].m[0].shape[2]==4 else np.ones(len(q)); thru[q]|=a<.5
            h=~thru; j=act[h]; t[j]=tt[h]+t0[j]; tri[j]=i[h]; ba[j]=b[h]; t0[act]+=tt+2e-5; act=act[thru]
        return t,tri,ba
def brdf(alb,metal,rough,N,V,L):
    """URP: Lambert and the GGX approximation of the direct light"""
    H=norm(V+L); nl=np.clip((N*L).sum(1),0,1); nh=np.clip((N*H).sum(1),0,1); lh=np.clip((L*H).sum(1),0,1); r=np.maximum(rough**2,.0078); r2=r*r; d=nh*nh*(r2-1)+1.00001; sp=r2/(d*d*np.maximum(.1,lh*lh)*(r*4+2)); f0=.04*(1-metal)[:,None]+alb*metal[:,None]; return (alb*(.96*(1-metal))[:,None]+f0*np.minimum(sp,100)[:,None])*nl[:,None]
def ground(P,lod):
    n=fbm(P.astype(np.float32),.9,5,.55,3); m=fbm(P.astype(np.float32),11,4,.55,4); k=fbm(P.astype(np.float32),60,2,.5,5)*(lod<.02); c=np.array([.060,.050,.036])*(1+.35*n+.45*m+.35*k)[:,None]; g=np.clip(.5+1.6*n+.6*m,0,1)[:,None]; c=c*(1-g*.6)+np.array([.040,.052,.022])*g*.6*(1+.5*k)[:,None]; return np.maximum(c,.004)
LOOKS={}
def look(name):
    """light of the game as the helper of the picture has set it (CampaignLook.asset): colours in gamma space"""
    if not LOOKS:
        import re
        k=None
        for l in open((DH_PROJECT + '/Assets/Campaign/Look/Resources/CampaignLook.asset'),encoding='utf-8'):
            m=re.match(r'^  (\w+):\s*$',l)
            if m: k=LOOKS.setdefault(m[1],{}); continue
            m=re.match(r'^    (\w+): (.*)$',l)
            if m and k is not None: q=re.findall(r'[rgb]: (-?[\d.e-]+)',m[2]); k[m[1]]=[float(x) for x in q] if q else float(m[2])
    return LOOKS[name]
def neutral(x):
    """the tone curve of the game (URP Neutral)"""
    f=lambda q: (q*(.2*q+.24*.29)+.272*.02)/(q*(.2*q+.29)+.272*.3)-.02/.3
    w=1/f(5.3); return np.clip(f(np.maximum(x,0)*w)*w,0,1)
def render(scenes,W,H,mode,az,el,c,dist,fov=27.,aa=2,seed=0,torch=1.,sun=None):
    S=scenes; c=np.asarray(c,float); A,B=np.radians(az),np.radians(el); fwd=-np.array([np.sin(A)*np.cos(B),-np.cos(A)*np.cos(B),np.sin(B)]); cam=c-fwd*dist; rt=norm(np.cross(fwd,[0,0,1.])); up=np.cross(rt,fwd); k=np.tan(np.radians(fov/2)); w,h=W*aa,H*aa; x=((np.arange(w)+.5)/w*2-1)*k*W/H; y=(1-(np.arange(h)+.5)/h*2)*k; X,Y=np.meshgrid(x,y); Dr=norm(fwd+rt*X.reshape(-1,1)+up*Y.reshape(-1,1)); O=np.broadcast_to(cam,Dr.shape); px=2*k/h
    best=np.full(len(Dr),np.inf); who=np.full(len(Dr),-1); tri=np.zeros(len(Dr),int); ba=np.zeros((len(Dr),3))
    for i,s in enumerate(S): t,tr,b=s.cast(O,Dr); m=t<best; best[m]=t[m]; who[m]=i; tri[m]=tr[m]; ba[m]=b[m]
    tg=np.where(Dr[:,2]<-1e-4,-cam[2]/np.minimum(Dr[:,2],-1e-4),np.inf); gr=(tg<best)&(tg<150); best[gr]=tg[gr]; who[gr]=-2; hit=np.isfinite(best); P=cam+Dr*np.where(hit,best,0)[:,None]; n=len(Dr); alb=np.zeros((n,3)); N=np.zeros((n,3)); G=np.zeros((n,3)); met=np.zeros(n); rou=np.full(n,.9); occ=np.ones(n)
    for i,s in enumerate(S):
        q=np.nonzero(who==i)[0]
        if not len(q): continue
        f=s.F[tri[q]]; b=ba[q]; I=lambda a: np.einsum('nk,nkd->nd',b,a); n0=norm(I(s.N[f])); tt=I(s.T[tri[q]]); sg=s.sg[tri[q],0]; uv=I(s.UV[f]); m=s.M[tri[q]]; bi=np.cross(n0,tt)*sg[:,None]; back=(s.fn[tri[q]]*Dr[q]).sum(1)>0; cs=np.maximum(np.abs((s.fn[tri[q]]*Dr[q]).sum(1)),.25); fp=best[q]*px*aa*s.dens[tri[q]]/np.sqrt(cs)
        for k_,tx in enumerate(s.tx):
            j=np.nonzero(m==k_)[0]
            if not len(j): continue
            sz=tx[0].m[0].shape[0]; l=np.log2(np.maximum(fp[j]*sz,1.)); a=tx[0].at(uv[j],l); nn=tx[1].at(uv[j],l)*2-1; mk=tx[2].at(uv[j],l); w_=norm(tt[j]*nn[:,:1]+bi[j]*nn[:,1:2]+n0[j]*nn[:,2:3]); r_=q[j]; alb[r_]=a[:,:3]; N[r_]=w_; G[r_]=n0[j]; met[r_]=mk[:,0]; occ[r_]=mk[:,1]; rou[r_]=1-mk[:,3]
        fl=q[back]; N[fl]*=-1; G[fl]*=-1
        if s.clay or mode=='clay': alb[q]=.36; met[q]=0; rou[q]=.8
    q=who==-2; alb[q]=ground(P[q],best[q]*px*aa) if q.any() else 0; N[q]=[0,0,1]; G[q]=[0,0,1]
    if q.any(): e=.004; g1=fbm(P[q].astype(np.float32),14,3,.55,8); gx=fbm((P[q]+[e*4,0,0]).astype(np.float32),14,3,.55,8)-g1; gy=fbm((P[q]+[0,e*4,0]).astype(np.float32),14,3,.55,8)-g1; N[q]=norm(np.stack([-gx*1.4,-gy*1.4,np.ones(len(gx))],1))
    V=-Dr; col=np.zeros((n,3)); on=np.nonzero(hit)[0]; Po=P[on]+G[on]*.0009
    def shadow(L,dl):
        sh=np.ones(len(on)); f=(N[on]*L).sum(1)>0; j=np.nonzero(f)[0]
        for s in S:
            if len(j): t,_,_=s.cast(Po[j],L[j] if L.ndim==2 else np.broadcast_to(L,(len(j),3)),tmax=dl if np.isscalar(dl) else dl[j],any_=True); sh[j]*=~np.isfinite(t)
        return sh
    rg=np.random.default_rng(seed)
    def dirlight(a,e,colr,soft=.02):
        a,e=np.radians(a),np.radians(e); L=np.array([np.sin(a)*np.cos(e),-np.cos(a)*np.cos(e),np.sin(e)]); J=norm(L+rg.normal(size=(len(on),3))*soft); col[on]+=brdf(alb[on],met[on],rou[on],N[on],V[on],np.broadcast_to(L,(len(on),3)))*np.asarray(colr)*shadow(J,60.)[:,None]
    def ambient(sky,eq,gnd,am=1.):
        z=N[on][:,2:3]; e=np.where(z>0,np.asarray(eq)*(1-z)+np.asarray(sky)*z,np.asarray(eq)*(1+z)-np.asarray(gnd)*z); a=np.ones(len(on))
        for s in S: a*=s.b.ao(Po,norm(G[on]),24,.7,.002)
        f0=.04*(1-met[on])[:,None]+alb[on]*met[on][:,None]; fr=np.clip(1-(N[on]*V[on]).sum(1),0,1)**4; sm=1-rou[on]; env=f0+(np.maximum(sm,.04)[:,None]-f0)*fr[:,None]; R=2*(N[on]*V[on]).sum(1,keepdims=True)*N[on]-V[on]; rz=R[:,2:3]; se=np.where(rz>0,np.asarray(eq)*(1-rz)+np.asarray(sky)*rz,np.asarray(eq)*(1+rz)-np.asarray(gnd)*rz); col[on]+=(alb[on]*(.96*(1-met[on]))[:,None]*e+env*se/(rou[on]**4+1)[:,None])*(a*occ[on])[:,None]*am
    sk=np.zeros((n,3)); el_=np.clip(Dr[:,2],-.1,1)[:,None]
    K=look(dict(cold='golden',torch='night',hand='night',clay='day').get(mode,mode)); ln=lambda k: np.asarray(K[k])**2.2; ex=2**K['exposure']; sun_=ln('light')*K['power']
    a_,e_=dict(day=(-42,40),clay=(-42,40),cold=(112,13),golden=(112,13)).get(mode,(-60,34)); dirlight(az+a_ if sun is None else sun,e_,sun_,.03 if mode in('cold','golden') else .02); ambient(ln('sky'),ln('equator'),ln('ground')); sk[:]=ln('horizon')*(1-np.clip(el_*1.6,0,1))+ln('zenith')*np.clip(el_*1.6,0,1); sk[:]=np.where(el_<.02,ln('fog'),sk)
    if mode in('torch','hand'):
        # hand: the lamp of the game as it is: straight ahead beside the eye, with its lens, dimmed before near things (PlayerFlashlight.Dimmed, ForestEye.Glare)
        m_=max(dist-.65,0.); near_=min(1.,m_/2.4,m_*1.044/1.9); close_=4/max(dist-.4,1.6); hand=mode=='hand'; ex*=2**(-.4*close_ if hand else -1.6/max(dist,2.))
        p0=cam+rt*.22-up*.22+fwd*.25; ax=fwd if hand else norm(c-p0); d=p0-P[on]; r=np.linalg.norm(d,axis=1); L=d/r[:,None]; ca=-(L*ax).sum(1); sp=np.clip((ca-np.cos(np.radians(25)))/(np.cos(np.radians(9))-np.cos(np.radians(25))),0,1)**2; hot=1+.8*np.clip((ca-np.cos(np.radians(8)))/(1-np.cos(np.radians(8))),0,1); I0=63.*torch; tint=np.array([1.,.93,.80])
        if hand:
            w_=np.sqrt(np.maximum(1/np.maximum(ca,1e-3)**2-1,0))/np.tan(np.radians(37)); hot_=np.exp(-(w_/.235)**2.6); cor=.34*np.exp(-w_*w_/.16); sp=np.clip(hot_*.8+cor+.125+.035*np.clip(1-np.abs(w_-.84)/.06,0,1),0,1)*(w_<.9); hot=1.; I0=150*np.clip(near_*near_,.004,1)*min(1,.5/close_)*torch; tint=np.array([.9,.955,1.])**2.2
        b=brdf(alb[on],met[on],rou[on],N[on],V[on],L)*tint*(I0*sp*hot/np.maximum(r*r,.2))[:,None]; k=np.nonzero((sp>0)&(b.sum(1)>1e-5))[0]; sh=np.zeros(len(on)); sh[:]=0
        if len(k):
            v=np.ones(len(k))
            for s in S: t,_,_=s.cast(Po[k],norm(p0+rg.normal(size=(len(k),3))*.006-Po[k]),tmax=r[k]-.01,any_=True); v*=~np.isfinite(t)
            sh[k]=v
        col[on]+=b*sh[:,None]
    fg=ln('fog'); f=np.exp(-(K['density']*np.where(hit,best,1e3))**2)[:,None]; col=np.where(hit[:,None],col*f+fg*(1-f),sk)*ex; o=neutral(col); im=o.reshape(h,w,3).astype(np.float32); im=cv2.resize(im,(W,H),interpolation=cv2.INTER_AREA) if aa>1 else im; return np.where(im<=.0031308,im*12.92,1.055*np.maximum(im,1e-8)**(1/2.4)-.055)
def main():
    """pose=Clip@part[+Clip@part] (one for each id, divided by commas) holds for all views after it; turn= the same way (degrees)"""
    t0=time.time(); a=sys.argv[1:]; ids,out=a[0].split('+'),a[1]; o={}; views=[]; pose=turn=''
    for q in a[2:]:
        k,v=q.split('=',1)
        if k=='view': views.append((v.split(','),pose,turn))
        elif k=='pose': pose=v
        elif k=='turn': turn=v
        else: o[k]=v
    W,H=[int(x) for x in o.get('res','420x760').split('x')]; aa=int(o.get('aa',2)); lod=int(o.get('lod',0)); gap=float(o.get('gap',1.0)); ims=[]; have=None
    def stage(pose,turn):
        P=pose.split(',') if pose else ['']; R=[float(x) for x in turn.split(',')] if turn else [0.]; S=[]
        for k,i in enumerate(ids):
            c=i.replace('_arms',''); q=P[min(k,len(P)-1)]; f=None
            if q: from posed import posed; f=posed(c,q)
            S.append(Scene(c,lod,arms=i.endswith('_arms'),pose=f,at=((k-(len(ids)-1)/2)*gap,0,0),turn=R[min(k,len(R)-1)]))
            if o.get('hold')=='torch' and q and 'torch' in q.split('_and_')[0]:   # the torch of the game in the left fist (torchprop.py)
                from posed import socket; R_,p_=socket(c,q,'Hand_L'); S.append(Scene('torch',0,arms=True,pose=lambda V,N,W,b: ((V+[0,0,.1])@R_.T+p_,N@R_.T),at=((k-(len(ids)-1)/2)*gap,0,0),turn=R[min(k,len(R)-1)]))
        return S
    for v,pose,turn in views:
        if have!=(pose,turn): S=stage(pose,turn); have=(pose,turn)
        m=v[0]; fov=float(o.get('fov',27))
        if v[1]=='eye':   # first person: view=MODE,eye[,degrees up]
            from posed import eye; e=np.radians(float(v[2]) if len(v)>2 else 0); f=np.array([0,-np.cos(e),np.sin(e)]); c0=eye(ids[0].replace('_arms',''))+f; v=[m,180,-np.degrees(e),*c0,1]; fov=72.
        az,el,cx,cy,cz,d=[float(x) for x in v[1:7]]; HH=int(v[7]) if len(v)>7 else H
        if o.get('game'): fov=2*np.degrees(np.arctan(np.tan(np.radians(30))*HH/1080.))
        im=render(S,W,HH,m,az,el,(cx,cy,cz),d,fov,aa); im=np.pad(im,((0,H-HH),(0,0),(0,0))) if HH<H else im; ims.append(im)
    n=int(o.get('cols',len(ims))); rows=[np.concatenate(ims[i:i+n]+[np.zeros_like(ims[0])]*(n-len(ims[i:i+n])),1) for i in range(0,len(ims),n)]; im=np.concatenate(rows,0); cv2.imwrite(out,(np.clip(im,0,1)[...,::-1]*255+.5).astype(np.uint8),[cv2.IMWRITE_JPEG_QUALITY,int(o.get('q',88))]); print('VIEW',out,im.shape,'%.1fs'%(time.time()-t0))
if __name__=='__main__': main()
