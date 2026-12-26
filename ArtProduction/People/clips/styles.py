"""Numbers of every gait and how each person differs. The published curves in REF are only drawn next to ours."""
BASE={}
BASE['Walk']=dict(speed=4.,duty=.35,bounce=.8,dors=21.,kic=20.,kto=20.,plant=-15.,start=(-.05,-.17,.4,-52.),
 ppitch=(6.,1.2,.10),tpitch=(12.,1.5,.10),gaze=(5.,1.),fore_neck=9.,flex=(-7.,22.),elbow=(55.,12.),abd=(18.,3.),shrug=(6.,7.),circ=2.6)
BASE['Run']=dict(speed=7.,duty=.245,bounce=.95,dors=23.,kic=24.,kto=17.,plant=-22.,ic=3.,flat=.16,pw=1.8,start=(-.05,-.17,.35,-56.),
 k=((.12,46.),(.27,90.),(.42,109.),(.56,103.),(.72,68.),(.86,33.),(.94,22.)),a=((.13,-22.),(.29,-3.),(.46,30.),(.62,52.),(.75,57.),(.88,45.)),f=((.20,-20.),(.45,-8.),(.75,3.)),follow=.3,circ=2.5,land=(1.3,1.1),clear=.05,
 pyaw=(8.,-.10),ppitch=(9.,1.6,.09),proll=(5.,.12),tyaw=(10.,.02),tpitch=(16.,2.,.09),troll=(3.,.12),gaze=(3.,1.2),fore_neck=6.,
 flex=(-10.,36.),elbow=(88.,15.),elag=.10,abd=(20.,4.),turn=(12.,13.),pron=(10.,8.),wrist=(4.,9.),curl=.62,shrug=(8.,6.),grf=(1.,.06,0.))
BASE['WalkSlow']=dict(speed=1.8,duty=.60,bounce=1.,grf=(1.,.03,.60),dors=13.,kic=8.,kto=33.,plant=-17.,ic=18.,flat=.13,pw=2.1,start=(-.035,-.12,.5,-68.),land=(.35,.35),clear=.022,
 k=((.28,60.),(.50,52.),(.70,29.),(.87,10.)),a=((.25,6.),(.50,21.),(.70,29.),(.87,31.)),f=((.15,-15.),(.38,-3.),(.65,2.)),circ=2.2,toeup=8.,
 pyaw=(5.5,0.),ppitch=(4.,1.,.08),proll=(4.,.14),tyaw=(4.,.02),tpitch=(9.,1.,.08),troll=(1.6,.2),gaze=(7.,.8),fore_neck=10.,flex=(-3.,15.),elbow=(24.,8.),abd=(17.5,1.),turn=(8.,4.),lag=.04,elag=.10,curl=.40,shrug=(6.,7.),jolt=.8)
BASE['CrouchWalk']=dict(speed=2.,duty=.57,bounce=.5,grf=(1.,0.,.2),dors=28.,kic=64.,kto=66.,plant=0.,ic=-10.,mid=-13.,flat=.25,pw=1.8,start=(-.24,-.16,.45,-50.),land=(.2,.3),clear=.035,
 k=((.25,90.),(.50,102.),(.75,90.)),a=((.30,32.),(.58,60.),(.80,67.)),f=((.25,-4.),(.6,6.)),circ=3.,toeup=4.,
 pyaw=(6.,-.02),ppitch=(15.,1.,.1),proll=(3.,.14),tyaw=(4.,.02),tpitch=(41.,1.2,.1),troll=(2.5,.18),gaze=(4.,.5),fore_neck=4.,
 flex=(-2.,10.),elbow=(70.,8.),abd=(18.,2.),turn=(10.,5.),lag=.04,pron=(25.,5.),wrist=(-8.,4.),curl=.38,shrug=(9.,10.),jolt=.6)
BASE['PullCart']=dict(speed=2.6,duty=.525,bounce=.75,grf=(1.,0.,.20),dors=19.,kic=30.,kto=16.,plant=-20.,ic=6.,flat=.16,pw=1.9,start=(-.08,-.30,.35,-62.),land=(.3,.4),clear=.025,
 k=((.30,66.),(.50,72.),(.72,58.),(.90,36.)),a=((.25,-6.),(.52,22.),(.75,40.),(.89,39.)),f=((.2,-14.),(.5,0.)),circ=2.,
 pyaw=(6.,-.02),ppitch=(15.,1.5,.06),proll=(3.5,.14),tyaw=(2.5,.02),tpitch=(30.,2.,.06),troll=(3.,.2),gaze=(10.,1.),fore_neck=4.,share=((.40,.62,.70),(.32,.20,.18)),shrug=(4.,-4.),arms='cart',curl=.80,jolt=.8)
