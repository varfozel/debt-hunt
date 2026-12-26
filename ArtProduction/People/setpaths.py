"""setpaths.py NEW_ROOT NEW_LIBRARY : writes your own folders into all scripts here, e.g.  python setpaths.py D:/work D:/library
NEW_ROOT replaces E:/bratgame, NEW_LIBRARY replaces E:/library. Run it once."""
import os,sys
if len(sys.argv)!=3: sys.exit(__doc__)
new,lib=[a.replace('\\','/').rstrip('/') for a in sys.argv[1:]]; bash=lambda p: '/'+p[0].lower()+p[2:] if p[1:2]==':' else p; n=0
for d,_,files in os.walk(os.path.dirname(os.path.abspath(__file__))):
    for f in files:
        if f in ('setpaths.py','README.md') or not f.endswith(('.py','.sh','.bat','.json','.md','.txt')): continue
        p=os.path.join(d,f); s=open(p,encoding='utf-8',newline='').read(); t=s
        for a,b in (('E:/bratgame',new),('E:\\bratgame',new.replace('/','\\')),('/e/bratgame',bash(new)),('E:/library',lib),('/e/library',bash(lib))): t=t.replace(a,b)
        if t!=s: open(p,'w',encoding='utf-8',newline='').write(t); n+=1; print(os.path.relpath(p))
print(n,'files changed')
