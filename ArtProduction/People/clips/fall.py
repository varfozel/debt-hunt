"""Death: the start is the person's own standing pose, the muscles let go from the knees up, the rest is weight. See rag.py."""
import os,rag
from rag import *
def start(P,**c):
    a=acts.Act(P,2,False); a.quiet=0.
    for k,v in c.items(): a[k]=v
    return a.go()
def lin(t,ks):
    k=np.array([x[0] for x in ks]); return np.interp(t,k,[x[1] for x in ks])
def ex(t,ks): return float(np.exp(lin(t,[(a,np.log(b)) for a,b in ks])))
def drive(P,c):
    """c: side +1 falls to the left, -1 to the right; lag between the knees; how soon and how much the body goes limp"""
    s=c['side']; near='Left' if s>0 else 'Right'; hinge={k:P.leg[k].h for k in SIDES}; eh={k:-P.arm[k].h for k in SIDES}; kg=KG[P.id]/80.
    def f(t,L0):
        o={}; go=ss(t/c.get('fold',.35))
        for b in BODY[1:]:
            q=bare(b); k='Left' if b.startswith('Left') else 'Right'; g=SG[k]; t0=c['t0']+(0 if k==near else c['lag']); r=0.
            if q=='LowerLeg': goal=hinge[k]*lin(t,[(t0,L0[b]@hinge[k]),(t0+.35,95),(1.,85),(1.6,60)]); st=ex(t,[(t0-.03,3000),(t0+.06,60*c['tone']),(.6,25*c['tone']),(1.1,4)]); tm=ex(t,[(t0-.03,900),(t0+.05,26*c['tone']*kg),(.5,16*c['tone']*kg),(1.1,2)]); dm=5.
            elif q=='UpperLeg': h_=c['hip']+ss((t-.5)/.35)*c['hip2']; goal=L0[b]*(1-go)+np.array([-h_,-g*6,-g*(4+c['open'])])*go; st=ex(t,[(t0,3000),(t0+.10,260*c['tone']),(c['give'],200*c['tone']),(c['give']+.2,30*c['tone']),(1.2,6)]); tm=ex(t,[(t0,900),(t0+.08,120*c['tone']*kg),(c['give'],85*c['tone']*kg),(c['give']+.2,16*c['tone']*kg),(1.2,3)]); dm=7.
            elif q=='Foot': goal=np.array([lin(t,[(0,0),(.4,8),(.8,28)]),0,0]); st=ex(t,[(t0,900),(t0+.12,20),(1.,5)]); tm=ex(t,[(t0,300),(t0+.12,8),(1.,2)]); dm=1.5
            elif q in('Spine','Chest','UpperChest'): w=ss((t-c['t0'])/.45); goal=L0[b]*(1-w)+np.array([c['bow'],s*c['lean'],s*c['twist']])*w; st=ex(t,[(c['t0']+.05,2500),(.3,320*c['tone']),(c['give'],240*c['tone']),(c['give']+.3,60),(1.3,25)]); tm=ex(t,[(c['t0']+.05,800),(.3,95*c['tone']*kg),(c['give'],70*c['tone']*kg),(c['give']+.3,18*kg),(1.3,8)]); dm=8.
            elif q in('Neck','Head'): w=ss((t-.02)/.25); goal=L0[b]*(1-w)+np.array([12,s*3,s*4.])*w; st=ex(t,[(.03,400),(.25,16),(.8,14),(1.2,5)]); tm=ex(t,[(.03,120),(.25,5),(.8,5),(1.2,2)]); dm=1.1
            elif q=='UpperArm': goal=np.array([-c['arm'][0],0,0])+np.array([0,-g*c['arm'][1],0]); st=ex(t,[(.02,500),(.18,18*c['tone']),(.8,14),(1.2,3)]); tm=ex(t,[(.02,120),(.18,9*c['tone']),(.8,7),(1.2,1.5)]); dm=1.6; goal=L0[b]*(1-go)+goal*go
            elif q=='LowerArm': goal=eh[k]*(c['arm'][2]); goal=L0[b]*(1-go)+goal*go; st=ex(t,[(.02,300),(.2,10*c['tone']),(1.2,2.5)]); tm=ex(t,[(.02,80),(.2,5*c['tone']),(1.2,1.)]); dm=.7
            else: goal=L0[b]; st=ex(t,[(0,60),(.3,3),(1.2,1.5)]); tm=3.; dm=.12
            settle=1+4*ss((t-1.15)/.3); o[b]=(goal,st,tm,dm*settle)
        return o
    return f
