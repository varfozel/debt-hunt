"""Plays the built game by itself, without a window and without a sound, and says what works.
  python selftest.py first                  is this build alive at all, a minute or two
  python selftest.py smoke                  a short walk through everything, two minutes and more
  python selftest.py goods guard deck       any scenarios, one after the other; the list is in README.md
  python selftest.py net                    host and join: two copies of the game play with each other on this PC, about 25 minutes
  python selftest.py party                  the same with three copies, four with --with "-dhgames 4"
  python selftest.py all                    everything that needs neither keys nor the graphics card, several hours
  python selftest.py status                 how far the last run is
  python selftest.py report [FOLDER]        the result of the last run, or of another one, once more
Options:
  --exe FILE        another build than the one in paths.txt
  --seed CODE       the forest, 8651 when left out
  --limit SECONDS   for each scenario
  --window          a small window instead of none
  --card            draws on the graphics card what else is played blind; perf, woods, shots and things always do
  --with "ARGS"     for the game itself: "-dhcodes 111,103" plays only these forests of world, "-dhonly trade,look" only these steps of net
  --twin ABCD       four letters: a twin of its own, so that several runs can play side by side
The tests play a twin of the game under another name with its own saves and settings (twin.py), so your own saves stay untouched.
Everything lands in <work>/Build/tests/<time>/: summary.txt, and for each scenario result.json, log.txt, player.log, pictures.
Scenarios that press keys need a build made with: python build.py --keys
Exit code: 0 everything passed, 1 something failed, 2 wrong call, 3 there is no game to test, 4 another run did not end."""
import ctypes, glob, importlib.util, json, os, re, shutil, struct, subprocess, sys, time, winreg, zlib
import paths
TOOLS=paths.HERE; TESTS=paths.WORK+'/Build/tests'; EXE=paths.GAME
LOGIC=['first','onward','store','campaign','week','raid','acts','hands','sitting','guard','smoke','newcomer','balance','hunted','learn','slices','places','spots','relics','bench','finds','resume','debt','nights','world','random','net','move','walk','walkdays','edge','work','saves','life','chase','stalk','safe','tower','riches','chart','forests','goods','orders','deck','legacy','rest','cheat','road','transport','backpack','words','sandbox']; CARD=['perf','woods','shots','things']; KEYS=['net','store','move','campaign','week','raid','hands','sitting','guard','walk','edge','life','newcomer','spots','relics','bench','finds','resume','income','balance','hunted','retrace','road','transport','backpack']
LIMIT=dict(onward=900,store=5400,road=9000,campaign=14400,week=9000,raid=1500,first=1500,acts=2400,hands=1500,guard=3600,sitting=2400,smoke=2400,learn=1800,slices=3600,places=2700,debt=3600,nights=5400,world=5400,random=5400,net=3000,party=3600,duo=9900,move=3000,walk=9000,walkdays=3600,edge=1800,work=5400,saves=5400,life=7200,chase=1200,stalk=1800,safe=3600,tower=2400,newcomer=3600,spots=5400,relics=2400,bench=1800,finds=1800,resume=3600,income=14400,balance=14400,hunted=9000,retrace=1200,riches=3600,chart=3600,forests=9000,goods=2400,orders=5400,cheat=1800,deck=2400,legacy=5400,rest=2400,perf=2700,woods=900,shots=1800,things=1800,transport=2400,backpack=900,words=300,sandbox=900)   # seconds, for a PC that is busy with other work
ASIDE=TESTS+'/settings_before.json'; TWIN=paths.WORK+'/Build/twin'; EXTRA=[]; ASKED=[]   # the forests somebody has asked for by name
MARK=None      # four letters: a twin and a turn of its own for this run, whatever else is played

# --- who plays. The names come from the built game itself: company and product decide where Unity keeps settings and saves.
class Who:
    def __init__(s,company,product):
        s.product=product; s.key=rf'Software\{company}\{product}'; s.saves=os.path.expanduser(f'~/AppData/LocalLow/{company}/{product}').replace('\\','/')
ME=REAL=None        # the twin and the real game; the same when no twin can be made

