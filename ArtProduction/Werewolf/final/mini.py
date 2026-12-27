# Test renderer: the wolf's own HLSL on Direct3D 11, 1080p pixels, one sample, like the game. mini.py cfg.json cols caption out.jpg
import os,sys,json,time,ctypes as ct,numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE]; Image.MAX_IMAGE_PIXELS=None
L=ct.CDLL(HERE+'mini.dll'); fp=lambda a:a.ctypes.data_as(ct.c_void_p); f4=np.float32
un=lambda a:a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-12)
C0=np.array((0,.05,1.14)); V={'q':(.62,1,.18),'front':(0,1,.10),'side':(1,.02,.04),'low':(.35,1,-.30),'back':(-.55,-1,.35),'ql':(-.75,1,.05),'top':(.25,.55,1),'bk':(0,-1,.1),'side2':(1,-.35,.10),'sl':(-1,.02,.04),'eye':(.30,1,.05)}
def look(e,t,up=(0,0,1)): e,t=np.array(e,float),np.array(t,float); f=un(t-e); up=np.array((0,1.,0)) if abs(f[2])>.98 else np.array(up,float); r=un(np.cross(f,up)); u=np.cross(r,f); M=np.eye(4); M[0,:3]=r;M[1,:3]=u;M[2,:3]=-f; M[:3,3]=-M[:3,:3]@e; return M
def persp(fov,asp,n,f): y=1/np.tan(fov/2); return np.array([[y/asp,0,0,0],[0,y,0,0],[0,0,f/(n-f),n*f/(n-f)],[0,0,-1,0]],float)
def ortho(w,h,n,f): return np.array([[2/w,0,0,0],[0,2/h,0,0],[0,0,1/(n-f),n/(n-f)],[0,0,0,1]],float)
def aces(x): x=x*.6; return np.clip((x*(2.51*x+.03))/(x*(2.43*x+.59)+.14),0,1)       # filmic curve used by URP-like ACES
def srgb(x): return np.where(x<=.0031308,x*12.92,1.055*np.maximum(x,1e-9)**(1/2.4)-.055)
def tangents(v,n,uv,t):      # as Unity makes them: along +u, sign so that cross(n,t)*w runs along +v
    a,b,c=(v[t[:,k]].astype(float) for k in range(3)); d1,d2=uv[t[:,1]]-uv[t[:,0]],uv[t[:,2]]-uv[t[:,0]]; D=(d1[:,0]*d2[:,1]-d2[:,0]*d1[:,1]).astype(float); D=np.where(np.abs(D)<1e-14,1e-14,D); T=un(((b-a)*d2[:,1:2]-(c-a)*d1[:,1:2])/D[:,None]); B=un(((c-a)*d1[:,0:1]-(b-a)*d2[:,0:1])/D[:,None]); TT=np.zeros((len(v),3)); BB=np.zeros((len(v),3)); w=np.linalg.norm(np.cross(b-a,c-a),axis=1)[:,None]
    for k in range(3): np.add.at(TT,t[:,k],T*w); np.add.at(BB,t[:,k],B*w)
    TT=un(TT-n*(TT*n).sum(1,keepdims=True)); return np.c_[TT,np.where((np.cross(n,TT)*BB).sum(1)<0,-1.,1.)]
