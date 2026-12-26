# Debt Hunt: the people

Four debtors, their first person arms and the collector. Made for Unity 6000.0.85f2 with URP 17.
All geometry, textures, hair and skeletons are made by the scripts in `E:/bratgame/people` (body shape and skin weights start from the MakeHuman base mesh, fabrics from Poly Haven and ambientCG, all CC0). Nothing was bought, nothing contains a brand or a real person.

## Where things are

| What | Where |
|---|---|
| Everything for the project, ready to lay over it, every file with its .meta | `E:/bratgame/work/people_in/Assets` (made by `people/overlay.py` from `work/people/Assets`) |
| Prefabs `Debtor_1..4`, `Arms_1..4`, `Collector` | `Assets/Art/Production/People/` |
| Models, textures, materials, controllers, movements | `Assets/Art/Production/People/Source/` |
| Importer | `Assets/Editor/Campaign/PeopleImport.cs` |
| Movements as they were delivered | `E:/bratgame/deliver/people/clips/` (made by the helper of movements) |
| Skeleton data and description | `E:/bratgame/people/rig/READY.md`, `skeleton.json` |
| Pictures | `E:/bratgame/deliver/people/*.jpg`, captions say what they are |

Import again after a change of a model or texture: `-executeMethod DebtHunt.EditorTools.PeopleImport.Run` in batch mode, or the menu Debt Hunt > Campaign > Import the people. It sets every import option, builds materials, controllers and prefabs, keeps all GUIDs, checks bones, sizes, sides and materials, and ends with exit code 1 when something is wrong. No graphics card is needed.

## Models

{{TRIANGLES}}

Metres, scale 1, looking along +Z, feet on 0. LOD changes at 8, 22 and 150 m (60 degrees of view, LOD bias 2). Skin and cloth that can never be seen are cut away. At most four bones for a vertex.

First person arms: one level. Forearm, sleeve and cuff from 5 cm below the elbow to the wrist follow `LowerArm` alone, because the game rolls the whole forearm. The sleeve ends 21 cm above the elbow and is closed there with a disc of its own cloth, so nobody looks into it if the end comes into the picture.

## Materials

One person has two materials (URP Lit, metallic workflow): `<Name>_Body` (clothes, opaque, back faces culled) and `<Name>_Head` (head, hands, hair, hat, bag; alpha clip 0.5, both sides). Arms have one, opaque.
Maps: albedo (sRGB, alpha of the head sheet = hair), normal (green up), mask (R metallic, G occlusion, A smoothness). Compressed as BC7 and BC5.

{{MAPS}}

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
Layers from the bottom: Body, Item (right arm), Upper (both arms), Act (chest and arms), Light (left arm, on top so that the torch stays up during Use, Throw and Hit).
State `Vault` of the base layer has no parameter and no way in: the game starts it by its name. It goes back to Move by itself.
The collector lives by himself (waits, taps the ledger, looks about, counts). For every one of his movements that plays once there is a trigger with its name without "Collector" (`Count`, `Nod`, `Point`, `Ledger`, `Turn`, `TurnRight`, ...); `Speed` over 0.2 makes him walk at 1.3 m/s.
Arms: no controller is needed, the game bends the bones itself.

{{CLIPS}}

## Sources and licences

The full list is in `SOURCES.txt`. Shape of body, head and hands, skin weights: MakeHuman base mesh, targets and rig through MPFB, CC0 (E:/library/makehuman_cc0). Eyes, painted skin, hair, clothes and movements are own work.

{{LICENCES}}

## Known weak points

- Seen only in an own renderer that uses the game's light numbers, not yet in the game. Fog, texture compression and Unity's shadows can change the impression.
- All nine were imported by Unity and passed the importer's own check (26 December: bones, sizes, sides, materials with all four maps). That check says nothing about looks.
- The state machine was played in Unity only for Debtor_1 (25 December), before `Vault` was added and before the lowest layer was changed. In that run a body that died right after a gesture lay 17 cm beside its clip. The lowest layer now writes back every bone, which should cure it; not confirmed yet. `people/lab/run.sh test` plays all five and prints it.
- Faces hold still: nobody blinks or talks and the eyes look straight ahead. The bones for it (`LeftEye`, `RightEye`, `Jaw`) are there and skinned.
- Debtor_1 with the right arm far up (Throw): a small dark tear is visible in the armpit of the jacket.
- Debtor_4's scarf has angular folds and her neckline is very dark; both show only nearer than about a metre.
- Cloth is skinned, not simulated. The long coats hang on four bones, their folds do not change; with high knees a leg can come through the hem.
- Hair, beard and braid ends are cards with a hard alpha edge, from about 10 m they look thinner.
- The textures were painted without supersampling to save the processor. Stitches and threads can look a little jagged closer than half a metre. `make.py ID` without `SS=1` paints the same finer, about four times as slowly.
- Faces and bare hands are painted by formulas, not photographed. At conversation distance they look right, very close they look smooth.
