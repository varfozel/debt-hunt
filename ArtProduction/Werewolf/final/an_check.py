"""Independent check of finished clips: reads clips/*.npz, moves the real body mesh with rigkit and measures. an_check.py [Run Walk ...] [-v]
slide = how far the pads drift over the moving ground during one contact (mm); low = deepest point under the ground (mm, claws apart);
seam = jump of a loop at its end against a normal step; limits = joints outside their range; pop = sharpest change of joint speed; hit = limb inside the body (mm)"""
import sys,os,json,glob,numpy as np
import rigkit
def _low():                                        # the PC is shared: everything of mine runs at idle priority, ffmpeg inherits it
    if os.name=='nt':
        import ctypes; k=ctypes.windll.kernel32; k.GetCurrentProcess.restype=ctypes.c_void_p; k.SetPriorityClass.argtypes=(ctypes.c_void_p,ctypes.c_uint32); k.SetPriorityClass(k.GetCurrentProcess(),0x40)
_low()
from rigkit import un
HERE=rigkit.HERE; R=rigkit.Rig(); K=np.load(HERE+'data/rigmesh.npz'); V=K['v'].astype(float); I=K['I'].astype(int); W=K['W'].astype(float); IX=R.ix; NM=np.array(R.names); G=9.81
def grp(names,th=.5): return np.nonzero((W*np.isin(I,[IX[n] for n in names])).sum(1)>th)[0]
def fk(q,p):
    F=len(q); M=np.empty((F,R.n,4,4)); r=rigkit.qmat(q)
    for i in range(R.n): m=np.tile(np.eye(4),(F,1,1)); m[:,:3,:3]=r[:,i]; m[:,:3,3]=p[:,i]; l=R.loc[i]@m; M[:,i]=l if R.par[i]<0 else M[:,R.par[i]]@l
    return M
def turned(M,m):              # turning clips: the code turns the root, see root_yaw in the notes of the clip
    if 'root_yaw' not in m: return M
    a=np.radians(m['root_yaw']); Z=np.tile(np.eye(4),(len(a),1,1)); Z[:,0,0]=Z[:,1,1]=np.cos(a); Z[:,1,0]=np.sin(a); Z[:,0,1]=-np.sin(a); return Z[:,None]@M
def skin(S,ids): v=np.c_[V[ids],np.ones(len(ids))]; o=np.zeros((len(S),len(ids),3)); [o.__iadd__(np.einsum('fnij,nj->fni',S[:,I[ids,k]][:,:,:3],v)*W[ids,k][None,:,None]) for k in range(4)]; return o
# hinge ranges against the rest pose, degrees about local X (then how far it may turn about the other two)
LIM=dict(Spine_01=(-24,34,20,20),Spine_02=(-26,34,22,22),Spine_03=(-28,34,24,24),Neck_01=(-46,48,34,30),Neck_02=(-44,44,32,30),Head=(-52,48,40,40),Jaw=(-31,14,4,4),UpperArm=(-80,155,95,95),Forearm=(-46,112,10,10),Hand=(-92,96,48,92),Thigh=(-108,66,38,48),Calf=(-86,68,12,14),Hock=(-78,72,14,14),Paw=(-78,98,16,22),Clavicle=(-40,42,34,30),LidUp=(-1,39,3,3),Ear_01=(-28,62,30,60),Ear_02=(-20,40,6,6))      # bend min, max, sideways, twist
CAP={'chest':('Spine_02','Spine_03',.17),'belly':('Pelvis','Spine_02',.15)}
def seg(p1,q1,p2,q2):       # closest distance of two segments, arrays (F,3)
    d1,d2,r=q1-p1,q2-p2,p1-p2; a,e,f=(d1*d1).sum(1),(d2*d2).sum(1),(d2*r).sum(1); c,b=(d1*r).sum(1),(d1*d2).sum(1); den=a*e-b*b; s=np.clip(np.where(den>1e-9,(b*f-c*e)/np.maximum(den,1e-9),0),0,1); t=np.clip((b*s+f)/e,0,1); s=np.clip((b*t-c)/a,0,1); return np.linalg.norm(p1+d1*s[:,None]-p2-d2*t[:,None],axis=1)
