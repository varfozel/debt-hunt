# Debt Hunt: the people

Four debtors, their first person arms and the collector. Made for Unity 6000.0.85f2 with URP 17.
All geometry, textures, hair and skeletons are made by the scripts in `<work>/people` (body shape and skin weights start from the MakeHuman base mesh, fabrics from Poly Haven and ambientCG, all CC0). Nothing was bought, nothing contains a brand or a real person.

## Where things are

| What | Where |
|---|---|
| Everything for the project, ready to lay over it, every file with its .meta | `<work>/work/people_in/Assets` (made by `people/overlay.py` from `work/people/Assets`). The project itself holds the same files; the folders `work/gloves*_in` were the single deliveries on the way |
| Prefabs `Debtor_1..4`, `Arms_1..4`, `Collector` | `Assets/Art/Production/People/` |
| Models, textures, materials, controllers, movements | `Assets/Art/Production/People/Source/` |
| Importer | `Assets/Editor/Campaign/PeopleImport.cs` |
| Movements as they were delivered | `<work>/deliver/people/clips/` |
| Everything needed to build the people again | `<work>/deliver/people_src/ArtProduction/People`, start with the `README.md` there |
| Skeleton data and description | `<work>/people/rig/READY.md`, `skeleton.json` |
| Pictures | `<work>/deliver/people/*.jpg`, captions say what they are |

Import again after a change of a model or texture: `-executeMethod DebtHunt.EditorTools.PeopleImport.Run` in batch mode, or the menu Debt Hunt > Campaign > Import the people. It sets every import option, builds materials, controllers and prefabs, keeps all GUIDs, checks bones, sizes, sides and materials, and ends with exit code 1 when something is wrong. No graphics card is needed.

## Models

{{TRIANGLES}}

Metres, scale 1, looking along +Z, feet on 0. LOD changes at 8, 22 and 150 m (60 degrees of view, LOD bias 2). Skin and cloth that can never be seen are cut away. At most four bones for a vertex.

First person arms: one level. Forearm, sleeve and cuff from 5 cm below the elbow to the wrist follow `LowerArm` alone, because the game rolls the whole forearm. The sleeve ends 21 cm above the elbow and is closed there with a disc of its own cloth, so nobody looks into it if the end comes into the picture.
Their hands are made by `people/glove.py` (common builder and the leather work glove of Arms_1) and `people/handkinds.py` (knitted fingerless gloves of Arms_2, bare hands of Arms_3, knitted gloves of Arms_4). The inner side of palm and fingers stays within 1.5 mm of the first version, because `PrototypeHands.cs` closes each finger until it touches the thing; `people/glab/limits.py ID` measures it against the first arms (kept on the PC in `people/glab/old_src`). Where a knitted cuff lies over the glove, `make.py` draws the glove in and stretches the cuff in every position listed in `people/arms_poses` (bones written down by the hands lab of the game), so that nothing comes through when the wrist bends.

Eyelids: the meshes of level 0 and 1 of all five figures have one blend shape, `Blink`: 0 = as modelled, 100 = both lids shut on the eyeball. It is made by `people/blink.py`, which bends the lids until no line of sight from the front reaches the ball; `CampaignEyes.cs` drives it. The importer switches blend shapes on for the figures and leaves them off for the arms.

Shade of the clothes: the occlusion in the body sheets of the four debtors is calculated over 22 poses of running, walking, crouching, standing and swinging (`people/occl.py`), because the one from the pose with spread arms left black blobs in the armpits and on the sides. The dark creases painted near the armpits are lifted to the colour of the cloth round them, and within 8 cm of the armpit the cloth is matt, fading out to 15 cm: a fold there would mirror the sky as a white speck.

Cloth through cloth: `people/repairs.py` puts right what came through when the people move: the collar and hair of Debtor_2 through his hood, the collar of Debtor_3 through the brim of her hat and her ears through her hair, corners of the sweater in the gaps of Debtor_4's scarf. The skeleton and the names are untouched, the shape `Blink` still fits.

Coat hems: the long coats of Debtor_2, Debtor_3 and the collector have no strip of lining inside the hem. Its faces looked straight down, where the game has almost no light, so by day it was a black hole behind the front edge. `lining()` in `people/fbx.py` leaves these faces out when the file is written; the inside of the outer cloth, 4 to 10 mm behind, is seen instead. Points, sheets and weights stay as they were.

## Materials

One person has two materials (URP Lit, metallic workflow): `<Name>_Body` (clothes, opaque) and `<Name>_Head` (head, hands, hair, hat, bag; alpha clip 0.5). Both are drawn from both sides, otherwise one looks through wide sleeves and under coat hems. Arms have one, opaque, drawn from outside only, because the camera may come inside them.
Maps: albedo (sRGB, alpha of the head sheet = hair), normal (green up), mask (R metallic, G occlusion, A smoothness). Compressed as BC7 and BC5.

{{MAPS}}

**Lamps that throw shadows need their own shadow bias.** The bias of the pipeline (normal bias 0.5) grows with the reach and the angle of a spot lamp; for the torch it is several centimetres. Everything that lies thinly behind a surface then throws its shadow on the front: black masks round eyes and mouth, black hands, black bands on hems and cuffs. Tested in Unity on 26 December: `usePipelineSettings = false; shadowNormalBias = .1f; shadowBias = .4f` on the lamp cures all of it and leaves the forest floor as it was. The player's torch is the only such lamp in the scripts, prefabs and scenes of that day (`PlayerFlashlight.cs`); a new spot lamp with shadows needs the same three lines.

