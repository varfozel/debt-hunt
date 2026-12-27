# Werewolf: which clip belongs to which state

21 clips and 2 for the stalking state (BackOff, Stare), 30 fps. All are IN PLACE (the hip has no travel, the game moves the root), face forward, feet at height 0.
Measured on the clip files: lengths, foot speeds, contact and step times, reach. Calculated from the game code, not yet tried in Unity: fades, offsets, thresholds, playback speeds.

## Import
- Apply Root Motion: OFF. Bake Into Pose for rotation, Y and XZ: ON.
- Loop Time: ON for clips marked loop. Loop Pose: OFF (the loops already close; the exporter adds the closing frame).
- Do not let Unity re-sample or compress with a rotation error above 0.1 deg, or planted paws start to swim.

## Parameters
| name | type | set by the game |
|---|---|---|
| Speed | float, m/s | every frame, smoothed (about 0.12 s behind) |
| IsChasing | bool | Chase and RetreatAfterHit |
| IsStunned | bool | Stunned |
| IsDead | bool | dead |
| AttackTrigger | trigger | 0.26 s BEFORE the hit is dealt; also at every blow on a door (Mood 4) |
| Mood | int | 1 Alert, 2 Search, 3 Asleep, 4 Breaking, 5 Lured, 6 RetreatAfterHit, 7 Howling, 8 Stalking, 9 Stalking while moving backwards, else 0 |

Search, Breaking, Lured and Stalking are set while he is still WALKING. So the rule for moods 2, 4, 5, 8 is: Speed > 0.5 = locomotion, below = the clip of the mood.

## Clips
| clip | loop | length s | foot speed m/s | hit and sound times (s in the clip) |
|---|---|---|---|---|
| Idle | loop | 4.0 | 0 | |
| IdleSniff | loop | 5.0 | 0 | |
| Walk | loop | 2.533 | **1.8** | hind paws R 0, 1.267; L 0.667, 1.933 |
| Prowl | loop | 1.467 | **4.6** | hind paws R 0, 0.733; L 0.367, 1.1 |
| Run (all fours) | loop | 1.067 | **8.3** | hind R 0, 0.533; hind L 0.067, 0.6; hand L 0.267, 0.8; hand R 0.333, 0.867 |
| Retreat | loop | 2.667 | **5.5** | hind R 0, 0.667, 1.333, 2.0; L 0.3, 0.967, 1.667, 2.3; looks back 0.95 to 1.65 |
| Alert | loop | 2.5 | 0 | growl 0.55 to 0.9 |
| Search | loop | 4.0 | 0 | small steps L 1.4, R 3.33 |
| Howl | once | 5.0 | 0 | sound 0.8 to 4.2 |
| AttackSwipe | once | 0.9 | 0 | wind-up 0.167 to 0.26, **contact 0.30**, claws 1.84 m ahead, 0.8 m high |
| AttackLunge | once | 1.1 | 0 | leaves the ground 0.267, **contact 0.42**, claws 2.0 m ahead, 1.3 m high |
| HitReact | once | 0.467 | 0 | blow at 0 |
| StunnedLoop | loop | 2.4 | 0 | staggers L 0.467, R 1.133, L 1.7, R 2.267 |
| StunRecover | once | 0.9 | 0 | snarl 0.567 |
| DoorBash | loop | 1.6 | 0 | **contact 0.55**, claws rake 0.9 and 1.167, claws 1.56 m ahead, snout never beyond 1.51 |
| Death | once | 3.0 | 0 | body strikes the ground 1.36, head 1.50, then stays |
| Sleep | loop | 5.0 | 0 | two breaths per loop |
| WakeUp | once | 2.2 | 0 | paws under him 0.667 and 0.967, roar 1.56 |
| TurnLeft90, TurnRight90 | once | 0.7 | 0 | steps 0.333 and 0.6 |
| EatBait | loop | 2.5 | 0 | bites 0.3 and 1.8 |
| BackOff (see "Stalking") | loop | 2.0 | **-2.2** (backwards) | hind paws R 0, 1.0; L 0.49, 1.515; jaws snap 1.3 |
| Stare (see "Stalking") | loop | 8.0 | 0 | growl 6.15 to 6.9 |

Walk, Prowl and Run hold 2 strides per loop, Retreat 4; in all four the right hind paw lands at 0, so they stay in step when blended by normalised time.

