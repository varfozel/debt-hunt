import os as _os; DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import sys
from PIL import Image, ImageDraw
L=(DH_LIBRARY + "/polyhaven/models/"); n=sys.argv[2:]; c=6; s=300
o=Image.new("RGB",(c*s,-(-len(n)//c)*s))
import os
for i,m in enumerate(n):
    p=L+m+"/thumb.png"
    if not os.path.exists(p): print("no",m); continue
    a=Image.open(p).convert("RGBA"); b=Image.new("RGBA",a.size,(120,120,120,255)); b.alpha_composite(a); b=b.convert("RGB"); b.thumbnail((s,s)); o.paste(b,(i%c*s,i//c*s)); ImageDraw.Draw(o).text((i%c*s+3,i//c*s+3),m,fill=(255,255,0))
o.save(sys.argv[1],quality=85)
