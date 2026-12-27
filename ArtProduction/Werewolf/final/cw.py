# python side of furc.cpp
import os,ctypes as ct,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; L=ct.CDLL(HERE+'furc.dll'); f4=np.float32; P_=lambda a:a.ctypes.data_as(ct.c_void_p); F_=lambda a:np.ascontiguousarray(a,f4); fl=ct.c_float
L.tree.restype=ct.c_void_p
def raster(uv,att,W,H):          # uv (T,3,2) in pixels, att (T,3,k) -> (H,W,k), id
    uv=F_(uv); att=F_(att); k=att.shape[2]; o=np.zeros((H,W,k),f4); i=np.full((H,W),-1,np.int32); L.raster(len(uv),P_(uv),P_(att),k,W,H,P_(o),P_(i)); return o,i
def flood(i): H,W=i.shape; a=np.ascontiguousarray(i,np.int32).copy(); L.flood(W,H,P_(a)); return a
def lic(P,scale,grid,lo,h,sc,ln,skew,steps=28):
    P=F_(P); s=F_(np.broadcast_to(scale,len(P))); g=F_(grid); n=np.array(g.shape[:3],np.int32); lo=F_(lo); sc,ln,skew=F_(sc),F_(ln),F_(skew); o=np.empty((len(P),len(sc)),f4); L.lic(len(P),P_(P),P_(s),P_(g),P_(n),P_(lo),fl(h),len(sc),P_(sc),P_(ln),P_(skew),steps,P_(o)); return o
def noise(P,fr,off=0.,oct=1): P=F_(P); o=np.empty(len(P),f4); L.noise3(len(P),P_(P),fl(fr),fl(off),oct,P_(o)); return o
class Tree:
    def __init__(s,tv): s.v=F_(tv).reshape(-1,9); s.t=ct.c_void_p(L.tree(len(s.v),P_(s.v)))
    def rays(s,O,D,tmin=1e-4,tmax=9.): O,D=F_(O),F_(D); t=np.empty(len(O),f4); h=np.empty(len(O),np.int32); L.rays(s.t,len(O),P_(O),P_(D),fl(tmin),fl(tmax),P_(t),P_(h)); return t,h
    def __del__(s): L.tree_free(s.t)
