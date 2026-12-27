"""Puts the game icon together: the wolf before the moon over the wood.
python3 icon.py PORTRAIT.png OUT.png [scale] [x] [y]     PORTRAIT: RGBA with a transparent background; x, y shift it in parts of the picture"""
import sys, math, random
from PIL import Image, ImageDraw, ImageFilter, ImageChops, ImageEnhance
N=1024
src,out=sys.argv[1:3]; scale=float(sys.argv[3]) if len(sys.argv)>3 else 1.0
dx,dy=(float(v) for v in (sys.argv[4:6] if len(sys.argv)>5 else (0,0)))
def lerp(a,b,t): return tuple(int(a[i]+(b[i]-a[i])*t) for i in range(3))
sky=Image.new('RGB',(N,N))
d=ImageDraw.Draw(sky)
for y in range(N): d.line([(0,y),(N,y)],fill=lerp((7,12,24),(30,49,74),(y/N)**1.2))
# the moon, large and a little cold, with its spots and a wide shine
mx,my,r=int(N*.60),int(N*.36),int(N*.335)
glow=Image.new('L',(N,N),0); ImageDraw.Draw(glow).ellipse([mx-r*1.25,my-r*1.25,mx+r*1.25,my+r*1.25],fill=120)
sky=Image.composite(Image.new('RGB',(N,N),(126,158,190)),sky,glow.filter(ImageFilter.GaussianBlur(N*.075)))
disc=Image.new('L',(N,N),0); ImageDraw.Draw(disc).ellipse([mx-r,my-r,mx+r,my+r],fill=255)
face=Image.new('RGB',(N,N),(222,226,220)); f=ImageDraw.Draw(face); random.seed(5)
for _ in range(34):
    a=random.random()*math.tau; q=random.random()**.6*r*.9; s=random.uniform(.04,.2)*r; x,y=mx+math.cos(a)*q,my+math.sin(a)*q
    f.ellipse([x-s,y-s*.8,x+s,y+s*.8],fill=lerp((222,226,220),(168,180,186),random.uniform(.3,.9)))
face=face.filter(ImageFilter.GaussianBlur(N*.014))
sky=Image.composite(face,sky,disc.filter(ImageFilter.GaussianBlur(1.6)))
# two rows of firs
def firs(base,high,color,seed,blur):
    global sky
    random.seed(seed); m=Image.new('L',(N*2,N*2),0); g=ImageDraw.Draw(m); x=-40
    while x<2*N+40:
        h=high*random.uniform(.6,1.15)*2; w=h*.2; y=base*2
        for k in range(9):
            t=k/9; ww=w*(1-t)*(1+.18*random.random()); yy=y-h*t
            g.polygon([(x-ww,yy),(x+ww,yy),(x+random.uniform(-2,2),yy-h*.24)],fill=255)
        x+=w*random.uniform(.9,1.7)
    g.rectangle([0,base*2-2,2*N,2*N],fill=255)
    m=m.resize((N,N),Image.LANCZOS)
    if blur: m=m.filter(ImageFilter.GaussianBlur(blur))
    sky=Image.composite(Image.new('RGB',(N,N),color),sky,m)
firs(int(N*.70),N*.24,(44,66,92),3,3)
firs(int(N*.86),N*.34,(13,21,34),8,1)
w=Image.open(src).convert('RGBA'); n=int(N*scale); w=w.resize((n,n),Image.LANCZOS)
at=(int((N-n)/2+dx*N),int((N-n)/2+dy*N))
layer=Image.new('RGBA',(N,N),(0,0,0,0)); layer.paste(w,at)
# a thin dark seam keeps him apart from the moon
a=layer.getchannel('A'); shade=a.filter(ImageFilter.GaussianBlur(N*.012)).point(lambda v:int(v*.55))
sky=Image.composite(Image.new('RGB',(N,N),(6,9,16)),sky,shade)
rgb=ImageEnhance.Color(ImageEnhance.Contrast(layer.convert('RGB')).enhance(1.1)).enhance(1.12)
sky=Image.composite(rgb,sky,a)
# darker rim, round corners
v=Image.new('L',(N,N),0); ImageDraw.Draw(v).ellipse([-N*.18,-N*.18,N*1.18,N*1.18],fill=255); v=v.filter(ImageFilter.GaussianBlur(N*.12))
sky=Image.composite(sky,Image.new('RGB',(N,N),(4,7,13)),v.point(lambda k:min(255,int(k*1.05+40))))
big=Image.new('L',(N*2,N*2),0); ImageDraw.Draw(big).rounded_rectangle([0,0,2*N-1,2*N-1],radius=int(N*.36),fill=255)
icon=sky.convert('RGBA'); icon.putalpha(big.resize((N,N),Image.LANCZOS)); icon.save(out)
# how it looks small, on a dark and on a light desk
sheet=Image.new('RGB',(1100,560),(32,34,40)); ImageDraw.Draw(sheet).rectangle([0,280,1100,560],fill=(225,228,232))
for row in (0,280):
    x=20
    for s in (256,128,64,48,32,24,16):
        i=icon.resize((s,s),Image.LANCZOS); sheet.paste(i,(x,row+12),i); x+=s+18
    i=icon.resize((32,32),Image.LANCZOS).resize((224,224),Image.NEAREST); sheet.paste(i,(x+20,row+12),i)
sheet.save(out.rsplit('.',1)[0]+'_sheet.jpg',quality=92)
