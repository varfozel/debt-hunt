# The three coats. Obsidian is the tuned default of the shaders. The others are the same body, recoloured from its finished texture with masks (hair, bare skin, mouth, claws, teeth), so folds, strokes and scars stay where they are.
# skins.py [Timber Albino ...]   writes tex/T_Body_<Coat>_BaseColor.png and unity/WolfSkins.json (WolfImport.cs makes the materials from it). Test renderer: "skin":"Timber" in the config. All colours here are linear.
import os,sys,json,time,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; A=HERE+'../apex/'; sys.path[:0]=[HERE,A]; os.environ['PYTHONPATH']=A
SKINS=dict(
 Obsidian=dict(eye='Amber',fur={},eyep={}),
 Timber=dict(eye='Yellow',fur=dict(root=(.062,.0385,.0215),tip=(.0290,.0195,.0128),proot=(.122,.079,.045),ptip=(.0660,.0440,.0265),frost=(.098,.085,.067),sheen=(.92,.82,.68),Frost=.34,Tone=1.0,Band=.42),
  eyep=dict(glowc=(1.,.60,.07),shine=(1.,.90,.45)),under=.27,ug=.90,skin=(.040,.0295,.0215),pad=(.0125,.0095,.0080),lip=(.0125,.0085,.0072),lid=(.0080,.0056,.0046),ear=(.030,.0185,.0135),gum=(1.15,1.15,1.10),claw=(.0150,.0098,.0060),blood=.85),
 Albino=dict(eye='Crimson',fur=dict(root=(.315,.285,.255),tip=(.400,.385,.365),proot=(.390,.365,.335),ptip=(.480,.468,.450),frost=(.580,.580,.590),sheen=(.90,.93,1.),Frost=.25,Tone=.55,Band=.16,Spec=.030,RootDark=.38,LockShade=.60),
  eyep=dict(glowc=(1.,.055,.020),shine=(1.,.24,.13)),under=.30,ug=.55,pink=.40,skin=(.215,.138,.126),pad=(.120,.064,.060),lip=(.105,.047,.044),lid=(.085,.034,.032),ear=(.200,.112,.103),gum=(2.6,2.7,2.7),claw=(.120,.095,.070),blood=0.))
lum=lambda c:np.asarray(c)@np.array([.2126,.7152,.0722]); mix=lambda a,b,t:np.asarray(a,float)*(1-t)+np.asarray(b,float)*t
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def apply(c):               # config of the test renderer
    k=c.get('skin')
    if k and k!='Obsidian': s=SKINS[k]; c['fur']={**s['fur'],**c.get('fur',{})}; c['eyep']={**s['eyep'],**c.get('eyep',{})}; c['eye']=s['eye']; c['bodytex']='tex/T_Body_%s_BaseColor.png'%k
    return c
