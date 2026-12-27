"""Builds Assets/Campaign/Resources/CampaignKit.asset: the props, sounds and materials that the campaign places and plays at run time.
  python kit.py                               only reports what the project has and what is missing, writes nothing
  python kit.py --do                          writes the asset into the project; refuses while the editor has it open, --open overrides that
  python kit.py --overlay NAME [NAME ...]     also looks into <work>/overlay/NAME, for files that are not in the project yet
  python kit.py ... --into NAME               writes to <work>/overlay/NAME instead of the project
  --lose                                      lets it write an asset with fewer props, sounds or materials than the one it replaces
Props: every name in CampaignKit.Place/Find/Has("...") from Assets/Art/Production/Variants, and every prefab in the FOLDERS below.
Sounds: ArtProduction/Sounds/cues.json {"cue": ["Assets/Audio/x.wav", ...]}; a cue that is not in it falls back to the old clips in OLD.
Run it again whenever a prop, a sound or a call in the code was added. The guid of the asset stays, equal input gives an equal file.
Ends with 1 when the code asks for something that is not there or when it refused to write."""
import argparse, glob, json, os, re, sys, uuid
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fbxids, metas
from paths import PROJECT, WORK as _W
WORK, CUES = _W + "/overlay/", PROJECT + "/ArtProduction/Sounds/cues.json"
OUT = "Assets/Campaign/Resources/CampaignKit.asset"
SCRIPT = "Assets/Scripts/World/CampaignKit.cs"
VARIANTS = "Assets/Art/Production/Variants/"
FOLDERS = ("Assets/Art/Production/People/", "Assets/Art/People/", "Assets/Art/Production/Interior/", "Assets/Campaign/Props/")
MATERIALS = ("glow", "smoke", "rain", "paper", "metal", "ink", "beam")
SOFT = set()          # cues with a stand-in: Cue("new","old") plays the old one until the new one is delivered
LATER = {"beam"}      # empty without a complaint until somebody delivers it
F, S, M = "Assets/Audio/Field/", "Assets/Audio/SFX/SFX_", "Assets/Audio/Music/Music_"
OLD = dict(breeze=[F + "Breeze"], canopy=[F + "Canopy"], night=[M + "NightAmbient_Loop"], chase=[M + "ChaseTension_Loop"], hearth=[F + "Hearth"], fire=[F + "Embers"], generator=[S + "Generator_Hum"],
    engine=[S + "Generator_Hum"], crackle=[S + "Fence_Crackle"], breath=[S + "Breath_Tired"], click=[S + "Flashlight_Click"], hurt=[S + "Player_Hurt"], pickup=[S + "Pickup_Loot"], forage=[S + "Pickup_Forage"],
    coins=[S + "Sell_Coins"], flare=[S + "Flare_Hiss"], spear=[S + "ElectroSpear_Shot"], defib=[S + "Defib_Zap"], zap=[S + "Defib_Zap"], growl_wolf=[S + "Werewolf_Growl"], growl=[S + "Werewolf_Growl"],
    roar=[S + "Werewolf_Roar"], step_wolf=[S + "Werewolf_Step"], stun=[S + "Werewolf_Stun"], branch=[F + "Bough"], distant=[F + "Distant"], bird=[F + "Bird%d" % i for i in (1, 2, 4, 6, 7, 8, 9, 10)],
    **{"step_" + k: [F + k.capitalize() + str(i) for i in range(6)] for k in ("dirt", "wood", "stone", "gravel", "grass")})

class Places:
    def __init__(s, overlays): s.roots = [PROJECT] + [WORK + o for o in overlays]
    def file(s, rel): return next((r + "/" + rel for r in s.roots if os.path.isfile(r + "/" + rel)), None)
    def guid(s, rel):
        """The .meta of the project counts first, the merge keeps it."""
        for r in s.roots:
            if os.path.exists(r + "/" + rel + ".meta"): return re.search(r"^guid: ([0-9a-f]{32})", open(r + "/" + rel + ".meta", encoding="utf-8", errors="ignore").read(), re.M).group(1)
    def all(s, pattern): return sorted({p.replace("\\", "/")[len(r) + 1:] for r in s.roots for p in glob.glob(r + "/" + pattern, recursive=True)})

