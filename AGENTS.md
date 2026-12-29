# Debt Hunt

Cooperative first-person survival horror. Leave the base, gather loot, survive, sell the haul and repay a shared debt. Target 2–4 players plus solo testing. Keep the cold forest and warm cabin palette.

## The campaign: start here

- Read [Docs/HANDOVER.md](Docs/HANDOVER.md) first (Ukrainian): state, what is weak, which file changes what. Work goes on in the branch `feature/playable-campaign`. The rest of this file describes the older prototype scenes, now in `Assets/Scenes/Archive`.
- The game is `Assets/Scenes/DebtHuntWorld.unity`, the only scene in the build. Its code is `Assets/Scripts/World`, the wolf is `Assets/Scripts/AI`. All numbers are in `CampaignRules*.cs`, which need no engine. State that everybody shares lives in `CampaignState*.cs` as levels, words and timers; they are synced and saved by themselves.
- Everything a player reads is written in English in the code, and so are the state, the network and the saves. `CampaignWords.T` translates it where it is drawn; the Ukrainian words are in `CampaignUkrainian*.cs`. Whoever adds or changes a text adds its line there. `SetText(format, ...)` of TextMesh Pro needs `CampaignWords.T(format)`, other new TMP texts need `CampaignWords.Dress`.
- A place that was emptied never refills.
- Both players need the same build. Raise `WorldNetworkManager.Protocol` when the network changes, `CampaignRules.Edition` when old saves can no longer go on.
- Whatever is random and shared comes from the world code, never from `Random` during play. Otherwise guests and saves disagree with the host.
- A new mechanic brings its goal, prompt, save and guest side at once.
- [Docs/Ideas](Docs/Ideas/README.md) is material to choose from, not a task list. Do not build from it unasked.
- Self-test, no window and no sound: `DebtHunt.exe -batchmode -nographics -dhtest smoke -dhout <folder>`. Exit code 0 is passed; read `summary.txt` in the folder. Run `smoke`, then the scenario of what you changed, and `host` with `join` for anything shared. See [CurrentState](Docs/Development/CurrentState.md) and [Tools/Campaign](Tools/Campaign/README.md).

## Two scene workflows

- Open one saved scene in Edit Mode outside Prefab Mode. **Debt Hunt → Scene Builders → Build Visual Prototype** opens, rebuilds, validates and saves `Assets/Scenes/Archive/SceneForCodex.unity`. **Visual Prototype Settings** provides partial rebuilds and validation. **Build Co-op Windows Player** packages this scene alone. Keep player generation enabled for Solo/Host/Join.
- PrototypeLocalSession selects solo or Mirror/KCP at runtime. Keep spawnable GUIDs in `Assets/Art/VisualPrototype/Resources/BorealCoop.asset` aligned with player, backpack, wolf and loot. Only the host spawns shared objects, bakes navigation, processes trades and revives players. See [co-op checks](Docs/Development/CurrentState.md).
- Change generation in `Assets/Editor/ArtTools` (VisualPrototypeBuilder, BorealPass, EnvironmentAudioBuilder). Keep hand-built roots outside VisualPrototype_World and the player. Boreal_Generated is replaceable. Preserve seed determinism, GUIDs, manual objects, one active listener, one audio manager and one cabin zone. Reuse NoiseSystem and pooled voices.
- **DebtHunt → Generate Full Scene (One-Click)** runs FullSceneGenerator and stage builders for the separate gameplay scene. Avoid changing fullscene for prototype work.
- `Assets/Scripts` contains player, interaction, inventory, base, AI and networking. PlayerInventory and LootDropZone feed GameManager's shared economy. Keep authority on the server. Reuse PlayerNetworked from `Assets/Prefabs`. Change network model geometry only under Visual. Preserve roots, identities, colliders and scripts. Leave Mirror sources untouched.

## Tools and budgets

- Unity 6000.0.85f2, C#, URP 17.0.4, Terrain, AI Navigation 2.0.15, Mirror 83.0.0/KCP. Keep .meta files with assets. Avoid committing Library, logs or machine-specific paths.
- `Assets/Art/VisualPrototype` holds runtime presentation including audio. Keep the 100 m layout, tree LODs, spatial culling and GPU instancing. No per-plant objects or per-tree audio. Target 60+ FPS at 1080p on RTX 2060. Measure before claiming performance.
- Author static props in `Tools/ArtPipeline/Sculta`. Use `npx.cmd -y -p sculta-3d@0.4.7 sculta eval --strict --scene --out Assets/Art/ProceduralProps/Name.glb Tools/ArtPipeline/Sculta/Name.sculta` for a single prop. Generate.ps1 rebuilds the entire set. Reuse existing GLBs and prefabs. Keep generation separate from Unity builds. Record free asset sources and licenses. No global installs or agent configuration changes without consent.
- Check status and branch first. Work on `feature/stylized-realism`, preserve user changes, update [CurrentState](Docs/Development/CurrentState.md) after each pass and commit only scoped changes locally. Ask before push or merge.

See [game and controls](README.md), [art plan](Docs/Art/GraphicsOverhaulPlan.md), [progress](Docs/Art/GraphicsOverhaulProgress.md), [builder](Docs/Art/PlayableVisualPrototype.md) and [audio sources](Docs/Art/EnvironmentalAudio.md).
