import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import re,struct,sys,os
import numpy as np
D=(DH_PROJECT + '/Assets/Art/VisualPrototype/Canopy/')
for n in range(8):
    t=open(D+f'Cover{n}.asset').read()
    vc=int(re.search(r'm_VertexCount: (\d+)',t)[1]); ds=int(re.search(r'm_DataSize: (\d+)',t)[1]); raw=bytes.fromhex(re.search(r'_typelessdata: ([0-9a-f]+)',t)[1]); idx=bytes.fromhex(re.search(r'm_IndexBuffer: ([0-9a-f]+)',t)[1])
    fmt=int(re.search(r'm_IndexFormat: (\d)',t)[1]); I=np.frombuffer(idx,np.uint16 if fmt==0 else np.uint32).reshape(-1,3); stride=ds//vc
    ch=re.findall(r'- stream: (\d+)\n\s+offset: (\d+)\n\s+format: (\d+)\n\s+dimension: (\d+)',t)
    P=np.array([struct.unpack_from('<3f',raw,i*stride) for i in range(vc)])
    par=list(range(vc))
    def f(x):
        while par[x]!=x: par[x]=par[par[x]]; x=par[x]
        return x
    key={}
    for i,p in enumerate(P):
        k=tuple(np.round(p,4)); 
        if k in key: par[f(i)]=f(key[k])
        else: key[k]=i
    for a,b,c in I: par[f(a)]=f(b); par[f(b)]=f(c)
    g={}
    for i in range(vc): g.setdefault(f(i),[]).append(i)
    col=[c for c in ch if int(c[3])==4 and int(c[2])!=0]
    def colour(ids):
        if len(ch)<4 or ch[3][3]=='0': return ''
        o,fm,d=int(ch[3][1]),int(ch[3][2]),int(ch[3][3])
        if fm==2: return np.round(np.mean([[b/255 for b in raw[i*stride+o:i*stride+o+3]] for i in ids],0),3)
        if fm==0: return np.round(np.mean([struct.unpack_from('<3f',raw,i*stride+o) for i in ids],0),3)
        if fm==1: return np.round(np.mean([np.frombuffer(raw[i*stride+o:i*stride+o+6],np.float16) for i in ids],0),3)
        return fm
    print(f'Cover{n}: {vc} corners {len(I)} triangles {len(g)} parts stride {stride}')
    parts=sorted(g.values(),key=lambda x:-len(x))
    for ids in parts[:4]+parts[-2:]: e=np.ptp(P[ids],0); print('   ',len(ids),'corners, size',np.round(e,3),'middle',np.round(P[ids].mean(0),2),'colour',colour(ids))