class Mini:
    def __init__(s): b=ct.create_string_buffer(200); L.mi_init(b,200); s.gpu=b.value.decode('utf8','replace'); s.T={}; s.S={}; s.rt={}; s.sun=L.mi_target(2048,2048,1); s.spot=L.mi_target(2048,2048,1); s.sunT=L.mi_depthtex(s.sun); s.spotT=L.mi_depthtex(s.spot); s.ob=[]
    def shader(s,f,vs,ps,defs=''):
        k=(f,vs,ps,defs)
        if k not in s.S:
            e=ct.create_string_buffer(4000); i=L.mi_shader((HERE+'sh/'+f).encode(),vs.encode(),ps.encode(),defs.encode(),e,4000)
            if i<0: raise SystemExit('SHADER '+str(k)+'\n'+e.value.decode('utf8','replace'))
            s.S[k]=i
        return s.S[k]
    def tex(s,p,srgb_=False):
        if (p,srgb_) not in s.T: a=np.ascontiguousarray(np.asarray(Image.open(p if ':' in p or p[0]=='/' else HERE+p).convert('RGBA'))[::-1]); s.T[p,srgb_]=L.mi_tex(fp(a),a.shape[1],a.shape[0],int(srgb_),1)
        return s.T[p,srgb_]
    def vb(s,v,n,tn,uv0,uv1,c): return np.ascontiguousarray(np.concatenate([v,n,tn,uv0,uv1,c],1),f4)
    def mesh(s,v,n,tn,uv0,uv1,c,t): a=s.vb(v,n,tn,uv0,uv1,c); t=np.ascontiguousarray(t,np.uint32); return L.mi_mesh(fp(a),len(a),fp(t),t.size)
    def update(s,m,v,n,tn,uv0,uv1,c): a=s.vb(v,n,tn,uv0,uv1,c); L.mi_update(m,fp(a))
    def add(s,**k): s.ob.append(k)          # mesh, shader, depth (shader or None), tex, cb, blend, z, cull, order
    def frame(s,eye,tgt,fov,W,H,li,time_=0.,ctr=(0,.1,1.1),rad=1.9):
        A=lambda *x:np.concatenate([np.atleast_1d(np.asarray(z,float)).ravel() for z in x]); VP=persp(fov,W/H,.02,120)@look(eye,tgt); sd=un(np.array(li['sundir'],float)); SV=ortho(2*rad,2*rad,.1,12)@look(np.array(ctr)+sd*6,ctr); sp=li.get('spot'); 
        if sp: SP=persp(2*np.radians(sp['outer'])*1.04,1,.05,60)@look(sp['pos'],sp['at']); sdv=un(np.array(sp['at'],float)-np.array(sp['pos'],float)); q=A(sp['pos'],sp.get('range',38),sdv,np.cos(np.radians(sp['outer'])),sp['col'],np.cos(np.radians(sp['inner'])))
        else: SP=np.eye(4); q=np.zeros(12)
        cb=A(VP.T,SV.T,SP.T,eye,1,W,H,1/W,1/H,sd,1/2048,li['sun'],1,q[:4],q[4:8],q[8:12],li['up'],1,li['mid'],1,li['low'],1,li.get('fog',(0,0,0,0)),time_/20,time_,time_*2,time_*3,li.get('glow',sd),li.get('glowk',.6))
        for tg,M,on in((s.sun,SV,1),(s.spot,SP,sp is not None)):
            L.mi_begin(tg,(ct.c_float*4)(0,0,0,0)); c2=cb.copy(); c2[:16]=M.T.ravel(); c2=np.ascontiguousarray(c2,f4); L.mi_cb(0,fp(c2),len(c2))
            if on:
                for o in s.ob:
                    if o.get('depth') is None: continue
                    s._draw(o,o['depth'],0,1,3,False)
        cb=np.ascontiguousarray(cb,f4); L.mi_cb(0,fp(cb),len(cb)); k=(W,H); s.rt.setdefault(k,None)
        if s.rt[k] is None: s.rt[k]=L.mi_target(W,H,0)
        cl=getattr(s,'clear',(0,0,0)); L.mi_begin(s.rt[k],(ct.c_float*4)(*cl,1))
        for o in sorted(s.ob,key=lambda o:o.get('order',0)): s._draw(o,o['shader'],o.get('blend',0),o.get('z',1),o.get('cull',1),True)
        a=np.empty((H,W,4),np.float16); L.mi_read(s.rt[k],fp(a)); return a[...,:3].astype(f4)
    def _draw(s,o,sh,bl,z,cu,lit):
        if 'cb' in o: c=np.ascontiguousarray(o['cb'],f4); L.mi_cb(1,fp(c),len(c))
        t=list(o.get('tex',[]))+[-1]*16; t=t[:10]+([s.sunT,s.spotT] if lit else [-1,-1]); L.mi_draw(o['mesh'],sh,bl,z,cu,(ct.c_int*12)(*t),12,0,-1)
