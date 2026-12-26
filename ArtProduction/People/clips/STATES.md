# Clips of the people: which clip plays when, and what it expects
For PeopleImport.cs (controller) and CampaignBodies.cs (game code). Space of a figure: x right, y up, z forward, metres, root on the ground between the feet.
Files: `<Name>_clips.fbx` for Debtor_1..4 and Collector and one `clips.json`, all in `E:/bratgame/deliver/people/clips/`. Same 65 bones as the models, 30 frames per second, everything in place (no root motion).

## 1. Base layer (whole body)
| state | clip | enters when | cross-fade |
|---|---|---|---|
| Stand | Idle (5 s loop) | nobody moves | 0.22 s from Move, 0.2 s from others |
| Move | 2D tree over Side, Speed | speed over 0.35 m/s | 0.18 s |
| Crouch | CrouchIdle | Crouch and still | 0.2 s |
| Sneak | CrouchWalk | Crouch and moving | 0.18 s |
| Cart | 1D tree over Speed: PullCartIdle 0, PullCart 2.6, PullCart backwards -2.6 | Cart | 0.25 s |
| Climb | Climb | Climb | 0.2 s |
| Jump, Fall, Land | Jump 0.70 s once, Fall loop, Land 0.57 s once | Grounded false; after 90 % of Jump; Grounded true | 0.08, 0.12, 0.06 s |
| Death, LieDead | Death 1.6 s once, then LieDead loop | Dead | 0.12 s, then 0.05 s (same pose) |
| GetUp | GetUp 1.8 s once | Dead false | 0.2 to 0.3 s |
| Vault | Vault 0.5 s once | the game starts its vault over a rail or a log, torch off | in 0.05 s; at the end to Move in 0.1 s, with Move starting at normalised time 0.39 |
| VaultLight | VaultLight 0.5 s once | the same with the torch lit (left hand busy) | the same, but Move starts at 0.52 |
| Warm | hands over a fire, 6 s loop | not wired: needs a flag from the game (standing still at a burning fire) | 0.35 s |

Tree positions (Side, Speed) in m/s: WalkSlow (0, 1.8), Walk (0, 4), Run (0, 7), WalkBack (0, -4), StrafeLeft (-4, 0), StrafeRight (4, 0). Idle does not belong in the tree: a start would step in slow motion.
All walking loops hold 4 strides and share one phase: the left foot lands at 0, .25, .5 and .75 of the loop, the right one halfway between. So any two of them can be mixed, and a change between Move, Sneak and Cart looks best when the new state starts at the old normalised time.
A landing at speed should leave Land after about 30 % into Move.

## 2. Layers above it, from the bottom to the top
| layer | mask (bone and all below it) | clips |
|---|---|---|
| Item | RightShoulder | HoldItem, HoldItemCrouch |
| Upper | Chest (with neck, head, both arms) | Carry, HoldSpear |
| Act | Chest | Use, Throw, Thrust, Swing, Hit |
| Light | LeftShoulder | HoldLight, HoldLightCrouch |

- Light is the top layer: the acts let the left arm swing free, the torch must not follow. Light gives way when both hands are needed (Carry, HoldSpear, Thrust, Cart, Climb, Vault, Dead). During Vault all four layers are off: both hands are on the rail. During VaultLight the Light layer stays on, the other three are off.
- The Hold...Crouch clips are needed because the chest is pitched 41 degrees when sneaking and 8 to 12 when standing. The arm is written relative to the chest.
- Acts start and end near Idle/HoldItem. Fade in 0.1 s (Hit 0.05 s), fade out 0.15 to 0.2 s from 85 % of the clip.
- Hit is a whole-body clip (the knees give a little). Over a moving body play it on the Act layer as above; for somebody who stands still the base layer is better.
- Throw lets go at 0.34 s, the axe of Swing hits at 0.30 s, Thrust is at full length from 0.20 to 0.26 s, Use touches at 0.27 s. Spawn the thrown thing or play the sound at those moments, not at the trigger.
- Swing belongs to the axe, Thrust to the spear. The game sends Use for both today.

