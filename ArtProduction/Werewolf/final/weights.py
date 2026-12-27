# Skin weights by heat flow over the surface (own solver), at most 4 bones per point. weights.py -> data/skin.npz (names, body I/W, eyes)
import os,sys,time,numpy as np, scipy.sparse as sp, scipy.sparse.linalg as sl
from scipy.spatial import cKDTree
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
from rigdef import build; from groom import ss,un; import body as B_, head as H_; from skel import FN,TS
def segd(P,a,b): d=b-a; u=np.clip(((P-a)@d)/(d@d),0,1); return np.linalg.norm(P-a-u[:,None]*d,axis=1),u
def cot(v,t):
    n=len(v); R=[];C=[];W=[]; M=np.zeros(n)
    for k in range(3): i,j,o=t[:,k],t[:,(k+1)%3],t[:,(k+2)%3]; a,b=v[i]-v[o],v[j]-v[o]; cr=np.linalg.norm(np.cross(a,b),axis=1); c=np.clip((a*b).sum(1)/np.maximum(cr,1e-12),.02,6.)*.5; R+=[i,j];C+=[j,i];W+=[c,c]; np.add.at(M,i,cr/6)
    A=sp.coo_matrix((np.concatenate(W),(np.concatenate(R),np.concatenate(C))),(n,n)).tocsr(); return sp.diags(np.asarray(A.sum(1)).ravel())-A,np.maximum(M,1e-9)
