# Werewolf

Body, coat, eyes, textures, skeleton, 23 movements and shaders of the wolf are calculated by the scripts in this folder. The finished files lie in `Assets/Art/Werewolf`; you need this folder only to change them. Everything is own work: no scans, photographs, motion capture or bought models went into it.

## What you need

- Windows, Python 3.12 with `numpy scipy opencv-python Pillow`, Blender 5.2, Git for Windows (its bash runs the scripts), Visual C++ Build Tools 2022
- The three paths at the top of `final/env.sh` have to point to your Python and your Blender
- About 3 GB of disk. The scripts use four threads; `T=8 bash final/rebuild.sh` uses eight

## What makes what

| Step | Command (bash) | Result | Time |
|---|---|---|---|
| 1 sculpt | `bash apex/make.sh` | form and fine detail, 5 million triangles, only for the bake | 6 to 11 min |
| 2 game model | `bash final/start.sh` | mesh with eyelids and eyes, bake, skeleton, strand textures | 10 to 12 min |
| 3 coat | `bash final/rebuild.sh` | layers, guard hair, skin weights, face shapes, textures in `final/tex` | 18 to 36 min |
| 4 movements | `bash final/clips.sh` | `final/clips/*.npz` and a check of every clip | 1 to 2 min |
| 5 model file | `bash final/fbx.sh` | four detail levels and `final/out/DH_Werewolf.fbx`, read back and compared | 1 to 6 min |
| 6 into Unity | `bash final/to_unity.sh ../../Assets`, then the menu Debt Hunt > Wolf > Build prefab | files in `Assets/Art/Werewolf`; names and `.meta` files stay | 1 min |

The first time run 1, 2, 3, 4, then `python shade.py` in `final` (it needs the poses), 5, 6. Later start at the step that the table below names. Keep `apex/game1.npz`: it holds the texture layout that all textures are made for. The times were measured while other work was running on the same PC.

Step 3 lays the coat out on its textures anew every time. Model and textures of one run therefore belong together: always take everything over with step 6, never a single file.

## Change something

| What | Where | Then |
|---|---|---|
| Colour, gloss, edge light, contrast of the coat | material `M_Wolf_FurCore`, then the menu Debt Hunt > Wolf > Give the coat of FurCore to fringe and guard hair | nothing |
| Skin, lips, gums | material `M_Wolf_Body`; the painting itself: `final/bodymaps.py`, `final/headmaps.py` | 3, 6 |
| Glow of the eyes, near and far | material `M_Wolf_Eye`, `M_Wolf_EyeGlow` | nothing |
| Starting values of all materials | `final/mini.py`: `FUR`, `SKIN`, `EYE` | 6 as `to_unity.sh ../../Assets values`; this overwrites what was tuned by hand in the materials |
| Length, thickness and direction of the coat | `final/coat.py`; mane, tail, elbows: `final/locks.py`, function `spec` | 3, 5, 6 |
| Form of body and head | `final/shape.py`, `final/form.py`; head: `final/head2.py` | 2, 3, 5, 6 |
| Walk, prowl, run, retreat | `final/an_gait.py` | 4, 5, 6 |
| All other movements | `final/an_acts.py`, `an_acts2.py`, `an_acts3.py`, `an_acts4.py`; one clip alone: `python an_acts.py Howl` | 5, 6 |
| When a clip plays, how fast, when it hits | `final/clips/STATES.md` explains it; the code is `Assets/Editor/WolfImport.cs` | Build prefab |
| Skeleton | `final/rigdef.py`. All weights and clips depend on it | 3, 4, 5, 6 |

`final/rig/DH_Werewolf_rig.blend` holds the skeleton with a light body, to try poses in Blender.

## Look at it without Unity

Run in `final`. The pictures land in `look/`; they use the shaders of the game. `MINI_CPU=1` in front draws on the processor instead of the graphics card.

```
source env.sh
"$PY" hours.py light.json light.jpg "day, storm, flashlight, full moon"
"$PY" view.py clips/Run.npz run.jpg "Run" views=side,front frames=8
"$PY" icon.py portrait.png 2048
```

## What was tried, and what was not

Tried on 26 December 2026 in a copy that held nothing but this folder:

- All six steps in the order of the table, in one go and with nothing done by hand in between. 63 minutes with four threads, no errors. Other work was running on the same PC, mostly in step 3.
- After that run two scripts changed: `mouthmaps.py` (quieter shine of lips and gums) and `shapes.py` (eyelids that close). Their part of the guide ran again in the same copy: the end of step 3 from `shapes.py` on, then 5 and 6.
- The wolf from that copy was compared with the one in the game, in numbers and by eye in the test renderer. It is the same animal with the same coat; single hairs lie differently.
- The whole wolf of that copy was looked at beside the one in the game, small, with `view.py`: standing from four sides and one moment of the run. Same outline, same coat.
- After that `view.py` got one more line, so that the far glow of the eyes moves with the head in these pictures. It only draws, it makes nothing for the game.
- `to_unity.sh` wrote its 57 files into an empty folder and not into this project. Every one has a counterpart of the same name here, and the `.meta` files are equal. That copy was never opened in Unity. The wolf in the game came from the same scripts and was looked at there.

Why the two are not equal: the short hair in the fine detail is thrown at random, and the order depends on the number of points of the sculpt. The wolf in the game was baked half an hour before the last change of `apex/wide.py`, so his sculpt has two points less. From there on every hair falls elsewhere: 23 % of the values in the normal map of the body differ by more than 6 of 255, the strength is the same. Points of the body are up to 2.7 mm off. Two runs of this folder gave the same model and the same textures.

## Good to know

- The coat is drawn twice: closed core, then soft fringe. That is why the FBX holds these triangles twice.
- `an_check.py` leaves remarks on `Death`, `Run`, `TurnRight90`, `WakeUp` and sometimes `Sleep`. Claws or a lying arm go up to 4 cm into flat ground, one joint turns 2 to 3 degrees past its limit.
- `blinkcheck.py` measures whether the closed eyelids (`BS_Blink_L`, `BS_Blink_R`) hide the eye, at rest and in every clip. The clips themselves close the eyes with the bones `LidUp_L/R` and `LidLow_L/R`.
- `skins.py` paints the two other coats, Timber and Albino, from the finished textures: after steps 3 and 5, about a minute.
- The first run of a new shader version in the Unity editor can show the wolf wrongly coloured in a single picture. The next one is right.