## Locomotion: 1D blend tree on Speed
Never blend Prowl and Run over a wide range: one stalks on two legs, the other gallops on four. Use each clip twice or three times with its own playback speed, so that the mixed zones are short.

| threshold | clip | playback speed |
|---|---|---|
| 0 | Idle | 1 |
| 1.0 | Walk | 0.56 |
| 1.8 | Walk | 1.0 |
| 2.6 | Walk | 1.44 |
| 3.4 | Prowl | 0.74 |
| 4.6 | Prowl | 1.0 |
| 6.2 | Prowl | 1.35 |
| 7.2 | Run | 0.87 |
| 8.3 | Run | 1.0 |
| 9.6 | Run | 1.16 |

Playback speed = Speed / foot speed; otherwise the paws slide. Limits before it looks wrong: Walk 0.55 to 1.45, Prowl 0.75 to 1.35, Retreat 0.8 to 1.3, Run 0.85 to 1.16.
The campaign patrols at 5.0 and investigates at 5.4 (times 1.1 at full moon: 5.5 and 5.9), so both are Prowl. The chase is 8.3 (9.1 at full moon) = Run.

## States and transitions
Order of importance, highest first. "Fade" = fixed duration in seconds. No exit time unless it is named.

| from | to (clip) | condition | fade | notes |
|---|---|---|---|---|
| Any State | Death | IsDead | 0.08 | no way out except IsDead = false -> Locomotion, 0 s; never "to self" |
| Any State | StunnedLoop | IsStunned | 0.10 | not "to self" |
| StunnedLoop | StunRecover | not IsStunned | 0.08 | |
| StunRecover | Locomotion | exit time 0.85, or Speed > 1.5 | 0.15 / 0.20 | |
| Any State | DoorBash | AttackTrigger, Mood = 4 | 0.05 | offset 0.03 (see "Doors"); "to self" ON |
| Locomotion, Alert | AttackLunge | AttackTrigger, Speed > 4, Mood not 4 | 0.08 | offset 0.145 (0.16 s): contact then comes 0.26 s after the trigger and he is in the air while the root flies on |
| Locomotion, Alert | AttackSwipe | AttackTrigger, Speed <= 4, Mood not 4 | 0.05 | state speed 1.15: contact 0.26 s after the trigger. Both attacks may also start from Idle, IdleSniff, Search, EatBait, Howl, WakeUp and StunRecover, otherwise the trigger stays set and he bites later at nothing |
| attack | Retreat | Mood = 6, exit time 0.6 | 0.18 | |
| attack | Howl | Mood = 7, exit time 0.75 | 0.25 | offset 0.07 keeps the mouth with the sound |
| attack | Locomotion | exit time 0.85 | 0.15 | a miss |
| Locomotion | Retreat | Mood = 6, Speed > 0.5 | 0.20 | tree: Retreat at 5.5 (speed 1), Retreat at 7.0 (1.27), Run at 7.8 (0.94), Run at 8.3 |
| Retreat | Locomotion | Mood not 6 | 0.20 | |
| Locomotion | Alert | Mood = 1 | 0.10 | the state lasts only 0.65 to 0.85 s, the strongest part of the clip is at its start |
| Alert | Locomotion | Mood not 1 | 0.15 | into the chase |
| Locomotion | Howl | Mood = 7 | 0.25 | offset 0: the sound starts 0.8 s after the state |
| Howl | Alert | Mood = 1 | 0.25 | the clip may be left at any time from 2.8 s on |
| Howl | Locomotion | Mood not 7 | 0.25 | NO exit time: the state lasts 5.2 s, the clip 5.0. Leaving by time would drop him to Idle while Mood is still 7, and he would begin a second howl. The last frame is the idle pose, it may hold for 0.2 s |
| Locomotion | Search | Mood = 2, Speed < 0.5 | 0.25 | |
| Search | Locomotion | Mood not 2, or Speed > 0.7 | 0.20 | |
| Locomotion | EatBait | Mood = 5, Speed < 0.5 | 0.35 | |
| EatBait | Locomotion / Alert | Mood not 5 | 0.30 / 0.20 | |
| Locomotion | Sleep | Mood = 3 | 0.8 | state speed 0.7: one breath in 3.6 s, like the breath sound |
| Sleep | WakeUp | Mood = 1 or 0 | 0.10 | state speed 1.4: the roar pose 1.1 s after waking, on his feet after 1.57 s (Alert lasts 1.6 s then) |
| Sleep | Howl | Mood = 7 | 0.3 | only happens when nobody is within 60 m |
| WakeUp | Locomotion | exit time 0.95, or Speed > 1.5 with exit time 0.5 | 0.15 / 0.25 | |
| Locomotion (Speed < 0.1, Mood 0) | IdleSniff | exit time 2 on Idle | 0.3 | life while he waits; back at exit time 0.97, 0.3; at once when Speed > 0.3 or Mood not 0 |

