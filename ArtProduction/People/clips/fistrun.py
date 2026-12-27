"""fistrun.py WHO.. [as=NAME] [z=-20 y=-20]: the hands of the clip Run closed to loose fists, the thumb on the index finger (before: half open, index finger and thumb pointed ahead like a claw).
The angles are those of the first person hands (PrototypeHands.cs, Runner.Fist). The clip before stays as data/<who>/Run_open.npz and is always the source, so this may run again."""
import sys,shutil
from core import *; import store
A=dict(a.split('=') for a in sys.argv[1:] if '=' in a); WHO=[a for a in sys.argv[1:] if '=' not in a] or ['d1','d2','d3','d4']; out=A.get('as','Run'); TZ,TY=float(A.get('z',-20)),float(A.get('y',-20))
FIST=[float(x) for x in A.get('thumb','0,35,40').split(',')]+[56,78,38,62,83,42,66,86,44,68,86,44]
for w in WHO:
    d=os.path.join(HERE,'data',w); src=os.path.join(d,'Run_open.npz')
    if not os.path.exists(src) or 'closed' not in np.load(os.path.join(d,'Run.npz')).files: shutil.copyfile(os.path.join(d,'Run.npz'),src)      # a Run fresh from make.py
    z=dict(np.load(src)); L=z['L'].astype(float); n=len(L); m=json.loads(str(z['meta'])); P=Person(w); per=n/m['strides']; was=L.copy()
    for k,side,first in (('Right',1,next(f for f,s in m['steps'] if s=='L')),('Left',-1,next(f for f,s in m['steps'] if s=='R'))):
        # a little looser while the arm swings back; the arm is in front when the other foot comes down
        ease=1-.045*(1-np.cos(2*np.pi*(np.arange(n)-first)/per))/2*2
        for i in range(15):
            b=k+FING[i//3]+SEG[i%3]; R=rot(P.M[b][:,0],-FIST[i]*ease)
            if i==0: M=P.M[b]; R=R@(M@(rot(np.array([0,0,1.]),side*TZ)@rot(np.array([0,1.,0]),side*TY))@M.T)
            L[:,IX[b]]=R
    z['L']=L.astype(np.float32); z['closed']=np.array(1); np.savez(os.path.join(d,out+'.npz'),**z); ch=np.abs(L-was).max((0,2,3)); print(w,out,n,'frames, bones changed:',int((ch>1e-6).sum()),'of',len(NAMES),'; first against last frame',round(float(np.abs(L[0]-L[-1]).max()),4))
