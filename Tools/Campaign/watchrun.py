# Runs one Windows program and everything it starts inside a job object, so nothing of it is left behind.
#   watchrun.py [--limit SECONDS] [--grace SECONDS] [--floor MB] [--state FILE --log FILE] [--env NAME=VALUE] [--idle 1] -- PROGRAM [ARG...]
# The exit code is the program's own (codes over 255 become 250), 124 when the time is over, 125 when the PC ran out of memory (less than
# --floor MB free for 25 s). The last line on stderr says which. --state: a short note every 5 s with the last line of --log, to look in from outside.
# The program runs at normal priority: below it Unity's package manager answers too late and the editor gives up. --idle 1 is for a hidden
# game while somebody uses the PC: it only gets what the others leave.
# grace: how long helpers of the program (compilers, the licence client) may still finish after it has ended.
import ctypes as C, ctypes.wintypes as W, os, subprocess, sys, time
a=sys.argv[1:]; limit=3600.; grace=10.; floor=0.; state=log=None; idle=False; env=dict(os.environ)
while a and a[0]!='--':
    if a[0]=='--limit': limit=float(a[1])
    elif a[0]=='--grace': grace=float(a[1])
    elif a[0]=='--floor': floor=float(a[1])
    elif a[0]=='--state': state=a[1]
    elif a[0]=='--log': log=a[1]
    elif a[0]=='--idle': idle=a[1]!='0'
    elif a[0]=='--env': k,v=a[1].split('=',1); env[k]=v
    else: sys.exit('watchrun: unknown option '+a[0])
    a=a[2:]
cmd=a[1:]
if not cmd: sys.exit('watchrun: nothing to run')
k=C.WinDLL('kernel32',use_last_error=True); nt=C.WinDLL('ntdll')
class Basic(C.Structure): _fields_=[('a',C.c_int64),('b',C.c_int64),('flags',W.DWORD),('mn',C.c_size_t),('mx',C.c_size_t),('n',W.DWORD),('af',C.c_size_t),('pr',W.DWORD),('sc',W.DWORD)]
class Limits(C.Structure): _fields_=[('basic',Basic),('io',C.c_uint64*6),('pm',C.c_size_t),('jm',C.c_size_t),('ppm',C.c_size_t),('pjm',C.c_size_t)]
class Count(C.Structure): _fields_=[('t',C.c_int64*4),('faults',W.DWORD),('total',W.DWORD),('active',W.DWORD),('ended',W.DWORD)]
k.CreateJobObjectW.restype=W.HANDLE; k.CreateJobObjectW.argtypes=[C.c_void_p,W.LPCWSTR]
k.SetInformationJobObject.argtypes=[W.HANDLE,C.c_int,C.c_void_p,W.DWORD]; k.QueryInformationJobObject.argtypes=[W.HANDLE,C.c_int,C.c_void_p,W.DWORD,C.c_void_p]
k.AssignProcessToJobObject.argtypes=[W.HANDLE,W.HANDLE]; k.TerminateJobObject.argtypes=[W.HANDLE,W.UINT]; nt.NtResumeProcess.argtypes=[W.HANDLE]
job=k.CreateJobObjectW(None,None); lim=Limits(); lim.basic.flags=0x2000   # everything ends when this process does
if not k.SetInformationJobObject(job,9,C.byref(lim),C.sizeof(lim)): sys.exit('watchrun: no job object, error %d'%C.get_last_error())
class Memory(C.Structure): _fields_=[('n',W.DWORD),('load',W.DWORD)]+[(x,C.c_uint64) for x in ('total','free','limit','commit','v','va','x')]
def memory():
    m=Memory(); m.n=C.sizeof(m); k.GlobalMemoryStatusEx(C.byref(m)); return m.free/2**20,m.commit/2**20
def note():
    ram,commit=memory(); size=0; last=''
    try:
        with open(log,'rb') as f: f.seek(0,2); size=f.tell(); f.seek(max(0,size-1500)); last=[l for l in f.read().decode('utf-8','replace').splitlines() if l.strip()][-1][:200]
    except Exception: pass
    try: open(state,'w',encoding='utf-8').write('%.1f min, free RAM %.0f MB, commit %.0f MB, log %d KB\n%s\n'%((time.time()-start)/60,ram,commit,size//1024,last))
    except OSError: pass
def alive():
    c=Count(); k.QueryInformationJobObject(job,1,C.byref(c),C.sizeof(c),None); return c.active
try: p=subprocess.Popen(cmd,creationflags=0x4|(0x40 if idle else 0x20),env=env,stdin=subprocess.DEVNULL)   # asleep until it is inside the job
except OSError as e: print('watchrun: cannot start %s: %s'%(cmd[0],e),file=sys.stderr); sys.exit(127)
if not k.AssignProcessToJobObject(job,int(p._handle)):
    p.kill(); sys.exit('watchrun: not taken into the job, error %d'%C.get_last_error())
nt.NtResumeProcess(int(p._handle)); start=time.time()
code=None; low=0
try:
    while code is None:
        try: code=p.wait(max(.01,min(5,start+limit-time.time())))
        except subprocess.TimeoutExpired:
            if state: note()
            ram,commit=memory(); low=low+1 if floor and (ram<floor or commit<1500) else 0
            if low>=5: k.TerminateJobObject(job,1); print('watchrun: stopped after %d s, %d MB free, the PC runs out of memory'%(time.time()-start,ram),file=sys.stderr); sys.exit(125)
            if time.time()-start>=limit: k.TerminateJobObject(job,1); print('watchrun: stopped after %d s, the limit'%limit,file=sys.stderr); sys.exit(124)
except KeyboardInterrupt: k.TerminateJobObject(job,1); sys.exit(130)
end=time.time()+grace
while alive() and time.time()<end: time.sleep(.2)
left=alive()
if left: k.TerminateJobObject(job,1)
code&=0xffffffff
print('watchrun: exit code %d (0x%08X) after %d s%s'%(code,code,time.time()-start,', %d helpers ended'%left if left else ''),file=sys.stderr)
sys.exit(code if code<256 else 250)