# Byte for byte: Unity keeps a float as eight bytes under a type that promises four, and winreg would cut it.
def settings(key):
    out=[]; reg=ctypes.windll.advapi32
    try: k=winreg.OpenKey(winreg.HKEY_CURRENT_USER,key)
    except FileNotFoundError: return None
    with k:
        name=ctypes.create_unicode_buffer(16384); data=(ctypes.c_ubyte*(1<<20))()
        while True:
            nl,dl,kind=ctypes.c_uint32(16384),ctypes.c_uint32(1<<20),ctypes.c_uint32()
            r=reg.RegEnumValueW(ctypes.c_void_p(k.handle),len(out),name,ctypes.byref(nl),None,ctypes.byref(kind),data,ctypes.byref(dl))
            if r==259: return out
            if r: raise OSError(f'registry error {r}')
            out.append([name.value,kind.value,bytes(data[:dl.value]).hex()])
def write(key,name,kind,data):
    with winreg.CreateKey(winreg.HKEY_CURRENT_USER,key) as k:
        r=ctypes.windll.advapi32.RegSetValueExW(ctypes.c_void_p(k.handle),name,0,kind,data,len(data))
        if r: raise OSError(f'registry error {r}')
def forget(key):
    now=settings(key)
    if now:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER,key,0,winreg.KEY_ALL_ACCESS) as k:
            for n,*_ in now: winreg.DeleteValue(k,n)
# PlayerPrefs.SetFloat, done from outside. Unity adds a number made of the name.
def preset(name,value):
    h=5381
    for c in name.encode(): h=(h*33^c)&0xffffffff
    write(ME.key,f'{name}_h{h}',4,struct.pack('<d',value))
# Without a twin the settings, perks, hints and the name of the player are put aside and come back.
def put_aside():
    if os.path.exists(ASIDE): give_back()      # a run that was killed
    os.makedirs(TESTS,exist_ok=True); json.dump(dict(key=REAL.key,values=settings(REAL.key)),open(ASIDE,'w',encoding='utf-8'))
def give_back():
    if not os.path.exists(ASIDE): return
    old=json.load(open(ASIDE,encoding='utf-8')); forget(old['key'])
    for n,kind,data in old['values'] or []: write(old['key'],n,kind,bytes.fromhex(data))
    os.remove(ASIDE)
# The twin begins every scenario as somebody who has never played, and always without a sound: a game without a window still reaches the
# loudspeakers, and somebody may be sitting in front of them.
def newcomer():
    if ME is not REAL:
        assert ME.key!=REAL.key and ME.saves!=REAL.saves and ME.product.endswith(MARK or 'Test')
        forget(ME.key)
        for f in glob.glob(ME.saves+'/world-v*')+glob.glob(ME.saves+'/autotest.*')+glob.glob(ME.saves+'/guest*/*'): os.remove(f)
    preset('DebtHunt.Volume',0.)
    if not any(n.startswith('DebtHunt.Volume_h') and d==bytes(8).hex() for n,_,d in settings(ME.key) or []): sys.exit('the sound could not be turned off, nothing is started')
def running():
    k=ctypes.WinDLL('kernel32'); D=ctypes.c_uint32
    class Entry(ctypes.Structure): _fields_=[('size',D),('use',D),('pid',D),('heap',ctypes.c_size_t),('module',D),('threads',D),('parent',D),('base',ctypes.c_int32),('flags',D),('name',ctypes.c_wchar*260)]
    k.CreateToolhelp32Snapshot.restype=ctypes.c_void_p; h=ctypes.c_void_p(k.CreateToolhelp32Snapshot(2,0)); e=Entry(); e.size=ctypes.sizeof(e); out=[]
    more=k.Process32FirstW(h,ctypes.byref(e))
    while more: out.append(e.name.lower()); more=k.Process32NextW(h,ctypes.byref(e))
    k.CloseHandle(h)
    if len(out)<5: raise OSError('no list of the running programs')
    return out
def playing(image): return image.lower() in running()
def fresh(path,since):
    try: return os.path.getmtime(path)>=since-2
    except OSError: return False

