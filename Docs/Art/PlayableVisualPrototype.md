# Playable visual prototype

## Start

1. Save any pending edits and leave Prefab Mode. Open one scene in Edit Mode.
2. Select **Debt Hunt → Scene Builders → Build Visual Prototype**. The builder opens or creates `Assets/Scenes/Archive/SceneForCodex.unity`, rebuilds it, validates the hierarchy and saves it. The scene stays open.
3. Press **Play**. Click the Game view to recapture the mouse if focus changes.

The local player starts on the road at X −5, Z −38 on the default layout. Follow the bend to the illuminated cabin and take the right fork to the porch. [Starting camera](Captures/playable-0.jpg)

| Control | Action |
| --- | --- |
| WASD, mouse | Move, look around |
| Left Shift | Sprint while stamina lasts |
| Space | Jump when grounded |
| C or left Ctrl | Crouch and slow down |
| E | Use an existing interactable within range |
| Esc in the Editor, then click Game | Release and recapture the mouse |

The original `Assets/Prefabs/PlayerNetworked.prefab` contains PlayerController, PlayerCamera, CharacterController, PlayerInteraction, inventory, health, light and Mirror components. Both input backends are enabled in this project. The controller reads the legacy axes and keys. Its built-in crouch changes speed and camera offset. The cabin door is open. Visual props do not acquire gameplay interactions automatically.

Mirror disables scene identities when loading. The scene-local PrototypeLocalSession activates only the assigned offline player in Start. It does not start a server, connect a client or modify the network prefab. Local overrides hide the remote body and match the review camera's lens and URP presentation. There is one enabled camera and one enabled AudioListener. No gameplay scenes or Build Settings are required for this demo.

## Settings

Open **Debt Hunt → Scene Builders → Visual Prototype Settings**. Values persist in `Assets/Editor/ArtTools/PrototypeDefaults.asset`. Changes apply with the corresponding button. Use Build Full Scene when editing multiple sections.

| Button | Scope |
| --- | --- |
| Build Full Scene | Rebuild the full environment, lighting, collision and player. |
| Rebuild Vegetation | Regenerate conifers, ground batches, dressing, outcrops and background. Refresh colliders and rendering options. |
| Rebuild Terrain | Refresh heights, surface weights and spawn. A size change also updates placements and lights. |
| Rebuild Lighting | Update the local sun, sky, fog, practical lights and URP volume. |
| Setup Player | Place the existing player at the road start or switch to the review camera. |
| Validate Scene | Inspect dependencies, camera, listener, player, LODs, colliders, materials, meshes and serialized references. Check the Console for counts. |

Defaults use 100 m, seed 8651, all five density multipliers at 1, After Rain, fog 0.0165 and all four switches enabled. The size slider scales the 100 m layout horizontally from 80 to 200 m. The seed controls placement. Density is a multiplier on candidate generation or thinning. Spacing and exclusion rules determine the final counts. GPU instancing off uses individual ground draws and can be expensive. LOD off uses the nearest tree tier. Collision off leaves the terrain solid if a player is enabled.

## Ownership and diagnostics

- The source foundation prefab preserves the Pass 2 dressing, cabin, lights and camera. The builder reuses the ten FBX files, texture maps and existing scene-local asset paths. It can recreate the generated hierarchy without Blender.
- Keep hand-placed objects in a separate root outside `VisualPrototype_World` and the player. The builder replaces `Boreal_Generated`. It stops if it finds an unregistered child there. Move that child outside the generated subtree before retrying. Edits to generated transforms, materials and terrain may be overwritten.
- The earlier `DebtHunt/Art` capture and fixed-camera measurement commands remain available for Pass 2 comparisons. For measurements and caveats see the [progress log](GraphicsOverhaulProgress.md).
