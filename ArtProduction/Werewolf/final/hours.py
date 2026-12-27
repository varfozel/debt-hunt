# The wolf in the light of the game: hours of the day from CampaignLook.asset, the flashlight with its lens, exposure and tone curve of the game. Pixels as at 1080p, small ones enlarged.
# MINI_CPU=1 python hours.py CFG.json OUT.jpg "caption"        cell: "hour:turn:metres:sun[:t][:look height]"  turn 0 = face to face, sun = degrees between viewer and sun as seen from the wolf (180 = behind him), t = flashlight on, m as look height = the open mouth fills the picture
import sys,json,time,numpy as np
from PIL import Image,ImageDraw,ImageFont
import cv2,view; from mini import *
HOURS=dict(day=((1,.93,.81),2.1,(.52,.57,.625),(.47,.505,.52),(.29,.27,.23),.75,(.6,.67,.7),.005,.05,0,0,40),golden=((1,.66,.37),2.3,(.44,.475,.58),(.46,.405,.37),(.25,.195,.145),.65,(.7,.56,.44),.0085,.1,0,4,12),storm=((.8,.87,.93),.38,(.345,.39,.435),(.29,.32,.345),(.15,.15,.14),.75,(.42,.475,.51),.0125,.28,5,-10,40),
 mist=((1,.95,.88),.55,(.47,.515,.55),(.43,.465,.485),(.25,.25,.235),.6,(.58,.635,.655),.03,0,0,-8,40),blue=((1,.6,.4),0,(.27,.345,.47),(.235,.28,.37),(.1,.11,.135),.4,(.27,.32,.41),.015,.45,0,0,20),night=((.62,.77,1),.24,(.175,.23,.315),(.135,.175,.235),(.07,.08,.1),.22,(.115,.155,.205),.026,.7,4,-14,30),
 moon=((.72,.84,1),.52,(.215,.28,.375),(.165,.21,.28),(.085,.095,.115),.32,(.145,.195,.26),.0145,.5,4,-24,30),stormn=((.55,.7,.95),.07,(.165,.215,.285),(.13,.167,.22),(.065,.073,.09),.22,(.105,.14,.185),.03,.76,4,-16,30))
lin=lambda c:np.where(np.asarray(c,float)<=.04045,np.asarray(c,float)/12.92,((np.asarray(c,float)+.055)/1.055)**2.4)
def curve(x): a,b,c,d,e,f=.2,.29,.24,.272,.02,.3; return (x*(a*x+c*b)+d*e)/(x*(a*x+b)+d*f)-e/f
def neutral(x): w=1/curve(5.3); return curve(np.minimum(x,435.)*w)*w          # tone curve "Neutral" of URP
def develop(a,h):           # bloom, exposure, contrast, saturation, tone curve
    g=np.maximum(a-.95,0); g=np.minimum(g,60.); s=a.shape[1]/480; b=sum(cv2.GaussianBlur(g,(0,0),r*s) for r in(2,6,16,40))/4; a=(a+b*.3)*2**HOURS[h][8]
    k,d,c,m=.047996,.386036,.244161,.4135884; L=c*np.log10(5.555556*np.maximum(a,0)+k)+d; L=(L-m)*(1+HOURS[h][9]/100)+m; a=np.maximum((10**((L-d)/c)-k)/5.555556,0); y=(a@np.array((.2126729,.7151522,.0721750)))[...,None]; a=np.maximum(y+(a-y)*(1+HOURS[h][10]/100),0); return (np.clip(srgb(np.clip(neutral(a),0,1)),0,1)*255+.5).astype(np.uint8)