def main(cheat=5.0):
    t0=time.time(); g=np.load(HERE+'data/body3.npz'); v=g['vr'].astype(float); v_=g['v'].astype(float); T=g['tri'][:,:,0].astype(int); part=g['tpart'].astype(str); lab=g['tlabel'].astype(str); BN=build(); nm=[b[0] for b in BN]; ix={n:i for i,n in enumerate(nm)}; hd=np.array([b[2] for b in BN]); tl=np.array([b[3] for b in BN]); n=len(v); W=np.zeros((n,len(nm)))
    fg=('Thumb','Index','Middle','Ring','Pinky'); al={}
    for s in 'RL':
        a=lambda *x:[y+'_'+s for y in x]; f1=[f+'_01_'+s for f in fg]
        al['arm'+s]=a('UpperArm','Forearm','Clavicle','Hand')+['Spine_03','Spine_02']; al['dorsum'+s]=al['palm'+s]=a('Hand','Forearm')+f1
        for k,f in enumerate(fg): al[f'finger{k}{s}']=a('Hand')+[f'{f}_0{i}_{s}' for i in(1,2,3)]
        al['thigh'+s]=a('Thigh','Calf')+['Pelvis','Spine_01']; al['shank'+s]=a('Calf','Thigh','Hock'); al['meta'+s]=a('Hock','Calf','Paw'); al['foot'+s]=al['sole'+s]=a('Paw','Hock','Toe_1','Toe_2','Toe_3','Toe_4'); al['earin'+s]=al['earout'+s]=a('Ear_01','Ear_02')+['Head']
    al['tail']=['Tail_%02d'%k for k in range(1,7)]+['Pelvis']; al['back']=al['front']=['Pelvis','Spine_01','Spine_02','Spine_03','Neck_01','Neck_02','Clavicle_R','Clavicle_L','UpperArm_R','UpperArm_L','Thigh_R','Thigh_L','Tail_01']; al['head']=['Head','Jaw','Neck_02','Neck_01','Ear_01_R','Ear_01_L']; al['mouthU']=['Head']; al['mouthD']=['Jaw']; al['lidR']=al['lidL']=['Head']; al['mouth']=['Head','Jaw']
    sk=np.isin(part,['skin','lid']); use=np.unique(T[sk]); mp=np.full(n,-1); mp[use]=np.arange(len(use)); P=v[use]; t=mp[T[sk]]; L,M=cot(P,t); un_=np.unique(lab[sk]); miss=[x for x in un_ if x not in al]; 
    if miss: print('labels without bones',miss)
    D=np.full((len(use),len(nm)),9.); per={}
    for x in un_:
        if x not in al: continue
        q=np.unique(t[lab[sk]==x])
        for b in al[x]: i=ix[b]; d,_=segd(P[q],hd[i],tl[i]); D[q,i]=np.minimum(D[q,i],d)
    # the head reaches back over the skull, the jaw starts at its hinge; a wide chest should not hang on the collar bones
    for b,f in(('Clavicle_R',1.25),('Clavicle_L',1.25),('Neck_02',1.05)): D[:,ix[b]]*=f
    near=D.argmin(1); d=np.maximum(D.min(1),.004); Hh=cheat*M/d**2; A=(L+sp.diags(Hh)).tocsc(); lu=sl.splu(A); R=np.zeros((len(use),len(nm)))
    for b in np.unique(near): R[:,b]=lu.solve(Hh*(near==b))
    R=np.clip(R,0,1); R/=R.sum(1,keepdims=True); W[use]=R; print('heat solved %.1fs'%(time.time()-t0),'bones used',len(np.unique(near)))
    x_=lambda b:W[:,ix[b]]
    for s in 'RL':            # twist bones
        for b,tw,f in(('Forearm','Forearm_Twist',lambda u:ss(.12,.95,u)),('UpperArm','UpperArm_Twist',lambda u:ss(.62,.02,u)),('Thigh','Thigh_Twist',lambda u:ss(.62,.02,u))): i,j=ix[b+'_'+s],ix[tw+'_'+s]; _,u=segd(v,hd[i],tl[i]); k=f(u); W[:,j]=W[:,i]*k; W[:,i]*=1-k
    # breathing ribs
    N=g['n'].astype(float); f=.62*ss(1.24,1.42,v[:,2])*ss(1.80,1.62,v[:,2])*ss(-.45,.35,N[:,1])*ss(.40,.30,np.abs(v[:,0])); sel=[ix[b] for b in('Spine_01','Spine_02','Spine_03')]; s_=W[:,sel].sum(1); W[:,ix['Breath']]+=s_*f; W[:,sel]*=(1-f)[:,None]
    # face: brow and upper lip follow small bones, eyelids turn about the eyeball
    h=B_.w2h(v*np.array((1,1,1.))); inm=np.zeros(n,bool); inm[np.unique(T[np.char.startswith(lab,'mouth')])]=True
    for sg,s in((1,'R'),(-1,'L')):
        q=h*np.array((sg,1,1.)); hw=W[:,ix['Head']].copy(); b=np.exp(-(((q-np.array((.044,.128,.088)))/np.array((.030,.036,.020)))**2).sum(1))*.95*(q[:,0]>.004); lp=np.full(n,9.); C=H_.LIPU
        for a_,b_ in zip(C[:-1],C[1:]): lp=np.minimum(lp,segd(q,a_,b_)[0])
        up=ss(.052,.006,lp)*ss(.075,.12,q[:,1])*ss(.325,.295,q[:,1])*ss(-.004,.012,q[:,0])*np.where(inm,ss(.022,.008,lp),1); m=hw*np.clip(b,0,1); W[:,ix['Brow_'+s]]+=m; W[:,ix['Head']]-=m; m=W[:,ix['Head']]*np.clip(up,0,1); W[:,ix['LipUp_'+s]]+=m; W[:,ix['Head']]-=m
        dl=g['key_blink_'+s].astype(float); k=np.nonzero(np.linalg.norm(dl,axis=1)>1e-6)[0]; e=ix['LidUp_'+s]; c=hd[e]; ax=BN[e][4]; ax=ax/np.linalg.norm(ax); pr=lambda z:z-(z@ax)[:,None]*ax; a0,a1=pr(v_[k]-c),pr(v_[k]+dl[k]-c); ph=np.degrees(np.arctan2((np.cross(a0,a1)*ax).sum(1),(a0*a1).sum(1))); rr=np.linalg.norm(a0,axis=1)>.75*np.linalg.norm(v_[k]-c,axis=1); mu,ml=np.percentile(ph[rr],99),-np.percentile(ph[rr],1); print('eye',s,'closing turn: upper %.1f lower %.1f degrees'%(mu,ml)); W[k]*=(1-np.clip(np.where(ph>0,ph/38.,-ph/12.),0,1))[:,None]; W[k,e]+=np.clip(ph/38.,0,1); W[k,ix['LidLow_'+s]]+=np.clip(-ph/12.,0,1)
    # hard parts
    from surf import vnorm
    import scipy.sparse.csgraph as cg; E=np.concatenate([T[:,[0,1]],T[:,[1,2]]]); _,cl=cg.connected_components(sp.coo_matrix((np.ones(len(E)),(E[:,0],E[:,1])),(n,n)),False)
    ft={}; 
    for s,sg in(('R',1),('L',-1)):
        for k,f in enumerate(fg): ft[f+'_03_'+s]=np.asarray(FN[k][0])[-1]*[sg,1,1]
        for k in range(4): ft['Toe_%d_'%(k+1)+s]=np.asarray(TS[k][0])[-1]*[sg,1,1]
    fk=list(ft); fp=cKDTree(np.array([ft[k] for k in fk])); cnt={}
    for p in('claw','tooth','tongue','drool'):
        for c in np.unique(cl[T[part==p]]):
            q=np.nonzero(cl==c)[0]; W[q]=0
            if p=='claw': b=fk[fp.query(v[q].mean(0))[1]]; W[q,ix[b]]=1; cnt[b]=cnt.get(b,0)+1
            elif p=='tooth': b=g['tbone'].astype(str)[np.isin(T[:,0],q)][0]; W[q,ix[b]]=1; cnt['tooth '+b]=cnt.get('tooth '+b,0)+1
            elif p=='tongue':
                dd=np.stack([segd(v[q],hd[ix['Tongue_%02d'%k]],tl[ix['Tongue_%02d'%k]])[0] for k in(1,2,3)],1); w=1/(dd+.004)**3; w/=w.sum(1,keepdims=True)
                for k in range(3): W[q,ix['Tongue_%02d'%(k+1)]]=w[:,k]
                y=B_.w2h(v[q])[:,1]; r=ss(.105,.075,y); W[q]*=(1-r)[:,None]; W[q,ix['Jaw']]+=r
            else:
                j=H_.jawi(B_.w2h(v[q])); hh=B_.w2h(v[q]); hi=np.isin(g['tbone'].astype(str)[np.isin(T[:,0],q)],['Jaw']).any(); z=hh[:,2]; u=(z-z.min())/max(np.ptp(z),1e-6)
                if hi: W[q,ix['Jaw']]=1
                else: W[q,ix['Head']]=u; W[q,ix['Jaw']]=1-u
    print('hard parts',cnt); W=np.clip(W,0,None); I=np.argsort(-W,1)[:,:4]; w=np.take_along_axis(W,I,1); lost=1-w.sum(1)/np.maximum(W.sum(1),1e-9); w/=np.maximum(w.sum(1,keepdims=True),1e-9); w=np.where(w<.004,0,w); w/=w.sum(1,keepdims=True); print('dropped by the limit of four: mean %.4f max %.3f'%(lost.mean(),lost.max()),'unweighted',(W.sum(1)<.5).sum(),'influences',np.bincount((w>0).sum(1)).tolist())
    e=np.load(HERE+'data/eyes2.npz'); ei=np.where(e['side']>0,ix['Eye_R'],ix['Eye_L']); np.savez(HERE+'data/skin.npz',names=np.array(nm),I=I.astype(np.int16),W=w.astype(np.float32),eye=ei.astype(np.int16)); print('per bone vertices',{nm[i]:int((W[:,i]>.3).sum()) for i in range(len(nm)) if (W[:,i]>.3).sum()<12}); print('%.1fs'%(time.time()-t0))
if __name__=='__main__': main()
