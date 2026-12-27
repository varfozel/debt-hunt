# Second sculpt of the head, own design: low flat forehead with a keel, hollow temples, hard cheek bones, brow that hangs over the eyes, short deep muzzle, wolf's nose pad, hard snarl folds, tapered jaw with a chin.
# Head space as in apex/head.py (x right, y muzzle, z up, metres). Eyes, jaw hinge and jaw opening stay where the skeleton has them.
import os,sys,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
from kit import *; from head import JP,JM,jawp,jawi,EYE,ER,EDIR,ss
mm=lambda a:np.asarray(a,float)/1000; SH0=148; LIFT={1:(3.5,0.),-1:(-1.0,-5.)}          # lift of the lip over the fang and its shift, right and left are not alike
def short(y): t=y*1000-SH0; return y-.12*.5*(t+np.sqrt(t*t+14*14))/1000*(y>.05)          # the muzzle is 12 % shorter from the stop on (metres)
def shortj(y): t=y*1000-125; return y-.12*.5*(t+np.sqrt(t*t+14*14))/1000*(y>.05)
LU=np.array([(5,299,-11),(17,294.5,-10.5),(29,283,-7),(38,269,-1),(44,254,2.5),(48.5,238,-5),(52,218,-16),(55,195,-24),(59,165,-32),(66,130,-41),(74,98,-50),(81,66,-60)],float)
LL=np.array([(1,281,-67),(17,275,-66),(30,251,-66),(39,215,-69),(47,180,-74),(56,140,-81),(66,105,-88),(75,78,-90),(81,57,-83)],float)
def lipu(sg):               # upper lip of one side, mm
    d,sh=LIFT[sg]; p=LU.copy(); p[:,2]+=d*np.exp(-((p[:,1]-(256+sh))/20)**2); return p*[sg,1,1]
def place(h,low):           # shorter muzzle and jaw for the hard parts (teeth, tongue); h in head space, low = belongs to the lower jaw
    o=h.copy(); up=~low; o[up,1]=short(h[up,1]); o[up,0]*=np.interp(h[up,1],[.13,.17,.24,.27,.30,.33],[1,.96,.86,.90,.98,1.]); q=jawi(h[low]); q[:,0]*=np.interp(q[:,1],[.09,.15,.20,.24,.262,.292],[1,.95,.90,.92,.96,1.0]); q[:,1]=shortj(q[:,1]); o[low]=jawp(q); return o
def nosepad(S):
    def tube(p,ra,rb=None,rd=None,up=(0,0,1),k=8.,**q): S.tube(mm(p),mm(ra),None if rb is None else mm(rb),up=up,k=k/1000,rd=None if rd is None else mm(rd),**q)
    def ell(c,r,R=None,k=8.,**q): S.ell(mm(c),mm(r),R,k=k/1000,**q)
    g=lambda k,op='u':S.group(k/1000,op)
    # ---- nose pad: set into the end of the muzzle, wide above and narrow below, top edge hangs over; nostrils are commas that wrap round to the sides
    g(1.4); tube([(0,286,37),(0,298,37),(0,307.5,36.5)],[19,21.5,18.5],[11,12.5,12],[10,11,10],e=2.4,k=2,mir=False,sub=6); tube([(-16,300.5,43.5),(-8,309,47),(0,312.2,48),(8,309,47),(16,300.5,43.5)],[3.8,4.8,5.2,4.8,3.8],[3.6,4.3,4.7,4.3,3.6],k=7,mir=False)
    ell((0,302,24),(12.5,9.5,10),k=7,mir=False); ell((0,302,14),(6.8,8,9),k=6,mir=False); tube([(7,309.5,25.5),(14.5,305.5,25),(19.5,297.5,26.5),(20,288,30)],[3.0,3.5,3.0,1.2],[3.0,3.5,3.2,1.4],k=5)                  # foot of the pad, wing under each nostril
