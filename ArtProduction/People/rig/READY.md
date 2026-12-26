# Shared skeleton of the five people (fixed 25 Dec, do not change without telling the owner of the models)
Files here: `skeleton.json` (data), `rig.py` (Blender side, read its header), `<id>_mannequin.npz` (V, F, W in the bone order of `skeleton.json`: bare body with boots, for looking at motion), `make_rig.py` (how the data was made), `test_rig.py` (usage example and test).
Forward kinematics without Blender: `../lib/skel.py`, functions `fk(J,L,root)` and `rot(axis,deg)`.

Ids: d1 Debtor_1 (big heavy man 1.91 m in boots), d2 Debtor_2 (tall lean man 1.87), d3 Debtor_3 (short sturdy woman 1.65), d4 Debtor_4 (young woman 1.74), col Collector (tall gaunt man 1.96).
Same 65 bones for all, different lengths. Thigh + shin: d1 0.896, d2 0.909, d3 0.731, d4 0.813, col 0.966 m. Make the clips per person with one parametric generator, otherwise feet slide at the fixed game speeds.

Space: metres, Z up, the person looks along -Y, its LEFT side is on +X, ground z = 0. In Unity this becomes Y up, +Z forward.
Rest = bind pose: arms 63 degrees below the horizontal, elbows bent 16 degrees, feet 9 degrees out, standing on the boot soles.
Bones: Unity HumanBodyBones names (Hips, Spine, Chest, UpperChest, Neck, Head, Jaw, LeftEye.., LeftShoulder, LeftUpperArm, LeftLowerArm, LeftHand, LeftThumbProximal.., LeftUpperLeg, LeftLowerLeg, LeftFoot, LeftToes) and ten more: `HandProp_R`, `HandProp_L` (centre of the fist, no deformation), `Hand_R`, `Hand_L` (what the game code uses, see below), `Pack` (backpack, child of UpperChest), `Bag` (satchel on the right hip, child of Hips), `SkirtFront_L/R`, `SkirtBack_L/R` (coat and parka skirts, children of Hips).
Local axes: Y along the bone. Rotation about +X bends knees, points the foot down, bends spine, neck and head forward, opens the jaw; about -X lifts the thigh forward, bends elbows, wrists and fingers, lifts the toes. Sockets: Y out of the thumb side of the fist, Z away from the palm.
`contact` in the json: heel, ball and toe tip of each sole on the ground in the rest pose, with direction and half width; use these for foot locking.

## Hand_R and Hand_L (for the code: held item and flashlight)
Empty transforms, children of `HandProp_R` / `HandProp_L`, in every body and in the first person arms, same names. Position: centre of the closed fist, on the axis of a handle about 3 cm thick, 3 cm from the bones of the palm.
- Unity local **+Z**: forward along the item, for `Hand_L` along the beam of the flashlight. In the hand: out of the thumb side of the fist, tilted 25 degrees towards the fingers, as a handle lies in a real grip.
- Unity local **+Y**: top of the item, towards the forearm. With an arm that hangs down and the palm at the thigh, +Z points forward and +Y up.
- Unity local **+X** is the remaining axis (left handed as always in Unity): right hand +X = towards the back of the hand, left hand +X = towards the palm.
Put an item under it with local position 0 and rotation 0 when its pivot is at its grip, its long axis on +Z and its top on +Y. Scale is 1.
For the clips: in `HoldLight` the Z axis of `Hand_L` has to point where the person looks (level, 0 to 5 degrees down); in `HoldItem` the Z axis of `Hand_R` points forward. In Blender these bones have local Z and Y in the same directions, so `(arm.matrix_world@arm.pose.bones['Hand_L'].matrix).col[2]` is the beam. They need no keys of their own.

What the clothes need from the motion
- Clothes are thick. Upper arms hanging down stay at least 14 degrees away from vertical for d1, 11 for the others; hands do not pass through hips or belly (d1 has a belly: body depth is in the mannequin, add 3 to 4 cm for clothes, d1 also wears a rucksack).
- Turn the palm mostly with `LowerArm` about its own Y (half of it), the rest with `Hand`: a full turn in the wrist alone pinches sleeve and glove.
- Key the skirt bones too: each follows about 0.6 of the thigh pitch in front (only forward) and 0.6 at the back (only backward), 2 to 3 frames late; d1 and d4 wear short jackets and do not use them. `Pack`: 1 to 1.5 cm of late vertical and pitch bounce when walking and running, `Bag`: swing about X.
- Fingers in every clip: relaxed hands are never flat.

Proposed delivery so that the importer (`PeopleImport.cs`, mine) finds everything: `E:/bratgame/deliver/people/clips/<Name>_clips.fbx` (skeleton only, one take per clip, `rig.export(path,[arm],clips=True)`) and `E:/bratgame/deliver/people/clips/clips.json`:
`{"Debtor_1":{"file":"Debtor_1_clips.fbx","clips":[{"name":"Walk","first":0,"last":22,"loop":true,"speed":4.0,"mask":"full","additive":false,"contactL":[0,9],"contactR":[11,20]}]}}` (mask: full, upper, or right/left arm). Import type will be Generic with one override controller per person, so hierarchy and names must stay as `rig.py` builds them.
Checked: own FK against Blender 0.001 mm, FBX export and re-import in Blender 0.001 mm (`test_rig.py`). Not checked: Unity (no licence yet).