SKIN=dict(base=(1,1,1),subc=(1.,.16,.07),BumpScale=1.,SmoothMul=1.,Occlusion=1.,Sub=.8,EnvSpec=1.,Knee=3.,Painted=1.9,Bright=.75,Wrap=.40,SkyRim=1.8,Back=3.)
def skincb(p): q={**SKIN,**p}; return np.array([*q['base'],1,*q['subc'],1]+[q[k] for k in('BumpScale','SmoothMul','Occlusion','Sub','EnvSpec','Knee','Painted','Bright','Wrap','SkyRim','Back')]+[0],f4)
FUR=dict(root=(.029,.0252,.0230),tip=(.035,.0328,.0318),proot=(.047,.0395,.0340),ptip=(.043,.0398,.0378),frost=(.072,.071,.073),sheen=(.75,.80,.90),force=(0,0,0),Frost=.12,Tone=.8,Streak=.26,Clump=.20,RootDark=.28,Lift=.14,Spec=.072,Spec2=.026,Gloss=60.,Gloss2=11.,Back=3.,Wind=.002,WindSpeed=1.,Soft=.05,Wet=0.,LockBright=1.0,Knee=3.,Ambient=1.75,Relief=.8,Band=.30,LockShade=.75,Bright=.75,Wrap=.40,SkyRim=2.8,BodyShade=1.)
def furcb(p): q={**FUR,**p}; f=lambda c:list(c)+[1]*(4-len(c)); return np.array(f(q['root'])+f(q['tip'])+f(q['proot'])+f(q['ptip'])+f(q['frost'])+f(q['sheen'])+f(q['force'])+[q[k] for k in('Frost','Tone','Streak','Clump','RootDark','Lift','Spec','Spec2','Gloss','Gloss2','Back','Wind','WindSpeed','Soft','Wet','LockBright','Knee','Ambient','Relief','Band','LockShade','Bright','Wrap','SkyRim','BodyShade')]+[0,0,0],f4)
class Wolf:                 # the whole beast in the test renderer; pose() moves it by skinning matrices
    def __init__(s,R,c={}):
        s.R=R; g=np.load(HERE+c.get('mesh','data/body3.npz' if os.path.exists(HERE+'data/body3.npz') else 'data/body2.npz')); T=g['tri']; nt=len(T); s.bi=T[:,:,0].ravel(); v=g['v'][s.bi]; n=g['cn'].reshape(-1,3); tn=g['tan'].reshape(-1,4); uv=g['uv'][T[:,:,1].ravel()]; z=np.zeros((len(v),2)); w=np.ones((len(v),4)); s.body=(v,n,tn,uv,z,w); s.mb=R.mesh(*s.body,np.arange(nt*3)); sk=c.get('skin','Obsidian'); cl=c.get('clay'); bs=R.shader('body_mini.hlsl','vs','ps') if cl else R.shader('skin_mini.hlsl','SkinVert','ps'); bd=R.shader('body_mini.hlsl','vs',''); s.cbBody=skincb(c.get('skinp',{})) if not cl else np.array([.30,.29,.28,1,1,1,1,.38]); R.add(mesh=s.mb,shader=bs,depth=bd,tex=[R.tex(f'tex/T_Body_{sk}_BaseColor.png',True),R.tex('tex/T_Body_Normal.png'),R.tex('tex/T_Body_MaskMap.png')],cb=s.cbBody,cull=c.get('cullbody',0),order=0)
        s.fcb=furcb(c.get('fur',{})); s.fm={}
        if c.get('shell',1):
            q=np.load(HERE+'data/shell0.npz'); s.sh=[q[k] for k in('v','vn','uv0','uv1','c','t')]; v,n,u0,u1,cc,t=s.sh; tn=tangents(v,n,u0,t); s.kind='shell'; s.tgerr=np.degrees(np.arccos(np.clip((un(np.cross(n,tn[:,:3])*tn[:,3:])*q['tg']).sum(1),-1,1))); s._fur(v,n,tn,u0,u1,cc,t,'',2); s.shell=(v,n,tn,u0,u1,cc)
        if c.get('locks',1): q=np.load(HERE+c.get('locksfile','data/locks0.npz')); v,n,u0,u1,cc,t=[q[k] for k in('v','vn','uv0','uv1','c','t')]; tn=tangents(v,n,u0,t); s.kind='locks'; s._fur(v,n,tn,u0,u1,cc,t,'_LOCKS=1',4); s.locks=(v,n,tn,u0,u1,cc)
        if c.get('eyes',1) and os.path.exists(HERE+'sh/eye_mini.hlsl'): s.eyes(c)
    def _fur(s,v,n,tn,u0,u1,cc,t,df,od):
        R=s.R; tx=[R.tex('tex/T_Coat_Strand.png'),R.tex('tex/T_Coat_Flow.png'),R.tex('tex/T_Coat_Lock.png'),R.tex('tex/T_Coat_Shade.png')]; f='fur_mini.hlsl'; d=R.shader(f,'FurVert','depth',df); m1,m2=R.mesh(v,n,tn,u0,u1,cc,t[::-1]),R.mesh(v,n,tn,u0,u1,cc,t); s.fm[s.kind]=(m1,m2); R.add(mesh=m1,shader=R.shader(f,'FurVert','core',df),depth=d,tex=tx,cb=s.fcb,cull=0,order=od); R.add(mesh=m2,shader=R.shader(f,'FurVert','fringe',df),tex=tx,cb=s.fcb,cull=0,blend=1,z=0,order=od+10)
