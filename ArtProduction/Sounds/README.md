# The sounds of Debt Hunt

The programs in this folder make every sound and all the music of the campaign. They compute them from formulas and chance. Only the steps, the digging, the birds, the fire and one forest bed also contain CC0 recordings, listed below.

## Run it

You need 64-bit Windows, Python 3.12 (made with 3.12.10) and two packages: `pip install numpy==2.4.4 scipy==1.17.1`. With other versions a clip can come out slightly different.

```
python make.py --list            every cue, its clips, and the program that makes them
python make.py bell              one cue
python make.py bell_2 "step_*"   single clips, or a pattern
python make.py --all             everything, about 10 minutes
python make.py bell --install    makes the cue and puts it into the project
```

New clips go to `out/`, so you can listen first. Only `--install` touches the project.

`bin/kern.dll` holds the inner loops, compiled from `kern.c` for processors with AVX2 (almost every PC since 2015). After a change in `kern.c` run `python build.py`, which needs the C++ tools of Visual Studio. It also has commands for macOS and Linux, but nobody has tried them.

## Which file makes what

| File | Makes |
| --- | --- |
| `wolf.py` | the werewolf: howl, roar, growl, snarl, breath, sniffing, sleep, paws, death |
| `human.py` | pain, breath, the growl after a bite, radio, whispers, ravens |
| `machines.py` | generator, engine, saw, cart, horns, electricity, spear, defibrillator, flare, fuel, lamp |
| `foley.py` | doors, the door of the collector's truck, ladder, crates, coins, axe, paper, picking things up, repairs |
| `mechanics.py` | traps, safe, bell, tins on a wire, whistle, jammed saw, choking generator, radio voice, jobs, the circling wolf |
| `nature.py` | fire, rain, thunder, wind, forest beds, branches, birds, distant calls, heartbeat, the player's steps |
| `places.py` | what hands do at the small places in the forest (search, dig, winch, crowbar, cans, cable), what falls out, the workbench at night, relics, the slip of goals, the hare |
| `toil.py` | the work at the bench (two loops whose pitch the game bends), heavy things, the wire, the surge, the bitten line, the door, waking by rangers or at noon |
| `bench.py` | repairs by hand: every tool and part, and the loops of welding, soldering, rubbing, tuning and drilling (`mend_*`) |
| `finish.py` | not a source: evens out finished clips that stood apart from their group or began late; run it last |
| `music.py` | menu, dread, chase, siege, last hunt, stingers, endings, quiet pieces |
| `ui.py` | clicks and pages of the interface |
| `archive.py` | the files with old names in `Assets/Audio/Music`, `SFX` and `Field`, for the scenes in `Scenes/Archive` and for `Prefabs/Werewolf.prefab` |
| `dsp.py`, `kern.c` | the shared tools: noise, filters, voices, strings, rooms, loudness, saving |
| `make.py`, `kit.py`, `build.py` | the commands |

## Change a sound

Every file ends with a `TABLE`. A line like `many('bell', bell, (1, 2, 3), -12.5)` means: the function `bell` makes the clips 1 to 3, each as loud as -12.5 LUFS. A short sound is measured at its loudest 200 ms, a loop or a piece of music as a whole. Peaks stay below -1 dB by themselves.

`rng(...)` starts the chance of a clip. Another number gives another take of the same sound, the same number always gives the same clip. `chase` and `chase_near` play on top of each other, so they must keep the same length. The voices speak no language: `WORDS` in `human.py` lists the real words that their syllables must not form.

`make.py` writes `CHECK` under a clip when a loop clicks at its seam, a peak is too high or an end is cut. The three chase loops always get one: they begin on a drum.

## Recordings

They have to lie in `Assets/Audio/Field` of the project: `Grass0-5`, `Stone0-5`, `Gravel0-5` (steps), `Bird1, 2, 4, 6-10`, `Canopy`, `Hearth`. Authors and links are in `Docs/Art/EnvironmentalAudio.md`. The programs find the project two folders above this one. If you move the folder, set the environment variable `DEBT_HUNT` to the project.

## From a clip to the game

The code asks for a cue by name, `CampaignKit.Clip("bell")`, and gets one of its clips by chance. It looks only into `Assets/Campaign/Resources/CampaignKit.asset`. `cues.json` is the same list with file names instead of references, and `kit.py` compares the two.

- **Changed clip:** `make.py bell --install` is all. The name and the `.meta` stay, so every reference stays.
- **New clip of a cue:** add its number in the `TABLE`, `(1, 2, 3, 4)`. If `make.py` then stops with an `IndexError`, the function keeps settings for each number and needs one more there too. Run `make.py bell_4 --install`, add the file to `cues.json`, save and close Unity, run `kit.py --write`. You can also drag the clip into the list of `CampaignKit` in the Inspector, then add it to `cues.json` so that both stay the same.
- **New cue:** the same with a new name. Then call it in the code.

## Good to know

- About half of the clips come out byte for byte as they are in the game. The others differ by 1 step of 32768, a few by up to 64 (`door_2`). They were saved before a last change in how `dsp.py` centres a short clip: a slow offset, not another sound.
- A cue may use the clips of another one. `truck_idle` is `engine`, and `boss_step_near` are the clips of `step_dirt`. They stand only in `cues.json`.
- The sounds were judged by measurements and pictures, not by ear. Trust your ears more than the numbers.
