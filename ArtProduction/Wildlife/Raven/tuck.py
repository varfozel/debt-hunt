"""tuck.py [solve] : what pokes through the shoulder feathers of the shut wing? Samples every feather (only where its map is opaque) over
(a = cm behind the shoulder, angle round the torso) and compares its height over the plumage with that of the scapular shield.
solve: how far each covert has to go down with the forearm (table TUCK in wing.py)."""
import sys,cv2
from clips import *
AL=cv2.imread('tex/Raven_BaseColor.png',cv2.IMREAD_UNCHANGED)[...,3].astype(np.float32)/255
P=pose(CLIPS['IdleGround'][0](0.)); G,Q=P.fk(); ic=IDX['Chest']
def shutpos(V,Wt): X,_=skin(V,V*0+[0,0,1.],Wt,G,Q); return (X-Q[ic])@G[ic]+J[ic]
B=np.array([(i,j,12-i-j) for i in range(13) for j in range(13-i)],float)/12
def samples(X,UV,T):
    p=np.einsum('sk,tkd->tsd',B,X[T]).reshape(-1,3); u=np.einsum('sk,tkd->tsd',B,UV[T]).reshape(-1,2); a=AL[np.clip(((1-u[:,1])*2048).astype(int),0,2047),np.clip((u[:,0]*2048).astype(int),0,2047)]; return p,a>.45
A0,G0,DA,DG=-24.,10.,.4,3.                              # grid: a from -24 to 6, angle from 10 to 100
def cell(p): a,g,r=polar(p); return np.round((a-A0)/DA).astype(int),np.round((g-G0)/DG).astype(int),clear(p)
def shield(parts):
    H=np.full((76,31),-9.)
    for X,UV,T in parts:
        p,o=samples(X,UV,T); i,j,h=cell(p[o]); k=(i>=0)&(i<76)&(j>=0)&(j<31); np.maximum.at(H,(i[k],j[k]),h[k])
    M=(H>-9).astype(np.uint8); inner=cv2.erode(M,np.ones((3,3),np.uint8))>0; return H,inner          # one cell inside its edge
def over(X,UV,T,H,inner):
    """largest height over the shield, where"""
    p,o=samples(X,UV,T); p=p[o]
    if not len(p): return -9.,0,0,0.
    i,j,h=cell(p); k=(i>=0)&(i<76)&(j>=0)&(j<31); k[k]&=inner[i[k],j[k]]
    if not k.any(): return -9.,0,0,0.
    d=h[k]-H[i[k],j[k]]; m=int(np.argmax(d)); return float(d[m]),A0+DA*i[k][m],G0+DG*j[k][m],float((d>0).mean())
if __name__=='__main__':
    D=load(0); X=shutpos(D['V'],D['W']); c=0; P_=[]
    for n,a,b,t in D['part']: P_.append((n,X,D['UV'],D['T'][c:c+t])); c+=t
    left=[p for p in P_ if p[1][p[3].ravel(),0].mean()>0]; H,inner=shield([p[1:] for p in left if p[0]=='scapular'])
    print('shield height over the plumage (rows a = 0,-2,.. -14, columns angle 28,37,46,55,64,73,82):'); [print('%5.0f '%a,' '.join('%5.2f'%H[int(round((a-A0)/DA)),int(round((g-G0)/DG))] if H[int(round((a-A0)/DA)),int(round((g-G0)/DG))]>-9 else '  .  ' for g in range(28,83,9))) for a in range(0,-15,-2)]
    rows=[(r,i) for r,n in (('gsc',10),('msc',10),('lsc1',11),('lsc2',11),('pat',20),('pc',9),('mpc',7),('alula',3)) for i in range(n)]; k=0; o=[]
    for n,X_,U_,T_ in left:
        lab=n
        if n=='covert': lab='%s%d'%rows[k%len(rows)]; k+=1
        if n in('scapular','body','hackle','bristle','tibia','eye','bill','mouth'): continue
        o.append((*over(X_,U_,T_,H,inner),lab))
    o.sort(reverse=True); print('over the shield: ',' | '.join('%s %.2f at %.0f,%.0f (%d%%)'%(l,d,a,g,100*q) for d,a,g,q,l in o[:26] if d>-.05))
    if 'solve' in sys.argv:
        import wing
        M=Mesh(); wing.TUCKED=False; coverts(M,'L',rows=('gsc','msc','lsc1','lsc2')); wing.TUCKED=True; n0=0
        for r,n in (('gsc',10),('msc',10),('lsc1',11),('lsc2',11)):
            out=[]
            for i in range(n):
                V,UV,T,Wt=M.V[n0],M.UV[n0],M.T[n0]-M.part[n0][1],M.W[n0]; n0+=1; xs=shutpos(V,Wt); F=np.zeros_like(Wt); F[:,IDX['Forearm_L']]=1; xf=shutpos(V,F); nr=len(V)//3; t=(1-(1-np.linspace(0,1,nr))**1.25).repeat(3); root=wing.TUCK[r][0]; best=None
                for w in np.linspace(0,1,21):
                    q=(w+(1-w)*root*(1-smooth(0,.8,t)))[:,None]; d=over(xs*(1-q)+xf*q,UV,T,H,inner)[0]
                    if best is None or d<best[1]: best=(w,d)
                    if d<-.08: best=(w,d); break
                out.append(best)
            print(r,' '.join('%.2f(%.2f)'%b for b in out))
        for u in ((.30,.62),(.34,.70),(.40,.80)):
            wing.TUCKED=False; M=Mesh(); flight(M,'L',0); humeral(M,'L'); wing.TUCKED=True; out=[]
            for i in [k for k,p in enumerate(M.part) if p[0]=='secondary']:
                V,UV,T,Wt=M.V[i],M.UV[i],M.T[i]-M.part[i][1],M.W[i]; F=np.zeros_like(Wt); F[:,IDX['Forearm_L']]=1; xs,xf=shutpos(V,Wt),shutpos(V,F); nc=4; nr=len(V)//nc; y=(1-(1-np.linspace(0,1,nr))**1.25).repeat(nc); best=None
                for A in np.linspace(0,1,21):
                    q=(A*(1-smooth(*u,y)))[:,None]; d,aa,gg,sh=over(xs*(1-q)+xf*q,UV,T,H,inner)
                    if best is None or d<best[1]: best=(A,d,aa,gg,100*sh)
                    if d<-.08: break
                out.append(best)
            print('secondaries, dive until',u,' '.join('%.2f(%.2f at %.0f,%.0f %d%%)'%b for b in out))
