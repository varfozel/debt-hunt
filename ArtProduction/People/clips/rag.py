"""The fall. A body of 18 rigid parts with the person's own masses and mesh, muscles that let go one after the other, ground with friction.
Written because a keyed fall never gets the timing of real weight. The result is a Track like any other clip."""
from core import *
import ctypes as C, acts
from scipy.spatial import ConvexHull
_d=C.CDLL(os.path.join(HERE,'rag.dll')); _p=lambda a:a.ctypes.data_as(C.c_void_p)
BODY=['Hips','Spine','Chest','UpperChest','Neck','Head']+[k+b for k in SIDES for b in('UpperArm','LowerArm','Hand','UpperLeg','LowerLeg','Foot')]
KG=dict(d1=112.,d2=78.,d3=74.,d4=62.,col=88.)
SH=dict(Hips=.15,Spine=.09,Chest=.09,UpperChest=.19,Neck=.02,Head=.071,UpperArm=.028,LowerArm=.017,Hand=.007,UpperLeg=.10,LowerLeg=.0465,Foot=.018)
def bare(b): return b.replace('Left','').replace('Right','')
def parent(b):
    p=PAR[b]
    while p and p not in BODY: p=PAR[p]
    return p
R=np.radians
def limits(P):
    """axes and ranges per joint, in the rest pose's frame: hinge or bend, twist, side"""
    o={}
    for b in BODY[1:]:
        q=bare(b); g=1 if b.startswith('Left') else -1
        if q in('Spine','Chest','UpperChest'): F=I3; l=[(-8,15.5),(-8,8),(-11,11)]
        elif q=='Neck': F=I3; l=[(-22,22),(-15,15),(-22,22)]
        elif q=='Head': F=I3; l=[(-22,20),(-14,14),(-32,32)]
        elif q=='UpperArm': F=I3; l=[(-95,45),sorted((g*22.,-g*75.)),sorted((-g*55.,g*70.))]
        elif q=='LowerArm': c=P.arm[b[:-8]]; F=np.stack([-c.h,c.d1,np.cross(-c.h,c.d1)],-1); l=[(-14,125),(-50,50),(-5,5)]
        elif q=='Hand': M=P.M[b]; F=M; l=[(-62,55),(-22,22),(-22,28)]
        elif q=='UpperLeg': F=I3; l=[(-112,16),sorted((-g*38.,g*18.)),(-26,26)]
        elif q=='LowerLeg': c=P.leg[b[:-8]]; F=np.stack([c.h,c.d1,np.cross(c.h,c.d1)],-1); l=[(-1,140),(-10,10),(-3,3)]
        elif q=='Foot': F=I3; l=[(-34,46),(-16,16),(-14,14)]
        o[b]=(F,np.array(l,float))
    return o
def parts(P):
    """centre, mass, inertia, points that can touch the ground, balls that keep limbs out of the body"""
    z=mannequin(P.id); V,W=z['V'],z['W']; lead={n:n for n in NAMES}
    for n in NAMES:
        q=n
        while q not in BODY: q=PAR[q]
        lead[n]=q
    own=np.array([BODY.index(lead[NAMES[i]]) for i in W.argmax(1)]); o={}; kg=KG[P.id]; tot=sum(SH[bare(b)] for b in BODY)
    for i,b in enumerate(BODY):
        v=V[own==i].astype(float); q=bare(b); c=.5*(v.min(0)+v.max(0)); m=kg*SH[q]/tot; d=v-v.mean(0); 
        if P.id=='d1' and b=='UpperChest': m+=7.; v=np.concatenate([v,P.J['Pack']+np.array([[x,.24,zz] for x in(-.15,.15) for zz in(-.38,.10)])]) 
        C_=np.cov(v.T)*1.15; I=m*(np.trace(C_)*I3-C_)*.75; h=v[ConvexHull(v).vertices]; gi=np.arange(90)+.5; ph=np.arccos(1-2*gi/90); th=np.pi*(1+5**.5)*gi; pick_=[np.argmax(h@u) for u in np.stack([np.cos(th)*np.sin(ph),np.sin(th)*np.sin(ph),np.cos(ph)],-1)]; h=h[sorted(set(pick_))]; o[b]=dict(c=v.mean(0),m=m,I=I,pts=h)
    balls=[]; girth=lambda b,a,e:np.median(np.linalg.norm((lambda v:v-a-((v-a)@unit(e-a))[:,None]*unit(e-a))(V[own==BODY.index(b)].astype(float)),axis=1))
    for k in SIDES:
        for b,e in(('UpperArm','LowerArm'),('LowerArm','Hand'),('UpperLeg','LowerLeg'),('LowerLeg','Foot')):
            a_,e_=P.J[k+b],P.J[k+e]; r=girth(k+b,a_,e_)*.92
            for w in((.35,.75,1.) if b!='UpperArm' else (.85,)): balls.append((k+b,a_*(1-w)+e_*w,r,k+b))
        balls.append((k+'Hand',P.J['HandProp_'+k[0]],.045,k+'Hand')); balls.append((k+'Foot',.5*(P.J[k+'Foot']+P.J[k+'Toes']),.045,k+'Foot'))
    for b in('Hips','Spine','UpperChest'):
        v=V[own==BODY.index(b)].astype(float); lo,hi=v.min(0),v.max(0); rr=.5*(hi[1]-lo[1])*.88; wx=min((hi[0]-lo[0])/2-rr,.11 if b!='UpperChest' else .09); cc=.5*(lo+hi)
        for g in((-1,1) if wx>.02 else (0,)): balls.append((b,cc+[g*max(wx,0),0,0],rr,b))
    balls.append(('Head',P.J['Head']+[0,-.02,.08],.095,'Head')); return o,balls
