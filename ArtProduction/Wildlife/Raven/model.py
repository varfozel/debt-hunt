"""Raven: puts the levels of detail together -> lod0.npz .. lod3.npz (centimetres, resting body with open wings = bind pose)"""
import sys
from cards import *
def lod0():
    M=Mesh(); body(M,np.r_[np.linspace(0,5,15),np.linspace(5.45,17,25)],34); billmesh(M,15,13); mouth(M); eyes(M,13,5); legs(M,8,6,6,7,trousers=(12,8))
    for s in 'LR': flight(M,s,0); humeral(M,s); coverts(M,s); under(M,s); scapulars(M,s); arm(M,s)
    tail(M); tailcoverts(M); hackles(M); chin(M); bristles(M); tibia(M); shoulder(M); mantle(M); flankfeathers(M); return M
def lod1():
    """same feathers, fewer cross sections; the small coverts are left to the map"""
    M=Mesh(); body(M,np.r_[np.linspace(0,5,8),np.linspace(5.9,17,13)],18); billmesh(M,7,7,3); eyes(M,8,3,False,False); legs(M,5,4,4,4,trousers=(7,5)); f2=dict(nl=2,na=2); f3=dict(nl=2,na=3)
    for s in 'LR': flight(M,s,1); humeral(M,s,f3); coverts(M,s,('gsc','msc','pc'),o=dict(nl=2,na=2,nlmax=2,namax=2)); under(M,s,f2); scapulars(M,s,f3); arm(M,s,10,3)
    tail(M,dict(nl=3,na=3)); tailcoverts(M,f2); hackles(M,nl=1); bristles(M,nl=1); tibia(M,((.10,6,4.4),(.36,6,4.2)),nl=1); shoulder(M,nl=1,na=2); mantle(M,MANTLE_ROWS[1:],1,2); return M
MANTLE=(.26,.74,8.2,13.0)                   # piece of the body map that dresses the wings of the far levels
def fan(M,cols,rows,name,box=MANTLE,n=None):
    """closed sheet through neighbouring feathers: cols = [(base, tip, weights, side offset at the tip)], upper and lower face"""
    B=np.array([c[0] for c in cols]); T=np.array([c[1] for c in cols]); r=np.asarray(rows,float); P=B[None]+(T-B)[None]*r[:,None,None]; N=grid_normals(P); N*=np.sign((N@(NX if n is None else n)).mean()); W=np.tile(np.array([c[2] for c in cols]),(len(r),1)); U,V=np.meshgrid(np.linspace(0,1,len(cols)),r); tu,tv=boxuv(box,U,V); uv=np.stack([tu,tv],-1); F=grid(len(r),len(cols)); M.add(P,F,N,uv,W,name); M.add(P,F,-N,uv,W,name+' under')
def farwing(M,s,cols,rows,fingers,ts,root=2,cut=None):
    """cols: feather numbers, secondaries negative (-10 = S10 .. -1 = S1), primaries 1..10; fingers stay single feathers.
    root: sheets between the innermost feather and the body; cut=(primary, share of its length): the sheet runs on under the fingers"""
    sg=1 if s=='L' else -1; m=np.array([sg,1,1.]); C=[]
    for c in cols+((cut[0],) if cut else ()):
        b,a,L=PF[c-1] if c>0 else SF[-c-1]; w=wP(P_D[c-1],s) if c>0 else wS(S_D[-c-1],s); z=.12; B0=wp(b[0],b[1],z)*m; d=(LX*np.cos(np.radians(a))-AX*np.sin(np.radians(a))-NX*.05)*m
        if c==-10:
            q=(LX*np.cos(np.radians(116))-AX*np.sin(np.radians(116))-NX*.05)*m
            C.append((B0-LX*sg*5.4,B0-LX*sg*5.4+q*9.4,W(Body=.6,Chest=.4)))          # stays with the flank and closes the gap
            if root>1: C.append((B0-LX*sg*3.0,B0-LX*sg*3.0+q*10.8,w))
        C.append((B0,B0+unit(d)*L*(cut[1] if cut and c==cut[0] else .985),w))
    fan(M,C,rows,'wing')
    for i,(p,k,sc) in enumerate(fingers): b,a,L=PF[p-1]; d=(LX*np.cos(np.radians(a))-AX*np.sin(np.radians(a)))*m; ld=(LX*np.sin(np.radians(a))+AX*np.cos(np.radians(a)))*m; feather(M,k,wp(b[0],b[1],.10-.01*i)*m,d-NX*.02,NX,L,wP(P_D[p-1],s),na=2,scale=sc,sweep=.05,arch=.012,roll=4,camber=.0,lead=ld,name='finger',ts=ts,box=(lerp(MANTLE[0],MANTLE[1],i/len(fingers)),lerp(MANTLE[0],MANTLE[1],(i+1)/len(fingers)),MANTLE[2],MANTLE[3]))
