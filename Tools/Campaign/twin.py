# A twin of the built game under another product name ("Debt Test" instead of "Debt Hunt"): own saves, own settings, own entry in the
# firewall. The tests play with the twin, so you can play the real one at the same time and find everything as you left it.
#   twin.py GAME.exe FOLDER [MARK]      prints the exe of the twin; does nothing when the twin is already up to date
# MARK are the last letters of the new name, "Test" when left out. Another mark makes another twin.
import json, os, shutil, struct, sys

def lz4(src,size):
    out=bytearray(); i=0; n=len(src)
    while i<n:
        t=src[i]; i+=1; l=t>>4
        if l==15:
            while True:
                b=src[i]; i+=1; l+=b
                if b!=255: break
        out+=src[i:i+l]; i+=l
        if i>=n: break
        o=src[i]|src[i+1]<<8; i+=2; m=t&15
        if m==15:
            while True:
                b=src[i]; i+=1; m+=b
                if b!=255: break
        m+=4; s=len(out)-o
        if o>=m: out+=out[s:s+m]
        else:
            for k in range(m): out.append(out[s+k])
    if len(out)!=size: raise ValueError(f'a block has {len(out)} bytes instead of {size}')
    return bytes(out)

def text(s): b=s.encode('utf-8'); return struct.pack('<I',len(b))+b+b'\0'*(-len(b)%4)

# PlayerSettings begin with the company, the product follows at once.
def replaced(data,company,old,new):
    a=text(company)+text(old); b=text(company)+text(new)
    if len(a)!=len(b) or data.count(a)!=1: raise ValueError(f'the name of the game was found {data.count(a)} times')
    return data.replace(a,b)

def pack(source,target,change):
    with open(source,'rb') as f:
        def word():
            b=bytearray()
            while True:
                c=f.read(1)
                if c in (b'\0',b''): return bytes(b)
                b+=c
        def even():
            if f.tell()%16: f.seek(16-f.tell()%16,1)
        kind=word(); version,=struct.unpack('>I',f.read(4)); a,b=word(),word(); size,ci,ui,flags=struct.unpack('>qIII',f.read(20))
        if kind!=b'UnityFS': raise ValueError('not an archive of Unity')
        if version>=7: even()
        if flags&0x80: at=f.tell(); f.seek(size-ci); raw=f.read(ci); f.seek(at)
        else: raw=f.read(ci)
        if flags&0x200: even()
        start=f.tell(); how=flags&0x3f
        info=raw if how==0 else lz4(raw,ui) if how in (2,3) else None
        if info is None: raise ValueError(f'unknown compression {how}')
        blocks=[struct.unpack_from('>IIH',info,20+10*i) for i in range(struct.unpack_from('>i',info,16)[0])]
        p=20+10*len(blocks); rest=info[p:]; count,=struct.unpack_from('>i',info,p); p+=4; nodes={}
        for _ in range(count):
            offset,length,_flags=struct.unpack_from('>qqI',info,p); p+=20; e=info.index(b'\0',p); nodes[info[p:e].decode()]=(offset,length); p=e+1
        lo,length=nodes['globalgamemanagers']; hi=lo+length
        # The blocks that hold the settings are opened, changed and written back as they are. All others are copied.
        fresh={}; plain=0; place=start; first=None; held=bytearray(); hit=[]
        for i,(u,c,fl) in enumerate(blocks):
            if plain<hi and plain+u>lo:
                if first is None: first=plain
                f.seek(place); d=f.read(c); k=fl&0x3f
                if k not in (0,2,3): raise ValueError(f'unknown compression {k} in a block')
                held+=d if k==0 else lz4(d,u); hit.append(i)
            plain+=u; place+=c
        body=bytes(held); part=body[lo-first:hi-first]; body=body[:lo-first]+change(part)+body[hi-first:]; q=0
        for i in hit: u=blocks[i][0]; fresh[i]=body[q:q+u]; q+=u
        new=[(u,u,fl&~0x3f) if i in fresh else (u,c,fl) for i,(u,c,fl) in enumerate(blocks)]
        info2=info[:16]+struct.pack('>i',len(new))+b''.join(struct.pack('>IIH',*x) for x in new)+rest
        with open(target,'wb') as g:
            head=kind+b'\0'+struct.pack('>I',version)+a+b'\0'+b+b'\0'; at=len(head); g.write(head+b'\0'*20)
            def even2():
                if g.tell()%16: g.write(b'\0'*(16-g.tell()%16))
            if version>=7: even2()
            if not flags&0x80: g.write(info2)
            if flags&0x200: even2()
            place=start
            for i,(u,c,fl) in enumerate(blocks):
                if i in fresh: g.write(fresh[i])
                else:
                    f.seek(place); left=c
                    while left: d=f.read(min(left,1<<22)); g.write(d); left-=len(d)
                place+=c
            if flags&0x80: g.write(info2)
            total=g.tell(); g.seek(at); g.write(struct.pack('>qIII',total,len(info2),len(info2),flags&~0x3f))