# Returns the exe to play, or None when nothing may be started now.
def choose(run,exe):
    global ME,REAL
    spec=importlib.util.spec_from_file_location('twin',TOOLS+'/twin.py'); t=importlib.util.module_from_spec(spec); spec.loader.exec_module(t)
    try: company,product=t.names(exe)
    except OSError:
        text=open(paths.PROJECT+'/ProjectSettings/ProjectSettings.asset',encoding='utf-8',errors='replace').read()
        company,product=(re.search(rf'^ *{n}: *(.+?) *$',text,re.M).group(1) for n in ('companyName','productName'))
    REAL=ME=Who(company,product)
    try:
        at=time.time(); twin,company,product=t.twin(exe,TWIN+'_'+MARK.lower(),MARK) if MARK else t.twin(exe,TWIN); ME=Who(company,product)
        run.say(f'twin: {twin} as "{product}", ready in {time.time()-at:.0f} s'); return twin
    except Exception as e: run.say(f'no twin, playing under the real name: {type(e).__name__}: {e}')
    if playing(os.path.basename(exe)): run.say('RESULT somebody is playing this game right now, and without a twin a test would touch his saves. Nothing was played'); return None
    put_aside(); return exe

def desktop():
    s=ctypes.c_uint32(); ctypes.windll.kernel32.ProcessIdToSessionId(os.getpid(),ctypes.byref(s)); return s.value!=0
def card():
    try: u,f=subprocess.run(['nvidia-smi','--query-gpu=utilization.gpu,memory.free','--format=csv,noheader,nounits'],capture_output=True,text=True,timeout=20).stdout.split('\n')[0].split(',')
    except Exception: return None
    return int(u),int(f)

# One run at a time for each twin: two would share its saved games.
TURN=TESTS+'/running.txt'
def alive(pid):
    k=ctypes.windll.kernel32; h=k.OpenProcess(0x1000,False,pid)
    if not h: return False
    try:
        code=ctypes.c_uint32(); name=ctypes.create_unicode_buffer(1024); n=ctypes.c_uint32(1024)
        return bool(k.GetExitCodeProcess(h,ctypes.byref(code))) and code.value==259 and bool(k.QueryFullProcessImageNameW(h,0,name,ctypes.byref(n))) and 'python' in name.value.lower()
    finally: k.CloseHandle(h)
def take_turn(turn,minutes=180):
    os.makedirs(TESTS,exist_ok=True); told=False; end=time.time()+minutes*60
    while time.time()<end:
        try:
            with open(turn,'x') as f: f.write(str(os.getpid()))
            return True
        except FileExistsError: pass
        try: pid=int(open(turn).read() or 0); old=time.time()-os.path.getmtime(turn)
        except (OSError,ValueError): continue
        if (pid and not alive(pid)) or (not pid and old>20):
            try: os.remove(turn)
            except OSError: pass
            continue
        if not told: print(f'another run is playing ({os.path.basename(turn)}, process {pid}), waiting for it',flush=True); told=True
        time.sleep(3)
    return False
def leave_turn(turn):
    try:
        if open(turn).read()==str(os.getpid()): os.remove(turn)
    except OSError: pass

def free_memory():
    class M(ctypes.Structure): _fields_=[('n',ctypes.c_uint32),('load',ctypes.c_uint32)]+[(x,ctypes.c_uint64) for x in ('total','free','limit','commit','v','va','x')]
    m=M(); m.n=ctypes.sizeof(m); ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m)); return m.free/2**20
# Four gigabytes stay free for whoever sits at this PC. A game takes about one more, the log says how much it was.
def room(run,name,games,minutes=60):
    least=4300+1100*games; told=False; end=time.time()+minutes*60
    while (free:=free_memory())<least:
        if time.time()>end: return None
        if not told: run.say(f'{name}: only {free/1024:.1f} GB of memory are free, waiting for {least/1024:.1f}'); told=True
        time.sleep(5)
    return free

class Run:
    def __init__(s,folder): s.dir=folder; os.makedirs(folder,exist_ok=True); os.makedirs(TESTS,exist_ok=True); open(TESTS+'/last.txt','w').write(folder)
    def say(s,text):
        print(text,flush=True)
        with open(s.dir+'/progress.txt','a',encoding='utf-8') as f: f.write(time.strftime('%H:%M:%S ')+text+'\n')

