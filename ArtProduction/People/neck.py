"""neck.py [do]: person 2: the collar of the sweater came out through the hood behind the neck, and a few strands of hair at the temples.
1. under.py puts both under the hood (they take over its weights), the collar only behind the ears, its front stays as it is
2. what of the sweater lies further than 1,8 cm from everything one can see through the opening of the hood goes (hidden for good, it only came through at the shoulders)
The points stay, so the shape Blink still fits. Source: data/d2_game_under0.npz; result data/d2x_game.npz, with do: data/d2_game.npz"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os,shutil; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people'),(DH_WORK + '/people/rig')]
import numpy as np,view,under as U
from scipy.spatial import cKDTree
from posed import posed
from view import norm
D=U.D; STEP=.004
if not os.path.exists(D+'d2_game_under0.npz'): shutil.copyfile(D+'d2_game.npz',D+'d2_game_under0.npz')
z=dict(np.load(D+'d2_game_under0.npz')); z=U.under(z,'sweater','jacket',1.55,.006,reach=.03,rounds=5,front=-.035); z=U.under(z,'hair','jacket',1.5,.010,rounds=5); np.savez(D+'d2x_game.npz',**z)
_i=view.cv2.imread; view.cv2.imread=lambda f,*a: _i(f.replace('d2x_','d2_'),*a)
names=[str(n) for n in z['names']]; j=names.index('sweater'); F,G,V=z['F0'],z['G0'],z['V0'].astype(float); n=np.zeros(len(F),int)
for spec in ['-']+[f'{c}@{p}' for c in ('Run','Walk','CrouchWalk','Idle','Swing','Throw','Climb','Warm') for p in (.1,.5,.8)]:
    try: s=view.Scene('d2x',0,pose=None if spec=='-' else posed('d2',spec))
    except Exception as e: print('no pose',spec,str(e)[:60]); continue
    on=(G==j)&(V[F][:,:,2].max(1)>1.5); c=s.V[np.unique(F[on])].mean(0)
    for az in (-60,-35,-12,12,35,60):
        for el in (-20,5,30,55):
            a,b=np.radians(az),np.radians(el); f=-np.array([np.sin(a)*np.cos(b),-np.cos(a)*np.cos(b),np.sin(b)]); r=norm(np.cross(f,[0,0,1.])); u=np.cross(r,f); x=np.arange(-.2,.2,STEP); X,Y=np.meshgrid(x,x); O=c-f*2+r*X.reshape(-1,1)+u*Y.reshape(-1,1); t,k,_=s.b.ray(O,np.broadcast_to(f,O.shape),1e-4,50.); k=k[k>=0]; np.add.at(n,k[G[k]==j],1)
m=V[F].mean(1); right=(n>2)&(G==j)&(np.abs(m[:,0])<.072)&(m[:,1]<-.02); print('faces of the sweater:',int((G==j).sum()),'; seen through the opening:',int(right.sum()),'x',np.round([m[right,0].min(),m[right,0].max()],3),'y',np.round([m[right,1].min(),m[right,1].max()],3),'z',np.round([m[right,2].min(),m[right,2].max()],3)); T=cKDTree(m[right])
for l in '012':
    if 'F'+l not in z: continue
    F,G,V=z['F'+l],z['G'+l],z['V'+l].astype(float); d,_=T.query(V[F].mean(1)); gone=(G==j)&(d>.018+.01*int(l)); print('  LOD',l,'sweater',int((G==j).sum()),'- goes',int(gone.sum()),'; the whole figure then',int((~gone).sum())); z['F'+l],z['G'+l],z['M'+l]=F[~gone],G[~gone],z['M'+l][~gone]
np.savez(D+'d2x_game.npz',**z)
if 'do' in sys.argv: np.savez(D+'d2_game.npz',**z); print('written: d2_game.npz')
