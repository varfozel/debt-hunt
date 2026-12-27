"""Shows the new stump in Art/WorldLocations/Base_0.prefab, where two copies of the old one lie unpacked beside the camp fire.
  python base_stumps.py PROJECT OUT      reads PROJECT/Assets/Art/WorldLocations/Base_0.prefab, writes the changed copy to OUT/Assets/...
Only the mesh line and the material lines of objects that show the old mesh change. Everything else stays, byte by byte: root, ids, places, colliders, the order. A second run changes nothing.
The numbers of the new mesh and material are read from Stump.prefab in OUT, or in PROJECT once it is there."""
import os, re, sys
OLD = "328c0524b61b80f4d8b664004bf178e2"; REL = "Assets/Art/WorldLocations/Base_0.prefab"; STUMP = "Assets/Art/ProceduralProps/Stump.prefab"


def run(project, out, mesh=None, mat=None):
    if mesh is None:
        t = open(next(p for p in (f"{out}/{STUMP}", f"{project}/{STUMP}") if os.path.exists(p)), encoding="utf-8").read().replace("\r\n", "\n"); mesh = re.search(r"m_Mesh: \{.*\}", t)[0]; mat = re.search(r"  m_Materials:\n(  - \{.*\}\n)", t)[1]; assert OLD not in mesh, "Stump.prefab still shows the old mesh"
    raw = open(f"{project}/{REL}", encoding="utf-8", newline="").read(); nl = "\r\n" if "\r\n" in raw else "\n"; docs = re.split(r"(?=^--- !u!)", raw.replace("\r\n", "\n"), flags=re.M); at = {m[1]: i for i, d in enumerate(docs) if (m := re.match(r"--- !u!\d+ &(-?\d+)", d))}; done = []
    for i, d in enumerate(docs):
        if not d.startswith("--- !u!33 ") or f"guid: {OLD}" not in d: continue
        go = re.search(r"m_GameObject: \{fileID: (-?\d+)\}", d)[1]; parts = re.findall(r"component: \{fileID: (-?\d+)\}", docs[at[go]]); r = next(at[c] for c in parts if docs[at[c]].startswith("--- !u!23 ")); docs[i] = re.sub(r"m_Mesh: \{.*\}", mesh, d); docs[r], n = re.subn(r"(  m_Materials:\n)(?:  - \{.*\}\n)+", lambda m: m[1] + mat, docs[r]); assert n == 1; done.append(re.search(r"m_Name: (.*)", docs[at[go]])[1] + " " + go)
    new = "".join(docs).replace("\n", nl); p = f"{out}/{REL}"; os.makedirs(os.path.dirname(p), exist_ok=True); open(p, "w", encoding="utf-8", newline="").write(new); a, b = raw.split(nl), new.split(nl); print(f"Base_0.prefab: {len(done)} stumps changed {done}, {len(a)} lines before, {len(b)} now"); return done


if __name__ == "__main__": run(*(a.replace("\\", "/") for a in sys.argv[1:3]))
