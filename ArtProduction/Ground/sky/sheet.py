import sys,os
from PIL import Image,ImageDraw
out,cell,cols=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]); items=[a.split('|') for a in sys.argv[4:]]
rows=(len(items)+cols-1)//cols; S=Image.new('RGB',(cols*cell,rows*cell),(70,74,80)); d=ImageDraw.Draw(S)
for i,(name,path) in enumerate(items):
    x,y=i%cols*cell,i//cols*cell
    try:
        im=Image.open(path); im=im.convert('RGBA'); w,h=im.size; k=cell/max(w,h); im=im.resize((max(1,int(w*k)),max(1,int(h*k))),Image.LANCZOS); S.paste(im,(x,y),im); d.text((x+4,y+4),f'{name} {w}x{h}',fill=(255,255,0))
    except Exception as e: d.text((x+4,y+4),f'{name}: {e}'[:60],fill=(255,80,80))
S.save(out,quality=88)
