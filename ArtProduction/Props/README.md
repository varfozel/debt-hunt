# The small props of Debt Hunt

The programs in this folder make ten props out of code: shape, paint, three distance tiers, hinges and the files for Unity. Nothing in these ten was bought, downloaded, photographed or scanned.

The folders hold other work on props. Each has its own part further down.

| Folder | What it does |
| --- | --- |
| `split/` | takes moving parts out of props that came as one piece. Also the tools that read and write FBX files |
| `stump/` | the tree stump beside the camp fire |
| `logs/` | the load of the timber truck and the fallen trunks at the lair |
| `spots/` | the sixteen small places in the forest. Also the shapes and paints that the next four share |
| `handcart/`, `scrap/`, `axe/`, `fence/` | the handcart, the scrap metal, the axe, the three split fences |
| `look/` | pictures of any model or prefab in a second, without Blender and Unity |

These folders use photos of ambientCG and Poly Haven (all CC0). They are listed in `Docs/Development/AssetSources.md`.

## Make one

You need Blender 5.2 (made with 5.2.1) and Python 3.12 with two packages: `pip install numpy pillow`. Blender is found in its usual folder. If it lies elsewhere, set the variable `BLENDER` to the path of the program.

```
python make.py --list              what there is
python make.py safe --shape        only the shape, in clay, a few seconds
python make.py safe                shape, paint and one picture, 2 to 10 minutes on the processor
python make.py safe --install      puts it into the project, close Unity first
```

`--card` lets the graphics card paint and draw, seconds instead of minutes. `--view "open day"` takes another picture, the names stand in `SHOTS` at the end of each script. `--px 2048` makes larger textures. In clay, magenta is the back of a face. Unity does not draw it, so nobody should be able to see it.

## Where it lands

Everything goes to `out/` first, which is not in git: `look/` your pictures, `png/` textures, `fbx/` models, `Assets/` the files for Unity. `--install` copies them to `Assets/Campaign/Props/`:

- `DH_SAFE_V01.prefab`, the finished prop, and `DH_SAFE/` with three models, the textures and the material.
- Files keep their names and guids, so a second install replaces the first and every reference stays. It also replaces material and prefab. If you changed those by hand, add `--keep`. Existing `.meta` files are never touched.

## How it gets into the game

`Assets/Campaign/Resources/CampaignKit.asset` lists all props by name. `--install` adds a new one there, or drag the prefab into the list `Props` yourself. Then the code can place it: `CampaignKit.Place("DH_SAFE_V01", parent, position, rotation)`. Nine props are placed, moved and given colliders in `Scripts/World/CampaignScenery.Things.cs`. The flashlight is held by the hands, in the class `Torch` of `Scripts/World/CampaignBodies.cs`. Both find moving parts by the names of the children, so keep names like `Door`, `Bell`, `Lid` or `Glass`.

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
| `angle_torch.py` | flashlight, `DH_TORCH_ANGLE`: a tube with the head at a right angle. The origin is the middle of the glass, the light goes along +Z, the tube hangs down. `_EmissionColor` lights the glass | Glass |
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

## Moving parts for props that came as one piece: `split/`

The handcart, the saw of the sawmills, the log carriage and the generator were one mesh each, so nothing on them could turn. `split.py` takes the wheels, the blade, the carriage and the fan out of the delivered files and gives each one its own axle. Faces, normals and UVs stay what they were, number by number.

```
blender -b --factory-startup --python-exit-code 1 --python split/split.py -- JOB PROJECT OUT
```

- `JOB` is a name from the table `JOBS` in `split.py`, for example `DH_HANDCART_V01`. `PROJECT` is only read. The new files land in `OUT/Assets`.
- `PROJECT` has to hold the prefabs from before the split. Take them from an older commit if you want to run a job again.
- The log carriage needs two things in the same `OUT` first: the job of the saw, and the picture of its log from `python split/mill_log.py paint LIBRARY PROJECT OUT`. `LIBRARY` is a folder with `ambientcg/materials/TreeEnd002` and `TreeEnd003`.
- `look_split.py` builds the prop from the new files as the game does and compares every corner with the old one. `look_mill.py` shows saw, carriage and log together and lists what touches what.
- `soft.py` draws pictures without a graphics card, in a few seconds.

