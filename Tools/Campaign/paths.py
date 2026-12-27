"""Where everything lies. Reads paths.txt beside this file; no other tool knows a path.   python paths.py   prints what it found"""
import glob, os, re, shutil, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/")
PROJECT = os.path.dirname(os.path.dirname(HERE))
VERSION = "6000.0.85f2"

def _said():
    out = {}
    for line in open(HERE + "/paths.txt", encoding="utf-8-sig"):
        m = re.match(r"\s*(\w+)\s*=\s*(.*?)\s*$", line)
        if m: out[m[1].lower()] = m[2].strip('"').replace("\\", "/").rstrip("/")
    return out
_s = _said()
def _one(name, usual): return (os.environ.get("DH_" + name.upper()) or _s.get(name) or usual).replace("\\", "/").rstrip("/")

UNITY = _one("unity", "C:/Program Files/Unity/Hub/Editor/%s/Editor" % VERSION)     # the folder Editor
if UNITY.lower().endswith("/unity.exe"): UNITY = UNITY[:-10]
DATA = UNITY + "/Data"
WORK = _one("work", os.path.dirname(PROJECT) + "/DebtHunt_work")
GAME = _one("game", WORK + "/Build/DebtHunt/DebtHunt.exe")
DOTNET, CSC = DATA + "/NetCoreRuntime/dotnet.exe", DATA + "/DotNetSdkRoslyn/csc.dll"

def runtime():
    """the .NET libraries that Unity brings along"""
    found = sorted(glob.glob(DATA + "/NetCoreRuntime/shared/Microsoft.NETCore.App/*"))
    if not found: sys.exit("There is no Unity in %s. Put its folder into %s/paths.txt." % (UNITY, HERE))
    return found[-1].replace("\\", "/")

def packages():
    """name -> folder of every package of the project: first what lies in the project, then what the editor has fetched, then what comes with it"""
    out = {}
    for d in glob.glob(PROJECT + "/Packages/*/package.json"): out[os.path.basename(os.path.dirname(d))] = os.path.dirname(d).replace("\\", "/")
    for d in glob.glob(PROJECT + "/Library/PackageCache/*"): out.setdefault(os.path.basename(d).split("@")[0], d.replace("\\", "/"))
    for d in glob.glob(DATA + "/Resources/PackageManager/BuiltInPackages/*"): out.setdefault(os.path.basename(d), d.replace("\\", "/"))
    return out
def fetched(): return os.path.isdir(PROJECT + "/Library/PackageCache")
def fresh(folder): os.makedirs(folder, exist_ok=True); return folder

def console(name, sources, args=(), libs=None, more=(), show=True):
    """compiles a small console program with Unity's own compiler and runs it on Unity's own .NET; returns its exit code"""
    out = fresh(WORK + "/console/" + name); rt = runtime(); dll = out + "/t.dll"
    if os.path.exists(dll): os.remove(dll)
    if libs is None: libs = [os.path.basename(p) for p in glob.glob(rt + "/*.dll") if re.match(r"(System|netstandard|mscorlib|Microsoft\.Win32\.Primitives|Microsoft\.CSharp)", os.path.basename(p)) and ".Native." not in p]
    rsp = ["-nologo", "-preferreduilang:en-US", "-nostdlib", "-optimize+", "-langversion:9.0", "-nowarn:0649,0169,0414,0219,0618,SYSLIB0014", '-out:"%s"' % dll]
    rsp += ['-r:"%s/%s"' % (rt, l) for l in libs] + list(more) + ['"%s"' % s for s in sources]
    open(out + "/t.rsp", "w", encoding="utf-8").write("\n".join(rsp))
    r = subprocess.run([DOTNET, CSC, "-noconfig", "@" + out + "/t.rsp"], capture_output=True); said = (r.stdout + r.stderr).decode("utf-8", "replace").strip()
    if r.returncode or not os.path.exists(dll): print(said); return 2
    version = os.path.basename(rt); open(out + "/t.runtimeconfig.json", "w").write('{"runtimeOptions":{"tfm":"net%s","framework":{"name":"Microsoft.NETCore.App","version":"%s"}}}' % (version[:3], version))
    sys.stdout.flush(); return subprocess.run([DOTNET, dll, *args]).returncode

if __name__ == "__main__":
    for n, p in (("project", PROJECT), ("Unity", UNITY + "/Unity.exe"), ("compiler", CSC), ("packages", PROJECT + "/Library/PackageCache"), ("game", GAME), ("work", WORK)):
        print("%-9s %s   %s" % (n, p, "there" if os.path.exists(p) else "NOT THERE" + (" (the first tool makes it)" if n == "work" else " (build.py makes it)" if n == "game" else " (open the project in Unity once)" if n == "packages" else "")))
