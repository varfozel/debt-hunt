# my models in the poses of the clips: posed('d1','Walk@.3+HoldLight@0') -> function for view.Scene(pose=...)
import numpy as np, json
CL='E:/bratgame/people/clips/data/'; D=None
def skeleton():
    global D
    if D is None: D=json.load(open('E:/bratgame/people/rig/skeleton.json'))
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
    A=json.load(open('E:/bratgame/work/bodies/arms/arms_poses.json'))[cid]; A=A.get(name) or A['empty' if 'empty' in A else next(k for k in A if k.startswith(name))]; d=skeleton(); J={b:np.array(d['people'][cid]['head'][b]) for b in d['names']}; G={b:np.eye(3) for b in J}; Q=dict(J)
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
def posed(cid,spec):
    G,Q,J=armframe(cid,spec[5:]) if spec.startswith('arms:') else frame(cid,spec)
    def f(V,N,W,bones):
        X=np.zeros_like(V); M=np.zeros_like(N)
        for j,b in enumerate(bones):
            w=W[:,j]; k=np.nonzero(w>1e-5)[0]
            if len(k): X[k]+=w[k,None]*((V[k]-J[b])@G[b].T+Q[b]); M[k]+=w[k,None]*(N[k]@G[b].T)
        s=W.sum(1,keepdims=True); return X/s,M/np.maximum(np.linalg.norm(M,axis=1,keepdims=True),1e-9)
    return f
