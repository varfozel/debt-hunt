# Field stone for the chimney of the cabin, from PolyHaven broken_wall (CC0): cooler, darker, sooty in the joints.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import numpy as np,glob,os
from PIL import Image
P=(DH_LIBRARY + '/polyhaven/textures/broken_wall/'); OUT=(DH_WORK + '/work/picture_lab/rock/out/')
print(os.listdir(P),os.listdir(P+'textures'))
f=lambda key: [x for x in glob.glob(P+'textures/*')+glob.glob(P+'*.png') if key in os.path.basename(x).lower()]
def lin(a): return np.where(a<=.04045,a/12.92,((a+.055)/1.055)**2.4)
def srgb(a): a=np.clip(a,0,1); return np.where(a<=.0031308,a*12.92,1.055*a**(1/2.4)-.055)
rd=lambda p,mode='RGB': np.asarray(Image.open(p).convert(mode).resize((1024,1024),1),np.float32)/255
c=lin(rd(f('diff')[0])); l=c@np.array([.2126,.7152,.0722]); print('mean',c.mean((0,1)))
arm=f('arm'); ao=rd(arm[0])[...,0] if arm else None
h=None
for k in f('disp'):
    i=Image.open(k); a=np.asarray(i,np.float32)
    if a.ndim==3: a=a[...,0]
    a=a/a.max(); h=np.asarray(Image.fromarray(a).resize((1024,1024),1))
if ao is None:
    from PIL import ImageFilter
    blur=np.asarray(Image.fromarray((h*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(14)),np.float32)/255; ao=np.clip(1-(blur-h)*3.2,.25,1)
print('occlusion',ao.mean(),'from','arm' if arm else 'height')
c=c*.55+l[...,None]*np.array([.98,1.0,1.02])*.45; c*=.085/ (c@np.array([.2126,.7152,.0722])).mean(); c*=(.35+.65*ao)[...,None]
im=lambda a: Image.fromarray((np.clip(a,0,1)*255+.5).astype(np.uint8))
im(srgb(c)).save(OUT+'Masonry_Albedo.jpg',quality=92,subsampling=0)
Image.open(f('nor_gl')[0]).convert('RGB').resize((1024,1024),1).save(OUT+'Masonry_Normal.jpg',quality=93,subsampling=0)
im(ao).resize((512,512),1).convert('RGB').save(OUT+'Masonry_Occlusion.jpg',quality=92); print([(x,os.path.getsize(OUT+x)//1024) for x in os.listdir(OUT)])
