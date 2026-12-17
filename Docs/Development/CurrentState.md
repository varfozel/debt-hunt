# Debt Hunt — 2026-12-17

Baseline `feature/stylized-realism` at `692930b`. [Working rules](../../AGENTS.md).

## Playable slice

- Passes 1–3, local FPS, deterministic [scene builder](../Art/PlayableVisualPrototype.md) and Sculta pipeline are in place. Last [recorded layout](../Art/GraphicsOverhaulProgress.md) in SceneForCodex uses 100 m, 435 main trees, 168 distant trees and 23,977 ground placements.
- Pass 4 shipped in `06cdb38`. EnvironmentAudioBuilder binds five step profiles, forest beds and pooled calls, a blended cabin zone with filtering and reverb, generator, stove and fire ring. [Mixer, switches and licenses](../Art/EnvironmentalAudio.md). The generator uses a local switch until bound to BaseGenerator. The fire ring starts silent. The door is static and has no opening sound.
- Fullscene already has FPS interaction, inventory, sales, shared debt, day/night, threats and Mirror host/client code. SceneForCodex uses the offline player. The full expedition loop and multiplayer have not been validated in this slice.

## Handoff checks and next work

- Confirmed local Unity 6000.0.34f1, Git 2.50.1, Node 22.16.0, npm 11.4.1 and Sculta CLI 0.4.7. Unity MCP is declared in Packages. Neither Unity nor Sculta MCP is connected to this session. CLI and editor builders suffice.
- Unity batch compilation on 2026-12-17 exited 0 with no C# errors or warnings. Unity Version Control separately reported malformed local `client.conf`. Git works. No global configuration changes.
- Manual checks pending for footstep surfaces, doorway transitions, emitter switches, motion and 1080p performance after dressing and audio.
- Pass 5 adds runtime FieldGlove meshes and PrototypeHands to the offline camera through PrototypeLocalSession. Build Visual Prototype and Setup Player bind the same materials and starter kit as the saved scene. An empty inventory receives medkit, flare and mushroom on Play. Use 1–4 or wheel, G to drop and E to recover. Slot 4 starts empty.
- Unity Roslyn compiled runtime and editor assemblies with project response files. Editor was open. Rebuild and Play Mode remain untested. Check palm alignment, near-wall clipping, sprint, crouch, jump, slot changes and use/drop. Hands use procedural motion with a fixed finger pose.
- Next is Pass 6, integrating loot, selling and shared debt into the slice. Replace the demo kit with actual pickups. Later integrate weather and threats (7), co-op (8) and scaling (9).
