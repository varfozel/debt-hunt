# People: four debtors, their first person arms, the collector

Bodies, clothes, hair, textures, skeleton and movements of the people in Debt Hunt are calculated by the scripts in this folder. The finished files lie in `Assets/Art/Production/People`; you need this folder only to change them. Everything is own work or CC0, see `SOURCES.txt`.

The people are called `d1` `d2` `d3` `d4` (Debtor_1 to Debtor_4) and `col` (Collector).

## What you need

- Windows, Python 3.12 with `numpy scipy opencv-python Pillow`, Blender 5.2, Git for Windows (its bash runs the scripts)
- Visual C++ Build Tools 2022, once: `lib/b.bat`, `clips/b.bat` and `clips/b_rag.bat` build three small libraries (`geo.dll`, `view.dll`, `rag.dll`). Git and the Build Tools are expected in their usual folders on `C:`
- For step 1 only: the free Blender add-on MPFB 2.0.18 (https://github.com/makehumancommunity/mpfb2)

The scripts use fixed folders:

| Folder | What has to be there |
|---|---|
| `E:/bratgame/people` | the contents of this folder |
| `E:/bratgame/env.sh` | two lines: `export PY=/e/.../python.exe` and `export BLENDER=/e/.../blender.exe` |
| `E:/bratgame/debt-hunt` | the Unity project (only the pictures of `view.py` read the light settings from it) |
| `E:/library/makehuman_cc0/mpfb2/mpfb2-2.0.18` | the source archive of MPFB, unpacked |
| `E:/library/polyhaven/textures/<id>/textures/` | 2k JPG maps of the Poly Haven fabrics (`<id>_diff_2k.jpg`, `_nor_gl_2k.jpg`, `_arm_2k.jpg` or `_rough_2k.jpg`) |
| `E:/library/ambientcg/materials/<id>/` | 2K-JPG set of the ambientCG fabric (`Fabric068_2K-JPG_Color.jpg`, ...) |

The fabrics and their links are in `SOURCES.txt`. If your folders are called differently, run `python setpaths.py D:/work D:/library` once here: it writes the new names into all scripts (the first replaces `E:/bratgame`, the second `E:/library`).

## What makes what

| Step | Script | Result |
|---|---|---|
| 1 body | `mh_export.py` (Blender); height, build, age and face of everybody: `chars.py` | `data/<id>_mh.npz` |
| 2 skeleton | `rig/make_rig.py`; described in `rig/READY.md` | `rig/skeleton.json` |
| 3 clothes | `outfit.py`: cuts the pieces (`lib/panels.py`, `boots.py`, `hats.py`, `bags.py`) and drapes them with the cloth solver `lib/geo.cpp` | `data/<id>_<piece>.npz` |
| 4 model and textures | `make.py`: three levels of detail, weights, two atlases. Colours and fabrics: `looks.py`; faces: `faces.py`; hands: `handpaint.py`; hair: `person.py` | `data/<id>_game.npz`, `tex/` |
| 5 export | `deliver.py` | FBX and textures in `E:/bratgame/work/people/Assets/Art/Production/People/Source` |
| 6 movements | `clips/make.py` (walking, numbers in `styles.py`), `clips/batch.py` (everything else), `clips/deliver.sh` | `<Name>_clips.fbx`, `clips.json` in `E:/bratgame/deliver/people/clips` |

## One person from the beginning (bash)

```
source /e/bratgame/people/pre.sh
"$BLENDER" -b --python mh_export.py -- d4        # 1, with MPFB switched on in Blender
"$PY" rig/make_rig.py                            # 2, always for all people
"$PY" outfit.py d4                               # 3
"$PY" make.py d4;  "$PY" make.py d4 arms         # 4, body and first person arms
"$PY" view.py d4 look/d4.jpg res=560x700 view=day,20,2,0,0,.95,4.6     # a picture without Unity
"$PY" deliver.py d4 d4_arms                      # 5
"$PY" clips/make.py gaits d4; "$PY" clips/batch.py body d4; bash clips/deliver.sh d4     # 6, for the collector: batch.py boss col
"$PY" deliver.py d4                              # copies the new movements as well
```

Other colour, other fabric: change it in `looks.py`, then `make.py d2 only=jacket` and `deliver.py d2`. The jacket of Debtor_1 in the game was painted before a correction in `lib/paint.py`; painted again it comes out a little smoother, so keep his three `Debtor_1_Body_*` files if you like it as it is. A changed person keeps the bone names, so the movements still fit; after a change in `chars.py` steps 1 to 6 have to run again, because the clips carry the bone lengths. What every movement is for, when it plays and how fast: `clips/STATES.md`.

## Into the game

Copy the files from `work/people/Assets` over the project and leave the `.meta` files that are there. Then in Unity: Debt Hunt > Campaign > Import the people (in batch mode `-executeMethod DebtHunt.EditorTools.PeopleImport.Run`). It sets every import option, builds materials, controllers and the prefabs `Debtor_1..4`, `Arms_1..4`, `Collector`, and stops with a plain sentence if a bone, a movement or a texture is missing. The code is `Assets/Editor/Campaign/PeopleImport.cs`.