def nose_only(): S=Sculpt(); nosepad(S); return S
def sculpt(neck=True):
    S=Sculpt(); jt=JP-JM@JP; rng=np.random.default_rng(12)
    def tube(p,ra,rb=None,rd=None,up=(0,0,1),k=8.,**q): S.tube(mm(p),mm(ra),None if rb is None else mm(rb),up=up,k=k/1000,rd=None if rd is None else mm(rd),**q)
    def ell(c,r,R=None,k=8.,**q): S.ell(mm(c),mm(r),R,k=k/1000,**q)
    g=lambda k,op='u':S.group(k/1000,op)
    # ---- skull
    g(20); tube([(0,y,z) for y,z in((-165,30),(-110,40),(-40,40),(20,34),(60,28),(95,22),(125,17),(150,13),(178,9))],[64,90,95,84,79,74,64,53,45],[58,74,71,69,66,62,55,50,46],[85,100,98,80,62,50,44,40,37],e=2.35,k=18,mir=False,sub=5)
    ell((50,-48,77),(44,74,33),rot('y',16),k=22)                                                                                    # temple muscle
    tube([(0,-170,88),(0,-90,114),(0,-20,112),(0,35,103),(0,78,92),(0,108,80)],[7,8,7.5,6.5,5,3.5],[9,10,9.5,8.5,6.5,4],k=13,mir=False)      # keel
    g(16); tube([(0,84,72),(0,112,64)],[66,50],[22,18],[18,14],e=2.2,k=14,mir=False); ell((58,80,71),(16,32,15),rot('z',30),k=14)                                # plate of the forehead that carries the brow
    g(16,'s'); ell((94,18,70),(15,42,20),rot('z',8),k=14)                                             # hollow temple
    g(14); ell((58,138,0),(17,34,22),rot('z',12),k=12); tube([(60,146,-10),(73,108,-18),(84,70,-26),(91,32,-32)],[14,17,18,17],[17,21,24,24],up=(0,0,1),k=12); ell((77,86,42),(11,24,20),rot('z',14),k=11)             # flesh of the cheek
    g(11); tube([(56,131,16),(74,113,15),(90,82,14),(101,38,13),(103,-10,20),(90,-58,34)],[9,11.5,13,14,13,9],[8.5,9.5,9.5,9.5,9.5,8],up=(.45,0,1),k=9)  # cheek bone
    g(12); ell((91,-2,-34),(22,36,44),rot('x',18),k=14); ell((86,-24,-82),(20,30,40),rot('x',28),k=14); ell((90,20,-4),(16,24,20),k=10)                                                   # jaw muscle
    # ---- muzzle: a block with a flat narrow bridge
    g(12); tube([(0,140,14),(0,175,10),(0,215,8),(0,250,6),(0,266,5),(0,276,4)],[53,46,41.5,40,36,31],[32,30,28,26,24,22],[40,36,33,30,25,20],e=2.3,k=10,mir=False,sub=5); tube([(0,134,26),(0,170,21),(0,210,18.5),(0,250,16.5),(0,268,14.5),(0,277,13.5)],[41,37,34.5,33.5,31,28],[33,31,30,28,26,24],[20]*6,e=2.0,k=9,mir=False,sub=5)
    tube([(0,116,68),(0,136,62.5),(0,160,58.5),(0,198,55),(0,245,51.5),(0,278,47),(0,290,45)],[34,29,23,17.5,16,16,15],[11,9.5,8.5,8.5,8.5,8.5,8.5],[14]*7,e=2.8,k=9,mir=False,sub=5)
    ell((36.5,257,-3),(12.5,16,25),k=9); ell((0,277,18),(31.5,25.5,27),k=11,mir=False,e=2.15); ell((0,282,2),(28,18,16),k=11,mir=False); tube([(52,196,-6),(55,165,-10),(62,130,-18)],[12,13,13],[18,20,20],up=(0,0,1),k=10)      # front of the lip, side wall                                                                                             # root of the fang
    g(10,'s'); ell((57,206,27),(10,34,11),rot('z',7),k=11); ell((108,72,-14),(10,22,9),rot('z',20),k=13)                                          # hollow along the muzzle, hollow under the cheek bone
    # ---- brow: low inside, high outside, far in front of the eye
    g(20); ell((30,84,79),(38,52,18),rot('x',-13),k=18); tube([(24,124,64),(44,102,71),(60,70,74),(74,30,62)],[17,19,20,18],[11,12,14,14],k=18)          # forehead and temple rise to the ridge from behind: no step, no knob
    g(8); tube([(11,147,55),(23,141,59),(36,130.5,62),(48.5,113,64.5),(58,88,65),(66,50,59)],[9,11.5,12,11,10.5,11],[8,8.4,8.2,7.8,8.4,10],[9,10.5,11.5,11.5,10.5,8],k=16,up=(0,-.25,1)); ell((0,142,60),(13,14,11),k=10,mir=False)
    tube([(37,136,50),(35,158,43),(36,186,34),(39,212,24)],[5.5,6.0,5.5,3],[5,5,4.5,2.5],k=5)                                                       # hard edge above the tear line
    tube([(50,152,20),(50.5,186,11),(49,226,-1)],[8,10,7],[8,9,7],up=(1,0,.4),k=8)
    # ---- lower jaw
    S.push(JM,jt); g(12); tube([(84,-40,-92),(76,22,-98),(63,92,-95),(49,165,-89),(36,222,-85),(23,256,-83)],[17,17,15,13,12,12],[44,32,20,14,11,11],[46,38,27,17,13,16],k=11,sub=7)
    ell((0,260,-87),(25,18,20),k=12,mir=False); ell((0,267,-97),(15,12.5,13),k=8,mir=False); tube([(0,-70,-128),(0,20,-120),(0,110,-100),(0,210,-86)],[62,56,42,25],[15,14,13,12],k=16,mir=False); tube([(77,-14,-132),(66,55,-123),(51,128,-107),(35,198,-94)],[8.5,8,6.5,4],k=7); S.pop()
    # ---- inside of the mouth, gums with the roots of the teeth
    g(5,'s'); tube([(0,-75,-100),(0,0,-80),(0,70,-66),(0,150,-56),(0,224,-53),(0,268,-53)],[28,42,49,36,28,20],[24,25,24,21.5,18.5,13.5],[24,26,26,22,17,12],k=4,mir=False)
    S.push(JM,jt); tube([(0,-40,-80),(0,50,-74),(0,138,-68),(0,208,-66),(0,240,-65)],[38,49,34,22,15],[26]*5,[24,26,25,20,11],k=4,mir=False); S.pop()
    g(4); T=np.array([(4,293,8.5),(14,289,9),(23,280,10),(31.5,253,14.5),(35,214,11),(37,192,11.2),(41,168,12),(48,138,13.5),(58,111,11)],float); tube(np.c_[T[:,0],T[:,1],np.full(9,-36.)],T[:,2]*.95,T[:,2]*1.1,k=6,sub=3); tube(np.c_[T[:7,0]*.98,T[:7,1]-1,np.full(7,-20.)],T[:7,2]*.92,np.full(7,15.),k=6,sub=3)
    tube([(30,254,-34),(33.5,250,-18),(36.5,243,-4)],[8.5,8,4],k=4)                                                                    # the root of the fang shows through the gum
    for x,y,r in T: ell((x*1.03,y,-38),(r*.72,r*.82,19 if r<14 else 25),k=4)
    S.push(JM,jt); T=np.array([(4,272,8),(12,269,8.5),(20,263,9.5),(28.5,246,12.5),(32,203,10.5),(35,180,10.8),(39,157,11.5),(46,129,13),(57,102,10.5)],float); tube(np.c_[T[:,0],T[:,1],np.full(9,-75.)],T[:,2]*.95,T[:,2]*1.1,k=6,sub=3); [ell((x*1.02,y,-69.5),(r*.72,r*.8,13 if r<12.5 else 20),k=5) for x,y,r in T]; S.pop()
    # ---- lips
    for sg in(1,-1):
        g(6); p=lipu(sg); q=S.snap(mm(p),.0012,10); q=np.where((np.abs(p[:,0])<12)[:,None],mm(p),q); S.tube(q,mm([5,6.5,7.6,8,8,7.4,7.4,8,8.4,8.4,8,6.5]),mm([5.5,6.8,7.4,7.2,7,7,7.4,8.2,8.8,9,8.6,7]),k=.005,mir=False,sub=5)
        S.push(JM,jt); g(6); S.tube(mm(LL*[sg,1,1]),mm([6.5,7.4,7.6,7.8,8.2,9,10,10,8]),mm([6.6,7.6,8,8.4,9.2,10.6,12,11.5,8.5]),k=.0035,mir=False,sub=5); S.pop()
        # corner of the mouth dragged back, three hard pleats behind it
        g(12); a=lambda p:S.w(mm(p)); b=lambda p:jawp(mm(p)); S.tube([a((sg*79,94,-38)),a((sg*86,52,-62)),b((sg*80,42,-90)),b((sg*73,34,-112))],mm([18,28,30,20]),mm([8,9,9,8]),up=(1,0,0),k=.010,mir=False,raw=True)
        U,W=mm((sg*92,64,-56)),b((sg*90,56,-81)); W=W+mm((sg*4,0,0)); pp=np.array((0,-.848,.53)); arc=lambda a_,e0,e1: np.array([U*(1-e)+W*e+pp*(a_+9.5*(1-(2*e-1)**2))/1000 for e in np.linspace(e0,e1,8)])
        g(5); [S.tube(S.snap(arc(a_,.10,.90),-.0032,14),mm(np.array([.4,.8,1,1,1,1,.8,.4])*r),k=.003,mir=False,sub=5) for a_,r in((7,5.6),(17,6.2),(27,5.6))]
        g(1.8,'s'); [S.tube(S.snap(arc(a_,.08,.92),.0006,14),mm(np.array([.3,.8,1,1,1,1,.8,.3])*r),k=.0018,mir=False,sub=5) for a_,r in((2,2.0),(12,2.5),(22,2.3),(32,1.7))]
        # ---- snarl: rolls of skin from the bridge down and forward to the lifted lip, with a hard crease between them
        g(2.6)
        for i,(l,w) in enumerate((([(13,170,60),(26,177,50),(36.5,192,33),(43,210,14),(47,226,0)],5.6),([(12,187,60),(24,194,50),(34,208,34),(41,224,17),(45,238,4)],6.4),([(11.5,205,59),(22.5,212,50),(31.5,225,35),(38.5,240,19),(42.5,251,7)],6.6),([(11,224,57),(21,231,48),(29,243,34),(35.5,256,20),(39,264,9)],6.0),([(11,243,54.5),(19.5,250,46),(26.5,261,32),(31.5,272,18)],5.0))):
            p=np.array(l,float); p[:,1]+=rng.normal(0,1.4,len(p))+(0 if sg>0 else rng.normal(0,2)); q=S.snap(mm(p*[sg,1,1]),-.0022,10); r=np.interp(np.linspace(0,1,len(q)),[0,.25,.6,.88,1],[.40,.95,1.06,.92,.5])*w*rng.uniform(.9,1.1); S.tube(q,mm(r),mm(r),k=.0016,mir=False,sub=5)
        for l,w in(([(33,133,29),(48,131,25),(62,122,25)],4.4),([(38,146,21),(54,139,16),(70,124,15)],5.0),([(8.5,150,62),(11.5,134,75),(11,112,86)],4.2)): q=S.snap(mm(np.array(l,float)*[sg,1,1]),-.0016,10); S.tube(q,mm([w*.5,w,w*.45]),k=.0018,mir=False,sub=6)      # under the eye; frown between the brows
    # ---- tear line and cuts
    g(2.2,'s'); tube([(35,127.5,42),(33.5,148,36),(37,172,26),(42,194,16)],[3.0,3.0,2.6,1.2],k=2)
    for y,w in((284,10),(274,11.5),(263,12),(251,10.5)): q=S.snap(mm([(-w,y-4,62),(-w*.5,y-.5,63),(0,y+1,63),(w*.5,y-.5,63),(w,y-4,62)]),.0003,12); S.tube(q,mm([.4,1.0,1.25,1.0,.4]),k=.0014,mir=False,sub=5)       # short wrinkles behind the nose
    nosepad(S)
    q=S.snap(mm([(7.6,330,37),(11.5,328,36),(17,322,33),(23,311,30.5),(28,300,30),(29,291,32.5)]),.0002,16); g(1.6,'s'); S.tube(q,mm([2.5,3.5,3.0,2.3,1.7,.6]),mm([3.0,3.8,3.0,2.2,1.6,.6]),k=.002,sub=6); ell((10.4,305,36),(3.3,9,3.9),rot('z',-24),k=2.5)
    q=S.snap(mm([(0,330,44),(0,330,32),(0,328,20),(0,322,9),(0,318,0),(0,315,-13)]),.0004,14); S.tube(q,mm([.7,1.5,1.9,2.0,1.9,1.4]),k=.0016,mir=False,sub=6)
    # ---- the socket opens again after the folds; the ball fills it
    E3=np.stack([unit(np.cross(EDIR,(0,0,1))),EDIR,unit(np.cross(np.cross(EDIR,(0,0,1)),EDIR))],1); g(3,'s'); S.ell(EYE+EDIR*.0150+mm((-1,0,-2.5)),mm((25.5,17,12)),E3@rot('y',-17),k=.004); g(2); S.ell(EYE+EDIR*-.0008,ER*1.02,k=.002)
    if neck: g(28); tube([(0,-100,10),(0,-180,12),(0,-290,5)],[92,112,135],[90,105,125],mir=False)
    return S