## The stump beside the camp fire: `stump/`

```
python stump/paint.py
blender -b --factory-startup --python stump/bake.py -- bake,export
python stump/finish.py PROJECT stump/out
```

- Set the variable `CC0` to a folder with `ambientcg/materials/Bark001` and `TreeEnd005`, both with the 2K JPG pictures. With `STUMP_CPU=1` the bake runs without a graphics card, in five to ten minutes.
- Everything lands in `stump/out`, the files for Unity in `stump/out/Assets`. `bake.py -- look` takes pictures of the finished stump.
- `finish.py` only reads `PROJECT`. It writes textures, models and material, and a new `Stump.prefab` with the old name, ids and collider.
- The camp of the players, `Base_0.prefab`, does not use that prefab, it holds two copies of the old stump. `base_stumps.py` shows the new one there and changes nothing but their mesh and material. `finish.py` calls it.
- The old renderer in `Stump.prefab` is switched off on purpose. Every place in the world lists it in its own LODGroup, and Unity allows a renderer in one group only. What you see are the children `Tier0` to `Tier2`.

## The load of the timber truck and the fallen trunks: `logs/`

```
python logs/paint_truck.py PROJECT OUT/truck
blender -b --factory-startup --python-exit-code 1 --python logs/load_truck.py -- PROJECT OUT/truck OUT

python logs/paint_wind.py OUT/wind
blender -b --factory-startup --python-exit-code 1 --python logs/trunks.py -- PROJECT OUT/wind OUT
```

- Set the variable `CC0` to a folder with these photos in 2K. In `ambientcg/materials`: `Bark012`, `TreeEnd002` to `TreeEnd005`, `Moss003`. In `polyhaven/textures`: `bark_brown_02`, `brown_mud_dry`, `brown_mud_rocks_01`, `forest_leaves_02`, each with its color and its displacement.
- `PROJECT` is only read. The files for Unity land in `OUT/Assets`. Nothing here needs a graphics card.
- Both write new models under the old names (`Art/Production/Atlas/DH_KIT_TRUCK`, `DH_WINDTHROW`), so the ids stay and no prefab changes. Only the materials point to new pictures. Those lie in `Assets/Campaign/Props`, because the import tool of the project shrinks every picture under `Art/Production` to 1024 or 512.
- `load_truck.py` takes the old logs out of the delivered truck and puts six new ones and two wire ropes in. It needs the delivered models and the delivered material: take them from the commit before the change. It stops when the truck has its new load already.
- `trunks.py` uses only the names from the old models, so it runs as often as you like. The list `LIMBS` in `paint_wind.py` says where the broken limbs stand; the shape reads the same list, so bark and limbs always fit together. After a change run both.

## The sixteen small places in the forest: `spots/`

```
python spots/paint.py OUT/sheet
python spots/spots.py PROJECT OUT [KIND,KIND]
python spots/finish.py PROJECT OUT/sheet OUT
```

