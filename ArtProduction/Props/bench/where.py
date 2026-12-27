"""names and places (in the space of the root) of what stands in a prefab, near a point"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import re,sys,numpy as np,glob
D=(DH_PROJECT + "/"); f,x,z,r=sys.argv[1],*map(float,sys.argv[2:5])
t=open(D+f,encoding="utf-8").read().replace("\r\n","\n"); docs=re.split(r"^--- !u!(\d+) &(-?\d+)( stripped)?\n",t,flags=re.M)
go,tr,inst={}, {}, {}
num=lambda s,k:[float(v.split(":")[1]) for v in re.search(k+r": \{(.*?)\}",s)[1].split(",")]
for i in range(1,len(docs),4):
    c,i_,st,b=docs[i:i+4]
    if c=="1" and not st: go[i_]=(re.search("m_Name: (.*)",b)[1],"m_IsActive: 1" in b)
    if c=="4" and not st: tr[i_]=(re.search(r"m_GameObject: \{fileID: (-?\d+)",b)[1],re.search(r"m_Father: \{fileID: (-?\d+)",b)[1],num(b,"m_LocalPosition"),num(b,"m_LocalRotation"),num(b,"m_LocalScale"))
    if c=="1001":
        m=dict(re.findall(r"propertyPath: (\S+)\n\s+value: (.*)",b)); inst[i_]=(m.get("m_Name","?"),re.search(r"m_TransformParent: \{fileID: (-?\d+)",b)[1],[float(m.get("m_LocalPosition."+k,0)) for k in "xyz"],[float(m.get("m_LocalRotation."+k,k=="w")) for k in "xyzw"],[float(m.get("m_LocalScale."+k,1)) for k in "xyz"])
def M(p,q,s):
    x,y,z,w=q; R=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]]); m=np.eye(4); m[:3,:3]=R*s; m[:3,3]=p; return m
def W(i):
    if i not in tr: return np.eye(4)
    g,f,p,q,s=tr[i]; return M(p,q,s) if f=="0" else W(f)@M(p,q,s)
root=[i for i,v in tr.items() if v[1]=="0"][0]; R=np.linalg.inv(W(root)); out=[]
for i,v in tr.items(): out.append((go.get(v[0],("?",1)),R@W(i),go.get(tr.get(v[1],("",))[0],("",))[0]))
for i,v in inst.items(): out.append(((v[0]+" (prefab)",1),R@W(v[1])@M(*v[2:]),go.get(tr.get(v[1],("",))[0],("",))[0]))
for (n,a),m,up in sorted(out,key=lambda o:o[0][0]):
    p=m[:3,3]
    if np.hypot(p[0]-x,p[2]-z)<r: print(n,"" if a else "OFF","<",up,p.round(3),"yaw",round(float(np.degrees(np.arctan2(m[0,2],m[2,2])))),"size",np.linalg.norm(m[:3,:3],axis=0).round(2))
