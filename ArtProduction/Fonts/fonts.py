# Makes the game's three fonts from the free Inter that ships with Blender (SIL Open Font License 1.1):
#   DebtHunt-Text.ttf (weight 430), DebtHunt-Strong.ttf (weight 680), DebtHunt-Stamp.ttf (weight 850, narrow, worn like a rubber stamp)
# look/fonts/Inter.raw is the unpacked WOFF2 stream, Inter.json its table list.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import json,struct,math,os,random,sys
S=(DH_WORK + '/look/fonts/'); OUT=sys.argv[1] if len(sys.argv)>1 else (DH_WORK + '/work/fonts/Assets/Campaign/Resources/Fonts/'); os.makedirs(OUT,exist_ok=True)
raw=open(S+'Inter.raw','rb').read(); T={}; o=0
for t in json.load(open(S+'Inter.json')): T[t['tag']]=raw[o:o+t['len']]; o+=t['len']
u16=lambda b,p:struct.unpack_from('>H',b,p)[0]; i16=lambda b,p:struct.unpack_from('>h',b,p)[0]; u32=lambda b,p:struct.unpack_from('>I',b,p)[0]
class R:
    def __init__(s,b): s.b=b; s.p=0
    def u8(s): s.p+=1; return s.b[s.p-1]
    def u16(s): s.p+=2; return u16(s.b,s.p-2)
    def i16(s): s.p+=2; return i16(s.b,s.p-2)
    def v(s):
        c=s.u8()
        return s.u16() if c==253 else s.u8()+253 if c==255 else s.u8()+506 if c==254 else c
