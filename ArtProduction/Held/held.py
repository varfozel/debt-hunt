# held.py NAME...   surfaces of the things a player carries: same meshes, UVs, names and sizes, only the sheets are new. Every colour of the old sheet becomes a material: paint on primer on steel, rubber, canvas, brass.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import os,sys,time,json; H=(DH_WORK + '/wolf-pc/'); sys.path[:0]=[H+'held/src',H+'final',H+'apex']; os.chdir(H+'held/src')
from remetal import *; import cw; from scipy.ndimage import map_coordinates; from PIL import Image,ImageDraw,ImageFont; cv2.setNumThreads(2)
import ctypes; k32=ctypes.windll.kernel32; k32.GetCurrentProcess.restype=ctypes.c_void_p; k32.SetPriorityClass.argtypes=(ctypes.c_void_p,ctypes.c_uint32); k32.SetPriorityClass(k32.GetCurrentProcess(),0x4000)          # below normal, as all jobs of the project
write=lambda p,a:(os.makedirs(os.path.dirname(p),exist_ok=True),cv2.imencode('.png',a,[cv2.IMWRITE_PNG_COMPRESSION,5])[1].tofile(p))
TM=[time.time()]
def tick(w): print('   %-10s %.1f s'%(w,time.time()-TM[0]),flush=True); TM[0]=time.time()
OUT=H+'held/out/'; GIVE=(DH_WORK + '/work/held_in/Assets/Art/Production/Textures/'); T_=A+'Textures/'; f4=np.float32
IV,RED,GRN,OLV,DRK,STL,RUB,CNV,LTH,BRS,KEEP='ivory red green olive dark steel rubber canvas leather brass keep'.split()
PAINT={IV:dict(col=(212,204,180),gloss=.60,prim=(120,66,46)),RED:dict(col=(150,34,26),gloss=.58,prim=(150,146,136)),GRN:dict(col=(36,78,52),gloss=.56,prim=(150,146,136)),OLV:dict(col=(78,84,54),gloss=.36,prim=(126,62,42)),DRK:dict(col=(50,54,52),gloss=.40,prim=(120,66,46))}
JOB={
 'DH_MEDKIT':dict(find=[(IV,(206,198,175),0,.20),(IV,(202,195,172),0,.18),(IV,(151,143,124),0,.19),(IV,(141,133,113),0,.27),(IV,(190,182,158),0,.26),(IV,(106,100,84),0,.21),(IV,(216,210,193),0,.22),(IV,(81,78,64),0,.19),(GRN,(117,60,48),0,.19),(GRN,(162,71,59),0,.19),(GRN,(137,65,53),0,.19),(GRN,(172,134,114),0,.26),(GRN,(160,106,90),0,.22),(STL,(112,118,118),.9,.68)],text=[dict(text='FIRST AID',axis=(0,0,z),up=(0,1,0),at=(0,.36,z),h=.036,deep=.03,col=(34,76,50),on=[IV]) for z in(1,-1)]),
 'DH_FUEL_CANISTER':dict(find=[(RED,(99,56,47),0,.49),(RED,(138,69,59),0,.50),(RED,(107,62,50),0,.40),(RED,(121,64,56),0,.49),(RED,(124,76,56),.05,.18),(STL,(63,66,66),.9,.53),(STL,(81,88,90),.88,.57),(STL,(105,110,112),.89,.70),(STL,(120,126,129),.9,.63),(STL,(91,83,83),.7,.54),(RUB,(43,41,38),0,.16)],painted=(RED,.30),paint={RED:dict(col=(134,33,25),sun=.30)},text=[dict(text=w,axis=(0,0,z),up=(0,1,0),at=(.01,y,z),w=.222,deep=.05,col=(206,198,172),on=[RED]) for z in(1,-1) for w,y in(('FUEL',.13),('FLAMMABLE',-.20))]),
 'DH_DEFIBRILLATOR':dict(find=[(IV,(193,186,157),0,.50),(IV,(136,130,109),0,.48),(IV,(166,159,137),0,.43),(IV,(201,195,173),0,.30),(IV,(134,118,98),0,.42),(DRK,(65,69,65),0,.46),(DRK,(55,55,51),0,.47),(DRK,(77,60,51),0,.40),(RUB,(32,33,31),0,.16),(RUB,(44,43,39),0,.16),(STL,(129,137,139),.9,.58),(STL,(93,92,82),.85,.56),(RED,(119,58,50),0,.49),(RED,(161,68,61),0,.51),(KEEP,(26,74,42),0,.80)],painted=(IV,.30),turn=[(RED,GRN,(-1.2,-.75,-1.2),(-.3,.45,-.5))],paint={IV:dict(prim=(138,134,124))},rust=-.42,worn=-.05,text=[dict(text=w,axis=(0,0,1),up=(0,1,0),at=(x,-.47,1),w=b,deep=.05,col=(34,76,50),on=[IV]) for w,x,b in(('heart',.50,.056),('DEFIB',-.16,.170))]),
 'DH_LOOT_MILITARY_CASE':dict(find=[(OLV,(88,95,75),0,.42),(OLV,(66,69,55),0,.43),(OLV,(77,75,59),0,.40),(OLV,(91,71,55),0,.33),(OLV,(128,82,63),0,.18),(STL,(96,99,96),.89,.53),(STL,(109,112,111),.85,.60),(STL,(44,46,43),.86,.51),(STL,(111,100,94),.58,.44),(STL,(126,105,99),.05,.28),(RUB,(36,36,34),0,.16),(LTH,(130,125,109),0,.46)],painted=(OLV,.30),text=[dict(text='FIELD KIT',axis=(0,0,z),up=(0,1,0),at=(0,.41,z),w=.128,deep=.05,col=(196,186,150),on=[OLV]) for z in(1,-1)]+[dict(text='FIELD KIT',axis=(x,0,0),up=(0,1,0),at=(x,-.50,.03),w=.205,deep=.05,col=(196,186,150),on=[OLV]) for x in(1,-1)]+[dict(text='04',axis=(0,1,0),up=(0,0,1),at=(-.70,1,.30),w=.050,deep=.05,col=(196,186,150),on=[OLV])]),
 'DH_LOOT_OLD_TOOLS':dict(find=[(CNV,(120,116,89),0,.19),(CNV,(169,161,137),0,.30),(CNV,(174,165,141),0,.58),(CNV,(111,107,82),0,.19),(CNV,(90,86,65),0,.19),(CNV,(138,132,108),0,.23),(CNV,(154,147,123),0,.26),(LTH,(87,66,54),0,.46),(STL,(119,125,127),.88,.62),(STL,(82,89,91),.87,.55),(LTH,(114,81,68),0,.46),(BRS,(184,151,97),.93,.61)],painted=(LTH,.25,(STL,CNV)),turn=[(LTH,RED,(.60,-1.2,-1.2),(1.2,1.2,1.2)),(LTH,RED,(-1.2,-1.2,-1.2),(-.60,1.2,1.2))],paint={RED:dict(col=(126,36,26))},text=[dict(text='TOOLS',axis=(0,0,z),up=(0,1,0),at=(.01,.05,z),w=.112,deep=.06,col=(52,46,36),on=[CNV]) for z in(1,-1)]),
}
def font(px): 
    for f in('bahnschrift.ttf','arialbd.ttf'):
        if os.path.exists('C:/Windows/Fonts/'+f):
            t=ImageFont.truetype('C:/Windows/Fonts/'+f,px)
            try: t.set_variation_by_name('Bold')
            except Exception: pass
            return t
