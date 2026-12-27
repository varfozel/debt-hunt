"""File IDs that Unity gives to the parts of an imported FBX (fileIdsGeneration 2): XXH64 of 'Type:Mesh->NAME0'."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
M = (1 << 64) - 1
P1, P2, P3, P4, P5 = 11400714785074694791, 14029467366897019727, 1609587929392839161, 9650029242287828579, 2870177450012600261
def _r(x, n): return ((x << n) | (x >> (64 - n))) & M
def _round(a, i): return (_r((a + i * P2) & M, 31) * P1) & M
def xxh64(d, seed=0):
    n = len(d); o = 0
    if n >= 32:
        v = [(seed + P1 + P2) & M, (seed + P2) & M, seed, (seed - P1) & M]
        while o <= n - 32:
            for k in range(4): v[k] = _round(v[k], int.from_bytes(d[o+8*k:o+8*k+8], "little"))
            o += 32
        h = (_r(v[0], 1) + _r(v[1], 7) + _r(v[2], 12) + _r(v[3], 18)) & M
        for k in range(4): h = (((h ^ _round(0, v[k])) * P1) + P4) & M
    else: h = (seed + P5) & M
    h = (h + n) & M
    while o + 8 <= n:
        h ^= _round(0, int.from_bytes(d[o:o+8], "little")); h = (_r(h, 27) * P1 + P4) & M; o += 8
    if o + 4 <= n:
        h ^= (int.from_bytes(d[o:o+4], "little") * P1) & M; h = (_r(h, 23) * P2 + P3) & M; o += 4
    while o < n:
        h ^= (d[o] * P5) & M; h = (_r(h, 11) * P1) & M; o += 1
    h ^= h >> 33; h = (h * P2) & M; h ^= h >> 29; h = (h * P3) & M; h ^= h >> 32
    return h
def signed(h): return h - (1 << 64) if h >> 63 else h
def file_id(kind, name, nth=0): return signed(xxh64(f"Type:{kind}->{name}{nth}".encode()))
if __name__ == "__main__":
    import json
    assert xxh64(b"") == 0xEF46DB3751D8E999 and xxh64(b"abc") == 0x44BC2CF5AD770999
    rows = json.load(open((DH_WORK + "/work/cabin/look/ids.json")))
    forms = ["{n}", "//RootNode/{n}", "//RootNode/root/{n}", "/{n}", "//{n}", "//RootNode"]
    kinds = ["Mesh", "mesh", "MeshFilter"]
    for k in kinds:
        for f in forms:
            for suffix in ("0", "", "1"):
                ok = sum(signed(xxh64(f"Type:{k}->{f.format(n=r[1])}{suffix}".encode())) == r[3] for r in rows)
                if ok: print(k, f, repr(suffix), ok, "of", len(rows))
