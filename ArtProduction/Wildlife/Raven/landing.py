"""landing.py : how far feet, tail end and wing tips stay over the soil in the last 0.72 s of a landing and 0.5 s after it, for flat ground and for slopes that fall along the way. The path is the one of CampaignRaven.Down."""
import sys,numpy as np
from clips import *
import clips
f=getattr(clips,sys.argv[1] if len(sys.argv)>1 else 'land'); it=IDX['Tail']; TIP=np.array([0,-33.94,1.3]); toe=[IDX['Toes_L'],IDX['Toes_R']]; prim=[k for k in ORDER if k.startswith('Prim') and k.endswith('_L')][-1]; ip=IDX[prim]
TOUCH,BRAKE,V0,VE,SE=.72,2.0,5.,.5,.5
def bend(a,va,b,vb,s): s2=s*s; s3=s2*s; return (2*s3-3*s2+1)*a+(s3-2*s2+s)*va+(3*s2-2*s3)*b+(s3-s2)*vb
def soil(x,fall): return -fall*x                                   # x runs along the way, the feet come down at 0
def path(t,fall):
    if t>=TOUCH: return 0.,.17
    fy=max(.6,soil(-BRAKE,fall)+.5)+.17; vy=.5*(-.9+(.17-fy)/TOUCH); s=t/TOUCH; return bend(-BRAKE,V0*TOUCH,0.,VE*TOUCH,s),bend(fy,vy*TOUCH,.17,-SE*TOUCH,s)
for fall in (0.,.15,.26,-.15):
    print(f'--- the soil falls {fall*100:.0f} cm a metre'); print('   t    speed  body  pitch  toes   tail  wing')
    for t in np.r_[np.arange(0,.70,.06),.70,.72,.76,.80,.86,.92,1.0,1.1,1.2]:
        x,h=path(t,fall); x1,h1=path(t+.004,fall); x0,h0=path(max(0,t-.004),fall); v=np.hypot(x1-x0,h1-h0)/(.004+min(t,.004)); left=TOUCH-t; air=np.clip(left/.6,0,1); sl=np.degrees(np.arctan2(h1-h0,max(.8*.008,x1-x0)))*np.clip(left/.5,0,1); nose=(sl*.78+np.interp(v,[3.5,9.5],[12,3]))*air if left>0 else 0
        slant=0 if left>0 else np.degrees(np.arctan(-fall))*min(1,(t-TOUCH)/.2); slant=np.clip(slant,-17,17)
        G,Q=pose(f(t*LA_K)).fk(); a=np.radians(nose+slant); R=np.array([[1,0,0],[0,np.cos(a),-np.sin(a)],[0,np.sin(a),np.cos(a)]])
        mid=np.array([0,0,17.]) if left>0 else np.zeros(3)
        w=lambda p:(R@(p-mid)+(np.array([0,x*100,h*100]) if left>0 else 0))
        over=lambda p:w(p)[2]-100*soil(w(p)[1]/100,fall); tl=Q[it]+G[it]@(TIP-J[it]); body=G[0]@np.array([0,AX[1],AX[2]]); pit=np.degrees(np.arctan2(body[2],body[1]))+nose+slant; wt=Q[ip]+G[ip]@np.array([14.,-3,0])
        print(f'{t:5.2f}  {v:5.1f}  {h*100:5.1f}  {pit:5.1f}  {min(over(Q[k]) for k in toe):5.1f}  {over(tl):5.1f}  {over(wt):5.1f}')
