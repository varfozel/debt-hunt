# make.py CLIPS IDS [look]   makes clips and stores them in data/<id>/<clip>.npz; "look" also draws sheets. CLIPS: names or 'gaits'
import sys,os,time,json,traceback
for v in ('OPENBLAS_NUM_THREADS','MKL_NUM_THREADS'): os.environ[v]='1'
import multiprocessing as mp
def job(a):
    clip,who,look=a
    try:
        from core import Person; import t_gait,gait,styles
        t=time.time(); P=Person(who); g=gait.Gait(P,**styles.get(clip,who)); tr=g.make(); import io,contextlib; b=io.StringIO()
        with contextlib.redirect_stdout(b):
            if look: t_gait.report(g,tr,clip+'_'+who)
        import store; store.save(tr,clip,g); return b.getvalue()+'   %s %s %.1f s'%(clip,who,time.time()-t)
    except Exception: return clip+' '+who+'\n'+traceback.format_exc()
if __name__=='__main__':
    import styles; cl=list(styles.BASE) if sys.argv[1]=='gaits' else sys.argv[1].split(','); ids=sys.argv[2].split(',') if len(sys.argv)>2 and sys.argv[2]!='all' else ['d1','d2','d3','d4']; look='look' in sys.argv
    jobs=[(c,w,look) for c in cl for w in ids]
    with mp.Pool(min(int(os.environ.get('PROCS','3')),len(jobs))) as p:
        for r in p.imap(job,jobs): print(r,flush=True)
