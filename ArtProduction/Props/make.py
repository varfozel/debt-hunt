"""Makes the props of Debt Hunt out of nothing but code.
  python make.py --list                    what there is
  python make.py NAME --shape              only the shape, in clay, takes seconds
  python make.py NAME                      shape, paint and one picture, takes minutes; everything goes to out/
  python make.py NAME --install            puts what is in out/ into the project (close Unity first)
  python make.py NAME --install --keep     the same, but material and prefab in the project stay as they are
More: --px 2048 (size of the pictures), --view "open day" (another picture, the names stand in SHOTS), --threads 4, --card (the graphics card paints and draws: seconds instead of minutes), --canvas (pack: lets the canvas fall again, minutes)"""
import argparse, glob, os, re, shutil, subprocess, sys
from place import HERE, OUT, PROJECT
TOOLS = {"make", "place", "propkit", "pictures", "masks", "unity", "fbxids", "pack_sim"}
BIG = {"bell", "crate", "pack", "angle_torch"}                       # 2048 pixels, the others 1024
NEEDS = {"safe": ("safe_front", "safe_plate", "dial"), "crate": ("crate_front",), "bell": ("bell_sign",), "angle_torch": ("torch_tube", "torch_head", "torch_back", "torch_plate")}


def props():
    found = {}
    for path in sorted(glob.glob(HERE + "/*.py")):
        name = os.path.basename(path)[:-3]; m = re.search(r'Prop\("(DH_[A-Z0-9_]+)"', open(path, encoding="utf-8").read())
        if name not in TOOLS and m: found[name] = m.group(1)
    return found


def blender():
    usual = sorted(glob.glob("C:/Program Files/Blender Foundation/Blender*/blender.exe"), reverse=True) + ["/Applications/Blender.app/Contents/MacOS/Blender"]
    for path in [os.environ.get("BLENDER"), shutil.which("blender"), *usual]:
        if path and os.path.isfile(path): return path
    sys.exit("Blender was not found. Set the variable BLENDER to the path of the program.")


def in_blender(script, threads, *options):
    line = [blender(), "-b", "--factory-startup", "-t", str(threads), "--python-exit-code", "1", "--python", f"{HERE}/{script}.py", "--", *options]
    run = subprocess.Popen(line, env={**os.environ, "PY": sys.executable}, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace")
    for l in run.stdout:
        if l.strip() and not re.match(r"Blender |Fra:|Time|FBX|export|Info", l) and "Saved" not in l: print(l, end="", flush=True)
    if run.wait(): sys.exit(f"{script}.py stopped with an error, see above.")


def install(name, id, keep):
    import unity
    base = id.rsplit("_V", 1)[0]; home = f"{unity.PLACE}/{base}"; lock = f"{PROJECT}/Temp/UnityLockfile"
    if not os.path.exists(f"{OUT}/{unity.PLACE}/{id}.prefab"): sys.exit(f"First make it: python make.py {name}")
    try:
        if os.path.exists(lock): open(lock, "r+b").close()
    except OSError: sys.exit("Unity has the project open. Close it and run the same command again.")
    files = [f"{unity.PLACE}.meta", home + ".meta", f"{unity.PLACE}/{id}.prefab", f"{unity.PLACE}/{id}.prefab.meta"] + [home + "/" + os.path.basename(p) for p in glob.glob(f"{OUT}/{home}/*")]
    n = 0
    for f in files:
        there = os.path.exists(f"{PROJECT}/{f}")
        # the settings of an import are never written twice, you may have changed them
        if there and (f.endswith(".meta") or (keep and f.endswith((".mat", ".prefab")))): continue
        os.makedirs(os.path.dirname(f"{PROJECT}/{f}"), exist_ok=True); shutil.copyfile(f"{OUT}/{f}", f"{PROJECT}/{f}"); n += 1
    print(f"{n} files into {PROJECT}/{home}"); print(unity.enlist(id)); print(unity.table(id))


if __name__ == "__main__":
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter); a.add_argument("names", nargs="*", metavar="NAME")
    for x in ("list", "shape", "install", "keep", "card", "canvas"): a.add_argument("--" + x, action="store_true")
    a.add_argument("--px", type=int); a.add_argument("--view"); a.add_argument("--threads", type=int, default=max(2, (os.cpu_count() or 4) * 2 // 3)); a = a.parse_args(); have = props()
    if a.list or not a.names: print("\n".join(f"{n:12} {i}" for n, i in have.items())); sys.exit()
    unknown = [n for n in a.names if n not in have]
    if unknown: sys.exit(f"There is no {', '.join(unknown)}. There are: {', '.join(have)}")
    for name in a.names:
        id = have[name]; view = a.view or "near day"
        if a.install: install(name, id, a.keep); continue
        if any(not os.path.exists(f"{OUT}/masks/{m}.png") for m in NEEDS.get(name, ())): subprocess.run([sys.executable, f"{HERE}/masks.py"], check=True)
        if name == "pack" and (a.canvas or not os.path.exists(HERE + "/pack_cloth.npz")): print("the canvas falls, some minutes"); in_blender("pack_sim", a.threads)
        px = a.px or (2048 if name in BIG else 1024); card = ["gpu=1"] if a.card else []
        if a.shape: in_blender(name, a.threads, f"px={px}", "do=clay", "only=" + view, "size=960x660", "spp=8", *card); print(f"look at {OUT}/look/{id}_clay {view}.png"); continue
        in_blender(name, a.threads, f"px={px}", "do=bake,look", "only=" + view, "size=960x660", "spp=16", *card)
        import unity; unity.prop(id)
        print(f"look at {OUT}/look/{id}_{view}.png, then: python make.py {name} --install")
