# Face shapes as fields of movement on the skin (sculpt space, metres). The coat follows the skin under its roots, so fur, locks and skin never come apart.
import os,sys,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
import body as B_; from head import JP,JM,EYE,jawi; from head2 import lipu,LL; from groom import ss,un
NAMES=['BS_Jaw_RoarWide','BS_Snarl_UpperLip','BS_Blink_L','BS_Blink_R','BS_Brow_Rage','BS_Ears_PinnedBack','BS_Nostril_Flare']
def curved(p,c):
    d=np.full(len(p),9e9)
    for a,b in zip(c[:-1],c[1:]): e=b-a; t=np.clip(((p-a)@e)/(e@e),0,1); d=np.minimum(d,np.linalg.norm(p-a-t[:,None]*e,axis=1))
    return d
def rotate(p,c,axis,deg): a=np.radians(deg); k=un(np.asarray(axis,float)[None])[0]; q=p-c; return c+q*np.cos(a)+np.cross(np.broadcast_to(k,q.shape),q)*np.sin(a)+np.outer(q@k,k)*(1-np.cos(a))
def dome(t): return 1+.115*np.clip(1-(t/np.radians(34))**2,0,None)**1.35         # radius of the eye (1 = ball) at an angle from its axis, as in mesh2.ball
def eye(sg): import mesh2 as E; m=np.array([sg,1,1.]); return E.EY*m,un(np.array((sg*.075,.975,-.215))[None])[0],E.ER          # middle, axis and radius of an eye; sg=1 is R
GAZE,MORE=30,14          # degrees: how far the eye may look aside behind a closed lid; how far the edge of the lid goes past the lower one, because some clips hold the lids wider open
def rows(g,s):             # rows of lid points: 0 seam with the face, 1-3 skin of the lid, 4-6 rounding and edge, 7-8 inner side
    T=g['tri'][:,:,0]; L=T[g['tlabel'].astype(str)=='lid'+s]; d=np.full(len(g['v']),99); P=np.unique(L); d[np.intersect1d(P,T[g['tpart'].astype(str)=='skin'])]=0; e=np.concatenate([L[:,[0,1]],L[:,[1,2]],L[:,[2,0]]])
    for n in range(1,9): a=(d[e[:,0]]==n-1)&(d[e[:,1]]==99); b=(d[e[:,1]]==n-1)&(d[e[:,0]]==99); d[e[a,1]]=n; d[e[b,0]]=n
    return d,e
def over(g,s,gaze=GAZE,more=MORE):          # the key of the closed lids. mesh2 gives rows 1-3 their share of the way in the wrong order, so the skin went straight through the eye: here it settles between edge and brow like a cloth over the eye
    v=g['v'].astype(float); k=g['key_blink_'+s].astype(float); C,f,R=eye(1 if s=='R' else -1); d,e=rows(g,s)
    c=np.cross(v-C,v+k-C); up=(d>3)&(d<9)&(np.linalg.norm(k,axis=1)>.3*np.linalg.norm(k,axis=1).max()); x=un(c[up].sum(0)[None])[0]; k=np.where(up[:,None],rotate(v+k,C,x,more)-v,k); q=(v+k-C)/R          # the edge comes down a little further than to the lower lid
    soft=(d>0)&(d<4); q[soft]=(v[soft]-C)/R; e=e[(d[e]<=6).all(1)]
    def lift(w,gap): r=np.linalg.norm(q,axis=1); t=np.arccos(np.clip((q@f)/np.maximum(r,1e-9),-1,1)); n=dome(np.maximum(t-np.radians(gaze),0))+gap; b=w&(t<np.radians(80))&(r<n); q[b]*=(n[b]/r[b])[:,None]
    lift((d>3)&(d<7),.05); n=np.bincount(np.r_[e[:,0],e[:,1]],minlength=len(q)).astype(float)
    for _ in range(150): a=np.zeros_like(q); np.add.at(a,e[:,0],q[e[:,1]]); np.add.at(a,e[:,1],q[e[:,0]]); q[soft]+=.7*(a[soft]/n[soft][:,None]-q[soft]); lift(soft,.09)
    a=np.where(d==4,np.linalg.norm(k,axis=1)/R,0.)          # only where the edge of the lid comes down: the lower lid and the corners stay
    for r in(3,2,1): m=np.zeros(len(q)); c=np.zeros(len(q)); [(np.add.at(m,e[w,i],a[e[w,1-i]]),np.add.at(c,e[w,i],1)) for i in(0,1) for w in[(d[e[:,i]]==r)&(d[e[:,1-i]]==r+1)]]; a=np.where(d==r,m/np.maximum(c,1),a)
    w=ss(.06,.45,a)[:,None]; o=np.where(soft[:,None],(C+q*R-v)*w,np.where((d<9)[:,None]&(np.linalg.norm(k,axis=1)>1e-5)[:,None],C+q*R-v,0.)); q=(v+o-C)/R; lift(soft&(a>.06),.05); return np.where((soft&(a>.06))[:,None],C+q*R-v,o)