g=T['glyf']; NG=u16(g,4); sizes=[u32(g,8+4*i) for i in range(7)]; p=36; st=[]
for n in sizes: st.append(R(g[p:p+n])); p+=n
nc,npt,fl,gl,co,bb,ins=st
def sg(f,v): return v if f&1 else -v
G=[]
for i in range(NG):
    k=nc.i16()
    if k==0: G.append(('s',[],[])); continue
    if k>0:
        ends=[]; e=-1
        for _ in range(k): e+=npt.v(); ends.append(e)
        pts=[]; x=y=0
        for _ in range(e+1):
            f=fl.u8(); on=not f>>7; f&=127; a=gl.b; q=gl.p
            if f<10: dx=0; dy=sg(f,((f&14)<<7)+a[q]); n=1
            elif f<20: dx=sg(f,(((f-10)&14)<<7)+a[q]); dy=0; n=1
            elif f<84: b0=f-20; b1=a[q]; dx=sg(f,1+(b0&0x30)+(b1>>4)); dy=sg(f>>1,1+((b0&0x0c)<<2)+(b1&15)); n=1
            elif f<120: b0=f-84; dx=sg(f,1+((b0//12)<<8)+a[q]); dy=sg(f>>1,1+(((b0%12)>>2)<<8)+a[q+1]); n=2
            elif f<124: dx=sg(f,(a[q]<<4)+(a[q+1]>>4)); dy=sg(f>>1,((a[q+1]&15)<<8)+a[q+2]); n=3
            else: dx=sg(f,(a[q]<<8)+a[q+1]); dy=sg(f>>1,(a[q+2]<<8)+a[q+3]); n=4
            gl.p+=n; x+=dx; y+=dy; pts.append((x,y,on))
        gl.v(); G.append(('s',pts,ends))
    else:
        comp=[]; more=True; hint=False
        while more:
            f=co.u16(); gi=co.u16()
            if f&1: a1,a2=co.i16(),co.i16()
            else: a1,a2=(struct.unpack('>bb',bytes([co.u8(),co.u8()])))
            m=(1,0,0,1)
            if f&8: s=co.i16()/16384; m=(s,0,0,s)
            elif f&0x40: m=(co.i16()/16384,0,0,co.i16()/16384)
            elif f&0x80: m=tuple(co.i16()/16384 for _ in range(4))
            assert f&2,'component by points'; comp.append((gi,a1,a2,m)); more=bool(f&0x20); hint|=bool(f&0x100)
        if hint: gl.v()
        G.append(('c',comp,None))
nh=u16(T['hhea'],34); hm=T['hmtx']; adv=[u16(hm,4*min(i,nh-1)) for i in range(NG)]
# --- variations
fv=T['fvar']; ao=u16(fv,4); na=u16(fv,8); sz=u16(fv,10); axes=[(fv[ao+i*sz:ao+i*sz+4].decode(),*[struct.unpack_from('>i',fv,ao+i*sz+4+4*j)[0]/65536 for j in range(3)]) for i in range(na)]
def norm(loc):
    out=[]; p=8
    for i,(tag,lo,df,hi) in enumerate(axes):
        v=min(max(loc.get(tag,df),lo),hi); v=0 if v==df else (v-df)/(hi-df) if v>df else (v-df)/(df-lo)
        if 'avar' in T:
            a=T['avar']; n=u16(a,p); m=[(i16(a,p+2+4*j)/16384,i16(a,p+4+4*j)/16384) for j in range(n)]; p+=2+4*n
            for (x0,y0),(x1,y1) in zip(m,m[1:]):
                if x0<=v<=x1: v=y0+(y1-y0)*((v-x0)/(x1-x0) if x1>x0 else 0); break
        out.append(v)
    return out
gv=T['gvar']; nst=u16(gv,6); so=u32(gv,8); gfl=u16(gv,14); da=u32(gv,16); shared=[[i16(gv,so+2*(i*na+j))/16384 for j in range(na)] for i in range(nst)]
off=[u32(gv,20+4*i) if gfl&1 else 2*u16(gv,20+2*i) for i in range(NG+1)]
def points(b,p):
    c=b[p]; p+=1
    if c==0: return None,p
    if c&128: c=(c&127)<<8|b[p]; p+=1
    out=[]; last=0
    while len(out)<c:
        k=b[p]; p+=1
        for _ in range((k&127)+1):
            if k&128: last+=u16(b,p); p+=2
            else: last+=b[p]; p+=1
            out.append(last)
    return out,p
def deltas(b,p,n):
    out=[]
    while len(out)<n:
        k=b[p]; p+=1; c=(k&63)+1
        if k&128: out+=[0]*c
        elif k&64: out+=[i16(b,p+2*j) for j in range(c)]; p+=2*c
        else: out+=[struct.unpack_from('>b',b,p+j)[0] for j in range(c)]; p+=c
    return out,p
def iup(orig,ends,ids,d):
    n=len(orig); full=[0.0]*n; have=dict(zip(ids,d)); s=0
    for e in ends:
        t=[i for i in range(s,e+1) if i in have]
        if t:
            for a,b in zip(t,t[1:]+t[:1]):
                i=a
                while True:
                    i=i+1 if i<e else s
                    if i==b: break
                    lo,hi=(a,b) if orig[a]<=orig[b] else (b,a); c=orig[i]
                    if orig[lo]==orig[hi]: full[i]=have[a] if have[a]==have[b] else 0
                    elif c<=orig[lo]: full[i]=have[lo]
                    elif c>=orig[hi]: full[i]=have[hi]
                    else: full[i]=have[lo]+(have[hi]-have[lo])*(c-orig[lo])/(orig[hi]-orig[lo])
                if len(t)==1: break
            for i in t: full[i]=have[i]
        s=e+1
    for i in range(s,n):
        if i in have: full[i]=have[i]
    return full
def vary(i,loc):
    kind,a,ends=G[i]; xs=[q[0] for q in a] if kind=='s' else [c[1] for c in a]; ys=[q[1] for q in a] if kind=='s' else [c[2] for c in a]; n=len(xs); xs+=[0,adv[i],0,0]; ys+=[0,0,0,0]; X=xs[:]; Y=ys[:]
    b=gv[da+off[i]:da+off[i+1]]
    if b:
        cnt=u16(b,0); dp=u16(b,2); p=4; sp=None
        if cnt&0x8000: sp,dp=points(b,dp)
        for _ in range(cnt&0xfff):
            size,ti=u16(b,p),u16(b,p+2); p+=4
            if ti&0x8000: peak=[i16(b,p+2*j)/16384 for j in range(na)]; p+=2*na
            else: peak=shared[ti&0xfff]
            lohi=None
            if ti&0x4000: lohi=[i16(b,p+2*j)/16384 for j in range(2*na)]; p+=4*na
            sc=1.0
            for j in range(na):
                v,k=loc[j],peak[j]
                if k==0: continue
                if lohi:
                    lo,hi=lohi[j],lohi[na+j]
                    sc*=0 if v<lo or v>hi else 1 if v==k else (v-lo)/(k-lo) if v<k else (hi-v)/(hi-k)
                else: sc*=0 if v==0 or v*k<0 or abs(v)>abs(k) and False else min(v/k,1) if abs(v)<=abs(k) else 0
            q=dp; dp+=size
            if sc==0: continue
            pts=sp
            if ti&0x2000: pts,q=points(b,q)
            m=n+4 if pts is None else len(pts); dx,q=deltas(b,q,m); dy,q=deltas(b,q,m)
            if pts is not None: e2=ends if kind=='s' else []; dx,dy=iup(xs,e2,pts,dx),iup(ys,e2,pts,dy)
            for j in range(n+4): X[j]+=sc*dx[j]; Y[j]+=sc*dy[j]
    return X,Y,X[n+1]-X[n]
def outline(i,loc,cache):
    if i in cache: return cache[i]
    kind,a,ends=G[i]; X,Y,w=vary(i,loc); cs=[]
    if kind=='s':
        s=0
        for e in ends: cs.append([(X[j],Y[j],a[j][2]) for j in range(s,e+1)]); s=e+1
    else:
        for j,(gi,_,_,m) in enumerate(a):
            for c in outline(gi,loc,cache)[0]: cs.append([(x*m[0]+y*m[2]+X[j],x*m[1]+y*m[3]+Y[j],on) for x,y,on in c])
    cache[i]=(cs,w); return cache[i]
# --- letters
def cmap():
    b=T['cmap']; m={}
    for k in range(u16(b,2)):
        s=u32(b,8+8*k); f=u16(b,s)
        if f==12:
            for j in range(u32(b,s+12)): a,z,g0=struct.unpack_from('>III',b,s+16+12*j); m.update({c:g0+c-a for c in range(a,z+1)})
    return m
CM=cmap(); want=[c for r in((32,126),(160,255),(0x400,0x45f),(0x490,0x491),(0x2010,0x2015),(0x2018,0x201e),(0x2190,0x2193)) for c in range(r[0],r[1]+1)]+[0x2022,0x2026,0x2030,0x2032,0x2033,0x2039,0x203a,0x20ac,0x20b4,0x2116,0x2122,0x2212,0x2248,0x2260,0x2264,0x2265,0x25cf,0x2715,0x2713,0x2116,0x25b2,0x25bc]
def tabular():
    b=T['GSUB']; fl=u16(b,6); ll=u16(b,8); out={}
    for i in range(u16(b,fl)):
        if b[fl+2+6*i:fl+6+6*i]!=b'tnum': continue
        f=fl+u16(b,fl+6+6*i)
        for j in range(u16(b,f+2)):
            l=ll+u16(b,ll+2+2*u16(b,f+4+2*j))
            for k in range(u16(b,l+4)):
                q=l+u16(b,l+6+2*k)
                if u16(b,l)==7: q+=u32(b,q+4)
                cov=q+u16(b,q+2); ids=[]
                if u16(b,cov)==1: ids=[u16(b,cov+4+2*m) for m in range(u16(b,cov+2))]
                else:
                    for m in range(u16(b,cov+2)): ids+=range(u16(b,cov+4+6*m),u16(b,cov+6+6*m)+1)
                for m,g0 in enumerate(ids): out[g0]=(g0+i16(b,q+4))&0xffff if u16(b,q)==1 else u16(b,q+6+2*m)
    return out
TN=tabular()
for c in range(48,58): CM[c]=TN.get(CM[c],CM[c])
CM[0x2d]=CM[0x2010] # the "-" key leads to a sign made for sums; in "5-го" it has to be a hyphen
want=sorted(set(c for c in want if c in CM)); UPM=u16(T['head'],18); print('axes',axes,'upm',UPM,'letters',len(want))
# --- a worn stamp
def flat(c,step=.016):
    q=[]; n=len(c)
    for i in range(n):
        a,b=c[i],c[(i+1)%n]; q.append(a)
        if not a[2] and not b[2]: q.append(((a[0]+b[0])/2,(a[1]+b[1])/2,True))
    k=next(i for i,x in enumerate(q) if x[2]); q=q[k:]+q[:k]+[q[k]]; out=[]; i=0
    while i<len(q)-1:
        a=q[i]
        if q[i+1][2]: b=q[i+1]; L=math.dist(a[:2],b[:2]); n=max(1,round(L/(step*UPM))); out+=[(a[0]+(b[0]-a[0])*t/n,a[1]+(b[1]-a[1])*t/n) for t in range(n)]; i+=1
        else:
            m,b=q[i+1],q[i+2]; L=math.dist(a[:2],m[:2])+math.dist(m[:2],b[:2]); n=max(2,round(L/(step*UPM))); out+=[((1-s)**2*a[0]+2*s*(1-s)*m[0]+s*s*b[0],(1-s)**2*a[1]+2*s*(1-s)*m[1]+s*s*b[1]) for s in (t/n for t in range(n))]; i+=2
    return out
def area(c): return sum(a[0]*b[1]-b[0]*a[1] for a,b in zip(c,c[1:]+c[:1]))/2
def inside(p,cs):
    w=0
    for c in cs:
        for (x0,y0),(x1,y1) in zip(c,c[1:]+c[:1]):
            if (y0>p[1])!=(y1>p[1]) and p[0]<x0+(p[1]-y0)*(x1-x0)/(y1-y0): w+=1 if y1>y0 else -1
    return w!=0
def edge(p,cs): return min(math.dist(p,q) for c in cs for q in c)
def noise(per,cell,rnd):
    n=max(3,round(per/cell)); v=[rnd.uniform(-1,1) for _ in range(n)]
    def f(x):
        t=(x/per%1)*n; i=int(t); t-=i; t=t*t*(3-2*t); return v[i%n]*(1-t)+v[(i+1)%n]*t
    return f
def stamp(cs,w,rnd,narrow=.84):
    # Straight letterpress edges that have been used for thirty years: clean stretches, torn stretches, nicks, dry patches.
    fl=[[(x*narrow,y) for x,y in flat(c,.011)] for c in cs]; out=[]; U=UPM/1000
    for c in fl:
        n=len(c)
        if n<8: out.append(c); continue
        per=sum(math.dist(a,b) for a,b in zip(c,c[1:]+c[:1])); slow,mid,fine,tear=noise(per,U*230,rnd),noise(per,U*61,rnd),noise(per,U*21,rnd),noise(per,U*330,rnd)
        nicks=[(rnd.uniform(0,per),rnd.uniform(5,19)*U,rnd.uniform(6,21)*U,rnd.uniform(-.5,.5)) for _ in range(max(1,round(per/(U*780))))]; s=0; new=[]
        for i in range(n):
            a,b,d=c[i-1],c[i],c[(i+1)%n]; tx,ty=d[0]-a[0],d[1]-a[1]; L=math.hypot(tx,ty) or 1; nx,ny=-ty/L,tx/L
            worn=max(0,min(1,.35+1.5*tear(s))); v=U*(2.2*slow(s)+(1+3.4*worn)*mid(s)+(.7+3.1*worn)*fine(s)-2.2*worn)
            for at,r,dep,lean in nicks:
                e=(s-at+per/2)%per-per/2; e=e/r
                if -1<e<1: v-=dep*(1-abs(e)**1.4)*(1+lean*e)
            new.append((b[0]+nx*v,b[1]+ny*v)); s+=math.dist(b,d)
        out.append(new)
    xs=[x for c in fl for x,_ in c]; ys=[y for c in fl for _,y in c]
    if xs:
        A=abs(sum(area(c) for c in fl))/(U*U); holes=[]
        def hole(px,py,r,long,ang):
            if not inside((px,py),fl) or edge((px,py),out)<r*long*1.25+4*U or any(math.dist((px,py),q)<(r*long+k)*1.25 for q,k in holes): return
            k=rnd.randint(7,10); ca,sa=math.cos(ang),math.sin(ang); pts=[]
            for j in range(k): t=6.283*j/k; q=rnd.uniform(.6,1.25); x,y=math.cos(t)*r*long*q,math.sin(t)*r*q; pts.append((px+x*ca-y*sa,py+x*sa+y*ca))
            out.append(pts); holes.append(((px,py),r*long))
        for _ in range(max(1,round(A/90000))): # patches where the rubber is dry
            cx,cy=rnd.uniform(min(xs),max(xs)),rnd.uniform(min(ys),max(ys)); size=rnd.uniform(60,130)*U
            for _ in range(26): hole(rnd.gauss(cx,size*.55),rnd.gauss(cy,size*.4),rnd.uniform(2.2,6.5)*U,rnd.uniform(1,2.4),rnd.gauss(.35,.25))
        for _ in range(round(A/16000)): hole(rnd.uniform(min(xs),max(xs)),rnd.uniform(min(ys),max(ys)),rnd.uniform(1.8,5)*U,rnd.uniform(1,1.8),rnd.uniform(0,3.1))
    return [[(x,y,True) for x,y in c] for c in out],w*narrow
# --- writing
def pack(cs):
    cs=[[(round(x),round(y),on) for x,y,on in c] for c in cs if len(c)>2]
    if not cs: return b'',(0,0,0,0),0,0
    P=[q for c in cs for q in c]; xs=[q[0] for q in P]; ys=[q[1] for q in P]; box=(min(xs),min(ys),max(xs),max(ys)); ends=[]; e=-1
    for c in cs: e+=len(c); ends.append(e)
    F=[]; X=b''; Y=b''; px=py=0
    for x,y,on in P:
        f=1 if on else 0; dx,dy=x-px,y-py; px,py=x,y
        if dx==0: f|=16
        elif -256<dx<256: f|=2|(16 if dx>0 else 0); X+=bytes([abs(dx)])
        else: X+=struct.pack('>h',dx)
        if dy==0: f|=32
        elif -256<dy<256: f|=4|(32 if dy>0 else 0); Y+=bytes([abs(dy)])
        else: Y+=struct.pack('>h',dy)
        F.append(f)
    fb=b''; i=0
    while i<len(F):
        n=1
        while i+n<len(F) and F[i+n]==F[i] and n<256: n+=1
        fb+=bytes([F[i]|8,n-1]) if n>1 else bytes([F[i]]); i+=n
    return struct.pack('>h4h',len(cs),*box)+b''.join(struct.pack('>H',e) for e in ends)+b'\0\0'+fb+X+Y,box,len(P),len(cs)
def write(path,family,style,weight,glyphs): # glyphs: [(codepoint or None,contours,advance)]
    glyf=b''; loca=[0]; hmtx=b''; boxes=[]; mp=mc=0; aw=0; lsbmin=9999
    for _,cs,w in glyphs:
        d,b,np_,nc_=pack(cs); d+=b'\0'*(-len(d)%4); glyf+=d; loca.append(len(glyf)); hmtx+=struct.pack('>Hh',max(0,round(w)),b[0]); aw=max(aw,round(w)); mp=max(mp,np_); mc=max(mc,nc_)
        if d: boxes.append(b); lsbmin=min(lsbmin,b[0])
    bx=(min(b[0] for b in boxes),min(b[1] for b in boxes),max(b[2] for b in boxes),max(b[3] for b in boxes))
    codes=[(c,i) for i,(c,_,_) in enumerate(glyphs) if c is not None]; seg=[]
    for c,i in codes:
        if seg and seg[-1][1]==c-1 and seg[-1][2]+c-seg[-1][0]==i: seg[-1][1]=c
        else: seg.append([c,c,i])
    seg.append([0xffff,0xffff,0]); n=len(seg); sr=2*2**int(math.log2(n)); f4=struct.pack('>HHHHHHH',4,16+8*n,0,n*2,sr,int(math.log2(n)),n*2-sr)+b''.join(struct.pack('>H',s[1]) for s in seg)+b'\0\0'+b''.join(struct.pack('>H',s[0]) for s in seg)+b''.join(struct.pack('>H',(s[2]-s[0])&0xffff if s[0]!=0xffff else 1) for s in seg)+b'\0\0'*n
    cm=struct.pack('>HHHHIHHI',0,2,0,3,20,3,1,20)+f4
    names={0:'Copyright 2016 The Inter Project Authors (https://github.com/rsms/inter). Changed for the game Debt Hunt.',1:family,2:'Regular',3:family+' 1.0',4:family,5:'Version 1.000',6:family.replace(' ','')+'-Regular',13:'This Font Software is licensed under the SIL Open Font License, Version 1.1.',14:'https://openfontlicense.org'}
    rec=b''; sto=b''
    for k,v in sorted(names.items()): e=v.encode('utf-16-be'); rec+=struct.pack('>HHHHHH',3,1,0x409,k,len(e),len(sto)); sto+=e
    nm=struct.pack('>HHH',0,len(names),6+len(rec))+rec+sto
    head=bytearray(T['head']); struct.pack_into('>I',head,8,0); struct.pack_into('>4h',head,36,*bx); struct.pack_into('>H',head,44,0); struct.pack_into('>h',head,50,1)
    hh=bytearray(T['hhea']); struct.pack_into('>H',hh,10,aw); struct.pack_into('>h',hh,12,lsbmin); struct.pack_into('>H',hh,34,len(glyphs))
    os2=bytearray(T['OS/2'][:96]); struct.pack_into('>H',os2,4,weight); struct.pack_into('>H',os2,62,0x40|(u16(os2,62)&0x80)); struct.pack_into('>HH',os2,64,codes[0][0],codes[-1][0])
    tb={'OS/2':bytes(os2),'cmap':cm,'glyf':glyf,'head':bytes(head),'hhea':bytes(hh),'hmtx':hmtx,'loca':b''.join(struct.pack('>I',x) for x in loca),'maxp':struct.pack('>IHHHHHHHHHHHHHH',0x10000,len(glyphs),mp,mc,0,0,1,0,0,0,0,0,0,0,0),'name':nm,'post':struct.pack('>IIhhIIIII',0x30000,0,-200,100,0,0,0,0,0)}
    n=len(tb); sr=16*2**int(math.log2(n)); hd=struct.pack('>IHHHH',0x10000,n,sr,int(math.log2(n)),16*n-sr); body=b''; pos=12+16*n
    cks=lambda b:sum(struct.unpack('>%dI'%(len(b+b'\0'*(-len(b)%4))//4),b+b'\0'*(-len(b)%4)))&0xffffffff
    for t in sorted(tb): d=tb[t]; hd+=struct.pack('>4sIII',t.encode(),cks(d),pos+len(body),len(d)); body+=d+b'\0'*(-len(d)%4)
    f=bytearray(hd+body); hp=next(struct.unpack_from('>I',f,12+16*i+8)[0] for i in range(n) if f[12+16*i:16+16*i]==b'head'); struct.pack_into('>I',f,hp+8,(0xB1B0AFBA-cks(bytes(f)))&0xffffffff)
    open(path,'wb').write(f); print(os.path.basename(path),len(f)//1024,'KB',len(glyphs),'glyphs, most points',mp)
for name,fam,wt,worn in(('Text','Debt Hunt Text',430,0),('Strong','Debt Hunt Strong',680,0),('Stamp','Debt Hunt Stamp',860,1)):
    loc=norm({'wght':wt,'opsz':32 if worn else 14}); cache={}; out=[]
    for c in [None]+want:
        gi=0 if c is None else CM[c]; cs,w=outline(gi,loc,cache)
        if worn: cs,w=stamp(cs,w,random.Random(gi*7+3))
        out.append((c,cs,w))
    # Digits of equal width: money and time must not wobble when they change.
    wide=max(w for c,_,w in out if c and 48<=c<58)*(.94 if name=='Stamp' else .98)
    out=[(c,[[(x+(wide-w)/2,y,on) for x,y,on in k] for k in cs],wide) if c and 48<=c<58 else (c,cs,w) for c,cs,w in out]
    write(OUT+f'DebtHunt-{name}.ttf',fam,'Regular',wt,out)

import uuid,hashlib
for n,f in (('Text','Debt Hunt Text'),('Strong','Debt Hunt Strong'),('Stamp','Debt Hunt Stamp')):
    open(OUT+f'DebtHunt-{n}.ttf.meta','w',newline='\n').write(f"""fileFormatVersion: 2
guid: {hashlib.md5(('debt hunt font '+n).encode()).hexdigest()}
TrueTypeFontImporter:
  externalObjects: {{}}
  serializedVersion: 4
  fontSize: 16
  forceTextureCase: -2
  characterSpacing: 0
  characterPadding: 1
  includeFontData: 1
  fontNames:
  - {f}
  fallbackFontReferences: []
  customCharacters: 
  fontRenderingMode: 0
  ascentCalculationMode: 1
  useLegacyBoundsCalculation: 0
  shouldRoundAdvanceValue: 1
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""")
ofl=open((DH_PROJECT + '/Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt'),encoding='utf-8-sig').read(); ofl=ofl[ofl.index('This Font Software is licensed under the SIL Open Font License'):]
open(OUT+'OFL.txt','w',encoding='utf-8',newline='\n').write("""Copyright 2016 The Inter Project Authors (https://github.com/rsms/inter)

DebtHunt-Text, DebtHunt-Strong and DebtHunt-Stamp are changed versions of Inter, made for the game Debt Hunt (tools/fonts.py in the
project's production folder): fixed weights, fewer letters, equal width digits; the Stamp version is narrower and worn.

"""+ofl.replace('\r\n','\n'))
open(OUT+'OFL.txt.meta','w',newline='\n').write(f"fileFormatVersion: 2\nguid: {hashlib.md5(b'debt hunt font licence').hexdigest()}\nTextScriptImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
