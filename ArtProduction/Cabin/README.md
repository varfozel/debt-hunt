# The ranger cabin

These scripts make everything that was added to the players' home: the furnished room, the weathered outer walls, and the sheets they use. Change a script, run one command, and the new files are in the game.

## Run it

```
python build.py interior install   makes the room again and copies what changed into the project
python build.py                    makes everything that is not in the folder build yet
python build.py list               shows all parts
```

Room and walls take less than a minute, everything with all sheets about a quarter of an hour. Nothing in the project changes before `install`. On a fresh clone the last line has to say "0 files differ from the project", then your setup is right.

You need:

- Blender 5.2.1. Set the variable `BLENDER` to its `blender.exe` when `blender` is not on the search path.
- Python 3.12 with `pip install numpy scipy opencv-python pillow` (tested with 2.4.4, 1.17.1, 4.13.0 and 11.3.0).
- Git, and Windows for the fonts of the notes and newspapers. They are only drawn into the picture, no font file gets into the game.
- The free scans, but only to paint a sheet again or to add a new model. Everything else works with the thinned copies in `shapes`.

When this folder does not lie in `ArtProduction` of the project, set `DEBT_HUNT_PROJECT`. All paths are in `scripts/paths.py`.

## What makes what

| Part | Script | Result in `Assets/Art/Production` |
| --- | --- | --- |
| `interior` | `part_walls`, `part_windows`, `part_things` | `Interior/DH_CABIN_INTERIOR_V01`: prefab and 3 FBX |
| `exterior` | `part_outside` | `Interior/DH_CABIN_EXTERIOR_V01`: prefab and 3 FBX |
| `boards`, `cloth`, `small`, `grime`, `glass`, `outside` | `tex_boards`, `tex_cloth`, `tex_props`, `tex_grime`, `tex_glass`, `tex_outside` | `Interior/KIT_Shared/DH_CABIN_*` |
| `wood`, `panes`, `bronze` | `tex_kit`, `tex_amber`, `tex_brass` | `Textures/KIT_Shared`: Oak, Heartwood, ShadowWood, Glazing, GlazingAmber, Brass. **Other buildings use them too.** |
| `furniture` | `rewood`, `propmeta` | `Textures`: new wood on bunk, table, chairs, bench, cabinet, rack, crates and boards |
| `drapes`, `claws` | `bl_cloth`, `claws` | Curtains, blankets, coat and towel in `shapes`, depth of the claw marks. Both only for `interior` |

`export.py` writes materials, prefab, LOD distances and `.meta` files. `atlas.py` says where each thing sits on its sheet. `check.py` and `zones.py` run by themselves at the end and stop the build when something is wrong.

## Change something

- **Move, add or remove a thing:** `part_things.py`. There is one function per part of the room: `stove`, `washing`, `hangings`, `front`, `table`, `bunk`, `bench`, `cabinet`, `ceiling`, `floor`. Numbers are metres in Unity axes, zero is the middle of the cabin, the door is at -Z. A line `share(...)` places a finished prop of the game.
- **Words on paper:** the calls of `news`, `note`, `calendar`, `scrap` and `map_` in `tex_cloth.py`, then `python build.py cloth install`. English only.
- **Colour of the wood in all buildings:** `TONE` in `tex_kit.py`.
- **Light:** not here. It is in `CabinDaylight.cs` and `CampaignScenery.Effects.cs`.

Leave free: the place of the safe and the step in front of it, the planks over the door (`zones.py` checks both), and the paths to door, stove, bed, table and terminal. Nothing here has an active collider. The room has 55,800 triangles at full detail, the limit is 60,000.

## How a changed FBX gets into the game

**From the scripts:** `python build.py interior install`. Unity imports the files when its window comes to the front. Names and GUIDs stay the same (`scripts/guids.json`), so nothing has to be linked again.

**By hand in Blender:** open `build/scene/interior.blend`, change it, save, then run `python build.py export install`. The collections `DH_LOD0`, `DH_LOD1` and `DH_LOD2` are the levels of detail (`DH_OUT0` to `DH_OUT2` in `exterior.blend`), so change a thing in all three. Start a new object as a copy of a neighbour: its custom properties `group`, `set` and `shadow` say where it belongs. The export stops and names every object it cannot use. Finished props of the game are in the scene only to look at. The next `python build.py interior` replaces the scene.

Do not export an FBX by hand. `ProductionSource.cs` turns every model half round on import, and `bl_export.py` allows for that.

`install` replaces sheets, FBX and prefabs. Put your own additions into a prefab of their own, they would be lost here. Materials and `.meta` files that exist already are kept, so tune them in the editor. `python build.py install settings` replaces them too.

## Where the scans lie

`credits.json` lists every scan with page, licence, folder and file names. All are CC0 from Poly Haven and ambientCG, 2K, JPG. The default place is `library` beside `build.py`, `CABIN_LIBRARY` names another one:

```
library/polyhaven/textures/old_planks_02/   old_planks_02_disp_2k.png, textures/old_planks_02_diff_2k.jpg, ...
library/polyhaven/models/rubber_boots/      rubber_boots_2k.gltf, rubber_boots.bin, textures/...
library/ambientcg/materials/Moss002/        Moss002_2K-JPG_Color.jpg, ...
```

A new scan goes into `credits.json` first, the scripts refuse others. `shapes` holds the models with as few triangles as the cabin needs. When a script asks for another model or another number, the file is made from the library and stays there, so commit it too.

The shared sheets are painted from their old versions, which Git takes from commit `868d9b3`.
