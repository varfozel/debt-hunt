# t_gait.py CLIP id... : make one gait, print numbers, draw sheet and curves
import sys,time; from core import *; import view,gait,styles
clip=sys.argv[1]; ids=sys.argv[2].split(',') if len(sys.argv)>2 else ['d2']
OUT=os.path.join(HERE,'look')
def report(g,tr,name,film=False):
    c=g.c; n=tr.n; K=g.K; one=n//K; P=g.P
    print(name,'T %.3f s  steps/min %.0f  step %.2f m'%(g.T,120/g.T,c['speed']*g.T/2),'hip drop %.3f offset %.3f heel-off %.2f push %.0f'%g.sol,'raised %.3f'%g.up,'com err mm %.1f'%(g.err*1e3))
    for k in SIDES: print('  ',k,{a:round(float(b),1) for a,b in g.m[k].items()})
    print('   head lower than standing by %.2f m, fore %.3f'%(P.J['Head'][2]-tr.at('Head',P.J['Head'])[:,2].mean(),g.c['fore']))
    print('   com up-down cm %.1f  pelvis %.1f  head %.1f side cm %.1f'%tuple(100*np.ptp(x) for x in (g.path[:,2],tr.root[:,2],tr.at('Head',P.J['Head'])[:,2],g.path[:,0])))
    fr=(np.arange(8)*one/8).round().astype(int); tv=np.zeros((n,2)); tv[:]=-(g.et[:2]*c['speed'])*np.arange(n)[:,None]*gait.DT; lab=['%d%%'%(100*f/one) for f in fr]
    view.sheet(os.path.join(OUT,name+'.jpg'),tr,fr,cell=(190,320),travel=tv,labels=lab,title=name+'  one stride',at=[0,tr.root[:,1].mean(),P.height*1.13/2-.06])
    x=np.arange(one+1)*100/one; ix=np.arange(one+1)%n; L=lambda b:log(T_(tr.G[PAR[b]])@tr.G[b]) ; A=(90,150,230); B=(230,120,80); R=(150,150,150); pan=[]; h=one//2
    ref=styles.REF.get(clip,{})
    def two(t,f,yl=None,key=None):
        ls=[]
        if key in ref: r=np.array(ref[key]); ls.append((r[:,0],r[:,1],R,1))
        ls+=[(x,f('Left')[ix],A),(x,f('Right')[(ix+h)%n],B)]; pan.append((t,ls,yl))
    two('hip flexion',lambda k:-L(k+'UpperLeg')[:,0],None,'hip'); two('thigh world',lambda k:-log(tr.G[k+'UpperLeg'])[:,0]); two('knee',lambda k:L(k+'LowerLeg')[:,0],None,'knee'); two('ankle (+up)',lambda k:-L(k+'Foot')[:,0],None,'ankle'); two('foot pitch (+toe up)',lambda k:-log(tr.G[k+'Foot'])[:,0])
    two('shoulder flex',lambda k:-L(k+'UpperArm')[:,0]); two('elbow',lambda k:np.degrees(np.arccos(np.clip((mv(tr.G[k+'UpperArm'],P.arm[k].d1)*mv(tr.G[k+'LowerArm'],P.arm[k].d2)).sum(-1),-1,1)))); two('ankle height m',lambda k:tr.Q[k+'Foot'][:,2]); two('hip height m',lambda k:tr.Q[k+'UpperLeg'][:,2]); two('hand height m',lambda k:tr.Q[k+'Hand'][:,2])
    pan.append(('pelvis yaw blue roll red pitch grey',[(x,g.pel[0][ix]+0*x,A),(x,g.pel[2][ix]+0*x,B),(x,g.pel[1][ix]+0*x,R)],None)); pan.append(('chest yaw blue roll red pitch grey',[(x,g.tho[0][ix]+0*x,A),(x,g.tho[2][ix]+0*x,B),(x,g.tho[1][ix]+0*x,R)],None)); pan.append(('com z cm',[(x,100*g.path[ix,2],A)],None)); pan.append(('com side cm',[(x,100*g.path[ix,0],A)],None)); pan.append(('ground force /weight',[(x,g.F[ix],A)],None))
    view.plot(os.path.join(OUT,name+'_c.jpg'),pan)
    if film: view.film(os.path.join(OUT,name+'.mp4'),tr,travel=tv,fps=240)
if __name__=='__main__':
    for c in ids:
        t=time.time(); P=Person(c); g=gait.Gait(P,**styles.get(clip,c)); tr=g.make(); report(g,tr,clip+'_'+c); print('   %.1f s'%(time.time()-t))
