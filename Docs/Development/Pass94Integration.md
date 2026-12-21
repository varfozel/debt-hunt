# Debt Hunt | Pass 9.4 integration and performance follow-up

**Status** — The procedural solo and two-process LAN loop passed the automated checks below. Full manual traversal, sustained graphics performance and long-range wolf routing remain open. Pass 9 is awaiting those checks.

## Starting point

Branch feature/stylized-realism, HEAD 40dbd37, gameplay baseline 4e0d6ef. The checkout had unrelated local art, prefab, builder and scene edits. The validation reads those files in place. No scene save, prefab rebake, model replacement or change to ArtProduction is part of this patch.

| Pass | Existing functionality retained |
|---|---|
| 9.1 | 1000 m square, 4 × 4 tiles of 250 m, 257 height samples per axis, 256 paint samples, roads and pads |
| 9.2 | Generator v2, independent streams, six habitats, instanced trees and ground cover, per-tile static obstacle meshes |
| 9.3 | 16 layouts, 11 placed locations, deterministic variant and socket IDs, modular interiors and fixed base |
| 9.3.1 | Existing FPS controller and camera, slope and capsule tests, base approach clearance |
| 9.4 | Solo, host or join, KCP, recipe and digest admission, server loot and hunt, private inventory, device deltas, shared sale and debt, JSON snapshots |

## Changes and design decisions

- **WorldTiles.cs, WorldGrid.cs** — Editor builds and runtime drain the same terrain and placement loops. Yield checkpoints occur between row groups without restarting the random stream. Keep the synchronous Begin entry point for compatibility. The lobby runs the iterator and reports the stage and tile. A fresh TerrainData is released if interrupted before binding.
- **WorldExplorer.cs, WorldNetworkManager.cs** — Give generation a soft 14 ms CPU slice per frame. The host prepares before listening. A joining client generates locally, sends proof only after preparation, then waits for admission before Ready and AddPlayer. Reject a duplicate layout and suppress proof after disconnect. An interrupted session returns via F10. No per-instance network objects were introduced.
- **WorldStreamingController.cs** — Defer physics until the selected recipe is known. Previously OnEnable cooked the entire baked map even for a different campaign. Prepare one tile at a time, reserve 12 vertices and 60 indices per obstacle, reuse its matrix. Keep full terrain and collision resident for other players and server AI. Camera-driven eviction still discards visual cell transforms and cover, never authoritative gameplay objects. No extra pooling or scene partition system was added.
- **WorldRecipe.cs** — Reserve carried and dropped IDs while reading a snapshot, even if an older snapshot lacks the matching consumed entry. Reject conflicting ownership and duplicate profiles before spawning. WorldExplorer verifies the seed matches the save slot. Format 1 and generator v2 remain unchanged. Site identity is derived from kind and deterministic layout. Host persistence is per seed in Application.persistentDataPath/world-v2-<seed>.json.
- **WorldBuilder.cs** — Validate Open World inspects the loaded scene without saving, including seams, terrain binding, route connectivity, entrance checks, player rig and generation statistics. Generation now checks locations before saving and reports a roads-off configuration early. Validate World Seeds exercises an incomplete drop snapshot.
- **Documentation** — Docs/Development/CurrentState.md and Docs/Development/Pass94Integration.md. All seven source paths above are under Assets/Scripts/World except Assets/Editor/ArtTools/WorldBuilder.cs.

## Validation evidence

Unity 6000.0.34f1 on Windows. Final batch validation exited 0, 36 Windows x64 Mono assemblies returned by script compilation. No C# errors. All 16 obstacle meshes and near/far vegetation load and eviction passed. The inventory-only legacy record reserved its socket. A simultaneous drop record with the same ID was rejected. Reused the earlier diagnostic player shell, replaced its managed scripts for tests and removed temporary instrumentation afterwards. No new full player build. The harness launched sessions and moved the actor to a pickup and devices through game APIs. It did not drive physical keyboard input.

| Check | Evidence |
|---|---|
| Recipe regression | 8651, 0, 1, -1, int.MinValue, 42, 1217 and 987654. Ten routes each. Stable layout after JSON reload and changed ground-cover density. Consumed and restored drop checks passed. |
| Open world | 8651, 16 tiles, 24 height and paint seams, 11 stable POIs, 13 unobstructed modular portals, 30 authored loot sockets and 1,559,085 vegetation bytes. One FPS rig. |
| Reversed tile generation | 8976, 24 matching seams, 11 POIs, 14 portals, altered site positions and variants. Repeat placement reused the same instances. No saved scene mutation. |
| Host and late join | Host seed 42 picked up starter tools, closed cabin door, sold for $85. Joining process supplied 1217 locally but loaded 42. Both reported 26 loose items, $85, closed door, 2 players, one camera and listener per process. Matching digest oYCmIdtQIUVeUhlF0YL0Aor9uyrtwxzygqfUeprqvGc= also matches the prior synchronous run. |
| Restart | Solo restart on 42 restored the same digest, closed door, cash and 26 loose items. Save carried poi/0/tools in collected. |
| Solo fresh | 8976 matched prior synchronous digest, starter pickup 28 → 27 loose items, slot count occupied 0 → 1 → 0, $85 after sale. |
| Reused 4e0d6ef results | Earlier double pickup race, independent slots, remote equipment, repeated crate use, reconnect with held item, solo phase restoration and two full builder runs. Interaction code is unchanged. These cases were not all rerun through the new loader. |
| AI | 42 and 8976 had local paths across 15/15 and 14/14 open portals. Only 7/15 and 2/14 had a single complete path from the lair. The wolf selects reachable marks. Long-distance route segmentation and closed-door recovery remain separate work. |

