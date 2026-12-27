# How bright is the sky as a whole, old and new, and with which base would the new one be as bright as the old one?
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys; sys.argv=['sky.py','none']
exec(open((DH_WORK + '/work/forest_lab/sky.py'),encoding='utf-8').read().replace(("exec(open('" + DH_WORK + "/work/forest_lab/sky_new.py',encoding='utf-8').read())"),"").split("if __name__=='__main__'")[0])
exec(open((DH_WORK + '/work/forest_lab/sky_new.py'),encoding='utf-8').read())
W,H=320,180
hours=look(); print(list(hours))
def lum(p): return (p*[.21,.72,.07]).sum(-1)
for n in hours:
    if n not in('dawn','day','golden','dusk','night','fullMoon','stormDay','stormNight','mistDay'): continue
    out=[]
    for name,f in [('old',old)]+[('%.2f'%b,(lambda b: lambda d,y,L,h,dr: last_(d,y,L,h,dr,b,7,1.8,.95,off=.543))(b)) for b in(.4,.5,.6,.7,.82)]:
        m=[];s=[]
        for yaw,pitch in((40,-22),(130,-22),(220,-22),(310,-22)):
            d=rays(yaw,pitch); p,c=frame(hours[n],d,3.3,f); up=d[...,1]>.12; l=lum(p)[up]; m.append(l.mean()); s.append(l.std())
        out.append('%s %.3f/%.3f'%(name,np.mean(m),np.mean(s)))
    print(n,'cover',hours[n]['cover'],' | '.join(out))
