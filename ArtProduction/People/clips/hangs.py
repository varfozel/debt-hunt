"""The collector's ledger (left hip) and the satchel of Debtor_3 (right hip): a freely hanging arm swings outside them.
aside(tr, dt, loop) turns the whole arm sideways in the shoulder, only while and only as far as hand or forearm would be in the thing. Used by store.save for the clips in FREE."""
from core import *
FREE=('Walk','WalkSlow','Run','WalkBack','StrafeLeft','StrafeRight','CrouchWalk','Idle','Jump','Fall','Land','Hit','Death','GetUp','Vault','VaultLight','CollectorWalk','CollectorTurn','CollectorTurnRight','CollectorLeave')
def aside(tr,dt,loop,margin=.007,its=4):
    import check; from mix import under; from scipy.ndimage import maximum_filter1d
    P=tr.P; B=check.boxes(P)
    if not B: return 0.
    z=check.man(P.id); top=0.
    for b,k,c,h in B:
        g=SG[k]; i=z['hand'][k]; sub=dict(V=z['V'][i],W=z['W'][i]); below=under(k+'UpperArm')[1:]; md='wrap' if loop else 'nearest'
        for it in range(its):
            tr.finish(); p=skin(tr,sub); q=np.einsum('nji,nvj->nvi',np.broadcast_to(tr.G[b],(tr.n,3,3)),p-tr.Q[b][:,None])+P.J[b]-c; ins=(np.abs(q[...,1])<h[1]+.012)&(np.abs(q[...,2])<h[2]+.012)&(g*q[...,0]>-h[0]-.03); need=np.where(ins,np.maximum(h[0]+margin-g*q[...,0],0),0); S=tr.Q[k+'UpperArm'][:,None]
            a=np.degrees(np.arctan2(need,np.maximum(np.linalg.norm(p-S,axis=2),.15))).max(1)
            if a.max()<.15: break
            m=2*max(1,int(round(.07/dt)))+1; e=smooth(maximum_filter1d(a,m,mode=md),dt,.045,loop); top=max(top,e.max()); ax=mv(np.broadcast_to(tr.G['Hips'],(tr.n,3,3)),Y); L={x:T_(tr.G[PAR[x]])@tr.G[x] for x in below}; tr.put(k+'UpperArm',rot(ax,-g*e)@tr.G[k+'UpperArm'])
            for x in below: tr.turn(x,L[x])
    tr.finish(); return top