BASE['WalkBack']=dict(speed=4.,dir=180.,duty=.40,bounce=.7,dors=22.,kic=46.,kto=28.,plant=-10.,ic=-24.,mid=-4.,flat=.40,pw=1.6,start=(-.09,-.02,.55,-16.),land=(.5,.5),clear=.035,
 k=((.25,58.),(.46,76.),(.68,70.)),a=((.28,-32.),(.56,-5.),(.80,8.)),f=((.3,-6.),(.7,-14.)),circ=2.,toeup=2.,width=.07,toe=8.,
 pyaw=(-4.,0.),ppitch=(9.,1.,.1),proll=(3.5,.15),tyaw=(-3.5,0.),tpitch=(12.,1.2,.1),troll=(2.,.18),gaze=(3.,.8),fore_neck=8.,flex=(10.,9.),flexd=(0,0),elbow=(66.,7.),abd=(24.,3.),turn=(8.,4.),lag=.5,curl=.40,shrug=(8.,6.))
_S=dict(speed=4.,hipoff=.85,duty=.355,bounce=.75,dors=20.,kic=26.,kto=26.,plant=-10.,ic=4.,flat=.2,pw=1.9,start=(-.06,-.10,.45,-40.),land=(.4,.6),clear=.035,width=.062,toe=9.,
 k=((.28,66.),(.46,80.),(.63,72.),(.80,44.)),a=(),f=((.3,-10.),(.6,-4.)),circ=4.,pyaw=(5.,-.04),ppitch=(6.,1.,.1),proll=(3.5,.15),tyaw=(3.5,.02),tpitch=(10.,1.3,.1),troll=(2.,.18),share=((.45,.62,.80),(.28,.20,.12)),
 gaze=(4.,.8),fore_neck=8.,flex=(0.,16.),elbow=(62.,9.),abd=(20.,3.),turn=(9.,6.),curl=.42,shrug=(7.,6.))
