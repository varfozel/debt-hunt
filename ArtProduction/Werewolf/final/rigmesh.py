# body and eyes in final space for the rig file
import numpy as np,os,sys
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE]
from fin import fin
g=np.load(HERE+'data/body3.npz'); k=np.load(HERE+'data/skin.npz'); e=np.load(HERE+'data/eyes2.npz'); ei=k['eye'].astype(np.int16); w=np.zeros((len(ei),4),np.float32); w[:,0]=1
np.savez(HERE+'data/rigmesh.npz',v=fin(g['v']),t=g['tri'][:,:,0],I=k['I'],W=k['W'],ev=fin(e['v']),et=e['tri'],eI=np.c_[ei,ei,ei,ei],eW=w)
