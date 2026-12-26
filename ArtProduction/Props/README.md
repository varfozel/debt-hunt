# The small props of Debt Hunt

The programs in this folder make nine props out of code: shape, paint, three distance tiers, hinges and the files for Unity. Nothing in them was bought, downloaded, photographed or scanned.

## Make one

You need Blender 5.2 (made with 5.2.1) and Python 3.12 with two packages: `pip install numpy pillow`. Blender is found in its usual folder. If it lies elsewhere, set the variable `BLENDER` to the path of the program.

```
python make.py --list              what there is
python make.py safe --shape        only the shape, in clay, a few seconds
python make.py safe                shape, paint and one picture, 2 to 10 minutes on the processor
python make.py safe --install      puts it into the project, close Unity first
```

`--view "open day"` takes another picture, the names stand in `SHOTS` at the end of each script. `--px 2048` makes larger textures. In clay, magenta is the back of a face. Unity does not draw it, so nobody should be able to see it.

## Where it lands

Everything goes to `out/` first, which is not in git: `look/` your pictures, `png/` textures, `fbx/` models, `Assets/` the files for Unity. `--install` copies them to `Assets/Campaign/Props/`:

- `DH_SAFE_V01.prefab`, the finished prop, and `DH_SAFE/` with three models, the textures and the material.
- Files keep their names and guids, so a second install replaces the first and every reference stays. It also replaces material and prefab. If you changed those by hand, add `--keep`. Existing `.meta` files are never touched.

## How it gets into the game

`Assets/Campaign/Resources/CampaignKit.asset` lists all props by name. `--install` adds a new one there, or drag the prefab into the list `Props` yourself. Then the code can place it: `CampaignKit.Place("DH_SAFE_V01", parent, position, rotation)`. The nine props are placed, moved and given colliders in `Scripts/World/CampaignScenery.Things.cs`. It finds moving parts by the names of the children, so keep names like `Door`, `Bell` or `Lid`.

`Editor/Campaign/PropsCheck.cs` compares the imported props with the numbers from here. It runs before a build (`CampaignIntake`, step `PropsCheck.Make`), and a broken prop or a wrong size stops the build. `--install` writes the new sizes into its table.

| File | Makes | Children |
| --- | --- | --- |
| `trap.py` | bear trap, and the folded look that `Prefabs/Loot/Trap.prefab` uses | Open, Shut |
| `safe.py` | safe. Digit n of a wheel stands at Euler(36n, 0, 0), the door opens around +Y | Door, Wheel1 to Wheel4, Handle |
| `bell.py` | alarm bell on its post | Bell, Clapper, Rope, Sign |
| `binoculars.py` | binoculars of the lookout | Head, Tubes |
| `crate.py` | the lost crate. The lid opens around +X | Lid |
| `pack.py`, `pack_sim.py` | the dead man's rucksack. Its canvas is a cloth simulation, kept in `pack_cloth.npz`. `make.py pack --canvas` runs it again | Full |
| `braces.py`, `tins.py` | planks for the cabin door, tins on a wire | |
| `yard_light.py` | flood lamp. `_EmissionColor` of its second material lights the glass | Glass |
| `propkit.py` | the tools: shapes, paints, baking, export, preview | |
| `masks.py` | letters, digits, scratches and stencils, drawn with our own strokes | |
| `pictures.py`, `unity.py`, `fbxids.py`, `place.py`, `make.py` | textures, prefab and `.meta` files, file ids, folders, the command | |

## A new prop

Copy this into `stool.py`, run `python make.py stool --shape`, and go on from there.

```python
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *

def build(p):                                              # called for the tiers p.lod = 0, 1, 2
    box(p, "seat", (.34, .30, .04), (0, 0, .42), mat="wood", c=.006)
    for i, (x, y) in enumerate(((-.13, -.11), (.13, -.11), (.13, .11), (-.13, .11))):
        sweep(p, f"leg{i}", [(x * 1.2, y * 1.2, 0), (x, y, .41)], round_(.018, p.q(8, 5, 3)), "wood", share="leg")
    if p.lod == 0: nail(p, "nail", (.12, -.10, .44))       # small things only in the first tier

p = Prop("DH_STOOL_V01"); p.mats = {"wood": lambda t: wood(t), "iron": lambda t: iron(t)}
SHOTS = {"near day": dict(eye=(.7, -1.0, .9), at=(0, 0, .25), fov=40)}
if __name__ == "__main__": run(p, build, "Stool", SHOTS)
```

- Meters, up is Z, the front looks to -Y. In Unity that is Y and -Z. The pivot is (0, 0, 0), on the ground.
- A piece has the same name in every tier, so all tiers use the same texture. `share` lets several pieces use one spot of it.
- `p.q(a, b, c)` picks a number for the tier. `with p.group("Door", pivot=(x, y, z)):` makes a child that turns around that point.
- The game reads the tiers with LOD bias 2. How far each one reaches stands in `REACH` in `unity.py`.
- Players could take digits for the code of the safe, so only its own wheels carry any.
