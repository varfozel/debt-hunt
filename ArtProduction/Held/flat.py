"""where is there room for writing: the largest flat rectangles on each side of a thing. flat.py NAME..."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import sys,os,numpy as np; H=(DH_WORK + '/wolf-pc/'); sys.path[:0]=[H+'held/src',H+'final',H+'apex']; os.chdir(H+'held/src')
import dh_unity as U; A=(DH_PROJECT + '/Assets/Art/Production/')
def best(ok):
    h=np.zeros(ok.shape[1],int); top=(0,)
    for r in range(ok.shape[0]):
        h=np.where(ok[r],h+1,0); st=[]
        for c in range(len(h)+1):
            v=h[c] if c<len(h) else 0
            while st and h[st[-1]]>=v:
                q=h[st.pop()]; l=st[-1]+1 if st else 0; a=q*(c-l)
                if a>top[0]: top=(a,r-q+1,r+1,l,c)
            st.append(c)
    return top
for n in sys.argv[1:]:
    m=U.unity_mesh(A+'Atlas/%s/%s_V01.fbx'%(n,n)); T=m['v'][m['vi'][m['t']]]; lo,hi=T.reshape(-1,3).min(0),T.reshape(-1,3).max(0); mid=(lo+hi)/2; half=(hi-lo)/2; print(n,'box',(hi-lo).round(3).tolist())
    fn=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); fn/=np.maximum(np.linalg.norm(fn,axis=1,keepdims=True),1e-12); g=.002
    for ax,sg,u,v,name in((2,1,0,1,'+z'),(2,-1,0,1,'-z'),(0,1,2,1,'+x'),(0,-1,2,1,'-x'),(1,1,0,2,'+y')):
        nu,nv=int((hi-lo)[u]/g)+1,int((hi-lo)[v]/g)+1; D=np.full((nv,nu),-9.); Nn=np.zeros((nv,nu)); gu,gv=np.meshgrid(lo[u]+np.arange(nu)*g,lo[v]+np.arange(nv)*g)
        for t,f in zip(T,fn):
            if f[ax]*sg<=.05: continue
            a,b,c=t[:,[u,v]]; d=(b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
            if abs(d)<1e-12: continue
            i0,i1=[int(np.clip((q-lo[u])/g,0,nu-1)) for q in(t[:,u].min(),t[:,u].max())]; j0,j1=[int(np.clip((q-lo[v])/g,0,nv-1)) for q in(t[:,v].min(),t[:,v].max())]; X,Y=gu[j0:j1+2,i0:i1+2],gv[j0:j1+2,i0:i1+2]; w1=((X-a[0])*(c[1]-a[1])-(Y-a[1])*(c[0]-a[0]))/d; w2=((b[0]-a[0])*(Y-a[1])-(b[1]-a[1])*(X-a[0]))/d; q=(w1>=-1e-6)&(w2>=-1e-6)&(w1+w2<=1+1e-6); z=sg*(t[0,ax]+w1*(t[1,ax]-t[0,ax])+w2*(t[2,ax]-t[0,ax])); S=D[j0:j1+2,i0:i1+2]; k=q&(z>S); S[k]=z[k]; Nn[j0:j1+2,i0:i1+2][k]=f[ax]*sg
        out=[]
        for lev in np.unique(np.round(D[(Nn>.97)],3)):
            ok=(np.abs(D-lev)<.0016)&(Nn>.97)
            if ok.sum()*g*g<.0012: continue
            a=best(ok)
            if a[0]*g*g>.0012: _,r0,r1,c0,c1=a; cu,cv=lo[u]+(c0+c1)/2*g,lo[v]+(r0+r1)/2*g; out.append((a[0]*g*g,'depth %.3f  %.3f wide x %.3f high, middle at %s %.2f, %s %.2f of the box'%(lev,(c1-c0)*g,(r1-r0)*g,'xyz'[u],(cu-mid[u])/half[u],'xyz'[v],(cv-mid[v])/half[v])))
        for a in sorted(out,reverse=True)[:4]: print('  ',name,a[1])
