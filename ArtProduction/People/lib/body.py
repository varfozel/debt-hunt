# one person: MakeHuman body in the pose the clothes are cut for (arms 62 degrees down, elbows a little bent, feet under the hips)
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import numpy as np, os, sys
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); sys.path.append(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import geo, skel
from geo import SDF
DATA=(DH_WORK + '/people/data')
def unit(v): v=np.asarray(v,float); return v/np.linalg.norm(v)
class Body:
    def __init__(s,cid,arm=63,elbow=16,stance=None,lift=None):
        import chars; lift=chars.LIFT[cid] if lift is None else lift
        s.id=cid; z=dict(np.load(f'{DATA}/{cid}_mh.npz')); s.z=z; P=z['P']; s.F=z['F']; s.uv=z['uv']; s.W=skel.weights(z); J,E=skel.heads(z); s.J0,s.E0=J,E; R={}; s.scale=float(z['s'])
        d=lambda a,b: J[b]-J[a]
        for sd,sg in (('Left',1),('Right',-1)):
            ua=unit([sg*np.cos(np.radians(arm)),-.05,-np.sin(np.radians(arm))]); A=skel.arc(d(sd+'UpperArm',sd+'LowerArm'),ua); R[sd+'UpperArm']=A
            la=unit(ua*np.cos(np.radians(elbow))+np.array([0,-1,0])*np.sin(np.radians(elbow))); f0=A@d(sd+'LowerArm',sd+'Hand'); B=skel.arc(f0,la)@A; R[sd+'LowerArm']=B
            # hand: along the forearm, palm turned to the thigh
            m0=B@d(sd+'Hand',sd+'MiddleProximal'); H=skel.arc(m0,unit(la+[0,-.10,-.12]))@B; ax=unit(H@d(sd+'Hand',sd+'MiddleProximal')); k=H@(J[sd+'IndexProximal']-J[sd+'LittleProximal']); k=k-ax*(k@ax); w=unit(np.cross(ax,[sg,0,0])); w=w if w[1]<0 else -w; k=unit(k); ang=np.degrees(np.arctan2(np.cross(k,w)@ax,k@w)); R[sd+'Hand']=skel.rot(ax,ang*.9)@H
            hw=.055 if stance is None else stance; hip=J[sd+'UpperLeg']; L=np.linalg.norm(d(sd+'UpperLeg',sd+'LowerLeg'))+np.linalg.norm(d(sd+'LowerLeg',sd+'Foot')); an=np.array([sg*(abs(hip[0])*.55+hw),hip[1]+.02,hip[2]-L*.998]); t=an-hip; kn=hip+t*.5+np.array([0,-.018,0]); R[sd+'UpperLeg']=skel.arc(d(sd+'UpperLeg',sd+'LowerLeg'),kn-hip); R[sd+'LowerLeg']=skel.arc(d(sd+'LowerLeg',sd+'Foot'),an-kn); R[sd+'Foot']=skel.rot([0,0,1],sg*9)
        s.P,s.J,s.E,s.G=skel.pose(P,s.W,J,R,E); s.R=R
        b=np.zeros(len(P),bool); b[z['G_body']]=1; s.isbody=b; dz=s.P[b,2].min()-lift; s.P[:,2]-=dz; s.lift=lift   # bare soles stand on the boot soles
        for D in (s.J,s.E):
            for k in D: D[k][2]-=dz
        m=b[np.maximum(s.F,0)].all(1); s.Fb=s.F[m]; s.uvb=s.uv[m]; s.h=s.P[b,2].max()
        e=np.zeros(len(P),bool); e[z['G_helper-l-eye']]=1; e[z['G_helper-r-eye']]=1; s.Fe=s.F[e[np.maximum(s.F,0)].all(1)]
    def sdf(s,h=.004):
        f=f'{DATA}/{s.id}_sdf.npz'
        if os.path.exists(f) and os.path.getmtime(f)>os.path.getmtime(f'{DATA}/{s.id}_mh.npz') and os.path.getmtime(f)>os.path.getmtime(__file__) and os.path.getmtime(f)>os.path.getmtime(os.path.join(os.path.dirname(DATA),'chars.py')): z=np.load(f); return SDF(z['a'],z['org'],z['h'])
        q=SDF.mesh(s.P,s.Fb,h,pad=.16); e=q.like(s.P,s.Fe); q=geo.smin(q,e); np.savez(f,a=q.a,org=q.org,h=q.h); return q
