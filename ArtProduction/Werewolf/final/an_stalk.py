"""The stalking scene the way the game plays it: WerewolfAI.UpdateStalking, the agent, the animator of WolfImport.cs and the head aim, rebuilt at 60 steps a second.
an_stalk.py numbers | sheet out.jpg new=1 | film out.mp4 new=1 mode=cpuclay|night      new=0: the code before patch 8 ; new=1: with it"""
import sys,json,subprocess,numpy as np
import rigkit, an_view as V
from an_core import qv
from PIL import Image
R=rigkit.Rig(); ix=R.ix; DT=1/60.; DEG=np.degrees; wrap=lambda a:(a+np.pi)%(2*np.pi)-np.pi
fw=lambda y:np.array((np.sin(y),-np.cos(y)))                     # he looks along -Y at yaw 0, + turns to his left
ang=lambda d:np.arctan2(d[0],-d[1])                               # yaw of a direction
C={}
def clip(n):
    if n not in C: z=np.load(V.HERE+'clips/%s.npz'%n,allow_pickle=True); C[n]=(z['q'].astype(float),z['p'].astype(float),json.loads(str(z['meta'])))
    return C[n]
def at(n,t):                                                      # pose of a clip at t seconds
    q,p,m=clip(n); F=len(q); x=t*30.; x=x%F if m['loop'] else min(max(x,0),F-1); i=int(x); j=(i+1)%F if m['loop'] else min(i+1,F-1); w=x-i; return V.nl(q[i],q[j],w),p[i]*(1-w)+p[j]*w
sec=lambda n:len(clip(n)[0])/30. if clip(n)[2]['loop'] else (len(clip(n)[0])-1)/30.
mix=lambda a,b,w:(V.nl(a[0],b[0],w),a[1]*(1-w)+b[1]*w)
TREE=[('Idle',0,1),('Walk',1.,.56),('Walk',1.8,1),('Walk',2.6,1.44),('Prowl',3.4,.74),('Prowl',4.6,1),('Prowl',6.2,1.35),('Run',7.2,.87),('Run',8.3,1),('Run',9.6,1.16)]
RATE=dict(AttackSwipe=1.15)
class Anim:                                                      # as much of the controller as the scene needs
    def __init__(s,new): s.new=new; s.st='Move'; s.t=0.; s.ph=.2; s.fade=None; s.log=[]
    def pose(s,st,t,sp):
        if st!='Move': return at(st,t)
        for a,b in zip(TREE,TREE[1:]):
            if sp<=b[1] or b is TREE[-1]: w=np.clip((sp-a[1])/(b[1]-a[1]),0,1); return mix(at(a[0],s.ph*sec(a[0])),at(b[0],s.ph*sec(b[0])),w)
    def rate(s,sp):
        for a,b in zip(TREE,TREE[1:]):
            if sp<=b[1] or b is TREE[-1]: w=np.clip((sp-a[1])/(b[1]-a[1]),0,1); return 1/((1-w)*sec(a[0])/a[2]+w*sec(b[0])/b[2])
    def to(s,b,d,off=0.,t=0.): s.fade=(s.now,0.,d,s.st,s.t) if s.fade is None else (s.now,0.,d,None,0.); s.st=b; s.t=off*sec(b) if b!='Move' else 0.; s.log.append((t,b))
    def step(s,T,mood,sp,trig):
        n=s.t/sec(s.st) if s.st!='Move' else 0; g=None; S=s.st
        if s.fade is None:                                       # like Unity: no new transition while one runs, except by CrossFade
            if S=='Move': g=('Alert',.10) if mood==1 else ('BackOff',.25) if mood==9 else ('Stare',.30) if mood==8 and sp<.5 else ('AttackLunge',.08,.145) if trig and sp>4 else None
            elif S=='Stare': g=('Alert',.12) if mood==1 else ('BackOff',.25) if mood==9 else ('Move',.25) if sp>.7 else ('Move',.20) if mood not in(8,9) else None
            elif S=='BackOff': g=('Alert',.12) if mood==1 else ('Stare',.30) if mood==8 else ('Move',.20) if mood!=9 else None
            elif S=='Alert': g=('Move',.15) if mood!=1 else None
            elif S[:4]=='Turn': g=('Alert',.12) if mood==1 else ('Stare',.20) if mood==8 and n>=.90 else ('Move',.15) if sp>1.5 else None
        if g: s.to(*g,t=T) if len(g)==2 else s.to(g[0],g[1],g[2],t=T)
        s.ph=(s.ph+DT*s.rate(sp))%1.; s.t+=DT*(sp/2.2 if s.st=='BackOff' else RATE.get(s.st,1.)); q=s.pose(s.st,s.t,sp)
        if s.fade:
            a,e,d,S0,t0=s.fade; e+=DT; t0+=DT
            if S0: a=s.pose(S0,t0,sp)                              # the old state runs on while it fades; an interrupted fade stands still
            if e>=d: s.fade=None
            else: q=mix(a,q,e/d); s.fade=(a,e,d,S0,t0)
        s.now=q; return q
