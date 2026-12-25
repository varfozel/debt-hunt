# Debt Hunt — Stylized Realism Graphics Overhaul Plan

## Audit baseline — 2026-12-15

### Project and tool state

| Area | Observed state |
| --- | --- |
| Unity | Unity 6000.0.34f1, Windows Editor; MCP session `debt-hunt` is connected and ready. |
| Rendering | URP, quality level `PC`, Linear color space, `PC_RPAsset` / `PC_Renderer`. HDR, soft shadows, 4 cascades, SSAO renderer feature and a global Volume are enabled. |
| Networking | Mirror with KCP; Play Mode reached the lobby successfully. |
| Blender | Blender MCP was offline. Pass 2 uses Blender 5.3.1 in background mode with the Python API. |
| Git | Active branch is `feature/stylized-realism`. The worktree already contains extensive uncommitted graphics changes in materials, prefabs, terrain layers, URP/package settings and Build Settings. They are preserved as user-owned work. |

### Baseline captures

- `Docs/Art/Captures/audit-current-scene-view.png` — current Scene View. The cyan NavMesh overlay is editor visualization, not scene art.
- `Docs/Art/Captures/audit-playmode-game-view.png` — Play Mode before a Host or Client is started; it correctly shows the Mirror lobby, so it is not a gameplay beauty shot.

### Scene and runtime observations

- The original editor scene was an unsaved, dirty generated scene. Its roots include `Base_Prototype`, `Forest_Prototype`, `Navigation_NavMesh`, `Werewolf_System`, `Global_PostProcess`, `NetworkManager`, `Managers`, `Canvas`, and `AmbientAudioManager`.
- The initial audit left that scene untouched.
- Build Settings contains `Assets/Scenes/SampleScene.unity` and `Assets/Scenes/Prototype_01.unity`. Other scene assets discovered include `fullscene.unity`, `TerrainScene.unity`, asset-package demos, and `SampleScene.unity`.
- Play Mode initializes `KcpTransport`. Before a Host is created there is no spawned player camera or AudioListener, yielding two expected `There are no audio listeners in the scene` warnings. No project errors were reported.
- The renderer statistics endpoint reports zero draws before a player camera is spawned; this is not a usable FPS or draw-call baseline. A host gameplay run is required for representative metrics.

### Existing art and generation systems

The repository already contains substantial, reusable graphics infrastructure rather than an empty visual prototype:

- `FullSceneGenerator.cs` is an idempotent full-scene generator. It explicitly removes prior generated roots, upgrades imported materials, invokes base/forest/stage builders, creates post-processing and audio, and marks the active scene dirty. It must **not** be run against the current unsaved scene.
- `ForestPrototypeBuilder.cs` builds a 320×320 m terrain, authored trails, five gameplay locations, a bunker hole, 920 seeded trees, rocks, GPU-instanced detail vegetation, resource points, real prefab visuals, and terrain layers. Its public build method also removes and recreates `Forest_Prototype`.
- `BasePrototypeBuilder.cs` builds the playable base, fence, shelter, generator, terminal, lighting, VFX and gameplay anchors. It replaces `Base_Prototype` when run.
- `AssetLibraryUtility.cs` converts imported material references to URP Lit, discovers real model assets by category, normalizes visual instances against collider bounds, strips visual-only colliders, and applies renderer material sets.
- `StylizedTextureUtility.cs` assigns Poly Haven-style PBR maps when present and otherwise produces deterministic tileable fallback textures; it also configures URP particle materials.

### Asset inventory

- 85 Unity materials under `Assets/Materials`.
- 34 prefabs under `Assets/Prefabs`.
- 114 Texture2D assets found in the initial texture query; the library includes PBR map sets for forest floor, mossy stone, rusty metal, swamp mud, trail dirt, tree bark, weathered concrete and wood.
- Real imported model/prefab sources are present for pine, oak, plane tree, shrub, grass variants, rock variants, fallen mossy log, crate, barrel, lantern, generator and gameplay props.
- Third-party notices exist for the imported free vegetation pack. Before adding any new external assets, record their source, version, attribution and commercial-use terms in a license manifest.

### Rendering baseline

`PC_RPAsset` currently uses render scale 1.0, HDR, MSAA ×1, shadow distance 50 m, four cascades, soft shadows, Per-Pixel main/additional lights (maximum four additional lights), LDR color grading and a 32-entry color-grading LUT. The active URP renderer has Screen Space Ambient Occlusion enabled.

## Approved scope for Visual Quality Pass 2

The user saved and selected `Assets/Scenes/Archive/SceneForCodex.unity` as the dedicated vertical slice. Keep this scene and its existing terrain identity. Work only on the visual environment, the accompanying local assets, review tools and captures. Preserve source materials, main scenes, Mirror, gameplay, navigation, project render settings and Build Settings.

1. Shape a winding, rutted road through a dense mixed conifer stand. Leave sight lines to the cabin, mark the fork with rocks and give the skyline a second band of trees.
2. Use the existing PBR maps, local terrain layers, ten original tree variants, three mesh tiers, instanced ground cover and a scene-local URP lighting setup. Record source and usage terms before importing any new third-party assets.
3. Compare fixed cameras after each visual adjustment. Check the saved hierarchy, material and mesh references, Console, and fixed-camera frame times. See [the progress log](GraphicsOverhaulProgress.md) for evidence and limitations.

## Integration gates

- Await the user's art direction review before transferring anything to gameplay scenes.
- Before production integration, profile a standalone build with a moving player and a Mirror host. Check LOD transitions, foliage shimmer, GPU overdraw, memory peaks, gameplay collisions and network references.
- Keep all production changes independent of scene-generation tools.
