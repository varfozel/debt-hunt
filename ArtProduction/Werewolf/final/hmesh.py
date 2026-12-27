# Mesh of the head sculpt (runs in Blender's python, which has openvdb): hmesh.py VOXEL_MM out.npz
import sys,time,os,numpy as np; HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
import head2; t=time.time(); S=head2.sculpt(); v,f,_=S.mesh(float(sys.argv[1])/1000,lo=(-.17,-.16,-.27),hi=(.17,.34,.17)); np.savez(HERE+'data/'+sys.argv[2],v=v,f=f); print('%.1fs'%(time.time()-t))
