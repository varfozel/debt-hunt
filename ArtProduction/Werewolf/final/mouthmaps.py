# Last touches in the mouth, after headmaps.py; safe to run twice. 1. The relief of the tongue came out of the bake far too steep (66 degrees, black with glowing bristles): flattened to a fine grain.
# 3. Floor of the mouth and throat were painted like outer skin. 4. Red patch below the lip. 5. Lips and gums were as smooth as polished metal. 6. Light hairs on the seam of the raised lip.
# 2. The roots of the teeth lay in almost full shade while the gum next to them did not, so the teeth hung in the air by day: the shade is that of the gum now, the paint yellow brown.
import os,sys,time,shutil,numpy as np
from PIL import Image; Image.MAX_IMAGE_PIXELS=None
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']; import cw; from scipy.ndimage import binary_dilation,gaussian_filter as G
f4=np.float32; ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1)); g=np.load(HERE+'data/body3.npz'); T=g['tri']; pt=g['tpart'].astype(str); uv=g['uv'].astype(f4)
def load(n): im=Image.open(HERE+'tex/'+n+'.png'); return np.asarray(im).copy()[::-1],im.mode
def save(n,a,mode): shutil.copy(HERE+'tex/'+n+'.png',HERE+'data/'+n+'_before_mouth.png'); Image.fromarray(a[::-1]).convert(mode).save(HERE+'tex/'+n+'.png',compress_level=4)
def where(part,S,val=None,grow=8):          # texels of a part (with the seam around it) and a number painted on them
    k=pt==part; o,i=cw.raster(uv[T[k][:,:,1]]*S,np.ones((k.sum(),3,1),f4) if val is None else val[T[k][:,:,0]][...,None].astype(f4),S,S); own=cw.raster(uv[T[~k][:,:,1]]*S,np.ones(((~k).sum(),3,1),f4),S,S)[1].reshape(S,S)>=0; m=i.reshape(S,S)>=0; w=binary_dilation(m,iterations=grow)&~(own&~m); o=o.reshape(S,S,-1)[...,0]; b=G(m.astype(f4),3.); d=np.where(m,o,G(np.where(m,o,0),3.)/np.maximum(b,1e-4)); return w,d
def tongue():
    a,mode=load('T_Body_Normal'); S=a.shape[0]; m,_=where('tongue',S); y,x=np.nonzero(m); y0,y1,x0,x1=max(y.min()-8,0),y.max()+9,max(x.min()-8,0),x.max()+9; p=a[y0:y1,x0:x1].astype(f4)/127.5-1; q=m[y0:y1,x0:x1]; z=np.maximum(p[...,2],.02); s=p[...,:2]/z[...,None]; l=np.linalg.norm(s,axis=2); tilt=lambda l:np.degrees(np.arctan(np.percentile(l[q],[50,95]))).round(); old=tilt(l)
    if old[0]<=25: print('tongue already flat',old); return
    w=G(q.astype(f4),1.)[...,None]+1e-4; s=np.stack([G(s[...,c]*q/(1+l/3),1.)/w[...,0] for c in(0,1)],2); l=np.linalg.norm(s,axis=2); s*=(.62/(l+1.6))[...,None]; n=np.dstack([s,np.ones(s.shape[:2])]); n/=np.linalg.norm(n,axis=2,keepdims=True); b=a[y0:y1,x0:x1]; b[q]=((n[q]+1)*127.5+.5).astype(np.uint8); save('T_Body_Normal',a,mode); print('tongue: tilt p50/p95 was',old,'now',tilt(np.linalg.norm(s,axis=2)))
def height():          # 0 tip .. 1 gum, for every tooth by its own axis
    v=g['v'].astype(float); lb=g['tlabel'].astype(str); h=np.zeros(len(v))
    for n in sorted(set(lb[pt=='tooth'])):
        q=np.unique(T[lb==n][:,:,0]); p=v[q]; c=p-p.mean(0); ax=np.linalg.svd(c,full_matrices=False)[2][0]; t=c@ax; t=(t-t.min())/max(np.ptp(t),1e-9); r=lambda m:np.linalg.norm(c[m]-c[m]@ax[:,None]*ax-(c[m]-c[m]@ax[:,None]*ax).mean(0),axis=1).mean(); h[q]=t if r(t<.2)<r(t>.8) else 1-t
    return h