def root(places, path):
    """File id of the root GameObject of a prefab, variants of models and of other prefabs included."""
    t = open(path, encoding="utf-8", errors="ignore").read()
    docs = re.split(r"^--- !u!(\d+) &(-?\d+)( stripped)?[ \t]*\r?\n", t, flags=re.M)
    docs = [(int(docs[i]), int(docs[i + 1]), docs[i + 2], docs[i + 3]) for i in range(1, len(docs), 4)]
    for cls, i, strip, body in docs:
        if cls in (4, 224) and not strip and "m_Father: {fileID: 0}" in body: return int(re.search(r"m_GameObject: \{fileID: (-?\d+)", body).group(1))
    for cls, i, strip, body in docs:
        if cls == 1001 and re.search(r"m_TransformParent: \{fileID: 0\}", body):
            g = re.search(r"m_SourcePrefab: \{fileID: -?\d+, guid: ([0-9a-f]{32})", body).group(1); src = by_guid(places).get(g)
            if not src: return None
            top = fbxids.part("GameObject") if src.lower().endswith(".fbx") else root(places, src)
            return None if top is None else (i ^ top) & 0x7FFFFFFFFFFFFFFF
_guids = {}
def by_guid(places):
    if not _guids:
        for r in reversed(places.roots):
            for d, _, fs in os.walk(r + "/Assets"):
                for f in fs:
                    if f.endswith((".prefab.meta", ".fbx.meta", ".FBX.meta")):
                        p = os.path.join(d, f).replace("\\", "/"); _guids[re.search(r"guid: ([0-9a-f]{32})", open(p, encoding="utf-8", errors="ignore").read(400)).group(1)] = p[:-5]
    return _guids

def argument(src, at, n):
    """Text of argument n of the call whose bracket opens at `at`."""
    depth, k, start, quote = 0, 0, at + 1, False
    for i in range(at, min(len(src), at + 3000)):
        c = src[i]
        if quote: quote = not (c == '"' and src[i - 1] != "\\"); continue
        if c == '"': quote = True
        elif c in "([{": depth += 1
        elif c in ")]}": depth -= 1
        if depth == 0 or c == "," and depth == 1:
            if k == n: return src[start:i]
            k += 1; start = i + 1
            if depth == 0: return ""
    return ""

def asked(places):
    """What the scripts ask for by name: props, props they can do without, cues."""
    need, may, cues = {}, {}, {}
    for rel in places.all("Assets/Scripts/**/*.cs"):
        if os.path.basename(rel).startswith("CampaignAutotest"): continue      # the self-test asks for wrong names on purpose
        own = [r + "/" + rel for r in places.roots if os.path.isfile(r + "/" + rel)][-1]     # an overlay replaces the file of the project
        src = re.sub(r"//[^\n]*", "", open(own, encoding="utf-8", errors="ignore").read()); short = os.path.basename(rel)
        for how, name in re.findall(r'CampaignKit\.(Place|Find|Has)\(\s*"([^"]+)"\s*[,)]', src): (may if how == "Has" else need).setdefault(name, short)
        if not re.search(r"CampaignKit|CampaignSound|CampaignState", src): continue
        for m in re.finditer(r"\b(Clip|Clips|Bed|Ui|At|Sound|RpcSound|Loop)\(", src):
            for lit in re.findall(r'(?<![=!]=)(?<![=!]= )"([a-z][a-z0-9_]*)"', argument(src, m.end() - 1, 1 if m.group(1) == "Loop" else 0)): cues.setdefault(lit, short)
        for lit in re.findall(r'"(step_[a-z_]+)"', src): cues.setdefault(lit, short)
        SOFT.update(re.findall(r'\bCue\(\s*"([a-z0-9_]+)"\s*,', src))
    return {n: w for n, w in need.items() if n not in may}, may, cues