## 3. How far a clip may be stretched
Feet stand still when animator speed = real speed / clip speed. Good between 0.8 and 1.25; at 0.65 or 1.4 it is still acceptable, beyond that it looks like slow motion or a cartoon. The tree covers everything from 1.8 to 7 m/s without stretching. PullCart holds from 1.7 to 3.3 m/s (the game asks for 2.3 to 3.3). CrouchWalk from 1.3 to 2.6. Climb runs at 0.93 m/s and holds up to about 1.5; at the 2.1 m/s of the game it plays 2.26 times as fast and looks hurried, but hands and boots still meet the rungs.

## 4. What the clips count on
- **Torch**: beam along local Z of `Hand_L`, level, the light starts at `Hand_L` + 0.1 m forward. The hand is at the height of the lower ribs, not of the eyes.
- **Short things**: in `Hand_R`, forward = local Z of `Hand_R`, level.
- **Spear**: shaft through both fists along Z of `Hand_R`, which looks exactly forward. The chest is turned 38 degrees to the right, so the left hand reaches the shaft. If the code turns the right upper arm towards the look direction, the left fist leaves the shaft: bring it back with the same two-bone solver the cart uses (target: `Hand_R` + its forward * the distance in the table below).
- **Load of Carry**: centre between `HandProp_L` and `HandProp_R`, half its depth further forward, for a box 0.45 to 0.55 m wide.
- **Cart**: shafts at x = +-0.285, 0.86 m high, the palms 0.42 to 0.45 m behind the root, the shaft running forward. The code may correct both hands by up to about 10 cm without a visible break in the elbows.
- **Ladder**: vertical in the figure's space, 0.34 m in front of the root, rungs every 0.31 m, rails at x = +-0.24. One loop climbs 0.62 m; downwards play it backwards. The hands meet the rungs when the animator speed is climbing speed / 0.93.
- **Look**: CampaignBodies adds the turn and nod of the view after the Animator, shared over Spine to Head. The clips keep the head level and forward, Idle and CrouchIdle look around by themselves for up to 45 degrees. While the player really turns his view, that own looking may be faded out.
- **Legs on a slope** (CampaignBodies.Legs) works: feet are flat on y = 0 when they carry.

- **Vault**: made for the path in `PlayerController.Vault` (forward by a smoothstep, up by (height + 0.06) * sin): rail 1.0 m high, 0.45 m in front of the root at the start, the root carried 1.0 m. The hands then stay on the rail: both from 0.07 s, the right one lets go at about 0.1 to 0.15 s so that the legs can pass on the right side, the left one carries on (see the table). At mid-vault the rail is 6 cm under the root for every rail height, so the clip fits lower logs too; there the hands reach the wood a little later. For an exact grip use the solver of the cart on the left hand (target: the top of the rail).
  VaultLight is Vault with left and right exchanged: the right hand carries (solver on the right hand), the legs swing over on the left, he comes down on the left foot; Run at 0.42 and 0.52.
  Speed of the state = 0.5 / length, with `length` as the game computes it (0.48 s at a run, 0.64 s at a walk, for a 1 m rail). The other players are told of the vault by a gesture (CampaignBodies does it).
  It starts in the push-off of the left foot and ends on the right foot (Run at normalised time 0.29 and 0.39). "steps" holds the landing.

- **Cart, Debtor_3**: she walks 5.5 cm left of the middle, so that the right shaft passes outside her satchel. Do not move the root for it, it is in the clip.
- **Bear trap** (held for 3 s): no clip of its own. Hit on the base layer, then Stand; the look down at the boot comes from the nod of the view (CampaignBodies), about 50 degrees. Setting a trap: CrouchIdle with Use on the Act layer, twice.

