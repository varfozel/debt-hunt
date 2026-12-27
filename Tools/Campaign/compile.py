"""Compiles all C# of the project with Unity's own compiler, following the asmdef rules, without starting the editor. The first time takes
a minute or two, later only what changed. It finds errors of C#; it does not run Mirror's weaver, so wrong [Command] or [SyncVar] show up in Unity only.
  python compile.py                as the editor compiles it
  python compile.py --player       as it is compiled for the built game
  python compile.py --all          everything anew
  python compile.py NAME ...       only these assemblies and what they need, for example Assembly-CSharp"""
import os,re,sys,json,subprocess,hashlib,glob,time,concurrent.futures as cf
import paths
if '-h' in sys.argv or '--help' in sys.argv: sys.exit(__doc__)
if not paths.fetched(): sys.exit('Library/PackageCache is missing: open the project in Unity once, then try again.')
paths.runtime(); ROOT=paths.PROJECT; PKGS=paths.packages(); ED=paths.DATA; OUT=paths.WORK+'/compiled'
PLAYER='--player' in sys.argv; ALL='--all' in sys.argv; want=[a for a in sys.argv[1:] if not a.startswith('--')]
if PLAYER: OUT+='_player'
os.makedirs(OUT,exist_ok=True); t0=time.time()
DOT=ED+'/NetCoreRuntime/dotnet.exe'; CSC=ED+'/DotNetSdkRoslyn/csc.dll'
def j(p):
    s=open(p,encoding='utf-8-sig').read()
    try: return json.loads(s)
    except Exception: return json.loads(re.sub(r',\s*([}\]])',r'\1',s))
lock=j(ROOT+'/Packages/packages-lock.json')['dependencies']; vers={k:v['version'] for k,v in lock.items()}; vers['Unity']='6000.0.85'
V=['UNITY_6000_0_85','UNITY_6000_0','UNITY_6000','UNITY_6000_0_OR_NEWER']+[f'UNITY_{a}_{b}_OR_NEWER' for a,bs in((5,range(3,7)),(2017,range(1,5)),(2018,range(1,5)),(2019,range(1,5)),(2020,range(1,4)),(2021,range(1,4)),(2022,range(1,4)),(2023,range(1,4))) for b in bs]
D=V+'PLATFORM_STANDALONE_WIN PLATFORM_STANDALONE UNITY_STANDALONE_WIN UNITY_STANDALONE UNITY_64 CSHARP_7_OR_LATER CSHARP_7_3_OR_NEWER ENABLE_AUDIO ENABLE_CACHING ENABLE_CLOTH ENABLE_MICROPHONE ENABLE_MULTIPLE_DISPLAYS ENABLE_PHYSICS ENABLE_TEXTURE_STREAMING ENABLE_VIRTUALTEXTURING ENABLE_LZMA ENABLE_UNITYEVENTS ENABLE_VR ENABLE_WEBCAM ENABLE_UNITYWEBREQUEST ENABLE_WWW ENABLE_CLOUD_SERVICES ENABLE_CLOUD_SERVICES_ANALYTICS ENABLE_DIRECTOR ENABLE_DIRECTOR_AUDIO ENABLE_DIRECTOR_TEXTURE ENABLE_MANAGED_JOBS ENABLE_MANAGED_TRANSFORM_JOBS ENABLE_MANAGED_ANIMATION_JOBS ENABLE_MANAGED_AUDIO_JOBS ENABLE_MOVIES ENABLE_NETWORK ENABLE_TILEMAP ENABLE_TIMELINE ENABLE_LEGACY_INPUT_MANAGER ENABLE_INPUT_SYSTEM ENABLE_AR ENABLE_SPRITES ENABLE_TERRAIN ENABLE_RUNTIME_GI ENABLE_CRUNCH_TEXTURE_COMPRESSION ENABLE_PROFILER ENABLE_MONO ENABLE_CUSTOM_RENDER_TEXTURE ENABLE_LOCALIZATION ENABLE_ACCESSIBILITY ENABLE_MARSHALLING_TESTS ENABLE_VIDEO ENABLE_NAVIGATION_OFFMESHLINK_TO_NAVMESHLINK ENABLE_SPATIALTRACKING INCLUDE_DYNAMIC_GI RENDER_SOFTWARE_CURSOR DEBUG TRACE UNITY_ASSERTIONS ENABLE_UNITY_COLLECTIONS_CHECKS PLATFORM_ARCH_64 TEXTCORE_1_0_OR_NEWER UNITY_POST_PROCESSING_STACK_V2_DUMMY'.split()
D+=['NET_STANDARD_2_0','NET_STANDARD','NET_STANDARD_2_1','NETSTANDARD','NETSTANDARD2_1'] if PLAYER else ['UNITY_EDITOR','UNITY_EDITOR_64','UNITY_EDITOR_WIN','NET_STANDARD_2_0','NET_STANDARD','NET_STANDARD_2_1','NETSTANDARD','NETSTANDARD2_1']
if PLAYER: D=[d for d in D if d not in('DEBUG',)]
else: D.append('UNITY_INCLUDE_TESTS')
ps=open(ROOT+'/ProjectSettings/ProjectSettings.asset',encoding='utf-8').read(); m=re.search(r'scriptingDefineSymbols:\n((?:    .*\n)+)',ps)
if m:
    for l in m.group(1).splitlines():
        if l.strip().startswith('Standalone:'): D+= [x for x in l.split(':',1)[1].strip().split(';') if x]
