"""Cards for the ferns and the cowberry, cut along the painted outline and bent. Unity's axes: y up, metres. Writes sheet/<plant>.npz: position, normal,
tangent, colour (light at the foot, a: how far the wind moves it), uv, triangles."""
import json,math,os,sys
import numpy as np
from scipy.optimize import linprog
HERE=os.path.dirname(os.path.abspath(__file__))+'/sheet/'; info=json.load(open(HERE+'outline.json')); N=2048.
up=np.array((0,1.,0)); unit=lambda v: v/max(1e-9,np.linalg.norm(v))
def turn(v,axis,a): return v*math.cos(a)+np.cross(axis,v)*math.sin(a)+axis*np.dot(axis,v)*(1-math.cos(a))

class Plant:
    def __init__(s): s.v=[]; s.t=[]
    def add(s,p,n,t,b,c,uv):
        # b: where v grows. The sign tells Unity which way round its third axis goes.
        n=unit(n); t=unit(t-n*np.dot(n,t)); s.v.append((*p,*n,*t,1. if np.dot(np.cross(n,t),b)>0 else -1.,*c,*uv)); return len(s.v)-1
    def tri(s,a,b,c):
        P=np.array([s.v[i][:3] for i in (a,b,c)]); m=np.sum([s.v[i][3:6] for i in (a,b,c)],0); f=np.cross(P[1]-P[0],P[2]-P[0])
        if np.linalg.norm(f)<1e-9: return
        s.t.append((a,b,c) if np.dot(f,m)>0 else (a,c,b))      # the front is the upper side of the leaf
    def save(s,name): v=np.array(s.v,np.float32); t=np.array(s.t); np.savez(HERE+name+'.npz',v=v,t=t); a=np.linalg.norm(np.cross(v[t[:,1],:3]-v[t[:,0],:3],v[t[:,2],:3]-v[t[:,0],:3]),axis=1).sum()/2; print(f'{name}: {len(v)} corners, {len(t)} triangles, low {v[:,:3].min(0).round(2)}, high {v[:,:3].max(0).round(2)}, {a:.2f} m2 of cards')

def envelope(name,knots,slack=4):
    """Half widths left and right of the midrib at the given rows, as small as possible, so that the straight edges between them hold the painting."""
    q=info[name]; rows=np.array(q['rows'],float); mid=np.array(q['mid']); ys=np.nonzero(rows[:,0]>=0)[0]; ys=ys[(ys>=min(knots))&(ys<=max(knots))]; k=np.array(sorted(knots)); out=[]
    for side in (0,1):
        need=(mid[ys]-rows[ys,0] if side==0 else rows[ys,1]-mid[ys])+1-slack; A=np.zeros((len(ys),len(k))); j=np.clip(np.searchsorted(k,ys,side='right')-1,0,len(k)-2); f=(ys-k[j])/(k[j+1]-k[j]); A[np.arange(len(ys)),j]=1-f; A[np.arange(len(ys)),j+1]=f
        out.append(linprog(A.sum(0)+1e-3,A_ub=-A,b_ub=-need,bounds=[(3,None)]*len(k)).x)
    return {int(y):(a,b) for y,a,b in zip(k,*out)}

def frond(pl,name,knots,length,root,az,rise,fall,bow=1.35,roll=0.,cup=.10,tint=1.,flip=False,foot=.42,sag=0.,side=0.,wind=1.):
    """rise: how steep it leaves the ground, fall: how steep its tip points, both in degrees; bow: where it bends."""
    q=info[name]; X,Y,W,H=q['box']; mid=np.array(q['mid']); wide=envelope(name,knots); ys=sorted(knots,reverse=True); full=ys[0]-ys[-1]; m=length/full
    steps=120; u=np.linspace(0,1,steps+1); th=np.radians(rise+(fall-rise)*u**bow); yaw=az+side*u*u; D=np.stack([np.cos(yaw)*np.cos(th),np.sin(th),np.sin(yaw)*np.cos(th)],1); P=np.array(root)+np.r_[np.zeros((1,3)),np.cumsum((D[1:]+D[:-1])/2,0)*length/steps]; P[:,1]=np.maximum(P[:,1],.006); prev=None
    for y in ys:
        s=(ys[0]-y)/full; p=np.array([np.interp(s,u,P[:,i]) for i in range(3)]); t=unit(np.array([np.interp(s,u,D[:,i]) for i in range(3)])); a=az+side*s*s; b=np.array((-math.sin(a),0,math.cos(a))); b=turn(b,t,roll*(.3+.7*s)); n=np.cross(b,t); n=n if np.dot(n,up*1.0-0.35*np.array((math.cos(a),0,math.sin(a))))>0 else -n
        l,r=wide[int(y)]; xm=mid[min(int(y),H-1)]; l,r=min(l,xm-1),min(r,W-1-xm); k=-1 if flip else 1; b_=b*k; light=foot+(1-foot)*min(1,s/.55)**.8; c=(tint*light,)*3+(wind*s**1.7,); lift=cup*(1-2.1*s)-sag; e=[]
        for px,w in ((-l,l),(0,0),(r,r)):
            pos=p+b_*px*m+n*w*m*lift; nn=n-b_*np.sign(px)*(.34*lift/max(.1,abs(lift)) if px else 0)*.9; e.append(pl.add(pos,nn,b_,t,c,((X+xm+px)/N,1-(Y+min(y+.0,H))/N)))
        narrow=max(l,r)<16
        if prev:
            if narrow and prev[1]: pl.tri(prev[0][0],prev[0][2],e[2]); pl.tri(prev[0][0],e[2],e[0])
            else:
                for i in (0,1): pl.tri(prev[0][i],prev[0][i+1],e[i+1]); pl.tri(prev[0][i],e[i+1],e[i])
        prev=(e,narrow)