def teeth():
    M,mm=load('T_Body_MaskMap'); S=M.shape[0]; w,d=where('tooth',S,height(),6); ao=M[...,1].astype(f4)/255; root=w&(d>.6); was=np.median(ao[root])
    if was>.40: print('teeth already done, shade at the root %.2f'%was); return
    M[...,1][w]=((.50+.50*ao[w])*255+.5).astype(np.uint8); save('T_Body_MaskMap',M,mm)
    C,cm=load('T_Body_Obsidian_BaseColor'); lin=lambda c:np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4); srgb=lambda c:np.where(c<=.0031308,c*12.92,1.055*np.maximum(c,0)**(1/2.4)-.055); L=lin(C[...,:3][w].astype(float)/255); q=d[w]; b=np.linspace(0,1,9); mid=(b[1:]+b[:-1])/2; now=np.array([L[(q>=a)&(q<=e)].mean(0) for a,e in zip(b[:-1],b[1:])]); tip,rt=lin(np.array((140,123,96))/255.),lin(np.array((92,66,41))/255.); goal=tip+(rt-tip)*ss(.05,1.,mid)[:,None]; k=np.stack([np.interp(q,mid,goal[:,c]/np.maximum(now[:,c],1e-4)) for c in range(3)],1)
    L=np.clip(L,None,None)*np.minimum(k,9.); o=C[...,:3]; o[w]=(srgb(np.clip(L,0,1))*255+.5).astype(np.uint8); C[...,:3]=o; save('T_Body_Obsidian_BaseColor',C,cm); print('teeth: shade at the root was %.2f now %.2f, texels %d, paint tip to root was'%(was,.5+.5*was,w.sum()),(srgb(now)*255).round().astype(int).tolist()[::3],'now',(srgb(goal)*255).round().astype(int).tolist()[::3])
def sky(c,n,tree,m=128):          # rays into the half space over every triangle: distance, triangle hit, hit or not
    i=np.arange(m)+.5; a=np.pi*(1+5**.5)*i; r=np.sqrt(i/m); e=np.where(np.abs(n[:,2:])<.9,np.array((0,0,1.)),np.array((1.,0,0))); u=np.cross(n,e); u/=np.linalg.norm(u,axis=1,keepdims=True); w=np.cross(n,u); D=(u[:,None]*(r*np.cos(a))[None,:,None]+w[:,None]*(r*np.sin(a))[None,:,None]+n[:,None]*np.sqrt(1-r*r)[None,:,None]).reshape(-1,3); t,h=tree.rays(np.repeat(c+n*.0015,m,0),D,1e-4,.45); return h.reshape(-1,m),((h>=0)&(t<.45)).reshape(-1,m)
def pts(x,F,ar,k,n): o=np.zeros(n); d=np.zeros(n); [(np.add.at(o,F[k][:,j],(x*ar)[k]),np.add.at(d,F[k][:,j],ar[k])) for j in range(3)]; return o/np.maximum(d,1e-15)          # triangle numbers -> point numbers
def solid(): v=g['v'].astype(float); F=T[:,:,0]; q=v[F]; n=np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]); l=np.linalg.norm(n,axis=1); return v,F,q,q.mean(1),n/(l[:,None]+1e-12),l
def lip():          # a few gum triangles lie outside, below the black lip: a red patch with straight edges on the jaw. They are lip now
    v,F,q,c,n,ar=solid(); k=np.nonzero((g['tlabel'].astype(str)=='mouthD')&(n[:,2]<.35))[0]; light=1-sky(c[k],n[k],cw.Tree(q.reshape(-1,9)))[1].mean(1); C,cm=load('T_Body_Obsidian_BaseColor'); S=C.shape[0]; i=np.clip((uv[T[k][:,:,1]].mean(1)*S).astype(int),0,S-1); o=C[i[:,1],i[:,0],:3].astype(float); red=o[:,0]/np.maximum(o[:,1:].mean(1),1)>1.4; bad=k[(light>.8)&red]
    if len(bad)<8: print('lip already black',len(bad)); return
    x=np.zeros(len(F)); x[bad]=1; _,w=where('skin',S,pts(x,F,ar,pt=='skin',len(v)),1); w=ss(.15,.6,w); z=w>.01; y=w[z][:,None]; o=C[...,:3][z].astype(float); C3=C[...,:3]; C3[z]=(o*(1-y)+np.array((29,25,26.))*np.clip(o.mean(1,keepdims=True)/np.median(o.mean(1)),.8,1.25)*y+.5).astype(np.uint8); C[...,:3]=C3; save('T_Body_Obsidian_BaseColor',C,cm); M,mm=load('T_Body_MaskMap')
    for ch,val in((2,20.),(3,122.)): b=M[...,ch]; b[z]=(b[z]*(1-y[:,0])+val*y[:,0]+.5).astype(np.uint8)
    save('T_Body_MaskMap',M,mm); print('lip: %d gum triangles outside painted black'%len(bad))