def ver(s): return [int(x) for x in re.findall(r'\d+',s)[:3]]+[0]*(3-len(re.findall(r'\d+',s)[:3]))
def inrange(v,e):
    e=e.strip(); v=ver(v)
    if not e: return True
    if e[0] in'[(':
        a,_,b=e[1:-1].partition(','); lo=ver(a) if a.strip() else None; hi=ver(b) if b.strip() else None
        if not _: return v==lo
        return (lo is None or (v>=lo if e[0]=='[' else v>lo)) and (hi is None or (v<=hi if e[-1]==']' else v<hi))
    return v>=ver(e)
asm={}; guid={}; dlls=[]; refs=[]
def scan(base,kind):
    for d,ds,fs in os.walk(base):
        ds[:]=[x for x in ds if not x.endswith('~') and not x.startswith('.')]; d=d.replace('\\','/')
        for f in fs:
            p=d+'/'+f
            if f.endswith('.asmdef'):
                a=j(p); a.update(dir=d,path=p,kind=kind,src=[]); asm[a['name']]=a
                g=re.search(r'guid: (\w+)',open(p+'.meta',encoding='utf-8').read()); guid[g.group(1)]=a['name']
            elif f.endswith('.asmref'): refs.append((d,j(p)['reference']))
            elif f.endswith('.dll'):
                mt=open(p+'.meta',encoding='utf-8',errors='ignore').read() if os.path.exists(p+'.meta') else ''
                lab='RoslynAnalyzer' in mt; auto='isExplicitlyReferenced: 1' not in mt
                try: managed=open(p,'rb').read(4096); managed=b'mscoree.dll' in open(p,'rb').read() or b'BSJB' in open(p,'rb').read()
                except OSError: managed=False
                if managed and not lab:
                    dis=re.search(r'Exclude Editor: (\d)',mt); edonly=re.search(r'Editor: Editor\n\s*second:\n\s*enabled: 1',mt) and re.search(r'Any:\s*\n\s*second:\n\s*enabled: 0',mt); dlls.append((f,p,auto,bool(edonly)))
scan(ROOT+'/Assets','assets')
for k in sorted(PKGS):
    if k in lock: scan(PKGS[k],'pkg')
owner={a['dir']:n for n,a in asm.items()}
for d,r in refs:
    n=guid.get(r[5:]) if r.startswith('GUID:') else r
    if n in asm: owner[d]=n
P={n:dict(name=n,references=[],src=[],dir='',kind='assets',predef=True,allowUnsafeCode=False) for n in('Assembly-CSharp-firstpass','Assembly-CSharp','Assembly-CSharp-Editor')}
def srcs(base,pk):
    for d,ds,fs in os.walk(base):
        ds[:]=[x for x in ds if not x.endswith('~') and not x.startswith('.')]; d=d.replace('\\','/'); q=d; own=None
        while len(q)>=len(base):
            if q in owner: own=owner[q]; break
            q=q.rsplit('/',1)[0]
        for f in fs:
            if not f.endswith('.cs'): continue
            if own: asm[own]['src'].append(d+'/'+f)
            elif not pk:
                r=d[len(ROOT)+1:]; ed='/Editor' in '/'+r+'/' and '/Editor/' in '/'+r+'/'; P['Assembly-CSharp-Editor' if ed else 'Assembly-CSharp-firstpass' if r.startswith(('Assets/Plugins','Assets/Standard Assets')) else 'Assembly-CSharp']['src'].append(d+'/'+f)
srcs(ROOT+'/Assets',False)
for k in PKGS:
    if k in lock: srcs(PKGS[k],True)
