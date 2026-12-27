import os as _os; DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import json,glob,sys,os
from PIL import Image,ImageDraw
L=(DH_LIBRARY + "/polyhaven/models/"); N=sys.argv[2].split(",")
W=320; C=6; sheet=Image.new("RGB",(W*C,(W+16)*((len(N)+C-1)//C)))
for i,n in enumerate(N):
    f=glob.glob(L+n+"/*.gltf")[0]; g=json.load(open(f)); A=g["accessors"]
    print("==",n,"mats",[ (m["name"],m.get("alphaMode","")) for m in g["materials"]],"tex",sorted(x["uri"].split("/")[-1] for x in g["images"]))
    for k in g["nodes"]:
        if "mesh" in k:
            pr=g["meshes"][k["mesh"]]["primitives"]; lo=[min(A[p["attributes"]["POSITION"]]["min"][j] for p in pr) for j in range(3)]; hi=[max(A[p["attributes"]["POSITION"]]["max"][j] for p in pr) for j in range(3)]
            print("  ",k["name"],"m",[p.get("material") for p in pr],"tri",sum(A[p["indices"]]["count"] for p in pr)//3,"lo",[round(x,2) for x in lo],"hi",[round(x,2) for x in hi],{q:[round(v,2) for v in k[q]] for q in("translation","rotation","scale") if q in k}, "child" if any(k is g["nodes"][c] for o in g["nodes"] for c in o.get("children",[])) else "")
    im=Image.open(L+n+"/thumb.png").convert("RGBA"); im.thumbnail((W,W)); bg=Image.new("RGBA",im.size,(110,110,110,255)); bg.alpha_composite(im); sheet.paste(bg.convert("RGB"),(i%C*W,i//C*(W+16)+16)); ImageDraw.Draw(sheet).text((i%C*W+4,i//C*(W+16)+3),n,fill="white")
sheet.save(sys.argv[1],quality=88)