def place(q,p,x,y,yaw):
    L=R.loc[0]; M=np.eye(4); M[:3,:3]=rigkit.qmat(q[None])[0,0]; M[:3,3]=p[0]; Z=np.eye(4); Z[0,0]=Z[1,1]=np.cos(yaw); Z[1,0]=np.sin(yaw); Z[0,1]=-np.sin(yaw); Z[:2,3]=x,y; M=np.linalg.inv(L)@Z@L@M; q=q.copy(); p=p.copy(); q[0]=qv(M[None,:3,:3])[0]; p[0]=M[:3,3]; return q,p
def turnneck(q,p,a):
    M=R.fk(q,p); q=q.copy()
    for n,w in(('Neck_01',.3),('Neck_02',.3),('Head',.4)):
        i=ix[n]; A=(M[R.par[i]]@R.loc[i])[:3,:3]; b=a*w; Z=np.array([[np.cos(b),-np.sin(b),0],[np.sin(b),np.cos(b),0],[0,0,1.]]); q[i]=qv((A.T@Z@A@rigkit.qmat(q[i][None])[0])[None])[0]
        M=R.fk(q,p)
    return q
def headyaw(q,p): M=R.fk(q,p); a=M[ix['Eye_R'],:2,3]-M[ix['Eye_L'],:2,3]; return ang(np.array((-a[1],a[0])))      # at a right angle to the line between the eyes: up x right
def run(new,scene):
    A=Anim(new); S=scene; pos=np.array(S['pos'],float); yaw=S['yaw']; vel=np.zeros(2)+fw(yaw)*S.get('v0',3.3); last=pos.copy(); sm=np.linalg.norm(vel); fs=sm; A.now=A.pose('Move',0,sm); gaze=held=look=0.; ts=-9.; tf=tb=0.; out=[]; state='Stalking'; t0=0.; trig=False; hit=None
    for i in range(int(S['T']/DT)):
        T=i*DT; pl=np.array(S['player'](T),float); to=pl-pos; dist=np.linalg.norm(to); off=lambda:wrap(ang(to)-yaw)
        sp=np.linalg.norm(vel); sm+=(sp-sm)*min(1,8*DT); fs+=(np.clip((pos-last)@fw(yaw)/DT,-12,12)-fs)*min(1,8*DT); last=pos.copy(); mood={'Stalking':9 if fs<-.6 else 8,'Alert':1,'Chase':0}[state]; trig=False
        faced,lit=S['faced'](T),S['lit'](T); stopped=False; want=np.zeros(2); follow=True
        if state=='Stalking' and T>=S.get('pounce',99): state='Alert'; t0=T
        if state=='Stalking':
            if faced or(new and T-ts<.7):
                steps=False
                if new:
                    t=T-ts; steps=True
                    if t>.95:
                        if abs(off())<np.radians(60): steps=False
                        elif sm<=.5: t=0.; ts=T; tf=yaw; tb=np.sign(off())*np.pi/2; A.to('TurnLeft90' if tb>0 else 'TurnRight90',.10,t=T)
                    if t>=.7: steps=steps and t>.95
                    elif steps: k=np.clip((t-.03)/.61,0,1); yaw=tf+tb*k**3*(k*(6*k-15)+10)
                yld=lit and dist<10 and not steps
                if yld or not new: yaw+=off()*min(1,7*DT)
                stopped=not yld; follow=False
                if yld: want=-to/dist*3.
            else: r=-to/dist; side=S['side']; g=pl+np.array((np.cos(side*.52)*r[0]-np.sin(side*.52)*r[1],np.sin(side*.52)*r[0]+np.cos(side*.52)*r[1]))*S['near']; want=(g-pos)/max(np.linalg.norm(g-pos),1e-6)*3.3
        elif state=='Alert': yaw+=off()*min(1,10*DT); stopped=True; follow=False; state='Chase' if T-t0>=.4 else state
        else:
            want=to/dist*8.3
            if hit is None and dist<S.get('bite',4.4): trig=True; hit=T
        if stopped: want=np.zeros(2)
        dv=want-vel; n=np.linalg.norm(dv); vel=vel+dv*min(1,14*DT/max(n,1e-9)); pos=pos+vel*DT
        if follow and np.linalg.norm(vel)>.5: d=wrap(ang(vel)-yaw); yaw+=d*min(1,7.5*DT); d=wrap(ang(vel)-yaw); yaw+=np.clip(d,-2*np.pi*DT,2*np.pi*DT)
        q,p=A.step(T,mood,sm,trig); own=wrap(headyaw(*place(q,p,0,0,0))); lim=np.radians(75); wt=np.clip(off(),-lim,lim)
        if new:
            fresh=held<=0; held=np.clip(held+(1 if state=='Stalking' else -1)*2.5*DT,0,1)
            if held>0:
                if fresh: gaze=yaw+own
                gaze+=wrap(yaw+(wt if state=='Stalking' else own)-gaze)*(1-np.exp(-6*DT)); a=np.clip(wrap(gaze-yaw-own),-np.radians(80),np.radians(80))*held; q=turnneck(q,p,a)
        else:
            look+=((wt if state=='Stalking' else 0.)-look)*(1-np.exp(-5*DT))
            if abs(look)>np.radians(.5): q=turnneck(q,p,look)
        q,p=place(q,p,pos[0],pos[1],yaw); out.append(dict(t=T,q=q,p=p,yaw=yaw,pos=pos.copy(),pl=pl,off=off(),head=wrap(headyaw(q,p)-ang(to)),rel=wrap(headyaw(q,p)-yaw),st=A.st,sp=np.linalg.norm(vel),dist=dist,state=state))
        if hit is not None and T-hit>.62: break
    return out,A.log