## 5. Falling and lying
Death falls out of the standing pose: knees first, then the trunk, in about 1.1 s; everything is still from 1.35 s. It is meant for flat ground; tilt the whole figure to the slope around the root. The feet stay within 10 cm of where they stood, so nothing must be shifted during the fall. Bodies lie to one side (see the table), a camera or a marker belongs over the hips, not over the root. Whoever joins late starts in LieDead.
GetUp starts in the last pose of Death and ends in Idle at the root.

## 6. Collector
He is never in a hurry; let every clip run to its end. All of these except CollectorWalk and the end of CollectorLeave have his hands folded in front, so they can follow each other in any order; cross-fade 0.25 s.
| clip | length | what happens, times in seconds |
|---|---|---|
| CollectorIdle | 6 s loop | stands, looks at his watch from 1.3 to 3.0, then at the player. "Look at the watch now" = start this clip at normalised time 0.2 |
| CollectorWait | 8 s loop | by a door: looks along it to his left, down at his boots, over to the right, rocks on his feet once |
| CollectorLedger | 2.6 s | glances down, taps the ledger twice (0.97, 1.33 = "taps"), looks at the player again |
| CollectorKnock | 2.9 s | three knocks with the right hand (0.80, 1.13, 1.50 = "knocks", the last one harder: put the sound there), then listens with one ear to the door. The door leaf stands 0.60 m in front of his root ("door"), he faces it, he knocks 1.48 m above the ground, 9 cm right of his middle |
| CollectorTake | 3.4 s | holds out the open right hand (from 0.45), closes it round the thing at 0.70 ("take"), weighs it twice, looks up, nods at 2.05, puts it into the coat at 2.50 ("pocket"). A bar of gold or a bundle of notes can hang on `Hand_R` from "take" to "pocket" |
| CollectorCount | 3 s | counts notes |
| CollectorNod | 1.2 s | nods |
| CollectorPoint | 1.8 s | shows 32 degrees to HIS right and a little down, from 0.6 to 1.2: put the generator there, or turn his root so that it is |
| CollectorTurn, CollectorTurnRight | 1.2 s | a quarter turn in two steps. The clip holds only the pose: at the same time the code turns the root by 90 * smoothstep(t / 1.2) |
| CollectorLeave | 2.2 s | a curt nod, about turn over his left shoulder, first step away. Ends in the first frame of CollectorWalk and at its speed: go on with CollectorWalk from its start, cross-fade 0.1 s at the very end (exit time 1, not 0.92) |
| CollectorWalk | loop, 1.3 m/s | slow, heavy, the left arm outside the ledger |

**Moving the root in CollectorLeave** (t in seconds from the start of the clip, `from` and `away` = position and rotation of the root at the start; without this the boots slide):
```
float q=Mathf.SmoothStep(0,1,(t-.42f)/1.62f),s=Mathf.Clamp01((t-1.573f)/(2.2f-1.573f));
rotation=away*Quaternion.Euler(0,-180*q,0);
position=from+away*new Vector3(-.29f*q,0,-(.408f*(2*s*s*s-s*s*s*s)+1.3f*Mathf.Max(0,t-2.2f)));
```
The last term is the walk that follows. The turn may be anything from 150 to 200 degrees; for less use CollectorTurn or CollectorTurnRight and then CollectorWalk.
The ledger hangs on his left hip. His left arm stays outside it in all clips he uses.

