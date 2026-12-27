# Portrait for the icon of the game: head three quarters from the front, night, amber eyes, one cold rim light, transparent ground. Drawn by the test renderer with the shaders of the game.
# MINI_CPU=1 python icon.py sheet OUT.jpg '[{"turn":14},...]'      several versions on dark and light ground with their small sizes, to choose from
# MINI_CPU=1 python icon.py OUT.png SIZE '{"turn":14,...}'         RGBA, colours not multiplied by the alpha
import sys,json,numpy as np,cv2; from mini import *
D0=dict(turn=14.,lift=-3.,fov=12.9,side=-1,dx=0.,dz=-.022,key=2.3,rim=.34,fill=1.,ex=1.,back=1.5,up=.28,keyx=.16,keyz=-.05)
def put(R,size=1024,x=2,**k):
    o={**D0,**k}; t=np.radians(o['turn']); l=np.radians(o['lift']); side=o['side']; d=np.array((np.sin(t)*np.cos(l),np.cos(t)*np.cos(l),np.sin(l))); r=np.array((-np.cos(t),np.sin(t),0.)); q=C0+np.array((.0,.62,.75))+r*(.045+o['dx'])+np.array((0,0,o['dz'])); D=2.3; e=q+d*D; fl=o['fill']
    sun=un(r*side*.62-d*o['back']+np.array((0,0,o['up']))); li=dict(sundir=sun,sun=np.array((.46,.70,1.))*15*o['rim'],up=np.array((.030,.046,.080))*fl,mid=np.array((.016,.023,.040))*fl,low=(.004,.005,.008),fog=(0,0,0,0),glow=sun,glowk=.10,spot=dict(pos=e+r*-side*o['keyx']+np.array((0,0,o['keyz'])),at=q+np.array((0,.05,-.02)),outer=30,inner=6,col=np.array((.86,.93,1.))*7.*o['key']))
    A=[]
    for c in((0,0,0),(1,1,1)): R.clear=c; A.append(np.minimum(R.frame(e,q,np.radians(o['fov']),size*x,size*x,li,0.),60.))
    al=np.clip(1-(A[1]-A[0]).mean(-1),0,1); sm=lambda a:cv2.resize(a.astype(f4),(size,size),interpolation=cv2.INTER_AREA); a=sm(A[0]); al=sm(al); del A          # what lets white through is not wolf
    g=np.minimum(np.maximum(a-.9,0),12.); s=size/512.; b=(cv2.GaussianBlur(g,(0,0),2.2*s)*.30+cv2.GaussianBlur(g,(0,0),9*s)*.22+cv2.GaussianBlur(g,(0,0),30*s)*.12)*al[...,None]; w=a+b          # the glow of the eyes stays inside him
    fw,fa=w.copy(),al.copy()          # colour of the hair ends goes on past the edge, so no dark seam appears on any ground
    for z in(1.2*s,5*s,24*s): bw,ba=cv2.GaussianBlur(w,(0,0),z),cv2.GaussianBlur(al,(0,0),z); m=(fa<.06)&(ba>1e-4); fw[m]=(bw/np.maximum(ba,1e-4)[...,None])[m]*.06; fa[m]=.06
    col=np.where(fa[...,None]>1e-4,fw/np.maximum(fa,1e-4)[...,None],0); rgb=np.clip(srgb(aces(col*1.35*o['ex'])),0,1); return np.dstack([(rgb*255+.5).astype(np.uint8),(al*255+.5).astype(np.uint8)])