REF={}
def slide(fr,t0,t1):                                             # how far the paws travel along the ground while they stand on it, metres. Standing = not higher than 1.5 cm over their height in Stare
    k=[f for f in fr if t0<=f['t']<=t1]; M=[R.fk(f['q'],f['p']) for f in k]; det=[]
    for n in('L','R'):
        b=ix['Toe_2_'+n if 'Toe_2_'+n in ix else 'Paw_'+n]
        if n not in REF: q,p=at('Stare',0.); REF[n]=R.fk(q,p)[b,2,3]
        X=np.array([m[b,:3,3] for m in M]); dn=X[:,2]<REF[n]+.015; d=np.linalg.norm(np.diff(X[:,:2],axis=0),axis=1); det.append(float(d[dn[1:]&dn[:-1]].sum()))
    return sum(det),det
def scenes():
    base=dict(side=-1,near=9.,player=lambda t:(0,0),T=11.)
    film=dict(base,pos=(-3.6,8.2),yaw=1.2,faced=lambda t:t>1.9,lit=lambda t:4.3<t<6.6,pounce=7.6)
    still=dict(base,pos=(0,9.),yaw=np.pi/2,faced=lambda t:t>.8,lit=lambda t:False,T=3.4)
    walk=dict(base,pos=(0,11.),yaw=np.pi/2,faced=lambda t:t>.8,lit=lambda t:False,T=16.,player=lambda t:(11*np.sin(min(max(t-3,0),12)*.24),11-11*np.cos(min(max(t-3,0),12)*.24)))
    return dict(film=film,still=still,walk=walk)
def numbers():
    for nm in('still','walk'):
        for new in(0,1):
            f,log=run(new,scenes()[nm]); y=np.unwrap([x['yaw'] for x in f]); w=np.abs(np.diff(y))/DT; tt=np.array([x['t'] for x in f]); t0=.8; end=f[-1]['t']; ys=lambda a,b:DEG(abs(np.interp(b,tt,y)-np.interp(a,tt,y)))
            print('%-5s %s'%(nm,'patch 8' if new else 'now'),[(round(a,2),b) for a,b in log])
            for a,b in((.8,1.2),(1.2,2.2),(2.2,end)): u,d=slide(f,a,b); m=(tt>=a)&(tt<=b); h=np.array([x['head'] for x in f])[m]; r_=np.array([x['rel'] for x in f])[m]; o=np.array([x['off'] for x in f])[m]; print('    %4.1f..%4.1f s: body turns %4.0f deg, at most %4.0f deg/s | standing paws slide %4.0f cm (L %.0f R %.0f) | gaze off the player %3.0f deg at most | head against the body %3.0f at most | body off the player %4.0f..%.0f'%(a,b,ys(a,b),DEG(w[m[1:]].max()),u*100,d[0]*100,d[1]*100,DEG(np.abs(h).max()),DEG(np.abs(r_).max()),DEG(o.min()),DEG(o.max())))