def main():
    q = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter, allow_abbrev=False)
    q.add_argument("--overlay", nargs="+", default=[], metavar="NAME"); q.add_argument("--into", metavar="NAME")
    q.add_argument("--do", action="store_true"); q.add_argument("--lose", action="store_true"); q.add_argument("--open", action="store_true")
    o = q.parse_args(); into = WORK + o.into if o.into else PROJECT; write = o.do or bool(o.into)
    if write and not o.open and metas.busy(into): sys.exit(metas.STOP % into)
    w = Places(o.overlay); need, may, cues = asked(w); missing, waiting, notes = [], [], []

    props = {}
    for rel in [p for d in FOLDERS for p in w.all(d + "**/*.prefab")] + [VARIANTS + n + ".prefab" for n in sorted({**need, **may})]:
        name = os.path.splitext(os.path.basename(rel))[0]; p = w.file(rel)
        if not p or name in props: continue
        g, i = w.guid(rel), root(w, p)
        if g and i: props[name] = "{fileID: %d, guid: %s, type: 3}" % (i, g)
        else: missing.append("prop %s: %s" % (name, "no .meta, run metas.py" if not g else "the root object could not be told"))
    missing += ["prop %s, asked for in %s" % (n, f) for n, f in need.items() if n not in props]
    waiting += ["prop " + n for n in may if n not in props]

    table = json.load(open(CUES, encoding="utf-8")) if os.path.exists(CUES) else {}
    if not table: notes.append("no cues.json yet, only the old clips are used")
    sounds = {}
    for cue in sorted({**OLD, **table, **cues}):
        files = table.get(cue)
        if isinstance(files, dict): files = files.get("clips") or files.get("files")
        if isinstance(files, str): files = [files]
        if not files:
            files = [f + ".wav" for f in OLD.get(cue, [])]
            if not files and cue in SOFT: waiting.append("sound %s, a stand-in plays for it in %s" % (cue, cues[cue])); continue
            if not files: missing.append("sound %s, asked for in %s" % (cue, cues[cue])); continue
            if table and cue in cues: notes.append("sound %s still uses the old clip" % cue)
            if table and cue not in cues: continue
        got = []
        for f in files:
            p, g = w.file(f), w.guid(f)
            if p and g: got.append(g)
            else: missing.append("clip %s of %s: %s" % (f, cue, "no .meta, run metas.py" if p else "no such file"))
        if not got:      # listed in cues.json but not delivered: the old clip is better than silence
            got = [w.guid(f + ".wav") for f in OLD.get(cue, []) if w.file(f + ".wav") and w.guid(f + ".wav")]
            if got: notes.append("sound %s falls back to the old clip" % cue)
        if got: sounds[cue] = got

    mats = {}
    for m in MATERIALS:
        rel = "Assets/Campaign/Materials/%s.mat" % m.capitalize(); g = w.guid(rel) if w.file(rel) else None
        mats[m] = "{fileID: 2100000, guid: %s, type: 2}" % g if g else "{fileID: 0}"
        if not g: (waiting if m in LATER else missing).append("material " + rel)
    src = open(w.file(SCRIPT), encoding="utf-8").read(); fields = re.search(r"public Material ([\w,\s]+);", src)
    if fields and set(re.split(r"[,\s]+", fields.group(1).strip())) != set(MATERIALS): notes.append("CampaignKit.cs has other material fields than this tool: " + fields.group(1))

    text = """%%YAML 1.1
%%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: %s, type: 3}
  m_Name: CampaignKit
  m_EditorClassIdentifier: 
""" % w.guid(SCRIPT)
    text += "  props:%s\n" % ("" if props else " []") + "".join("  - name: %s\n    prefab: %s\n" % x for x in sorted(props.items()))
    text += "  sounds:%s\n" % ("" if sounds else " []") + "".join("  - name: %s\n    clips:\n%s" % (c, "".join("    - {fileID: 8300000, guid: %s, type: 3}\n" % g for g in v)) for c, v in sorted(sounds.items()))
    text += "".join("  %s: %s\n" % x for x in mats.items())
    out = into + "/" + OUT; old = open(out, encoding="utf-8").read() if os.path.exists(out) else ""
    same = old == text
    # An asset that got poorer means that files are not merged yet, not that the game needs less.
    has = lambda t: set(re.findall(r"^  - name: (\S+)", t, re.M)) | {m for m in MATERIALS if re.search(r"^  %s: \{fileID: 2100000" % m, t, re.M)}
    lost = sorted(has(old) - has(text)); refused = write and bool(lost) and not o.lose
    if write and not refused and not same:
        os.makedirs(os.path.dirname(out), exist_ok=True); open(out, "w", encoding="utf-8", newline="\n").write(text)
    if write and not refused and not os.path.exists(out + ".meta"):
        g = w.guid(OUT) or (re.search(r"guid: (\w+)", open(WORK + "kit/" + OUT + ".meta").read()).group(1) if os.path.exists(WORK + "kit/" + OUT + ".meta") else uuid.uuid4().hex)
        open(out + ".meta", "w", encoding="utf-8", newline="\n").write("fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % g)
    print("%s: %d props, %d cues with %d clips, %d of %d materials%s" % (out, len(props), len(sounds), sum(map(len, sounds.values())), sum("guid" in v for v in mats.values()), len(MATERIALS),
        ", REFUSED, nothing written" if refused else ", unchanged" if same else ", written" if write else ", only a report, --do writes it"))
    if lost: print("  LOST     %d that the present asset has: %s" % (len(lost), " ".join(lost)))
    for n in notes: print("  note     " + n)
    for n in sorted(waiting): print("  not yet  " + n)
    for n in sorted(missing): print("  MISSING  " + n)
    return 1 if missing or refused else 0

if __name__ == "__main__": sys.exit(main())