def start(run,role,exe,seed,window,blind,limit,shared=None,seat=None,what=None):
    out=f'{run.dir}/{role}'; os.makedirs(out,exist_ok=True)
    look=['-screen-fullscreen','0','-screen-width','1280','-screen-height','720'] if window else ['-batchmode']+(['-nographics'] if blind else [])
    cmd=[sys.executable,'-I',TOOLS+'/watchrun.py','--limit',str(limit+min(420,limit)),'--grace','5','--idle','0' if role in CARD else '1','--',exe]+look+['-logFile',out+'/player.log','-dhtest',role,'-dhout',out,'-dhseed',str(seed),'-dhlimit',str(limit),'-dhbuild',os.path.basename(os.path.dirname(EXE))]
    if shared: cmd+=['-dhshared',shared,'-dhport',str(7793 if not MARK else 7800+zlib.crc32(MARK.encode())%900)]     # several pairs may play side by side
    if seat is not None:                                       # party: 2 to 4 games, every one with a seat (--with "-dhgames 4")
        cmd[cmd.index('-dhtest')+1]=what; cmd+=['-dhseat',str(seat)]
        if seat: cmd+=['-dhsaves',f'guest{seat}','-dhprofile',f'guest{seat}']
    if role=='join': cmd+=['-dhsaves','guest1','-dhprofile','guest1']     # two games, two people: folder of saved games, settings and pass
    cmd+=EXTRA
    return subprocess.Popen(cmd,stderr=open(out+'/watch.txt','w'),stdout=subprocess.DEVNULL)

def crowd(): return int(EXTRA[EXTRA.index('-dhgames')+1]) if '-dhgames' in EXTRA else 3

def play(run,name,exe,seed,window):
    limit=LIMIT[name]; blind=name not in CARD and not window
    had=least=room(run,name,2 if name in ('net','duo') else crowd() if name=='party' else 1)
    if not had: run.say(f'{name}: not played, the PC had no memory left for it during a whole hour'); return False
    t=time.time(); run.say(f'{name}: starts, at most {limit//60} min, {had/1024:.1f} GB of memory free'); newcomer()
    if name=='net':
        preset('DebtHunt.Voice',1)      # the voices are measured before the loudspeaker. In a test the game opens no microphone (CampaignVoice asks CampaignAutotest.Wanted)
        shared=run.dir+'/shared'; os.makedirs(shared,exist_ok=True)
        jobs={'host':start(run,'host',exe,seed,window,blind,limit,shared)}
        time.sleep(4); jobs['join']=start(run,'join',exe,seed,window,blind,limit,shared)
    elif name in ('party','duo'):
        shared=run.dir+'/shared'; os.makedirs(shared,exist_ok=True); jobs={}
        for k in range(2 if name=='duo' else crowd()): jobs[f's{k}']=start(run,f's{k}',exe,seed,window,blind,limit,shared,k,name); time.sleep(4)
    else: jobs={name:start(run,name,exe,seed,window,blind,limit)}
    codes={}; seen=ME is REAL
    while len(codes)<len(jobs):
        if not seen:
            seen=fresh(ME.saves+'/autotest.lock',t)
            if not seen and fresh(REAL.saves+'/autotest.lock',t):
                for p in jobs.values(): p.kill()
                run.say('RESULT the twin plays under the name of the real game. Stopped, before it touches a saved game'); sys.exit(1)
        for role,p in jobs.items():
            if role in codes or p.poll() is None: continue
            codes[role]=p.returncode
            # The other one waits for a partner who will not come.
            open(f'{run.dir}/shared/{role}.over.flag','w').write('over') if name in ('net','party','duo') else None
        least=min(least,free_memory()); time.sleep(.5)
    ok=all([tell(run,role,codes[role]) for role in jobs])
    run.say(f'  {name}: the free memory fell from {had/1024:.1f} to {least/1024:.1f} GB')
    run.say(f'{name}: {"passed" if ok else "FAILED"} in {(time.time()-t)/60:.1f} min')
    return ok

