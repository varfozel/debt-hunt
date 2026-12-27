# Blender: unwrap every chart, set the texel density, pack one 0..1 atlas. args: charts.npz out.npz
import bpy,sys,time,math,collections,numpy as np
from kit import *; import body as B, skinpaint as SP
from teeth import hard,tongue_low
a=sys.argv[sys.argv.index('--')+1:]; t0=time.time(); bpy.ops.wm.read_factory_settings(use_empty=True); z=np.load(D+a[0]); V=[z['v'].astype(float)]; F=[tuple(x) for x in z['f'].tolist()]; lab=z['label'].tolist(); E=z['E']; seam={(int(x),int(y)) for x,y in E[z['seam']]}; part=['skin']*len(F); base=len(V[0]); bone=['']*len(F)
def add(name,bn,v,f,cut):          # cut: list of vertex index pairs that become seams
    global base
    V.append(np.asarray(v,float)); F.extend(tuple(int(i)+base for i in x) for x in f); lab.extend([name]*len(f)); part.extend([name.rstrip('0123456789')]*len(f)); bone.extend([bn]*len(f))
    for p,q in cut: seam.add((min(p,q)+base,max(p,q)+base))
    base+=len(v)
k=0
for nm,bn,mt,v,f,uv in hard(lod=2):
    if mt=='eye': continue
    n=max(len(f[0]),0); rows=len(set(round(x[1],5) for x in uv)); nn=sum(abs(x[1]-uv[0][1])<1e-6 for x in uv); r=(len(v)-(1 if mt=='tooth' else 0))//nn; c=[(i*nn,(i+1)*nn) for i in range(r-1)]+([((r-1)*nn,len(v)-1)] if mt=='tooth' else [(i,(i+1)%nn) for i in range(0)]); add(('tooth' if mt=='tooth' else 'drool')+str(k),bn,B.h2w(v),f,c); k+=1
for nm,bn,mt,v,f,uv in SP.claws(5,7): r=(len(v)-1)//7; add('claw'+str(k),bn,v,f,[(i*7,(i+1)*7) for i in range(r-1)]+[((r-1)*7,len(v)-1)]); k+=1
v,f=tongue_low(); r=(len(v)-1)//10; c=[(i*10,(i+1)*10) for i in range(r-1)]+[(i*10+5,(i+1)*10+5) for i in range(r-1)]+[((r-1)*10,len(v)-1),((r-1)*10+5,len(v)-1)]; add('tongue0','Tongue',B.h2w(v),f,c)
V=np.concatenate(V); me=bpy.data.meshes.new('low'); me.from_pydata(V.tolist(),[],F); me.update(); tris=sum(len(x)-2 for x in F); print('faces',len(F),'triangles',tris)
for e in me.edges: x,y=e.vertices; e.use_seam=(min(x,y),max(x,y)) in seam
o=bpy.data.objects.new('low',me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active=o; o.select_set(True); me.uv_layers.new(name='UVMap'); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); r=bpy.ops.uv.unwrap(method='MINIMUM_STRETCH',fill_holes=True,correct_aspect=False,margin=0,no_flip=True,iterations=60); print('unwrap',r,'%.1fs'%(time.time()-t0),flush=True); bpy.ops.object.mode_set(mode='OBJECT')
uv=np.empty(len(me.loops)*2,np.float32); me.uv_layers[0].data.foreach_get('uv',uv); uv=uv.reshape(-1,2).astype(float); ls=np.array([p.loop_start for p in me.polygons]); lt=np.array([p.loop_total for p in me.polygons]); vi=np.empty(len(me.loops),int); me.loops.foreach_get('vertex_index',vi)
# triangles for measuring
tl=np.concatenate([np.c_[ls,ls+1,ls+2],np.c_[ls,ls+2,ls+3][lt==4]]); tf=np.concatenate([np.arange(len(ls)),np.arange(len(ls))[lt==4]]); lab=np.array(lab)
def areas(uv): a_,b_,c_=(uv[tl[:,i]] for i in range(3)); s=((b_-a_)[:,0]*(c_-a_)[:,1]-(b_-a_)[:,1]*(c_-a_)[:,0])/2; p,q,r=(V[vi[tl[:,i]]] for i in range(3)); return s,np.linalg.norm(np.cross(q-p,r-p),axis=1)/2
# uv islands = connected faces without crossing seams
par=list(range(len(F))); 
def fd(x):
    while par[x]!=x: par[x]=par[par[x]]; x=par[x]
    return x
ef={}
for i,x in enumerate(F):
    for j in range(len(x)): p,q=x[j],x[(j+1)%len(x)]; ef.setdefault((min(p,q),max(p,q)),[]).append(i)
for e,x in ef.items():
    if e not in seam and len(x)==2: par[fd(x[0])]=fd(x[1])
isl=np.array([fd(i) for i in range(len(F))]); ids=np.unique(isl)
DEN=dict(head=1.25,earin=1.0,earout=.9,mouthU=1.0,mouthD=1.0,front=1.0,back=.86,arm=.98,dorsum=1.15,palm=1.0,finger=1.12,thigh=.95,shank=.86,meta=.86,foot=1.0,sole=.7,tail=.62,tooth=1.5,claw=1.35,tongue=1.1,drool=.8)
S,A=areas(uv); luv=uv.copy(); lf=np.repeat(np.arange(len(F)),lt); rep=[]
for i in ids:
    m=isl[tf]==i; k=lab[i].rstrip('LR0123456789'); k=k if k in DEN else lab[i].rstrip('0123456789').rstrip('LR'); d=DEN.get(k,DEN.get(lab[i],1.0)); s=math.sqrt(A[m].sum()/abs(S[m].sum()))*d; q=isl[lf]==i; luv[q]=(uv[q]-uv[q].mean(0))*s
    r=S[m]/A[m]; r=np.abs(r)/(np.abs(S[m]).sum()/A[m].sum()); rep.append((lab[i],int(m.sum()),float((A[m]*np.maximum(r,1/np.maximum(r,1e-6))).sum()/A[m].sum()),float((S[m]*np.sign(S[m].sum())<0).mean()),A[m].sum()))
for l_,n_,st,fl,ar in sorted(rep,key=lambda x:-x[2])[:12]: print('  %-10s tris %5d  area stretch x%.2f  flipped %.1f%%  %.3f m2'%(l_,n_,st,fl*100,ar))
import pack; uv,cov,k=pack.pack(luv,tl,isl[tf],limit=float(a[2]) if len(a)>2 else 30); S,A=areas(uv); print('pack tries',k,'islands',len(ids),'coverage %.1f%%'%(cov*100),'texels per cm at 4096: %.1f'%(math.sqrt(np.abs(S).sum()/A.sum())*4096/100),'range',uv.min().round(4),uv.max().round(4),'%.1fs'%(time.time()-t0))
np.savez(D+a[1],v=V.astype(np.float32),ls=ls,lt=lt,vi=vi,uv=uv,label=lab,part=np.array(part),bone=np.array(bone),isl=isl)
