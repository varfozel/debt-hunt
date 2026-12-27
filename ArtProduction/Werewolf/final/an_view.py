"""Pictures and films of clips. Every argument is one job:  out.jpg|caption|clip=Run|views=side,front|n=8 or frames=0,3,6|mode=clay|size=300|span=3.3|at=y,z
mode clay: bare body, its right limbs red, left limbs blue (fast) ; fur: the real coat ; sil: black outline of the real coat ; night: fur in a flashlight beam
out.mp4 makes a film (loops=3, secs=, slow=1, views side by side) ; kind=strobe draws the skeleton along the way it travels ; kind=arcs draws paths of hands, feet, head and hips
The ground grid (1 m) moves at the speed of the clip, so a foot that slides is seen at once."""
import sys,os,json,subprocess,numpy as np
from PIL import Image,ImageDraw,ImageFont
import rigkit
def _low():                                        # the PC is shared: everything of mine runs at idle priority, ffmpeg inherits it
    if os.name=='nt':
        import ctypes; k=ctypes.windll.kernel32; k.GetCurrentProcess.restype=ctypes.c_void_p; k.SetPriorityClass.argtypes=(ctypes.c_void_p,ctypes.c_uint32); k.SetPriorityClass(k.GetCurrentProcess(),0x40)
_low()
HERE=rigkit.HERE; LOOK=HERE+'../look/'; un=rigkit.un
DV={'side':(-1,-.02,.05),'sideL':(1,-.02,.05),'front':(0,-1,.06),'q':(-.62,-1,.14),'qL':(.62,-1,.14),'back':(.45,1,.25),'low':(-.35,-1,-.02),'top':(-.25,-.45,1),'hunt':(-.10,-1,.0),'run':(-.35,-1,.10)}
FT=lambda z:ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf',z)
def load(n):
    z=np.load(HERE+'clips/%s.npz'%n if '/' not in n else HERE+n,allow_pickle=True); q,p,m=z['q'].astype(float),z['p'].astype(float),json.loads(str(z['meta']))
    if 'root_yaw' in m:       # turn the whole wolf as the game code does
        from an_core import qv; L=rigkit.Rig().loc[0]; a=np.radians(m['root_yaw']); M=np.tile(np.eye(4),(len(q),1,1)); M[:,:3,:3]=rigkit.qmat(q[:,0]); M[:,:3,3]=p[:,0]; Z=np.tile(np.eye(4),(len(q),1,1)); Z[:,0,0]=Z[:,1,1]=np.cos(a); Z[:,1,0]=np.sin(a); Z[:,0,1]=-np.sin(a); M=np.linalg.inv(L)@Z@L@M; q[:,0]=qv(M[:,:3,:3]); p[:,0]=M[:,:3,3]
    return q,p,m
class Lines:                # moving ground grid
    def __init__(s,R,cell=1.,r=9.,z=.004,w=.012,col=(.16,.15,.13)):
        s.R=R; s.cell=cell; k=np.arange(-r,r+cell,cell); s.q=[(-r,a,r,a,0) for a in k]+[(a,-r,a,r,1) for a in k]; s.z,s.w=z,w; m=len(s.q); t=np.array([[0,1,2],[0,2,3]]); s.t=(t[None]+4*np.arange(m)[:,None,None]).reshape(-1,3); s.c=np.ones((4*m,4)); s.m=R.mesh(*s.arr(0),s.t); R.add(mesh=s.m,shader=R.shader('body_mini.hlsl','vs','ps'),tex=[],cb=np.array([*col,1,1,1,1,.05]),cull=0,order=-1)
    def arr(s,d):
        P=[]
        for a,b,c,e,k in s.q:
            if k==0: y=a*0+b+(d%s.cell); P+=[(a,y-s.w,s.z),(c,y-s.w,s.z),(c,y+s.w,s.z),(a,y+s.w,s.z)]
            else: P+=[(a-s.w,b,s.z),(a+s.w,b,s.z),(a+s.w,e,s.z),(a-s.w,e,s.z)]
        P=np.array(P,float); o=np.ones(len(P)); return P,np.tile((0,0,1.),(len(P),1)),np.tile((1.,0,0,1),(len(P),1)),P[:,:2],P[:,:2],s.c
    def move(s,d): s.R.update(s.m,*s.arr(d))