def cavity(say=print):          # share of every point that lies inside the mouth (what it sees is mouth), and how much light gets in there
    v,F,q,c,n,ar=solid(); lb=g['tlabel'].astype(str); mouth=np.char.startswith(lb,'mouth')|(pt=='tongue')|(pt=='tooth'); near=np.nonzero((pt=='skin')&~mouth&(np.abs(c[:,0])<.10)&(c[:,1]>.40)&(c[:,1]<.92)&(c[:,2]>1.56)&(c[:,2]<1.92))[0]; h,hit=sky(c[near],n[near],cw.Tree(q.reshape(-1,9))); light=1-hit.mean(1); ins=mouth.astype(float)
    for _ in range(6): ins[near]=ss(.42,.62,np.where(hit,ins[np.maximum(h,0)],0).mean(1))
    say('inside of the mouth: %d triangles of the head skin, light that gets in p10/50/90'%(ins[near]>.5).sum(),np.percentile(light[ins[near]>.5],[10,50,90]).round(2)); W=np.zeros(len(F)); W[near]=ins[near]; Li=np.ones(len(F)); Li[near]=light; k=pt=='skin'; return pts(W,F,ar,k,len(v)),pts(Li,F,ar,k,len(v))
def throat():          # floor of the mouth and throat were painted like the outer skin and lay in full light: dark wet flesh now
    W,Li=cavity(); M,mm=load('T_Body_MaskMap'); C,cm=load('T_Body_Obsidian_BaseColor'); S=M.shape[0]; _,w=where('skin',S,W,1); _,l=where('skin',S,Li,1); w=np.clip(w,0,1); q=w>.02; full=w>.9; was=np.median(M[...,1][full])/255
    if was<.42: print('throat already done, shade %.2f'%was); return
    x=w[q][:,None]; l=np.clip(l[q],0,1)[:,None]; o=C[...,:3][q].astype(float); lum=o.mean(1,keepdims=True); flesh=(np.array((58,20,19.))*(.45+.55*ss(.05,.45,l)))*np.clip(lum/np.median(lum),.75,1.25); C3=C[...,:3]; C3[q]=np.clip(o*(1-x)+flesh*x+.5,0,255).astype(np.uint8); C[...,:3]=C3; save('T_Body_Obsidian_BaseColor',C,cm)
    for ch,val in((1,255*(.08+.62*l)),(2,np.full_like(l,46)),(3,np.full_like(l,168))): y=M[...,ch]; y[q]=np.clip(y[q]*(1-x[:,0])+val[:,0]*x[:,0]+.5,0,255).astype(np.uint8)
    save('T_Body_MaskMap',M,mm); print('throat: shade was %.2f now %.2f, texels %d'%(was,np.median(M[...,1][full])/255,full.sum()))
def places(k,S):          # texel by texel: is it one of these triangles, and where in head space (mm)
    import body as B_; h=(B_.w2h(g['v'].astype(float))*1000).astype(f4); o,i=cw.raster(uv[T[k][:,:,1]]*S,h[T[k][:,:,0]],S,S); return i.reshape(S,S)>=0,o.reshape(S,S,3)
