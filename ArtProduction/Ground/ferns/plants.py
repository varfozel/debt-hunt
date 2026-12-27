"""The parts of the sheet: which plant stands where. plants.py [ONLY]"""
from paint import *
GREEN,LIGHT,PALE=lin(52,75,43),lin(80,101,57),lin(142,152,104); STALK,SCALE=lin(104,100,62),lin(112,82,54)
cells={}
def cell(name,x,y,w,h): cells[name]=c=Cell(x,y,w,h); c.mid=None; c.parts=[]; return c
only=sys.argv[1:]
want=lambda n: not only or n in only

# Wood fern, Dryopteris. 1120 pixels are 66 cm.
if want('wood1'):
    c=cell('wood1',0,0,520,1120); w,h=c.w,c.h; p=Path([(w*.50,h-6),(w*.47,h*.70),(w*.52,h*.35),(w*.49,16)])
    frond(c,p,21,w*.462,GREEN,LIGHT,STALK,blade=.25,brown=.10); scales(c,p,0,.17,60,SCALE); holes(c,14); mottle(c,1); c.mid=p; print('wood1',round(time.time()-t0,1),flush=True)
if want('wood2'):
    c=cell('wood2',520,0,520,1120); w,h=c.w,c.h; p=Path([(w*.48,h-6),(w*.53,h*.68),(w*.49,h*.33),(w*.53,18)])
    frond(c,p,19,w*.452,GREEN*np.array((1.22,1.04,.90),np.float32),lin(106,108,54),STALK,blade=.27,brown=.34); scales(c,p,0,.18,60,SCALE); holes(c,34,(4,15)); mottle(c,5,.15,.5); c.mid=p; print('wood2',round(time.time()-t0,1),flush=True)
# The same with a tip that never quite unrolled: pale, with woolly scales.
if want('curl'):
    c=cell('curl',1040,0,460,1120); w,h=c.w,c.h; f=np.linspace(0,1,260); q=np.array(Path([(w*.50,h-6),(w*.53,h*.70),(w*.48,h*.42),(w*.46,h*.150)]).part(0,1,300)); g=math.atan2(*(q[-1]-q[-6])[::-1]); R=w*.105; turn=2*np.pi*1.30*f; r=R*(1-.80*f); d=np.stack([np.cos(g+turn),np.sin(g+turn)],1)*(r*2*np.pi*1.30/260)[:,None]
    p=Path([(0,0),(1,1)]); p.set(np.vstack([q,q[-1]+np.cumsum(d,0)])); cut=.865
    frond(c,p,17,w*.440,GREEN*1.04,LIGHT*.62+PALE*.38,STALK,blade=.24,until=cut,brown=.06,power=1.05,r=(6.5,3.6)); L=p.L
    for i in range(46):
        s=cut-.02+(1-cut+.02)*(i/46); x,y,g=p.at(s); k=1-i/60; leaflet(c,x,y,g-rng.uniform(.9,1.35),(30*k+8)*rng.uniform(.8,1.1),6*k+2.5,(LIGHT*.35+PALE*.65)*rng.uniform(.85,1.1),lobes=4,depth=.35,z=14); leaflet(c,x,y,g+rng.uniform(.8,1.2),12*k+5,4*k+2,PALE*rng.uniform(.7,1.),lobes=3,z=13)
    stem(c,p.part(cut-.03,1,90),4.6,2.4,PALE*.95,PALE*1.05,z=18); scales(c,p,cut,1,26,lin(168,132,86),(7,15)); scales(c,p,0,.17,50,SCALE); holes(c,8); mottle(c,9); c.mid=p; print('curl',round(time.time()-t0,1),flush=True)
# Last year's frond: brown, broken, half of its branches gone.
if want('dead'):
    c=cell('dead',1500,0,548,1120); w,h=c.w,c.h; p=Path([(0,0),(1,1)]); a=Path([(w*.40,h-6),(w*.37,h*.72),(w*.42,h*.47)]).part(0,1,220); b=Path([(w*.42,h*.47),(w*.56,h*.31),(w*.60,20)]).part(0,1,220); p.set(np.vstack([a,b[1:]]))
    frond(c,p,19,w*.400,lin(94,71,48),lin(122,94,66),lin(74,57,42),blade=.24,dead=1.,lost=.17,brown=.5,angles=(88,40),r=(5.6,1.2)); holes(c,40,(4,18),lin(70,48,30)); mottle(c,13,.24,.4,lin(70,50,34)); c.mid=p; print('dead',round(time.time()-t0,1),flush=True)

