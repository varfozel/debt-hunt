# People: four debtors, their first person arms, the collector

Bodies, clothes, hair, textures, skeleton and movements of the people in Debt Hunt are calculated by the scripts in this folder. The finished files lie in `Assets/Art/Production/People`; you need this folder only to change them. Everything is own work or CC0, see `SOURCES.txt`.

The people are called `d1` `d2` `d3` `d4` (Debtor_1 to Debtor_4) and `col` (Collector).

## What you need

- Windows, Python 3.12 with `numpy scipy opencv-python Pillow`, Blender 5.2, Git for Windows (its bash runs the scripts)
- Visual C++ Build Tools 2022, once: `lib/b.bat`, `clips/b.bat` and `clips/b_rag.bat` build three small libraries (`geo.dll`, `view.dll`, `rag.dll`). Git and the Build Tools are expected in their usual folders on `C:`
- For step 1 only: the free Blender extension MPFB 2.0.18 (https://github.com/makehumancommunity/mpfb2). The script switches it on by itself. If you do not want it in your own Blender, install it into a folder of its own and set `BLENDER_USER_RESOURCES` to that folder before step 1
- About 5 GB of disk for everybody's intermediate results (`data`). No graphics card is needed, the steps use at most four threads

The scripts use fixed folders:

| Folder | What has to be there |
|---|---|
| `<work>/people` | the contents of this folder |
| `<work>/env.sh` | two lines: `export PY=/e/.../python.exe` and `export BLENDER=/e/.../blender.exe` |
| `<project>` | the Unity project (only the pictures of `view.py` read the light settings from it) |
| `<library>/makehuman_cc0/mpfb2/mpfb2-2.0.18` | the source archive of MPFB, unpacked |
| `<library>/polyhaven/textures/<id>/textures/` | 2k JPG maps of the Poly Haven fabrics (`<id>_diff_2k.jpg`, `_nor_gl_2k.jpg`, `_arm_2k.jpg` or `_rough_2k.jpg`) |
| `<library>/ambientcg/materials/<id>/` | 2K-JPG set of the ambientCG fabric (`Fabric068_2K-JPG_Color.jpg`, ...) |

The fabrics and their links are in `SOURCES.txt`. If your folders are called differently, run `python setpaths.py D:/work D:/library` once here: it writes the new names into all scripts (the first replaces `<work>`, the second `<library>`).

## What makes what

| Step | Script | Result |
|---|---|---|
| 1 body | `mh_export.py` (Blender); height, build, age and face of everybody: `chars.py` | `data/<id>_mh.npz` |
| 2 skeleton | `rig/make_rig.py`; described in `rig/READY.md` | `rig/skeleton.json` |
| 3 clothes | `outfit.py`: cuts the pieces (`lib/panels.py`, `boots.py`, `hats.py`, `bags.py`) and drapes them with the cloth solver `lib/geo.cpp` | `data/<id>_<piece>.npz` |
| 4 model and textures | `make.py`: three levels of detail, weights, two atlases. Colours and fabrics: `looks.py`; faces: `faces.py`; hands: `handpaint.py`; hair: `person.py`. At its end it calls `trim.py`, which turns the sweater in the neckline outward and takes its hidden sleeves away | `data/<id>_game.npz`, `tex/` |
| 4a first person hands | `make.py ID arms`, which calls `glove.py` (leather glove, common builder), `gloveuv.py` and `handkinds.py` (wool, bare skin). `SS=2` in front paints them supersampled, as in the game | `data/<id>_arms.npz`, `tex/<id>_arms_*.png` |
| 4b eyelids | `blink.py`: the way of every lid until it is shut on the eyeball | `data/<id>_blink.npz`, which `fbx.py` writes as the shape `Blink` |
| 5 movements | `clips/make.py` (walking, numbers in `styles.py`), `clips/batch.py` (everything else), `clips/deliver.sh`, which first closes the hands of the run to fists (`fistrun.py`), then writes the files and reads them back | `<Name>_clips.fbx`, `clips.json` in `<work>/deliver/people/clips` |
| 6 repairs | `repairs.py`: places where cloth came through cloth. It needs the movements, because it looks in their poses. It calls `neck.py` and `hide.py` for d2, `hat3.py` for d3, `hide.py` for d4 with the numbers used for the game; d1 and the collector need none | `data/<id>_game.npz` |
| 7 export | `deliver.py`; the file itself is written by `fbx.py`, which leaves out the strip of lining inside coat hems. At its end it calls `occl.py`: the shade of the clothes over 22 poses of the movements instead of the one with the arms spread, matt cloth round the armpits | FBX and textures in `<work>/work/people/Assets/Art/Production/People/Source` |

## One person from the beginning (bash)

Once, in this order:

```
source <work>/people/pre.sh
cmd //c 'lib\b.bat'; cmd //c 'clips\b.bat'; cmd //c 'clips\b_rag.bat'      # the three libraries
"$BLENDER" -b --python mh_export.py              # 1, the bodies of all five: step 2 needs them all
"$PY" rig/make_rig.py                            # 2, always for all people
```

Then for the person, here `d4`:

```
"$PY" outfit.py d4                               # 3
"$PY" make.py d4;  SS=2 "$PY" make.py d4 arms    # 4, body and first person arms
"$PY" blink.py d4                                # 4b, eyelids
"$PY" clips/make.py gaits d4; "$PY" clips/batch.py body d4; bash clips/deliver.sh d4     # 5, for the collector: batch.py boss col
"$PY" repairs.py d4                              # 6
"$PY" deliver.py d4 d4_arms                      # 7
"$PY" view.py d4 look/d4.jpg res=560x700 view=day,20,2,0,0,.95,4.6     # a picture without Unity
```

Other colour, other fabric: change it in `looks.py`, then `make.py d2 only=jacket`, `repairs.py d2` and `deliver.py d2`: every run of `make.py` writes the model anew, so the repairs come after it each time. The jacket of Debtor_1 in the game was painted before a correction in `lib/paint.py`; painted again it comes out a little smoother, so keep his three `Debtor_1_Body_*` files if you like it as it is. A changed person keeps the bone names, so the movements still fit; after a change in `chars.py` steps 1 to 7 have to run again, because the clips carry the bone lengths. What every movement is for, when it plays and how fast: `clips/STATES.md`.

## Into the game

Copy the files from `work/people/Assets` over the project and leave the `.meta` files that are there. Then in Unity: Debt Hunt > Campaign > Import the people (in batch mode `-executeMethod DebtHunt.EditorTools.PeopleImport.Run`). It sets every import option, builds materials, controllers and the prefabs `Debtor_1..4`, `Arms_1..4`, `Collector`, and stops with a plain sentence if a bone, a movement or a texture is missing. The code is `Assets/Editor/Campaign/PeopleImport.cs`.

## Checks

| Check | How |
|---|---|
| Is every script in this folder? | `"$PY" packcheck.py <work>/people` |
| Do bones, weights, sheets and eyelids arrive in Unity? | `check/PartsProof.cs`, method `DebtHunt.EditorTools.PartsProof.Run` |
| Does every movement play and end as it should? | `check/PeopleProof.cs`, method `DebtHunt.EditorTools.PeopleProof.Test` |
| How do they look with the light of the game? | `check/PeopleLook.cs`, method `DebtHunt.EditorTools.PeopleLook.Run -shots check/shots.txt`; every line of the list is one picture, the format is explained at the top of the script |

The three C# files are for the editor only. Copy them into `Assets/Editor/Lab` of a second copy of the project, never into the game itself, and start Unity with `-batchmode -projectPath ... -executeMethod ...`. They write their findings into the log, lines with `[proof]` or `[look]`; `FAIL` marks a fault.