def near_mouth():
    import body as B_; h=B_.w2h(g['v'].astype(float))*1000; c=h[T[:,:,0]].mean(1); lb=g['tlabel'].astype(str); return c,lb,(pt=='skin')&(c[:,1]>30)&(np.abs(c[:,0])<95)&(np.char.startswith(lb,'mouth')|(lb=='head'))
def wet():          # the shine of lips and gums breaks up into small wet spots, and the black lip is duller than the gum
    from scipy.ndimage import map_coordinates; M,mm=load('T_Body_MaskMap'); S=M.shape[0]; c,lb,near=near_mouth(); k=near&np.char.startswith(lb,'mouth'); m,q=places(k,S); a=M[...,3].astype(f4); was=np.percentile(a[m],[10,50,90])
    if was[1]<165: print('lips already dull',was.round()); return
    C,_=load('T_Body_Obsidian_BaseColor'); rng=np.random.default_rng(7); box=rng.random((48,48,48)).astype(f4); x=q[m]; n=lambda size:map_coordinates(box,((x+500)/size%48).T,order=1,mode='grid-wrap'); spots=ss(.36,.66,.62*n(2.6)+.38*n(.9)); col=C[...,:3][m].astype(f4); black=1-ss(1.25,1.9,col[:,0]/np.maximum(col[:,1:].mean(1),1))
    a[m]=a[m]*(.50+.30*spots)*(1-.16*black)+16*spots; M[...,3]=np.clip(a+.5,0,255).astype(np.uint8); save('T_Body_MaskMap',M,mm); print('lips and gums: smoothness p10/50/90 was',was.round(),'now',np.percentile(a[m],[10,50,90]).round())
def seam():          # texels along the edge between two charts at the mouth that are much lighter than what is around them
    import cv2; C,cm=load('T_Body_Obsidian_BaseColor'); S=C.shape[0]; c,lb,near=near_mouth(); E={}; pts_=[]
    for i in np.nonzero(near)[0]:
        for a,b in((0,1),(1,2),(2,0)): E.setdefault((min(T[i,a,0],T[i,b,0]),max(T[i,a,0],T[i,b,0])),[]).append((i,T[i,a,1],T[i,b,1]))
    for l in E.values():
        if len(l)==2 and {l[0][1],l[0][2]}!={l[1][1],l[1][2]} and (lb[l[0][0]]!=lb[l[1][0]]):
            for _,a,b in l: n=int(np.abs(uv[a]-uv[b]).max()*S)+2; t=np.linspace(0,1,n)[:,None]; pts_.append(uv[a]*(1-t)*S+uv[b]*t*S)
    p=np.concatenate(pts_).astype(int); line=np.zeros((S,S),bool); line[np.clip(p[:,1],0,S-1),np.clip(p[:,0],0,S-1)]=True; band=binary_dilation(line,iterations=7); y,x=np.nonzero(band); y0,y1,x0,x1=max(y.min()-20,0),y.max()+21,max(x.min()-20,0),x.max()+21; o=C[y0:y1,x0:x1,:3].copy(); b=band[y0:y1,x0:x1]; mid=cv2.medianBlur(o,25); d=o.astype(int).mean(2)-mid.astype(int).mean(2); w=np.clip(G(((d>9)&b).astype(f4),1.)*2.2,0,1)*b; w=np.where(d>9,1.,w)*b
    if ((d>9)&b).sum()<200: print('seam already clean'); return
    o=(o*(1-w[...,None])+mid*w[...,None]+.5).astype(np.uint8); full=C[...,:3]; full[y0:y1,x0:x1]=o; C[...,:3]=full; save('T_Body_Obsidian_BaseColor',C,cm); print('seam of the lips: %d light texels painted over, lightest was %.0f above its surroundings'%(((d>9)&b).sum(),d[b].max()))
if __name__=='__main__': t0=time.time(); tongue(); teeth(); throat(); lip(); wet(); seam(); print('%.1fs'%(time.time()-t0))