DEF=dict(side=-1,t0=.05,lag=.07,tone=1.,hip=24.,hip2=30.,open=0.,give=.52,bow=5.,lean=2.5,twist=2.5,arm=(28.,8.,48.),vf=.35,vs=.22,spin=.3,fold=.4,mu=.75)
def make(P,frames=48,**c):
    c={**DEF,**c}; st=start(P,**c.get('stand',{})); h=.95*P.height/1.87; s=c['side']; w=np.array([c['vf']/h,s*c['vs']/h,s*c['spin']])
    vel=lambda x,b:(np.cross(w,x-np.array([0,-.05,0.])),w); tr=simulate(P,st,frames,drive(P,c),vel,mu=c['mu'],air=lambda t:.15+7*ss((t-1.25)/.25)); tr.cfg=c; return tr
def judge(tr):
    """numbers of a fall and one score, small = believable"""
    e=tr.info[:,0]; Q=tr.Q; n=tr.n; P=tr.P; f=tr.G['UpperChest']@np.array([0,-1,0.]); hz=Q['Hips'][:,2]; k=int(np.argmax(hz<.50*P.J['Hips'][2])) or n-1; up=tr.G['UpperChest'][:,2,2]; bowed=float(np.degrees(np.arccos(np.clip(up[k],-1,1)))); rest=next((i for i in range(n) if e[i:].max()<2.),n)/FPS
    hd=[tr.at('HandProp_'+q[0],P.J['HandProp_'+q[0]])[-1] for q in SIDES]; ft=[Q[q+'Foot'][-1] for q in SIDES]; kn=[Q[q+'LowerLeg'][-1] for q in SIDES]; ch=Q['UpperChest'][-1]; front=[float((h-ch)@f[-1]) for h in hd]; head=tr.at('Head',P.J['Head']+[0,0,.08])[-1]; land=np.argmax(ch[2]*0+Q['UpperChest'][:,2]<.38)/FPS
    m=dict(kneel=k/FPS,bowed=bowed,land=land,still=rest,face=float(f[-1,2]),chest=float(ch[2]),hips=float(hz[-1]),head=float(head[2]),hand=float(max(h[2] for h in hd)),foot=float(max(max(x[2] for x in ft)-.05,max(x[2] for x in kn)-.1)),front=min(front),far=float(np.hypot(*(Q['Hips'][-1,:2]))),end=float(e[-1]),legs=float(np.linalg.norm(kn[0]-kn[1])),feet=float(np.linalg.norm((.5*(ft[0]+ft[1]))[:2])),reach=float(max((h[2]-ch[2]) for h in hd)),fling=float(max((tr.at('HandProp_'+q[0],P.J['HandProp_'+q[0]])[int(.6*FPS):,2]-Q[q+'UpperArm'][int(.6*FPS):,2]).max() for q in SIDES)))
    pen=lambda x,a,b:max(a-x,0,x-b)
    m['score']=pen(bowed,5,42)*.06+pen(m['kneel'],.3,.62)*12+pen(land,.8,1.12)*10+pen(rest,1.,1.42)*10+pen(m['face'],-.93,.05)*5+pen(m['chest'],0,.30)*12+pen(m['hips'],0,.21)*20+pen(m['head'],0,.16)*15+pen(m['hand'],0,.16)*14+pen(m['foot'],0,.17)*14+pen(min(front),-.03,9)*6+pen(m['far'],0,.7)*2+pen(m['feet'],0,.26)*9+pen(m['fling'],-9,.12)*6+pen(m['legs'],.13,.55)*5; return m
