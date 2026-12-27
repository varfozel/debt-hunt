"""lips.py ID...: the lips of the figures were a red shape with a hard edge, the brows a line of dots, and the skin the same everywhere: a painted doll. Lips closer to the skin with a soft edge and a dull middle,
fuller brows, a little cold red on nose, cheeks, chin and ears, freckles for person 4, and a faint mottling. Only colours, by hand from formulas, no pictures of anybody.
Source: tex/<id>_head_albedo.png and _mask.png, kept as *_lips0.png; result the same names. The places come from the mesh: every point of the sheet knows where on the head it lies"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys; sys.path[:0]=[(DH_WORK + '/people'),(DH_WORK + '/people/lib')]
import numpy as np,cv2,os,shutil,blink
D=(DH_WORK + '/people/data/'); T=(DH_WORK + '/people/tex/')
sm=lambda a,b,x: (lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
LOOK=dict(d1=dict(lips=.45,cold=.8,brow=0,freckles=0),d2=dict(lips=.40,cold=.9,brow=.5,freckles=0),d3=dict(lips=.60,cold=1.,brow=1.,freckles=25),d4=dict(lips=.62,cold=.75,brow=1.,freckles=170),col=dict(lips=.3,cold=.5,brow=0,freckles=0))
def places(z,S):
    """for every point of the sheet: where it lies on the head (metres); nan elsewhere"""
    names=[str(x) for x in z['names']]; F=z['F0'][z['G0']==names.index('head')]; V=z['V0'].astype(np.float32); U=z['UV0']*S; U=np.stack([U[:,0],S-U[:,1]],1); P=np.full((S,S,3),np.nan,np.float32)
    for f in F:
        a,b,c=U[f]; lo=np.maximum(np.floor(np.minimum(np.minimum(a,b),c)).astype(int)-1,0); hi=np.minimum(np.ceil(np.maximum(np.maximum(a,b),c)).astype(int)+2,S)
        if (hi<=lo).any() or (hi-lo).max()>700: continue
        d=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(d)<1e-9: continue
        x,y=np.meshgrid(np.arange(lo[0],hi[0])+.5,np.arange(lo[1],hi[1])+.5); w0=((b[1]-c[1])*(x-c[0])+(c[0]-b[0])*(y-c[1]))/d; w1=((c[1]-a[1])*(x-c[0])+(a[0]-c[0])*(y-c[1]))/d; w2=1-w0-w1; k=(w0>-.08)&(w1>-.08)&(w2>-.08)
        P[lo[1]:hi[1],lo[0]:hi[0]][k]=(w0[k][:,None]*V[f[0]]+w1[k][:,None]*V[f[1]]+w2[k][:,None]*V[f[2]])
    return P
def noise(S,step,seed):
    n=S//step+3; g=np.random.default_rng(seed).normal(size=(n,n)).astype(np.float32); return cv2.resize(g,(S,S),interpolation=cv2.INTER_CUBIC)
def paint(cid):
    L=LOOK[cid]; fa,fm=T+f'{cid}_head_albedo.png',T+f'{cid}_head_mask.png'
    for f in (fa,fm):
        if not os.path.exists(f.replace('.png','_lips0.png')): shutil.copyfile(f,f.replace('.png','_lips0.png'))
    A0=cv2.imread(fa.replace('.png','_lips0.png'),-1); M0=cv2.imread(fm.replace('.png','_lips0.png'),-1); S=A0.shape[0]; z=np.load(D+f'{cid}_game.npz'); P=places(z,S); on=np.isfinite(P[:,:,0]); names=[str(x) for x in z['names']]; V=z['V0'].astype(float); E=[blink.Ball(V[np.unique(z['F0'][z['G0']==names.index('eyes')])],s) for s in (1,-1)]; mid=(E[0].c+E[1].c)/2
    a=A0[:,:,:3].astype(np.float32); x,y,h=[np.nan_to_num(P[:,:,k]-m,nan=9.) for k,m in enumerate((0,mid[1],mid[2]))]
    face=on&(np.abs(x)<.075)&(h<.075)&(h>-.13)&(y<.06); tip=P[face&(np.abs(x)<.012)&(h<-.015)&(h>-.06)]; tip=tip[np.argmin(tip[:,1])]; t=[np.nan_to_num(P[:,:,k]-tip[k],nan=9.) for k in range(3)]
    # the lips: where the sheet is much redder than the skin round it, below the nose
    red=a[:,:,2]/np.maximum(a[:,:,1],1); reg=face&(h<tip[2]-mid[2]-.008)&(h>-.095)&(np.abs(x)<.036); base=np.median(red[reg]); lip=(reg&(red>base*1.10)).astype(np.uint8); lip=cv2.morphologyEx(cv2.morphologyEx(lip,cv2.MORPH_CLOSE,np.ones((9,9),np.uint8)),cv2.MORPH_OPEN,np.ones((5,5),np.uint8)); n,lab,st,_=cv2.connectedComponentsWithStats(lip)
    if n>1: lip=(lab==1+np.argmax(st[1:,4])).astype(np.uint8)
    size=int(lip.sum()); soft=cv2.GaussianBlur(lip.astype(np.float32),(0,0),5.); wide=cv2.GaussianBlur(lip.astype(np.float32),(0,0),9.); ring=(wide>.02)&(lip==0)&reg; skin=np.median(a[ring],0) if ring.any() else np.median(a[reg],0)
    n1,n2,n3=noise(S,64,1),noise(S,22,2),noise(S,7,3); o=a.copy()
    if size>200:
        dry=np.clip(.5+.5*noise(S,5,4),0,1)[:,:,None]; goal=skin*np.array([.93,.86,.98],np.float32)*(1-.07*dry); inside=cv2.GaussianBlur(cv2.erode(lip,np.ones((7,7),np.uint8)).astype(np.float32),(0,0),6.)[:,:,None]; k=np.clip(np.maximum(soft,lip*.6),0,1)[:,:,None]; keep=1-L['lips']*(1-.25*inside); o=o*(1-k)+(goal*(1-keep)+o*keep)*k
        # the hard edge: the colour near the edge is a mixture of both sides
        edge=np.clip(1-np.abs(soft-.5)/.45,0,1)[:,:,None]*.75; o=o*(1-edge)+cv2.GaussianBlur(o,(0,0),3.2)*edge
    # cold red: nose, cheeks, chin, ears; paler round the mouth, darker below the brow
    g=lambda cx,cy,cz,r: np.exp(-((x-cx)**2+(y-cy)**2+(h-cz)**2)/r**2); ty,tz=tip[1]-mid[1],tip[2]-mid[2]
    cold=1.*g(0,ty,tz,.016)+.75*(g(.036,ty+.035,tz+.004,.020)+g(-.034,ty+.035,tz,.021))+.35*g(0,ty+.012,-.108,.014)+.9*on*sm(.066,.074,np.abs(x))*sm(-.03,-.005,h+.02)*(h<.03); cold=np.clip(cold*(1+.35*n2),0,1.3)*L['cold']; cold[lip>0]*=.2
    o*=1-cold[:,:,None]*np.array([.085,.115,-.015],np.float32)
    mott=(.016*n1+.013*n2+.010*n3)*on; hue=(.010*n2+.008*n1)*on; o*=(1+mott)[:,:,None]*(1+hue[:,:,None]*np.array([-.6,-.8,.5],np.float32))
    rng=np.random.default_rng(11); c=np.argwhere(face&(np.abs(x)<.058)&(h<.012)&(h>-.050)&(lip==0)&(np.linalg.norm(np.stack([x-E[0].c[0],h],2),axis=2)>.017)&(np.linalg.norm(np.stack([x-E[1].c[0],h],2),axis=2)>.017))
    if L['freckles'] and len(c):
        w=np.exp(-(np.abs(x[c[:,0],c[:,1]])/.045)**2-((h[c[:,0],c[:,1]]+.022)/.022)**2); f=np.zeros((S,S),np.float32)
        for i in rng.choice(len(c),L['freckles'],p=w/w.sum(),replace=False): cv2.circle(f,(int(c[i,1])*8,int(c[i,0])*8),int(rng.uniform(.7,1.9)*8),float(rng.uniform(.25,.75)),-1,cv2.LINE_AA,3)
        f=cv2.GaussianBlur(f,(0,0),.8)[:,:,None]; o*=1-f*np.array([.34,.27,.16],np.float32)
    # brows: more hairs along the line that is there
    if L['brow']:
        dark=face&(h>.006)&(h<.034)&(a.mean(2)<np.median(a[face],0).mean()*.80 if cid!='d3' else np.abs(a.mean(2)-cv2.GaussianBlur(a.mean(2),(0,0),9.))>9)
        for s in (1,-1):
            q=np.argwhere(dark&(x*s>.010)&(x*s<.052))
            if len(q)<40: print('  no brow found',cid,s,len(q)); continue
            xs=q[:,1].astype(float); fit=np.polyfit(xs,q[:,0],3); lo,hi=np.percentile(xs,[2,98]); inner=lo if abs(np.nanmean(P[q[xs<lo+8][:,0],q[xs<lo+8][:,1],0]))<abs(np.nanmean(P[q[xs>hi-8][:,0],q[xs>hi-8][:,1],0])) else hi; way=1 if inner==lo else -1; col=np.median(a[q[:,0],q[:,1]],0); wd=(hi-lo); ink=np.zeros((S,S),np.float32)
            for i in range(int(190*L['brow'])):
                u=rng.beta(1.15,1.5); px=inner+way*u*wd; half=(6.2*(1-.55*u))*(.75 if u<.06 else 1); py=np.polyval(fit,np.clip(px,lo,hi))+rng.uniform(-half,half); an=np.radians(rng.normal(62-58*min(u*1.5,1),9)); ln=rng.uniform(7,13)*(1-.25*u); cv2.line(ink,(int(px*8),int(py*8)),(int((px+way*np.cos(an)*ln)*8),int((py-np.sin(an)*ln*.8+2.*u)*8)),float(rng.uniform(.35,.8)),1,cv2.LINE_AA,3)
            ink=np.clip(cv2.GaussianBlur(ink,(0,0),.55)*1.15,0,.85)[:,:,None]; o=o*(1-ink)+col*ink
    A=A0.copy(); A[:,:,:3]=np.clip(o,0,255); A[~on]=A0[~on]; cv2.imwrite(fa,A,[16,9])
    M=M0.astype(np.float32); k=np.clip(soft,0,1); 
    if size>200: M[:,:,3]=M[:,:,3]*(1-k*.22)
    M=np.clip(M,0,255).astype(np.uint8); M[~on]=M0[~on]; cv2.imwrite(fm,M,[16,9]); print(cid,'lips',size,'points; nose',np.round(tip,3),'changed',int((np.abs(A.astype(int)-A0).max(2)>1).sum()),'points, most',int(np.abs(A.astype(int)-A0).max()))
if __name__=='__main__':
    for c in sys.argv[1:]: paint(c)