def fields(g):              # g: body3 -> {name: (nv,3)}
    v=g['v'].astype(float); T=g['tri'][:,:,0]; lab=g['tlabel'].astype(str); part=g['tpart'].astype(str); bone=g['tbone'].astype(str); h=B_.w2h(v)*1000; nv=len(v); m=g['mj'].astype(float); of=lambda k:np.unique(T[k]); near=np.zeros(nv); near[of(np.isin(np.char.rstrip(lab,'0123456789LRUD'),['head','mouth','earin','earout','lid','tooth','tongue','drool']))]=1; s=np.where(h[:,0]>=0,1.,-1.); x,y,z=np.abs(h[:,0]),h[:,1],h[:,2]; hard=np.zeros(nv,bool); hard[of(np.isin(part,['tooth','tongue','claw','drool']))]=True; low=np.zeros(nv,bool); low[of(np.isin(bone,['Jaw','Tongue']))]=True; m=np.where(low,1.,np.where(hard&(part!='drool')[0],0.,m)) if False else np.where(low,1.,m)
    up=np.zeros(nv,bool); up[of((part=='tooth')&(bone=='Head'))]=True; m=np.where(up,0.,m)*near; soft=near*(~(up|low))
    du=np.minimum(curved(h,lipu(1)),curved(h,lipu(-1))); de=np.linalg.norm(np.c_[x,y,z]-np.array(EYE)*1000,axis=1); O={}; zero=lambda:np.zeros((nv,3))
    # jaw wider, corners of the mouth dragged back, upper lip up, nostrils open
    d=(rotate(h,np.array(JP)*1000,(1,0,0),-12.)-h)*m[:,None]; c=np.exp(-(((x-82)/20)**2+((y-58)/26)**2+((z+78)/34)**2))*soft; d[:,1]-=8*c; d[:,0]+=s*2.5*c; l=np.exp(-(du/15)**2)*ss(120,205,y)*(1-m)*soft; d[:,2]+=3.2*l; d[:,0]+=s*1.6*l; O['BS_Jaw_RoarWide']=d
    # upper lip and the skin beside the nose pulled up
    d=zero(); l=np.exp(-(du/17)**2)*ss(135,215,y)*ss(312,298,y)*(1-m)*soft; b=ss(150,185,y)*ss(300,280,y)*ss(-8,12,z)*ss(62,48,z)*(1-m)*soft; d[:,2]+=6.5*l+3.0*b; d[:,1]-=1.6*l+3.4*b; d[:,0]+=s*(2.2*l+1.4*b); O['BS_Snarl_UpperLip']=d
    k=1000/np.linalg.norm(B_.h2w(np.array([[1.,0,0]]))-B_.h2w(np.zeros((1,3)))); lid=lambda q:(q.astype(float)@B_.HEADR)*k        # stored in sculpt space
    O['BS_Blink_L']=lid(over(g,'L')); O['BS_Blink_R']=lid(over(g,'R'))        # shut, and nowhere inside the bulge of the cornea
    w=np.exp(-(((x-50)/36)**2+((y-128)/28)**2+((z-76)/19)**2))*ss(17.5,24,de)*soft; d=zero(); d[:,2]-=6.0*w; d[:,0]-=s*2.0*w*ss(5,20,x); d[:,1]+=1.6*w; O['BS_Brow_Rage']=d+.35*(lid(g['key_squint_L'])+lid(g['key_squint_R']))
    d=zero(); ax=un(np.array((.337,-.743,.569))[None])[0]
    for sg in(1,-1):
        q=h*[sg,1,1]; e=np.zeros(nv,bool); e[of(np.char.startswith(lab,'ear'))]=True; e&=(s==sg); t=((q-np.array((85.6,-83.6,121.2)))@ax)/104; w=np.where(e,ss(-.08,.32,t),0)*near; r=rotate(q,np.array((85.6,-83.6,121.2)),(1.,.25,.15),34.); r=rotate(r,np.array((85.6,-83.6,121.2)),un(ax[None])[0],-24.); d+=(r-q)*w[:,None]*[sg,1,1]
    O['BS_Ears_PinnedBack']=d
    d=zero(); w=ss(287,298,y)*ss(5,15,x)*ss(10,20,z)*ss(52,40,z)*soft; d[:,0]+=s*2.6*w; d[:,2]+=.9*w; O['BS_Nostril_Flare']=d
    J=(B_.h2w(np.eye(3)/1000)-B_.h2w(np.zeros((1,3))))              # mm in head space -> metres in sculpt space
    return {k_:(O[k_]@J).astype(np.float32) for k_ in NAMES}
if __name__=='__main__':
    g=np.load(HERE+'data/body3.npz'); F=fields(g); np.savez(HERE+'data/shapes.npz',**F); print({k:'%.1f mm on %d points'%(np.linalg.norm(z,axis=1).max()*1000,(np.linalg.norm(z,axis=1)>2e-4).sum()) for k,z in F.items()})