def paint(names):
    import cw,body as B_; from mini import FUR; from imgs import srgb,png; from PIL import Image; from scipy.ndimage import gaussian_filter as G; from scipy.spatial import cKDTree; Image.MAX_IMAGE_PIXELS=None; t0=time.time()
    rd=lambda f,m:np.asarray(Image.open(HERE+'tex/'+f).convert(m))[::-1].astype(np.float32)/255; q=rd('T_Body_Obsidian_BaseColor.png','RGB'); C=np.where(q<=.04045,q/12.92,((q+.055)/1.055)**2.4).astype(np.float32); M=rd('T_Body_MaskMap.png','RGBA'); S=C.shape[0]; sm,sub=M[...,3],M[...,2]
    g=np.load(HERE+'data/body3.npz'); T,U=g['tri'][:,:,0],g['tri'][:,:,1]; pt=g['tpart'].astype(str); lb=g['tlabel'].astype(str); UV=g['uv'][U]*S; h=B_.w2h(g['v'].astype(float)); o,i=cw.raster(UV,h[T].astype(np.float32),S,S); has=i>=0; near=cKDTree(np.argwhere(has[::8,::8])*8)          # the bleed round the islands follows its nearest island
    z=np.argwhere(~has&(lum(C)>0)); e=np.argwhere(has[::8,::8]); idx=np.where(has,i,0); idx[z[:,0],z[:,1]]=i[tuple((e[near.query(z,workers=4)[1]]*8).T)]; P=lambda k:np.isin(idx,np.nonzero(k)[0]); soft=lambda m,s=1.6:G(m.astype(np.float32),s)
    tooth=soft(pt=='x') if 0 else soft(P((pt=='tooth')|(pt=='drool')),.8); claw=soft(P(pt=='claw'),.8); mouth=soft(P(np.char.startswith(lb,'mouth')|(pt=='tongue')),2.); earin=soft(P(np.char.startswith(lb,'earin')),3.); lid=soft(P(pt=='lid'),1.5); hd=P((lb=='head')|np.char.startswith(lb,'earout')); print('parts %.1fs'%(time.time()-t0))
    L=lum(C); gum=np.maximum(ss(.18,.40,sub)*hd,mouth); hairh=hd*ss(.28,.11,sm)*(1-lid); cm=np.load(HERE+'data/coatmask.npy').astype(np.float32)/255; hairb=(~hd)*np.maximum(cm,ss(.45,.30,sm)*.65)*(1-claw)*(1-tooth); bare=np.clip(1-hairh-hairb,0,1); y=o[...,1]; pad=hd*ss(.30,.45,sm)*(1-ss(.18,.40,sub)); lip=pad*(1-ss(.272,.286,y)); nose=pad-lip
    med=lambda w:float(np.median(L[(w>.8)&has])); mh,mb,mk,ma,ml,me=med(hairh),med(hairb),med(bare*(1-pad)*(1-gum)*(1-claw)*(1-tooth)*(1-earin)),med(pad),med(lid),med(earin); mc=med(claw); old=mix(FUR['root'],FUR['tip'],.52); print('medians hair head/body, skin, pad, lid, ear, claw',[round(x,4) for x in(mh,mb,mk,ma,ml,me,mc)])
    for nm in names:
        s=SKINS[nm]; f={**FUR,**s['fur']}; new=mix(f['root'],f['tip'],.52); nz=mix(f['proot'],f['ptip'],.52); D=np.zeros_like(C); W=np.zeros(C.shape[:2],np.float32)
        def lay(w,col,m,gam):
            nonlocal D,W
            r=np.clip(L/m,.05,8)**gam; D+=(w*r)[...,None]*np.asarray(col,np.float32); W+=w
        lay(hairh*(1-gum),new*mh/lum(old)*(1.25 if nm=='Albino' else 1.05),mh,s['ug']); und=mix(new,s['skin'],s.get('pink',0.))*s['under']*(1. if nm!='Albino' else 1.25); lay(hairb*(1-earin),und,mb,s['ug']); rest=np.clip(bare,0,1)*(1-gum)*(1-claw)*(1-tooth); lay(rest*(1-pad)*(1-lid)*(1-earin),s['skin'],mk,s['ug']*.8); lay(rest*lip*(1-lid),s['lip'],ma,.8); lay(rest*nose*(1-lid),s['pad'],ma,.8); lay(rest*lid,s['lid'],ml,.8); lay(earin*(1-gum),s['ear'],me,.8); lay(claw*(1-tooth),s['claw'],mc,.6)
        t=np.clip(tooth,0,1); D+=C*t[...,None]; W+=t; u=np.clip(gum*(1-t)*(1-claw),0,1); D+=C*np.array(s['gum'],np.float32)*u[...,None]; W+=u; N=np.where(W[...,None]>1e-3,D/np.maximum(W,1e-3)[...,None],C)
        if s['blood']>0:                                # dried blood round the mouth and on the fingers
            from headmaps import curved; from head2 import lipu,LL; from head import jawi; from surf import fbm
            ys,xs=np.nonzero(has&hd&(y>.12)); p=o[ys,xs].astype(float); hm=p*1000; qj=jawi(p)*1000; d=np.minimum(np.minimum(curved(hm,lipu(1)),curved(hm,lipu(-1))),np.minimum(curved(qj,LL.astype(float)),curved(qj,LL*[-1.,1,1]))); b=ss(44,4,d+15*fbm(p,42,4,71)+8*fbm(p,150,3,72))*ss(120,205,hm[:,1]); B=np.zeros(C.shape[:2],np.float32); B[ys,xs]=b
            ck=np.char.startswith(lb,'finger')|(pt=='claw'); ys,xs=np.nonzero(has&P(ck)); w3,_=cw.raster(UV,g['v'].astype(np.float32)[T],S,S); p=w3[ys,xs].astype(float); d,_=cKDTree(g['v'][np.unique(T[pt=='claw'])]).query(p,workers=4); lf=ss(-.25,.35,fbm(p,2.2,2,73)); B[ys,xs]=np.maximum(B[ys,xs],ss(.060,.006,d+.022*fbm(p,38,4,74))*(.35+.65*lf)*ss(-.35,.15,fbm(p,95,3,75)))
            B=G(B,1.2)*s['blood']*(1-t); r=np.clip(L/np.maximum(G(L,6),1e-4),.45,1.8); N=N*(1-B[...,None])+np.array((.0235,.0046,.0030),np.float32)*(r*B)[...,None]
        N=np.clip(N,.0030,.80); png(HERE+'tex/T_Body_%s_BaseColor.png'%nm,(srgb(N)*255+.5).astype(np.uint8),3); k=has&(hairb>.8); print(nm,'%.1fs'%(time.time()-t0),'body under the coat sRGB',(srgb(np.median(N[k],0))*255).round(),'coat',(srgb(new)*255).round())
def table():                # what WolfImport.cs needs, colours as the inspector shows them
    from mkshader import srgb as sr; K=dict(root='_RootColor',tip='_TipColor',proot='_PaleRoot',ptip='_PaleTip',frost='_FrostColor',sheen='_SheenColor'); E=dict(glowc='_GlowColor',shine='_ShineColor'); r=lambda v:[round(float(x),5) for x in v]; row=lambda d,m,hdr:[dict(n=m[k],c=r(v if hdr else sr(v)),v=0.) if k in m else dict(n='_'+k,c=[],v=float(v)) for k,v in d.items()]
    os.makedirs(HERE+'unity',exist_ok=True)
    out=dict(skins=[dict(name=k,eye=s['eye'],fur=row(s['fur'],K,False),eyes=row(s['eyep'],E,True)) for k,s in SKINS.items()]); json.dump(out,open(HERE+'unity/WolfSkins.json','w'),indent=1); print('WolfSkins.json',len(out['skins']),'coats')
if __name__=='__main__':
    n=sys.argv[1:] or ['Timber','Albino']
    if n!=['table']: paint(n)
    table()
