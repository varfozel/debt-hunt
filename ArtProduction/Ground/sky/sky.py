"""The sky shader in numpy, old and new side by side.   sky.py OUT.jpg VARIANT,VARIANT... HOUR:YAW:PITCH[:DRIFT] ...
VARIANT: old or the name of a function below. Same formulas as Overcast.shader, picture effects only roughly (neutral curve, contrast, saturation)."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import sys,re
import numpy as np
from PIL import Image,ImageDraw,ImageFont
W,H=640,360; FOV=74
f2=lambda *a: np.stack(np.broadcast_arrays(*[np.asarray(x,np.float32) for x in a]),-1)
fr=lambda x: x-np.floor(x)
sat=lambda x: np.clip(x,0,1)
lerp=lambda a,b,t: a+(b-a)*t
def smooth(a,b,x): t=sat((x-a)/(b-a)); return t*t*(3-2*t)
def hash21(p):
    f=fr(np.stack([p[...,0]*.1031,p[...,1]*.103,p[...,0]*.0973],-1)); f=f+(f*(f[...,[1,2,0]]+33.33)).sum(-1,keepdims=True); return fr((f[...,0]+f[...,1])*f[...,2])
def noise(p):
    c=np.floor(p); f=p-c; f=f*f*(3-2*f); v=lambda x,y: hash21(c+np.array([x,y],np.float32))
    return lerp(lerp(v(0,0),v(1,0),f[...,0]),lerp(v(0,1),v(1,1),f[...,0]),f[...,1])
R=np.array([[.8,.6],[-.6,.8]],np.float32)
turn=lambda p: np.stack([p[...,0]*.8+p[...,1]*.6,-p[...,0]*.6+p[...,1]*.8],-1)
def billow(p):
    s=noise(p)*.44
    p=turn(p)*2.03+3.1; s+=(.18+abs(noise(p)*2-1)*.95)*.27
    p=turn(p)*2.11+7.7; s+=(.18+abs(noise(p)*2-1)*.95)*.16
    p=turn(p)*2.05+1.3; s+=noise(p)*.09
    p=turn(p)*2.09; return s+noise(p)*.04
def look():
    t=open((DH_PROJECT + '/Assets/Campaign/Look/Resources/CampaignLook.asset'),encoding='utf-8').read(); hours={}
    for m in re.finditer(r'^  (\w+):\n((?:    .*\n)+)',t,re.M):
        h={}
        for l in m[2].splitlines():
            k,v=l.strip().split(': ',1)
            h[k]=np.array([float(x) for x in re.findall(r'[rgb]: ([-\d.e]+)',v)],np.float32) if v[0]=='{' else float(v)
        hours[m[1]]=h
    return hours
lin=lambda c: np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)
srgb=lambda c: np.where(c<=.0031308,c*12.92,1.055*np.maximum(c,1e-9)**(1/2.4)-.055)
def neutral(x):
    a,b,c,d,e,f=.2,.29,.24,.272,.02,.3; g=lambda x: ((x*(a*x+c*b)+d*e)/(x*(a*x+b)+d*f))-e/f; w=1/g(5.3); return g(x*w)*w if False else g(x*1.0*w)*w
def rays(yaw,pitch):
    yaw,pitch=np.radians(yaw),np.radians(pitch); t=np.tan(np.radians(FOV)/2)
    x=((np.arange(W)+.5)/W*2-1)*t*W/H; y=(1-(np.arange(H)+.5)/H*2)*t; X,Y=np.meshgrid(x,y); d=np.stack([X,Y,np.ones_like(X)],-1).astype(np.float32); d/=np.linalg.norm(d,axis=-1,keepdims=True)
    c,s=np.cos(-pitch),np.sin(-pitch); d=np.stack([d[...,0],d[...,1]*c+d[...,2]*s,-d[...,1]*s+d[...,2]*c],-1); c,s=np.cos(yaw),np.sin(yaw)
    return np.stack([d[...,0]*c+d[...,2]*s,d[...,1],-d[...,0]*s+d[...,2]*c],-1)
def frame(h,d,drift,cloudy,sun=(-.35,.55,.55),storm=False):
    y=sat(d[...,1]); Y=y[...,None]; night=h['moonSize']>0; L=np.array(sun,np.float32); L/=np.linalg.norm(L)
    color=lerp(lin(h['horizon']),lin(h['zenith']),Y**.55)
    s=0 if night else sat((d*L).sum(-1)); glow=(s**h['tight']) if not night else np.zeros_like(y)
    ang=np.arccos(np.clip((d*L).sum(-1),-1,1)); halo=np.exp(-ang*9)*.35+np.exp(-ang*34)*.6 if night else np.zeros_like(y)
    cover,relief,thick=cloudy(d,y,L,h,drift)
    size=max(h['moonSize'],1e-4)
    cloud=lerp(lin(h['shade']),lin(h['cloud']),relief[...,None])
    cloud=cloud+h['glow']*(glow*(1.15-thick))[...,None]+h['moon']*(halo*(1.25-thick)*.32)[...,None]
    color=color+h['glow']*(glow*.8)[...,None]+h['moon']*(halo*.10)[...,None]
    if night:
        disc=sat((size-ang)*900); color=lerp(color,h['moon']*.8,(disc*(1-cover*.86))[...,None])
    color=lerp(color,cloud,(cover*.94)[...,None])
    haze=sat(1-np.exp(-h['haze']/(np.maximum(d[...,1],0)+.045)))
    color=lerp(color,lin(h['fog']),np.maximum(haze,sat(1-d[...,1]*40)*(d[...,1]<=.025))[...,None])
    c=neutral(np.maximum(color,0)*2**h['exposure']); c=srgb(sat(c)); g=(c*[.21,.72,.07]).sum(-1,keepdims=True); c=g+(c-g)*(1+h['saturation']/100); c=(c-.41)*(1+h['contrast']/100)+.41
    return sat(c),cover
def old(d,y,L,h,drift):
    uv=d[...,[0,2]]*np.array([2.5,2.9],np.float32)/(y+.46)[...,None]+drift*np.array([1,.35],np.float32)
    t=billow(uv); n=billow(uv+L[[0,2]]*.17); e=1-h['cover']; return smooth(e-.16,e+.2,t),sat(.5+(t-n)*3.2),t
exec(open((DH_WORK + '/work/forest_lab/sky_new.py'),encoding='utf-8').read())
if __name__=='__main__' and sys.argv[1]=='stats':
    g=np.stack(np.meshgrid(np.arange(420)*.137,np.arange(420)*.137),-1).astype(np.float32)
    a=billow(g); b=dens(g)
    for cv in(.36,.47,.50,.52,.80,.85,.97):
        e=1-cv; print('cover %.2f: old %.3f'%(cv,smooth(e-.16,e+.2,a).mean()),'new at offset',' '.join('%.3f:%.3f'%(o,(smooth(e-.17,e+.22,(b-o)*1.12+.5)*.18+smooth(e-.05,e+.10,(b-o)*1.12+.5)*.82).mean()) for o in(.49,.505,.52,.535,.55,.565)))
    for n,f in(('old',billow),('new',dens)): t=f(g); print(n,'mean %.3f sd %.3f'%(t.mean(),t.std()),'at 3 10 25 50 75 90 97 %:',np.round(np.percentile(t,[3,10,25,50,75,90,97]),3))
elif __name__=='__main__':
    out,kinds,views=sys.argv[1],sys.argv[2].split(','),sys.argv[3:]; hours=look(); font=ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf',18)
    sheet=Image.new('RGB',(W*len(kinds),H*len(views))); pen=ImageDraw.Draw(sheet)
    for j,v in enumerate(views):
        n,yaw,pitch,*r=v.split(':'); d=rays(float(yaw),float(pitch)); drift=float(r[0]) if r else 3.3
        for i,k in enumerate(kinds):
            p,c=frame(hours[n],d,drift,globals()[k]); sheet.paste(Image.fromarray((p*255+.5).astype(np.uint8)),(i*W,j*H)); up=d[...,1]>.12
            pen.text((i*W+8,j*H+6),f'{k}  {n} yaw {yaw} pitch {pitch}   covered {c[up].mean():.2f}',font=font,fill=(255,255,255))
    sheet.save(out,quality=91); print(out,sheet.size)
