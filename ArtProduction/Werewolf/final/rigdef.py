# The skeleton: names, parents, rest pose, hinge axes. rigdef.py -> rig/bones.json (final space) ; build() for the weights (sculpt space)
import os,sys,json,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE+'../apex/',HERE]
from skel import J,FN,TS,h2w,HEADR,HT,HD,HS
import head as H
from fin import fin
un=lambda a:np.asarray(a,float)/np.linalg.norm(a)
def build():               # its right side (x>0) first, then mirrored. each: name, parent, head, tail, hinge axis, meaning of a positive turn
    B=[]; add=lambda n,p,h,t,x,m:B.append([n,p,np.array(h,float),np.array(t,float),np.array(x,float),m]); X=(-1,0,0); j=J
    add('Root','',(0,0.10,0),(0,.28,0),X,'ground bone, between the paws')
    add('Pelvis','Root',j['pelvis'],j['spine1'],X,'+ bows forward'); add('Spine_01','Pelvis',j['spine1'],j['spine2'],X,'+ bows forward'); add('Spine_02','Spine_01',j['spine2'],j['spine3'],X,'+ bows forward'); add('Spine_03','Spine_02',j['spine3'],j['neck1'],X,'+ bows forward'); add('Breath','Spine_02',(0,.10,1.53),(0,.30,1.50),X,'move along its length: ribs swell')
    add('Neck_01','Spine_03',j['neck1'],j['neck2'],X,'+ lowers the neck'); add('Neck_02','Neck_01',j['neck2'],j['head'],X,'+ lowers the neck'); nose=h2w((0,.30,.02)); add('Head','Neck_02',j['head'],j['head']+(nose-j['head'])*.55,X,'+ nods down')
    jp=h2w(H.JP); chin=h2w(H.jawp(np.array((0,.285,-.075)))); add('Jaw','Head',jp,chin,X,'+ opens; the rest pose is already open by 30 degrees, -30 shuts the mouth')
    tl=[H.jawp(np.array(p,float)) for p in((0,.085,-.066),(0,.140,-.062),(0,.190,-.062),(0,.245,-.064))]; tl=[h2w(p) for p in tl]
    for k in range(3): add('Tongue_%02d'%(k+1),'Jaw' if k==0 else 'Tongue_%02d'%k,tl[k],tl[k+1],X,'+ curls down')
    for k in range(6): add('Tail_%02d'%(k+1),'Pelvis' if k==0 else 'Tail_%02d'%k,j['tail%d'%k],j['tail%d'%(k+1)],X,'+ lifts the tail')
    from coat import earaxis; et,eb,ea=earaxis(); em=eb+(et-eb)*.45; ex=np.cross(ea,un((.25,-1,-.25)))
    S=[]; ad=lambda n,p,h,t,x,m:S.append([n,p,np.array(h,float),np.array(t,float),np.array(x,float),m])
    ad('Ear_01','Head',eb-ea*.012,em,ex,'+ lays the ear back'); ad('Ear_02','Ear_01',em,et,ex,'+ lays the ear back')
    ey=h2w(H.EYE); er=H.ER*1.15; gz=un((.075,.975,-.215)); up=np.array((0,-.1,1.)); up=un(up-gz*(gz@up)); rx=np.cross(gz,-up)
    ad('Eye','Head',ey,ey+gz*er*1.6,rx,'+ looks down'); ad('LidUp','Head',ey,ey+un(gz+up*.55)*er*1.5,rx,'+ shuts the upper lid (about 38 degrees = closed)'); ad('LidLow','Head',ey,ey+un(gz-up*.45)*er*1.5,-rx,'+ lifts the lower lid')
    br=h2w((.050,.120,.092)); bt=h2w((.030,.165,.072)); ad('Brow','Head',br,bt,np.cross(un(bt-br),(0,0,-1.)),'+ pulls the brow down: anger'); lp=h2w((.045,.150,.010)); lt=h2w((.040,.262,-.004)); ad('LipUp','Head',lp,lt,np.cross(un(lt-lp),(0,0,1.)),'+ lifts the upper lip: snarl')
    a,b,c,w=j['clav'],j['shoulder'],j['elbow'],j['wrist']; ua,fa=un(c-b),un(w-c); ax=un(np.cross(ua,fa)); ad('Clavicle','Spine_03',a,b,np.cross(un(b-a),(0,0,1.)),'+ lifts the shoulder'); ad('UpperArm','Clavicle',b,c,ax,'+ swings the arm forward and up in the plane of the elbow'); ad('UpperArm_Twist','UpperArm',b,b+(c-b)*.45,ax,'turns about its length only: gives back half of the twist of the upper arm'); ad('Forearm','UpperArm',c,w,ax,'+ bends the elbow'); ad('Forearm_Twist','Forearm',c+(w-c)*.45,w,ax,'turns about its length only: half of the twist of the hand')
    k1=w+HT*.168; ad('Hand','Forearm',w,k1,np.cross(HT,-HD),'+ bends the hand to the palm'); NM=('Thumb','Index','Middle','Ring','Pinky')
    for f,(P,_) in enumerate(FN):
        P=np.asarray(P); nrm=np.cross(un(P[1]-P[0]),un(P[3]-P[1])) if f==0 else None
        for k in range(3):
            d=un(P[k+1]-P[k]); xx=np.cross(d,-HD)
            if f==0: xx=nrm if np.dot(nrm,xx)>0 else -nrm
            ad('%s_%02d'%(NM[f],k+1),'Hand' if k==0 else '%s_%02d'%(NM[f],k),P[k],P[k+1],xx,'+ curls the finger')
    h,k,o,ba,to=(j[n] for n in('hip','knee','hock','ball','toe')); th,sh,mt=un(k-h),un(o-k),un(ba-o); kx=un(np.cross(th,sh)); ad('Thigh','Pelvis',h,k,kx,'+ swings the thigh back'); ad('Thigh_Twist','Thigh',h,h+(k-h)*.45,kx,'turns about its length only: gives back half of the twist of the thigh'); ad('Calf','Thigh',k,o,kx,'+ bends the knee'); ad('Hock','Calf',o,ba,np.cross(sh,mt),'+ bends the hock (metatarsus forward)'); pd=un((to-ba)*[1,1,0]); ad('Paw','Hock',ba,ba+pd*.10+np.array((0,0,-.02)),np.cross(pd,(0,0,-1.)),'+ presses the toes down')
    for i,(P,_) in enumerate(TS): P=np.asarray(P); m=(P[1]+P[2])/2; ad('Toe_%d'%(i+1),'Paw',m,P[3],np.cross(un(P[3]-m),(0,0,-1.)),'+ curls the toe and claw down')
    for sg,sd in((1,'R'),(-1,'L')):
        M=np.array((sg,1,1.))
        for n,p,hh,tt,xx,m in S: q=p if p in('Head','Spine_03','Pelvis') else p+'_'+sd; x2=xx*M if sg>0 else -xx*M; add(n+'_'+sd,q,hh*M,tt*M,x2,m)
    return B
