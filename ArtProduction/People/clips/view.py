"""Contact sheets of motion with the bare mannequins, own renderer (view.dll). Left limbs bluish, right limbs reddish."""
import ctypes as C,numpy as np,os
from PIL import Image,ImageDraw
from core import *
_d=C.CDLL(os.path.join(HERE,'view.dll')); _p=lambda a:a.ctypes.data_as(C.c_void_p); THREADS=int(os.environ.get('THREADS','3'))
_man={}
def body(cid):
    if cid not in _man:
        z=mannequin(cid); F=np.ascontiguousarray(np.concatenate([z['F'][:,[0,1,2]],z['F'][:,[0,2,3]]]),np.int32); W=z['W']; col=np.tile(np.array([.62,.60,.57]),(len(z['V']),1)); l=np.array([n.startswith('Left') for n in NAMES]); r=np.array([n.startswith('Right') for n in NAMES]); col+=W[:,l].sum(1)[:,None]*(np.array([.30,.45,.66])-col)+W[:,r].sum(1)[:,None]*(np.array([.72,.40,.28])-np.array([.62,.60,.57]))
        ft=np.array(['Foot' in n or 'Toes' in n for n in NAMES]); col*=(1-.45*W[:,ft].sum(1))[:,None]; z['T']=F; z['C']=np.ascontiguousarray(col,np.float32); _man[cid]=z
    return _man[cid]
def camera(az,el,at,h,W,H,far=9.):
    """az 0 = from the front, 90 = from the person's left, 180 = from behind; h = metres shown over the picture height"""
    a,e=np.radians(az),np.radians(el); f=-np.array([np.sin(a)*np.cos(e),-np.cos(a)*np.cos(e),np.sin(e)]); r=unit(np.cross(f,Z)); d=np.cross(f,r); at=np.asarray(at,float); return np.concatenate([r,d,f,at-f*far,[H/h*far,0,W/2,H/2]]).astype(np.float32)
def shots(V,F,Cc,cams,W,H,ground,bg=(.34,.37,.41),S=2):
    V=np.ascontiguousarray(V,np.float32); m=len(V); out=np.empty((m,H,W,3),np.uint8); cams=np.ascontiguousarray(cams,np.float32); g=np.ascontiguousarray(ground,np.float32); b=np.array(bg,np.float32); F=np.ascontiguousarray(F,np.int32); Cc=np.ascontiguousarray(Cc,np.float32); _d.shots(m,_p(V),V.shape[1],_p(F),len(F),_p(Cc),_p(cams),W,H,S,_p(g),_p(b),THREADS,_p(out)); return out