def read(path):
    try: return json.load(open(path,encoding='utf-8-sig'))
    except Exception: return None
def tail(path,n=14):
    try: return [l.rstrip() for l in open(path,encoding='utf-8',errors='replace').read().splitlines() if l.strip()][-n:]
    except OSError: return []

# The game may swallow an exception, or throw one before the test begins or after it has ended. Only the log of the player sees them all.
def exceptions(out,r):
    known=[t['text'].split('\n')[0].strip() for t in (r or {}).get('troubles',[])]; found={}
    try: lines=open(out+'/player.log',encoding='utf-8',errors='replace').read().splitlines()
    except OSError: return found
    for l in lines:
        l=l.strip()
        if not re.search(r'\b[A-Z]\w*Exception\b',l) or re.match(r'at |\(Filename|UnityEngine\.|\[?\d\d:|\[ *\d+\.\d',l) or any(l in t or t in l for t in known if t): continue
        found[l[:220]]=found.get(l[:220],0)+1
    return found

# The forests that were really played, in their order: out of the log of the game itself, never out of the command.
def played(out):
    try: s=open(out+'/player.log',encoding='utf-8',errors='replace').read()
    except OSError: return []
    return list(dict.fromkeys(int(n) for n in re.findall(r'World seed (\d+) ready in',s)))

def tell(run,role,code):
    out=f'{run.dir}/{role}'; r=read(out+'/result.json')
    if code is None:   # the report command
        try: code=int(re.search(r'exit code (\d+)',open(out+'/watch.txt').read()).group(1))
        except Exception: code=124
    if not r:
        run.say(f'  {role}: the game did not come as far as the test (exit code {code}). End of its log:')
        for l in tail(out+'/player.log') or ['(no player.log)']: run.say('    '+l[:220])
        if role in CARD: run.say('    The graphics card may refuse without a window. Try --window')
        return False
    done=r['finished'] and code in (0,1); hidden=exceptions(out,r)
    woods=played(out); r['asked']=ASKED or r.get('asked',[]); r['forests']=woods
    try:
        with open(out+'/result.json.new','w',encoding='utf-8') as f: json.dump(r,f,ensure_ascii=False,indent=4)
        os.replace(out+'/result.json.new',out+'/result.json')
    except OSError: pass
    run.say(f'  {role}: {"PASSED" if done and r["passed"] and not hidden else "FAILED"}, {r["checks"]} checks, {r["failed"]} failed, {r["errors"]} errors, {r["warnings"]} warnings, {r["seconds"]:.0f} s, {r["graphics"]}, forests played: {" ".join(map(str,woods)) or "none"}')
    absent=[n for n in r['asked'] if n not in woods]
    if absent: run.say(f'    OTHER FORESTS THAN ASKED: {" ".join(map(str,absent))} asked for, not played')
    if not done:
        why='stopped by the time limit' if code==124 else f'ended early with exit code {code}'
        run.say(f'    {why} in the step "{r["step"]}"')
        if os.path.exists(out+'/hang.txt'): run.say('    '+open(out+'/hang.txt').read().strip())
        for l in open(out+'/player.log',encoding='utf-8',errors='replace').read().splitlines() if os.path.exists(out+'/player.log') else []:
            if re.search(r'Crash!!!|Fatal error|out of memory|OUTPUTTING STACK',l,re.I): run.say('    '+l[:200])
    last=None
    for f in r['failures'][:40]:
        if f['step']!=last: last=f['step']; run.say(f'    in "{last}":')
        run.say(f'      {f["what"]}'+(f': {f["detail"]}' if f['detail'] else '')[:300].replace('\n',' '))
    if len(r['failures'])>40: run.say(f'      and {len(r["failures"])-40} more, see {out}/result.json')
    bad=[t for t in r['troubles'] if t['kind'] not in ('warning','ignored')]
    for t in bad[:20]:
        first=t['text'].split('\n')[0][:220]; where=next((l.strip() for l in t['stack'].split('\n') if 'DebtHunt' in l or 'Assets/' in l),'')
        run.say(f'    {t["kind"]} x{t["count"]} in "{t["step"]}": {first}'+(f' | {where[:140]}' if where else ''))
    for text,n in list(hidden.items())[:20]: run.say(f'    in player.log x{n}: {text}')
    return done and r['passed'] and not hidden