def frame(h,t,x): y=un(t-h); x=un(x-y*(x@y)); return np.stack([x,y,np.cross(x,y)],1)
def final():               # rest pose in the final space; the hinge axis is a turning vector, so it changes sign when the space is mirrored (it is not here)
    o=[]
    for n,p,h,t,x,m in build():
        fh,ft=fin(h),fin(t); hx=fin(h+un(x)*1e-3)-fin(h-un(x)*1e-3); 
        if n=='Root': fh,ft=np.zeros(3),np.array((0,-.2,0.))
        R=frame(fh,ft,hx); o.append(dict(name=n,parent=p,head=fh.round(6).tolist(),tail=ft.round(6).tolist(),x=R[:,0].round(6).tolist(),length=round(float(np.linalg.norm(ft-fh)),5),plus=m))
    return o
if __name__=='__main__':
    b=final(); os.makedirs(HERE+'rig',exist_ok=True); json.dump(dict(space='Blender axes, metres: faces -Y, up +Z, its left is +X; feet at z=0',axis='local Y runs along the bone, local X is the hinge, Z = X x Y; plus = meaning of a positive turn about local X',bones=b),open(HERE+'rig/bones.json','w'),indent=1); print(len(b),'bones'); nm={q['name'] for q in b}; print('missing parents',[q['name'] for q in b if q['parent'] and q['parent'] not in nm]); print('short',[(q['name'],q['length']) for q in b if q['length']<.02])