PAD={}
for s in 'RL':
    toe=grp(['Toe_%d_%s'%(k,s) for k in(1,2,3,4)]); PAD['toes_'+s]=toe[(V[toe,2]<.012)]
    paw=grp(['Paw_'+s]); PAD['ball_'+s]=paw[V[paw,2]<.012]
for s in 'RL':              # pads of the last two finger joints, palm side
    g=np.concatenate([grp([f'{f}_0{j}_{s}' for f in('Index','Middle','Ring')]) for j in(2,3)]); d=(V[g]-R.head[IX['Middle_02_'+s]])@R.R[IX['Hand_'+s]][:,2]; PAD['hand_'+s]=g
SOLE={**{'foot_'+s:grp(['Paw_'+s]+['Toe_%d_%s'%(j,s) for j in(1,2,3,4)]) for s in 'RL'},**{'hand_'+s:grp(['Hand_'+s]+[f'{f}_0{j}_{s}' for f in('Thumb','Index','Middle','Ring','Pinky') for j in(1,2,3)]) for s in 'RL'}}
CLAW=set();
for f in('Thumb','Index','Middle','Ring','Pinky'):
    for s in 'RL': b=IX[f'{f}_03_{s}']; g=grp([NM[b]]); y=((V[g]-R.head[b])@R.R[b])[:,1]; CLAW|=set(g[y>.062].tolist())
for k in(1,2,3,4):
    for s in 'RL': b=IX[f'Toe_{k}_{s}']; g=grp([NM[b]]); y=((V[g]-R.head[b])@R.R[b])[:,1]; CLAW|=set(g[y>.125].tolist())
