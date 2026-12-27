"""matt.py ID PART LESS [out=..]: one garment less smooth in the finished mask of the project (Debtor_N_Body_Mask.png, smoothness in alpha). matt.py d3 jacket .1 took the look of wet
plastic from the yellow coat in the light of the torch. Run once on a mask fresh from make.py and occl.py: it subtracts every time it runs."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import sys; import numpy as np,cv2
i,part,less=sys.argv[1],sys.argv[2],float(sys.argv[3]); A=dict(a.split('=') for a in sys.argv[4:] if '=' in a); n='Collector' if i=='col' else 'Debtor_'+i[1]
f=A.get('src',f'{DH_PROJECT}/Assets/Art/Production/People/Source/{n}_Body_Mask.png'); im=cv2.imread(f,-1); H,W=im.shape[:2]; z=np.load(f'{DH_WORK}/people/data/{i}_game.npz'); names=[str(x) for x in z['names']]; m=np.zeros((H,W),np.uint8)
for l in '012':
    P=z['UV'+l][z['F'+l][z['G'+l]==names.index(part)]]*[W,H]; P[...,1]=H-P[...,1]
    for t in P: cv2.fillConvexPoly(m,np.round(t).astype(np.int32),255)
m=cv2.dilate(m,np.ones((9,9),np.uint8))>0; o=im.copy(); o[...,3]=np.where(m,np.clip(im[...,3].astype(float)-less*255,0,255),im[...,3]).round().astype(np.uint8)
cv2.imwrite(A['out'],o); d=(o.astype(int)-im); print(n,part,'smoothness in the middle',round(float(np.median(im[...,3][m]))/255,3),'->',round(float(np.median(o[...,3][m]))/255,3),'; share of the sheet',round(float(m.mean()),3),'; other channels changed by',int(np.abs(d[...,:3]).max()),'; outside of the part',int(np.abs(d[~m]).max()))