def hour(h,eye,tgt,sun,torch,k=63.):
    H=HOURS[h]; v=np.array(eye,float)-np.array(tgt,float); v[2]=0; v=un(v); s=np.radians(sun); e=np.radians(H[11]); d=np.array((v[0]*np.cos(s)-v[1]*np.sin(s),v[0]*np.sin(s)+v[1]*np.cos(s),0))*np.cos(e)+np.array((0,0,np.sin(e))); f=lin(H[6]); L_=dict(sundir=d,sun=lin(H[0])*H[1],up=lin(H[2]),mid=lin(H[3]),low=lin(H[4]),fog=(*f,H[7]),glowk=.3 if H[1]>1 else .1)
    if torch: fw=un(np.array(tgt,float)-np.array(eye,float)); r=un(np.cross(fw,(0,0,1.))); u=np.cross(r,fw); p=np.array(eye,float)+r*.18-u*.10+fw*.15; L_['spot']=dict(pos=p,at=p+fw*5,outer=37.,inner=34.,range=38.,col=lin((.867,.949,1.))*k)
    return L_
MOUTH=np.zeros(3)
def cell(R,t,px):
    a=t.split(':'); h,yaw,m,sun=a[0],float(a[1]),float(a[2]),float(a[3]); near=len(a)>5 and a[5]=='m'; lk=float(a[5]) if len(a)>5 and not near else 1.35; torch=len(a)>4 and 't' in a[4]; z=(.72 if m>2 else 1.)*(3/m if m>2 else 1) if m<=4.5 else m/4.; w=int(px/z); y=np.radians(yaw); e=np.array((np.sin(y)*-m,-np.cos(y)*m,1.65)); q=np.array((0,0.,lk)); fov=2*np.arctan(np.tan(np.radians(30))*w/1080)
    if near: q=MOUTH.copy(); e=q+np.array((np.sin(y)*-m,-np.cos(y)*m,.10)); w=px; fov=2*np.arctan(.27/m)          # the open mouth fills the picture
    im=fxaa(develop(R.frame(e,q,fov,w,w,hour(h,e,q,sun,torch),0.,ctr=(0,0,1.15),rad=2.2),h)); im=cv2.resize(im,(px,px),interpolation=cv2.INTER_CUBIC if w<px else cv2.INTER_AREA) if w!=px else im
    p=Image.fromarray(im); ImageDraw.Draw(p).text((6,px-22),'%s  %g m  turn %g  sun %s%s'%(h,m,yaw,{0:'behind viewer',180:'behind wolf'}.get(int(sun),'%g deg'%sun),'  lamp' if torch else ''),fill=(245,215,110),font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',14)); return np.asarray(p)
def main(cfg,out,cap):
    t0=time.time(); c=json.load(open(HERE+cfg)); import skins; c=skins.apply(c); R=Mini(); W=view.Posed(R,c); ground(R); clip,fr=c.get('pose','Alert:15').split(':'); z=np.load(HERE+'clips/%s.npz'%clip,allow_pickle=True); W.pose(z['q'][int(fr)].astype(float),z['p'][int(fr)].astype(float)); px=c.get('size',480); g=np.load(HERE+'data/body3.npz'); k=np.isin(W.bi,np.unique(g['tri'][:,:,0][g['tpart'].astype(str)=='tongue'])); _,v,n_,t_,h_,u0,u1,cc,I_,W_=W.parts[0]; MOUTH[:]=view.rigkit.skin(v[k],I_[k],W_[k],W.rig.fk(z['q'][int(fr)].astype(float),z['p'][int(fr)].astype(float))@W.rig.inv,[])[0].mean(0); C=c['cells']; n=c.get('cols',4); I=[]
    for t in C: im=cell(R,t,px); I.append(im); h=t.split(':')[0]
    rows=[np.hstack(I[i:i+n]+[np.zeros_like(I[0])]*(n-len(I[i:i+n]))) for i in range(0,len(I),n)]; S=np.vstack(rows); P=Image.new('RGB',(S.shape[1],S.shape[0]+30),(16,16,18)); P.paste(Image.fromarray(S),(0,30)); ImageDraw.Draw(P).text((8,6),cap,fill=(240,240,240),font=ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf',16)); P.save(HERE+'../look/'+out,quality=92); print('hours ok %.1fs'%(time.time()-t0),R.gpu,P.size)
if __name__=='__main__': main(*sys.argv[1:4])