claw=np.zeros(len(V),bool); claw[list(CLAW)]=True
_h=np.zeros(len(V),bool); [_h.__setitem__(g,True) for g in SOLE.values()]; _h|=claw; _h[::5]=True; FEW=np.nonzero(_h)[0]      # hands and paws whole, every fifth point of the rest
def check(path,verb=False):
    z=np.load(path,allow_pickle=True); q,p=z['q'].astype(float),z['p'].astype(float); m=json.loads(str(z['meta'])); F=len(q); M=turned(fk(q,p),m); S=M@R.inv; loop=m['loop']; v=m['speed']; nm=os.path.basename(path)[:-4]; out=[]; bad=[]
    ids=FEW; P=np.zeros((F,len(V),3),np.float32); P[:,:,2]=9; P[:,ids]=np.concatenate([skin(S[a:a+20],ids) for a in range(0,F,20)]); zb=P[:,~claw,2]; zc=P[:,claw,2]; lo=zb.min(1); f=int(lo.argmin()); vi=np.nonzero(~claw)[0][zb[f].argmin()]; low=-1000*lo.min(); fc=int(zc.min(1).argmin()); vc=np.nonzero(claw)[0][zc[fc].argmin()]; out.append('low %.0f mm (f%d %s) claws %.0f (f%d %s)'%(low,f,NM[I[vi,0]],-1000*zc.min(),fc,NM[I[vc,0]]))
    if low>14 or zc.min()<-.030: bad.append('ground')
    sl=[]
    for a,b,c in m['contacts']:
        s=a[-1]; f0,f1=int(np.ceil(b-1e-6)),int(np.floor(c+1e-6)); fr=np.arange(f0,f1+1)
        if len(fr)<2: continue
        k=fr%F if loop else np.minimum(fr,F-1); g=SOLE[a]; Q=P[k][:,g]; c_=np.zeros(2); far=0.; path=[]         # only points that touch the ground in two pictures running may be asked to stand still
        for u in range(len(fr)-1):
            z2=np.maximum(Q[u,:,2],Q[u+1,:,2]); on=z2<max(.018,np.sort(z2)[8]); c_=c_+(Q[u+1,on,:2]-Q[u,on,:2]).mean(0)-np.array((0,v/30.)); far=max(far,np.hypot(*c_)); path.append('%.0f/%.0f(%.0f,%s)'%(c_[0]*1000,-c_[1]*1000,z2.min()*1000,NM[I[g[on],0]][0]))
        sl.append((far*1000,a,b,c)); verb and print('   ',nm,a,'%.1f-%.1f'%(b,c),'slip mm side/fwd (height, on):',' '.join(path))
    if sl: d=max(sl); out.append('slide %.0f mm (%s %.1f-%.1f)'%d); bad+=['slide'] if d[0]>25 else []
    qd=lambda a,b:np.degrees(2*np.arccos(np.clip(np.abs((a*b).sum(-1)),0,1)))
    if loop:
        X=M[:,:,:3,3]; st=np.linalg.norm(np.roll(X,-1,0)-X,axis=2); a2=np.linalg.norm(np.roll(X,-1,0)-2*X+np.roll(X,1,0),axis=2)*1000; s_=max(a2[0].max(),a2[-1].max()); o_=a2[1:-1].max(0).max(); j=int(a2[[0,-1]].max(0).argmax()); out.append('seam bend %.0f mm (%s) inside max %.0f'%(s_,NM[j],o_)); bad+=['seam'] if s_>1.15*o_ and s_>12 else []
    ang=qd(q[1:],q[:-1]); Q=np.concatenate([q,q[:2]]) if loop else q; w=[]
    dq=rigkit.qmul(Q[:-1]*np.array((1,-1,-1,-1.)),Q[1:]); dq*=np.sign(dq[...,:1]+1e-12); rv=2*dq[...,1:]*30; ac=np.linalg.norm(rv[1:]-rv[:-1],axis=2)*30; big=np.isin(NM,[x for x in NM if x.rstrip('_RL').rstrip('_') in('Pelvis','Spine_01','Spine_02','Spine_03','Neck_01','Neck_02','Head','Clavicle','UpperArm','Forearm','Thigh','Calf','Hock') or x[:-2] in('Clavicle','UpperArm','Forearm','Thigh','Calf','Hock')]); a_=ac[:,big]; f,b=np.unravel_index(a_.argmax(),a_.shape); out.append('sharpest %s f%d %.0f rad/s2'%(NM[big][b],f+1,a_.max()))
    lim=[]
    for i,n in enumerate(NM):
        k=n[:-2] if n[-2:] in('_R','_L') else n
        if k in LIM:
            a,b,o,w_=LIM[k]; r=rigkit.qmat(q[:,i]); y=r[:,:,1]; x=np.degrees(np.arctan2(y[:,2],y[:,1])); sd=np.degrees(np.arcsin(np.clip(-y[:,0],-1,1))); tw=np.abs(rigkit.ytwist(q[:,i]*np.sign(q[:,i,:1]+1e-12))); t=[]
            if x.min()<a-1 or x.max()>b+1: j=x.argmin() if x.min()<a-1 else x.argmax(); t.append('bend %.0f..%.0f (%d..%d, f%d)'%(x.min(),x.max(),a,b,j))
            if np.abs(sd).max()>o+1: t.append('side %.0f (%d, f%d)'%(np.abs(sd).max(),o,np.abs(sd).argmax()))
            if tw.max()>w_+1: t.append('twist %.0f (%d, f%d)'%(tw.max(),w_,tw.argmax()))
            if t: lim.append(n+' '+' '.join(t))
    if lim: out.append('LIMITS '+'; '.join(lim)); bad.append('limits')
    hit=[]; X=M[:,:,:3,3]; T=X+M[:,:,:3,1]*R.len[None,:,None]
    J=lambda n,s='':X[:,IX[n+s]]
    for s in 'RL':
        o='L' if s=='R' else 'R'; fore=(J('Forearm_',s),J('Hand_',s)); hand=(J('Hand_',s),T[:,IX['Middle_01_'+s]]); cal=(J('Calf_',s),J('Hock_',s)); met=(J('Hock_',s),J('Paw_',s)); ch=X[:,IX['Spine_02']]+M[:,IX['Spine_02'],:3,2]*-.05; ch2=T[:,IX['Spine_03']]+M[:,IX['Spine_03'],:3,2]*-.08; be=X[:,IX['Pelvis']]
        for a,(A,ra) in dict(forearm=(fore,.05),hand=(hand,.045)).items():
            for b,(B,rb) in dict(chest=((ch,ch2),.20),belly=((be,ch),.17),thigh=((J('Thigh_',s),J('Calf_',s)),.115),thigh2=((J('Thigh_',o),J('Calf_',o)),.115),shin=(cal,.075),shin2=((J('Calf_',o),J('Hock_',o)),.075),meta=(met,.05),head=((J('Head'),T[:,IX['Head']]),.11),hand2=((J('Hand_',o),T[:,IX['Middle_01_'+o]]),.045),fore2=((J('Forearm_',o),J('Hand_',o)),.05)).items():
                d=(ra+rb-seg(*A,*B))*1000; f=int(d.argmax())
                if d[f]>18: hit.append('%s_%s in %s %.0f (f%d)'%(a,s,b,d[f],f))
        d=(.05+.05-seg(*met,J('Hock_',o),J('Paw_',o)))*1000; f=int(d.argmax())
        if s=='R' and d[f]>8: hit.append('feet touch %.0f (f%d)'%(d[f],f))
        d=(.075+.075-seg(*cal,J('Calf_',o),J('Hock_',o)))*1000; f=int(d.argmax())
        if s=='R' and d[f]>8: hit.append('shins touch %.0f (f%d)'%(d[f],f))
    if hit: out.append('HIT '+'; '.join(hit)); bad.append('hit')
    print('%-13s %3d f %.2f s %s | '%(nm,F,m['seconds'],'loop v%.1f'%v if loop else 'once')+' | '.join(out)+('  << '+','.join(bad) if bad else '  OK')); sys.stdout.flush(); return bad
