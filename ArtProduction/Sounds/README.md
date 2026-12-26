# The sounds of Debt Hunt

The programs in this folder compute every sound and all the music of the campaign. A few clips also contain CC0 recordings, listed below. There are no samples and no plug-ins.

## Run it

You need 64-bit Windows, Python 3.12 (made with 3.12.10) and two packages: `pip install numpy==2.4.4 scipy==1.17.1`.

```
python make.py --list            every cue, its clips, and the program that makes them
python make.py bell              one cue
python make.py bell_2 "step_*"   single clips, or a pattern
python make.py --all             everything, @ALL@
python make.py bell --install    makes the cue and puts it into the project
```

New clips go to `out/`, so you can listen first. Only `--install` touches the project.

`bin/kern.dll` holds the inner loops, compiled from `kern.c` for processors with AVX2 (any since about 2015). After a change in `kern.c` run `python build.py`, which needs the C++ tools of Visual Studio. It also has commands for macOS and Linux, but nobody has tried them.

## Which file makes what

| File | Makes |
| --- | --- |
| `wolf.py` | the werewolf: howl, roar, growl, snarl, breath, sniffing, sleep, paws, death |
| `human.py` | pain, breath, the growl after a bite, radio, whispers, ravens |
| `machines.py` | generator, engine, saw, cart, horns, electricity, spear, defibrillator, flare, fuel, lamp |
| `foley.py` | doors, ladder, crates, coins, axe, paper, picking things up, repairs |
| `mechanics.py` | traps, safe, bell, tins on a wire, whistle, jammed saw, choking generator, radio voice, jobs, the circling wolf |
| `nature.py` | fire, rain, thunder, wind, forest beds, branches, birds, heartbeat, all steps |
| `music.py` | menu, dread, chase, siege, last hunt, stingers, endings, quiet pieces |
| `ui.py` | clicks and pages of the interface |
| `archive.py` | the files with old names in `Assets/Audio/Music`, `SFX` and `Field`, for the scenes in `Scenes/Archive` and for `Prefabs/Werewolf.prefab` |
| `dsp.py`, `kern.c` | the shared tools: noise, filters, voices, strings, rooms, loudness, saving |
| `make.py`, `kit.py`, `build.py` | the commands |

## Change a sound

Every file ends with a `TABLE`: name of the clip, function that makes it, loudness. The loudness is in LUFS, for the loudest 200 ms of a single sound and for the whole of a loop or a piece of music. Peaks stay below -1 dB by themselves.

`rng(5001)` starts the chance of a clip. Another number gives another take of the same sound, the same number always gives the same clip. `chase` and `chase_near` play on top of each other, so they must keep the same length.

`make.py` writes `CHECK` under a clip when a loop clicks at its seam, a peak is too high or an end is cut. The three chase loops always get one: they begin on a drum.

## Recordings

They have to lie in `Assets/Audio/Field` of the project: `Grass0-5`, `Stone0-5`, `Gravel0-5` (steps), `Bird1, 2, 4, 6-10`, `Canopy`, `Hearth`. Authors and links are in `Docs/Art/EnvironmentalAudio.md`. The programs find the project two folders above this one. If you move the folder, set the environment variable `DEBT_HUNT` to the project.

## From a clip to the game

The code asks for a cue by name, `CampaignKit.Clip("bell")`, and gets one of its clips by chance. It looks only into `Assets/Campaign/Resources/CampaignKit.asset`. `cues.json` is the same list with file names instead of references, and `kit.py` compares the two.

- **Changed clip:** `make.py bell --install` is all. The name and the `.meta` stay, so every reference stays.
- **New clip of a cue:** add its number to the `TABLE`, run `make.py bell_4 --install`, add the file to `cues.json`, save and close Unity, run `python kit.py --write`. You can also drag the clip into the list of `CampaignKit` in the Inspector, then add it to `cues.json` so that both stay the same.
- **New cue:** the same with a new name. Then call it in the code.

## Good to know

- @SAME@
- The sounds were judged by measurements and pictures, not by ear. Trust your ears more than the numbers.