def simulate(P,start,frames,drive,vel,mu=.75,sub=60,air=None):
    """start: Track (frame 0 is used); drive(t) -> {bone: (target rotation vector deg, stiffness Nm/rad, largest torque Nm, damping)}; vel(centre) -> speed (3,), spin of each part"""
    o,balls=parts(P); nb=len(BODY); st=np.zeros((nb,13)); 
    for i,b in enumerate(BODY): st[i,:3]=start.at(b,o[b]['c'])[0]; st[i,3:7]=quat(start.G[b][:1])[0]; st[i,7:10],st[i,10:]=vel(st[i,:3],b)
    mass=np.array([o[b]['m'] for b in BODY]); ii=np.stack([np.linalg.inv(o[b]['I']) for b in BODY]); js=BODY[1:]; lim=limits(P); jab=np.array([[BODY.index(parent(b)),BODY.index(b)] for b in js],np.int32); an=[]; L0={}
    for b in js:
        p=parent(b); an.append(np.r_[T_(start.G[p][0])@(start.Q[b][0]-start.at(p,o[p]['c'])[0]),P.J[b]-o[b]['c']]); L0[b]=log(T_(start.G[p][0])@start.G[b][0])
    fr=np.stack([lim[b][0] for b in js]); lm=np.stack([lim[b][1] for b in js])
    for i,b in enumerate(js):       # the starting pose is always allowed
        u=fr[i].T@L0[b]; lm[i,:,0]=np.minimum(lm[i,:,0],u-1); lm[i,:,1]=np.maximum(lm[i,:,1],u+1)
    dr=np.zeros((frames+1,len(js),7))
    for f in range(frames+1):
        q=drive(f/FPS,L0)
        for i,b in enumerate(js): a=q[b]; dr[f,i]=np.r_[np.radians(a[0]),a[1],a[2],a[3],2e-4]
    pb=np.concatenate([np.full(len(o[b]['pts']),i) for i,b in enumerate(BODY)]).astype(np.int32); pp=np.concatenate([o[b]['pts']-o[b]['c'] for b in BODY]); sb=np.array([BODY.index(b[0]) for b in balls],np.int32); sp=np.array([np.r_[b[1]-o[b[0]]['c'],b[2]] for b in balls]); rest=[b[1] for b in balls]; pairs=[]
    for i in range(len(balls)):
        for j in range(i):
            a,c=balls[i],balls[j]
            if a[0]==c[0] or parent(a[0])==c[0] or parent(c[0])==a[0]: continue
            if bare(a[0]) in('Hips','Spine','UpperChest','Head') and bare(c[0]) in('Hips','Spine','UpperChest','Head'): continue
            if np.linalg.norm(rest[i]-rest[j])<(a[2]+c[2])*1.02: continue
            pairs.append((i,j))
    cp=np.array(pairs,np.int32); out=np.zeros((frames+1,nb,7)); info=np.zeros((frames+1,2)); air=np.zeros(frames+1) if air is None else np.array([air(f/FPS) for f in range(frames+1)],float); f64=lambda a:np.ascontiguousarray(a,np.float64)
    a=[f64(mass),f64(ii),f64(st),np.ascontiguousarray(jab),f64(np.array(an)),f64(fr),f64(np.radians(lm)),f64(dr),pb,f64(pp),sb,f64(sp),np.ascontiguousarray(cp),f64(air)]
    _d.rag(nb,_p(a[0]),_p(a[1]),_p(a[2]),len(js),_p(a[3]),_p(a[4]),_p(a[5]),_p(a[6]),frames,C.c_double(FPS),sub,_p(a[7]),len(pb),_p(a[8]),_p(a[9]),C.c_double(mu),len(sb),_p(a[10]),_p(a[11]),len(cp),_p(a[12]),_p(a[13]),_p(out),_p(info))
    G={b:SR.from_quat(out[:,i][:,[4,5,6,3]]).as_matrix() for i,b in enumerate(BODY)}; tr=Track(P,frames+1); hp=out[:,0,:3]+mv(G['Hips'],P.J['Hips']-o['Hips']['c']); tr.hips(hp-P.J['Hips'],G['Hips']); keep={k:T_(start.G['UpperChest'][0])@start.G[k+'Shoulder'][0] for k in SIDES}
    for b in NAMES:
        if b in G and b!='Hips': tr.put(b,G[b])
        elif b.endswith('Shoulder'): tr.turn(b,np.broadcast_to(keep['Left' if b.startswith('L') else 'Right'],(frames+1,3,3)))
    tr.info=info; tr.gap=max(np.abs(tr.Q[b]-(out[:,i,:3]+mv(G[b],P.J[b]-o[b]['c']))).max() for i,b in enumerate(BODY)); return tr