def weight(names):      # height of the centre of mass and the push of the ground in body weights, frame by frame; below 0 = the ground would have to pull
    import an_core as A
    for n in names:
        z=np.load(HERE+'clips/%s.npz'%n,allow_pickle=True); m=json.loads(str(z['meta'])); M=turned(fk(z['q'].astype(float),z['p'].astype(float)),m); c=A.com(M[:,:,:3,:3]@np.swapaxes(R.R,1,2)[None],M[:,:,:3,3]); c=np.r_[c[-2:],c,c[:2]] if m['loop'] else np.r_[c[:1],c[:1],c,c[-1:],c[-1:]]
        a=(c[2:]-2*c[1:-1]+c[:-2])*900; f=1+a[1:-1,2]/G; h=a[1:-1,:2]/G; r=slice(0,int(os.environ.get('NW','40'))); print(n,'height',' '.join('%.2f'%x for x in c[2:-2,2][r])); print('   push  ',' '.join('%4.1f'%x for x in f[r])); print('   fwd   ',' '.join('%4.1f'%-x for x in h[r,1])); print('   side  ',' '.join('%4.1f'%x for x in h[r,0]))
if __name__=='__main__':
    if '-w' in sys.argv: weight([a for a in sys.argv[1:] if a[0]!='-']); sys.exit()
    n=[a for a in sys.argv[1:] if a[0]!='-'] or sorted(os.path.basename(x)[:-4] for x in glob.glob(HERE+'clips/*.npz') if os.path.basename(x)[0]!='_'); b=[x for x in n if check(HERE+'clips/%s.npz'%x,'-v' in sys.argv)]; print(len(n),'clips,',len(b),'with remarks',b)