def fartail(M,idx,rows):
    C=[]; b0=J[IDX['Tail']]+TD*.9
    for i in idx:
        k=abs(i)-1; sg=np.sign(i); a=np.radians(T_A[k]); d=unit(TD*np.cos(a)+LX*np.sin(a)*sg); x=k/5; w=np.zeros(43); w[IDX['Tail']]=1-x; w[IDX['TailFan_L' if sg>0 else 'TailFan_R']]=x; b=b0+LX*sg*(.08+.16*k)+TN*(.42-.10*k); e=LX*sg*(1.7 if k==5 else 0); C.append((b+e*.35,b+d*T_L[k]*(.985 if k<5 else .93)+e,w))
    fan(M,C,rows,'tail',n=TN)
def farlegs(M,m,segs,toes,shin):
    for s,sg in (('L',1),('R',-1)):
        b=lambda n:J[IDX[n+'_'+s]]; w1=lambda n:W(**{n+'_'+s:1}); K,A,T0=b('Shin'),b('Tarsus'),b('Toes'); ax=unit(A-K); up=np.array([0,.85,.5]); t=np.asarray(shin,float); r=np.interp(t,[-.25,-.05,.15,.3,.5,.72,.9,1.0],[.4,1.25,1.8,2.0,1.80,1.30,.85,.50]); Wt=np.array([w1('Shin')*smooth(-.35,.25,x)+w1('Thigh')*(1-smooth(-.35,.25,x)) for x in t]); C=K+(A-K)*t[:,None]+np.array([0,-.35,0]); n0=len(M.V); tube(M,C,r*.9,r*1.15,up,m+1,'body',Wt,uvu=(.05,.30),name='trousers')
        k=np.array(M.UV[-1]); y=np.linspace(9.5,12.5,len(t)).repeat(m+2); tu,tv=atlas.uv('body',np.tile(np.linspace(.06,.28,m+2),len(t)),np.interp(y,np.arange(len(VS)),VS)); M.UV[-1]=np.stack([tu,tv],-1)
        q=np.linspace(0,1,segs+1); C=A+(T0-A)*q[:,None]; Wt=np.array([w1('Tarsus') if x<1 else w1('Tarsus')*.5+w1('Toes')*.5 for x in q]); tube(M,C,np.full(len(q),.36),np.full(len(q),.40),(0,1,.4),m,'body',Wt,name='shank'); uvq=np.full((len(M.V[-1]),2),0.); tu,tv=atlas.uv('tarsus',.25,.5); uvq[:]=tu,tv; M.UV[-1]=uvq
        for ang,L,wd,bn in toes:
            g=np.radians(ang*sg); dr=np.array([np.sin(g),np.cos(g),0]); o=np.array([T0[0],T0[1],0])+dr*-.3; sd=np.cross(np.array([0,0,1.]),dr); P=np.array([o+sd*wd*.5+[0,0,.75],o-sd*wd*.5+[0,0,.75],o+dr*L+[0,0,.12]]); wt=w1(bn)
            for nz in (1,-1): M.add(P,np.array([[0,1,2]]),np.tile([0,0,nz],(3,1)),np.tile(uvq[0],(3,1)),wt,'toe')