def kgon(h,k):
    """The smallest polygon with k corners round a hull: drops the edge whose neighbours meet with the least extra area."""
    P=[np.array(p,float) for p in h]
    def meet(a,b,c,d):
        r,s=b-a,d-c; x=r[0]*s[1]-r[1]*s[0]
        if abs(x)<1e-9: return None
        f=((c-a)[0]*s[1]-(c-a)[1]*s[0])/x; g=((c-a)[0]*r[1]-(c-a)[1]*r[0])/x; return a+r*f if f>=1 and g<=0 else None
    while len(P)>k:
        best=None
        for i in range(len(P)):
            a,b,c,d=P[i-1],P[i],P[(i+1)%len(P)],P[(i+2)%len(P)]; m=meet(a,b,c,d)
            if m is None: continue
            x=abs((c-b)[0]*(m-b)[1]-(c-b)[1]*(m-b)[0])/2
            if best is None or x<best[0]: best=(x,i,m)
        if best is None: break
        _,i,m=best; j=(i+1)%len(P); P[i]=m; P.pop(j)
    return np.array(P)

def main(show=False):
    rng=np.random.default_rng(5); R=lambda a,b: rng.uniform(a,b); rad=math.radians
    # ---- wood fern: a funnel of nine fronds, two brown ones at its foot
    f=Plant(); near=(1118,868,740,540,330,130,0); far=(1118,868,640,360,110,0); start=R(0,6.28)
    kinds=['wood1','curl','wood2','wood1','wood2','wood1','curl','wood1','wood2']; n=len(kinds)
    for i,k in enumerate(kinds):
        a=start+i*2*np.pi/n+R(-.20,.20); inner=i%3==1; L=R(.56,.66)*(1.08 if inner else 1); knots=(1118,868,640,360,190,110) if k=='curl' else far
        frond(f,k,knots,L*(1.0 if k!='curl' else .93),(math.cos(a)*.025,-.02,math.sin(a)*.025),a,R(80,86) if inner else R(66,76),R(8,24) if inner else R(-34,-8),R(1.25,1.7),roll=R(-.35,.35),tint=R(.86,1.10),flip=bool(rng.integers(2)),side=R(-.35,.35))
    for a in (start+.9,start+3.7): frond(f,'dead',(1118,850,440,0),R(.46,.54),(math.cos(a)*.03,.035,math.sin(a)*.03),a,R(12,22),R(-22,-14),.8,roll=R(-.25,.25),cup=-.10,tint=.95,foot=.62,side=R(-.5,.5),wind=.25)
    f.save('wood')
    # ---- oak fern: single leaves on thin stalks, held flat, a loose patch
    o=Plant(); spots=[]
    while len(spots)<17:
        p=np.array((R(-.36,.36),R(-.36,.36)))
        if np.hypot(*p)<.36 and all(np.hypot(*(p-q))>.115 for q in spots): spots.append(p)
    for i,p in enumerate(spots):
        name='oak2' if i%5==3 else 'oak1'; q=info[name]; X,Y,W,H=q['box']; r=np.hypot(*p); out=math.atan2(p[1],p[0])+R(-.9,.9); size=R(.215,.285)/640; high=R(.13,.27)*(1-.35*r/.36); lean=R(.02,.07); d=np.array((math.cos(out),0,math.sin(out))); root=np.array((p[0],-.01,p[1])); top=root+up*high+d*lean; tilt=min(rad(R(2,30)),math.asin(min(.9,(high-.03)/(640*.62*size)))); t=d*math.cos(tilt)-up*math.sin(tilt); b=np.cross(up,d); b=turn(b,t,R(-.35,.35)); nn=np.cross(t,b); nn=nn if nn[1]>0 else -nn; tint=R(.86,1.12); flip=rng.integers(2)*2-1
        k=np.array((W*.5,H*.640)); uv=lambda c: ((X+c[0])/N,1-(Y+c[1])/N); wide=.0030; low=.55
        e=[o.add(root-b*wide,d+up*.6,b,up,(tint*low,)*3+(0,),uv((W*.5-9,H-6))),o.add(root+b*wide,d+up*.6,b,up,(tint*low,)*3+(0,),uv((W*.5+9,H-6))),o.add(top+b*wide*.8,d+up,b,up,(tint*.9,)*3+(.35,),uv((W*.49+12,H*.655))),o.add(top-b*wide*.8,d+up,b,up,(tint*.9,)*3+(.35,),uv((W*.49-12,H*.655)))]; o.tri(e[0],e[1],e[2]); o.tri(e[0],e[2],e[3])
        curl=R(.05,.38)*min(1,high/.18)
        def place(c):
            x,y=(np.array(c)-k)*size; x*=flip; y=-y; g=math.hypot(x,y); h=-curl*g*g*2.6-.08*abs(x); q_=top+b*x+t*y+nn*h; q_[1]=max(q_[1],.012); return q_,unit(nn+(b*x+t*y)*curl*5.5)
        for j,hull in enumerate(q['hulls']):
            poly=np.clip(kgon(hull,5 if j==2 else 4),(2,3),(W-2,H-2)); mid_=poly.mean(0)*.55+np.array(k)*.45 if j==2 else None; ids=[]
            for c in poly: pos,m=place(c); ids.append(o.add(pos,m,b*flip,t,(tint,)*3+(.45,),uv(c)))
            if j==2:
                pos,m=place(poly.mean(0)); z=o.add(pos,m,b*flip,t,(tint,)*3+(.45,),uv(poly.mean(0)))
                for x in range(len(ids)): o.tri(z,ids[x],ids[(x+1)%len(ids)])
            else:
                for x in range(1,len(ids)-1): o.tri(ids[0],ids[x],ids[x+1])
    o.save('oak')
    # ---- cowberry: a low cushion of leafy twigs
    c=Plant(); spots=[]
    while len(spots)<44:
        p=np.array((R(-.28,.28),R(-.28,.28)))
        if np.hypot(*p)<.28 and all(np.hypot(*(p-q))>.050 for q in spots): spots.append(p)
    for i,p in enumerate(spots):
        r=np.hypot(*p)/.28; a=math.atan2(p[1],p[0])+R(-.8,.8); name=f'berry{(1,2,4,3,2,4,2)[i%7]}'; turn_=R(0,6.28); face=np.array((math.cos(turn_),0,math.sin(turn_)))
        # a twig stands, but its card looks anywhere
        q=info[name]; X,Y,W,H=q['box']; ks=(462,300,60) if i%3 else (462,250,60); ks=tuple(min(H-2,k) for k in ks); top=min(j for j,row in enumerate(q['rows']) if row[0]>=0); ks=ks[:2]+(max(0,top-1),); wide=envelope(name,ks,3); L=R(.17,.245)*(1-.22*r); m=L/(ks[0]-ks[2]); lean=(.12+.62*r**1.4)*R(.6,1.3); d=np.array((math.cos(a),0,math.sin(a))); tint=R(.80,1.12); fl=rng.integers(2)*2-1; prev=None
        for y in ks:
            s=(ks[0]-y)/(ks[0]-ks[2]); g=lean*(.55+.75*s); t=unit(up*math.cos(g)+d*math.sin(g)); pos=np.array((p[0],-.012,p[1]))+(up*math.cos(lean*(.55+.37*s))+d*math.sin(lean*(.55+.37*s)))*L*s; b=unit(np.cross(face,t)); n=np.cross(b,t); n=n if n[1]+.3*np.dot(n,d)>0 else -n; l,rr=wide[int(y)]; xm=np.array(q['mid'])[min(int(y),H-1)]; l,rr=min(l,xm-2),min(rr,W-2-xm); light=.40+.60*min(1,s/.75+.15*r); col=(tint*light,)*3+(.55*s**1.6,)
            soft=unit(n*.7+up*.75+d*.35*r); e=[c.add(pos-b*fl*l*m,soft-b*fl*.45,b*fl,t,col,((X+xm-l)/N,1-(Y+y)/N)),c.add(pos+b*fl*rr*m,soft+b*fl*.45,b*fl,t,col,((X+xm+rr)/N,1-(Y+y)/N))]
            if prev: c.tri(prev[0],prev[1],e[1]); c.tri(prev[0],e[1],e[0])
            prev=e
    c.save('berry')
main()
