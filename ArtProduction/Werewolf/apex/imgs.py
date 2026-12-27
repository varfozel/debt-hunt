import zlib,struct,numpy as np
def png(path,a,level=6):       # a: bottom row first, uint8 or uint16
    a=a[::-1]; a=a[...,None] if a.ndim==2 else a; h,w,ch=a.shape; bd=8 if a.dtype==np.uint8 else 16; b=np.ascontiguousarray(a if bd==8 else a.astype('>u2')).view(np.uint8).reshape(h,-1); bp=ch*bd//8; r=np.zeros((h,b.shape[1]+1),np.uint8); r[:,0]=2; r[0,1:]=b[0]; r[1:,1:]=b[1:]-b[:-1]; ck=lambda t,d:struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)); open(path,'wb').write(b'\x89PNG\r\n\x1a\n'+ck(b'IHDR',struct.pack('>IIBBBBB',w,h,bd,{1:0,2:4,3:2,4:6}[ch],0,0,0))+ck(b'IDAT',zlib.compress(r.tobytes(),level))+ck(b'IEND',b''))
def srgb(x): x=np.clip(x,0,1); return np.where(x<=.0031308,x*12.92,1.055*np.power(np.maximum(x,1e-9),1/2.4)-.055)
def lin(x): return np.where(x<=.04045,x/12.92,((x+.055)/1.055)**2.4)
def half(a): return (a[::2,::2].astype(np.float32)+a[1::2,::2]+a[::2,1::2]+a[1::2,1::2])/4
def up(a,S):                   # bilinear enlarge of a square map
    s=a.shape[0]
    if s==S: return a
    x=(np.arange(S)+.5)*s/S-.5; i=np.clip(np.floor(x).astype(int),0,s-2); t=np.clip(x-i,0,1).astype(np.float32); q=a.astype(np.float32); sh=(S,)+(1,)*(q.ndim-1); r=q[i]*(1-t).reshape(sh)+q[i+1]*t.reshape(sh); sh=(1,S)+(1,)*(q.ndim-2); return r[:,i]*(1-t).reshape(sh)+r[:,i+1]*t.reshape(sh)
