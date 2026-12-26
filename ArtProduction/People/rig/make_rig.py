# writes skeleton.json and the preview mannequins: run with $PY after the bodies changed
import sys,os,json,numpy as np
R=os.path.dirname(os.path.abspath(__file__)); sys.path[:0]=[os.path.join(R,'..','lib'),os.path.join(R,'..')]
import body,boots,geo,skel,panels,chars
from body import unit
EXTRA=['HandProp_R','HandProp_L','Pack','Bag','SkirtFront_L','SkirtFront_R','SkirtBack_L','SkirtBack_R','Hand_R','Hand_L']
EPAR=dict(HandProp_R='RightHand',HandProp_L='LeftHand',Pack='UpperChest',Bag='Hips',SkirtFront_L='Hips',SkirtFront_R='Hips',SkirtBack_L='Hips',SkirtBack_R='Hips',Hand_R='HandProp_R',Hand_L='HandProp_L')
NAMES=skel.NAMES+EXTRA; PAR={**skel.PAR,**EPAR}
def frame(y,z):   # bone matrix: Y along the bone, Z close to z, X = Y x Z
    y=unit(y); z=np.asarray(z,float); z=unit(z-y*(z@y)); return np.stack([np.cross(y,z),y,z],1)
out=dict(names=NAMES,parents=[PAR[n] for n in NAMES],deform=[n not in('HandProp_R','HandProp_L','Hand_R','Hand_L') for n in NAMES],units='metres, Z up, the person looks along -Y, its left hand is on +X, ground at z=0',people={})
for cid in ('d1','d2','d3','d4','col'):
    b=body.Body(cid); s=b.sdf(); J,E=dict(b.J),dict(b.E); T={}; M={}; up=np.array([0,0,1.]); fr=np.array([0,-1.,0]); bk=-fr
    ch=dict(Hips='Spine',Spine='Chest',Chest='UpperChest',UpperChest='Neck',Neck='Head')
    for n,c in ch.items(): T[n]=J[c]; M[n]=frame(T[n]-J[n],fr)
    top=b.P[b.isbody][:,2].max(); T['Head']=np.array([0,J['Head'][1],top]); M['Head']=frame(up,fr); T['Head']=J['Head']+up*(top-J['Head'][2])
    chin=b.P[b.isbody]; q=chin[(np.abs(chin[:,0])<.012)&(chin[:,2]<J['Jaw'][2]-.02)&(chin[:,2]>J['Neck'][2])]; q=q[np.argmin(q[:,1])]; T['Jaw']=q*[0,1,1]; M['Jaw']=frame(T['Jaw']-J['Jaw'],-up)
    contact={}
    for sd,sg in (('Left',1),('Right',-1)):
        T[sd+'Eye']=J[sd+'Eye']+fr*.03; M[sd+'Eye']=frame(fr,-up); T[sd+'Shoulder']=J[sd+'UpperArm']; M[sd+'Shoulder']=frame(T[sd+'Shoulder']-J[sd+'Shoulder'],bk)
        T[sd+'UpperArm']=J[sd+'LowerArm']; T[sd+'LowerArm']=J[sd+'Hand']; M[sd+'UpperArm']=frame(T[sd+'UpperArm']-J[sd+'UpperArm'],bk); M[sd+'LowerArm']=frame(T[sd+'LowerArm']-J[sd+'LowerArm'],bk)
        k=J[sd+'MiddleProximal']; ax=k-J[sd+'Hand']; side=J[sd+'IndexProximal']-J[sd+'LittleProximal']; dors=np.cross(ax,side); dors*=np.sign(dors@np.array([sg,0,0])); dors=unit(dors); T[sd+'Hand']=k; M[sd+'Hand']=frame(ax,dors)
        for f in skel.FING:
            for i,g in enumerate(skel.SEG):
                n=sd+f+g; T[n]=J[sd+f+skel.SEG[i+1]] if i<2 else E[sd+f]
                z=dors if f!='Thumb' else unit(dors*.45+unit(side)*.9); M[n]=frame(T[n]-J[n],z)
        T[sd+'UpperLeg']=J[sd+'LowerLeg']; T[sd+'LowerLeg']=J[sd+'Foot']; T[sd+'Foot']=J[sd+'Toes']; T[sd+'Toes']=E[sd+'Toes']
        for n in('UpperLeg','LowerLeg'): M[sd+n]=frame(T[sd+n]-J[sd+n],bk)
        for n in('Foot','Toes'): M[sd+n]=frame(T[sd+n]-J[sd+n],-up)
        # sockets: Y out of the thumb side of the fist (barrel of a torch), Z = away from the palm
        r=.5*(J[sd+'IndexProximal']+J[sd+'LittleProximal']); o='HandProp_'+sd[0]; J[o]=J[sd+'Hand']*.18+r*.82-dors*.030; T[o]=J[o]+unit(side-ax*(side@unit(ax))/np.linalg.norm(ax))*.06; M[o]=frame(T[o]-J[o],-dors)
        # Hand_R / Hand_L: the held thing. Z = its forward axis, out of the thumb side, 25 degrees towards the fingers (as a handle lies in a fist); Y = its top, towards the forearm
        rad=unit(T[o]-J[o]); dis=unit(ax-rad*(ax@rad)); fz=rad*np.cos(np.radians(25))+dis*np.sin(np.radians(25)); uy=-dis*np.cos(np.radians(25))+rad*np.sin(np.radians(25)); h='Hand_'+sd[0]; J[h]=J[o].copy(); T[h]=J[h]+uy*.05; M[h]=np.stack([np.cross(uy,fz),uy,fz],1)
        H=J[sd+'UpperLeg']; z=H[2]+.02
        for w,sgy in (('Front',-1),('Back',1)):
            n=f'Skirt{w}_{sd[0]}'; r=s.march([[H[0],H[1],z]],[[0,sgy,0]],.02,.3)[0]; J[n]=np.array([H[0],H[1]+sgy*r,z]); T[n]=np.array([H[0]*1.05,J[n][1],J[sd+'LowerLeg'][2]]); M[n]=frame(T[n]-J[n],bk)
        F,mt=boots.last(b,s,sd,chars.SHAFT[cid]); pos,m=boots.upper(b,s,sd,top=chars.SHAFT[cid]); so=boots.sole(b,m,'S'); c=so.P[:,4]   # outline of the tread
        fw=m['fw']; o=m['o']; f=(c-o)@fw; t=(c-o)@m['sd']*(1 if sd=='Left' else 1); B=J[sd+'Toes']; fb=(B-o)@fw; near=np.abs(f-fb)<.02
        contact[sd]=dict(heel=[*(o+fw*f.min())[:2],0.],toe=[*(o+fw*f.max())[:2],0.],ball=[*(o+fw*fb)[:2],0.],forward=fw.tolist(),halfwidth=float(np.abs(t[near]).max() if near.any() else .05))
        panels_=None
        if sd=='Left': parts=[]
        for g in (boots.grid3('U',6,5,pos),so):
            p=g.P[::8,::8]; nu,nv=p.shape[:2]; I=np.arange(nu*nv).reshape(nu,nv); parts.append((p.reshape(-1,3),np.stack([I[:-1,:-1],I[1:,:-1],I[1:,1:],I[:-1,1:]],-1).reshape(-1,4),sd,fb,fw,o))
    c=J['Chest']; r=s.march([[0,c[1],c[2]]],[[0,1,0]],.02,.4)[0]; J['Pack']=np.array([0,c[1]+r,J['UpperChest'][2]]); T['Pack']=J['Pack']+[0,0,-.30]; M['Pack']=frame(-up,bk)
    h=J['LeftUpperLeg']; J['Bag']=np.array([-(abs(h[0])+.10),h[1],J['Hips'][2]+.03]); T['Bag']=J['Bag']-[0,0,.22]; M['Bag']=frame(-up,bk)
    P=[b.P]; Fq=[b.Fb]; W=[np.c_[b.W,np.zeros((len(b.P),len(EXTRA)))]]; n=len(b.P)
    for p,f,sd,fb,fw,o in parts:
        w=np.zeros((len(p),len(NAMES))); t=np.clip((((p-o)@fw)-fb+.018)/.036,0,1)*(p[:,2]<.12); sh=np.clip((p[:,2]-J[sd+'Foot'][2]-.01)/.06,0,1); w[:,NAMES.index(sd+'Toes')]=t; w[:,NAMES.index(sd+'LowerLeg')]=sh*(1-t); w[:,NAMES.index(sd+'Foot')]=1-w.sum(1); P.append(p); Fq.append(f+n); W.append(w); n+=len(p)
    P=np.concatenate(P); Fq=np.concatenate(Fq); W=np.concatenate(W); u,inv=np.unique(Fq,return_inverse=True); np.savez(os.path.join(R,cid+'_mannequin.npz'),V=P[u].astype(np.float32),F=inv.reshape(-1,4),W=W[u].astype(np.float32))
    M_=s.march([[0,J['Hips'][1],J['Hips'][2]-.05]],[[1,0,0]],0,.5)[0]
    out['people'][cid]=dict(name=chars.C[cid]['name'],height=float(b.h),head={n:np.round(J[n],5).tolist() for n in NAMES},tail={n:np.round(T[n],5).tolist() for n in NAMES},matrix={n:np.round(M[n],6).tolist() for n in NAMES},sole=chars.LIFT[cid],contact=contact,leg=float(np.linalg.norm(J['LeftUpperLeg']-J['LeftLowerLeg'])+np.linalg.norm(J['LeftLowerLeg']-J['LeftFoot'])),hipwidth=float(M_*2),fingertips={k:np.round(v,5).tolist() for k,v in E.items()})
    print(cid,'%.3f'%b.h,'leg %.3f'%out['people'][cid]['leg'],'hip z %.3f'%J['LeftUpperLeg'][2],'foot',np.round(contact['Left']['heel'],3),np.round(contact['Left']['ball'],3),np.round(contact['Left']['toe'],3),'verts',len(u),flush=True)
json.dump(out,open(os.path.join(R,'skeleton.json'),'w'),indent=1)