CAM={}
def cam(fr,i):                                                  # the eye of the player; it follows him a little late, like a hand with a lamp
    c=np.array([*fr[0]['pos'],1.15]) if i==0 else CAM['c']; g=np.array([*fr[i]['pos'],1.15]); k=1-np.exp(-5*2*DT); lead=fr[i]['t']<1.7; g=g+(np.array((-2.2,0,-.35)) if lead else 0); CAM['c']=c+(g-c)*k if i else g; return np.array([*fr[i]['pl'],1.62]),CAM['c']
def paint(fr,mode,W,H,cap,tor=900.):
    if mode[:3]=='cpu': c=V.Cpu(); c.G=16
    else:
        import mini; R_,b,g=V.ST.get('night'); g.move(0)
    for i in range(0,len(fr),2):
        f=fr[i]; e,ct=cam(fr,i)
        if mode[:3]=='cpu': D=np.linalg.norm(e-ct); V.DV['cam']=tuple((e-ct)/D); im=c.shot(f['q'],f['p'],0,'cam',W,2*D*np.tan(np.radians(12)),(ct[1],ct[2],ct[0]),H,False,True)
        else: b.pose(f['q'],f['p']); m=np.array([*f['pos'],1.1]); li=mini.light('night',e,ct,dict(torch=tor,moon=.35,outer=19,inner=7)); im=mini.fxaa(mini.grade(R_.frame(e,ct,np.radians(34),W,H,li,0.,ctr=m,rad=2.6),1.2,W,H))
        yield i,V.label(Image.fromarray(im),'%s  %.1f s  %s  %.1f m'%(cap,f['t'],f['st'],f['dist']),15)
if __name__=='__main__':
    a=sys.argv[1]; o=dict(x.split('=') for x in sys.argv[3:])
    if a=='numbers': numbers(); sys.exit()
    out=sys.argv[2]; fr,log=run(int(o.get('new',1)),scenes()[o.get('scene','film')]); print([(round(x,2),y) for x,y in log],'%.1f s'%fr[-1]['t']); W,H=int(o.get('size',640)),int(o.get('h',400)); cap=o.get('cap','DRAFT:'); n=len(range(0,len(fr),2)); pr=None; keep=[]; pick=set(np.linspace(0,n-1,int(o.get('n',20))).round().astype(int)*2); t0,t1=[float(x) for x in o.get('span','0:99').split(':')]
    if a=='sheet': pick=set((np.linspace(max(t0,0),min(t1,fr[-1]['t']),int(o.get('n',20)))/DT/2).round().astype(int)*2)
    if a=='sheet':                                                # only the wanted frames, the camera still runs through all of them
        full=fr; sel=[]; D=None
        if o.get('mode','cpuclay')[:3]=='cpu': c=V.Cpu(); c.G=16
        for i in range(0,len(fr),2):
            e,ct=cam(fr,i)
            if i in pick:
                f=fr[i]; D=np.linalg.norm(e-ct); V.DV['cam']=tuple((e-ct)/D); zoom=float(o.get('zoom',1)); sel.append(V.label(Image.fromarray(c.shot(f['q'],f['p'],0,'cam',W,2*D*np.tan(np.radians(12)),(ct[1],ct[2],ct[0]),H,False,True)),'%s %.2f s %s'%(cap,f['t'],f['st']),13))
        cols=int(o.get('cols',5)); rows=-(-len(sel)//cols); S=Image.new('RGB',(cols*(W+3),rows*(H+3)),(16,16,18)); [S.paste(x,((i%cols)*(W+3),(i//cols)*(H+3))) for i,x in enumerate(sel)]; S.save(V.LOOK+out,quality=85); print(out,S.size); sys.exit()
    for i,im in paint(fr,o.get('mode','cpuclay'),W,H,cap,float(o.get('torch',900))):
        if pr is None: pr=V.film_out(out,W,H,dict(crf=o.get('crf','20')))
        pr.stdin.write(np.asarray(im).tobytes())
        if i in pick: keep.append(im.resize((W//2,H//2)))
    pr.stdin.close(); pr.wait(); cols=5; rows=-(-len(keep)//cols); S=Image.new('RGB',(cols*(W//2+3),rows*(H//2+3)),(16,16,18)); [S.paste(x,((i%cols)*(W//2+3),(i//cols)*(H//2+3))) for i,x in enumerate(keep)]; S.save(V.LOOK+out.replace('.mp4','_sheet.jpg'),quality=86); print(out,n,'frames')
