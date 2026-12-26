"""check.py CLIPS|all IDS|all [quick]   measures the stored clips (30 fps, as delivered) and prints one line each; '!' marks a value over its limit.
slide  mm a sole point travels over the ground while it carries (largest per contact)      sink  mm the deepest boot or body vertex goes under the ground
gap    mm the lowest boot point hovers at worst while the foot should carry                seam  jump of joint speed at the loop point, against the largest elsewhere in the clip
pop    largest change of a bone's turning speed from frame to frame, deg/frame^2           lim   joints outside their range, deg over
hand   cm between hands/forearms and trunk/thighs (minus = inside)                         legs  cm between the two legs          arm  smallest side angle of the upper arm, deg"""
import sys,os,glob
for v in ('OPENBLAS_NUM_THREADS','MKL_NUM_THREADS'): os.environ[v]='1'
import multiprocessing as mp
from core import *; import store
from scipy.spatial import cKDTree
LIM=dict(knee=(-1,155),elbow=(-1,150),hip=(-35,128),ankle=(-52,38),hipside=(-32,48),neck=60,head=55,spine=(-22,48),wrist=70)
_m={}
def man(c):
    if c not in _m:
        z=mannequin(c); W=z['W']; col=lambda f:W[:,[f(n) for n in NAMES]].sum(1)
        z['hand']={k:np.where(col(lambda n:n.startswith(k) and any(q in n for q in ('Hand','LowerArm','Thumb','Index','Middle','Ring','Little')))>.9)[0][::5] for k in SIDES}
        z['trunk']=np.where(col(lambda n:n in('Hips','Spine','Chest','UpperChest','Neck','Head') or 'UpperLeg' in n or 'LowerLeg' in n)>.93)[0][::2]
        z['leg']={k:np.where(col(lambda n:n in (k+'LowerLeg',k+'Foot',k+'Toes'))>.95)[0][::3] for k in SIDES}; z['limb']={k:np.where(col(lambda n:n in (k+'UpperLeg',k+'LowerLeg',k+'Foot',k+'Toes'))>.45)[0] for k in SIDES}
        z['boot']={k:np.where(col(lambda n:n in (k+'Foot',k+'Toes'))>.95)[0] for k in SIDES}
        F=np.concatenate([z['F'][:,[0,1,2]],z['F'][:,[0,2,3]]]); z['T']=F; _m[c]=z
    return _m[c]
def normals(V,F):
    n=np.zeros_like(V); f=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]])
    for i in range(3): np.add.at(n,F[:,i],f)
    return unit(n)
def clear(V,N,a,b,near=.14):
    """signed distance in metres of points a to the surface points b, worst one"""
    t=cKDTree(V[b]); d,i=t.query(V[a],k=1); e=V[a]-V[b][i]; s=(e*N[b][i]).sum(1); d=np.where((s<-.7*d)&(d<near),-d,d); return d.min()      # inside: the nearest surface looks away from the point, not only past it