def stencil(text,cut=True):          # letters as cut from a sheet of tin: with bridges
    t=font(200); b=t.getbbox(text); im=Image.new('L',(b[2]-b[0]+40,b[3]-b[1]+40)); d=ImageDraw.Draw(im); d.text((20-b[0],20-b[1]),text,fill=255,font=t)
    if cut:
        x=20-b[0]
        for ch in text:
            w=t.getlength(ch); q=t.getbbox(ch)
            if ch in 'ADOPQRB0689': d.rectangle([x+w*.5-5,0,x+w*.5+5,im.height],fill=0)
            x+=w
    return np.asarray(im,f4)/255
def heart():
    im=Image.new('L',(240,240)); d=ImageDraw.Draw(im); t=np.linspace(0,2*np.pi,90); x=16*np.sin(t)**3; y=13*np.cos(t)-5*np.cos(2*t)-2*np.cos(3*t)-np.cos(4*t); d.polygon([(120+6.1*a,112-6.1*b) for a,b in zip(x,y)],fill=255); d.polygon([(132,52),(88,122),(116,122),(100,182),(156,104),(126,104),(150,52)],fill=0); return np.asarray(im,f4)/255
def cross(): a=np.zeros((240,240),f4); a[80:160,20:220]=1; a[20:220,80:160]=1; return a
def paint(name):
    t0=time.time(); J=JOB[name]; rd=lambda k:read(T_+name+'/'+name+k); c0,n0,m0,o0=rd('_BaseColor.png'),rd('_Normal.png'),rd('_MetallicSmoothness.png'),rd('_Occlusion.png'); o0=o0 if o0.ndim==2 else o0[...,0]; N=c0.shape[0]; files=sorted(glob.glob(A+'Atlas/'+name+'/'+name+'_V01*.fbx')); C=[c for f in files for c in charts(f,N)]; ids=np.zeros((N,N),np.int32)
    for i,c in enumerate(C):
        for q in c['X']: cv2.fillConvexPoly(ids,np.round(q*16).astype(np.int32),i+1,cv2.LINE_8,4)
    tick('charts'); dist,(iy,ix)=edt(ids==0,return_indices=True); wide=np.where(dist<40,ids[iy,ix],0); inn=ids>0; al=wide>0
    XX=np.concatenate([c['X'] for c in C]).astype(f4); PP=np.concatenate([c['P'] for c in C]).astype(f4); fn=np.cross(PP[:,1]-PP[:,0],PP[:,2]-PP[:,0]); fn/=np.maximum(np.linalg.norm(fn,axis=1,keepdims=True),1e-12); o,i=cw.raster(XX,PP,N,N); o=o.reshape(N,N,3); i=i.reshape(N,N); d2,(jy,jx)=edt(i<0,return_indices=True); P=o[jy,jx]; F=fn[np.maximum(i,0)][jy,jx]; lo,hi=PP.reshape(-1,3).min(0),PP.reshape(-1,3).max(0)
    dd=np.array([c['D'] for c in C]); wa=np.array([c['w'].sum()*c['D']**2 for c in C]); od=np.argsort(dd); ppm=float(dd[od][np.searchsorted(np.cumsum(wa[od]),wa.sum()*.6)]); sc=np.r_[ppm,dd][wide].astype(f4)
    rng=np.random.default_rng(sum(map(ord,name))); box=rng.random((40,40,40)).astype(f4); K=P[al]
    st_=2 if N>1500 else 1; Kh=P[::st_,::st_]; ah=al[::st_,::st_]; Kh=Kh[ah]
    def n3(mm,seed=0):          # value noise in space, so that it goes on across the seams of the sheet; coarse noise at half size
        if mm<3 and st_>1: z=np.zeros((N,N),f4); z[al]=map_coordinates(box,((K*1000/mm+seed*7.3)%40).T,order=1,mode='grid-wrap'); return z
        z=np.zeros(ah.shape,f4); z[ah]=map_coordinates(box,((Kh*1000/mm+seed*7.3)%40).T,order=1,mode='grid-wrap'); return z if st_==1 else cv2.resize(z,(N,N),interpolation=cv2.INTER_LINEAR)
    def fbm(mm,seed=0): z=.5*n3(mm,seed)+.3*n3(mm*.47,seed+1)+.2*n3(mm*.21,seed+2); return level(z,.24,.76)
    g,s,f,ff=fbm(90,1),fbm(26,5),fbm(8,9),level(n3(1.6,13)*.6+n3(.9,14)*.4,.15,.85)
    tick('noise'); lines=[edges(q,N) for q in files]; far=[]
    for k in(0,1): m=np.zeros((N,N),np.uint8); cv2.polylines(m,[np.round(q*16).astype(np.int32) for e in lines for q in e[k]],False,1,1,cv2.LINE_8,4); far.append((edt(m==0)/sc*1000).astype(f4) if m.any() else np.full((N,N),1e3,f4))
    rub,nook=far
    tick('edges'); lab=lambda c:cv2.cvtColor(np.asarray(c,f4).reshape(-1,1,3),cv2.COLOR_RGB2LAB)[:,0]; keys=[q[0] for q in J['find']]; Q=lab(np.array([q[1] for q in J['find']],f4)/255); X=lab(c0[al][:,:3]); mz=m0[al][:,0]; gz=m0[al][:,3]; W={k:np.zeros(len(X),f4) for k in dict.fromkeys(keys)}; t=np.full(len(X),1e-9,f4)
    for p,q in zip(Q,J['find']): a=(X[:,0]-p[0])**2*f4(.35)+(X[:,1]-p[1])**2+(X[:,2]-p[2])**2+((mz-f4(q[2]))*f4(40))**2+((gz-f4(q[3]))*f4(45))**2; a=np.exp(-np.minimum(a,1200)/f4(60)); W[q[0]]+=a; t+=a
    def full(v): z=np.zeros((N,N),f4); z[al]=v; return z
    W={k:full(w/t) for k,w in W.items()}; first=keys[0]; W[first]=W[first]+(~al)          # nothing lies outside of the pieces
    if 'painted' in J:                    # the metal specks of the old sheet were noise: a piece that is mostly paint is all paint
        k,th,eat_=(*J['painted'],(STL,))[:3]; pc={p:j+1 for j,p in enumerate(dict.fromkeys(c['piece'] for c in C))}; lut=np.array([0]+[pc[c['piece']] for c in C]); mine=lut[ids]; n_=np.maximum(np.bincount(mine.ravel(),minlength=len(pc)+1),1); sh=np.bincount(mine.ravel(),weights=W[k].ravel(),minlength=len(pc)+1)/n_; sh[0]=0; on=(sh>th)[lut[wide]]
        for q in eat_: gone=W[q]*on; W[k]=W[k]+gone; W[q]=W[q]-gone
    for a_,b_,q0,q1 in J.get('turn',[]): z=((P-(lo+hi)/2)/((hi-lo)/2)); z=((z>np.array(q0))&(z<np.array(q1))).all(2); W[b_]=W.get(b_,np.zeros((N,N),f4))+W[a_]*z; W[a_]=W[a_]*(~z); print('   turned',a_,'to',b_,int((W[b_]>.5).sum()),'texels')
    for k in W: W[k]=blur(W[k],.6)
    t=sum(W.values()); W={k:w/t for k,w in W.items()}; ao=np.clip(o0,0,1); col=np.zeros((N,N,3),f4); rough=np.zeros((N,N),f4); met=np.zeros((N,N),f4); hgt=np.zeros((N,N),f4); one=lambda c:np.ones((N,N,1),f4)*np.array(c,f4); ed=np.exp(-rub/2.4)
    tick('classes')
    # scratches: hair lines that only dull the paint, and a few deep ones down to the primer
    hair=np.zeros((N,N),np.uint8); deep=np.zeros((N,N),np.uint8)
    for j,c in enumerate(C):
        ar=c['w'].sum()*.5; 
        if c['flat']<.8 or ar<4e-4: continue
        x0,x1=c['X'].reshape(-1,2).min(0),c['X'].reshape(-1,2).max(0); base=rng.uniform(0,np.pi)
        for lay,num,ln in((hair,min(int(ar*1500),45),(8,46)),(deep,min(int(ar*420)+1,9),(6,30))):
            for _ in range(num):
                p0=rng.uniform(x0,x1); an=base+rng.normal(0,.5) if rng.random()<.6 else rng.uniform(0,np.pi); L=rng.uniform(*ln)/1000*c['D']; k=np.linspace(0,1,7)[:,None]
                q=p0+np.array((np.cos(an),np.sin(an)))*k*L+np.array((-np.sin(an),np.cos(an)))*(k*(1-k))*L*rng.normal(0,.18); q0=q[3].astype(int).clip(0,N-1)
                if ids[q0[1],q0[0]]==j+1: cv2.polylines(lay,[np.round(q*16).astype(np.int32)],False,int(rng.uniform(70,255)),1,cv2.LINE_AA,4)
    hair=hair.astype(f4)/255*(.35+.65*f); deep=smooth(level(deep.astype(f4)/255*(.4+.9*f),.25,.75))
    # shallow dents in sheet metal
    dent=np.zeros((N,N),f4); de_=np.zeros(len(K),f4); big=[c for c in C if c['flat']>.8 and c['w'].sum()*.5>2.5e-3]
    for c in big[:14]:
        for _ in range(3): b=rng.integers(len(c['P'])); w=rng.dirichlet((1,1,1)); q=(c['P'][b]*w[:,None]).sum(0); r=rng.uniform(.006,.016); k_=np.nonzero((np.abs(K-q)<2.6*r).all(1))[0]; de_[k_]-=np.exp(-((K[k_]-q)**2).sum(1)/(r*r))*rng.uniform(.4,1)*r*1000*.045
    grime=np.clip(np.exp(-(nook/4.)**2)*(.55+.6*g)+(1-ao)**1.6*.55*(.5+.7*s),0,1); rst=np.zeros((N,N),f4)
    dent[al]=de_; tick('marks')
    for k,w in W.items():
        if k in PAINT:
            p=dict(PAINT[k],**J.get('paint',{}).get(k,{})); b=L8(*p['col']); fade=1+p.get('sun',.16)*(g-.5)+.07*(s-.5)+.05*(ff-.5); c=one(b)*fade[...,None]; c=lerp(c,c*np.array((1.02,.93,.80),f4),smooth(level(g*.6+s*.5,.5,.95))*(.55 if k==IV else .2)); a=.52*s+.30*f+.14*ff+.86*ed*(.35+.9*g)-.30+J.get('worn',0)+.05*(1-ao); pr=smooth(level(a,.50,.535)); st=smooth(level(a,.565,.60)); pr=np.maximum(pr,deep); rs=st*smooth(level(f*.6+g*.7+J.get('rust',0),.55,.85)); prim=one(L8(*p['prim']))*(.8+.35*f)[...,None]; steel=one((.150,.143,.132))*(.7+.5*f)[...,None]; ru=one((.105,.040,.016))*(.5+1.0*ff)[...,None]
            c=lerp(c,c*1.35+.02,hair*.35); c=lerp(c,prim,pr); c=lerp(c,steel,st*.92); c=lerp(c,ru,rs); halo=np.clip(blur(rs*w,.0022*ppm)*1.6,0,1)*(1-st); c=lerp(c,c*np.array((.80,.52,.34),f4),halo*.75); r=1-p['gloss']+.10*(1-g)+.14*(s-.5)+.16*hair; r=lerp(r,.72,pr); r=lerp(r,.42,st); r=lerp(r,.86,rs); m=.85*st*(1-rs); h=-1.0*pr-.55*st+.5*rs*ff+.10*(ff-.5)-.05*hair+dent*ppm/1000; rst=np.maximum(rst,rs*w)
        elif k==STL: z=take(sc,'Metal021',.5,N); l=lum(z['col']); r_=smooth(level(f*.5+s*.55+.35*(1-ao)+J.get('rust',0)*.5,.66,.92)); c=one((.215,.207,.194))*((.72+.35*g)*(.6+.4*l/l.mean()))[...,None]; c=lerp(c,c*.45,smooth(level(s*.6+g*.4,.35,.8))*.6); c=lerp(c,one((.095,.040,.018))*(.5+ff)[...,None],r_); r=.34+.16*g+.42*r_; m=.92*(1-r_); h=(ff-.5)*.15+r_*.35
        elif k==RUB: c=one((.034,.033,.031))*(.80+.30*g+.18*ff)[...,None]; ch=smooth(level(.5*s+.3*f+.8*ed-.2,.45,.75)); c=lerp(c,one((.075,.071,.065)),ch*.55); r=.80+.08*g; m=np.zeros((N,N),f4); h=(ff-.5)*.30-ch*.25
        elif k==LTH: z=take(sc,'brown_leather',.22,N); l=np.clip(lum(z['col'])/lum(z['col']).mean(),.3,2.2); c=one(L8(86,58,40))*(l**.9*(.8+.4*g))[...,None]; ch=smooth(level(ed+.4*f-.3,.35,.7)); c=lerp(c,c*2.0+.01,ch*.6); r=.62-.10*g+.1*ch; m=np.zeros((N,N),f4); h=(l-1)*.5
        elif k==CNV:
            l0=blur(lum(s2l(c0[...,:3])),.8); tone=np.clip(l0/.30,.35,1.25)
            c=one(L8(146,138,108))*(tone*(.86+.26*g))[...,None]; h,sh=weave(P,F,al,N,3.2); c=c*(.62+.55*sh)[...,None]; so=smooth(level(g*.55+s*.6,.52,.92)); c=lerp(c,c*np.array((.62,.54,.42),f4),so*.6); wr=smooth(level(ed*.9+.45*f-.25,.35,.75)); c=lerp(c,c*1.35+.02,wr*.6); r=.90-.05*g; m=np.zeros((N,N),f4)
        elif k==BRS: p_=smooth(level(.5*g+.35*s+.25*f,.36,.98))*.85; c=lerp(one((.235,.150,.066)),one((.058,.042,.025)),p_); r=.32+.28*p_; m=.92-.5*p_; h=(ff-.5)*.1
        else: c=s2l(c0[...,:3]); r=1-m0[...,3]; m=m0[...,0]; h=np.zeros((N,N),f4)
        col+=c.astype(f4)*w[...,None]; rough+=r*w; met+=m*w; hgt+=h*w
    tick('materials'); keep=W.get(KEEP,np.zeros((N,N),f4))
    for q in J['text']:                   # q: text or 'cross', axis, up, middle (share of the box), height in metres, colour, on which paint
        sign=q['text'] in('cross','heart'); m={'cross':cross,'heart':heart}[q['text']]() if sign else stencil(q['text']); ax=np.array(q['axis'],float); up=np.array(q['up'],float); rt=np.cross(up,ax)*q.get('flip',-1); mid=(lo+hi)/2+np.array(q['at'])*(hi-lo)/2; q=q if 'w' in q else dict(q,h=q['h']*(1 if q['h']<.0999 else (hi-lo)[1])); k=(m.shape[1]-(20 if sign else 40))/q['w'] if 'w' in q else m.shape[0]/q['h']*(1 if sign else 200/m.shape[0])
        d=P-mid.astype(f4); u=(d@rt.astype(f4))*k+m.shape[1]/2; v=m.shape[0]/2-(d@up.astype(f4))*k; z=cv2.remap(blur(m,1.5),u.astype(f4),v.astype(f4),cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT,borderValue=0); z=z*(F@ax.astype(f4)>.80)*(np.abs(d@ax.astype(f4))<q.get('deep',.2)); z=smooth(level(z,.35,.65))*smooth(level(.45*f+.25*ff+.45*s,.24,.44))*.90; bare=np.clip(met/.5,0,1); on=sum(W[x] for x in q['on']); z=z*on*(1-bare)*(1-np.clip(rst*2,0,1)); col=lerp(col,one(L8(*q['col']))*(.85+.25*g)[...,None],z*.92); rough=lerp(rough,.62,z*.8)
    # grime in the seams, a little dust on top, old soft shading of the sheet
    old=s2l(c0[...,:3]); G=grime*(1-keep); col=lerp(col,col*np.array((.36,.31,.25),f4)+.004,G*.85); rough=rough+(.80-rough)*G*.7; met=met*(1-.7*G); up=np.clip(F[...,1],0,1)*(.3+.7*smooth(level(g+.3*(f-.5),.35,.8)))*.16*(1-keep); col=lerp(col,one((.150,.136,.112)),up); rough=rough+(.9-rough)*up
    base=n0[...,:3]*2-1; nn=add_normal(base,slope(blur(hgt.astype(f4),.45),1.25*max(1.,N/2048*1.3)),1.); no=~al|(keep>.5); col[no]=old[no]; nn[no]=base[no]; smo=np.where(no,m0[...,3],np.clip(1-rough,.03,.9)); met=np.where(no,m0[...,0],np.clip(met,0,1)); O=OUT+name+'/'+name; a_=[c0[...,3:]] if c0.shape[2]==4 else []
    write(O+'_BaseColor.png',q8(np.dstack([l2s(np.clip(col,0,1))[...,::-1]]+a_))); write(O+'_Normal.png',q8(np.dstack([(nn*.5+.5)[...,::-1]]+([n0[...,3:]] if n0.shape[2]==4 else [])))); write(O+'_MetallicSmoothness.png',q8(np.dstack([met if m0[...,2].max()>0 else m0[...,2],met if np.allclose(m0[...,1],m0[...,0],atol=.02) else m0[...,1],met,smo])))
    import shutil; os.makedirs(GIVE+name,exist_ok=True); [shutil.copyfile(O+k,GIVE+name+'/'+name+k) for k in('_BaseColor.png','_Normal.png','_MetallicSmoothness.png')]; [shutil.copyfile(T_+name+'/'+name+k+'.meta',GIVE+name+'/'+name+k+'.meta') for k in('_BaseColor.png','_Normal.png','_MetallicSmoothness.png')]
    tick('writing'); print(name,N,'charts',len(C),'px/m %.0f'%ppm,'box',(hi-lo).round(3).tolist(),{k:'%.0f%%'%(100*w[inn].mean()) for k,w in W.items()},'%.0f s'%(time.time()-t0),flush=True)
