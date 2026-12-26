"""batch.py CLIPS IDS     makes and stores clips without pictures, one line each; stops for nothing. 'body' = everything a debtor has besides the gaits, 'boss' = the collector's own, 'arms'
In order: clips that need another one (LieDead, GetUp, ArmsClimb) come in a second round."""
import sys,os,time,traceback
import multiprocessing as mp
from core import *
BODY='Idle,CrouchIdle,HoldLight,HoldItem,HoldLightCrouch,HoldItemCrouch,HoldSpear,Carry,Use,Throw,Thrust,Swing,Hit,Warm,Jump,Fall,Land,Climb,PullCartIdle,Death,LieDead,GetUp,Vault,VaultLight'
BOSS='CollectorIdle,CollectorCount,CollectorNod,CollectorPoint,CollectorTurn,CollectorTurnRight,CollectorLedger,CollectorWait,CollectorKnock,CollectorTake,CollectorLeave'
ARMS_='ArmsIdle,ArmsWalk,ArmsRun,ArmsHoldLight,ArmsHoldItem,ArmsHoldSpear,ArmsHoldAxe,ArmsUse,ArmsThrow,ArmsThrust,ArmsSwing,ArmsClimb,ArmsCart,ArmsDeath'
LATE=('LieDead','GetUp','ArmsClimb','Vault','VaultLight','CollectorLeave')
def job(a):
    c,w=a; t=time.time()
    try:
        import acts,extra,store; A,tr,m=acts.build(c,w); store.save(tr,c,**m); return '%-14s %-3s ok %5.1f s%s'%(c,w,time.time()-t,' strain %.1f pull %.0f mm'%(A.strain,getattr(A,'pull',0)*1e3) if hasattr(A,'strain') else '')
    except Exception: return '%s %s FAILED\n%s'%(c,w,traceback.format_exc())
if __name__=='__main__':
    cl=sys.argv[1].replace('body',BODY).replace('boss',BOSS).replace('arms',ARMS_).split(','); ids=(['d1','d2','d3','d4','col'] if sys.argv[2]=='all' else sys.argv[2].split(',')); t=time.time(); bad=0; n=0
    with mp.Pool(int(os.environ.get('PROCS','4'))) as p:
        for late in(False,True):
            jobs=[(c,w) for w in ids for c in cl if (c in LATE)==late and not(c.startswith('Arms') and w=='col') and not(c.startswith('Collector') and w!='col') and not(c=='VaultLight' and w=='col')]; n+=len(jobs)
            for r in p.imap_unordered(job,jobs): print(r,flush=True); bad+='FAILED' in r
    print('ALL DONE',n,'clips,',bad,'failed, %.0f s'%(time.time()-t),flush=True)