def farbill(M,nq,st):
    a=np.asarray(st,float); q=np.linspace(0,2*np.pi,nq+1); Q,A=np.meshgrid(q,a); top,bot=CUL(A),GON(np.minimum(A,6.6)); h=(top+bot)/2+(top-bot)/2*np.sin(Q); p=bill(A,h); P=np.stack([UW(A)*np.cos(Q),p[...,0],p[...,1]],-1); P[-1]=P[-1].mean(0); N=np.stack([np.cos(Q),BH[0]*np.sin(Q)+.12,BH[1]*np.sin(Q)],-1); tu,tv=atlas.uv('billU',.12+.48*(np.abs((Q/np.pi)-1)),.12+.76*(A+1.6)/8.9); M.add(P,grid(len(a),nq+1),N,np.stack([tu,tv],-1),W(Head=1),'bill')
def lod2():
    """opaque: every outline is geometry, nothing relies on thin alpha at small mip levels"""
    M=Mesh(); body(M,np.array([0,1.4,3.0,4.6,6.4,8.2,10.0,12.0,14.0,15.6,17.0]),10); farbill(M,5,(-.6,2.6,5.2,7.1)); farlegs(M,3,1,((-26,4.6,.9,'Toes'),(3,5.6,.9,'Toes'),(30,4.7,.9,'Toes'),(180,3.6,.9,'Hallux')),(-.22,.2,.6,1.0))
    for s in 'LR': farwing(M,s,(-10,-8,-6,-4,-2,-1,1,2,3,4,5),(.0,.5,1.),((6,'P6',1.),(7,'P7',1.),(8,'P8',1.),(9,'P9',1.),(10,'P9',.8)),(.0,.45,.84,1.0)); arm(M,s,9,2); sheetscap(M,s)
    fartail(M,(-6,-4,-2,1,3,5,6) if False else (-6,-4,-2,2,4,6),(.0,.5,1.)); hackles(M,((3.0,3,40,4.6),(4.6,4,52,5.2),(6.2,3,46,5.0)),nl=1); return M
def sheetscap(M,s,n=2):
    sg=1 if s=='L' else -1; m=np.array([sg,1,1.]); w=W(**{'Scapular_'+s:1})
    for x,y,z,L,k in ((2.4,1.0,.95,13.0,'scap1'),(-.1,1.2,1.0,13.0,'scap2'))[:n]: feather(M,k,wp(x,y,z)*m,(-AX+LX*-.06)*m+NX*.02,NX,L,w,two=True,na=2,scale=1.25,arch=.05,camber=0,lead=(AX*.05+LX)*m,name='scapular',ts=(0,.45,1.0),box=(.3,.5,8.6,11.6))
def lod3():
    """still a raven as a dark shape: wedge tail, fingers, heavy bill"""
    M=Mesh(); body3(M); farbill(M,3,(-.4,4.4,7.1))
    for s,sg in (('L',1),('R',-1)): farwing(M,s,(-10,-5,-1,3,6),(.0,1.),((7,'P7',1.25),(8,'P8',1.3),(9,'P9',1.35)),(.45,1.),1,(9,.56)); arm3(M,s)
    fartail(M,(-6,-2,2,6),(.0,1.)); farlegs3(M); return M
def arm3(M,s):
    m=np.array([1 if s=='L' else -1,1,1.]); H=lambda **k:W(**{(a if a=='Chest' else a+'_'+s):x for a,x in k.items()}); P=np.array([wp(-1.2,2.6,.5),wp(8.5,2.7,.6),wp(17.6,2.1,.3),wp(17.4,.2,.12),wp(6.2,-6.2,.2),wp(-1.0,-8.,.3)])*m; w=np.array([H(Chest=1),H(Humerus=.5,Forearm=.5),H(Forearm=.5,Hand=.5),H(Forearm=1),H(Forearm=1),H(Chest=1)]); q=np.array([[0,1,4,5],[1,2,3,4]]); tu,tv=boxuv(MANTLE,np.array([0,.35,.7,.7,.35,0]),np.array([0,0,0,.4,.4,.4])); uv=np.stack([tu,tv],-1)
    for sg in (1,-1): M.add(P,q,np.tile(NX*sg,(6,1)),uv,w,'arm')
