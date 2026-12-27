"""prints the loose pieces of props"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import sys, os, re
sys.path[:0]=[(DH_WORK + "/work/split")]
import plain, numpy as np, split
D=(DH_PROJECT + "/Assets/Art/Production/Atlas/")
for f in sys.argv[1:]:
    for name,g in split.read(D+f)[0].items():
        print("==",f,name,g.n,"polys",g.v.min(0).round(3),g.v.max(0).round(3))
        rows=[]
        for p in np.unique(g.piece):
            c=g.v[g.idx[g.piece[g.poly]==p]]; rows.append((c.min(0),c.max(0),int((g.piece==p).sum())))
        rows.sort(key=lambda r:-np.prod(r[1]-r[0]+.01))
        for lo,hi,n in rows[:46]: print("  ",lo.round(3),hi.round(3),n)