VIEWS=dict(side=(90,4),front=(0,4),back=(180,4),right=(270,4),quarter=(35,12),behind=(205,10),top=(0,89))
def sheet(out,tr,frames,views=('side','front','back'),cell=(190,330),h=None,travel=None,labels=None,cols=None,title='',at=None,follow=False,quality=84,extra=None):
    """one row per view, one column per frame. travel: (n,2) movement of the ground under the body"""
    z=body(tr.P.id); fr=np.asarray(frames,int); V=skin(pick(tr,fr),z); W,H=cell; h=h or tr.P.height*1.13; ims=[]
    if extra: V=np.concatenate([V,extra[0][fr]],1); z=dict(T=np.concatenate([z['T'],extra[1]+V.shape[1]-extra[0].shape[1]]).astype(np.int32),C=np.concatenate([z['C'],extra[2]]).astype(np.float32))
    for v in views:
        az,el=VIEWS[v] if isinstance(v,str) else v; c=[]
        for i,f in enumerate(fr): o=np.array(at if at is not None else [0,0,h/2-.06],float); o[:2]+=(tr.root[f,:2] if follow else 0); c.append(camera(az,el,o,h,W,H))
        g=np.zeros((len(fr),3)); g[:,:2]=0 if travel is None else np.asarray(travel)[fr]; ims.append(shots(V,z['T'],z['C'],np.stack(c),W,H,g))
    cols=cols or len(fr); rows=(len(fr)+cols-1)//cols; S=Image.new('RGB',(cols*W,rows*len(views)*H+16),(20,20,20)); d=ImageDraw.Draw(S); d.text((4,2),title,fill=(255,255,255))
    for j,im in enumerate(ims):
        for i in range(len(fr)):
            x,y=(i%cols)*W,((i//cols)*len(views)+j)*H+16; S.paste(Image.fromarray(im[i]),(x,y))
            if j==0: d.text((x+4,y+3),str(labels[i] if labels is not None else fr[i]),fill=(255,255,255))
    S.save(out,quality=quality); return S
def chrono(out,tr,frames,step,az=90,el=3,size=(1500,430),h=None,title=''):
    """pictures of one movement laid along the ground as in Marey's plates: step (n,2) = path of the person over the ground"""
    z=body(tr.P.id); fr=np.asarray(frames,int); V=skin(pick(tr,fr),z); p=np.asarray(step)[fr]; V[...,:2]+=p[:,None]; nv=V.shape[1]; h=h or tr.P.height*1.15; W,H=size; m=len(fr); F=np.concatenate([z['T']+i*nv for i in range(m)]).astype(np.int32); C_=np.concatenate([z['C']]*m).astype(np.float32); at=np.array([p[:,0].mean(),p[:,1].mean(),h/2-.08]); im=shots(V.reshape(1,-1,3),F,C_,camera(az,el,at,h,W,H,30.)[None],W,H,np.zeros((1,3)))[0]
    S=Image.fromarray(im); ImageDraw.Draw(S).text((4,2),title,fill=(255,255,255)); S.save(out,quality=84); return S
def plot(out,panels,size=(300,190),cols=5):
    """panels: (title, [(x, y, colour), ...], (ymin, ymax) or None)"""
    W,H=size; rows=(len(panels)+cols-1)//cols; S=Image.new('RGB',(cols*W,rows*H),(24,24,26)); d=ImageDraw.Draw(S)
    for i,(t,ls,yl) in enumerate(panels):
        ox,oy=(i%cols)*W,(i//cols)*H; ys=np.concatenate([np.asarray(l[1],float).ravel() for l in ls]); a,b=yl if yl else (ys.min(),ys.max()); 
        if b-a<1e-6: a,b=a-1,b+1
        if not yl: q=(b-a)*.08; a,b=a-q,b+q
        xs=np.concatenate([np.asarray(l[0],float).ravel() for l in ls]); u,v=xs.min(),xs.max(); px=lambda x:ox+34+(np.asarray(x,float)-u)/(v-u)*(W-42); py=lambda y:oy+H-14-(np.asarray(y,float)-a)/(b-a)*(H-32); d.rectangle((ox+34,oy+18,ox+W-8,oy+H-14),outline=(70,70,74))
        st=10**np.floor(np.log10((b-a)/2)); st*=5 if (b-a)/st>10 else 2 if (b-a)/st>5 else 1
        for g in np.arange(np.ceil(a/st)*st,b,st): y=float(py(g)); d.line((ox+34,y,ox+W-8,y),fill=(50,50,54)); d.text((ox+2,y-6),('%g'%round(g,4)),fill=(150,150,150))
        for l in ls: d.line(list(zip(px(l[0]).tolist(),np.clip(py(l[1]),oy+18,oy+H-14).tolist())),fill=l[2],width=2 if len(l)<4 else l[3])
        d.text((ox+36,oy+4),t,fill=(235,235,235))
    S.save(out,quality=88)
def film(out,tr,az=60,el=8,size=(360,480),h=None,travel=None,fps=30,loops=1):
    """short mp4 through ffmpeg"""
    import subprocess
    z=body(tr.P.id); V=skin(tr,z); W,H=size; h=h or tr.P.height*1.15; g=np.zeros((tr.n,3)); g[:,:2]=0 if travel is None else travel; im=shots(V,z['T'],z['C'],np.stack([camera(az,el,[0,0,h/2-.05],h,W,H)]*tr.n),W,H,g); p=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r',str(fps),'-i','-','-pix_fmt','yuv420p','-crf','23',out],stdin=subprocess.PIPE); p.stdin.write(np.concatenate([im]*loops).tobytes()); p.stdin.close(); p.wait()