EYE=dict(tint=(1,1,1),glowc=(1.,.36,.035),shine=(1.,.78,.30),Glow=.55,Shine=3.2,ShineWidth=70.,PupilW=.16,PupilH=.62,Depth=.30,Smooth=.93,LidShade=.9,GlowFar=1.6,CardSize=.034)
def eyecb(p): q={**EYE,**p}; return np.array([*q['tint'],1,*q['glowc'],1,*q['shine'],1]+[q[k] for k in('Glow','Shine','ShineWidth','PupilW','PupilH','Depth','Smooth','LidShade','GlowFar','CardSize')]+[0,0],f4)
def eyes_(s,c):
    q=np.load(HERE+'data/eyes2.npz'); v,n,u,t=q['v'],q['n'],q['uv'],q['tri']; tn=tangents(v,n,u,t); z=np.ones((len(v),4)); R=s.R; f='eye_mini.hlsl'; s.eye=(v,n,tn,u,u,z); s.meye=R.mesh(v,n,tn,u,u,z,t); R.add(mesh=s.meye,shader=R.shader(f,'EyeVert','ps'),depth=R.shader(f,'EyeVert',''),tex=[R.tex('tex/T_Eye_%s.png'%c.get('eye','Amber'),True)],cb=eyecb(c.get('eyep',{})),cull=0,order=1)
    P_=[];N_=[];U_=[]
    for sd in(1,-1): k=q['side']==sd; ce=(v[k].min(0)+v[k].max(0))/2; gz=un((n[k]*(np.linalg.norm(u[k]-.5,axis=1)<.12)[:,None]).sum(0)[None])[0]; P_+=[ce+gz*.012]*4; N_+=[gz]*4; U_+=[(0,0),(1,0),(1,1),(0,1)]
    P_,N_,U_=np.array(P_,float),np.array(N_,float),np.array(U_,float); s.card=(P_,N_,np.tile((1.,0,0,1),(8,1)),U_,U_,np.ones((8,4))); s.mcard=R.mesh(*s.card,np.array([0,1,2,0,2,3,4,5,6,4,6,7])); R.add(mesh=s.mcard,shader=R.shader(f,'CardVert','card'),tex=[-1],cb=eyecb(c.get('eyep',{})),cull=0,blend=2,z=0,order=30)
Wolf.eyes=eyes_
def ground(R,z=0.,s=14.): p=np.array([(-s,-s,z),(s,-s,z),(s,s,z),(-s,s,z)],float); R.add(mesh=R.mesh(p,np.tile((0,0,1.),(4,1)),np.tile((1.,0,0,1),(4,1)),p[:,:2],p[:,:2],np.ones((4,4)),np.array([0,1,2,0,2,3])),shader=R.shader('body_mini.hlsl','vs','ps'),tex=[],cb=np.array([.075,.068,.055,1,1,1,1,.12]),cull=0,order=-2); r=60.; q=np.array([(x,y,zz) for x in(-r,r) for y in(-r,r) for zz in(-r,r)],float); i=[(0,1,3),(0,3,2),(4,6,7),(4,7,5),(0,4,5),(0,5,1),(2,3,7),(2,7,6),(0,2,6),(0,6,4),(1,5,7),(1,7,3)]; R.add(mesh=R.mesh(q,q*0+[0,0,1],np.tile((1.,0,0,1),(8,1)),q[:,:2],q[:,:2],np.ones((8,4)),np.array(i)),shader=R.shader('body_mini.hlsl','vs','sky'),tex=[],cb=np.zeros(8),cull=0,order=-3)
def light(kind,eye,tgt,c={}):
    if kind=='day': return dict(sundir=(.55,.75,.95),sun=np.array((1,.94,.85))*c.get('sun',2.1),up=(.25,.29,.35),mid=(.30,.335,.35),low=(.050,.046,.037),fog=(.36,.42,.45,.0165),glowk=.4)
    e,t=np.array(eye,float),np.array(tgt,float); p=e+np.array(c.get('torchoff',(.18,0,-.22))); k=c.get('torch',30.); return dict(sundir=(-.55,-.9,.75),sun=np.array((.42,.56,1.))*c.get('moon',.16),up=(.0035,.0050,.0090),mid=(.0030,.0040,.0065),low=(.0012,.0012,.0014),fog=(.003,.004,.0065,.022),spot=dict(pos=p,at=t,outer=c.get('outer',26),inner=c.get('inner',9),col=np.array((.87,.95,1.))*k),glowk=.6)