- Set the variable `CC0` to a folder with these photos in 2K. In `ambientcg/materials`: `Fabric032`, `Fabric035`, `Fabric043`, `Bark012`, `TreeEnd002` to `TreeEnd005`. In `polyhaven/textures`: `farm_soil`. Everything else on the sheet is computed.
- `PROJECT` is only read. The files for Unity land in `OUT/Assets`. Nothing here needs a graphics card, and Blender only has to be installed: `split/plain.py` uses its FBX add-on without starting it. The cloth is computed point by point, so a place with a big cover takes two to four minutes.
- `spots.py` has one function for each place: what stands there, the new shapes, the cloth, the colliders, where the hands go and where the finds lie. It writes the new shapes to `Assets/Campaign/Props/Spots/Parts/SPOT_<KIND>.fbx` and the layout to `spots/layout/<Kind>.json`.
- `finish.py` puts the layouts of all places together into `Assets/Editor/Campaign/Spots.json`. The editor step `SpotsImport.Make` reads that file, builds `Assets/Campaign/Props/Spots/Spot_<Kind>.prefab` out of the models of the project and enters it into `CampaignKit`.
- The models of the project are used as they are. A place stores its own merged meshes, one for each distance and state. After a change to a model or its material run `SpotsImport.Make` again; a changed material shows at once.
- `sheet.py` says where everything lies on the one sheet `DH_SPOT`. If you move something there, make all shapes again.
- To move, turn or remove a thing, change its line in `spots.py` and run all but the first command, then the editor step.

## Handcart, scrap metal, axe and split fences

```
python handcart/paint.py OUT/sheet
python handcart/cart.py PROJECT OUT/sheet OUT

python scrap/paint.py OUT/sheet DH_SCRAP_V01
python scrap/scrap.py PROJECT OUT/sheet OUT

python axe/paint.py OUT/sheet
python axe/axe.py PROJECT OUT/sheet OUT

python fence/paint.py OUT/sheet
python fence/fence.py PROJECT OUT/sheet OUT
```

- Set the variable `CC0` to a folder with these photos in 2K. Handcart: `ambientcg/materials/Rust004`, `TreeEnd002` to `TreeEnd005`, `polyhaven/textures/old_planks_02`, `rough_wood`, `weathered_planks`. Scrap metal: `PaintedMetal006`, `PaintedMetal014`, `Rust002` to `Rust005`, `rusty_metal_04`. Axe: `Wood022`, `Metal021`, `Rust003` to `Rust005`. Fences: `Bark012`, `TreeEnd002`, `TreeEnd003`, `TreeEnd005`, `rough_wood`.
- `PROJECT` is only read. The files for Unity land in `OUT/Assets`. Each takes less than a minute on the processor.
- In every folder `sheet.py` says where the pieces lie on the picture. The painter and the shapes read the same list, so run both after a change.
- Handcart, axe and fences are written under their old names. The ids of the meshes stay, so no prefab has to change (`split/keep.py` checks that).
- The game relies on some places. The hands hold the shafts of the handcart at (-+.296, .38, -1.32), its wheels turn round (-+.6113, .5, .3943). The fist holds the axe at (-.045, .2, 0), the edge looks to +X. The hand holds the scrap metal by its wire at (0, .11, 0). The posts of the fences go .30 m into the ground, so that no foot hangs in the air on a slope.
- All three fences show one picture. The materials of the second and third point to the pictures of the first.
- The prefab of the scrap metal, `Prefabs/Loot/Loot_ScrapMetal.prefab`, is made by the editor step `FindsImport.Make`.
- After a new axe or fence run the editor step `SpotsImport.Make`: two of the small places keep merged copies of them.

## A quick look without Blender and Unity: `look/`

```
python look/kitview.py OUT.jpg 640 3 2 Art/Production/Variants/DH_AXE_V01 Prefabs/Loot/Loot_ScrapMetal:30
python look/flat.py OUT.jpg 960 2 MODEL.fbx MODEL_BaseColor.png "front:0,1.6,-2.5,0,.5,0,48;side:2.5,1.6,0,0,.5,0,48"
```

- `kitview.py` draws prefabs of the project from the given distance, here 2 m, half a second each. The numbers before are the width of a picture and the pictures in a row. A number after the name turns the prop. With `FILL=1` every prop fills its picture.
- `flat.py` draws one model file from any point: name, eye, aim, angle of view.
- Both show the nearest tier with its base color and a soft sun, and leave out the back of every face as the game does. No relief, no gloss, no shadows. They are good for form, seams and patches; judge the light in Unity.
