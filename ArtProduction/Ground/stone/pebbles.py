# A few stones that lie half in the ground, for Cover5 of the ground cover. Flat triangles with a colour each, as the litter shader wants them.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import numpy as np,re,sys
R=np.random.default_rng(41)
t=(1+5**.5)/2
IV=np.array([(-1,t,0),(1,t,0),(-1,-t,0),(1,-t,0),(0,-1,t),(0,1,t),(0,-1,-t),(0,1,-t),(t,0,-1),(t,0,1),(-t,0,-1),(-t,0,1)],float); IV/=np.linalg.norm(IV[0])
IF=[(0,11,5),(0,5,1),(0,1,7),(0,7,10),(0,10,11),(1,5,9),(5,11,4),(11,10,2),(10,7,6),(7,1,8),(3,9,4),(3,4,2),(3,2,6),(3,6,8),(3,8,9),(4,9,5),(2,4,11),(6,2,10),(8,6,7),(9,8,1)]
def ball(fine):
    v=[tuple(x) for x in IV]; f=list(IF)
    if fine:
        mid={}; out=[]
        def m(a,b):
            k=(min(a,b),max(a,b))
            if k not in mid: p=(np.array(v[a])+np.array(v[b]))/2; v.append(tuple(p/np.linalg.norm(p))); mid[k]=len(v)-1
            return mid[k]
        for a,b,c in f: x,y,z=m(a,b),m(b,c),m(c,a); out+=[(a,x,z),(b,y,x),(c,z,y),(x,y,z)]
        f=out
    return np.array(v),f
def turn(ax,a):
    ax=np.array(ax,float)/np.linalg.norm(ax); K=np.array([[0,-ax[2],ax[1]],[ax[2],0,-ax[0]],[-ax[1],ax[0],0]]); return np.eye(3)+np.sin(a)*K+(1-np.cos(a))*K@K
tris=[]; cols=[]
def stone(x,z,size,fine,tint,moss,sink):
    v,f=ball(fine); v=v*(1+R.uniform(-.07,.07,(len(v),1)))
    for k in range(7 if fine else 3):          # broken faces
        d=R.normal(size=3); d/=np.linalg.norm(d); h=R.uniform(.66,.86); over=v@d-h; v=v-np.outer(np.maximum(over,0),d)
    v=v@turn(R.normal(size=3),R.uniform(0,6.28)).T*np.array(size); v=v@turn((R.normal(),0,R.normal()),R.uniform(-.3,.3)).T@turn((0,1,0),R.uniform(0,6.28)).T
    top=v[:,1].max(); low=v[:,1].min(); v[:,1]-=low+(top-low)*sink; v[:,0]+=x; v[:,2]+=z
    for a,b,c in f:
        p=v[[a,b,c]]
        if p[:,1].max()<-.006: continue
        n=np.cross(p[1]-p[0],p[2]-p[0]); l=np.linalg.norm(n)
        if l<1e-9: continue
        n/=l; c0=np.array(tint)*(.62+.38*max(n[1],0))*R.uniform(.88,1.12)
        if moss>0 and n[1]>.55 and R.random()<moss: c0=np.array((.043,.055,.018))*R.uniform(.8,1.25)
        q=np.clip((p[:,1:2]+.002)/.035,0,1); q=q*q*(3-2*q)      # earth at the foot
        tris.append(p); cols.append(np.concatenate([np.array((.034,.026,.018))*(1-q)+c0*q,np.zeros((3,1))],1))
grey,brown,pale=(.074,.071,.064),(.066,.056,.044),(.090,.084,.072)
stone(-.03,.02,(.085,.060,.066),1,grey,.55,.34); stone(.075,-.135,(.050,.036,.043),1,brown,.25,.38)
stone(-.10,-.15,(.030,.020,.025),0,pale,0,.36); stone(.045,.155,(.034,.024,.027),0,grey,.2,.40); stone(-.085,.19,(.021,.015,.018),0,brown,0,.35)
for x,z in ((.10,.05),(-.02,-.24),(.02,.26),(-.14,.04)): stone(x,z,np.array((.015,.011,.013))*R.uniform(.75,1.25),0,(grey,brown,pale)[R.integers(3)],0,.35)
P=np.concatenate(tris).astype('<f4'); C=np.concatenate(cols).astype('<f4'); A=np.concatenate([P,C],1); n=len(A); lo,hi=P.min(0),P.max(0); print(n,'vertices',n//3,'triangles',lo.round(3),hi.round(3),'colour',C[:,:3].mean(0).round(3))
W=(DH_WORK + '/work/picture_lab/rock/')
src=open((DH_PROJECT + '/Assets/Art/VisualPrototype/Canopy/Cover5.asset')).read()
s=src
def sub(rx,to,count=1):
    global s
    s,k=re.subn(rx,to,s); assert k==count,(rx,k)
c=(lo+hi)/2; e=(hi-lo)/2; v=lambda a: '{x: %.8g, y: %.8g, z: %.8g}'%tuple(a)
sub(r'indexCount: \d+','indexCount: %d'%n); sub(r'(?m)^(    )vertexCount: \d+',r'\g<1>vertexCount: %d'%n); sub(r'm_VertexCount: \d+','m_VertexCount: %d'%n)
sub(r'm_Center: \{.*\}','m_Center: '+v(c),2); sub(r'm_Extent: \{.*\}','m_Extent: '+v(e),2)
sub(r'm_IndexBuffer: [0-9a-f]+','m_IndexBuffer: '+np.arange(n,dtype='<u2').tobytes().hex()); sub(r'm_DataSize: \d+','m_DataSize: %d'%(n*28)); sub(r'_typelessdata: [0-9a-f]+','_typelessdata: '+A.tobytes().hex())
open(W+'out/Cover5.asset','w',newline='\n').write(s); A.tofile(W+'out/Cover5.bin'); print('asset',len(src),'->',len(s))
