# my models in the poses of the clips: posed('d1','Walk@.3+HoldLight@0') -> function for view.Scene(pose=...)
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import numpy as np, json
CL=(DH_WORK + '/people/clips/data/'); D=None
def skeleton():
    global D
    if D is None: D=json.load(open((DH_WORK + '/people/rig/skeleton.json')))
    return D
def under(top):
    d=skeleton(); n,p=d['names'],d['parents']; p=p if isinstance(p,dict) else dict(zip(n,p)); o=set()
    for b in n:
        q=b
        while q:
            if q==top: o.add(b); break
            q=p[q]
    return o
MASK=dict(leftarm=('LeftShoulder',),rightarm=('RightShoulder',),upper=('Chest',),arms=('LeftShoulder','RightShoulder'))
def armframe(cid,name):
    """first person: the poses the game gives the arms (made by the helper of hands), arms:NAME"""
    A=json.load(open((DH_WORK + '/work/bodies/arms/arms_poses.json')))[cid]; A=A.get(name) or A['empty' if 'empty' in A else next(k for k in A if k.startswith(name))]; d=skeleton(); J={b:np.array(d['people'][cid]['head'][b]) for b in d['names']}; G={b:np.eye(3) for b in J}; Q=dict(J)
    for b,q in A.items(): G[b]=np.array(q['g'],float); Q[b]=np.array(q['p'],float)
    return G,Q,J
def eye(cid): J=skeleton()['people'][cid]['head']; return (np.array(J['LeftUpperArm'])+np.array(J['RightUpperArm']))/2+[0,-.05,.23]
def frame(cid,spec):
    """world rotation and place of every bone; first clip moves all, the others only their mask"""
    d=skeleton(); n=d['names']; p=d['parents']; p=p if isinstance(p,dict) else dict(zip(n,p)); J={b:np.array(d['people'][cid]['head'][b]) for b in n}; L=None
    for i,q in enumerate(spec.split('+')):
        clip,_,fr=q.partition('@'); z=np.load(f'{CL}{cid}/{clip}.npz'); m=len(z['L']); k=int(round(float(fr or 0)*(m-1))) if ('.' in fr or not fr) else min(int(fr),m-1); A=z['L'][k].astype(float)
        if i==0: L=A.copy(); hips=z['hips'][k]; pack=z['pack'][k]
        else:
            mask=str(json.loads(str(z['meta'])).get('mask','upper')); on=set().union(*[under(t) for t in MASK.get(mask,('Chest',))])
            for j,b in enumerate(n):
                if b in on: L[j]=A[j]
    G={};Q={}
    for j,b in enumerate(n):
        if not p[b]: G[b]=L[j]; Q[b]=J[b]+hips
        else: G[b]=G[p[b]]@L[j]; Q[b]=Q[p[b]]+G[p[b]]@(J[b]-J[p[b]])
    Q['Pack']=Q['Pack']+G['UpperChest']@pack; return G,Q,J
def socket(cid,spec,bone):
    """axes (columns x, y top, z along the thing) and place of a socket in a pose"""
    G,Q,J=armframe(cid,spec[5:]) if spec.startswith('arms:') else frame(cid,spec); return G[bone]@np.array(skeleton()['people'][cid]['matrix'][bone],float)[:3,:3],Q[bone]
COAT=dict(back=.5,l0=40.,l1=40.,wide=.04,outw=0.,lim=28.,more=1.)     # the numbers of CampaignSteps.Coat: share of the sideways swing for the back flap when the leg goes outward, lift from which the cloth gives way to the side, over how many degrees, how far, and more of it for a leg that goes outward
def coat(G,Q,J):
    """the four bones of a long coat as CampaignSteps.cs (Coat, Flap.Hang) hangs them on the thighs, without the falling back. The clips know nothing of it"""
    S=G['Hips']@np.array([[-1.,0,0],[0,0,-1],[0,1,0]]); c,s=np.cos,np.sin; r=np.radians; Room=.14       # axes of the body: right, up, ahead
    for q,sd in (('Left',-1),('Right',1)):
        leg=S.T@(Q[q+'LowerLeg']-Q[q+'UpperLeg']); leg/=np.linalg.norm(leg); lift=np.degrees(np.arctan2(leg[2],-leg[1])); raw=np.degrees(np.arcsin(np.clip(leg[0],-1,1))); out=float(np.clip(raw,-28,28)) if sd*raw<0 else float(np.clip(raw*COAT['more'],-COAT['lim'],COAT['lim']))
        over=max(0,lift-50); most=lift-over; away=sd*out; wide=sd*(COAT['wide']*np.clip((lift-COAT['l0'])/COAT['l1'],0,1)+COAT['outw']*np.clip(away/25,0,1)); back=COAT['back'] if away>0 else .5
        for b,push,way,aside in (('SkirtFront_',2+most*(.78+.0024*most)+over*.75 if lift>0 else lift*.55,-1,out),('SkirtBack_',1-lift*.8 if lift<0 else -lift*.2,1,out*back)):
            b+=q[0]; x,z=r(push*way),r(aside); T=np.array([[1,0,0],[0,c(x),-s(x)],[0,s(x),c(x)]])@np.array([[c(z),-s(z),0],[s(z),c(z),0],[0,0,1]]); a=r(push); room=Room*(1-c(a))+.012*np.clip(push/15,0,1) if push>0 else 0
            G[b]=S@T@S.T@G['Hips']; Q[b]=Q['Hips']+G['Hips']@(J[b]-J['Hips'])+S@np.array([s(z)*Room*(1-c(z))+wide,s(a)*room,-way*c(a)*room])
def posed(cid,spec,coats=False):
    G,Q,J=armframe(cid,spec[5:]) if spec.startswith('arms:') else frame(cid,spec)
    if coats: coat(G,Q,J)
    def f(V,N,W,bones):
        X=np.zeros_like(V); M=np.zeros_like(N)
        for j,b in enumerate(bones):
            w=W[:,j]; k=np.nonzero(w>1e-5)[0]
            if len(k): X[k]+=w[k,None]*((V[k]-J[b])@G[b].T+Q[b]); M[k]+=w[k,None]*(N[k]@G[b].T)
        s=W.sum(1,keepdims=True); return X/s,M/np.maximum(np.linalg.norm(M,axis=1,keepdims=True),1e-9)
    return f