def names(exe):
    lines=open(exe[:-4]+'_Data/app.info',encoding='utf-8-sig').read().splitlines(); return lines[0].strip(),lines[1].strip()

def twin(exe,folder,mark='Test'):
    """(exe of the twin, company, product). Raises when the game cannot be renamed safely."""
    exe=exe.replace('\\','/'); base=os.path.dirname(exe); stem=os.path.basename(exe)[:-4]; company,product=names(exe)
    other=product[:-len(mark)]+mark if len(product)>len(mark)+1 else product+mark
    if len(other.encode())!=len(product.encode()) or other==product: raise ValueError('no other name of the same length for '+product)
    target=f'{folder}/{stem}{mark}.exe'; stamp=folder+'/twin.json'
    now={}
    for d,_,fs in os.walk(base):
        for n in fs:
            p=os.path.join(d,n).replace('\\','/'); s=os.stat(p); now[p[len(base)+1:]]=[s.st_size,int(s.st_mtime)]
    try: old=json.load(open(stamp))
    except (OSError,ValueError): old={}
    if old==now and os.path.exists(target): return target,company,other
    # Only ever a folder this script made itself.
    if os.path.isdir(folder) and os.listdir(folder) and not os.path.exists(stamp): raise ValueError(folder+' is not a twin')
    os.makedirs(folder,exist_ok=True); json.dump({},open(stamp,'w'))
    def there(rel):
        if rel==stem+'.exe': return f'{stem}{mark}.exe'
        return f'{stem}{mark}_Data/'+rel[len(stem)+6:] if rel.startswith(stem+'_Data/') else rel
    keep={there(r) for r in now}|{'twin.json'}
    for d,_,fs in os.walk(folder):
        for n in fs:
            p=os.path.join(d,n).replace('\\','/')
            if p[len(folder)+1:] not in keep: os.remove(p)
    done=False
    for rel,(size,when) in now.items():
        src,dst=f'{base}/{rel}',f'{folder}/{there(rel)}'; os.makedirs(os.path.dirname(dst),exist_ok=True)
        if rel==stem+'_Data/data.unity3d': pack(src,dst,lambda d: replaced(d,company,product,other)); done=True
        elif rel==stem+'_Data/globalgamemanagers': open(dst,'wb').write(replaced(open(src,'rb').read(),company,product,other)); done=True
        elif rel==stem+'_Data/app.info': open(dst,'w',encoding='utf-8',newline='\n').write(company+'\n'+other)
        elif old.get(rel)!=[size,when] or not os.path.exists(dst): shutil.copy2(src,dst)
    if not done: raise ValueError('neither data.unity3d nor globalgamemanagers')
    json.dump(now,open(stamp,'w')); return target,company,other

if __name__=='__main__': print(*twin(*sys.argv[1:4]),sep='\n')
