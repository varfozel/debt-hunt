"""All meshes of the ground cover beside each other, drawn from their numbers, to see which index is which plant."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import re,struct,os,sys,numpy as np,cv2
D=(DH_PROJECT + '/Assets/Art/VisualPrototype/Canopy/'); OUT=(DH_WORK + '/work/fern/look/covers.jpg')
s=open((DH_PROJECT + '/Assets/Scenes/DebtHuntWorld.unity'),encoding='utf-8',errors='replace').read() if os.path.exists((DH_PROJECT + '/Assets/Scenes/DebtHuntWorld.unity')) else ''
m=re.search(r'\n  cover:\n((?:  - \{.*\}\n)+)',s); order=re.findall(r'guid: (\w+)',m[1]) if m else []; print('scene lists',len(order))
name={}
for root in ((DH_PROJECT + '/Assets/Art'),):
    for d,_,fs in os.walk(root):
        for f in fs:
            if f.endswith('.asset.meta'):
                g=re.search(r'guid: (\w+)',open(os.path.join(d,f),errors='replace').read())
                if g and g[1] in order: name[g[1]]=os.path.join(d,f[:-5])
def load(p):
    t=open(p,encoding='utf-8',errors='replace').read(); n=int(re.search(r'm_VertexCount: (\d+)',t)[1]); raw=bytes.fromhex(re.search(r'_typelessdata: ([0-9a-f]+)',t)[1]); st=len(raw)//n
    I=np.frombuffer(bytes.fromhex(re.search(r'm_IndexBuffer: ([0-9a-f]+)',t)[1]),np.uint16 if re.search(r'm_IndexFormat: (\d)',t)[1]=='0' else np.uint32).reshape(-1,3)
    a=np.frombuffer(raw,np.uint8).reshape(n,st); P=a[:,:12].copy().view('<f4'); ch=re.findall(r'- stream: \d+\n\s+offset: (\d+)\n\s+format: (\d+)\n\s+dimension: (\d+)',t); o,f,_=map(int,ch[3]); C=a[:,o:o+12].copy().view('<f4') if f==0 else a[:,o:o+3]/255.
    return P,C,I
W=420; tiles=[]
for k,g in enumerate(order):
    p=name.get(g); im=np.full((W,W,3),(.62,.60,.56),np.float32)
    if p:
        P,C,I=load(p); R=max(np.abs(P[:,[0,2]]).max(),P[:,1].max()*.7,.05); a=.6; e=.38
        x=P[:,0]*np.cos(a)+P[:,2]*np.sin(a); z=-P[:,0]*np.sin(a)+P[:,2]*np.cos(a); y=P[:,1]*np.cos(e)+z*np.sin(e)*1.; d=z*np.cos(e)-P[:,1]*np.sin(e); q=np.stack([W/2+x/R*W*.42,W*.80-y/R*W*.42],1)
        for t in I[np.argsort(-d[I].mean(1))]:
            n=np.cross(P[t[1]]-P[t[0]],P[t[2]]-P[t[0]]); l=np.linalg.norm(n); s_=.65+.35*abs(n[1])/max(l,1e-9); c=np.clip(C[t].mean(0)*s_*2.2,0,1)**(1/2.2); cv2.fillConvexPoly(im,(q[t]*16).astype(np.int32),[float(v) for v in c[::-1]],cv2.LINE_AA,4)
        txt=f'{k} {os.path.basename(p)[:-6]} {len(I)} tri, {R*200:.0f} cm wide'
    else: txt=f'{k} not found'
    cv2.putText(im,txt,(8,20),0,.5,(0,0,0),1,cv2.LINE_AA); tiles.append(im)
while len(tiles)%6: tiles.append(np.ones((W,W,3),np.float32))
cv2.imwrite(OUT,np.vstack([np.hstack(tiles[i:i+6]) for i in range(0,len(tiles),6)])*255,[1,90]); print('ok')
