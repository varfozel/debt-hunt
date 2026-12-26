"""make.py : builds the hare or the raven from nothing, or a part of it.
  python make.py hare                 everything
  python make.py hare from clips      this step and all after it
  python make.py raven only paint     one step alone
  python make.py raven look           pictures of model and movements, without Unity and without a graphics card -> Raven/look/
  python make.py hare install         copies model and textures over those in Assets/Art/Wildlife/Hare
Blender is looked for in the variable BLENDER, on the path and in its usual folder. T=8 allows eight threads, four are normal."""
import glob,os,shutil,subprocess,sys,time
HERE=os.path.dirname(os.path.abspath(__file__)); THREADS=os.environ.get('T','4')
# Step, what comes out of it, its programs in order. A star in front: runs inside Blender.
STEPS={
'Hare':[
    ('shape','the closed hide as a fine surface',['skel.py','mesh1.py']),
    ('quads','even quads, lids round the eyes, both halves',['*quad.py 2000:0 2100:0 2100:1 2200:0 2200:1 2300:0 2300:1','mesh2.py pick 2350','mesh2.py best m0.npz 1.12 3']),
    ('levels','texture layout, three levels of detail, skin weights',['*unwrap.py 3700 880','coat.py','weights.py']),
    ('paint','the three textures in tex/',['paint.py 2048']),
    ('clips','all movements',['clips.py bake']),
    ('fbx','out/Hare.fbx, read back and compared',['*export.py out/Hare.fbx','*verify.py out/Hare.fbx'])],
'Raven':[
    ('paint','the three textures in tex/',['paint.py plum']),          # first: the outline of the model comes from the transparency of the feathers
    ('model','four levels of detail with skin weights',['model.py']),
    ('clips','all movements',['clips.py bake']),
    ('fbx','out/Raven.fbx, read back and compared',['*export.py out/Raven.fbx','*verify.py out/Raven.fbx'])]}
LOOK={
'Hare':['clips.py strip look/gallop.jpg Run 0 .25 6 90,4,150','clips.py strip look/bound.jpg Bound 0 .35 6 90,4,120','clips.py strip look/hop.jpg Hop 0 .5 6 90,4,80','clips.py strip look/hook.jpg HookLeft 0 .366 6 90,4,96',
    'clips.py strip look/situp.jpg Up 0 .6 6 90,4,86,26','clips.py strip look/feed.jpg Feed .2 8.4 6 90,4,80','dump.py look/posed Sit:1','*look.py look/coat.jpg 900 700 plain look/posed0.npz view=60,8,0,0,.14,1.1,60'],
'Raven':['strip.py look/walk.jpg Walk 1 n=6 90,4','strip.py look/hop.jpg Hop 1 n=6 90,4','strip.py look/peck.jpg Peck 1 n=6 90,4','strip.py look/takeoff.jpg TakeOff 1 n=6 90,4 z=.3 span=1.4','strip.py look/flight.jpg Fly 1 n=6 0,8 90,4 span=1.6',
    'strip.py look/land.jpg Land 1 n=6 90,4 z=.3 span=1.4','*look.py look/plumage.jpg 900 700 plain p_stand.npz view=60,8,0,0,.2,1.5,60']}
def blender():
    for f in [os.environ.get('BLENDER'),shutil.which('blender')]+sorted(glob.glob('C:/Program Files/Blender Foundation/Blender*/blender.exe'),reverse=True)+['/Applications/Blender.app/Contents/MacOS/Blender']:
        if f and os.path.exists(f): return f
    sys.exit('Blender not found. Set the variable BLENDER to the path of the program.')
def words(line):
    """a time list like "0 .1 .2" may stand in quotes"""
    import shlex; return shlex.split(line.lstrip('*'))
def run(line,place):
    env=dict(os.environ,PYTHONIOENCODING='utf-8',PYTHONDONTWRITEBYTECODE='1',**{k:THREADS for k in ('OMP_NUM_THREADS','OPENBLAS_NUM_THREADS','MKL_NUM_THREADS','OPENCV_FOR_THREADS_NUM','LOKY_MAX_CPU_COUNT')}); a=words(line); t=time.time()
    c=[blender(),'-b','-t',THREADS,'--factory-startup','--python-exit-code','1','--python',a[0],'--',*a[1:]] if line[0]=='*' else [sys.executable,*a]
    r=subprocess.run(c,cwd=place,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,encoding='utf-8',errors='replace'); open(os.path.join(place,'make.log'),'a',encoding='utf-8').write(f'\n=== {line}\n{r.stdout}')
    if r.returncode or 'Traceback (most recent' in r.stdout: print(r.stdout[-3000:]); sys.exit(f'{a[0]} failed')
    print('    %-64s %4.0f s'%(line.lstrip('*')[:64],time.time()-t),flush=True); return r.stdout
def main(a):
    who=a[0].capitalize() if a else ''
    if who not in STEPS: sys.exit(__doc__)
    names=[s[0] for s in STEPS[who]]; place=os.path.join(HERE,who); a=a[1:]; [os.makedirs(os.path.join(place,d),exist_ok=True) for d in ('out','tex','look')]
    if a==['install']:
        game=os.path.normpath(os.path.join(HERE,'..','..','Assets','Art','Wildlife',who)); files=[f'out/{who}.fbx']+[f'tex/{who}_{k}.png' for k in ('BaseColor','Normal','Mask')]
        if not os.path.isdir(game): sys.exit(f'{game} is not there. This folder belongs into ArtProduction of the project.')
        for f in files: shutil.copyfile(os.path.join(place,f),os.path.join(game,os.path.basename(f))); print('copied',os.path.basename(f))
        return print(f'Now in Unity: Debt Hunt > Campaign > Import the {who.lower()}')
    if a==['look']: [run(l,place) for l in LOOK[who]]; return print(f'{who}/look/ is ready')
    if len(a)==2 and a[1] in names and a[0]=='from': todo=names[names.index(a[1]):]
    elif len(a)==2 and a[1] in names and a[0]=='only': todo=[a[1]]
    elif not a: todo=names
    else: sys.exit(__doc__+f'\nSteps of the {who.lower()}: '+', '.join(names))
    t=time.time()
    for n,makes,lines in STEPS[who]:
        if n not in todo: continue
        print(f'{n}: {makes}',flush=True)
        if n=='quads': [os.remove(f) for f in glob.glob(os.path.join(place,'quads_*.npz'))]
        for l in lines: out=run(l,place)
        if n=='fbx': print('\n'.join('    '+x[:170] for x in out.splitlines() if x.startswith('VERIFY') and ('LOD' in x or 'clip' in x or 'MISSING' in x)))
    print('done in %.1f minutes'%((time.time()-t)/60))
if __name__=='__main__': main(sys.argv[1:])
