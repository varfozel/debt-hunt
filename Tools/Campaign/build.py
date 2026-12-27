"""Builds the Windows game with Unity, without a window. Close the project in the editor first. The very first time takes long: Unity imports everything.
  python build.py                  the game for players: <work>/Build/DebtHunt/DebtHunt.exe
  python build.py --check          only opens the project and looks for missing references, scripts and shader errors (CampaignOpenCheck)
  python build.py --keys           a build for the self-tests that press keys: <work>/Build/DebtHunt_keys. NOT for players
  python build.py --development    with the profiler of Unity
  python build.py --zip NAME       packs the finished build into <work>/NAME.zip, without the folders that say DoNotShip; builds nothing
  --out FILE.exe   another place        --limit MINUTES   gives up after that, 180 when left out
Exit code 0: built (or the check found nothing). The log lies in <work>/log, the report in <work>/Build/reports."""
import hashlib, os, re, subprocess, sys, time, zipfile
import paths
KEYS = paths.PROJECT + "/Assets/Scripts/World/CampaignAutotest.Keys.cs"; REPORTS = paths.WORK + "/Build/reports"

def unity(method, more, limit):
    exe = paths.UNITY + "/Unity.exe"
    if not os.path.exists(exe): print("There is no %s. Put the folder of your editor into paths.txt." % exe); return 127, ""
    for turn in range(4):
        log = paths.fresh(paths.WORK + "/log") + "/%s_%s.log" % (time.strftime("%m%d_%H%M%S"), method.split(".")[-2]); t = time.time()
        print("Unity works, the log grows in " + log, flush=True)
        p = subprocess.Popen([exe, "-batchmode", "-nographics", "-accept-apiupdate", "-buildTarget", "Win64", "-projectPath", paths.PROJECT, "-logFile", log, "-executeMethod", method, "-dhreport", paths.fresh(REPORTS)] + more)
        try: code = p.wait(limit * 60)
        except subprocess.TimeoutExpired: subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True); code = 124
        text = open(log, encoding="utf-8", errors="replace").read() if os.path.exists(log) else ""
        # On a busy PC the package manager sometimes answers too late. Nothing is broken then.
        if not code or code == 124 or "Could not establish a connection with the Unity Package Manager" not in text: break
        print("the package manager was too slow, once more"); time.sleep(20)
    print("Unity ended with %d after %.1f minutes" % (code, (time.time() - t) / 60))
    if "another Unity instance is running" in text: print("The project is open in the editor. Close it first.")
    if re.search("No valid Unity Editor license|has not been activated", text): print("Unity has no licence on this PC: open Unity Hub once and sign in.")
    seen = {}
    for l in text.splitlines():
        if re.search(r"error CS\d+|^Shader error in|Error building Player|BuildFailedException|^\[build\]|Crash!!!|[Oo]ut of memory", l): seen[l.strip()[:240]] = 1
    for l in list(seen)[:25]: print("  " + l)
    return code, text

def report(name, since):
    p = REPORTS + "/" + name
    if os.path.exists(p) and os.path.getmtime(p) >= since: print("--- " + p); print("\n".join(l[:220] for l in open(p, encoding="utf-8-sig", errors="replace").read().splitlines()[:45]))

def pack(name):
    src = os.path.dirname(paths.GAME); out = paths.WORK + "/" + name + ("" if name.endswith(".zip") else ".zip"); n = 0
    if not os.path.exists(paths.GAME): print("There is no game at " + paths.GAME); return 3
    with zipfile.ZipFile(out + ".part", "w", zipfile.ZIP_DEFLATED, compresslevel=1) as z:
        for d, ds, fs in os.walk(src):
            ds[:] = [x for x in ds if "DoNotShip" not in x and "BackUpThisFolder" not in x]
            for f in fs:
                if not f.lower().endswith((".log", ".dmp", ".zip")): p = os.path.join(d, f); z.write(p, "DebtHunt/" + os.path.relpath(p, src).replace("\\", "/")); n += 1
    os.replace(out + ".part", out); h = hashlib.sha256()
    with open(out, "rb") as f:
        while b := f.read(1 << 22): h.update(b)
    print("%s: %d files, %.0f MB, sha256 %s" % (out, n, os.path.getsize(out) / 1e6, h.hexdigest())); return 0

def main():
    a = sys.argv[1:]; value = lambda k, d: a[a.index(k) + 1] if k in a else d; t = time.time()
    known = {"--check", "--keys", "--development", "--zip", "--out", "--limit"}
    if any(x.startswith("-") and x not in known for x in a): sys.exit(__doc__)
    if "--zip" in a: return pack(value("--zip", "DebtHunt"))
    limit = float(value("--limit", 180))
    if "--check" in a: code, _ = unity("DebtHunt.EditorTools.CampaignOpenCheck.Run", [], limit); report("open_check.txt", t); return code
    keys = "--keys" in a; kind = "development" if "--development" in a else "release"
    out = value("--out", paths.WORK + "/Build/DebtHunt%s/DebtHunt.exe" % ("_keys" if keys else "-development" if kind == "development" else "")).replace("\\", "/")
    old = open(KEYS, "rb").read()
    try:
        if keys and not old.lstrip(b"\xef\xbb\xbf").startswith(b"#define DHTEST"): open(KEYS, "wb").write(b"#define DHTEST\r\n" + old.removeprefix(b"\xef\xbb\xbf"))
        code, _ = unity("DebtHunt.EditorTools.CampaignBuild.Windows", ["-dhbuild", out, "-dhvariant", kind], limit)
    finally:
        if open(KEYS, "rb").read() != old: open(KEYS, "wb").write(old)      # the line for the tests never stays in the project
    report("build_%s.txt" % kind, t)
    if not code and not os.path.exists(out): print("Unity is content, but there is no " + out); code = 1
    if not code: print("RESULT built: " + out + ("   play it with: python selftest.py move --exe " + out if keys else ""))
    return code
if __name__ == "__main__": sys.exit(main())