def body3(M):
    rows=[0.,2.2,5.0,8.2,12.0,17.0]; n0=len(M.V); body(M,np.array(rows),6)
    for l in (M.V,M.N,M.UV,M.W,M.T,M.part): del l[n0+1:]
    P=M.V[-1].reshape(len(rows),-1,3); P[0]=[0,*bill(.4,.2)]; P[-1]=P[-1].mean(0); V=M.V[-1]=P.reshape(-1,3); T=M.T[-1]-M.part[-1][1]; T=T[np.linalg.norm(np.cross(V[T[:,1]]-V[T[:,0]],V[T[:,2]]-V[T[:,0]]),axis=1)>1e-9]; M.T[-1]=T+M.part[-1][1]; M.part[-1]=M.part[-1][:3]+(len(T),)      # both ends run into one point
    M.n=sum(len(v) for v in M.V)
def farlegs3(M):
    for s,sg in (('L',1),('R',-1)):
        b=lambda n:J[IDX[n+'_'+s]]; w1=lambda n:W(**{n+'_'+s:1}); K,A,T0=b('Shin'),b('Tarsus'),b('Toes'); C=np.array([K+(A-K)*.05,A,T0*[1,1,0]+[0,.4,.2]]); r=np.array([1.9,.62,.42]); tube(M,C,r,r,(0,1,.4),3,'body',np.array([w1('Shin'),w1('Shin')*.5+w1('Tarsus')*.5,w1('Toes')]),name='leg'); tu,tv=atlas.uv('body',.12,np.interp(11.,np.arange(len(VS)),VS)); M.UV[-1]=np.full((len(M.V[-1]),2),0.)+[tu,tv]; g=T0*[1,1,0]; P=np.array([g+[-1.9*sg,3.0,.15],g+[1.9*sg,2.7,.15],g+[0,-3.4,.15]])
        M.add(P,np.array([[0,1,2]]),np.tile([0,0,1.],(3,1)),np.full((3,2),0.)+[tu,tv],w1('Toes'),'foot')
def prune(W,n):
    """keep the n strongest bones of a vertex"""
    k=np.argsort(-W,1)[:,n:]; W=W.copy(); np.put_along_axis(W,k,0,1); return W/W.sum(1,keepdims=True)
BONES=(4,4,3,2); MAKE=(lod0,lod1,lod2,lod3)
def save(n,M):
    D=M.done(); c={}; D['W']=prune(D['W'],BONES[int(n[3])])
    if n[3]<'3': import shade; D['N']=shade.soften(D)              # calls lod0() again for the outline of the resting bird
    for p,_,_,t in D['part']: c[p]=c.get(p,0)+t
    np.savez(n,**{k:v for k,v in D.items() if k!='part'},part=np.array([(p,str(a),str(b),str(t)) for p,a,b,t in D['part']])); print(n,'verts',len(D['V']),'tris',len(D['T'])); return D,c
PCOL={'primary':(.05,.08,.35),'secondary':(.35,.06,.05),'covert':(.05,.30,.07),'under covert':(.30,.28,.03),'axillary':(.30,.05,.30),'scapular':(.04,.32,.34),'arm':(.9,.45,.05),'rectrix':(.35,.15,.15),'tail covert':(.15,.15,.40),'hackle':(.4,.3,.5),'tibia':(.3,.4,.2),'shoulder':(.8,.8,.2),'flank':(.7,.2,.6)}
def part_colours(D):
    C=np.full((len(D['V']),3),.25); T=D['T']; k=0
    for n,_,_,t in D['part']:
        c=PCOL.get(n.replace(' under','') if n!='under covert' else n)
        if c: C[T[k:k+t].ravel()]=c
        k+=t
    return C
def posed(D,P): G,Q=P.fk(); V,N=skin(D['V'],D['N'],D['W'],G,Q); return dict(V=to_blender(V),N=to_blender(N)*100,T=D['T'],UV=D['UV'],C=part_colours(D))
if __name__=='__main__':
    for i,f in enumerate(MAKE):
        if len(sys.argv)>1 and str(i) not in sys.argv[1:]: continue
        D,c=save(f'lod{i}.npz',f()); print(c)
        for n,P in (('stand',stand()),('open',Pose())): np.savez(f'p_{n}.npz' if i==0 else f'p{i}_{n}.npz',**posed(D,P))