**Proposal for the game code (written against the files of 00:31, neither compiled nor tried in Unity).** Today he stands by his truck and vanishes when the visit ends, so Take, Leave and Walk are never seen. Knock has no place yet: nobody lets him walk to a door.
CampaignScenery.cs, MoveTruck, two lines (3.1 s for his way to the truck before it drives off):
```
old: float t=Mathf.Clamp01(state.CallTime/DriveTime);
new: float stay=call==CampaignState.Call.Leaving ? Walks : 0,t=Mathf.Clamp01((state.CallTime-stay)/(DriveTime-stay));
old: ShowCollector(call==CampaignState.Call.Waiting);
new: ShowCollector(call==CampaignState.Call.Waiting || call==CampaignState.Call.Leaving && state.CallTime<Walks);
```
CampaignScenery.Effects.cs, new fields below `Transform collector;`:
```
const float Walks=3.1f; // seconds for his way to the truck
Vector3 leaveFrom;
Quaternion leaveTurn;
bool leaves;
int owed;
```
CampaignScenery.Effects.cs, ShowCollector, instead of the line `if(!here) return;`:
```
if(!here) { leaves=false; owed=0; return; }
var man=collector.GetComponentInChildren<Animator>();
if(state.Collector==CampaignState.Call.Leaving)
{
    float time=state.CallTime;
    if(!leaves)
    {
        leaves=true;
        leaveFrom=collector.position;
        leaveTurn=collector.rotation;
        if(man) { man.SetFloat("Speed",1.3f); man.CrossFadeInFixedTime("Leave",.2f,0,time); }
    }
    float q=Mathf.SmoothStep(0,1,(time-.42f)/1.62f),s=Mathf.Clamp01((time-1.573f)/(2.2f-1.573f));
    var to=leaveFrom+leaveTurn*new Vector3(-.29f*q,0,-(.408f*(2*s*s*s-s*s*s*s)+1.3f*Mathf.Max(0,time-2.2f)));
    collector.SetPositionAndRotation(Floor(to+Vector3.up*3),leaveTurn*Quaternion.Euler(0,-180*q,0));
    return;
}
if(man && state.DueNow<owed) man.SetTrigger("Take"); // better: only when somebody stands within 2.5 m of him
owed=state.DueNow;
```
Speed has to be 1.3 while Leave plays, otherwise the rule "Speed < 0.1" sends him back to Idle. He turns away from the player he looks at; the truck should be behind him then, so in his last two seconds let him look at the gate instead of the player. The horn at the start of Call.Leaving would come 3 s before the truck moves.

## 7. First-person arms
None: the game bends the arms of the player's own view itself (PrototypeHands).

## 8. Footsteps
clips.json has "steps": [[frame, "L" or "R"], ...] for every walking loop and for Climb (boots; "hands" are the grips). "contactL"/"contactR" list the frames in which that foot carries. Land touches at frame 0.

## 9. Places, measured in the clips
Metres from the root in the space of the figure (x right, y up, z forward).