def take(sc,nm,metres,N):
    q=FIT(nm,1024); yy,xx=np.mgrid[0:N,0:N].astype(f4); return {k:cv2.remap(q[k],((xx/sc/metres*1024)%1024).astype(f4),((yy/sc/metres*1024)%1024).astype(f4),cv2.INTER_LINEAR,borderMode=cv2.BORDER_WRAP) for k in('col','nor')}
def weave(P,F,al,N,mm):          # linen: threads over and under, laid on by the side the face looks to
    a=np.abs(F); k=a.argmax(-1); u=np.where(k==0,P[...,2],P[...,0])*1000/mm; v=np.where(k==1,P[...,2],P[...,1])*1000/mm; iu,iv=np.floor(u),np.floor(v); fu,fv=u-iu-.5,v-iv-.5; over=((iu+iv)%2)==0; ru=np.sqrt(np.clip(1-(fu*1.9)**2,0,1)); rv=np.sqrt(np.clip(1-(fv*1.9)**2,0,1)); top=np.where(over,ru*(.75+.25*np.cos(fv*np.pi)),rv*(.75+.25*np.cos(fu*np.pi))); low=np.where(over,rv,ru)*.45; h=np.maximum(top,low).astype(f4); return h*.9,h
if __name__=='__main__':
    for n in sys.argv[1:] or JOB: paint(n)
    credits(H+'held/tex/credits_%s.json'%(sys.argv[1] if len(sys.argv)>1 else 'all')); tick('credits')