## Performance

Headless KCP loopback on one PC. Seed 42 generation plus fingerprint took 6.881 s on host, 7.196 s on joining client. Launch to avatar took 9.19 s on host, 7.57 s on client. Host navigation took 1.738 s. Restored solo 42 generation took 7.133 s and solo 8976 took 7.389 s. These are wall times, not per-frame stalls. Compare the previous 6.75–7.72 s range. The objective was to let frames and network updates run during loading. Layout planning, physics cooking per tile, digest and NavMesh baking remain synchronous within individual steps.

A five-second stationary two-player sample at the 60 Hz headless cap measured host/client process CPU equivalent to 0.069/0.047 logical cores, 893/889 active transforms and 695 colliders each. KCP transport send callbacks counted 1.31/1.09 KiB/s of outgoing Mirror payload respectively, excluding protocol overhead. This is not a full network trace. Windows working set samples during the D3D11 solo startup reached 563 MiB on 42 and 484 MiB on 8976. A second artist process was running. No attribution of total GPU utilization to the player.

### Graphics measurements

The hidden window skipped normal rendering. Those update rates and the headless 60 Hz loop are excluded. For a second sample the standalone player explicitly rendered the real FPS camera into a 1920 × 1080 texture on an NVIDIA GeForce RTX 3080 under D3D11, with synchronous one-pixel readback to confirm output. This measures a stationary base view with the offscreen camera, not the monitor, full overlay UI, a moving co-op session or the target RTX 2060.

| Seed | Five-second renders/s after 24 warmups | Last main thread sample | Draw calls | SetPass | Triangles | Active transforms / colliders |
|---|---:|---:|---:|---:|---:|---:|
| 42 | 235.1 | 3.85 ms | 1,139 | 97 | 1,851,815 | 880 / 694 |
| 8976 | 239.0 | 3.71 ms | 1,319 | 96 | 1,526,799 | 884 / 690 |

Camera completion callbacks counted 1,200 and 1,219 renders including warmups. Render counts and main thread time are last-frame samples, not averages. GPU frame timing returned zero samples usable for attribution. A separate GPU time cannot be inferred from throughput. Measure GPU and frame percentiles on a visible player before making a hardware claim.

## Manual acceptance and reproduction

1. Unity 6000.0.34f1, one saved scene in Edit Mode, outside Prefab Mode. **Debt Hunt → Scene Builders → World Settings**. Use 1000 / 250 / 257 and Road Generation on. Set World Seed or Randomize Seed. Click **Build Full World** inside the settings window to apply edited values. **Debt Hunt → Scene Builders → Build Full World** reads the saved layout. It opens and saves Assets/Scenes/DebtHuntWorld.unity. Repeat once and verify one player, camera and listener. **Build POIs** is only for rebuilding authored kits and can rewrite source assets.
2. Run **Debt Hunt → Scene Builders → Validate Open World** for the active scene summary and **Debt Hunt → Scene Builders → Validate World Seeds** for recipe regression. Check the Console for the offending tile, route or portal. The former checks scene content, the latter uses a temporary layout object.
3. Press **Play → Соло**. Choose an unused seed to avoid continuing a campaign. Check WASD, mouse, Space, Shift and Ctrl. Interact with E. Visit the cabin, cross tile boundaries, walk the routes to the sawmill, radio tower, settlement, warehouse and danger site. Inspect marsh margins, roadside pads, doors and open interiors. Return after moving farther than the streaming radius. A consumed pickup must stay absent.
4. **Debt Hunt → Scene Builders → Build World Windows Player** produces the world-only client. Use the same revision for both peers. **Play → Створити сервер** on host. Sell porch tools at RepairBench and close CabinDoor. From another installation select **Приєднатися**, enter host LAN IP and UDP 7777. Use 127.0.0.1 for a local pair. Compare seed, digest, cash and door. Check one camera per local player and no duplicate avatars.
5. Both players try E on the same item. Only one inventory should gain it. Select 1–4, use G to drop, F to toggle a flashlight, check the remote hand and beam. Search a crate twice. Sell at the bench. Check shared balance and separate slots. Use TrestleTable for payment when funded. Leave with F10, reconnect with the same client profile and restart the host on the same seed. Check held and dropped items, chest, door, cash, debt and day. Use separate installations for 3–4 players because the profile token is per installation.
6. In a visible development player use Unity Profiler CPU, GPU, Rendering and Memory modules during forest traversal, a dense settlement, a chunk crossing and night pursuit. Record p50 and p95, GPU time, draw calls, SetPass and working set. Repeat with four players on target hardware. Manual input, sustained FPS and GPU cost, remote PCs, four-player load, extended combat and debt payoff remain unverified.

## Known limits

Synchronous NavMesh startup is still visible. Compatibility depends on matching content and generator version. Recipe and world hashes check generated data, not every mesh or shader. Authenticated internet accounts, arbitrary world migration, positions during combat and exact NPC state are outside this implementation. Campaign snapshots restore players at base. The pre-existing Unity Version Control client.conf warning and legacy Mirror warnings were left alone. Temporary profiles for test seeds 42 and 8976 were moved out of the active save directory. Existing seed 8651 was not used for gameplay writes.