def over(c,bg): a=c[...,3:]/255.; return (c[...,:3]*a+np.asarray(bg,float)*(1-a)+.5).astype(np.uint8)
def night(n): y,xx=np.mgrid[0:n,0:n]/(n-1.)*2-1; h=np.exp(-(((xx-.42)/.85)**2+((y+.30)/.90)**2)*1.5)[...,None]; return np.array((9,13,22))*(1-h)+np.array((44,66,104))*h
def wolf():
    R=Mini(); p=HERE+'../look/_mask_icon.png'; m=np.asarray(Image.open(HERE+'tex/T_Body_MaskMap.png').convert('RGBA')).copy(); f=np.clip((m[...,2].astype(f4)/255-.14)/.16,0,1); m[...,3]=(m[...,3]*(1-.50*f)+.5).astype(np.uint8); Image.fromarray(m,'RGBA').save(p,compress_level=1); R.T['tex/T_Body_MaskMap.png',False]=R.tex(p)          # gums less like glass: a soft sheen instead of the mirror image of the lamp
    import cw; from scipy.ndimage import binary_dilation; g=np.load(HERE+'data/body3.npz'); pt=g['tpart'].astype(str); b=np.asarray(Image.open(HERE+'tex/T_Body_Obsidian_BaseColor.png').convert('RGB')).astype(f4)[::-1].copy(); S=b.shape[0]          # portrait only: a darker, wetter tongue and threads of drool that do not look like scratches
    for part,k in(('tongue',.60),('drool',.38)): T=g['tri'][pt==part][:,:,1]; i=cw.raster((g['uv'][T]*S).astype(f4),np.ones((len(T),3,1),f4),S,S)[1]>=0; b[binary_dilation(i,iterations=3)]*=k
    p=HERE+'../look/_base_icon.png'; Image.fromarray((b[::-1]+.5).astype(np.uint8)).save(p,compress_level=1); R.T['tex/T_Body_Obsidian_BaseColor.png',True]=R.tex(p,True)
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components; q=dict(np.load(HERE+'data/locks0.npz')); v=q['v'].astype(float); t=q['t']; lb=g['tlabel'].astype(str); V_=g['v'].astype(float); n=len(v); L=connected_components(coo_matrix((np.ones(2*len(t)),(np.r_[t[:,0],t[:,1]],np.r_[t[:,1],t[:,2]])),(n,n)),False)[1]; h=q['c'][:,0].astype(float); m=L.max()+1; lo=np.full(m,9.); np.minimum.at(lo,L,h); w=(h<=lo[L]+1e-3).astype(float); root=np.stack([np.bincount(L,v[:,k]*w,m)/np.maximum(np.bincount(L,w,m),1) for k in range(3)],1)
    E=[V_[np.unique(g['tri'][:,:,0][np.char.startswith(lb,'earout'+z)])] for z in 'LR']; tip=np.array([e[e[:,2].argmax()] for e in E]); base=np.array([e[e[:,2].argsort()[:40]].mean(0) for e in E]); print('ear tips',tip.round(3).tolist(),'bases',base.round(3).tolist())          # portrait only: the crest between and behind the ears is cut short, so that the ears stand free
    d=np.min([np.linalg.norm((root-b_)*[1,.55,1],axis=1) for b_ in base]+[np.linalg.norm((root-(base[0]+base[1])/2)*[1,.55,1],axis=1)],0); f=.30+.70*np.clip((d-.13)/.14,0,1); f=np.where(root[:,2]>base[:,2].min()-.10,f,1.); v=root[L]+(v-root[L])*f[L][:,None]; q['v']=v.astype(np.float32); np.savez(HERE+'data/_locks_icon.npz',**q); print('guard hairs cut short',int((f<.95).sum()),'of',m)
    Wolf(R,dict(locksfile='data/_locks_icon.npz',eyep=dict(Glow=6.5,Shine=1.6,GlowFar=0.),skinp=dict(Knee=.10,Back=1.6,Sub=1.),fur=dict(Spec=.036,Back=3.0,SkyRim=1.8,Frost=.12,Knee=.10))); return R
if __name__=='__main__':
    R=wolf(); from PIL import ImageDraw
    if sys.argv[1]=='sheet':
        W_=[]
        for c in json.loads(sys.argv[3]):
            n=int(c.pop('n',480)); p=put(R,size=n,x=2,**c); a=over(p,night(n)); k=np.full((n+136,2*n,3),16,np.uint8); k[:n,:n]=a; k[:n,n:]=over(p,(205,198,186)); x=4
            for s in(64,48,32,24,16): k[n+4:n+4+s,x:x+s]=cv2.resize(a,(s,s),interpolation=cv2.INTER_AREA); x+=s+6
            k[n+4:n+132,300:428]=cv2.resize(cv2.resize(a,(32,32),interpolation=cv2.INTER_AREA),(128,128),interpolation=cv2.INTER_NEAREST); im=Image.fromarray(k); ImageDraw.Draw(im).text((440,n+110),json.dumps(c)[:70],fill=(220,190,90)); W_.append(np.asarray(im))
        Image.fromarray(np.vstack(W_)).save(sys.argv[2],quality=93)
    else: Image.fromarray(put(R,size=int(sys.argv[2]),x=2,**json.loads(sys.argv[3] if len(sys.argv)>3 else '{}')),'RGBA').save(sys.argv[1])
    print('icon ok',R.gpu)
