"""clips on disk: rotations relative to the parent (rest pose axes), hips, pack offset, events. 30 fps"""
from core import *
import gait
def save(tr,clip,g=None,**meta):
    if g is not None:
        meta={**dict(loop=True,speed=g.c['speed'],dir=g.c['dir'],mask='full',strides=g.K),**g.events(),**meta}; tr=pick(tr,np.arange(0,tr.n,gait.SUB))
    import hangs
    if clip in hangs.FREE and hangs.aside(tr,1/FPS,bool(meta.get('loop')))>0: meta['aside']=1
    L=tr.L(); d=os.path.join(HERE,'data',tr.P.id); os.makedirs(d,exist_ok=True); lp=tr.loc.get('Pack',np.zeros((tr.n,3))); lp=mv(T_(tr.G['UpperChest']),lp)
    np.savez(os.path.join(d,clip+'.npz'),L=np.stack([np.broadcast_to(L[b],(tr.n,3,3)) for b in NAMES],1).astype(np.float32),hips=tr.root,pack=lp,slide=np.stack([mv(T_(tr.G['UpperChest']),tr.slide.get(k,np.zeros((tr.n,3)))) for k in SIDES],1),meta=json.dumps(meta))
def load(who,clip,P=None):
    z=np.load(os.path.join(HERE,'data',who,clip+'.npz')); P=P or Person(who); L=z['L'].astype(float); tr=Track(P,len(L)); tr.hips(z['hips'],L[:,0]); 
    for i,b in enumerate(NAMES):
        if b!='Hips': tr.turn(b,L[:,i])
        if b.endswith('Shoulder') and 'slide' in z.files:
            k=b[:-8]; d=z['slide'][:,SIDES.index(k)]
            if np.abs(d).max()>0: tr.move_arm(k,mv(tr.G['UpperChest'],d))
    if np.abs(z['pack']).max()>0: tr.loc['Pack']=mv(tr.G['UpperChest'],z['pack']); tr.Q['Pack']=tr.Q['Pack']+tr.loc['Pack']
    tr.meta=json.loads(str(z['meta'])); return tr
