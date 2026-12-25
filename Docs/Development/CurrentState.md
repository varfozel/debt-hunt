# Debt Hunt — Campaign menu and compatibility

## Engine update to 6000.0.85f2 (prepared, not opened in Unity yet)

- Reason: [CVE-2025-59489](https://unity.com/en/security/sept-2025-01) affects every player built with a 6000.0 release before 6000.0.58f2. 6000.0.85f2 is the newest 6000.0 release that Unity Hub offers without an extended support plan.
- Changed: ProjectVersion.txt and the version named in README, AGENTS and TECHNICAL_STANDARDS. No code, scene, prefab or package changes. Prepared on a machine without Unity, so nothing here has been compiled or played.
- On first open the Editor reimports the project and rewrites Packages (URP 17.0.3 to 17.0.4) and possibly some ProjectSettings files. Review that diff and commit it to the same branch.
- Check before merging: no compile errors, **Validate Open World**, a new solo seed with save and reload, a host and client on two PCs, one Windows build. Compare an F8 capture with the old version. 6000.0.85f2 lists a [known issue](https://issuetracker.unity.com/api/v1.0/redirects/guid/UUM-156125) where a player can hang after repeated SceneManager.LoadSceneAsync calls. The campaign calls LoadScene instead, but still leave to the menu with F10 and start again several times.
- Players built with 6000.0.34f1 stay vulnerable. Rebuild them or stop sharing them.
- Test results below were recorded on 6000.0.34f1.

## Campaign menu

The Pass 9.5 follow-up runs on the Pass 10.1 world. Open `Assets/Scenes/DebtHuntWorld.unity` and press **Play**. No scene regeneration is needed. Both peers need the updated scripts.

- **Соло** and **Створити сервер** share the owner's local save list, sorted by modification time. Select a world code to see the day, balance and debt. Use **Оновити** after an external save change. An unused code starts a new campaign. Invalid slots stay on disk with launch disabled. **Приєднатися** uses the host address and UDP port independently of local saves. F10 returns to the menu.
- World generator v2 and save format 1 remain unchanged. Saved and received recipes must fit the scene grid and supported generation ranges. LAN protocol 1 additionally compares spawnable names and GUIDs, ordered POI markers and collider metadata before client generation. The existing terrain and placement digest still gates Ready and AddPlayer. This detects content mismatches, not every code or mesh change. It does not authenticate players. Older builds cannot join this protocol.
- **Debt Hunt → Scene Builders → World Settings** shows grid and seam counts, checks settings before generation and uses the edited recipe for **Build POIs**. Partial rebuilds require a matching open world. The menu command outside the window still reads the saved layout. **Validate World Seeds** skips duplicate seed values.
- **F8** starts or ends a local traversal capture during play. Frame rate and p50/p95 frame times cover the latest 600 frames. Draw and SetPass show the latest available counters. A dash means unavailable. Memory is Unity allocated memory. Sector visits and crossings accumulate until capture stops. POI visits use proximity to authored centres sampled about once a second. Ending capture writes the summary to the Unity log. These counts do not establish room accessibility.
- Unity 6000.0.34f1 Roslyn compiled both assemblies using the project's response files without compiler diagnostics. The Editor was already open. Play Mode, live LAN admission, Mirror weaving, manual traversal and target hardware performance remain unverified for this change.

### Next checks

Use an unused seed, verify the slot preview after F10, then join a matching host and compare the seed and inventory after a reconnect. Verify a mismatched peer gets a clear rejection. With F8 active, walk from the cabin through a tile boundary into a building, open and close its doors and return beyond the streaming radius. Compare separate forest, settlement and night captures. Use the Unity Profiler for GPU timings and memory peaks on the target hardware.

### Repository hygiene

Keep art sources, queue scripts, validation reports and Unity assets with their metadata in Git. Python caches, pipeline logs, Blender backup files and local Windows player output are ignored.

## Pass 10.1 production integration

The campaign scene is `Assets/Scenes/DebtHuntWorld.unity`. See [asset integration and validation](Pass101Integration.md), the [variant inventory](ProductionAssets.md) and the [source hash ledger](ProductionImport.json). ArtProduction remains the source delivery. Use **Debt Hunt → Art Tools** for incremental imports and **Debt Hunt → Scene Builders → Build Full World** for the campaign. Play in the Editor and choose solo or LAN. The visual prototype and FullSceneGenerator remain separate.

Unity validated 156 imported variants across 104 IDs, 58 directly updated prefabs and 16 POI templates. Seed 8651 passed one full generation with 13 clear portals, 30 loot sockets, 16 streamed tiles and a single FPS rig. The player body remains pending artist review. Check the updated visuals, interactions, proxies, multiplayer and frame time manually.

## Pass 9.4.1 navigation baseline

Latest work on `feature/stylized-realism` follows 1cbb6d3. See [Pass 9.4 integration report](Pass94Integration.md) for exact menus, validation evidence, measurements and open checks. The prototype and earlier pass notes below are historical. [Working rules](../../AGENTS.md).

## Playable slice

- Passes 1–3, local FPS, deterministic [scene builder](../Art/PlayableVisualPrototype.md) and Sculta pipeline are in place. Last [recorded layout](../Art/GraphicsOverhaulProgress.md) in SceneForCodex uses 100 m, 435 main trees, 168 distant trees and 23,977 ground placements.
- Pass 4 shipped in `06cdb38`. EnvironmentAudioBuilder binds five step profiles, forest beds and pooled calls, a blended cabin zone with filtering and reverb, generator, stove and fire ring. [Mixer, switches and licenses](../Art/EnvironmentalAudio.md). The generator uses a local switch until bound to BaseGenerator. The fire ring starts silent. The door is static and has no opening sound.
- Fullscene remains separate. SceneForCodex now offers solo and Mirror LAN sessions. Multiplayer play testing is pending.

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
## Pass 8 — LAN co-op

- Play with player generation enabled. Choose solo, host or join by host IP and UDP port (7777 by default). F10 returns to the menu and ends the session for everyone if the host leaves. No relay, host migration or persistence.
- PrototypeNetworkManager extends DebtHuntNetworkManager. PrototypeTrade validates the sender at the cabin. Host owns clock, weather seed, debt, loot, navigation, wolf and dawn revival. A departing teammate drops inventory. Extra cases and bars cover the four-player debt. Keep the same builder settings and build on all peers.
- Pass 8 two-player manual checks confirmed connection, separate inventories, sales and shared balance. Initial remote flashlight and held item visuals were missing.
- Test with **Debt Hunt → Scene Builders → Build Co-op Windows Player** into a separate output folder. Host in Editor and join from Player at 127.0.0.1 or LAN IP. Check 2–4 players, fifth rejection, one listener per client, concurrent pickup, sale, items, night, death, backpack, dawn, late join, disconnect and payment. Verify before Pass 9 scaling.

## Pass 8.1 — remote equipment

- Use the same updated build on every peer. PlayerInventory sends slots only to the owner. NetworkPlayerSetup publishes the server-selected item ID and copies render geometry to Visual/ThirdPersonItemSocket. PlayerFlashlight reuses body yaw, sends quantized pitch at up to 12 Hz over the unreliable channel and interpolates a shadowless remote spot. No separate flashlight mesh was available.
- Windows x64 Mono build succeeded with 0 errors and one Terrain detail shader warning. Verified Mirror-generated pitch and slot commands, SyncVar serializers, unchanged prefab root and one NetworkIdentity.
- Two-player manual testing of Pass 8 and 8.1 passed.

## Pass 9.1 — world terrain and roads

- **Debt Hunt → Scene Builders → Build Full World** creates or updates Assets/Scenes/DebtHuntWorld.unity. World Settings defaults to seed 8651 and a 1000 m square with 16 linked 250 m chunks. Seeded routes connect six reserved sites and a junction. SceneForCodex remains separate.
- Two Unity runs passed all 24 height and paint seam checks. Scene, layout and GUIDs matched across runs. Binary TerrainData hashes differed. Visual and performance checks remain manual.

## Pass 9.2 — biomes and streaming

- Build Full World, Build Vegetation and selected chunk rebuilds bake per-tile habitat masks and placements. Seed 8651 gives 22,805 conifers and 3,428 rocks after the 9.3 roadside clearings across pine forest, dense forest, rocky hills, meadow, wetlands and industrial clearings.
- World Settings controls densities, streaming distance (350 m) and LOD scale. Terrain, compact placement data and static collisions stay resident for all players. The viewing camera streams instanced detail in 16 m cells with prefetch and hysteresis. Ground cover fades by 28 m.
- Unity batch validation passed 24 seams, 16 obstacle meshes and near/far cache loading and eviction. Visual quality, frame rate and multiplayer remain manual checks.

## Pass 9.2 — procedural campaign worlds (generator v2)

- World Settings accepts a seed or Randomize Seed. Build Full World saves Layout.json. WorldRecipe drives shared Editor and runtime terrain, marsh, biome, site, road and vegetation generation. Fixed pad sizes reserve space for prefab entrances. The planner rejects blocked or steep connections and retries bounded layouts.
- WorldCampaign.Create(template, optionalSeed), Save/Load (JSON) and WorldGrid.Begin support one campaign per scene with a compatible grid. Collected socket IDs live outside streamed geometry. The caller owns storage and campaign startup. Generation is synchronous.
- Validate World Seeds checked eight seeds for repeatable layouts after JSON reload, independence from grass density and consumed spawn persistence. Seed 8651 passed seam and cache checks. Verify traversal and runtime performance in play.

## Pass 9.3 — modular locations

- **Build Full World** places saved prefabs. **Build POIs** reimports the 19 Kit GLBs (14 construction modules and 5 equipment/vehicle models), refreshes the 16 prefabs in Assets/Art/WorldLocations and rebuilds the saved world. Sculta sources use metres, 3 m bays and base-centred pivots. The base copies static cabin and camp geometry from SceneForCodex.
- One fixed base, two layouts each for sawmill, radio, settlement, storage and deep forest, plus five roadside sites. WorldPoi stores local road links, entrances, decor bounds, interaction, audio, loot and AI anchors. Use its stable Socket key for campaign state. Rendering follows camera range and LOD, colliders stay resident.
- Unity batch checks on seeds 8651 and 8976 found 11 sites each, 13 and 14 clear modular doorways respectively, and no duplicates on repeat placement. Manual first-person traversal, base access, visual review and FPS remain pending.

## Pass 9.3.1 — solo world exploration

- Build Full World places one PlayerNetworked scene instance facing the cabin. Press Play directly for offline FPS controls. WorldExplorer checks terrain slope, capsule clearance and access to the entrance and road, including after WorldGrid.Begin changes the seed.
- Look down in front of the spawn for one offline tools pickup. Use E to collect it, 1–4 to select a slot and G to drop it. Hands, HUD and interaction prompts reuse the prototype code. No campaign trade or network startup here.
- Two rebuilds placed the same rig. Headless Play Mode verified the FPS camera, listener, hands, HUD, grounding, controller displacement, pickup ray, inventory and relocation from seed 8651 to 8976. Keyboard and mouse feel and Space jump remain manual checks.

## Pass 9.4 — playable procedural campaigns (2026-12-18)

- Build Full World → Play now opens Solo / Host / Join. Pick a seed or randomize. Existing seeds resume automatically. Join uses the host IP and UDP port (7777 by default). F10 leaves. **Build World Windows Player** packages DebtHuntWorld alone. Keep the separate SceneForCodex build for the prototype.
- E picks up items, toggles cabin and residential doors, searches wooden crates once, sells carried valuables at the cabin repair bench or pays at the dining table. The first tools are outside the cabin. The existing team debt scales with party size.
- WorldNetworkManager reuses the prototype KCP catalogue and authority guards. Before Ready/AddPlayer, the host sends the v2 recipe and checks a SHA-256 digest over recipe, heights, vegetation payloads, routes, sites, variants and sockets. Matching builds are required. Static decor has no NetworkIdentity. CampaignState replicates sparse device changes on the shared clock/economy identity. Only the host rolls weighted POI loot and owns saves. Inventory remains owner-only.
- One JSON per seed in Application.persistentDataPath/world-v2-<seed>.json. Snapshot on changes, periodically and on leave. Saves include phase, debt, money, consumed IDs, door/crate states, dropped loot and private slots, hearts and light. Reconnect at base via a per-install PlayerPrefs token (trusted LAN only, no account authentication). Death backpack contents restore as loose items. NPC positions and combat progress are not persisted.
- Host/solo builds physics navigation and starts the existing wolf only on a connected route away from home. Moving doors carve obstacles. The hunt follows the shared clock. Unpaid dead players revive at dawn.

### Checks and limits

- Repeated full generation passed 24 seams and a single FPS rig. One Windows Mono x64 diagnostic build succeeded in 20 s with one URP terrain detail warning. Subsequent fixes used script-only compilation. No changes to vendor code. A temporary headless driver exercised live processes via game APIs, including moving test avatars to stations. Test code and saves were removed from the project and active campaigns.
- Seeds 8651 (solo), 8976 (host/client) and 42 (solo and host/client). Two local Windows processes matched world digests on 8976 and 42. Both had one camera and listener. Contested pickup produced a single owner, remote held mesh and light state replicated, both sales matched shared cash, cabin door toggled and a second crate search gave no reward. Reconnect restored inventory and device state. Restart restored solo inventory/night and host balance, collected IDs and device state.
- Headless measurements with 40 FPS test cap, no rendering. Baked seed 8651 preparation 66 ms. Fresh generation with hash 6.75–7.72 s, host navigation 1.60–1.74 s. Client launch request to local avatar 7.0–7.4 s. Four-second idle sample on 8976 measured host/client CPU 7.4%/3.1% of one logical core, working set 362/260 MiB. Not a GPU or FPS benchmark. Synchronous generation temporarily stalls the joining client.
- Unverified manually: real input, visuals, separate PCs, 3–4 players, full debt payoff, death/revival and extended combat. Unity Version Control still reports a malformed local client.conf. Standalone script compilation also reports legacy Mirror Rigidbody2D warnings.

### Pass 9.4 follow-up — world integration and performance

- Playable startup now divides terrain, biome, vegetation and collision preparation into frame slices. The lobby waits for the chosen recipe before cooking static obstacles. Joining clients finish local generation before sending proof. The v2 layout, spawn IDs, recipe and save format are unchanged.
- Build Full World validates POI entrances before saving. Use Debt Hunt → Scene Builders → Validate Open World for current-scene statistics, route connectivity, seam and rig checks. Keep roads on. Saved inventory and drops reserve consumed sockets even on incomplete old snapshots. Conflicting ownership fails load.
- Final Unity batch checks passed on eight recipes, two full tile layouts, 16 collision tiles, cache eviction, drop and carried-item regression and 36 compiled player assemblies. Local KCP late join on 42 reproduced the closed door, $85 balance and 26 remaining items. Solo 42 and 8976 restored after restart. No new EXE build.
- 1080p offscreen camera samples on RTX 3080, 1,139–1,319 draw calls. No valid separate GPU timing or target RTX 2060 certification. Pass 9 remains open for manual traversal and multiplayer hardware verification. See the report before repeating tests.

### Pass 9.4.1 — procedural wolf navigation

- CampaignHunt builds one HuntRoutes planner for the authoritative wolf on the existing physics NavMesh. First attempt a complete path. When a long query fails, use A* between sampled road points about 48 m apart, including both ends of each road. Test candidate links up to 110 m on the current mesh and recalculate each leg from the actual agent position. Only final arrival starts a patrol or investigation pause. No new scene objects, network messages, recipe changes or save migration.
- Patrol markers keep their verified positions. Campaign pursuit refreshes moving targets at most five times a second during ordinary tracking and remembers the last known position after sight loss. The old 148 m retreat clamp remains only for non-campaign hunts. Repeated lack of progress switches to search or another patrol rather than treating every partial route as an electric fence.
- WorldDevice gives authority-side door obstacles a minimum carving depth of .48 m. CampaignState records the frame when a door changes. The agent discards stale steering, waits for carving and replans, including during a blocked search. Sealed rooms use the reachable approach. Attacks also require line of sight. No door opening by AI.
- Headless Windows Mono diagnostics on 8651 / 8976 / 42. Each had 20 patrol markers and all 380 directed pairs of different markers connected. Complete lair-to-interior routes increased from 3/13, 2/14 and 7/15 direct to 13/13, 14/14 and 15/15 with segments. The wolf physically reached within 2.5 m of three targets at straight-line ranges 694.5 / 693.5 / 594.0 m via 9 / 11 / 10 legs. This used investigation movement at normal configured speed with accelerated simulation time and permanent night. Earlier 60-second night trials ended at dawn as designed.
- For one two-door house per seed the open route measured about 3.6 m, the alternative 22.4–22.6 m and the fully closed room had no complete path. Reopening the rear restored the detour. A chase initiated within melee range behind the shut front door left both hearts intact at 0.6 s and resulted in a hit and retreat after the detour. The harness used the existing Windows shell with script-only compilation, automated positioning and state triggers.
- Host + Client on localhost, seed 1217, reached 13/13 interior route checks vs 6/13 direct. During pursuit of a moving remote player both doors shut at 4.47 m range. The wolf stayed outside with no damage, then circled through the reopened rear entrance. Both processes reported one heart remaining and RetreatAfterHit. The client agent stayed disabled. Final Unity validation on 8651 found 11 stable locations and 13 clear doorways. Windows Mono script compilation returned 36 assemblies and exit code 0. No fresh EXE build, manual input test, separate machines or 3–4 player run.

### Pass 9.5 follow-up
- The builder, campaign menu, compatibility gates and opt-in profiling are covered at the top of this file. Runtime checks remain open.

### Original 9.4 changed files (4e0d6ef)

- Assets/Scripts/World: CampaignHunt.cs, CampaignState.cs, WorldDevice.cs, WorldNetworkManager.cs and their meta files, WorldExplorer.cs, WorldGrid.cs, WorldRecipe.cs, WorldStreamingController.cs, GameManager.cs, DayNightCycle.cs.
- Assets/Scripts: Inventory/LootItem.cs, Inventory/PlayerInventory.cs, Player/PlayerFlashlight.cs, Player/PlayerHealth.cs, UI/GameHUD.cs.
- Assets/Art/VisualPrototype: PrototypeExpedition.cs, PrototypeNetworkManager.cs, PrototypeSurvival.cs.
- Assets/Editor/ArtTools: WorldExplorerBuilder.cs, WorldPlayerBuild.cs and its meta file. Assets/Scenes/DebtHuntWorld.unity and Docs/Development/CurrentState.md.
