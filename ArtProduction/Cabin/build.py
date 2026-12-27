"""Makes the ranger cabin of Debt Hunt: sheets, meshes, materials, prefabs.

  python build.py                 makes what is not there yet
  python build.py NAME...         makes these parts again, and first what they need
  python build.py all             makes everything again
  python build.py install         copies what differs into the project
  python build.py install settings
                                  the same with materials and .meta files, which may be tuned in the editor
  python build.py list            names of the parts

Everything lands in the folder build beside this file. The project stays as it is until install.
"""
import os
import shutil
import subprocess
import sys
import time

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "scripts"))
sys.dont_write_bytecode = True
import paths


def python(script, *args):
    return [sys.executable, paths.SCRIPTS + "/" + script, *args]


def blender(script, *args, scene=None):
    """factory settings, so that nobody's add-ons or preferences get into the result"""
    file = [paths.SCENE + scene] if scene else []
    return [paths.BLENDER, "--factory-startup", "-b", *file, "--python-exit-code", "1",
            "--python", paths.SCRIPTS + "/" + script, "--", *args]


def finish(which):
    """scene -> FBX, then materials, prefab and .meta files, then the checks"""
    word = ["exterior"] if which == "exterior" else []
    steps = [blender("bl_export.py", scene=which + ".blend"), python("export.py", *word), python("check.py", *word)]
    return steps if word else steps + [python("zones.py")]


# name: what it is, parts that have to be there first, commands
PARTS = {
    "boards": ("sheet of the inner boards, painted and bare", [], [python("tex_boards.py")]),
    "cloth": ("sheet of textiles, paper and herbs, with all readable words", [], [python("tex_cloth.py")]),
    "small": ("sheet of the small things", [], [python("tex_props.py")]),
    "grime": ("sheet of dirt, soot and traces", [], [python("tex_grime.py")]),
    "glass": ("sheet of the panes seen from inside", [], [python("tex_glass.py")]),
    "outside": ("sheet of the outer walls", [], [python("tex_outside.py")]),
    "wood": ("Oak, Heartwood, ShadowWood: shared by all buildings of the game", [], [python("tex_kit.py")]),
    "panes": ("Glazing, GlazingAmber: shared by all windows of the game", [], [python("tex_amber.py")]),
    "bronze": ("Brass: straps and handle of the cabin door", [], [python("tex_brass.py")]),
    "furniture": ("new wood on eleven finished props", [], [python("rewood.py"), python("propmeta.py")]),
    "drapes": ("curtains, blankets, coat and towel, simulated into shapes", [], [blender("bl_cloth.py")]),
    "claws": ("depth of the claw marks in the door casing", [], [python("claws.py")]),
    "interior": ("DH_CABIN_INTERIOR_V01", ["claws"], [blender("bl_build.py", "all")] + finish("interior")),
    "exterior": ("DH_CABIN_EXTERIOR_V01", [], [blender("bl_build.py", "all", "outside")] + finish("exterior")),
}


def scenes():
    """after changes by hand: the scenes as they are now"""
    return [c for w in ("interior", "exterior") if os.path.exists(paths.SCENE + w + ".blend") for c in finish(w)]


def mark(name):
    return paths.BUILD + "/done/" + name


def there(name):
    """made before, or, as the textiles, part of the sources"""
    return os.path.exists(mark(name)) or name == "drapes" and os.path.exists(paths.SHAPES + "cloth_bed.npz")


def run(name, commands):
    log = paths.BUILD + "/log/" + name + ".txt"
    for folder in (paths.TEX, paths.SCENE, paths.BUILD + "/log", paths.BUILD + "/done"):
        os.makedirs(folder, exist_ok=True)
    start = time.time()
    print("%-10s" % name, end="", flush=True)
    with open(log, "w", encoding="utf-8") as out:
        for command in commands:
            out.write("> " + " ".join(command) + "\n")
            out.flush()
            env = dict(os.environ, PYTHONUTF8="1", PYTHONDONTWRITEBYTECODE="1")
            try:
                failed = subprocess.run(command, cwd=paths.SCRIPTS, env=env, stdout=out, stderr=subprocess.STDOUT).returncode
            except FileNotFoundError:
                raise SystemExit("FAILED\nThere is no %s. Set BLENDER to the blender.exe of version 5.2.1." % command[0])
            if failed:
                out.flush()
                with open(log, encoding="utf-8", errors="replace") as f:
                    print("FAILED\n" + "".join(f.readlines()[-15:]) + "\nThe whole log: " + log)
                raise SystemExit(1)
    print("%4.0f s" % (time.time() - start), flush=True)


def make(name, made):
    for n in PARTS[name][1]:
        if n not in made and not there(n):
            make(n, made)
    run(name, PARTS[name][2])
    open(mark(name), "w").close()
    made.add(name)


def content(file):
    """what counts in a file: an FBX without header and object numbers, text without the line ends that Git may have changed"""
    if file.endswith(".fbx"):
        import dh_unity
        return dh_unity.fbx_content(file)
    with open(file, "rb") as f:
        data = f.read()
    return data if file.endswith(".png") else data.replace(b"\r\n", b"\n")


def different(settings):
    """files that the project has not, or has in another form. Materials and .meta files that are there already stay as they are."""
    for base, _, files in os.walk(paths.BUILD + "/Assets"):
        for f in sorted(files):
            new = base.replace("\\", "/") + "/" + f
            old = paths.PROJECT + new[len(paths.BUILD):]
            if os.path.exists(old) and (f.endswith((".meta", ".mat")) and not settings or content(new) == content(old)):
                continue
            yield new, old


def main():
    words = sys.argv[1:]
    install, settings = "install" in words, "settings" in words
    names = [w for w in words if w not in ("install", "settings")]
    if names == ["list"]:
        for n, (what, needs, _) in PARTS.items():
            print("%-10s %s%s" % (n, what, " (needs %s)" % ", ".join(needs) if needs else ""))
        print("%-10s %s" % ("export", "interior.blend and exterior.blend as they are now, after changes by hand"))
        return
    wrong = [n for n in names if n not in PARTS and n not in ("all", "export")]
    if wrong:
        raise SystemExit("There is no part %s. python build.py list shows the names." % ", ".join(wrong))
    if not os.path.isdir(paths.PRODUCTION):
        raise SystemExit("There is no Unity project of Debt Hunt at %s. Set DEBT_HUNT_PROJECT." % paths.PROJECT)
    if "all" in names:
        names = list(PARTS)
    elif not words:
        names = [n for n in PARTS if not there(n)]
    if names:
        paths.scan_guids()
    made = set()
    for n in names:
        if n == "export":
            run(n, scenes())
        elif n not in made:
            make(n, made)
    todo = list(different(settings))
    if not install:
        print("%d files differ from the project.%s" % (len(todo), " python build.py install copies them." if todo else ""))
        return
    for new, old in todo:
        os.makedirs(os.path.dirname(old), exist_ok=True)
        shutil.copyfile(new, old)
        print("copied", old[len(paths.PROJECT) + 1:])
    print("%d files copied. Unity imports them as soon as its window is in front." % len(todo) if todo else
          "Nothing to copy, the project holds the same.")


if __name__ == "__main__":
    main()
