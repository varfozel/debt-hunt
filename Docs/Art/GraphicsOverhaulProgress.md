# Graphics Overhaul Progress

## 2026-12-15 — Stage 0 audit

### Completed

- Confirmed Unity MCP connectivity and collected live editor, scene, pipeline, renderer-feature and Console information.
- Confirmed Blender is installed but its MCP add-on is not reachable; Blender work started later, during Pass 2.
- Recorded Scene View and Play Mode lobby baselines in `Docs/Art/Captures/`.
- Inspected the repository README, scene inventory, existing generator utilities, material/prefab/texture inventory, URP settings and current Git state.
- Verified the active branch is already `feature/stylized-realism`; did not create or switch branches.
- Wrote the audit and staged implementation plan in `GraphicsOverhaulPlan.md`.

### Validation results

| Check | Result |
| --- | --- |
| Unity Console before Play Mode | No errors. |
| Unity Console after Play Mode | No errors; two expected AudioListener warnings before player spawn, plus one MCP package WebSocket warning after stopping Play Mode. |
| Play Mode | Enters Mirror lobby; KCP transport initializes. |
| Initial performance data | Not representative: no gameplay camera / no Host-created player, therefore the renderer endpoint returned zero draw calls. |
| Existing scene safety | Preserved. The original unsaved scene was left untouched during the audit. |

### Preserved user work

The worktree contained numerous pre-existing modified assets across materials, prefabs, terrain layers, packages and Build Settings. No existing file was regenerated, reverted, saved, moved or deleted.

## 2026-12-15 — Vertical slice in `SceneForCodex`

The user saved the dedicated scene, resolving the untitled scene blocker. The first slice used existing vegetation, 78 trees, a ranger cabin, rock and prop meshes, a 100 × 100 m terrain, separate trail and floor meshes and a review camera. Its [first review image](Captures/visual-prototype-eye-level-01.png) predates Pass 2.

## 2026-12-15 — Visual Quality Pass 2

### Matched views

All pairs use the same world positions, targets and 1280 × 720 framing. Terrain elevations changed under the cameras. The saved review camera sits 1.64 m above the new road. The table uses the original, fixed coordinates for comparison.

| View | First slice | Pass 2 |
| --- | --- | --- |
| 0 · Road entrance | [Before](Captures/before-0.jpg) | [After](Captures/after-0.jpg) |
| 1 · Cabin approach | [Before](Captures/before-1.jpg) | [After](Captures/after-1.jpg) |
| 2 · Bend and fork | [Before](Captures/before-2.jpg) | [After](Captures/after-2.jpg) |
| 3 · Forest edge | [Before](Captures/before-3.jpg) | [After](Captures/after-3.jpg) |
| 4 · Porch | [Before](Captures/before-4.jpg) | [After](Captures/after-4.jpg) |
| 5 · Ground beside road | [Before](Captures/before-5.jpg) | [After](Captures/after-5.jpg) |

Additional views show [branches and bark](Captures/detail-0.jpg) and [the forest floor](Captures/detail-1.jpg).

### Visual iterations

1. The [first terrain pass](Captures/ridge-0.jpg) brought the slope and tree crowns too close to the camera. Lowering the trail and opening a sight line revealed the [cabin clearing](Captures/open-0.jpg).
2. The [ground cover pass](Captures/meadow-0.jpg) exposed excess density. Thinning the edges, varying plant scale, clustering rocks and adding warm window light made the [porch](Captures/porch-1.jpg) easier to find.
3. Dark strips on the slope came from tiling a prop atlas. The fourth terrain layer now samples an existing grass pair. The [branch pass](Captures/sprays-1.jpg) added side shoots to break up the canopy.
4. The [cloudy sky pass](Captures/overcast-0.jpg) highlighted flat distant branch ends. Tapered tips, staggered branches and more upper canopy improved silhouettes. Final close-ups led to thinner blades with surface variation, irregular pebbles and revised normals.

### Implementation and scope

- Reused the scene and terrain asset. The height field is 513 × 513 with 512 × 512 layer weights. A variable-width track, separate path to the hut, wheel ruts, patches of mud and raised perimeter replace the two old surface overlays, which are disabled.
- Blender 5.3.1 exported five firs, five pines and the branch texture. Each prefab has three mesh levels and a trunk collider. The terrain holds 435 trees and saplings. Another 168 low-detail trees break up the skyline.
- Eight meshes supply 24,094 placements including grass, dry blades, ferns, pebbles, mushrooms and litter. The ground renderer batches instances in 12 m cells with frustum checks and two distance limits of 13 and 28 m. Moss comes from surface textures. Roots are part of the near tree meshes.
- Existing PBR maps supply terrain, rock, wood, bark and metal detail. No new third-party assets were downloaded. The Blender MCP listener was unavailable, so the background Blender Python API performed the exports. Unity MCP ran scene edits, captures and checks.
- Scene-local URP changes include a 32° sun, soft shadows, cool ambient light, a cloud sky shader, one exponential-squared fog layer, warm practical lights and a dedicated ACES profile with high SMAA on the camera. The existing PC renderer already had SSAO enabled.
- Main scenes, gameplay, Mirror, shared render pipeline settings and Build Settings stayed outside this pass.

