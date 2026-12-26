# Wildlife: hare and raven

Shape, coat, plumage, textures, skeletons and all movements of the two animals are calculated by the scripts in this folder. The finished files lie in `Assets/Art/Wildlife`; you need this folder only to change them. Everything is own work, see `SOURCES.txt`.

## What you need

- Python 3.12 with `pip install numpy scipy opencv-python`, and Blender 5.2 (made with 5.2.1)
- Blender is looked for in its usual folder and on the path. If it lies elsewhere, set the variable `BLENDER` to the path of the program.
- No graphics card. Four threads are used; with `T=8` in front eight.

## Build one

```
python make.py hare                everything from nothing
python make.py raven from clips    this step and all after it
python make.py hare only paint     one step alone
python make.py raven look          pictures of coat and movements in Raven/look, without Unity
python make.py hare install        copies model and textures over those of the game
```

After `install`: in Unity the menu Debt Hunt > Campaign > Import the hare (or: Import the raven). It makes material, animator and prefab anew and checks them: size, direction, feet on the ground, levels of detail, bones, no colliders. Names and `.meta` files stay, so every reference stays. What was changed by hand in the material or in the animator is lost, change it in `Assets/Editor/Campaign/HareImport.cs` or `RavenImport.cs` instead.

| Hare, step | Programs | Makes | Time |
| --- | --- | --- | --- |
| `shape` | `skel.py mesh1.py` | the closed hide as a fine surface | 47 s |
| `quads` | `quad.py mesh2.py` | even quads, lids round the eyes, both halves | 2.4 min |
| `levels` | `unwrap.py coat.py weights.py` | texture layout, three levels of detail, skin weights | 35 s |
| `paint` | `paint.py` | the three textures | 73 s |
| `clips` | `clips.py` | 14 movements, 30 bones | 20 s |
| `fbx` | `export.py verify.py` | `Hare/out/Hare.fbx`, read back and compared | 12 s |

| Raven, step | Programs | Makes | Time |
| --- | --- | --- | --- |
| `paint` | `paint.py` | the three textures, feather by feather | 2.6 min |
| `model` | `model.py` | four levels of detail with skin weights | 9 s |
| `clips` | `clips.py` | 18 movements, 43 bones | 27 s |
| `fbx` | `export.py verify.py` | `Raven/out/Raven.fbx`, read back and compared | 71 s |

The times were measured while other work was running on the same PC. `make.log` keeps what every program said.

## Change something

| What | Where | Then |
| --- | --- | --- |
| Hare: a little lighter, darker or browner as a whole | `HareImport.cs`, `_BaseColor` | menu |
| Hare: colours and pattern, white belly, black tips of the ears, eye | `Hare/paint.py` from "colours" on | `only paint`, `install`, menu |
| Hare: body | `Hare/shape.py`, a distance field in centimetres. Only the left half is described | everything |
| Hare: gaits and hooks | `Hare/clips.py`: `run`, `bound`, `hop`, `Hook`. After it `python clips.py check`: how far a standing foot slides, whether it falls freely, whether anything goes through the ground | `from clips` |
| Hare: sit, feed, sit up, thump, lie | `Hare/clips.py`: `sit feed rise alert sink thump lie` | `from clips` |
| Raven: gloss and sheen of the plumage | `RavenImport.cs`: `_BaseColor`, `_Smoothness`; the painting: `MET`, `MATTE` and the sheens at the top of `Raven/paint.py` | menu, or `only paint`, `install`, menu |
| Raven: body, head, bill, legs | `Raven/body.py`, `parts.py` | everything |
| Raven: feathers of wings and tail | `Raven/wing.py`; loose feathers of the outline: `cards.py` | everything |
| Raven: how the wing shuts | `Raven/fold.py`. `python tuck.py` says what pokes through the shoulder feathers | everything |
| Raven: movements | `Raven/clips.py`. After it `python clips.py seams`: do the clips still meet; `python landing.py`: feet, tail and wing tips over the ground while landing | `from clips` |
| When they notice somebody, how far they flee, how many there are | `Assets/Scripts/World/CampaignHare.cs`, `CampaignRaven.cs` | nothing |

## Numbers that the game knows by heart

The game moves the animals over the ground, the clips only move the legs. If the two do not fit, the feet slide.

- Hare: `python clips.py bend` prints the length and speed of the three gaits and the way of a hook, ready to be put into `CampaignHare.cs` (`HopLong` to `RunFast`, table `bend`, `HookTime`). Do that after every change of a gait or a hook. The names and the number of frames of the clips stand in the table at the top of `HareImport.cs`.
- Raven: `CampaignRaven.cs` has the seconds of the take-off until the feet leave (`Lift`), of the landing until they stand (`Touch`) and until the wings are shut (`Folded`), and the height of the body above the pivot (`Hang`). In the air the body hangs 17 cm above the pivot.
- Both FBX files: 1 unit is 1 m, they look along +Z, the pivot is on the ground. In the scripts it is centimetres, x to the animal's left, y forward, z up.

## What was tried, and what was not

Both animals were built from nothing in an empty folder on 26 December 2026, the hare in 5.5 minutes, the raven in 4.4, and compared with the files in the game:

- Hare: shape equal to a millionth, all rotations of all movements identical, same number of triangles (9592, 3798, 892). The texture layout came out packed differently than in the game. So model and textures of one build belong together: never take only one of them. `install` copies all four.
- Raven: the model is equal number for number. The textures differ slightly (base colour on average by half a step of 255, single pixels by up to 24, normal map more on single pixels), because the plumage in the game was laid out on an earlier state of the body.
- `look` was run for both. One picture of each was looked at, standing, and shows the animal as it is in the game.

Not tried: `install` and the import menu in Unity with these fresh files, and any other computer or version of Blender. After an import look at the animal in the game before you commit.