def grade(a,ex,W,H):
    import cv2; a=a*ex; b=np.maximum(a-1.0,0); b=np.minimum(b,12); g=sum(cv2.GaussianBlur(b,(0,0),r) for r in(2,6,16,40))/4; return (np.clip(srgb(aces(a+g*.35)),0,1)*255+.5).astype(np.uint8)
def fxaa(im):              # edge smoothing of about the strength of SMAA
    import cv2; f=im.astype(f4); y=f@np.array((.299,.587,.114),f4); s=lambda a,dx,dy:np.roll(a,(dy,dx),(0,1)); n,e,w,o=s(y,0,1),s(y,-1,0),s(y,1,0),s(y,0,-1); hi=np.maximum.reduce([y,n,e,w,o]); lo=np.minimum.reduce([y,n,e,w,o]); r=hi-lo; m=r>np.maximum(10,hi*.125); hz=np.abs(n+o-2*y)>=np.abs(e+w-2*y); k=np.clip(np.abs((n+o+e+w)/4-y)/np.maximum(r,1),0,1); k=(k*k*(3-2*k))**2*.75+.12; k=np.where(m,np.minimum(k,.5),0)[...,None]; up=np.abs(n-y)>=np.abs(o-y); lf=np.abs(w-y)>=np.abs(e-y); nb=np.where(hz[...,None],np.where(up[...,None],s(f,0,1),s(f,0,-1)),np.where(lf[...,None],s(f,1,0),s(f,-1,0))); return np.clip(f*(1-k)+nb*k+.5,0,255).astype(np.uint8)
def shoot(R,view,c,px=760):
    z=view.split('@'); q=C0+(np.array([float(x) for x in z[2].split('_')]) if len(z)>2 else 0); d=un(np.array(V[z[0]],float))
    if z[1][0]=='z': fov=np.radians(26); D=1.28*4.9/float(z[1][1:])
    else: D=float(z[1]); fov=2*np.arctan(np.tan(np.radians(30))*px/1080)
    e=q+d*D; a=R.frame(e,q,fov,px,px,light(c.get('light','day'),e,q,c),c.get('time',0.)); return fxaa(grade(a,c.get('exp',1.),px,px))
def main(cfg,cols,cap,out):
    t0=time.time(); c=json.load(open(HERE+cfg)); import skins; c=skins.apply(c); R=Mini(); W=Wolf(R,c); ground(R); L_=[]
    if hasattr(W,'tgerr'): print('gpu',R.gpu,'| hair direction from the UV against the groom, degrees p50/90/99',np.percentile(W.tgerr,[50,90,99]).round(1))
    for i,v in enumerate(c['views']): t=time.time(); p=HERE+'../look/_m%d.png'%i; Image.fromarray(shoot(R,v,c,c.get('size',760))).save(p); L_.append(p+'|'+v)
    open(HERE+'../look/_m.lst','w',encoding='utf-8').write('\n'.join(L_)); import subprocess; sys.stdout.flush(); subprocess.run([sys.executable,HERE+'sheet.py',HERE+'../look/'+out,str(cols),cap,'@'+HERE+'../look/_m.lst']); print('%.1fs'%(time.time()-t0))
if __name__=='__main__': main(*sys.argv[1:5])