def where(n): return OUT
def res(r): return guid.get(r[5:]) if r.startswith('GUID:') else r
def edonly(a): return a.get('includePlatforms')==['Editor']
def usable(a):
    if a['name'].endswith('.CodeGen') or a['name'] in('Unity.CollabProxy.Editor','Unity.Burst.Editor','Unity.VisualStudio.Editor','Unity.Rider.Editor','Unity.PlasticSCM.Editor'): return False
    if a['kind']=='pkg' and not re.search(r'com\.unity\.test-framework[/@]',a['path']) and ('UNITY_INCLUDE_TESTS' in (a.get('defineConstraints') or []) or '/Tests' in a['path']): return False
    ip,xp=a.get('includePlatforms') or [],a.get('excludePlatforms') or []; plat='WindowsStandalone64' if PLAYER else 'Editor'
    if ip and plat not in ip: return False
    if plat in xp: return False
    if any('TestAssemblies'==o for o in a.get('optionalUnityReferences') or []): return False
    ds=set(D+vd(a))
    for c in a.get('defineConstraints') or []:
        if not any((x.strip()[1:] not in ds) if x.strip().startswith('!') else (x.strip() in ds) for x in c.split('||')): return False
    return bool(a['src'])
def vd(a): return [v['define'] for v in a.get('versionDefines') or [] if v['name'] in vers and inrange(vers[v['name']] if re.match(r'\d',vers[v['name']]) else '1.0.0',v.get('expression',''))]
U={n:a for n,a in asm.items() if usable(a)}
for n,a in U.items(): a['deps']=[x for x in(res(r) for r in a.get('references') or []) if x in U]
auto=[n for n,a in U.items() if a.get('autoReferenced',True) and not edonly(a)]
P['Assembly-CSharp-firstpass']['deps']=list(auto); P['Assembly-CSharp']['deps']=auto+['Assembly-CSharp-firstpass']; P['Assembly-CSharp-Editor']['deps']=[n for n,a in U.items() if a.get('autoReferenced',True)]+['Assembly-CSharp-firstpass','Assembly-CSharp']
for n,a in P.items():
    if a['src'] and not(PLAYER and n.endswith('Editor')): U[n]=a
for a in U.values(): a['deps']=[d for d in a['deps'] if d in U]
def trans(n,s=None):
    s=set() if s is None else s
    for d in U[n]['deps']:
        if d not in s: s.add(d); trans(d,s)
    return s
for base in('UnityEngine.UI','UnityEditor.UI'):   # Unity adds these two to every assembly by itself
    if base in U:
        low=trans(base)|{base}
        for n,a in U.items():
            if n not in low and not a.get('noEngineReferences') and not(PLAYER and base=='UnityEditor.UI') and base not in a['deps']: a['deps'].append(base)
