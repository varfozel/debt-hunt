# contact sheet: sheet.py out.jpg cols caption img... (or @list)   optional env Q quality, W max cell width
import sys,os; from PIL import Image,ImageDraw,ImageFont
out,cols,cap=sys.argv[1],int(sys.argv[2]),sys.argv[3]; n=[]
for x in sys.argv[4:]: n+=open(x[1:],encoding='utf-8').read().split('\n') if x[0]=='@' else [x]
W=int(os.environ.get('W','0')); L=[]
for p in n:
    p,_,lab=p.partition('|'); im=Image.open(p).convert('RGB')
    if W and im.width>W: im=im.resize((W,round(im.height*W/im.width)),Image.LANCZOS)
    L.append((im,lab))
w,h=L[0][0].size; r=-(-len(L)//cols); B=30 if cap else 0; o=Image.new('RGB',(w*cols+4*(cols-1),h*r+4*(r-1)+B),(16,16,18)); f=lambda z:ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf',z); d=ImageDraw.Draw(o)
for i,(im,lab) in enumerate(L):
    x,y=(i%cols)*(w+4),B+(i//cols)*(h+4); o.paste(im,(x,y))
    if lab: d.text((x+8,y+6),lab,fill=(240,200,100),font=f(15),stroke_width=2,stroke_fill=(0,0,0))
if cap: d.text((10,5),cap,fill=(235,190,80),font=f(17))
o.save(out,quality=int(os.environ.get('Q','86'))); print('sheet',out,o.size)
