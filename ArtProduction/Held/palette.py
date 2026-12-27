import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,json,numpy as np,cv2; sys.path[:0]=[(DH_WORK + '/wolf-pc/held/src')]; cv2.setNumThreads(2)
M=json.load(open((DH_WORK + '/wolf-pc/held/maps.json'))); rd=lambda p:cv2.cvtColor(cv2.imdecode(np.fromfile(p,np.uint8),-1),cv2.COLOR_BGRA2RGBA)
for n,m in M.items():
    c=rd(m['_BaseMap']); s=rd(m['_MetallicGlossMap']); k=c[...,3]>128; k&=c[...,:3].sum(2)>9; X=np.c_[c[k][:,:3],s[k][:,0]*.5,s[k][:,3]*.6].astype(np.float32); rng=np.random.default_rng(1); X=X[rng.choice(len(X),60000)]
    _,l,C=cv2.kmeans(X,16,None,(3,30,.5),2,cv2.KMEANS_PP_CENTERS); h=np.bincount(l.ravel(),minlength=16)/len(X); print(n,c.shape[0],'inside %.0f %%'%(100*k.mean())); [print('   %4.1f%%'%(100*h[i]),'rgb',C[i,:3].round().astype(int).tolist(),'metal %.2f smooth %.2f'%(C[i,3]*2/255,C[i,4]/.6/255)) for i in np.argsort(-h)]