## Skeleton

65 bones, the same names for all, other lengths for every person. Names are Unity's `HumanBodyBones` (Hips, Spine, Chest, UpperChest, Neck, Head, Jaw, LeftEye, LeftShoulder, LeftUpperArm, LeftLowerArm, LeftHand, LeftThumbProximal .. LeftLittleDistal, LeftUpperLeg, LeftLowerLeg, LeftFoot, LeftToes and the same on the right) and ten more:

| Bone | Parent | Purpose |
|---|---|---|
| `HandProp_L`, `HandProp_R` | hands | centre of the closed fist |
| `Hand_L`, `Hand_R` | HandProp | sockets for things: +Z forward along the thing or the torch beam, +Y its top |
| `Pack` | UpperChest | rucksack |
| `Bag` | Hips | satchel of Debtor_3 |
| `SkirtFront_L/R`, `SkirtBack_L/R` | Hips | long coats |

Rig type Generic, root rotation is straight, Blender's quarter turn sits on the node `Rig` below it. Clip paths start with `Rig/Hips`.

## Animator

Debtors share `Source/Debtor.controller`; Debtor_2 to 4 have an override controller with own clips. Parameters: floats `Speed`, `Side` (m/s, seen from the body); bools `Crouch`, `Grounded`, `Holding`, `Light`, `Cart`, `Climb`, `Dead`, `Carry`, `Spear`; triggers `Use`, `Throw`, `Hit`, `Thrust`, `Swing`.
Every state, the empty ones too, has Write Defaults on. Leave it so: tried in Unity in six settings, without it an empty state of an upper layer holds its last pose, an arm stays up after the torch is put away and a dead body lies wrong.
Layers from the bottom: Body, Item (right arm), Upper (both arms), Act (chest and arms), Light (left arm, on top so that the torch stays up during Use, Throw and Hit).
State `Vault` of the base layer has no parameter and no way in: the game starts it by its name. It goes back to Move by itself.
The collector lives by himself (waits, taps the ledger, looks about, counts). For every one of his movements that plays once there is a trigger with its name without "Collector" (`Count`, `Nod`, `Point`, `Ledger`, `Turn`, `TurnRight`, ...); `Speed` over 0.2 makes him walk at 1.3 m/s.
Arms: no controller is needed, the game bends the bones itself.

{{CLIPS}}

Run: the hands are closed to loose fists with the thumb on the index finger (`people/clips/fistrun.py`), the same angles as in the first person hands (`PrototypeHands.cs`, `Runner.Fist`). The way the arms swing in the run does not come from the clip alone: `CampaignArms.cs` turns them (`Runs`).

## What was tested

In Unity, 26 December 02:01, `people/lab/run.sh import`: all nine imported (bones, sizes, sides, materials with all four maps), then every state machine played (`PeopleProof.cs`): 159 checks, none failed. Each debtor stands, walks, runs, goes backwards and sideways, crouches, climbs, pulls the cart, jumps, falls, lands, vaults, holds torch and item, uses, throws, is hit, dies; the pose after gestures and the pose of the dead were compared with the clips, bone by bone. The collector plays each of his movements and comes back to waiting. `people/lab/run.sh test` repeats the second part without an import, in less than a minute.
See-through places were searched with rays from 24 directions in 8 movements of each of the four debtors (`people/holes.py`). What it found are open sleeves, hems and boot tops; that is why the clothes are drawn from both sides.

## Sources and licences

The full list is in `SOURCES.txt`. Shape of body, head and hands, skin weights: MakeHuman base mesh, targets and rig through MPFB, CC0 (<library>/makehuman_cc0). Eyes, painted skin, hair, clothes and movements are own work.

{{LICENCES}}

## Known weak points

- Judged in still pictures from Unity (forest by day and by torch, close up by day, moon and torch) and in an own renderer that uses the game's light numbers. The arms were seen in the game itself, in all grips of the hands lab by day and by night.
- Eyelids: when an open eye is turned as far to the side as the game lets it, the bulge of the iris comes a little through the rim of the lid (most in Debtor_3, about 2 by 8 mm).
- Faces blink (shape `Blink`) but do not talk and have no expressions. The bones for eyes and mouth (`LeftEye`, `RightEye`, `Jaw`) are there and skinned.
- Debtor_1 with the right arm far up (Throw, Swing): a soft brown shade of a few centimetres shows in the armpit, where the cloth folds over itself.
- Debtor_2 from more than 22 m (level 2): two or three dark dots of about a centimetre at the base of the hood.
- Debtor_4's scarf has angular folds, visible nearer than about a metre.
- Cloth is skinned, not simulated. The long coats hang on four bones, their folds do not change. In the game `CampaignSteps.cs` swings these bones with the thighs; where that code does not run, for example in a still picture made in the editor, the legs come through the front of the coat.
- The collector has no movement for stopping and none for the first step. With the clips alone his boots glide 35 to 50 cm there. In the game the code for the steps plants them; in the films made by the helper for movement on 26 December they still slid a few centimetres, at most 14.
- Hair, beard and braid ends are cards with a hard alpha edge, from about 10 m they look thinner.
- The textures of the figures were painted without supersampling to save the processor (those of the arms are supersampled). Stitches and threads can look a little jagged closer than half a metre. `make.py ID` without `SS=1` paints the same finer, about four times as slowly.
- Faces and the hands of the figures are painted by formulas, not photographed. At conversation distance they look right, very close they look smooth.