eng=[p.replace('\\','/') for p in glob.glob(ED+'/Managed/UnityEngine/*.dll')]
if PLAYER: eng=[p for p in eng if 'UnityEditor' not in p]
else: eng+=[ED+'/Managed/UnityEditor.Graphs.dll'] if os.path.exists(ED+'/Managed/UnityEditor.Graphs.dll') else []
fx=[p.replace('\\','/') for p in glob.glob(ED+'/UnityReferenceAssemblies/unity-4.8-api/*.dll')+glob.glob(ED+'/UnityReferenceAssemblies/unity-4.8-api/Facades/*.dll')]
ns=[p.replace('\\','/') for p in [ED+'/NetStandard/ref/2.1.0/netstandard.dll']+glob.glob(ED+'/NetStandard/compat/2.1.0/shims/*/*.dll')]
gens=[p.replace('\\','/') for p in glob.glob(ED+'/Tools/Unity.SourceGenerators/*.dll')]
def closure(a): return sorted(set(a['deps']))
state={}
def build(n):
    a=U[n]; out=f'{where(n)}/{n}.dll'; stamp=f'{where(n)}/{n}.stamp'; pr=a.get('precompiledReferences') or []
    pd=[p for f,p,au,eo in dlls if (f in pr if a.get('overrideReferences') else au) and not(eo and PLAYER)]
    seen=set(); pd=[p for p in pd if not(os.path.basename(p) in seen or seen.add(os.path.basename(p)))]
    ed=edonly(a) or n.endswith('-Editor')
    h=hashlib.sha1(); [h.update(f'{s}{os.path.getmtime(s)}'.encode()) for s in sorted(a['src'])]; [h.update(open(f'{where(d)}/{d}.stamp','rb').read() if os.path.exists(f'{where(d)}/{d}.stamp') else b'?') for d in a['deps']]; h=h.hexdigest()
    if not ALL and n not in want and os.path.exists(out) and os.path.exists(stamp) and open(stamp).read()==h: return n,'same',[],0
    L=['-target:library','-nostdlib+','-noconfig','-langversion:9.0','-deterministic','-optimize-','-debug-','-nologo','-utf8output','-preferreduilang:en-US','-nowarn:0169,0649,0282,1701,1702,0436,8632,0618,0414,0067,0219,0168,0162,0108,0114,0612,0672,1030,0659,0661,0660,0809,3021,1998,0252,0253,0251,0665,0652,0642,8524,8509,8981,0465,0105,0164,0183,0184,0197,0420,0472,0628,0693,0728,0824,1066,1522,1570,1571,1572,1573,1574,1587,1589,1591,1610,1668,1687,1690,1692,1695,1696,1711,1717,1718,1720,1723,1957,1981,2002,2008,2023,2029,3001,3002,3003','-out:'+out]
    if a.get('allowUnsafeCode'): L.append('-unsafe+')
    L+=['-r:"%s"'%p for p in (fx if (ed or not PLAYER) else ns)+eng+pd+[f'{where(d)}/{d}.dll' for d in closure(a) if os.path.exists(f'{where(d)}/{d}.dll')]]
    if a.get('noEngineReferences'): L=[l for l in L if '/Managed/UnityEngine/' not in l]
    L+=['-define:'+';'.join(D+vd(a))]+['-analyzer:"%s"'%g for g in gens]; ad=[]
    for r in glob.glob(a['dir']+'/csc.rsp') if a['dir'] else glob.glob(ROOT+'/Assets/csc.rsp'): L+=[l.strip() for l in open(r,encoding='utf-8-sig') if l.strip() and not l.startswith('#') and '-nowarn' not in l]
    L+=['"%s"'%s for s in a['src']]; rsp=f'{where(n)}/{n}.rsp'; open(rsp,'w',encoding='utf-8').write('\n'.join(L)); t=time.time()
    r=subprocess.run([DOT,CSC,'@'+rsp],capture_output=True); o=(r.stdout+r.stderr).decode('utf-8','replace'); er=[l for l in o.splitlines() if ': error ' in l or l.startswith('error')]
    if r.returncode==0: open(stamp,'w').write(h)
    elif os.path.exists(stamp): os.remove(stamp)
    return n,'ok' if r.returncode==0 else 'FAIL',er,time.time()-t
if '--why' in sys.argv:
    for w in want: print(w,'asmdef' if w in asm else '-', 'usable' if w in U else 'not usable', asm.get(w,{}).get('path'), len(asm.get(w,{}).get('src',[])), asm.get(w,{}).get('references'), U.get(w,{}).get('deps'))
    sys.exit()
need=set(U) if not want else set()
def add(n):
    if n in need: return
    need.add(n); [add(d) for d in U[n]['deps']]
for w in want: add(w)
done=set(); skip=set(); bad={}; run={}; cnt={'same':0,'ok':0,'FAIL':0}
with cf.ThreadPoolExecutor(int(os.environ.get('DH_JOBS',4))) as ex:
    left=set(need)
    while left or run:
        for n in sorted(left):
            if all(d in done for d in U[n]['deps']):
                left.discard(n)
                if n not in P and any(d in bad or d in skip for d in U[n]['deps']): skip.add(n); done.add(n); continue
                run[ex.submit(build,n)]=n
        if not run:
            if left and any(all(d in done for d in U[n]['deps']) for n in left): continue
            if left: print('cycle?',sorted(left)[:9])
            break
        for f in cf.wait(run,return_when=cf.FIRST_COMPLETED)[0]:
            n=run.pop(f); _,s,er,t=f.result(); cnt[s]+=1; done.add(n)
            if s=='FAIL': bad[n]=er
print(f'{len(need)} assemblies: {cnt["ok"]} compiled, {cnt["same"]} unchanged, {cnt["FAIL"]} failed, {len(skip)} waiting for them, {time.time()-t0:.0f} s'+(' (player)' if PLAYER else ''))
for n,er in bad.items():
    print(f'== {n}: {len(er)} errors')
    for e in er[:25 if n.startswith('Assembly') or n in want else 4]: print('  ',e.replace(ROOT+'/','').replace(ROOT.replace('/','\\')+'\\','')[:260])
sys.exit(1 if bad else 0)