BASE['StrafeLeft']={**_S,'dir':90.,'pface':46.,'tface':12.,'hface':3.}
BASE['StrafeRight']={**_S,'dir':-90.,'pface':-46.,'tface':-12.,'hface':-3.,'seed':2}
BASE['CollectorWalk']={**BASE['WalkSlow'],'speed':1.3,'duty':.635,'bounce':.48,'start':(-.02,-.06,.55,-60.),'tpitch':(3.,.8,.08),'ppitch':(2.,.8,.08),'gaze':(2.,.5),'fore_neck':6.,'flex':(-3.,10.),'elbow':(20.,5.),'jolt':.6,'shrug':(2.,2.)}
FRAMES=dict(Walk=(82,83,71,76,86),Run=(67,68,60,64,70),WalkSlow=(112,113,99,106,118),CrouchWalk=(98,98,84,90,100),PullCart=(84,85,73,79,88),WalkBack=(65,66,56,60,68),StrafeLeft=(70,70,61,65,72),StrafeRight=(70,70,61,65,72),CollectorWalk=(140,)*5)
IDS=('d1','d2','d3','d4','col')
def scale(t,f,i=1): t=list(t); t[i]=t[i]*f; return tuple(t)
def shift(t,d,i=0): t=list(t); t[i]=t[i]+d; return tuple(t)
def get(clip,who):
    c=dict(BASE[clip]); c['frames']=FRAMES[clip][IDS.index(who)]; c['seed']=c.get('seed',1)*10+IDS.index(who); import gait; c={**gait.DEF,**c}; sw=c['arms']=='swing'
    if who=='d1':     # heavy, sixty, belly and rucksack: rolls from foot to foot, lands hard, arms held off the body, a stiff right hip
        c.update(width=c['width']+.026,toe=c['toe']+5,bounce=c['bounce']*.88,proll=scale(c['proll'],1.35,0),troll=scale(c['troll'],1.9,0),abd=shift(c['abd'],5),jolt=c['jolt']*1.35,land=scale(c['land'],1.3),k=tuple((u,v*.95) for u,v in c['k']),asym=.010,dutyd=.007,toed=-2.,fore_neck=c['fore_neck']+2,life=1.)
        if clip=='PullCart': c.update(pyaw=scale(c['pyaw'],.5,0),proll=scale(c['proll'],.75,0),shaftx=.302)
        if clip=='StrafeRight': c.update(start=(-.09,-.10,.45,-40.))      # from the usual start the solver stays where it is, with the left leg 17 mm too short at the landing
        if sw: c.update(flex=scale(c['flex'],.80),elbow=shift(c['elbow'],-5),curl=c['curl']+.05,abdd=(1.5,0))
    if who=='d2':     # tall, lean, young: long loose arms, head hangs forward, hands lag behind
        c.update(fore_neck=c['fore_neck']+6,tpitch=shift(c['tpitch'],1.5),life=1.15,asym=-.004,toed=1.5)
        if sw: c.update(flex=scale(c['flex'],1.08),wrist=scale(c['wrist'],1.35),elag=c['elag']+.02,flexd=(1.5,-2.))
    if who=='d3':     # short, sturdy, near fifty: quick compact steps, elbows bent, leans into it, satchel on the right hip keeps that arm out
        c.update(width=c['width']+.008,pyaw=scale(c['pyaw'],1.2,0),troll=scale(c['troll'],1.35,0),tpitch=shift(c['tpitch'],2.),toe=c['toe']+2,jolt=c['jolt']*1.1,asym=.006)
        if sw: c.update(elbow=shift(c['elbow'],9),flex=scale(c['flex'],.86),abd=shift(c['abd'],3),abdd=(-1.,0),flexd=(0,2.))
        if clip=='PullCart': c.update(beside=.055)      # the satchel needs room between her hip and the right shaft
    if who=='d4':     # young woman: light, narrow track, more hip, shoulders drawn up against the cold
        c.update(width=c['width']+.004 if clip.startswith('Strafe') else max(c['width']-.006,.04),toe=c['toe']-4,proll=scale(c['proll'],1.2,0),pyaw=scale(c['pyaw'],1.15,0),shrug=shift(c['shrug'],3),life=1.1,asym=-.006,jolt=c['jolt']*.9)
        if sw: c.update(elbow=shift(c['elbow'],6),turn=shift(c['turn'],2),abd=shift(c['abd'],2))
    if who=='col' and sw:     # the ledger on the left hip: that arm swings outside it and less
        c.update(abd=shift(c['abd'],3.5),abdd=(c['abdd'][0]+3.5,c['abdd'][1]),flexd=(c['flexd'][0],c['flexd'][1]-3.))
    return c
REF={}
REF['Walk']=dict(hip=[(0,42),(10,37),(20,22),(30,8),(36,2),(40,0),(50,8),(60,26),(70,45),(80,54),(90,50),(100,42)],
 knee=[(0,16),(8,35),(14,43),(20,42),(30,26),(36,20),(45,42),(55,74),(62,89),(68,93),(75,83),(85,48),(93,20),(97,13),(100,16)],
 ankle=[(0,8),(5,6),(10,14),(17,22),(25,16),(33,-8),(38,-20),(45,-16),(55,-2),(65,5),(80,6),(100,8)])
REF['Run']=dict(hip=[(0,48),(10,30),(20,8),(27,0),(33,-2),(42,12),(52,40),(62,64),(70,73),(80,70),(90,58),(100,48)],
 knee=[(0,24),(7,40),(12,44),(20,28),(26,20),(35,52),(45,95),(52,112),(58,114),(68,95),(80,52),(90,24),(95,18),(100,24)],
 ankle=[(0,6),(10,24),(20,2),(28,-24),(36,-18),(50,-4),(65,4),(85,4),(100,6)])
REF['WalkSlow']=dict(hip=[(0,30),(10,26),(20,17),(30,7),(40,-2),(50,-9),(55,-9),(62,-3),(70,10),(80,25),(88,32),(95,32),(100,30)],
 knee=[(0,5),(7,15),(13,19),(20,16),(30,8),(40,6),(50,12),(57,28),(62,42),(68,57),(73,62),(80,52),(88,24),(95,4),(98,2),(100,5)],
 ankle=[(0,0),(6,-7),(12,-2),(25,5),(40,10),(47,11),(55,-2),(62,-18),(68,-12),(78,0),(90,1),(100,0)])
