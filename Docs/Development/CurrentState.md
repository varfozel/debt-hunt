# Debt Hunt — 2026-12-17

Baseline `feature/stylized-realism` at `692930b`. [Working rules](../../AGENTS.md).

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

## Next passes
- **9.4** Connect campaign saves, server seed/version/settings handshake, authoritative spawn IDs, loot, AI and gameplay. Test reconnects and distant peers.
- **9.5** Finish builder and campaign UI, version compatibility checks, profiling and traversal regression checks.
