"""drum_users.py ROOT GUID [write]   drums that lie unpacked in other prefabs list the three first materials themselves; this puts the new one there.
ROOT: folder that holds Assets. GUID: that of Production/Materials/DH_RUSTY_BARREL.mat. Without the word write it only counts. Nothing but the material lines of renderers whose mesh is RustyBarrel.asset changes."""
import re, sys
ROOT, NEW = sys.argv[1].rstrip("/\\") + "/", sys.argv[2]; WRITE = "write" in sys.argv; MESH = "cc11cda763b84b94fa5fbcd340eeba7e"; OLD = ("a96ebad6653d4d7438c595fd2025173a", "5f5c6e4133aa91d4199a25ebce63c198", "24ef3e077d2eb50479c4e32a2318a56c")
assert re.fullmatch(r"[0-9a-f]{32}", NEW)
for f in ("Assets/Art/WorldLocations/Base_0.prefab", "Assets/Campaign/Props/Spots/Spot_Fuel.prefab"):
    s = open(ROOT + f, encoding="utf-8", newline="").read(); docs = re.split(r"(?m)^(?=--- !u!)", s); on = lambda d: re.search(r"m_GameObject: \{fileID: (-?\d+)\}", d); who = {on(d).group(1) for d in docs if d.startswith("--- !u!33 ") and MESH in d}; n = 0
    for i, d in enumerate(docs):
        if d.startswith("--- !u!23 ") and on(d) and on(d).group(1) in who:
            for k in OLD: n += d.count(k); d = d.replace(k, NEW)
            docs[i] = d
    print(f, len(who), "drums,", n, "lines", "changed" if WRITE else "to change"); t = "".join(docs)
    if WRITE and n: open(ROOT + f, "w", encoding="utf-8", newline="").write(t)