def facts(run):
    rows=[]
    for p in sorted(glob.glob(run.dir+'/*/result.json')):
        r=read(p)
        if not r: continue
        for f in r['facts']: rows.append(f'{r["scenario"]:7} {f["name"]:44} {f["value"]:>12g} {f["unit"]}')
    open(run.dir+'/facts.txt','w',encoding='utf-8').write('\n'.join(rows)+'\n')
    m=read(run.dir+'/perf/perf.json')
    if m and m['takes']:
        run.say(f'  speed at {m["width"]} x {m["height"]}, quality {m["quality"]}, {m["device"]}')
        run.say('    place                          fps  1% low  frame ms  card ms  draw calls  triangles M  garbage B')
        for t in m['takes']:
            v={x['name']:x['value'] for x in t['meters']}
            run.say(f'    {t["name"]:28} {t["fps"]:5.0f} {t["low1"]:7.0f} {t["real"]:9.1f} {t["gpu"] or v.get("graphics card",0):8.1f} {v.get("draw calls",0):11.0f} {v.get("triangles",0):12.1f} {t["garbage"]:10.0f}')

def finish(run,results,skipped):
    facts(run)
    def where(n):
        w=list(dict.fromkeys(x for role in ([n] if os.path.isdir(f'{run.dir}/{n}') else ['host','join','s0','s1','s2','s3']) for x in played(f'{run.dir}/{role}')))
        return ' in '+' '.join(map(str,w)) if w else ''
    line=', '.join(f'{n} {"passed" if ok else "FAILED"}{where(n)}' for n,ok in results.items())
    if skipped: line+=('; ' if line else 'nothing was played, ')+'not run: '+', '.join(skipped)
    run.say('RESULT '+line); run.say('all of it: '+run.dir)
    open(run.dir+'/summary.txt','w',encoding='utf-8').write(open(run.dir+'/progress.txt',encoding='utf-8').read())

def last():
    try: return open(TESTS+'/last.txt').read().strip()
    except OSError: sys.exit('nothing was tested yet')
def usage(): print(__doc__); sys.exit(2)

