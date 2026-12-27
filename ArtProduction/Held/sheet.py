"""one small picture: before | after, one line for each thing"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import cv2,numpy as np; H=(DH_WORK + '/wolf-pc/held/'); R=[]
for n in('DH_FUEL_CANISTER','DH_DEFIBRILLATOR','DH_LOOT_MILITARY_CASE','DH_LOOT_OLD_TOOLS'):
    a=cv2.imdecode(np.fromfile(H+'h_%s.jpg'%n,np.uint8),1); h=a.shape[0]//2; R.append(np.hstack([a[:h],a[h:]]))
im=np.vstack(R); im=cv2.resize(im,None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA); cv2.imencode('.jpg',im,[1,88])[1].tofile(H+'held_before_after.jpg'); print(im.shape)
