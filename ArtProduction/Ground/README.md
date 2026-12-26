# Ground, needles and sky of Debt Hunt

The programs in this folder make the surfaces of the ground, the needle cards of the trees and three small pictures. Grass blades, sky, clouds, moon, mist and flames have no pictures: shaders calculate them, and one asset holds their colours (last section).

## Run it

You need Python 3.12 and three packages: `pip install numpy==2.4.4 pillow==11.3.0 scipy==1.17.1`.

```
python make.py --list             every picture, the program that makes it, its folder
python make.py Meadow             one picture, into out/
python make.py Meadow --install   the same, and copies it into Assets
python make.py --all              everything, about six minutes
```

Look at `out/` first. `--install` overwrites the picture in `Assets`. Its name and its `.meta` stay, so every material keeps it.

## Photographs

Six pictures start from CC0 photographs, which are not in the project. Download them in 2K as JPG or PNG and put the files of each into `library/<name>/`, for example `library/sparse_grass/`. If they lie somewhere else, add `--library FOLDER`.

| Picture | Source | Files |
| --- | --- | --- |
| `ForestFloor` | [forest_leaves_04](https://polyhaven.com/a/forest_leaves_04) | `diff`, `nor_gl`, `arm`, `disp` |
| `Meadow` | [sparse_grass](https://polyhaven.com/a/sparse_grass) | the same four |
| `SwampMud` | [brown_mud_03](https://polyhaven.com/a/brown_mud_03) | `diff`, `nor_gl`, `disp` |
| `StoneDetail` | [rock_boulder_dry](https://polyhaven.com/a/rock_boulder_dry) | `diff`, `nor_gl` |
| `Moss` | [Ground068](https://ambientcg.com/view?id=Ground068) | the whole 2K-JPG archive |
| `MossyStone` | [Ground086](https://ambientcg.com/view?id=Ground086) | the whole 2K-JPG archive |

## Change something

`Canopy` stands for `Assets/Art/VisualPrototype/Canopy`.

| What | Where |
| --- | --- |
| Ground | `surfaces.py`, table `SURFACES`: another source, mean colour, saturation, contrast |
| Road | `surfaces.py`, `TRAIL` for the colour; `trail.py` for stones, leaves and puddles, then delete `out/trail` |
| Size of a tile | `Canopy/ForestFloor.terrainlayer` and its three neighbours, then the menu `Debt Hunt > Campaign > Picture: apply` |
| Moss, meadow, wheel tracks, standing water | `Canopy/ForestTerrain.mat` |
| Needles | `needles.py`, table `KINDS`: seed, colour, length and distance of the needles. Then `python copies.py`, which draws every small copy of the two cards on its own, and the menu `Debt Hunt > Campaign > Import the needles` |
| Limbs and hanging sprays of the near trees | `trees.py`, needs Blender 5: `blender -b --python trees.py -- OUT Fir0.fbx ...` reads the models of `Canopy` as they were before December 26, 2026 (commit `b490a93`) and writes them with round, bent limbs. The far versions stay as they are |
| Bark | the pictures `Assets/Art/Textures/PH_TreeBark_*`; colour and relief in `Canopy/Cambium.mat` |
| Grass | colour, density and height in `CampaignLook.asset`; shape of the blades around houses in `ForestYard.cs`, `Clump` |

Keep the names and the order of the four layers `ForestFloor`, `TrailDirt`, `SwampMud`, `MossyStone`. The world is painted by their order, and a step sounds like the word in the name.

## Light, sky and weather

Open `Assets/Campaign/Look/Resources/CampaignLook.asset` while the game runs. You see every change at once, and it stays after you stop.

Ten blocks have the same settings: `dawn`, `day`, `golden` (evening sun), `blue` (after sunset), `night`, `fullMoon`, `stormDay`, `stormNight`, `mistDay`, `mistNight`. The game blends between them.

| Setting | Effect |
| --- | --- |
| `light`, `power` | colour and strength of sun or moon |
| `sky`, `equator`, `ground` | light from above, from the sides, from below. They decide how dark a shadow is |
| `mirror` | strength of reflections |
| `fog`, `density` | .005 is a clear day, .026 a normal night, .055 lets you see about 30 m |
| `zenith`, `horizon`, `haze` | colours of the sky, and how high the fog climbs in it |
| `cloud`, `shade`, `cover` | bright and dark side of the clouds, share of the sky they cover |
| `glow`, `tight`, `band`, `bandHeight` | light around the sun, burning strip above the horizon |
| `moon`, `moonSize`, `phase`, `stars` | the night sky |
| `exposure`, `contrast`, `saturation` | the whole picture. One step of `exposure` is twice the light |

The settings below the blocks count at every hour:

| Setting | Effect |
| --- | --- |
| `fogWorld`, `towerFog`, `lightning`, `rain`, `splashes`, `mistCards`, `mistCard` | weather |
| `meadow`, `meadowHeight` | grass around houses, read when a campaign starts |
| `indoorSky`, `hearth`, `roomEye` | cabin: daylight from the windows, lamp light that the boards give back, how far the eye opens inside |
| `dazzle`, `vignette`, `bloom`, `bloomFrom`, `bloomSpread`, `grain` | eye and lens |
| `needles`, `grass` | tints, 1 is the colour of the picture. Values above 1 are allowed |
| `through`, `crownShade`, `mossDark` | light through leaves, dark side of distant trees, how much painted moss is darkened |

The tone curve is in `Assets/Settings/ForestPicture.asset`.