### Validation and measurement

The saved scene has four roots. Checking 7,285 components including inactive objects found zero missing scripts, broken visible object references, empty MeshFilters or missing and unsupported renderer materials. All 435 LOD groups have three levels. Local asset GUIDs held across rebuilds. The final Unity Console check returned no errors or warnings.

The automated Play Mode test stalled twice, with transient MCP socket warnings. Exclude those runs. The replacement test used Unity 6000.0.34f1 Windows Editor, DX11, PC quality, RTX 2060, 16 GB system RAM and a 1920 × 1080 render texture. Each view received five warm-up renders and 45 timed samples. The URP end-camera callback confirmed all 200 renders. Times include CPU submission and a synchronous one-pixel readback to wait for the GPU.

| Fixed view | Mean ms | Median ms | P95 ms |
| --- | ---: | ---: | ---: |
| Road entrance | 11.40 | 9.94 | 12.44 |
| Cabin approach | 8.69 | 8.66 | 9.22 |
| Bend and fork | 8.77 | 8.73 | 9.42 |
| Forest edge | 8.51 | 8.52 | 8.90 |

These measurements cover fixed-camera rendering only. Standalone frame rate, memory peaks, moving-camera shimmer, LOD transitions and Mirror gameplay remain unverified. Review thin foliage and the distant tree silhouettes in motion before integration.

### Reproduction

Open only the saved `Assets/Scenes/Archive/SceneForCodex.unity` in Edit Mode. The assets are ready to view without rebuilding.

- `DebtHunt/Art/Capture SceneForCodex review` refreshes the six after shots and two detail views, leaving the baseline intact.
- `DebtHunt/Art/Measure SceneForCodex 1080p` logs the four-view test in the Console.
- For model edits, run `blender -b --factory-startup --python-exit-code 1 -P Tools/ArtPipeline/Blender/boreal.py` from the project root and wait for Unity import.
- `DebtHunt/Art/Rebuild SceneForCodex forest` uses seed 8651, replaces the generated subtree and terrain layers, updates local assets, adjusts the visual dressing and lighting, then saves the scene. Preserve any hand edits to generated content before rebuilding.

Await art direction approval before moving any assets into gameplay scenes.

## 2026-12-15 — Playable prototype

Use **Debt Hunt → Scene Builders → Build Visual Prototype**, then press Play. [Setup and controls](PlayableVisualPrototype.md) · [Player camera](Captures/playable-0.jpg)

The saved demo uses the existing PlayerNetworked prefab in offline mode. The local session activates the player in Start after Mirror prepares scene identities. The generated environment includes cabin floor, porch, rock, log and prop collisions. The review camera and listener switch off when the player is enabled.

Repeated builds and restoration after a 120 m preset produced the same placement hash with 435 trees, 168 background trees and 24,094 ground placements. The saved default uses seed 8651. A manual child inside the generated group blocked replacement as intended.

In Play Mode the character grounded, the cursor locked and a CharacterController movement probe entered the cabin and stopped against a wall and a trunk. The stationary Game view at 1366 × 583 averaged 118.2 FPS over 300 samples, with CPU frame time 8.45 ms and GPU frame time 3.55 ms. Keyboard, mouse and visual review remain with the user. Additional isolated testing was stopped on request.

## Environment Quality Pass 3

The cabin, service shelter and camp use 27 new Sculta-Pipe models alongside the existing catalogue. The interior has warm practical lights and open sight lines through glazed wall panels. The builder replaces the generated groups together, preserves the original disabled room blocks, and leaves gameplay code unchanged. The 100 m layout retains 435 primary trees and 168 distant trees, with 23,977 instanced ground placements after path exclusions. Wind bends the tips of needle sprays in the URP lighting, depth, normals and shadow passes.

One Edit Mode review covered the [stove and pantry](Captures/camp-0.jpg), [workbench](Captures/camp-1.jpg), [porch and shed](Captures/camp-2.jpg), [fire ring](Captures/camp-3.jpg) and [forest approach](Captures/camp-4.jpg). The previous Play Mode timing predates this pass. Motion and 1080p performance remain unmeasured.

## Pass 4 — Environmental audio

Added five surface profiles, a five-bus mixer, pooled forest sounds, cabin acoustics and state-driven prop loops to the builder. The saved scene retains the Pass 3 tree and ground placement counts. See [audio setup and sources](EnvironmentalAudio.md). Manual listening is pending.
