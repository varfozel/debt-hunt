"""blinkturn.py ID...: lids shut (and open) while the eye looks to the side, up and down: how many lines of sight from the front reach the eye through the lid.
Open: only places are counted that lie outside the opening which the lids leave when the eye looks straight ahead, so nothing but skin should be there."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys; sys.path[:0]=[(DH_WORK + '/people'),(DH_WORK + '/people/lib')]
import numpy as np, body
from blink import Ball, seen, grid
from geo import BVH
def turn(V,c,yaw,pitch):
    a,b=np.radians(yaw),np.radians(pitch); Rz=np.array([[np.cos(a),-np.sin(a),0],[np.sin(a),np.cos(a),0],[0,0,1]]); Rx=np.array([[1,0,0],[0,np.cos(b),-np.sin(b)],[0,np.sin(b),np.cos(b)]]); return (V-c)@(Rz@Rx).T+c
if __name__=='__main__':
    for cid in sys.argv[1:] or ('d1','d2','d3','d4','col'):
        b=body.Body(cid); z=np.load(f'{DH_WORK}/people/data/{cid}_game.npz'); q=np.load(f'{DH_WORK}/people/data/{cid}_blink.npz'); names=[str(x) for x in z['names']]; ie,ih=names.index('eyes'),names.index('head'); V0=z['V0'].astype(float); FE=z['F0'][z['G0']==ie]
        for li in (0,1):
            V,F,G=z[f'V{li}'].astype(float),z[f'F{li}'],z[f'G{li}']; B=q[f'B{li}'].astype(float); fh=F[G==ih]; txt=[]
            for sd in (1,-1):
                e=Ball(V0[np.unique(FE)],sd); fe=FE[(V0[FE].mean(1)[:,0]*sd)>0]; J=np.asarray(b.J['LeftEye' if (np.asarray(b.J['LeftEye'])[0]*sd)>0 else 'RightEye'],float)
                n0=seen(V,fh,V0,fe,e)[0]; shut=[]; opn=[]
                for y in (-25,0,25):
                    for p in (-11,0,11):
                        VE=turn(V0,J,y,p); shut.append(int(seen(V+B,fh,VE,fe,e)[0].sum())); h=seen(V,fh,VE,fe,e)[0]; opn.append(int((h&~n0).sum()))
                txt.append(f"{'left' if sd>0 else 'right'}: ball {e.r*1000:.1f}, iris {e.top*1000:.1f}, joint off the middle {np.linalg.norm(J-e.c)*1000:.1f} mm; shut {shut}; open, new places {opn} (opening {int(n0.sum())})")
            print(cid,'LOD',li,' | '.join(txt),flush=True)
