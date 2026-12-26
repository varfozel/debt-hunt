# the shared skeleton: names follow Unity's HumanBodyBones; positions come from each MakeHuman body
import numpy as np
SIDE=('Left','Right')
FING=('Thumb','Index','Middle','Ring','Little'); SEG=('Proximal','Intermediate','Distal')
NAMES=['Hips','Spine','Chest','UpperChest','Neck','Head','Jaw','LeftEye','RightEye']
PAR={'Hips':None,'Spine':'Hips','Chest':'Spine','UpperChest':'Chest','Neck':'UpperChest','Head':'Neck','Jaw':'Head','LeftEye':'Head','RightEye':'Head'}
for s in SIDE:
    for n,p in (('Shoulder','UpperChest'),('UpperArm','*Shoulder'),('LowerArm','*UpperArm'),('Hand','*LowerArm')): NAMES.append(s+n); PAR[s+n]=p.replace('*',s)
    for f in FING:
        for k,g in enumerate(SEG): NAMES.append(s+f+g); PAR[s+f+g]=s+f+SEG[k-1] if k else s+'Hand'
for s in SIDE:
    for n,p in (('UpperLeg','Hips'),('LowerLeg','*UpperLeg'),('Foot','*LowerLeg'),('Toes','*Foot')): NAMES.append(s+n); PAR[s+n]=p.replace('*',s)
IX={n:i for i,n in enumerate(NAMES)}
# MakeHuman "default" rig group -> our bone
def mhmap(b):
    side='Left' if b.endswith('.L') else 'Right' if b.endswith('.R') else ''; s=b.split('.')[0]
    if s in('root','pelvis','spine05'): return 'Hips'
    if s in('spine04','spine03'): return 'Spine'
    if s=='spine02': return 'Chest'
    if s in('spine01','breast'): return 'UpperChest'
    if s in('neck01','neck02'): return 'Neck'
    if s=='neck03' or s=='head': return 'Head'
    if s=='eye': return side+'Eye'
    if s in('jaw','special04','oris01','oris02','oris06','oris07') or s.startswith('tongue'): return 'Jaw'
    if s in('clavicle','shoulder01'): return side+'Shoulder'
    if s.startswith('upperarm'): return side+'UpperArm'
    if s.startswith('lowerarm'): return side+'LowerArm'
    if s=='wrist' or s.startswith('metacarpal'): return side+'Hand'
    if s.startswith('finger'): a,k=s[6:].split('-'); return side+FING[int(a)-1]+SEG[int(k)-1]
    if s.startswith('upperleg'): return side+'UpperLeg'
    if s.startswith('lowerleg'): return side+'LowerLeg'
    if s=='foot': return side+'Foot'
    if s.startswith('toe'): return side+'Toes'
    return 'Head'
def weights(z):
    bn=[str(b) for b in z['bn']]; A=z['W']; W=np.zeros((len(A),len(NAMES)),np.float32)
    for i,b in enumerate(bn): W[:,IX[mhmap(b)]]+=A[:,i]
    return W/W.sum(1,keepdims=True)
def heads(z):
    bn=[str(b) for b in z['bn']]; H={b:z['bh'][i] for i,b in enumerate(bn)}; T={b:z['bt'][i] for i,b in enumerate(bn)}; J={}
    J['Hips']=H['spine05']; J['Spine']=H['spine04']; J['Chest']=H['spine02']; J['UpperChest']=H['spine01']; J['Neck']=H['neck01']; J['Head']=H['head']; J['Jaw']=H['jaw']; E={}
    for s,q in (('Left','.L'),('Right','.R')):
        J[s+'Eye']=H['eye'+q]; J[s+'Shoulder']=H['clavicle'+q]; J[s+'UpperArm']=H['upperarm01'+q]; J[s+'LowerArm']=H['lowerarm01'+q]; J[s+'Hand']=H['wrist'+q]
        for i,f in enumerate(FING):
            for k,g in enumerate(SEG): J[s+f+g]=H[f'finger{i+1}-{k+1}{q}']
            E[s+f]=T[f'finger{i+1}-3{q}']
        J[s+'UpperLeg']=H['upperleg01'+q]; J[s+'LowerLeg']=H['lowerleg01'+q]; J[s+'Foot']=H['foot'+q]; J[s+'Toes']=(H['toe1-1'+q]+H['toe2-1'+q]+H['toe3-1'+q]+H['toe4-1'+q])/4; E[s+'Toes']=(T['toe1-2'+q]+T['toe2-3'+q]+T['toe3-3'+q])/3
    return {k:np.asarray(v,float) for k,v in J.items()},{k:np.asarray(v,float) for k,v in E.items()}
def arc(a,b):   # shortest rotation a -> b
    a=a/np.linalg.norm(a); b=b/np.linalg.norm(b); v=np.cross(a,b); c=a@b; K=np.array([[0,-v[2],v[1]],[v[2],0,-v[0]],[-v[1],v[0],0]]); return np.eye(3)+K+K@K/(1+c)
def rot(axis,deg):
    a=np.asarray(axis,float); a=a/np.linalg.norm(a); t=np.radians(deg); K=np.array([[0,-a[2],a[1]],[a[2],0,-a[0]],[-a[1],a[0],0]]); return np.eye(3)+np.sin(t)*K+(1-np.cos(t))*K@K
def fk(J,L,root=None):
    """L: rotation per bone relative to its parent, written in the rest pose's world axes. Returns world rotations and joint places"""
    G={}; Q={}
    for n in NAMES:
        p=PAR[n]; l=L.get(n); g=G[p] if p else np.eye(3); G[n]=g if l is None else g@l; Q[n]=J[n]+(0 if root is None else np.asarray(root)) if p is None else Q[p]+G[p]@(J[n]-J[p])
    return G,Q
def inverse(J,G,Q): return np.stack([np.concatenate([G[n].T,(J[n]-G[n].T@Q[n])[:,None]],1) for n in NAMES])   # (bones,3,4) world -> rest
def pose(P,W,J,R,E=None):
    """R: world space rotation per bone relative to rest (inherits the parent's if missing). Returns moved points, joints, ends"""
    G={}; Q={}
    for n in NAMES:
        p=PAR[n]; r=R.get(n, G[p] if p else np.eye(3)); G[n]=r; Q[n]=J[n].copy() if p is None else Q[p]+G[p]@(J[n]-J[p])
    O=np.zeros_like(P)
    for i,n in enumerate(NAMES):
        w=W[:,i]; m=w>0
        if m.any(): O[m]+=w[m,None]*((P[m]-J[n])@G[n].T+Q[n])
    X=None
    if E is not None: X={k:Q[b]+G[b]@(v-J[b]) for k,v in E.items() for b in [k if k in Q else k+'Distal']}
    return O,Q,X,G