def main():
    global EXTRA,ASKED,MARK
    a=sys.argv[1:]; exe,seed,out,window,anyway,cards=EXE,None,None,False,False,False; what=[]
    while a:
        x=a.pop(0)
        if x=='--exe': exe=a.pop(0)
        elif x=='--seed': seed=int(a.pop(0))
        elif x=='--out': out=a.pop(0)
        elif x=='--limit':
            for n,v in ((n,int(a[0])) for n in LIMIT): LIMIT[n]=v
            a.pop(0)
        elif x=='--window': window=True
        elif x=='--card': cards=True
        elif x=='--twin':
            MARK=a.pop(0)
            if not re.fullmatch('[A-Z][a-z]{3}',MARK): print('--twin needs four letters, the first one large: Demo'); return 2
        elif x=='--with': EXTRA+=a.pop(0).split()
        elif x=='--anyway': anyway=True
        elif x.startswith('--'): usage()
        else: what.append(x)
    # The game reads the first -dhseed it finds, and that is ours.
    for own,say_ in (('-dhseed','--seed N'),('-dhlimit','--limit SECONDS'),('-dhout','--out FOLDER')):
        while own in EXTRA:
            i=EXTRA.index(own); value=EXTRA[i+1] if i+1<len(EXTRA) else ''; del EXTRA[i:i+2]
            if own!='-dhseed': print(f'{own} in --with has no effect, the game reads ours: say {say_}',flush=True); continue
            if not value.isdigit(): print('-dhseed in --with needs a number'); return 2
            if seed is not None and seed!=int(value): print(f'two forests are asked for, {seed} and -dhseed {value} in --with. Nothing was played'); return 2
            seed=int(value); print(f'-dhseed {value} in --with is taken as --seed {value}',flush=True)
    codes=EXTRA[EXTRA.index('-dhcodes')+1] if '-dhcodes' in EXTRA[:-1] else ''
    ASKED=[int(c) for c in codes.split(',') if c.isdigit()] or ([seed] if seed is not None else [])
    if seed is None: seed=8651
    if not what: usage()
    if what[0]=='status':
        print(last()); print('\n'.join(tail(last()+'/progress.txt',40)))
        for p in sorted(glob.glob(last()+'/*/log.txt')):
            if time.time()-os.path.getmtime(p)<30: print(os.path.basename(os.path.dirname(p))+' now: '+' '.join(tail(p,1)))
        return 0
    if what[0]=='report':
        run=Run(what[1].rstrip('/') if len(what)>1 else last()); all_ok=True
        for p in sorted(glob.glob(run.dir+'/*/watch.txt')): all_ok&=tell(run,os.path.basename(os.path.dirname(p)),None)
        facts(run); return 0 if all_ok else 1
    names=[n for n in LOGIC if n not in KEYS] if what==['all'] else what
    if any(n not in LIMIT for n in names): usage()
    if cards: CARD.extend(n for n in names if n not in CARD)
    if not os.path.exists(exe): print(f'RESULT there is no game at {exe}. Run build.py, or give the file with --exe'); return 3
    if window and not desktop(): print('There is no desktop in this session. Without --window everything but perf and shots works.'); return 2
    own=[f'{TESTS}/running_{MARK.lower()}.txt' if MARK else TURN]; held=[]
    alone=own
    holds=any(n in CARD for n in names)       # the graphics card, for which others wait. So it must not wait for a turn while it has it
    try:
        for turn in alone:                    # always in this order, so two runs never wait for each other
            if not take_turn(turn,1 if holds else 180): print('RESULT another run is playing and this one holds the graphics card, so it does not wait. Nothing was played' if holds else 'RESULT the other run did not end, nothing was played'); return 4
            held.append(turn)
        return go(names,exe,seed,out,window,anyway)
    finally:
        for turn in held: leave_turn(turn)

def go(names,exe,seed,out,window,anyway):
    while not out:                        # two runs of the same second would write into one folder
        try: d=TESTS+'/'+time.strftime('%m%d_%H%M%S'); os.makedirs(d); out=d
        except FileExistsError: time.sleep(1.1)
    run=Run(out.rstrip('/').replace('\\','/'))
    run.say('selftest '+' '.join(sys.argv[1:]))
    run.say(f'game: {exe}, {time.strftime("%d.%m %H:%M",time.localtime(os.path.getmtime(exe)))}')
    results,skipped={},[]
    real=exe; exe=choose(run,exe)
    if not exe: return 3
    try:
        for n in names:
            if n in CARD and playing(os.path.basename(real)):
                run.say(f'{n}: not run, somebody is playing the game right now and needs the card'); skipped.append(n); continue
            if n in CARD and not window and not anyway:
                c=card(); quiet=c and c[0]<=40 and c[1]>=3000
                for _ in range(3 if not quiet else 0):
                    time.sleep(5); c=card(); quiet=quiet or (c and c[0]<=40 and c[1]>=3000)
                if not quiet:
                    run.say(f'{n}: not run, the card is busy with other work ({c[0]} % load, {c[1]} MB free). Try again later, or with --anyway' if c else f'{n}: not run, no card found')
                    skipped.append(n); continue
            if n in CARD:
                c=card(); run.say(f'{n}: card at {c[0]} % load before the start, {c[1]} MB free' if c else f'{n}: card unknown')
            results[n]=play(run,n,exe,seed,window)
            r=read(f'{run.dir}/{n}/result.json')
            if n in ('first','smoke') and len(names)>1 and (not r or any(f['step'] in ('menu','start','a new world') for f in r['failures']) and r['checks']<60):
                skipped+=names[names.index(n)+1:]; run.say('no campaign can be started, the other scenarios would only say the same'); break
    finally: give_back()
    finish(run,results,skipped)
    return 0 if all(results.values()) and results else 1
if __name__=='__main__': sys.exit(main())
