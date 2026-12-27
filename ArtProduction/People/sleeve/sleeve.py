# sleeve.py: the rust denim of the first person's arms (Arms_1) and of the jacket on his body (Debtor_1_Body) becomes a checked wool flannel, blue-grey with
# a pale line. Gloves, leather, trousers, stitches of the UV layout, masks and normals stay. Out: work/people2_in/Assets/... , same names, the .meta stay the old ones.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import numpy as np,os
from PIL import Image,ImageFilter
S=(DH_PROJECT + '/Assets/Art/Production/People/Source/'); O=(DH_WORK + '/work/people2_in/Assets/Art/Production/People/Source/'); os.makedirs(O,exist_ok=True)
W=(DH_WORK + '/people/sleeve/out/'); os.makedirs(W,exist_ok=True)
lin=lambda c:np.array(c,float)/255
rng=np.random.default_rng(5)
def blur(a,r): return np.asarray(Image.fromarray((np.clip(a,0,1)*255).astype('uint8')).filter(ImageFilter.GaussianBlur(r))).astype(float)/255
def box(a,r): return np.asarray(Image.fromarray((np.clip(a,0,1)*255).astype('uint8')).filter(ImageFilter.BoxBlur(r))).astype(float)/255
def do(name,cm,skip=(),only=None,hot=23.5,least=.34,dim=.13):
    im=Image.open(S+name+'_Albedo.png'); a=np.asarray(im).astype(float)/255; rgb=a[...,:3]; h,w=rgb.shape[:2]
    mx,mn=rgb.max(2),rgb.min(2); sat=(mx-mn)/np.maximum(mx,.01); r,g,b=rgb[...,0],rgb[...,1],rgb[...,2]
    hue=60*(g-b)/np.maximum(mx-mn,.001)                         # only reds: r is the largest
    m=((r>=g)&(g>=b-.02)&(hue<hot)&(sat>least)&(mx>dim)).astype(float)
    m=box(m,6); m=np.clip((m-.45)/.1,0,1)                        # small islands of dirt and seams go with their neighbours
    for x0,y0,x1,y1 in skip: m[int(y0*h/1100):int(y1*h/1100),int(x0*w/1100):int(x1*w/1100)]=0
    if only:
        keep=np.zeros_like(m)
        for x0,y0,x1,y1 in only: keep[int(y0*h/1100):int(y1*h/1100),int(x0*w/1100):int(x1*w/1100)]=1
        m*=keep
    m=blur(m,1.2)
    y,x=np.mgrid[0:h,0:w].astype(float)
    # 4.6 cm to a repeat; both ways the same yarns: a wide dark band, a pale line in the middle of the light part
    p=4.6*cm
    def yarn(t):
        u=(t/p)%1; e=.035
        dark=np.clip((np.minimum(u,.42-u)+e/2)/e,0,1); line=np.clip(1-np.abs(u-.71)/.022+.4,0,1)
        return dark,line
    wob=(blur(rng.random((h,w)),9)-.5)*cm*2.2
    dx,lx=yarn(x+wob); dy,ly=yarn(y+wob.T if h==w else y)
    base,deep,pale=lin((80,86,86)),lin((36,41,44)),lin((136,130,112))
    twill=.5+.32*np.sign(np.sin((x+y)*np.pi/max(3,cm*.2)))                               # over and under: which way of the yarn lies on top
    dk=twill*dx+(1-twill)*dy; ln=twill*lx+(1-twill)*ly
    c=base*(1-dk[...,None])+deep*dk[...,None]; c=c*(1-.75*ln[...,None])+pale*(.75*ln[...,None])
    # folds and wear of the old cloth, without its colour; its hue never comes back
    L=rgb@np.array([.3,.59,.11]); wide=blur(L,40)/np.maximum(blur(np.ones_like(L)*.999,40),.01)
    med=np.median(L[m>.9]); fold=np.clip(L/med,.35,1.5)**.8
    nap=1+(blur(rng.random((h,w)),.8)-.5)*.55+(blur(rng.random((h,w)),2.5)-.5)*.5
    out=np.clip(c*fold[...,None]*nap[...,None],0,1)
    res=rgb*(1-m[...,None])+out*m[...,None]
    if a.shape[2]==4: res=np.dstack([res,a[...,3]])
    f=Image.fromarray((np.clip(res,0,1)*255+.5).astype('uint8')); f.save(O+name+'_Albedo.png'); f.save(W+name+'_Albedo.png')
    f.convert('RGB').resize((1100,1100),Image.LANCZOS).save(W+name+'.jpg',quality=88)
    print(name,'cloth',round(float(m.mean()),3),'median',round(float(med),3),'new mean',(res[...,:3][m>.9].mean(0)*255).round())
do('Arms_1',27,only=((0,0,378,395),(285,715,447,1100),(764,1040,1100,1100),(1036,825,1100,1100),(965,0,1100,140)))
do('Debtor_1_Body',12.5,skip=((484,400,700,900),(205,870,610,945)),hot=27,least=.2,dim=.1)
