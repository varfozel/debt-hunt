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
- Next is Pass 5, first-person hands, item presentation and animations on the local camera. Reuse inventory selection. Defer interactive door audio until the door can move. Later integrate economy (6), world hazards and weather (7), co-op (8) and scaling (9).
