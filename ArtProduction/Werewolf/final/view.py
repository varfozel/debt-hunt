# Contact sheet of a clip or of single poses, drawn with the game shaders. view.py clips/Run.npz out.jpg "caption" [frames=8] [views=side,front] [fur=1] [size=360]   |  view.py rom out.jpg "caption"
import sys,os,json,numpy as np
from PIL import Image
import mini,rigkit; from mini import *; from fin import fin,dirs
class Posed(Wolf):       # the wolf in final space, moved by the skeleton
    def __init__(s,R,c={}):
        super().__init__(R,c); s.rig=rigkit.Rig(); k=np.load(HERE+'data/skin.npz'); s.I,s.W=k['I'].astype(int),k['W'].astype(float); s.parts=[]; f=lambda a:np.asarray(a,float)
        def reg(m,arr,I,W,hair=False): v,n,tn,u0,u1,cc=arr; n2,t2=dirs(f(v),f(n),f(tn[:,:3])); s.parts.append([m,fin(f(v)),n2,t2,tn[:,3:],u0,u1,cc,I,W])
        reg(s.mb,s.body,s.I[s.bi],s.W[s.bi])
        if hasattr(s,'eye'): e=np.load(HERE+'data/skin.npz')['eye'].astype(int); w=np.zeros((len(e),4)); w[:,0]=1; reg(s.meye,s.eye,np.c_[e,e,e,e],w)
        if hasattr(s,'card'): b=np.load(HERE+'data/skin.npz')['eye'].astype(int); ev=np.asarray(s.eye[0],float); e=np.array([b[((ev-q)**2).sum(1).argmin()] for q in np.asarray(s.card[0],float)]); w=np.zeros((len(e),4)); w[:,0]=1; reg(s.mcard,s.card,np.c_[e,e,e,e],w)          # the far glow follows the eyes
        for nm in('shell','locks'):
            if hasattr(s,nm): I,W=np.load(HERE+f'data/{nm}w.npz').values(); [reg(m,getattr(s,nm),I.astype(int),W.astype(float)) for m in s.fm[nm]]
    def pose(s,q=None,p=None):
        if q is None: q,p=s.rig.zero()
        M=s.rig.fk(q,p)@s.rig.inv
        for m,v,n,t,h,u0,u1,cc,I,W in s.parts: V_,(N_,T_)=rigkit.skin(v,I,W,M,[n,t]); s.R.update(m,V_,N_,np.c_[T_,h],u0,u1,cc)
DV={'side':(-1,-.02,.05),'front':(0,-1,.08),'q':(-.62,-1,.14),'back':(.45,1,.25),'sideL':(1,-.02,.05),'top':(-.2,-.5,1)}
def cell(R,w,ctr,view,px,c,span=3.3):
    d=un(np.array(DV[view],float)); fov=np.radians(24); D=span/2/np.tan(fov/2); e=ctr+d*D; li=light('day',e,ctr,c); li['sundir']=(-.55,-.75,.95); li['fog']=(.36,.42,.45,.004); return fxaa(grade(R.frame(e,ctr,fov,px,px,li,0.,ctr=ctr,rad=2.2),1.25,px,px))
def main():
    what,out,cap=sys.argv[1:4]; o=dict(x.split('=') for x in sys.argv[4:]); px=int(o.get('size',360)); nf=int(o.get('frames',8)); vs=o.get('views','side,front').split(','); fur=int(o.get('fur',1)); R=Mini(); c=dict(shell=fur,locks=fur); w=Posed(R,c); ground(R); ims=[]; labs=[]
    if what=='rom':
        P=rom(); 
        for nm,ch in P: q,p=w.rig.zero(); [q.__setitem__(w.rig.ix[b],rigkit.qmul(rigkit.qaxis((0,1,0),a[1]),rigkit.qmul(rigkit.qaxis((0,0,1),a[2]),rigkit.qaxis((1,0,0),a[0])))) for b,a in ch.items()]; w.pose(q,p); ims+=[cell(R,w,np.array((0,-.05,1.2)),v,px,c) for v in vs]; labs+=[nm]+['']*(len(vs)-1)
        cols=2*len(vs)
    else:
        z=np.load(HERE+what,allow_pickle=True); q,p=z['q'],z['p']; F=len(q); m=json.loads(str(z['meta'])); fr=np.linspace(0,F-1 if not m.get('loop') else F,nf,endpoint=not m.get('loop')).round().astype(int)
        for v in vs:
            for f in fr: w.pose(q[f],p[f]); r=p[f][0]; ims.append(cell(R,w,np.array((0,-.05,1.15)),v,px,c)); labs.append('%s %d'%(v,f))
        cols=nf
    L_=[]
    for i,(a,l) in enumerate(zip(ims,labs)): f=HERE+'../look/_v%d.png'%i; Image.fromarray(a).save(f); L_.append(f+'|'+l)
    open(HERE+'../look/_v.lst','w',encoding='utf-8').write('\n'.join(L_)); import subprocess; sys.stdout.flush(); subprocess.run([sys.executable,HERE+'sheet.py',HERE+'../look/'+out,str(cols),cap,'@'+HERE+'../look/_v.lst'])
def rom():
    b=lambda d:{**{k+'_R':v for k,v in d.items()},**{k+'_L':(v[0],-v[1],-v[2]) for k,v in d.items()}}
    return [('rest',{}),('jaw closed',{'Jaw':(-30,0,0),**b({'LidUp':(38,0,0),'LidLow':(12,0,0)})}),('arms up',b({'UpperArm':(95,0,0),'Forearm':(25,0,0),'Clavicle':(22,0,0)})),('arms back',b({'UpperArm':(-45,0,0),'Forearm':(5,0,0)})),('elbow 95',b({'Forearm':(95,0,0),'Hand':(35,0,0),**{f'{f}_0{i}':(45,0,0) for f in('Index','Middle','Ring','Pinky') for i in(1,2,3)}})),('deep crouch',{'Pelvis':(18,0,0),**b({'Thigh':(-55,0,0),'Calf':(62,0,0),'Hock':(48,0,0),'Paw':(-20,0,0)})}),('turned spine',{'Spine_01':(0,18,0),'Spine_02':(0,18,0),'Spine_03':(0,16,0),'Neck_01':(0,18,0),'Head':(0,18,0),'Tail_01':(25,0,0),'Tail_02':(25,0,0),'Tail_03':(15,0,20)}),('howl',{'Spine_01':(-14,0,0),'Spine_02':(-16,0,0),'Spine_03':(-16,0,0),'Neck_01':(-26,0,0),'Neck_02':(-22,0,0),'Head':(-34,0,0),'Jaw':(4,0,0)})]
if __name__=='__main__': main()