class Clay:
    def __init__(s,R,black=False):
        s.R=R; s.rig=rigkit.Rig(); k=np.load(HERE+'data/rigmesh.npz'); v,t=k['v'].astype(float),k['t'].astype(int); s.v,s.I,s.W=v,k['I'].astype(int),k['W'].astype(float); fn=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]); n=np.zeros_like(v); [np.add.at(n,t[:,j],fn) for j in range(3)]; s.n=un(n); nm=np.array(s.rig.names); L=np.array([a in('UpperArm','UpperArm_Twist','Forearm','Forearm_Twist','Hand','Thumb','Index','Middle','Ring','Pinky','Thigh','Thigh_Twist','Calf','Hock','Paw','Toe') for a in[x[:-2].rstrip('_0123') if x[-2:] in('_R','_L') else '' for x in nm]]); r=np.array([x.endswith('_R') for x in nm])&L; l=np.array([x.endswith('_L') for x in nm])&L
        a=(s.W*r[s.I]).sum(1)[:,None]; b=(s.W*l[s.I]).sum(1)[:,None]; h=(s.W*np.isin(nm,['Head','Jaw'])[s.I]).sum(1)[:,None]; c=np.array((.20,.195,.19))*(1-a-b-h)+a*np.array((.50,.13,.08))+b*np.array((.07,.20,.50))+h*np.array((.34,.32,.28)); s.c=np.c_[np.clip(c,0,1)*(0 if black else 1),np.ones(len(v))]; z=np.zeros((len(v),2)); s.z=z; s.tn=np.tile((1.,0,0,1),(len(v),1)); s.m=R.mesh(v,s.n,s.tn,z,z,s.c,t); R.add(mesh=s.m,shader=R.shader('body_mini.hlsl','vs','ps'),depth=R.shader('body_mini.hlsl','vs',''),tex=[],cb=np.array([0,0,0,1,1,1,3,.35],float),cull=0,order=0)
        g=np.array((.92,.75,.1,1.)); ev=k['ev'].astype(float); s.ev,s.eI=ev,k['eI'].astype(int); s.eW=k['eW'].astype(float); s.ec=np.tile(g*(0 if black else 1),(len(ev),1)); s.en=np.tile((0,-1.,0),(len(ev),1)); s.ez=np.zeros((len(ev),2)); s.et=np.tile((1.,0,0,1),(len(ev),1)); s.me=R.mesh(ev,s.en,s.et,s.ez,s.ez,s.ec,k['et'].astype(int)); R.add(mesh=s.me,shader=R.shader('body_mini.hlsl','vs','ps'),tex=[],cb=np.array([0,0,0,1,1,1,3,.35],float),cull=0,order=1)
    def pose(s,q,p): M=s.rig.fk(q,p)@s.rig.inv; v,(n,)=rigkit.skin(s.v,s.I,s.W,M,[s.n]); s.R.update(s.m,v,n,s.tn,s.z,s.z,s.c); e,(m,)=rigkit.skin(s.ev,s.eI,s.eW,M,[s.en]); s.R.update(s.me,e,m,s.et,s.ez,s.ez,s.ec)
def furry(R,c):              # the real coat on the skeleton. While the modeller rebuilds the body its stored weights do not fit for a while: then every point takes those of the nearest point of rigmesh.npz
    import mini,view; from fin import fin,dirs; from scipy.spatial import cKDTree
    try: w=view.Posed(R,c); w.pose(); print('newest body with its own weights'); return w
    except Exception as e: print('own weights do not fit (%s), nearest points used'%type(e).__name__); R.ob[:]=[]
    w=view.Posed.__new__(view.Posed); mini.Wolf.__init__(w,R,c); w.rig=rigkit.Rig(); w.parts=[]; f=lambda a:np.asarray(a,float); k=np.load(HERE+'data/rigmesh.npz'); near=lambda P,a,i,x:(lambda j:(k[i][j].astype(int),k[x][j].astype(float)))(cKDTree(k[a].astype(float)).query(P)[1])
    def reg(m,arr,IW): v,n,tn,u0,u1,cc=arr; n2,t2=dirs(f(v),f(n),f(tn[:,:3])); P=fin(f(v)); I,W=IW(P) if callable(IW) else IW; w.parts.append([m,P,n2,t2,tn[:,3:],u0,u1,cc,I,W])
    reg(w.mb,w.body,lambda P:near(P,'v','I','W'))
    if hasattr(w,'eye'): reg(w.meye,w.eye,lambda P:near(P,'ev','eI','eW'))
    for nm in('shell','locks'):
        if hasattr(w,nm):
            I,W=np.load(HERE+f'data/{nm}w.npz').values(); a=getattr(w,nm); ok=len(I)==len(a[0])
            if not ok: print(nm,'weights do not fit yet, nearest points used')
            [reg(m,a,(I.astype(int),W.astype(float)) if ok else (lambda P:near(P,'v','I','W'))) for m in w.fm[nm]]
    return w
