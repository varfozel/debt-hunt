# New clouds. Same inputs, same three answers: how much of the sky they cover, how lit they are, how thick.
def lumps(p):
    # One round lump per square, never wider than .7, so the four nearest squares are enough. The higher one stands in front.
    c=np.floor(p-.5); f=p-c; best=np.zeros(p.shape[:-1],np.float32)
    for j in(0,1):
        for i in(0,1):
            h=hash21(c+np.array([i,j],np.float32)); r=np.stack([i+.2+.6*h,j+.2+.6*fr(h*61.7)],-1)-f; best=np.maximum(best,1-(r*r).sum(-1)/.49*(1.15-.3*fr(h*17.3)))
    return best
def dens(p,fine=True):
    m=noise(p*.55+5.3)*.60+noise(turn(p)*1.17+2.1)*.40
    q=p+(np.stack([noise(p*1.3+11.7),noise(p*1.3+31.1)],-1)-.5)*.30
    t=m*.62+lumps(q*1.35)*.17+lumps(turn(q)*2.7+4.4)*.13
    if fine: t=t+lumps(turn(turn(q))*5.6+8.8)*.07+lumps(q*11.3+3.3)*.035
    else: t=t+.052
    return t
MU,SD=.53,.120
def new2(d,y,L,h,drift):
    uv=d[...,[0,2]]*np.array([2.5,2.9],np.float32)/(y+.46)[...,None]+drift*np.array([1,.35],np.float32); p=uv*.8
    k=lambda t: (t-MU)/SD*.115+.50
    t=k(dens(p)); e=1-h['cover']; l=L[[0,2]]/max(.35,np.hypot(L[0],L[2]))
    c=smooth(e-.05,e+.09,t)
    n=k(dens(p+l*.13,False)); a=t-n
    core=sat((t-e-.05)*2.6)
    relief=sat(.80+a*2.6-core*.55)
    return c,relief,t

def sheet_(d,y,L,h,drift,size,near,far,soft,dark):
    uv=d[...,[0,2]]*np.array([2.5,2.9],np.float32)/(y+.46)[...,None]+drift*np.array([1,.35],np.float32); p=uv*size
    k=lambda t: (t-.545)*1.05+.50
    m=lambda p: noise(p*.55+5.3)*.60+noise(turn(p)*1.17+2.1)*.40
    t=k(dens(p)); e=1-h['cover']; l=L[[0,2]]/max(.35,np.hypot(L[0],L[2]))
    crisp=smooth(e-.05,e+.10,t); veil=smooth(e-.17,e+.22,t); c=lerp(veil,crisp,1-soft)
    a=t-k(dens(p+l*.12,False)); b=m(p)-m(p+l*.55)
    core=sat((t-max(e,.36)-.04)*2.6)
    relief=sat(.74+a*near+b*far-core*dark)
    return c,relief,t
def new3(d,y,L,h,drift): return sheet_(d,y,L,h,drift,1.0,5.0,1.1,.22,.50)
def new4(d,y,L,h,drift): return sheet_(d,y,L,h,drift,1.0,7.5,1.6,.15,.62)

def last_(d,y,L,h,drift,base,near,far,dark,soft=.18,off=.505,gain=1.12):
    uv=d[...,[0,2]]*np.array([2.5,2.9],np.float32)/(y+.46)[...,None]+drift*np.array([1,.35],np.float32); p=uv
    k=lambda t: (t-off)*gain+.50
    m=lambda p: noise(p*.55+5.3)*.60+noise(turn(p)*1.17+2.1)*.40
    t=k(dens(p)); e=1-h['cover']; l=L[[0,2]]/max(.35,np.hypot(L[0],L[2]))
    c=lerp(smooth(e-.17,e+.22,t),smooth(e-.05,e+.10,t),1-soft)
    a=t-k(dens(p+l*.12,False)); b=m(p)-m(p+l*.55)
    relief=sat(base+a*near+b*far-sat((t-max(e,.36)-.02)*2.2)*dark)
    return c,relief,t
def new5(d,y,L,h,drift): return last_(d,y,L,h,drift,.80,6.0,1.5,.85)
def new6(d,y,L,h,drift): return last_(d,y,L,h,drift,.92,8.0,2.0,1.15)
# As it stands in Overcast.shader now (md5 28ed3ed2). final0 is the first version of the evening (82962cc3), without the darker storm.
def final0(d,y,L,h,drift): return last_(d,y,L,h,drift,.82,7,1.8,.95,off=.543)
def final(d,y,L,h,drift): return last_(d,y,L,h,drift,.82-.3*float(np.clip(h['cover']*3-1.8,0,1)),7,1.8,.95,off=.543)
# A closed storm sky was flat where it is thickest: the dark underneath had used up the whole range. Less of it there, so the lumps stay visible.
def storm(base,dark):
    def f(d,y,L,h,drift): k=float(np.clip(h['cover']*3-1.8,0,1)); return last_(d,y,L,h,drift,.82-base*k,7,1.8,.95-dark*k,off=.543)
    return f
closed=storm(.24,.50); closed2=storm(.32,.62)
