"""Makes the undergrowth: textures (paint), meshes, materials, the list Undergrowth.asset and one raw file for the test copy of the game.
   build.py [meshes] [paint]      runs on the PC, small"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import os,re,struct,sys,time,json,hashlib
import numpy as np
from PIL import Image
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from shapes import *
R=(DH_WORK + '/'); HERE=R+'work/forest_lab/'; OUT=R+'work/forest_fix/Assets/Art/Forest/'; RAW=HERE+'raw/'; LOOK=(DH_PROJECT + '/Assets/Art/VisualPrototype/Canopy/'); BASE=R+'work/picture_lab/rock/base/'
os.makedirs(OUT+'Resources',exist_ok=True); os.makedirs(RAW,exist_ok=True); t0=time.time(); say=lambda *a: print('%5.1f s'%(time.time()-t0),*a,flush=True)
GUIDS=HERE+'guids.json'; guids=json.load(open(GUIDS)) if os.path.exists(GUIDS) else {}
def guid(name):
    if name not in guids: guids[name]=os.urandom(16).hex(); json.dump(guids,open(GUIDS,'w'),indent=1)
    return guids[name]

# ---------------------------------------------------------------- textures
def lin(a): return np.where(a<=.04045,a/12.92,((a+.055)/1.055)**2.4).astype(np.float32)
def srgb(a): a=np.clip(a,0,1); return np.where(a<=.0031308,a*12.92,1.055*a**(1/2.4)-.055)
def load(p,size,mode='RGB'):
    i=Image.open(p)
    if i.mode.startswith('I'): a=np.asarray(i,np.float32); a=a/65535 if a.max()>255 else a/255; return np.asarray(Image.fromarray(a).resize((size,size),1),np.float32)
    return np.asarray(i.convert(mode).resize((size,size),1),np.float32)/255
def fit(x,a,b): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def mix(a,b,t): t=np.asarray(t); return a+(b-a)*(t[...,None] if np.ndim(a)>np.ndim(t) else t)
def lum(c): return c@np.array([.2126,.7152,.0722],np.float32)
# Noise that repeats at the edges. sx, sy: size of its spots in texels.
def noise(rng,h,w,sy,sx):
    f=np.fft.rfft2(rng.normal(size=(h,w))); y=np.fft.fftfreq(h)[:,None]; x=np.fft.rfftfreq(w)[None]; a=np.fft.irfft2(f*np.exp(-2*np.pi**2*((y*sy)**2+(x*sx)**2)),(h,w)); return (a/a.std()).astype(np.float32)
def normal(h,k):
    gx=(np.roll(h,-1,1)-np.roll(h,1,1))*k; gy=(np.roll(h,-1,0)-np.roll(h,1,0))*k; n=np.stack([-gx,gy,np.ones_like(h)],-1); return n/np.linalg.norm(n,axis=2,keepdims=True)
def flat(n): return n*.5+.5
def save(name,a,q=93): Image.fromarray((np.clip(a,0,1)*255+.5).astype(np.uint8)).save(OUT+name,quality=q,subsampling=0)
def blend(n1,n2,t): n=mix(n1,n2,t); return n/np.maximum(1e-6,np.linalg.norm(n,axis=2,keepdims=True))

def paint():
    S=1024; rng=np.random.default_rng(23); A=(DH_LIBRARY + '/ambientcg/materials/'); f=lambda m,k,s=S,mode='RGB': load(A+f'{m}/{m}_2K-JPG_{k}.jpg',s,mode)
    # An old trunk: u runs once around, u=0 is on top, where the moss sits.
    bark=lin(f('Bark016','Color')); bh=f('Bark016','Displacement',S,'L'); bn=f('Bark016','NormalGL')*2-1; bo=f('Bark016','AmbientOcclusion',S,'L')
    tile=lambda a: np.tile(a,(2,2)+(1,)*(a.ndim-2)); half=S//2; mc=tile(lin(f('Moss001','Color',half))); mh=tile(f('Moss001','Displacement',half,'L')); mn=tile(f('Moss001','NormalGL',half)*2-1); mo=tile(f('Moss001','AmbientOcclusion',half,'L'))
    u=(np.arange(S)+.5)/S; top=np.cos(2*np.pi*u)[None]; cover=.80*top+.17*noise(rng,S,S,60,42)+.12*noise(rng,S,S,14,12)+.60*(bh-bh.mean()); m=fit(cover,.10,.46); thin=fit(cover,-.45,.15)
    grey=lum(bark); bark=np.stack([grey*1.26,grey*.98,grey*.70],-1)*(.060/grey.mean()); bark=mix(bark,bark*np.array((.86,1.06,.60),np.float32),thin*.8)
    g=lum(mc); mc=mix(mc,np.stack([g*.95,g*1.05,g*.55],-1),.55); mc*=(.052/lum(mc).mean()); mc*=(1+.22*np.clip(noise(rng,S,S,26,26),-2,2))[...,None]; old=fit(noise(rng,S,S,40,40),.6,1.8); mc=mix(mc,mc*np.array((1.7,1.15,.8),np.float32),old*.6)
    c=mix(bark,mc,m)*(1-.45*fit(m,.02,.3)*(1-m))[...,None]; save('MossLog_Albedo.jpg',srgb(c))
    save('MossLog_Normal.jpg',flat(blend(blend(bn,mn,m),normal(m,26.),.25))); save('MossLog_Occlusion.jpg',np.repeat((mix(bo,.35+.65*mo,m)*(1-.3*fit(m,.02,.3)*(1-m)))[...,None],3,2)); say('moss',float(m.mean()),lum(c).mean())
    # Atlas: rings of a sawn trunk, long splinters, earth between roots, bark of a birch. Rows run upwards in uv, downwards in the picture.
    H=S//2; C=np.zeros((S,S,3),np.float32); N=np.zeros((S,S,3),np.float32); N[...,2]=1; O=np.ones((S,S),np.float32)
    def put(cx,cy,c,n,o): y=S-H*(cy+1); x=H*cx; C[y:y+H,x:x+H]=c; N[y:y+H,x:x+H]=n; O[y:y+H,x:x+H]=o
    e=Image.open(A+'TreeEnd002/TreeEnd002_2K-JPG_Color.jpg').convert('RGB'); a=np.asarray(Image.open(A+'TreeEnd002/TreeEnd002_2K-JPG_Opacity.jpg').convert('L')); ys,xs=np.nonzero(a>128); box=(xs.min(),ys.min(),xs.max(),ys.max()); say('rings lie at',box,a.shape)
    cut=lambda k,mode: np.asarray(Image.open(A+f'TreeEnd002/TreeEnd002_2K-JPG_{k}.jpg').convert(mode).resize((2048,2048)).crop(box).resize((H,H),1),np.float32)/255
    rc=lin(cut('Color','RGB')); rn=cut('NormalGL','RGB')*2-1; y,x=np.mgrid[0:H,0:H]; r=np.hypot(x-H/2+.5,y-H/2+.5)/(H/2); g=lum(rc); rc=mix(rc,np.stack([g*1.24,g*.95,g*.64],-1),.60); rc*=(.110/lum(rc)[r<.8].mean()); rc=mix(rc,np.full_like(rc,(.045,.037,.03)),fit(r,.90,.97)); rn[r>.96]=(0,0,1); rc*=(1-.25*fit(noise(rng,H,H,40,40),.3,1.4))[...,None]; put(0,0,rc,rn,1-.35*fit(r,.8,1))
    s=.60*noise(rng,H,H,90,.9)+.42*noise(rng,H,H,60,2.2)+.25*noise(rng,H,H,150,6); d=fit(s,-1.6,1.5); wood=mix(np.full((H,H,3),(.060,.043,.029),np.float32),np.full((H,H,3),(.190,.137,.086),np.float32),d); v=(np.arange(H)[::-1]/H)[:,None]; old=fit(noise(rng,H,H,60,16)*.4+v*1.1-.35,0,1); wood=mix(wood,lum(wood)[...,None]*np.array((1.22,.95,.66),np.float32),.30+.35*(1-old)); put(1,0,wood,normal(s,.55),.45+.55*d)
    q=(DH_LIBRARY + '/polyhaven/textures/excavated_soil_wall/'); tx=q+'textures/'; names=os.listdir(tx); pick=lambda k: next(tx+n for n in names if k in n); soil=lin(load(pick('diff'),H)); g=lum(soil); soil=np.stack([g*1.42,g,g*.62],-1)*(.021/g.mean()); sh=noise(rng,H,H,5,5)+noise(rng,H,H,16,16)*1.6; roots=np.zeros((H,H),np.float32)
    for i in range(80):     # fine roots: dark lines that wander
        p=rng.uniform(0,H,2); w=rng.uniform(0,6.28); k=rng.uniform(.7,2.0)
        for j in range(rng.integers(60,220)):
            w+=rng.normal()*.10; p=p+np.array((math.sin(w),math.cos(w)))*1.6; yy,xx=np.mgrid[-5:6,-5:6]; b=np.exp(-(yy**2+xx**2)/(2*k*k)); iy=(int(p[0])+yy)%H; ix=(int(p[1])+xx)%H; roots[iy,ix]=np.maximum(roots[iy,ix],b)
    soil=mix(soil,np.full((H,H,3),(.115,.080,.050),np.float32),roots*.6)*(1+.10*np.clip(sh/3,-1,1))[...,None]; put(0,1,soil,normal(sh*.14+roots*1.2,.5),np.clip(.62+.38*fit(sh,-2,1.2)+roots*.2,0,1))
    y,x=np.mgrid[0:H,0:H]/H; base=.30+.045*noise(rng,H,H,50,30)+.025*noise(rng,H,H,2,14); b=np.stack([base*1.0,base*.965,base*.90],-1); dash=np.zeros((H,H),np.float32)
    for i in range(330):
        cy,cx=rng.uniform(0,H,2); l=rng.uniform(5,46)*(1 if rng.random()<.8 else 2.2); t=rng.uniform(.7,2.0); dy=(np.arange(H)-cy+H/2)%H-H/2; dx=(np.arange(H)-cx+H/2)%H-H/2; j=np.abs(dy)<8; k=np.abs(dx)<l*1.4; dash[np.ix_(j,k)]=np.maximum(dash[np.ix_(j,k)],np.exp(-(dy[j][:,None]/t)**2-np.clip(np.abs(dx[k][None])/l,0,9)**6))
    scar=fit(noise(rng,H,H,20,34)+.5*noise(rng,H,H,5,9),1.45,2.3); b=mix(b,np.full((H,H,3),(.035,.030,.027),np.float32),np.maximum(dash*.86,scar)); peel=fit(noise(rng,H,H,9,60),1.2,2.0); b=mix(b,np.full((H,H,3),(.30,.20,.135),np.float32),peel*.55*(1-scar)); alga=fit(noise(rng,H,H,60,60),.2,1.8); b=mix(b,b*np.array((.68,.78,.55),np.float32),alga*.7); put(1,1,b,normal(-dash*1.2-scar*2.2+peel*.6,.7),1-.45*scar-.2*dash)
    save('Deadwood_Albedo.jpg',srgb(C)); save('Deadwood_Normal.jpg',flat(N)); save('Deadwood_Occlusion.jpg',np.repeat(O[...,None],3,2)); say('atlas')
    for n,b,size in (('MossLog_Albedo','albedo',1024),('MossLog_Normal','normal',1024),('MossLog_Occlusion','mask',512),('Deadwood_Albedo','albedo',1024),('Deadwood_Normal','normal',1024),('Deadwood_Occlusion','mask',512)):
        t=open(BASE+b+'.meta').read(); t,k=re.subn(r'(?m)^guid: \w+','guid: '+guid(n+'.jpg'),t); assert k==1; t=re.sub(r'maxTextureSize: \d+','maxTextureSize: %d'%size,t); open(OUT+n+'.jpg.meta','w',newline='\n').write(t)

# ---------------------------------------------------------------- materials: copies of Lichen (wood) and Needles0 (dry sprays). No new keywords.
BARK=('aa9bef61b2aaee640815e1f631e4fa94','266a161225babad43bd2eba4a8050a97','a2f683a4917ffd94c99f7cd95e33cd7a')
WOOD={'Deadbark':(BARK,(.62,.56,.49),1.3),'Twigs':(BARK,(.40,.345,.31),.9),'Mossbark':(('MossLog_Albedo.jpg','MossLog_Normal.jpg','MossLog_Occlusion.jpg'),(1,1,1),1.),'Heartwood':(('Deadwood_Albedo.jpg','Deadwood_Normal.jpg','Deadwood_Occlusion.jpg'),(1,1,1),1.)}
CANOPY={'Spruce0':'Needles0','Spruce1':'Needles1','Spruce2':'Needles2','Pine0':'Needles3','Pine1':'Needles4','Stem':'Cambium'}
DRY=(.74,.575,.45)
def materials():
    ids={k:re.search(r'guid: (\w+)',open(LOOK+v+'.mat.meta').read())[1] for k,v in CANOPY.items()}
    for name,(tex,colour,bump) in WOOD.items():
        t=open(LOOK+'Lichen.mat',encoding='utf-8').read().replace('\r\n','\n'); t=t.replace('m_Name: Lichen','m_Name: '+name)
        for slot,g in (('_BaseMap',tex[0]),('_MainTex',tex[0]),('_BumpMap',tex[1]),('_OcclusionMap',tex[2])):
            t,k=re.subn(r'(    - %s:\n        m_Texture: \{fileID: 2800000, guid: )\w+'%slot,lambda m: m[1]+(g if '.' not in g else guid(g)),t); assert k==1,(name,slot,k)
        for c in ('_BaseColor','_Color'): t,k=re.subn(r'(?m)^(    - %s: )\{.*\}'%c,lambda m: m[1]+'{r: %g, g: %g, b: %g, a: 1}'%colour,t); assert k==1
        t,k=re.subn(r'(?m)^(    - _BumpScale: ).*',lambda m: m[1]+'%g'%bump,t); assert k==1
        t,k=re.subn(r'--- !u!114 &-?\d+','--- !u!114 &-%d'%(int(hashlib.md5(name.encode()).hexdigest()[:15],16)),t); assert k==1
        write(name+'.mat',t); ids[name]=guid(name+'.mat')
    t=open(LOOK+'Needles0.mat',encoding='utf-8').read().replace('\r\n','\n'); t=t.replace('m_Name: Needles0','m_Name: DryNeedles')
    for c in ('_BaseColor','_Color'): t,k=re.subn(r'(?m)^(    - %s: )\{.*\}'%c,lambda m: m[1]+'{r: %g, g: %g, b: %g, a: 1}'%DRY,t); assert k==1
    t=re.sub(r'--- !u!114 &-?\d+','--- !u!114 &-%d'%(int(hashlib.md5(b'Dry').hexdigest()[:15],16)),t); write('DryNeedles.mat',t); ids['Dry']=guid('DryNeedles.mat'); return ids
def write(name,text,main=2100000):
    open(OUT+name,'w',newline='\n',encoding='utf-8').write(text); open(OUT+name+'.meta','w',newline='\n').write('fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: %d\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'%(guid(name.split('/')[-1]),main))

# ---------------------------------------------------------------- shapes. unit: metres of one step of the mesh. The needle shader reads the crown of a
# grown tree from the coordinates, so a young one is stored fourteen steps high whatever its height.
def level(a,b): return lambda s: a+(b-a)*s
def beam(a,b,ra,rb,sides=4): return dict(a=a,b=b,ra=ra,rb=rb,sides=sides)
def tree(seed,H,R,needles,pine=False,dead=False): return dict(make=lambda l: conifer(seed,H,R,l,needles,'Deadbark' if dead else 'Stem',pine,dead),unit=H/14,reach=(13,42,135),beams=[])
def lying(seed,L,r0,r1,mat,y0,y1,reach=(14,45,135),**k): return dict(make=lambda l: trunk(seed,L,r0,r1,l,mat,level(y0,y1),**k)[0],unit=1,reach=reach,beams=[beam((-L/2+.05,y0,0),(L/2-.15,y1,0),r0*.95,r1*.95)])
KINDS={
 'FirTall':tree(11,2.6,.98,'Spruce0'),'FirBroad':tree(12,1.75,.86,'Spruce1'),'FirSmall':tree(13,1.1,.62,'Spruce2'),'PineTall':tree(21,2.5,.80,'Pine1',True),'PineSmall':tree(22,1.45,.60,'Pine0',True),'FirDead':tree(14,2.0,.70,'Dry',False,True),
 'Fallen':lying(31,7.2,.25,.11,'Deadbark',.19,.12,crown=6,stub=11),
 'Mossy':lying(32,5.4,.34,.27,'Mossbark',.20,.15,hollow=True,stub=3,rough=.05),
 'Windthrow':dict(make=lambda l: windthrow(33,l),unit=1,reach=(16,50,135),beams=[beam((-3.9,.80,0),(3.8,.18,0),.25,.13),beam((-4.15,.80,0),(-3.72,.78,0),1.02,.95,6)]),
 'Birch':dict(make=lambda l: birch(34,l),unit=1,reach=(14,45,135),beams=[beam((0,-.2,0),(.03,1.15,0),.12,.11,6),beam((.1,1.18,0),(4.2,.10,.06),.09,.05)]),
 'Log':lying(35,2.7,.19,.175,'Deadbark',.16,.15,reach=(12,40,110),butt='cut',top='cut',stub=2,bow=.02),
 'StumpCut':dict(make=lambda l: stump(41,l,.40,.25,'Deadbark',True),unit=1,reach=(12,36,100),beams=[beam((0,-.15,0),(0,.40,0),.27,.25,6)]),
 'StumpBroken':dict(make=lambda l: stump(42,l,.72,.20,'Deadbark',False),unit=1,reach=(13,40,110),beams=[beam((0,-.15,0),(0,.78,0),.22,.19,6)]),
 'StumpMossy':dict(make=lambda l: stump(43,l,.44,.31,'Mossbark',False),unit=1,reach=(12,36,100),beams=[beam((0,-.15,0),(0,.45,0),.33,.28,6)]),
 'Snag':dict(make=lambda l: snag(44,l),unit=1,reach=(16,55,170),beams=[beam((0,-.2,0),(.09,3.9,-.04),.21,.14,6)]),
 'Brush':dict(make=lambda l: brush(51,l),unit=1,reach=(12,34,90),beams=[beam((-.72,.10,0),(.72,.10,0),.26,.26)]),
 'BushTall':dict(make=lambda l: bush(61,l,2.0,1.05,12),unit=1,reach=(11,32,95),beams=[]),
 'BushLow':dict(make=lambda l: bush(62,l,1.25,.95,9),unit=1,reach=(10,28,80),beams=[]),
}
# From far all young trees of a sort are one shape.
FAR={'FirBroad':'FirTall','FirSmall':'FirTall','FirDead':'FirTall','PineSmall':'PineTall'}; MIDDLE={'FirSmall':'FirBroad','PineSmall':'PineTall'}
# Whose middle shape throws the shadow, and how many of its materials: none for twigs, nobody misses it.
SHADOW={**FAR,'BushTall':None,'BushLow':None}; PARTS={'Windthrow':2}
def f8(x): return ('%.6g'%x) if abs(x)>1e-7 else '0'
def bounds(p): lo,hi=p.min(0),p.max(0); return (lo+hi)/2,(hi-lo)/2
def vec(v): return '{x: %s, y: %s, z: %s}'%tuple(f8(x) for x in v)
def mesh_yaml(fid,name,parts,data):
    template=open(LOOK+'Cover5.asset',encoding='utf-8').read().replace('\r\n','\n'); tail=template[template.index('  m_CompressedMesh:'):template.index('  m_LocalAABB:')]; foot=template[template.index('  m_MeshUsageFlags:'):]
    s=f'--- !u!43 &{fid}\nMesh:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n  m_PrefabAsset: {{fileID: 0}}\n  m_Name: {name}\n  serializedVersion: 11\n  m_SubMeshes:\n'; at=0; hexes=[]
    for idx in parts:
        a,b=idx.min(),idx.max(); c,e=bounds(data[idx.ravel(),:3]); s+=f'  - serializedVersion: 2\n    firstByte: {at*2}\n    indexCount: {idx.size}\n    topology: 0\n    baseVertex: 0\n    firstVertex: {a}\n    vertexCount: {b-a+1}\n    localAABB:\n      m_Center: {vec(c)}\n      m_Extent: {vec(e)}\n'; at+=idx.size; hexes.append(idx.astype('<u2').tobytes().hex())
    c,e=bounds(data[:,:3]); s+='  m_Shapes:\n    vertices: []\n    shapes: []\n    channels: []\n    fullWeights: []\n  m_BindPose: []\n  m_BoneNameHashes: \n  m_RootBoneNameHash: 0\n  m_BonesAABB: []\n  m_VariableBoneCountWeights:\n    m_Data: \n  m_MeshCompression: 0\n  m_IsReadable: 1\n  m_KeepVertices: 0\n  m_KeepIndices: 0\n  m_IndexFormat: 0\n  m_IndexBuffer: '+''.join(hexes)+f'\n  m_VertexData:\n    serializedVersion: 3\n    m_VertexCount: {len(data)}\n    m_Channels:\n'
    for off,dim in ((0,3),(12,3),(24,4),(0,0),(40,2))+((0,0),)*9: s+=f'    - stream: 0\n      offset: {off}\n      format: 0\n      dimension: {dim}\n'
    return s+f'    m_DataSize: {data.nbytes}\n    _typelessdata: {data.tobytes().hex()}\n'+tail+f'  m_LocalAABB:\n    m_Center: {vec(c)}\n    m_Extent: {vec(e)}\n'+foot.rstrip('\n')+'\n'

def cast(name): o=SHADOW.get(name,name); return -1 if o is None else list(KINDS).index(o)
def meshes():
    ids=materials(); text='%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'; raw=bytearray(); fid=4300000; listing=[]; rows=[]; show={}
    for name,k in KINDS.items():
        tiers=[]; count=[]
        for l in range(3):
            other=(FAR if l==2 else MIDDLE if l==1 else {}).get(name)
            if other: raw+=struct.pack('<ii',-1,list(KINDS).index(other)); tiers.append(next(t[2][l] for t in listing if t[0]==other)); count.append(0); continue
            m=k['make'](l); parts=[]; verts=[]; mats=[]; base=0
            for mat,q in m.sub.items():
                p,n,t,w,uv=(np.concatenate(x) for x in q[:5]); idx=np.concatenate(q[5]); d=np.concatenate([p/k['unit'],n,t,w,uv],1).astype('<f4'); verts.append(d); parts.append(idx+base); base+=len(d); mats.append(mat)
            data=np.concatenate(verts); assert len(data)<65536 and np.isfinite(data).all(),name
            text+=mesh_yaml(fid,f'{name}_{l}',parts,data); tiers.append((fid,mats)); fid+=2; count.append(sum(len(x) for x in parts)); show[f'{name}_{l}']=(data,parts,mats)
            raw+=struct.pack('<ii',len(data),len(parts))+data.tobytes()
            for x in parts: raw+=struct.pack('<i',x.size)+x.astype('<i4').tobytes()
        rows.append(f'{name:12s} triangles {count}  materials {[t[1] for t in tiers]}'); listing.append((name,k,tiers))
    write('Shapes.asset',text,4300000); g=guid('Shapes.asset'); s='%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n  m_GameObject: {fileID: 0}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: {fileID: 11500000, guid: '+guid('Undergrowth.cs')+', type: 3}\n  m_Name: Undergrowth\n  m_EditorClassIdentifier: \n  kinds:\n'
    for name,k,tiers in listing:
        s+=f'  - name: {name}\n    unit: {f8(k["unit"])}\n    reach: {vec(k["reach"])}\n    shadow: {cast(name)}\n    parts: {PARTS.get(name,1)}\n    tiers:\n'
        for fid,mats in tiers: s+=f'    - mesh: {{fileID: {fid}, guid: {g}, type: 2}}\n      materials:\n'+''.join(f'      - {{fileID: 2100000, guid: {ids[m]}, type: 2}}\n' for m in mats)
        s+='    beams:'+(' []\n' if not k['beams'] else '\n'+''.join(f'    - a: {vec(b["a"])}\n      b: {vec(b["b"])}\n      ra: {f8(b["ra"])}\n      rb: {f8(b["rb"])}\n      sides: {b["sides"]}\n' for b in k['beams']))
    write('Resources/Undergrowth.asset',s,11400000)
    open(RAW+'shapes.bin','wb').write(raw); lines=[]
    for name,k,tiers in listing: lines.append('|'.join([name,f8(k['unit']),','.join(map(str,k['reach']))]+[','.join(t[1]) for t in tiers]+[';'.join(','.join(f8(x) for x in (*b['a'],*b['b'],b['ra'],b['rb'],b['sides'])) for b in k['beams']),str(cast(name)),str(PARTS.get(name,1))]))
    lines+=['*'+n+'|'+','.join(map(str,c))+'|'+str(b)+'|'+('MossLog' if n=='Mossbark' else 'Deadwood' if n=='Heartwood' else 'PH') for n,(x,c,b) in WOOD.items()]+['*Dry|'+','.join(map(str,DRY))+'|0|needles']; open(RAW+'kinds.txt','w',newline='\n').write('\n'.join(lines)+'\n')
    np.savez(RAW+'show.npz',**{n+'/'+q: v for n,(d,p,m) in show.items() for q,v in [('data',d)]+[('i%d_%s'%(i,m[i]),x) for i,x in enumerate(p)]})
    print('\n'.join(rows)); say('meshes, Shapes.asset %.1f MB'%(os.path.getsize(OUT+'Shapes.asset')/1e6))
if 'paint' in sys.argv or len(sys.argv)==1: paint()
if 'meshes' in sys.argv or len(sys.argv)==1: meshes()