def bend(tr,k,c,a,b): return np.degrees(np.arccos(np.clip((mv(tr.G[k+a],c.d1)*mv(tr.G[k+b],c.d2)).sum(-1),-1,1)))
def measure(a):
    who,clip,quick=a
    try: tr=store.load(who,clip)
    except Exception as e: return (who,clip,None,str(e))
    P=tr.P; m=tr.meta; n=tr.n; loop=m.get('loop',False); o={}; tr.finish(); z=man(who); upper=m.get('mask','full')!='full'
    d=np.radians(m.get('dir',0.)); vel=m.get('speed',0.)*np.array([np.sin(d),-np.cos(d),0]); t=np.arange(n)/FPS
    # feet
    sl=0; gap=0
    for k in SIDES:
        so=P.sole[k]; pts=dict(heel=tr.at(k+'Foot',so['heel']),ball=tr.at(k+'Foot',so['ball']),toe=tr.at(k+'Toes',so['toe'])); low=np.min([p[:,2] for p in pts.values()],0)
        for w in m.get('contact'+k[0],[]):
            f=np.arange(w[0],w[1]+1); ii=f%n if loop else np.clip(f,0,n-1); gap=max(gap,low[ii].max() if len(ii) else 0)
            st=[]
            for p in pts.values():
                q=p[ii]+vel*(f/FPS)[:,None]; on=q[:,2]<low[ii]+.004; st.append(np.where(on[1:]&on[:-1],np.linalg.norm(np.diff(q[:,:2],axis=0),axis=1),9.))
            if len(f)>1: x=np.min(st,0); sl=max(sl,x[x<9].sum())      # a sole that rolls has one point at rest; what all points do together is slide
    o['slide']=sl*1e3; o['gap']=gap*1e3
    # mesh against the ground
    fr=np.arange(0,n,1 if n<60 else 2); V=skin(pick(tr,fr),z); lift=np.array(m.get('lift',np.zeros(n)))[fr] if 'lift' in m else 0; o['sink']=-min(0,(V[...,2].min(1)+lift).min())*1e3
    # seam and pops
    J=np.stack([tr.Q[b]-tr.root for b in NAMES if not any(q in b for q in SEG)],1); 
    ang=[]
    for b in NAMES:
        L=T_(tr.G[PAR[b]])@tr.G[b] if PAR[b] else tr.G[b]
        w=log(T_(L)@np.roll(L,-1,0)); ang.append(w if loop else w[:-1])
    A=np.stack(ang,1); dA=np.linalg.norm(np.roll(A,-1,0)-A if loop else np.diff(A,axis=0),axis=-1); o['pop']=dA.max(); i=np.unravel_index(dA.argmax(),dA.shape); o['popat']='%s@%d'%(NAMES[i[1]],i[0]+1)
    if loop:
        X=np.concatenate([J,tr.root[:,None]],1); acc=np.linalg.norm(np.roll(X,-1,0)-2*X+np.roll(X,1,0),axis=-1).max(1); se=max(acc[0],acc[-1]); o['seam']=se*1e3; o['seamx']=se/max(acc[1:-1].max(),1e-9)
    # joints
    lim=[]
    def chk(name,v,r): 
        e=np.maximum(np.maximum(r[0]-v,np.asarray(v)-r[1]),0); x=e.max()
        if x>.5: lim.append('%s %.0f@%d'%(name,x,int(np.argmax(e))))
    for k in SIDES:
        chk('knee'+k[0],bend(tr,k,P.leg[k],'UpperLeg','LowerLeg'),LIM['knee']); chk('elbow'+k[0],bend(tr,k,P.arm[k],'UpperArm','LowerArm'),LIM['elbow']); u=mv(T_(tr.G['Hips'])@tr.G[k+'UpperLeg'],P.leg[k].d1); chk('hip'+k[0],np.degrees(np.arctan2(-u[:,1],-u[:,2])),LIM['hip']); chk('hipside'+k[0],SG[k]*np.degrees(np.arcsin(np.clip(u[:,0],-1,1))),LIM['hipside'])
        chk('ankle'+k[0],-log(T_(tr.G[k+'LowerLeg'])@tr.G[k+'Foot'])[:,0],LIM['ankle']); chk('wrist'+k[0],np.linalg.norm(log(T_(tr.G[k+'LowerArm'])@tr.G[k+'Hand'])*[1,1,1],axis=1)*.8,(0,LIM['wrist']))
    s_=log(T_(tr.G['Hips'])@tr.G['UpperChest']); chk('spine',s_[:,0],LIM['spine']); chk('spineyaw',np.abs(s_[:,2]),(0,44)); chk('neck',np.linalg.norm(log(T_(tr.G['UpperChest'])@tr.G['Head']),axis=1),(0,LIM['neck']+10)); o['lim']=','.join(lim)
    # room between the limbs, side angle of the upper arms (in the chest's frame)
    e=[]
    for k in SIDES: u=mv(T_(tr.G['UpperChest'])@tr.G[k+'UpperArm'],P.arm[k].d1); a_=SG[k]*np.degrees(np.arcsin(np.clip(u[:,0],-1,1))); hang=np.abs(np.degrees(np.arctan2(-u[:,1],-u[:,2])))<22; e.append(a_[hang] if hang.any() else [99.])
    o['arm']=min(np.min(q) for q in e)
    if not quick:
        h=[9.,9.]; g=9.; hw=['','']
        for j in range(0,len(fr),1 if len(fr)<40 else 2):
            N=normals(V[j],z['T'])
            for i,k in enumerate(SIDES):
                x=clear(V[j],N,z['hand'][k],z['trunk'])
                if x<h[i]: h[i]=x; hw[i]='@%d'%fr[j]
            g=min(g,clear(V[j],N,z['leg']['Left'],z['limb']['Right'],.05))
        T_h=pick(tr,fr); x=hung(T_h,V,z); o['bag']=None if x is None else (x[0],int(fr[x[1]]),x[2])
        o['hand']=(h[0]*100,h[1]*100); o['handat']=hw; o['legs']=g*100
    return (who,clip,o,m)