class Cpu:
    """the bare body painted by the processor alone, for times when the graphics card is taken: every point and every middle of a triangle is a small dot, nearest on top"""
    def __init__(s):
        s.rig=rigkit.Rig(); k=np.load(HERE+'data/rigmesh.npz'); v,t=k['v'].astype(float),k['t'].astype(int); fn=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]); n=np.zeros_like(v); [np.add.at(n,t[:,j],fn) for j in range(3)]; s.v,s.n,s.t,s.I,s.W=v,un(n),t,k['I'].astype(int),k['W'].astype(float)
        nm=np.array(s.rig.names); limb=np.array([x[-2:] in('_R','_L') and not any(a in x for a in('Ear','Eye','Lid','Brow','Lip','Clav')) for x in nm]); g=lambda m:(s.W*m[s.I]).sum(1)[:,None]; a,b,h=g(limb&np.char.endswith(nm,'_R')),g(limb&np.char.endswith(nm,'_L')),g(np.isin(nm,['Head','Jaw'])); c=np.array((150,148,145.))*(1-a-b-h)+a*np.array((225,110,75.))+b*np.array((70,125,225.))+h*np.array((205,200,185.)); s.c=np.r_[c,c[t].mean(1)]; s.cp=np.tile((124,114,104.),(len(s.c),1)); s.ev,s.eI,s.eW=k['ev'].astype(float),k['eI'].astype(int),k['eW'].astype(float)
    def shot(s,q,p,shift,view,px,span,at,H,black=False,plain=False):
        M=s.rig.fk(q,p)@s.rig.inv; v,(n,)=rigkit.skin(s.v,s.I,s.W,M,[s.n]); n=un(n); P=np.r_[v,v[s.t].mean(1)]; N=np.r_[n,un(n[s.t].mean(1))]; d=un(np.array(DV[view],float)); ctr=np.array((at[2] if len(at)>2 else 0,at[0],at[1]),float); D=span/2/np.tan(np.radians(12)); e=ctr+d*D; f=-d; r=un(np.cross(f,(0,0,1.))); u=np.cross(r,f); k=H/span*D
        def pr(X): Y=np.asarray(X,float)-e; z=np.maximum(Y@f,.05); return px/2+Y@r/z*k,H/2-Y@u/z*k,z
        hz=int(np.clip(H/2-(-f[2])*0-(u[2]*0)+np.tan(np.arcsin(f[2]))*k,0,H)); im=Image.new('RGB',(px,H),(232,232,232) if black else (150,158,166)); dr=ImageDraw.Draw(im); dr.rectangle((0,hz,px,H),fill=(205,205,205) if black else (104,98,86))
        if not black:
            G=getattr(s,'G',7)
            for a in np.arange(-G,G+1):
                for A_,B_ in(((-G,a+shift%1,0),(G,a+shift%1,0)),((a,-G,0),(a,G,0))):
                    A_,B_=np.array(A_,float),np.array(B_,float); za,zb=(A_-e)@f,(B_-e)@f
                    if max(za,zb)<=.3: continue
                    if za<.3: A_=A_+(B_-A_)*(.3-za)/(zb-za)
                    if zb<.3: B_=B_+(A_-B_)*(.3-zb)/(za-zb) if za>.3 else B_
                    x_,y_,_z=pr([A_,B_]); dr.line([x_[0],y_[0],x_[1],y_[1]],fill=(150,146,134))
        a=np.asarray(im).copy(); L=un(np.array((-.55,-.75,.95)))
        def dots(X,col,w):
            x_,y_,z_=pr(X); o=[(i,j) for i in range(-(w//2),w-w//2) for j in range(-(w//2),w-w//2)]; xi=np.concatenate([np.round(x_).astype(int)+i for i,j in o]); yi=np.concatenate([np.round(y_).astype(int)+j for i,j in o]); zz=np.tile(z_,len(o)); C_=np.tile(col,(len(o),1)); k_=np.argsort(-zz,kind='stable'); k_=k_[(xi[k_]>=0)&(xi[k_]<px)&(yi[k_]>=0)&(yi[k_]<H)]; a[yi[k_],xi[k_]]=C_[k_]
        w=max(2,int(round(px/span*.016))+1)
        if black: dots(P,np.zeros((len(P),3))+16,w+1); return a
        S=P-L*(P[:,2:]/L[2]); S[:,2]=0; dots(S,np.tile((62,58,52),(len(S),1)),w+1); sh=.38+.62*np.clip(N@L,0,1)+.12*np.clip(N[:,2],0,1); dots(P,np.clip((s.cp if plain else s.c)*sh[:,None],0,255),w)
        if plain:                                  # the eyes, only where nothing of the head is in front of them
            E=rigkit.skin(s.ev,s.eI,s.eW,M,[]); E=E[0] if isinstance(E,tuple) else E; x_,y_,z_=pr(E); X_,Y_,Z_=pr(P)
            for g_ in(E[:,0]>=np.median(E[:,0]),E[:,0]<np.median(E[:,0])):
                cx,cy,cz=np.median(x_[g_]),np.median(y_[g_]),z_[g_].min(); near=(np.abs(X_-cx)<w)&(np.abs(Y_-cy)<w)
                if not near.any() or Z_[near].min()>cz-.035: a[max(int(cy)-w//2,0):int(cy)+(w+1)//2,max(int(cx)-w//2,0):int(cx)+(w+1)//2]=(250,196,60)
        return a
class Stage:
    def __init__(s): s.w={}
    def get(s,mode):
        k='fur' if mode in('fur','sil','night') else 'clay'
        if k not in s.w:
            import mini,view; R=mini.Mini(); b=furry(R,dict(shell=1,locks=1)) if k=='fur' else Clay(R); p=np.array([(-30,-30,0),(30,-30,0),(30,30,0),(-30,30,0)],float); mini.ground(R); s.w[k]=(R,b,Lines(R))
        return s.w[k]
    def shot(s,mode,q,p,shift,view,px,span,at,H=None):
        if mode[:3]=='cpu':
            if 'cpu' not in s.w: s.w['cpu']=Cpu()
            return s.w['cpu'].shot(q,p,shift,view,px,span,at,H or px,mode=='cpusil',mode=='cpuclay')
        import mini; R,b,g=s.get(mode); b.pose(q,p); g.move(shift); d=un(np.array(DV[view],float)); ctr=np.array((at[2] if len(at)>2 else 0,at[0],at[1]),float); H=H or px; fov=np.radians(24); D=span/2/np.tan(fov/2); e=ctr+d*D
        if mode=='night': fov=np.radians(34); e=np.array((d[0]*float(span)*2.2,-float(span)*2.2,1.62)); li=mini.light('night',e,ctr,dict(torch=30.,moon=.10,outer=22,inner=7)); return mini.fxaa(mini.grade(R.frame(e,ctr,fov,px,H,li,0.,ctr=ctr,rad=2.6),1.2,px,H))
        li=mini.light('day',e,ctr,{}); li['sundir']=(-.55,-.75,.95); li['fog']=(.36,.42,.45,.004); ex=1.25
        if mode=='sil':
            a=R.frame(e,ctr,fov,px,H,li,0.,ctr=ctr,rad=2.6); keep=[o for o in R.ob]; R.ob=[o for o in keep if o.get('order',0)<0]; z=R.frame(e,ctr,fov,px,H,li,0.,ctr=ctr,rad=2.6); R.ob=keep; df=np.abs(a-z).sum(2); bodyless=np.full((H,px,3),236,np.uint8); o=[k for k in keep if k.get('order',0)>=0]
            R.ob=o; m=R.frame(e,ctr,fov,px,H,dict(li,sun=(0,0,0),up=(0,0,0),mid=(0,0,0),low=(0,0,0),fog=(1,1,1,50.)),0.,ctr=ctr,rad=2.6); R.ob=keep; k=np.clip(m.mean(2)*3,0,1)[...,None]; hz=int(np.clip(H*(.5+(at[1])/span),0,H)); bg=np.full((H,px,3),232.); bg[hz:]=205; return (bg*(1-k)+18*k).astype(np.uint8)
        return mini.fxaa(mini.grade(R.frame(e,ctr,fov,px,H,li,0.,ctr=ctr,rad=2.6),ex,px,H))
ST=Stage()
def label(im,t,z=15): d=ImageDraw.Draw(im); d.text((7,5),t,fill=(240,200,100),font=FT(z),stroke_width=2,stroke_fill=(0,0,0)); return im
def frames_of(o,q,m):
    F=len(q)
    if 'frames' in o: return [int(x)%F if m['loop'] else min(int(x),F-1) for x in o['frames'].split(',')]
    n=int(o.get('n',8)); return [int(round(x)) for x in(np.linspace(0,F,n,endpoint=False) if m['loop'] else np.linspace(0,F-1,n))]
def sheet(out,cap,o):
    q,p,m=load(o['clip']); fr=frames_of(o,q,m); vs=o.get('views','side,front').split(','); px=int(o.get('size',300)); H=int(o.get('h',px)); span=float(o.get('span',3.3)); at=[float(x) for x in o.get('at','-.05,1.12').split(',')]; md=o.get('mode','clay'); cols=int(o.get('cols',len(fr))); rows=-(-len(fr)//cols); W=Image.new('RGB',(cols*(px+3),30+rows*len(vs)*(H+3)),(16,16,18)); inv={}
    for k,v in m['events'].items(): [inv.setdefault(x,[]).append(k) for x in v]
    for r,v in enumerate(vs):
        for i,f in enumerate(fr): a=Image.fromarray(ST.shot(md,q[f],p[f],m['speed']*f/30.,v,px,span,at,H)); label(a,'%d'%f+(' '+'/'.join(inv[f]) if f in inv and r==0 else '')); W.paste(a,((i%cols)*(px+3),30+(i//cols*len(vs)+r)*(H+3)))
    ImageDraw.Draw(W).text((8,5),cap,fill=(235,190,80),font=FT(17)); W.save(LOOK+out,quality=int(o.get('q',84))); print(out,W.size)
def many(out,cap,o):
    """one row per clip: clip=Walk,Run,...  n pictures each; blind=1 writes numbers instead of names, for a stranger who has to guess"""
    names=o['clip'].split(','); n=int(o.get('n',8)); px=int(o.get('size',200)); H=int(o.get('h',px)); span=float(o.get('span',3.4)); at=[float(x) for x in o.get('at','-.05,1.15').split(',')]; v=o.get('views','side'); md=o.get('mode','sil'); W=Image.new('RGB',(n*(px+3),30+len(names)*(H+3)),(16,16,18))
    for r,nm in enumerate(names):
        q,p,m=load(nm); fr=frames_of(dict(n=n),q,m)
        for i,f in enumerate(fr): a=Image.fromarray(ST.shot(md,q[f],p[f],m['speed']*f/30.,v,px,span,at,H)); label(a,(('%d'%(r+1) if 'blind' in o else nm) if i==0 else '%.2f'%(f/30.)),13); W.paste(a,(i*(px+3),30+r*(H+3)))
    ImageDraw.Draw(W).text((8,5),cap,fill=(235,190,80),font=FT(17)); W.save(LOOK+out,quality=int(o.get('q',84))); print(out,W.size)
def film(out,cap,o):
    names=o['clip'].split(','); vs=o.get('views','side,front').split(','); px=int(o.get('size',480)); H=int(o.get('h',px))//2*2; span=float(o.get('span',3.3)); at=[float(x) for x in o.get('at','-.05,1.12').split(',')]; md=o.get('mode','fur'); slow=int(o.get('slow',1)); W=px*len(vs); W=W//2*2; pr=None; tot=0
    for nm in names:
        q,p,m=load(nm); F=len(q); lp=int(o.get('loops',3)) if m['loop'] else 1; seq=[f%F for f in range(F*lp)] if m['loop'] else list(range(F))+[F-1]*8; seq=seq if not m['loop'] else seq[:int(float(o.get('secs',99))*30)]
        for c,f in enumerate(seq):
            a=Image.new('RGB',(W,H)); [a.paste(Image.fromarray(ST.shot(md,q[f],p[f],m['speed']*c/30.,v,px,span,at,H)),(i*px,0)) for i,v in enumerate(vs)]; label(a,'%s  %s  %.2f c'%(cap,nm,f/30.),18)
            if pr is None: pr=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pix_fmt','rgb24','-s','%dx%d'%(W,H),'-r','30','-i','-','-an','-c:v','libx264','-pix_fmt','yuv420p','-crf',o.get('crf','23'),'-movflags','+faststart',LOOK+out],stdin=subprocess.PIPE)
            [pr.stdin.write(np.asarray(a).tobytes()) for _ in range(slow)]; tot+=slow
    pr.stdin.close(); pr.wait(); print(out,tot,'frames')
def film_out(out,W,H,o): return subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pix_fmt','rgb24','-s','%dx%d'%(W,H),'-r','30','-i','-','-an','-c:v','libx264','-pix_fmt','yuv420p','-threads','2','-crf',o.get('crf','24'),'-movflags','+faststart',LOOK+out],stdin=subprocess.PIPE)
def nl(a,b,w): b=b*np.sign((a*b).sum(-1,keepdims=True)+1e-12); q=a*(1-w)+b*w; return q/np.linalg.norm(q,axis=-1,keepdims=True)
def story(out,cap,o):
    """clips one after the other with cross-fades, the way the Animator plays them, on a root that moves. play=Name@start:seconds:fade[:speed m/s[:turn deg]],...  ; dist= metres of the camera, turn=deg of the camera, follow=1 camera goes along"""
    A={}; P=[]; md=o.get('mode','fur')
    if md[:3]!='cpu': import mini
    W=int(o.get('size',640))//2*2; H=int(o.get('h',360))//2*2; T=0.; fps=30.
    for x in o['play'].split(','):
        n,r_=x.split('@'); f=[float(t) for t in r_.split(':')]; A.setdefault(n,load(n)); P.append(dict(n=n,off=f[0],t0=T,dur=f[1],fade=f[2],v=f[3] if len(f)>3 else A[n][2]['speed'],turn=f[4] if len(f)>4 else 0.,rate=f[5] if len(f)>5 else 1.,x=f[0]*30.)); T+=f[1]
    def at(s):                                      # pose of one clip at its own time s['x'] (frames)
        q,p,m=A[s['n']]; F=len(q); x=s['x']%F if m['loop'] else min(max(s['x'],0),F-1); i=int(x); j=(i+1)%F if m['loop'] else min(i+1,F-1); w=x-i; return nl(q[i],q[j],w),p[i]*(1-w)+p[j]*w
    def go(s,v): m=A[s['n']][2]; s['x']+=np.clip(v/m['speed'],.5,1.5) if m['speed'] else s['rate']          # a gait keeps step with the ground, as the blend tree does
    N=int(T*fps); y=np.zeros(3); yaw=0.; v=P[0]['v']; pr=None; k=0; cam=None; D=float(o.get('dist',5.)); ca=np.radians(float(o.get('turn',-35))); hz=float(o.get('z',1.1)); fo=np.radians(float(o.get('fov',34))); every=int(o.get('every',1)); shots=[]; pick=[int(x) for x in o['frames'].split(',')] if 'frames' in o else None; pa,pb=[int(x) for x in o['part'].split('/')] if 'part' in o else (0,1); lo_,hi_=N*pa//pb,N*(pa+1)//pb          # part=0/3: only this third, several processes share a film
    for f in range(N):
        t=f/fps
        while k+1<len(P) and t>=P[k+1]['t0']-1e-9: k+=1
        s=P[k]; q,p=at(s); w=np.clip((t-s['t0'])/max(s['fade'],1e-6),0,1)
        if k and w<1: q0,p0=at(P[k-1]); go(P[k-1],v); w=w*w*(3-2*w); q,p=nl(q0,q,w),p0*(1-w)+p*w
        go(s,v); v+=np.clip(s['v']-v,-14/fps*2,14/fps); yaw+=np.radians(s['turn'])/(s['dur']*fps); y=y+np.array((np.sin(yaw),-np.cos(yaw),0))*v/fps                # agent: 14 m/s2
        if (pick is not None and f not in pick) or not lo_<=f<hi_: continue
        from an_core import qv; L=rigkit.Rig().loc[0]; M=np.eye(4); M[:3,:3]=rigkit.qmat(q[None])[0,0]; M[:3,3]=p[0]; Z=np.eye(4); Z[0,0]=Z[1,1]=np.cos(yaw); Z[1,0]=np.sin(yaw); Z[0,1]=-np.sin(yaw); M=np.linalg.inv(L)@Z@L@M; q=q.copy(); p=p.copy(); q[0]=qv(M[None,:3,:3])[0]; p[0]=M[:3,3]          # the ground runs under the wolf, the camera stays with it
        if md[:3]=='cpu':
            DV['story']=(np.sin(ca),-np.cos(ca),float(o.get('up',.08))); im=ST.shot(md,q,p,-y[1],'story',W,2*D*np.tan(fo/2),(-.15,hz),H); im=label(Image.fromarray(im),'%s  %s  %.1f m/s'%(cap,s['n'],v),15)
            if pick is not None: shots.append(im); continue
            if pr is None: pr=film_out(out,W,H,o)
            pr.stdin.write(np.asarray(im).tobytes()); continue
        R,b,g=ST.get(md); b.pose(q,p); g.move(-y[1]); ctr=np.array((0,-.15,hz)); d=np.array((np.sin(ca),-np.cos(ca),float(o.get('up',.08)))); e=ctr+un(d)*D
        if md=='night': li=mini.light('night',e,ctr,dict(torch=float(o.get('torch',30.)),moon=float(o.get('moon',.10)),outer=float(o.get('outer',22)),inner=7)); im=mini.fxaa(mini.grade(R.frame(e,ctr,fo,W,H,li,0.,ctr=ctr,rad=2.6),1.2,W,H))
        else: li=mini.light('day',e,ctr,{}); li['sundir']=(-.55,-.75,.95); li['fog']=(.36,.42,.45,.004); im=mini.fxaa(mini.grade(R.frame(e,ctr,fo,W,H,li,0.,ctr=ctr,rad=2.6),1.25,W,H))
        im=label(Image.fromarray(im),'%s  %s  %.1f m/s'%(cap,s['n'],v),15)
        if pick is not None: shots.append(im); continue
        if pr is None: pr=film_out(out,W,H,o)
        pr.stdin.write(np.asarray(im).tobytes())
    if pick is not None: cols=int(o.get('cols',6)); rows=-(-len(shots)//cols); S=Image.new('RGB',(cols*(W+3),rows*(H+3)),(16,16,18)); [S.paste(a,((i%cols)*(W+3),(i//cols)*(H+3))) for i,a in enumerate(shots)]; S.save(LOOK+out,quality=84); print(out,S.size); return
    pr.stdin.close(); pr.wait(); print(out,N,'frames')
EDGE=[('Pelvis','Spine_01'),('Spine_01','Spine_02'),('Spine_02','Spine_03'),('Spine_03','Neck_01'),('Neck_01','Neck_02'),('Neck_02','Head'),('Head','@Head'),('Head','@Jaw')]+[('Tail_0%d'%k,'Tail_0%d'%(k+1)) for k in range(1,6)]+[('Tail_06','@Tail_06')]
SIDE=[('Spine_03','UpperArm'),('UpperArm','Forearm'),('Forearm','Hand'),('Hand','@Hand'),('@Hand','@Middle_02'),('Pelvis','Thigh'),('Thigh','Calf'),('Calf','Hock'),('Hock','Paw'),('Paw','@Toe_2')]
def world(q,p): R=rigkit.Rig(); M=np.array([R.fk(a,b) for a,b in zip(q,p)]); t=M[:,:,:3,3]+M[:,:,:3,1]*R.len[None,:,None]; return R,M[:,:,:3,3],t
def strobe(out,cap,o):
    from PIL import Image as I_; q,p,m=load(o['clip']); fr=frames_of(o,q,m); R,h,t=world(q,p); S=int(o.get('scale',150)); v=m['speed']; ax=o.get('view','side'); gap=float(o.get('gap',0 if v else 1.9)); st=np.array([v*f/30.+gap*i for i,f in enumerate(fr)]); W=int((st.max()+3.0)*S); Hh=int(2.75*S); im=I_.new('RGB',(W,Hh+30),(238,236,230)); d=ImageDraw.Draw(im); gz=Hh+30-int(.12*S); d.line((0,gz,W,gz),fill=(120,110,100),width=2)
    for k in range(int(W/S)+2): d.line((k*S,gz,k*S,gz+8),fill=(120,110,100),width=2)
    def P(name,i,s=''):
        n=name.lstrip('@')+s; a=(t if name[0]=='@' else h)[fr[i],R.ix[n]]; x=(-a[1] if ax=='side' else a[0]); return ((1.5+x+st[i])*S,gz-a[2]*S)
    for i in range(len(fr)):
        for s,c in(('_L',(70,110,190)),('_R',(200,70,45))):
            if s=='_R': [d.line((*P(a,i),*P(b,i)),fill=(40,40,44),width=4) for a,b in EDGE]
            for a,b in SIDE: a1=P(a,i,'' if a in('Pelvis','Spine_03') else s); d.line((*a1,*P(b,i,s)),fill=c,width=3)
        d.text((P('Pelvis',i)[0]-10,34),str(fr[i]),fill=(60,60,60),font=FT(14))
    d.text((8,5),cap,fill=(150,90,10),font=FT(17)); im.save(LOOK+out,quality=88); print(out,im.size)
def arcs(out,cap,o):        # side and front paths over one loop, dots at every frame: even spacing = even speed, clean ovals = no jerks
    q,p,m=load(o['clip']); R,h,t=world(q,p); S=int(o.get('scale',190)); W=int(3.6*S); H=int(2.9*S); im=Image.new('RGB',(2*W,H+30),(238,236,230)); d=ImageDraw.Draw(im); gz=H+30-int(.2*S); d.line((0,gz,2*W,gz),fill=(120,110,100),width=2); F=len(q); f0=int(o.get('pose',0)); lp=m['loop']
    for a in(0,1):
        X=lambda v:(1.8+(-v[1] if a==0 else v[0]))*S+a*W; Y=lambda v:gz-v[2]*S
        for s in('_L','_R'):
            for x,y in EDGE+[(u,w) for u,w in SIDE]:
                g=lambda n:(t if n[0]=='@' else h)[f0,R.ix[n.lstrip('@') if n.lstrip('@') in R.ix else n.lstrip('@')+s]]; d.line((X(g(x)),Y(g(x)),X(g(y)),Y(g(y))),fill=(180,178,172),width=3)
        for n,src,c in(('Hand_R',t,(200,70,45)),('Hand_L',t,(70,110,190)),('Toe_2_R',t,(230,120,40)),('Toe_2_L',t,(60,160,200)),('Head',t,(30,30,30)),('Pelvis',h,(120,40,140)),('UpperArm_R',h,(170,110,90)),('UpperArm_L',h,(110,120,170)),('Tail_06',t,(60,140,70))):
            Q=src[:,R.ix[n]];
            for f in range(F if lp else F-1): b=Q[(f+1)%F]; d.line((X(Q[f]),Y(Q[f]),X(b),Y(b)),fill=c,width=2)
            for f in range(F): x,y=X(Q[f]),Y(Q[f]); r=2.6; d.ellipse((x-r,y-r,x+r,y+r),fill=c)
    d.text((8,5),cap,fill=(150,90,10),font=FT(17)); im.save(LOOK+out,quality=90); print(out,im.size)
if __name__=='__main__':
    import time
    for j in sys.argv[1:]:
        t0=time.time(); a=j.split('|'); a[1]=a[1].replace('DRAFT','DRAFT:'); o=dict(x.split('=',1) for x in a[2:]); k=o.get('kind','film' if a[0].endswith('.mp4') else 'sheet'); dict(film=film,sheet=sheet,many=many,strobe=strobe,arcs=arcs,story=story)[k](a[0],a[1],o); print('   %s: %.1f s'%(a[0],time.time()-t0),flush=True)
