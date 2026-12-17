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
- Pass 5 adds procedural FieldGlove meshes and PrototypeHands through PrototypeLocalSession. Check grip, clipping and motion manually. Fingers have a fixed pose.
- Pass 6 replaces the starter kit with 12 pickups on the main road and cabin fork. Build Visual Prototype and Setup Player serialize the layout. PrototypeExpedition creates it on offline Play. Eight valuables total $1,915 against the default $1,000 debt. E interacts, 1–4 or wheel select, G drops. The cabin repair bench sells all eligible items through LootDropZone. The dining table uses BaseTerminal to pay GameManager once. GameHUD and InteractionUI show progress. Each Play starts fresh. No shop or endgame UI in this slice.
- Unity Roslyn compiled both assemblies with project response files. Editor was open. Rebuild and Play Mode remain untested. Check pickup, stacking, full inventory, drop, resale prevention, insufficient funds and payment. A coil, case, artifact and gold bar should leave $60 after payment.
- Pass 7 uses DayNightCycle's six-day schedule with the builder's daylight, seeded fog/rain, stronger wind and quieter birds. PrototypeSurvival builds navigation from physics colliders once at Play start before loot, excludes the cabin and filters patrol points by path completeness. Existing WerewolfAI hunts at night. Solo deaths leave a backpack and respawn at the road on the next dawn. Payment ends the hunt. Unpaid debt after night six ends the run.
- Both assemblies passed Unity Roslyn compilation. The open editor was left untouched. Manual checks pending for Build Visual Prototype and Play, startup bake cost, connected patrol, cabin protection, weather transitions, death/recovery and end conditions. N forces night, M advances day, F toggles flashlight. Avoid skipping the final night when testing the deadline.
- Pass 7 navigation fix. The Editor log showed 66 read-access warnings across seven mesh names. Runtime baking now substitutes oriented non-walkable boxes for unreadable meshes only. Both assemblies compiled. Check clearance around rocks and logs in Play and Player.
- Next is Pass 8, co-op. Move clock, loot, respawn and predator authority to the server before enabling network sessions. Pass 9 covers scaling.