# things that hang on the hips, as boxes in the rest pose (centre, half size): the collector's ledger rides on the Hips bone, the satchel of d3 on Bag
def boxes(P):
    if P.id=='col': return [('Hips','Left',np.array([.20,-.015,1.11]),np.array([.05,.115,.16]))]
    if P.id=='d3': return [('Bag','Right',np.array([-.262,.009,.811]),np.array([.054,.162,.136]))]      # measured on the modeller's d3_pack and d3_packflap
    return []
def hung(tr,V,z):
    """smallest distance in cm between the arm of that side and the thing on the hip, with the frame"""
    o=None
    for b,k,c,h in boxes(tr.P):
        p=V[:,z['hand'][k]]; q=np.einsum('nji,nvj->nvi',tr.G[b],p-tr.Q[b][:,None])+tr.P.J[b]-c; d=np.abs(q)-h; s=np.linalg.norm(np.maximum(d,0),axis=2)+np.minimum(d.max(2),0); m=s.min(1); o=(m.min()*100,int(m.argmin()),(m<.0).sum())
    return o
MAX=dict(slide=4.,gap=6.,sink=8.,pop=38.,seamx=1.25)
def line(r):
    who,clip,o,m=r
    if o is None: return '%-14s %-4s %s'%(clip,who,m)
    f=lambda k,s:('!' if k in MAX and o[k]>MAX[k] else ' ')+s%o[k]; a='%-13s %-3s '%(clip,who) +'slide%s gap%s sink%s pop%s (%s) '%(f('slide','%4.1f'),f('gap','%4.1f'),f('sink','%4.1f'),f('pop','%4.0f'),o['popat'])
    if 'seam' in o: a+='seam%s x%.2f '%(('!' if o['seamx']>MAX['seamx'] and o['seam']>1.5 else ' ')+'%.1f'%o['seam'],o['seamx'])
    a+='arm %s%.0f '%('!' if o['arm']<(14 if who=='d1' else 11)-1.5 else '',o['arm'])
    if 'hand' in o: a+='hand L%s%.1f%s R%s%.1f%s legs%s%.1f '%('!' if o['hand'][0]<1.5 else ' ',o['hand'][0],o['handat'][0],'!' if o['hand'][1]<1.5 else ' ',o['hand'][1],o['handat'][1],'!' if o['legs']<.3 else ' ',o['legs'])
    if o.get('bag'): a+='bag%s%.1f@%d '%(('!' if o['bag'][0]<1. else ' ',)+o['bag'][:2])
    return a+('! LIMIT '+o['lim'] if o['lim'] else '')
if __name__=='__main__':
    ids=['d1','d2','d3','d4','col'] if len(sys.argv)<3 or sys.argv[2]=='all' else sys.argv[2].split(','); quick='quick' in sys.argv; jobs=[]
    for c in ids:
        have=sorted(os.path.basename(p)[:-4] for p in glob.glob(os.path.join(HERE,'data',c,'*.npz'))); jobs+=[(c,q,quick) for q in (have if sys.argv[1]=='all' else sys.argv[1].split(',')) if q in have]
    jobs.sort(key=lambda x:(x[1],x[0]))
    with mp.Pool(min(int(os.environ.get('PROCS','4')),max(1,len(jobs)))) as p:
        for r in p.imap(measure,jobs): print(line(r),flush=True)
