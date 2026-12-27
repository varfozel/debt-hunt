"""Where everything lies. No other file of the cabin knows a path.

Set one of these variables when something lies elsewhere:
  DEBT_HUNT_PROJECT  folder of the Unity project           default: two folders above Cabin
  CABIN_LIBRARY      the free scans listed in credits.json  default: Cabin/library
  CABIN_BUILD        everything that the scripts make       default: Cabin/build
  BLENDER            blender.exe of version 5.2.1           default: blender on the search path
"""
import functools
import json
import os
import re
import subprocess

SCRIPTS = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/")
CABIN = os.path.dirname(SCRIPTS)


def _folder(variable, default):
    return os.path.abspath(os.environ.get(variable) or default).replace("\\", "/")


PROJECT = _folder("DEBT_HUNT_PROJECT", CABIN + "/../..")
LIBRARY = _folder("CABIN_LIBRARY", CABIN + "/library")
BUILD = _folder("CABIN_BUILD", CABIN + "/build")
BLENDER = os.environ.get("BLENDER") or "blender"

PRODUCTION = PROJECT + "/Assets/Art/Production/"    # what the game has now
SHAPES = CABIN + "/shapes/"                         # thinned scans and draped textiles, part of the sources
NEW = BUILD + "/Assets/Art/Production/"             # what the scripts make for it, in the same folders
TEX = NEW + "Interior/KIT_Shared/"                  # the sheets of the cabin
SCENE = BUILD + "/scene/"                           # interior.blend, exterior.blend, claw marks
LOOK = BUILD + "/look/"                             # small pictures of the sheets, only to look at

# The cabin replaced some shared sheets of the project: wood, bronze, furniture. The scripts start from those sheets
# as they were in this commit. Starting from the present ones would paint over the last result again and again.
BEFORE = "868d9b3"


def before(rel):
    """a file of the project as it was before the cabin was furnished; rel starts with Assets/"""
    path = BUILD + "/before/" + rel
    if not os.path.exists(path):
        try:
            r = subprocess.run(["git", "-C", PROJECT, "show", BEFORE + ":" + rel], capture_output=True)
        except FileNotFoundError:
            raise SystemExit("git is not on the search path.")
        if r.returncode:
            raise SystemExit("git cannot give %s of commit %s: %s" % (rel, BEFORE, r.stderr.decode(errors="replace")))
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as f:
            f.write(r.stdout)
    return path


@functools.lru_cache(None)
def sources():
    with open(CABIN + "/credits.json", encoding="utf-8") as f:
        return json.load(f)["sources"]


def source(name):
    """entry of a scan in credits.json, with its folder on this computer. What is not in the list is not used."""
    if name not in sources():
        raise SystemExit("%s is not in credits.json. Write down where it is from and its licence first." % name)
    entry = dict(sources()[name])
    entry["path"] = LIBRARY + "/" + entry["folder"]
    if not os.path.isdir(entry["path"]):
        raise SystemExit("%s is missing. Download it from %s and put it there." % (entry["path"], entry["page"]))
    return entry


def scan_guids():
    """reads every .meta below Assets: guid -> file. build.py does it once per call, it takes a few seconds."""
    table = {}
    for base, _, files in os.walk(PROJECT + "/Assets"):
        for f in files:
            if f.endswith(".meta"):
                path = base.replace("\\", "/") + "/" + f
                with open(path, encoding="utf-8", errors="ignore") as h:
                    m = re.search(r"guid: ([0-9a-f]{32})", h.read(400))
                if m:
                    table[m.group(1)] = path[:-5]
    os.makedirs(BUILD, exist_ok=True)
    with open(BUILD + "/project_guids.json", "w", encoding="utf-8") as h:
        json.dump(table, h)
    return table
