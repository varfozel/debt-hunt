"""The bilberry stood in the woods like a plastic plant: its leaves were bluish green, all alike. Late October: olive and dark green, a good part
wine red or rusty, twigs brown green. Only the colours in the model change, everything else is written back as it was."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import sys,os,colorsys,numpy as np,bpy
import addon_utils
R=(DH_WORK + '/'); F='Assets/Art/Production/Atlas/DH_BILBERRY/DH_BILBERRY_V01.fbx'
mod=None
for p in sys.path+[os.path.join(bpy.utils.system_resource('SCRIPTS'),'addons_core')]:
    if os.path.isdir(os.path.join(p,'io_scene_fbx')): sys.path.insert(0,p); mod=p; break
from io_scene_fbx import parse_fbx,encode_bin
from io_scene_fbx import data_types as dt
tree,version=parse_fbx.parse((DH_PROJECT + '/')+F)
print('BERRY version',version,'from',mod)
def find(e,*ids):
    if not ids: yield e; return
    for c in e.elems:
        if c.id==ids[0]: yield from find(c,*ids[1:])
geo=[g for g in find(tree,b'Objects',b'Geometry')]
assert len(geo)==1; g=geo[0]
P=np.array(next(find(g,b'Vertices')).props[0]).reshape(-1,3); poly=np.array(next(find(g,b'PolygonVertexIndex')).props[0])
layer=next(find(g,b'LayerElementColor')); names=[(c.id,c.props[0] if c.id in(b'MappingInformationType',b'ReferenceInformationType') else len(c.props[0]) if c.props and hasattr(c.props[0],'__len__') else c.props) for c in layer.elems]; print('BERRY',names)
col=next(find(layer,b'Colors')); idx=next(find(layer,b'ColorIndex'),None); C=np.array(col.props[0],np.float64).reshape(-1,4)
corner=np.where(poly<0,-poly-1,poly); ends=np.flatnonzero(poly<0); starts=np.r_[0,ends[:-1]+1]
I=np.array(idx.props[0]) if idx else np.arange(len(corner)); print('BERRY corners',len(corner),'colours',len(C),'polygons',len(ends))
print('BERRY raw colours',np.round(np.unique(C.round(3),axis=0)[:6],3),C.max(0).round(3))
if '--write' in sys.argv:
    # Which polygons belong together: a leaf is one or two of them, a twig a long row.
    up=list(range(len(ends)))
    def top(x):
        while up[x]!=x: up[x]=up[up[x]]; x=up[x]
        return x
    at={}
    for k,(a,b) in enumerate(zip(starts,ends)):
        for v in corner[a:b+1]:
            q=tuple(np.round(P[v],5))
            if q in at: up[top(k)]=top(at[q])
            else: at[q]=k
    parts={}
    for k in range(len(ends)): parts.setdefault(top(k),[]).append(k)
    rng=np.random.default_rng(15); new=np.zeros((len(corner),4)); count={}
    # As the shader takes them: plain numbers, not sRGB. Each shoot has its own age.
    leaf=[(.066,.072,.020),(.047,.055,.017),(.105,.040,.019),(.082,.028,.017),(.098,.070,.024)]; twig=(.052,.046,.020)
    old=C[I]
    for ids in parts.values():
        c=np.concatenate([np.arange(starts[k],ends[k]+1) for k in ids]); m=P[corner[c]].mean(0); size=np.ptp(P[corner[c]],0).max()
        green=old[c,1].mean()>old[c,0].mean()*1.5
        count[(len(ids),bool(green))]=count.get((len(ids),bool(green)),0)+1
        spare=None
        for k in ids:
            r=np.arange(starts[k],ends[k]+1); grn=old[r,1].mean()>old[r,0].mean()*1.5
            if not grn: tone=np.array(twig)*rng.uniform(.8,1.1)
            else:
                # Leaves of one shoot are nearly of one age. The two halves of a leaf have one colour.
                q=P[corner[r]].mean(0); ax=[i for i in range(3) if i!=int(np.argmin(np.abs(P.min(0))))]
                s=int((np.arctan2(m[ax[0]],m[ax[1]])/(2*np.pi)+.5)*8)%8; u=(s*.618+(spare if spare is not None else rng.uniform(0,.24)))%1
                if len(ids)<=8: spare=(u-s*.618)%1
                tone=np.array(leaf[0] if u<.36 else leaf[1] if u<.56 else leaf[2] if u<.76 else leaf[3] if u<.86 else leaf[4])*(rng.uniform(.82,1.12) if spare is None or k==ids[0] else last)
                last=1 if k!=ids[0] else tone.sum()/max(1e-6,np.array(leaf[0] if u<.36 else leaf[1] if u<.56 else leaf[2] if u<.76 else leaf[3] if u<.86 else leaf[4]).sum())
            shade=old[r,1]/max(old[r,1].mean(),1e-6)
            new[r,:3]=tone*np.clip(shade,.7,1.3)[:,None]; new[r,3]=old[r,3]
    print('BERRY parts',count,'mean',old[:,:3].mean(0).round(3),'->',new[:,:3].mean(0).round(3))
    # Every corner gets its own colour now.
    # Write the tree again with the same types.
    def build(e):
        x=encode_bin.FBXElem(e.id)
        for v,t in zip(e.props,bytes(e.props_type)):
            t=bytes([t]) if isinstance(t,int) else t
            if e is col: v=new.reshape(-1)
            if e is idx: v=np.arange(len(corner))
            f={b'B':x.add_bool if hasattr(x,'add_bool') else None,b'C':getattr(x,'add_char',None) or getattr(x,'add_bool',None),b'Z':getattr(x,'add_int8',None),b'Y':x.add_int16,b'I':x.add_int32,b'L':x.add_int64,b'F':x.add_float32,b'D':x.add_float64,b'S':x.add_string,b'R':x.add_bytes,
               b'f':x.add_float32_array,b'd':x.add_float64_array,b'i':x.add_int32_array,b'l':x.add_int64_array,b'b':x.add_bool_array,b'c':getattr(x,'add_byte_array',None)}[t]
            f(np.array(v,dtype={b'f':np.float32,b'd':np.float64,b'i':np.int32,b'l':np.int64,b'b':bool,b'c':np.int8}[t]) if t in b'fdilbc' and t.islower() else v)
        for c in e.elems: x.elems.append(build(c))
        return x
    root=encode_bin.FBXElem(b'')
    for c in tree.elems: root.elems.append(build(c))
    out=R+'work/forest_berry/'+F; os.makedirs(os.path.dirname(out),exist_ok=True); encode_bin.write(out,root,version); print('BERRY written',os.path.getsize(out),'bytes, before',os.path.getsize((DH_PROJECT + '/')+F))
    t2,_=parse_fbx.parse(out)
    same=0; diff=[]
    def cmp(a,b,path):
        global same
        if a.id!=b.id or len(a.props)!=len(b.props) or bytes(a.props_type)!=bytes(b.props_type) or len(a.elems)!=len(b.elems): diff.append(path+[a.id,'shape']); return
        for u,v in zip(a.props,b.props):
            ok=np.array_equal(np.array(u),np.array(v)) if hasattr(u,'__len__') and not isinstance(u,(bytes,str)) else u==v
            if ok: same+=1
            else: diff.append(path+[a.id])
        for x,y in zip(a.elems,b.elems): cmp(x,y,path+[a.id])
    cmp(tree,t2,[]); print('BERRY same values',same,'different',diff)