DoorBash goes to Idle at exit time 0.97, fade 0.25 (one blow for one trigger), and to Locomotion with fade 0.2 when Mood is not 4 or Speed > 0.7. No entry without a trigger.

## Doors
He must stand 1.5 to 1.55 m from the surface of the wood: the claws reach 1.56 m, the snout 1.51 m. Closer, and his nose comes out on the other side; further, and he beats the air.
The game does this since Dec 25, 23:13: he walks up to the doorstep, 1.5 m from the wood, and the trigger comes 0.5 s before the sound. The claws strike 0.55 s into the clip; entered at 0.03 (0.05 s) the blow falls together with the sound. The offset and the 0.5 s in `UpdateBreaking` belong together: change one, change the other. The first trigger comes 0.7 s after he stops (`bangTimer = 1.2f`): while Speed is above 0.7 the controller leaves DoorBash again.

## Stalking (state added to the game after the first 21 clips)
What the game does: he circles you at 3.3 m/s (Prowl at 0.74, fits), stands and stares while you face him, and gives ground at 3 m/s when your lamp is on him within 10 m.
Do not use Alert for the stare: every 2.5 s its head shoots up, looks left and right and sinks again. For 0.7 s that is right, for 20 s it is nodding.
- **Stare**: stands still, only the ribs move; a slow tilt of the head at 2.1 to 5.3 s, one growl at 6.15 s.
- **BackOff**: steps backwards, right forearm up against the light, eyes on you under it.

The game sends Mood **8 = stalking, 9 = stalking and moving backwards** (faster than 0.6 m/s against his facing).

| from | to | condition | fade |
|---|---|---|---|
| Locomotion, Idle, IdleSniff | Stare | Mood = 8, Speed < 0.5 | 0.30 |
| Locomotion, Idle, IdleSniff, Stare | BackOff | Mood = 9 | 0.25 |
| Stare | Locomotion | Speed > 0.7 | 0.25 |
| BackOff | Stare | Mood = 8 | 0.30 |
| Stare, BackOff | Alert | Mood = 1 | 0.12 (he pounces: that state lasts 0.4 s) |
| Stare, BackOff | Locomotion | Mood neither 8 nor 9 | 0.20 |

While he is in this state the code turns neck and head to the nearest player, up to 75 deg to each side (`LateUpdate` in WerewolfAI.cs, bones Neck_01, Neck_02, Head). The clips need no change for that.

BackOff: state speed 1 / 2.2 = 0.4545 with the speed multiplier parameter = Speed, then the paws hold the ground at any speed.

## Being hit
HitReact: the game sends the trigger `HitTrigger` when a weapon hurts him and he survives. It plays on a second layer (spine, neck, head and arms, weight 0.8), so that the legs keep running. Fade in 0.04, out 0.15 at exit time 0.65, "to self" ON.

## Clips without a parameter yet (optional)
- TurnLeft90, TurnRight90: only useful if the code turns the root along `root_yaw` (degrees per frame, stored in the clip's meta: 0 at 0.03 s, 45 at 0.33 s, 90 at 0.64 s). Without that the paws slide. `clips/code/8_step_around.patch` does exactly this for the stare, started by CrossFade from the code.

## Speed of the game against the clips
- retreatSpeed is 6.0, the clip Retreat steps 5.5. Above 7.4 the tree above shows the gallop instead of the look back.
- Search: the clip swings the head by itself, the code swings the body by 18 deg to each side. More than that and the paws slide.

`clips/code/` holds the changes of WerewolfAI.cs that these notes rely on. 1 to 7 are in the game since Dec 25, 23:23; do not apply them again. 8 is a proposal: on Dec 26, 00:00 it was compiled, but neither merged nor run in the engine.