# Oak fern, Gymnocarpium: three triangular leaves on one thin stalk. 640 pixels are 23 cm.
def oak(c,col,tip,brown,seed,hole,spots):
    had=lambda: c.parts.append(c.a.copy())
    w,h=c.w,c.h; k=(w*.5,h*.640); stem(c,np.array([(w*.5,h-4),(w*.49,h*.82),k]),4.6,4.2,lin(96,74,44),lin(120,116,58),z=6); had()
    for side in (-1,1):
        q=(k[0],k[1]); e=(w*(.5+side*.455),h*.556); m=(w*(.5+side*.228),h*.628); frond(c,Path([q,m,e]),10,w*.178,col*rng.uniform(.92,1.05),tip,lin(118,112,56),blade=.24,first=.95,peak=.06,angles=(72,46),low=1.55,brown=brown,r=(3.6,1.0),power=1.05,full=.64); had()
    frond(c,Path([k,(w*(.5+rng.uniform(-.015,.015)),h*.40),(w*.5,14)]),13,w*.318,col,tip,lin(118,112,56),blade=.245,first=.97,peak=.05,angles=(76,48),low=1.35,brown=brown,r=(4.0,1.0),power=1.0,full=.64); had(); holes(c,hole,(3,10)); mottle(c,seed,.12,spots)
if want('oak1'): oak(cell('oak1',0,1120,640,928),lin(64,90,46),lin(96,117,62),.08,21,8,0); print('oak1',round(time.time()-t0,1),flush=True)
if want('oak2'): oak(cell('oak2',640,1120,640,928),lin(88,97,50),lin(112,109,58),.30,27,20,.4); print('oak2',round(time.time()-t0,1),flush=True)

# Cowberry, Vaccinium vitis-idaea. 464 pixels are 20 cm.
def berry(c,x,y,r,col):
    b=int(r)+7; x0,y0=int(x)-b,int(y)-b; Y,X=np.mgrid[0:2*b,0:2*b].astype(np.float32); X=(X+x0+.5-x)/r; Y=(Y+y0+.5-y)/r; e=np.hypot(X,Y*.96); a=np.clip((1-e)*r+.5,0,1); z=np.sqrt(np.clip(1-e*e,0,1)); k=.42+.62*z-.10*Y; col_=col*k[...,None]+(np.exp(-((X+.34)**2+(Y+.40)**2)/.028)*.30)[...,None]
    d=np.hypot(X-.18,Y-.62); m=fit(.30-d,0,.10)[...,None]; col_=col_*(1-m*.8)+lin(52,28,20)*m*.8; c.put(x0,y0,col_,a,16+r*z,.5,4)