| place | Debtor_1 | Debtor_2 | Debtor_3 | Debtor_4 | Collector |
|---|---|---|---|---|---|
| eyes, Idle | (0.01, 1.78, 0.21) | (0.00, 1.73, 0.20) | (0.02, 1.54, 0.18) | (-0.01, 1.63, 0.18) | (0.04, 1.86, 0.14) |
| eyes, CrouchIdle | (-0.01, 1.38, 0.35) | (0.02, 1.33, 0.32) | (-0.01, 1.20, 0.32) | (0.02, 1.28, 0.31) | (-0.01, 1.41, 0.32) |
| eyes, Run (mean) | (0.00, 1.72, 0.27) | (0.00, 1.67, 0.26) | (0.00, 1.47, 0.24) | (0.00, 1.57, 0.22) | (0.00, 1.77, 0.24) |
| Hand_L, HoldLight | (-0.25, 1.10, 0.39) | (-0.17, 1.06, 0.38) | (-0.20, 0.93, 0.34) | (-0.16, 1.01, 0.36) | (-0.18, 1.13, 0.36) |
| Hand_L, HoldLightCrouch | (-0.25, 0.75, 0.45) | (-0.18, 0.70, 0.42) | (-0.20, 0.64, 0.40) | (-0.16, 0.68, 0.40) | (-0.18, 0.77, 0.43) |
| Hand_R, HoldItem | (0.29, 1.01, 0.32) | (0.21, 0.98, 0.30) | (0.22, 0.86, 0.27) | (0.18, 0.93, 0.29) | (0.21, 1.04, 0.28) |
| Hand_R, HoldSpear | (0.22, 1.26, 0.24) | (0.19, 1.22, 0.16) | (0.15, 1.08, 0.18) | (0.15, 1.16, 0.16) | (0.17, 1.31, 0.13) |
| left fist ahead on the shaft, m | 0.322 | 0.315 | 0.278 | 0.293 | 0.331 |
| middle of the load, Carry | (0.01, 1.15, 0.41) | (0.01, 1.12, 0.31) | (0.00, 0.98, 0.32) | (0.00, 1.06, 0.31) | (0.00, 1.19, 0.28) |
| width between the palms, Carry | 0.51 | 0.47 | 0.47 | 0.47 | 0.47 |
| Hand_R at the end of the reach, Use | (0.10, 1.36, 0.75) at 0.30 s | (0.09, 1.32, 0.72) at 0.27 s | (0.08, 1.17, 0.64) at 0.30 s | (0.07, 1.27, 0.64) at 0.27 s | (0.09, 1.43, 0.69) at 0.27 s |
| hand at release (0.34 s), Throw | (0.27, 1.76, 0.76) speed 15.5 m/s | (0.27, 1.71, 0.72) speed 14.6 m/s | (0.22, 1.51, 0.64) speed 12.6 m/s | (0.23, 1.61, 0.63) speed 12.7 m/s | (0.26, 1.82, 0.69) speed 14.7 m/s |
| Hand_R moves forward by, Thrust | 0.40 m, 0.23 s | 0.38 m, 0.23 s | 0.34 m, 0.23 s | 0.36 m, 0.23 s | 0.39 m, 0.23 s |
| Hand_R at the blow (0.30 s), Swing | (0.00, 1.38, 0.78) | (0.00, 1.33, 0.73) | (0.00, 1.19, 0.65) | (0.00, 1.28, 0.65) | (0.01, 1.44, 0.71) |
| palms, PullCart (left, right) | (-0.30, 0.86, -0.45) (0.30, 0.86, -0.45) | (-0.29, 0.86, -0.45) (0.29, 0.86, -0.45) | (-0.29, 0.86, -0.45) (0.29, 0.86, -0.45) | (-0.28, 0.86, -0.45) (0.28, 0.86, -0.45) | (-0.28, 0.86, -0.45) (0.28, 0.86, -0.45) |
| highest hand over the root, Climb | 1.68 | 1.68 | 1.68 | 1.68 | 1.68 |
| hips after Death | (0.47, 0.22, 0.74) | (0.51, 0.16, 0.80) | (-0.50, 0.17, 0.60) | (0.47, 0.16, 0.65) | (0.51, 0.18, 0.86) |
| head after Death | (0.97, 0.12, 1.34) | (1.14, 0.11, 1.24) | (-1.02, 0.12, 1.10) | (1.04, 0.09, 1.12) | (0.76, 0.12, 1.60) |
| box of the body, LieDead | (-0.36, 0.00, 0.12) to (1.06, 0.37, 1.53) | (-0.35, -0.01, 0.09) to (1.22, 0.28, 1.34) | (-1.10, -0.01, 0.07) to (0.23, 0.32, 1.17) | (-0.29, -0.01, 0.14) to (1.11, 0.30, 1.19) | (-0.30, 0.00, 0.08) to (0.87, 0.32, 1.68) |
| arm direction at 0.9 s, CollectorPoint |  |  |  |  | (0.53, -0.13, 0.84) = 32 deg to his right, 7 down |

Vault: the left hand leaves the rail at 0.24, 0.30, 0.19, 0.26 s (Debtor_1 to 4), the right one at about 0.10 s; in VaultLight the same with the hands exchanged. Lowest point over a rail of 1.0 m: 5, 4, 5, 5 cm.
