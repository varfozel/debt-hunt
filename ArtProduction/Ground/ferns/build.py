"""Writes everything Unity needs for the painted plants into work/fern_in: sheet, normals, meshes, material, the list. Unity itself is not needed."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import json,os,re,shutil,sys
import numpy as np
R=(DH_WORK + '/'); HERE=R+'work/fern/'; OUT=R+'work/fern_in/Assets/'; LOOK=(DH_PROJECT + '/Assets/Art/VisualPrototype/Canopy/'); FOREST=OUT+'Art/Forest/'; os.makedirs(FOREST+'Resources',exist_ok=True)
ids=json.load(open(HERE+'guids.json')) if os.path.exists(HERE+'guids.json') else {}
def guid(n):
    if n not in ids: ids[n]=os.urandom(16).hex(); json.dump(ids,open(HERE+'guids.json','w'),indent=1)
    return ids[n]
def text(p,s): os.makedirs(os.path.dirname(p),exist_ok=True); open(p,'w',newline='\n',encoding='utf-8').write(s)
def meta(p,main,name): text(p+'.meta','fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: %d\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'%(guid(name),main))
def like(src,dst,name,*change):
    t=open(src,encoding='utf-8').read().replace('\r\n','\n'); t,k=re.subn(r'(?m)^guid: \w+','guid: '+guid(name),t); assert k==1
    for a,b in change: t,k=re.subn(a,b,t); assert k>=1,(name,a)
    text(dst,t)
f8=lambda x: ('%.6g'%x) if abs(x)>1e-7 else '0'
vec=lambda v: '{x: %s, y: %s, z: %s}'%tuple(f8(x) for x in v)
# ---- pictures
CUT=.42
for n in ('fern_sheet','fern_relief'): shutil.copyfile(HERE+f'sheet/{n}.png',FOREST+{'fern_sheet':'Fern_Albedo.png','fern_relief':'Fern_Normal.png'}[n])
like(LOOK+'Spray.png.meta',FOREST+'Fern_Albedo.png.meta','Fern_Albedo',(r'alphaTestReferenceValue: [\d.]+','alphaTestReferenceValue: %g'%CUT),(r'mipBias: [\d.-]+','mipBias: 0'),(r'aniso: \d+','aniso: 4'),(r'textureCompression: \d','textureCompression: 2'))
like((DH_PROJECT + '/Assets/Art/Forest/Deadwood_Normal.jpg.meta'),FOREST+'Fern_Normal.png.meta','Fern_Normal',(r'wrap([UVW]): 0',r'wrap\1: 1'))
# ---- meshes: place, normal, tangent, colour, uv
def mesh(fid,name,v,t):
    base=open(LOOK+'Cover5.asset',encoding='utf-8').read().replace('\r\n','\n'); tail=base[base.index('  m_CompressedMesh:'):base.index('  m_LocalAABB:')]; foot=base[base.index('  m_MeshUsageFlags:'):]; v=v.astype('<f4'); idx=t.astype('<u2'); lo,hi=v[:,:3].min(0),v[:,:3].max(0); c,e=vec((lo+hi)/2),vec((hi-lo)/2)
    s=f'--- !u!43 &{fid}\nMesh:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n  m_PrefabAsset: {{fileID: 0}}\n  m_Name: {name}\n  serializedVersion: 11\n  m_SubMeshes:\n  - serializedVersion: 2\n    firstByte: 0\n    indexCount: {idx.size}\n    topology: 0\n    baseVertex: 0\n    firstVertex: 0\n    vertexCount: {len(v)}\n    localAABB:\n      m_Center: {c}\n      m_Extent: {e}\n'
    s+='  m_Shapes:\n    vertices: []\n    shapes: []\n    channels: []\n    fullWeights: []\n  m_BindPose: []\n  m_BoneNameHashes: \n  m_RootBoneNameHash: 0\n  m_BonesAABB: []\n  m_VariableBoneCountWeights:\n    m_Data: \n'
    m=re.search(r'  m_MeshCompression:.*?(?=  m_IndexBuffer:)',base,re.S); s+=m[0]+f'  m_IndexBuffer: {idx.tobytes().hex()}\n  m_VertexData:\n    serializedVersion: 3\n    m_VertexCount: {len(v)}\n    m_Channels:\n'
    for o,d in ((0,3),(12,3),(24,4),(40,4),(56,2))+((0,0),)*9: s+=f'    - stream: 0\n      offset: {o}\n      format: 0\n      dimension: {d}\n'
    return s+f'    m_DataSize: {v.nbytes}\n    _typelessdata: {v.tobytes().hex()}\n'+tail+f'  m_LocalAABB:\n    m_Center: {c}\n    m_Extent: {e}\n'+foot.rstrip('\n')+'\n'
PLANTS=(('wood','WoodFern',3),('oak','OakFern',4),('berry','Cowberry',15)); s='%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'
for i,(f,n,_) in enumerate(PLANTS): q=np.load(HERE+f'sheet/{f}.npz'); v=q['v']; assert np.isfinite(v).all() and q['t'].max()<len(v); s+=mesh(4300000+2*i,n,v,q['t']); print(n,len(v),'corners',len(q['t']),'triangles')
text(FOREST+'FernShapes.asset',s); meta(FOREST+'FernShapes.asset',4300000,'FernShapes')
# ---- shader, material, list
C=OUT+'Art/VisualPrototype/Canopy/'; like(LOOK+'Litter.shader.meta',C+'Fern.shader.meta','Fern.shader'); like((DH_PROJECT + '/Assets/Campaign/Look/Undergrowth.cs.meta'),OUT+'Campaign/Look/Ferns.cs.meta','Ferns.cs')
m=open(LOOK+'Meadow.mat',encoding='utf-8').read().replace('\r\n','\n'); rough=re.search(r'_Breakup:\n\s+m_Texture: \{fileID: 2800000, guid: (\w+)',m)[1]; tex=lambda n,g: f'    - {n}:\n        m_Texture: {{fileID: 2800000, guid: {g}, type: 3}}\n        m_Scale: {{x: 1, y: 1}}\n        m_Offset: {{x: 0, y: 0}}\n'
TINT=(1,1,1); THROUGH=.6; look=HERE+'tune.json'
if os.path.exists(look): j=json.load(open(look)); TINT,THROUGH=j['tint'],j['through']
m=m.replace('m_Name: Meadow','m_Name: Fern'); m=re.sub(r'(m_Shader: \{fileID: 4800000, guid: )\w+',lambda x: x[1]+guid('Fern.shader'),m); m=re.sub(r'    m_TexEnvs:\n.*?    m_Ints:',lambda x: '    m_TexEnvs:\n'+tex('_BaseMap',guid('Fern_Albedo'))+tex('_Breakup',rough)+tex('_Relief',guid('Fern_Normal'))+'    m_Ints:',m,flags=re.S)
m=re.sub(r'    m_Floats:\n.*?  m_BuildTextureStacks',lambda x: '    m_Floats:\n    - _Cutoff: %g\n    - _Through: %g\n    m_Colors:\n    - _BaseColor: {r: %g, g: %g, b: %g, a: 1}\n  m_BuildTextureStacks'%(CUT,THROUGH,*TINT),m,flags=re.S); text(FOREST+'Fern.mat',m); meta(FOREST+'Fern.mat',2100000,'Fern.mat')
l='%%YAML 1.1\n%%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n  m_GameObject: {fileID: 0}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: {fileID: 11500000, guid: %s, type: 3}\n  m_Name: Ferns\n  m_EditorClassIdentifier: \n  material: {fileID: 2100000, guid: %s, type: 2}\n  meshes:\n'%(guid('Ferns.cs'),guid('Fern.mat'))
l+=''.join('  - {fileID: %d, guid: %s, type: 2}\n'%(4300000+2*i,guid('FernShapes')) for i in range(len(PLANTS)))+'  places: '+b''.join(int(k).to_bytes(4,'little') for _,_,k in PLANTS).hex()+'\n'; text(FOREST+'Resources/Ferns.asset',l); meta(FOREST+'Resources/Ferns.asset',11400000,'Ferns.asset')
for d,_,fs in os.walk(OUT):
    for f in fs: print(os.path.relpath(os.path.join(d,f),OUT).replace('\\','/'),os.path.getsize(os.path.join(d,f)))