def twig(c,seed,leaves,berries,lean,forks=1):
    w,h=c.w,c.h; r=np.random.default_rng(seed); p=Path([(w*.5,h-4),(w*(.5+lean*.35),h*.62),(w*(.5+lean),h*.16)]); ways=[(p,.10,1.,leaves,1.)]
    for i in range(forks):
        s=.24+.22*i+r.uniform(-.03,.03); x,y,g=p.at(s); d=(1 if (i+seed)%2 else -1); L=h*(.44-.10*i); ways.append((Path([(x,y),(x+math.cos(g+d*.60)*L*.5,y+math.sin(g+d*.60)*L*.5),(x+math.cos(g+d*.40)*L,y+math.sin(g+d*.40)*L)]),.18,1.,int(leaves*.58),.86))
    ends=[]
    for q,a,b,n,size in ways[::-1]:
        stem(c,q.part(0,.985,60),4.6*size,2.4*size,lin(104,60,40),lin(128,92,48),z=4); todo=[]
        for i in range(n):
            u=i/(n-1); s=a+(b-a)*u**.86; x,y,g=q.at(s); d=1 if i%2 else -1; spread=(1.16-.62*u**2)*r.uniform(.82,1.12); L=(88+34*math.sin(math.pi*min(1,u*.8+.2)))*size*r.uniform(.86,1.12); W=L*r.uniform(.255,.305); kind=r.random(); narrow=r.choice((1.,.86,.60),p=(.6,.25,.15)); todo.append((x,y,g+d*spread,L,W*narrow,kind,u))
        r.shuffle(todo)
        for i in range(max(2,n//4)):
            u=r.uniform(.12,.80); x,y,g=q.at(a+(b-a)*u); L=r.uniform(44,62)*size; todo.append((x,y,g+r.normal(0,.75),L,L*r.uniform(.40,.52),r.random()*.8+.2,.5))
        for x,y,g,L,W,kind,u in sorted(todo,key=lambda t:(t[6]>.8,t[4]/t[3]>.38)):
            col=lin(49,74,41)*r.uniform(.80,1.22)
            if u>.86: col=lin(76,99,50)*r.uniform(.9,1.1)      # the youngest are lighter
            if kind<.025: col=lin(112,44,34)*r.uniform(.8,1.2)       # some turn red
            elif kind<.11: col=lin(104,118,84)*r.uniform(.8,1.)     # the lower side
            stem(c,np.array([(x,y),(x+math.cos(g)*7,y+math.sin(g)*7)]),2.2,1.8,lin(118,82,50),z=5,shade=0)
            leaflet(c,x+math.cos(g)*5,y+math.sin(g)*5,g,L,W,col,lobes=0,sweep=r.uniform(-.09,.09),tip=1.22,blunt=.62,fold=.26,rib=.42,ribcol=lin(128,140,84),rim=.28,z=8+r.uniform(0,5),brown=.35 if r.random()<.12 else 0.,shade=.5)
        ends.append(q)
    c.mid=p
    if berries:
        q=ends[-1]; x,y,g=q.at(.90); side=r.choice((-1,1))
        for i in range(berries): u=i/max(1,berries-1); bx=x+side*(20+30*math.sin(u*2.6))+r.normal(0,5); by=y+6+72*u+r.normal(0,4); stem(c,np.array([(x,y+30*u),(bx,by-12)]),1.6,1.4,lin(150,70,50),z=10,shade=.2); berry(c,bx,by,r.uniform(15.5,19.5),lin(168,24,20) if r.random()>.2 else lin(196,70,44))
    mottle(c,seed+40,.10)
for i,(leaves,berries,lean,forks) in enumerate(((19,5,.03,1),(20,0,-.05,2),(19,7,-.02,1),(21,0,.06,1))):
    if want(f'berry{i+1}'): twig(cell(f'berry{i+1}',1280+384*(i%2),1120+464*(i//2),384,464),50+i,leaves,berries,lean,forks); print(f'berry{i+1}',round(time.time()-t0,1),flush=True)

# ---- together
C=np.zeros((N*K,N*K,3),np.float32); A=np.zeros((N*K,N*K),np.float32); Z=np.zeros((N*K,N*K),np.float32)
for n,c in cells.items(): x,y,w,h=[v*K for v in c.box]; C[y:y+h,x:x+w]=c.c; A[y:y+h,x:x+w]=c.a; Z[y:y+h,x:x+w]=c.z*c.a
gx=cv2.Sobel(cv2.GaussianBlur(Z,(0,0),.9),cv2.CV_32F,1,0,ksize=3)/8; gy=cv2.Sobel(cv2.GaussianBlur(Z,(0,0),.9),cv2.CV_32F,0,1,ksize=3)/8; soft=np.clip(cv2.erode(A,np.ones((3,3)))*1.,0,1); n=np.stack([-gx*.5*soft,gy*.5*soft,np.ones_like(gx)],-1); n/=np.linalg.norm(n,axis=2,keepdims=True)
half=lambda a,k=K: cv2.resize(a,(a.shape[1]//k,a.shape[0]//k),interpolation=cv2.INTER_AREA)
c,a=half(C),half(A); base=c.copy(); cover=a.copy(); lev=[(c,a)]
while lev[-1][0].shape[0]>1: lev.append((half(lev[-1][0],2),half(lev[-1][1],2)))
f=lev[-1][0]/max(1e-6,float(np.max(lev[-1][1])))
f=np.full((1,1,3),f.reshape(-1)[:3],np.float32) if f.size>=3 else np.zeros((1,1,3),np.float32)
for cc,aa in lev[::-1][1:]: f=cv2.resize(f,(cc.shape[1],cc.shape[0]),interpolation=cv2.INTER_LINEAR); k=np.clip(aa,0,1)[...,None]; f=cc+f*(1-k)     # colour runs on beyond the edge, no dark seam in the small copies
srgb=lambda x: np.where(x<=.0031308,x*12.92,1.055*np.clip(x,1e-9,1)**(1/2.4)-.055); rgb=np.clip(srgb(np.clip(f,0,1)),0,1)
cv2.imwrite(OUT+'fern_sheet.png',(np.dstack([rgb[...,::-1],np.clip(a,0,1)])*255+.5).astype(np.uint8)); m=half(n,K*2); m/=np.linalg.norm(m,axis=2,keepdims=True); cv2.imwrite(OUT+'fern_relief.png',((m[...,::-1]*.5+.5)*255+.5).astype(np.uint8))
info={}
for name,q in cells.items():
    x,y,w,h=q.box; al=a[y:y+h,x:x+w]; b=al>.35; rows=[(int(np.argmax(r)),int(w-1-np.argmax(r[::-1]))) if r.any() else (-1,-1) for r in b]; mid=None; hulls=[]
    if q.mid is not None:
        ys=(np.arange(h)+.5)*K; line=q.mid.q[:300] if name=='curl' else q.mid.q; o=np.argsort(line[:,1]); mid=(np.interp(ys,line[o,1],line[o,0])/K).round(1).tolist()
    for one,two in zip(q.parts,q.parts[1:]): m2=(cv2.resize(np.abs(two-one),(w,h),interpolation=cv2.INTER_AREA)>.35).astype(np.uint8); hulls.append(cv2.convexHull(cv2.findNonZero(m2))[:,0].tolist())
    info[name]=dict(box=q.box,rows=rows,mid=mid,hulls=hulls); print(name,'covers %.0f %% of its cell, mean colour'%(b.mean()*100),np.round(base[y:y+h,x:x+w].sum((0,1))/al.sum(),3))
json.dump(info,open(OUT+'outline.json','w')); g=np.where(((np.indices((N,N))//32).sum(0)%2)[...,None]>0,np.float32(.36),np.float32(.30)); show=srgb(np.clip(f*a[...,None]*1.6+g*g*(1-a[...,None]),0,1)); cv2.imwrite(OUT+'look.jpg',(np.clip(show,0,1)[...,::-1]*255).astype(np.uint8),[1,92]); print('done',round(time.time()-t0,1))
