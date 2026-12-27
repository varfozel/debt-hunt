"""Fallen leaves: the old mesh had nine flat orange kites of ten centimetres. The same number of triangles as thirteen small leaves, cupped, mostly brown.
Changes the numbers in Cover7.asset only, count of corners, index and layout stay."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import re,os,math,numpy as np
R=(DH_WORK + '/'); P='Assets/Art/VisualPrototype/Canopy/Cover7.asset'; t=open((DH_PROJECT + '/')+P,encoding='utf-8',newline='').read(); crlf='\r\n' in t; t=t.replace('\r\n','\n')
n=int(re.search(r'm_VertexCount: (\d+)',t)[1]); raw=bytes.fromhex(re.search(r'_typelessdata: (\w+)',t)[1]); assert n==162 and len(raw)==n*28
rng=np.random.default_rng(77); out=[]
TONE=[((.050,.031,.017),.40),((.098,.058,.027),.32),((.155,.090,.032),.19),((.205,.145,.046),.09)]
def leaf(l,w,x,z,turn,y,tone,limp):
    d=np.array((math.cos(turn),0,math.sin(turn))); s=np.array((-d[2],0,d[0])); c=np.array((x,y,z)); up=np.array((0,1.,0)); tilt=rng.normal(0,.16,2)
    q=lambda a,b,h: c+d*a*l+s*b*w+up*(h+a*l*tilt[0]+b*w*tilt[1])
    B,T,L,Rr,M=q(-.5,0,.004),q(.5,rng.uniform(-.2,.2),limp),q(-.06,.5,limp*rng.uniform(.6,1.3)),q(-.02,-.5,limp*rng.uniform(.3,1.1)),q(.0,0,0)
    for k,(a,b,e) in enumerate(((B,L,M),(L,T,M),(B,M,Rr),(M,T,Rr))):
        shade=(1.,.88,.74,.80)[k]*rng.uniform(.93,1.07)
        for v in (a,b,e): out.append([*v,*(np.array(tone)*shade),0.])
for i in range(13):
    r=.50*math.sqrt((i+.5)/13); a=i*2.399+rng.uniform(-.5,.5); k=rng.choice(4,p=[p for _,p in TONE]); l=rng.uniform(.045,.072)
    leaf(l,l*rng.uniform(.58,.78),r*math.cos(a),r*math.sin(a),rng.uniform(0,6.28),rng.uniform(.010,.020),TONE[k][0],rng.uniform(.004,.016))
# two triangles left: a thin twig
a=np.array((-.16,.012,.05)); b=np.array((.03,.020,.17)); s=np.array((.0028,0,-.0045)); tw=(.040,.030,.022,0.)
for v in (a-s,a+s,b+s*.5,a-s,b+s*.5,b-s*.5): out.append([*v,*tw])
d=np.array(out,'<f4'); assert d.shape==(n,7); d[:,1]=np.maximum(d[:,1],.003); lo,hi=d[:,:3].min(0),d[:,:3].max(0); c,e=(lo+hi)/2,(hi-lo)/2; print('low',lo.round(3),'high',hi.round(3))
t=re.sub(r'_typelessdata: \w+','_typelessdata: '+d.tobytes().hex(),t); vec=lambda v: '{x: %.6g, y: %.6g, z: %.6g}'%tuple(v)
t,k=re.subn(r'(ocalAABB:\n\s+m_Center: )\{[^}]*\}(\n\s+m_Extent: )\{[^}]*\}',lambda m: m[1]+vec(c)+m[2]+vec(e),t); print('boxes',k); assert k==2
o=R+'work/forest_fix/'+P; os.makedirs(os.path.dirname(o),exist_ok=True); open(o,'w',encoding='utf-8',newline='').write(t.replace('\n','\r\n') if crlf else t); d.tofile(R+'work/forest_lab/raw/Cover7.bin'); print(o,os.path.getsize(o))