def draw(who,rows,path,views=((65,14),),fr=(0,6,10,14,18,22,27,33,40,48)):
    import view
    from PIL import Image
    ims=[view.sheet('look/_f_%s.jpg'%who,tr,list(fr),views=list(views),cell=(190,190),h=2.05,at=[tr.root[-1,0]*.5,tr.root[-1,1]*.5,.82],title=t) for t,tr in rows]; S=Image.new('RGB',(ims[0].width,sum(m.height for m in ims))); y=0
    for m in ims: S.paste(m,(0,y)); y+=m.height
    S.save(path,quality=84)
def trial(a):
    who,seed=a; r=np.random.default_rng(seed); c=dict(side=int(r.choice([-1,1])),lag=r.uniform(.02,.14),tone=r.uniform(.6,1.7),hip=r.uniform(8,45),hip2=r.uniform(0,45),open=r.uniform(-3,10),give=r.uniform(.36,.72),bow=r.uniform(1,9),lean=r.uniform(-1,6),twist=r.uniform(-3,7),vf=r.uniform(-.15,.6),vs=r.uniform(.05,.6),spin=r.uniform(-.8,1.2),arm=(r.uniform(5,60),r.uniform(0,25),r.uniform(25,80)))
    tr=make(Person(who),**c); m=judge(tr)
    if m['score']<4:      # the skin itself: hands and arms inside the body, parts under the ground, legs through each other
        import check
        z=check.man(who); fr=[16,22,27,32,38,48]; V=skin(pick(tr,fr),z); h=9.; g=9.
        for v in V: N=check.normals(v,z['T']); h=min(h,*[check.clear(v,N,z['hand'][k],z['trunk']) for k in SIDES]); g=min(g,check.clear(v,N,z['leg']['Left'],z['limb']['Right'],.05))
        m['touch']=h*100; m['through']=g*100; m['sink']=-V[-1,:,2].min()*1e3; m['score']+=max(0,-h-.008)*90+max(0,-g-.02)*30+max(0,m['sink']-9)*.15
    return m,c,tr
def shard(w,seeds,path,keep=12):
    """tries falls one after the other and keeps the best on the disk all the time, so that nothing is lost when the process ends early"""
    import pickle,time
    best=[]; t0=time.time()
    for n,sd in enumerate(seeds):
        try: m,c,tr=trial((w,sd))
        except Exception as e: print(sd,repr(e)[:200],flush=True); continue
        best.append((m['score'],sd,m,c)); best.sort(key=lambda x:x[0]); best=best[:keep]; pickle.dump(best,open(path,'wb'))
        if n%10==9: print(w,n+1,'%.0f s'%(time.time()-t0),'best',[round(b[0],2) for b in best[:4]],flush=True)
if __name__=='__main__':
    # fall.py shard ID FIRST COUNT TAG I        one process of a search          fall.py merge ID TAG        joins the shards, draws the best six
    import sys,glob,pickle
    if sys.argv[1]=='shard': w,O,N,TAG,I=sys.argv[2],int(sys.argv[3]),int(sys.argv[4]),sys.argv[5],int(sys.argv[6]); shard(w,range(1000*IDS.index(w)+O+I*N,1000*IDS.index(w)+O+I*N+N),'data/fall_%s%s_%d.pkl'%(w,TAG,I))
    if sys.argv[1]=='merge':
        w,TAG=sys.argv[2],sys.argv[3]; r=[]; [r.extend(pickle.load(open(p,'rb'))) for p in glob.glob('data/fall_%s%s_*.pkl'%(w,TAG))]; r.sort(key=lambda x:x[0]); r=r[:12]
        for q in r[:6]: print('  ',{k:round(v,2) for k,v in q[2].items()})
        draw(w,[('%s #%d score %.2f'%(w,i,q[0]),make(Person(w),**q[3])) for i,q in enumerate(r[:6])],'look/fall_%s%s.jpg'%(w,TAG)); np.save('data/fall_%s%s.npy'%(w,TAG),np.array([q[3] for q in r],object),allow_pickle=True)
