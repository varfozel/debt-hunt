# Debt Hunt — Campaign 0.3

## Campaign 0.3 — work for every day and night, a stalking wolf (2026-12-26)

Open `Assets/Scenes/DebtHuntWorld.unity` and press **Play**. All text in the game is English. Sections further down describe earlier passes. Where they disagree with this one, this one is right.

### How a campaign runs

- **Debt.** The first campaign of a player asks $1,200, $1,700, $2,200 or $2,600 for one to four players. After the first win it is $2,200, $3,400, $4,700 or $5,800, and every further win adds a quarter, up to twice as much. The wins of whoever owns the campaign count, and a saved world keeps its debt. Whoever joins later adds only the share of the days that are left. The collector comes at dawn of days 3, 5 and 7, waits 75 seconds, on the last morning 120, and wants 15%, 50% and 100% of the debt paid in by then. He climbs out of his truck, stands beside it, takes the money by hand and walks back before he leaves. The first time money is missing he takes the generator for one night. The second time, or on day 7, the run is lost. He credits $600 for a gold bar.
- **Nights.** Six, each with its own rule, announced at dusk. Introductions: the wolf keeps close to its den. Light: it sees a flashlight from twice as far. Two of them: two wolves. Hearing: blind to light, hears twice as far. The straggler: it follows whoever is farthest from the cabin. Siege: they come to the cabin.
- **Forest.** The world code also sets one condition: ordinary forest, full moon, fog, downpour, fuel shortage, the pack or greedy collector. The land ends in a high bank all round, nobody meets an invisible wall.
- **Cabin.** The generator starts with 35 of 100 units of fuel and burns .25 a second, a fuel can adds 50, a copper coil halves the consumption. While it runs, the fence keeps the wolf out, and every wolf at the wire costs extra fuel. The workbench sells, the table pays, the radio orders supplies, the map shows the places. The stove turns three forest mushrooms into a brew that heals a wound and a bite. Scrap metal wedges a door. When everybody lies down on the bunk, the hours run nine times as fast, and fuel with them. At night that works only after midnight, which is half of it. Nobody sleeps while the fence is dead, something touches the wire or knocks, the collector waits, or in the night of the siege.
- **Places.** Each gives something and asks a price.
  - Sawmill: turns a fuel can into $180 once a day, in three parts of $60. The saw jams once and dies if nobody frees it. The whole forest hears it.
  - Radio mast: a copper coil repairs it for a day. It tells what pays double tomorrow and where the wolf is, and it carries radio voice.
  - Village: one ration a day for a wounded player, a handcart for six things, and a bell.
  - Depot: sealed containers. Opening one costs old tools or an axe. In one of them something scratches.
  - Den: artifacts and gold. The wolf sleeps there by day.
  - Lookout: a ladder, a lamp that can be seen from everywhere, and binoculars that show where things lie and where the wolf is. No place for a whole night: after seventy seconds the wolf smells whoever sits up there, takes hold of the ladder, and forty seconds later throws him off.
  - Camp: a fire for 100 seconds that keeps the wolf away, once a day. Two mushrooms roasted on it heal a heart.
  - Shelter: the trader buys everything at half price and swaps one kind of thing a day.
  - Truck: needs a copper coil, old tools and a fuel can. After 18 seconds of warming up everybody close to it escapes.
  - Woodshed: a new axe every morning.
- **Work.** Every morning the radio offers a job for the day and, from day 2, one for the dark: sell three pieces of scrap, bring four things on the cart, read a note, light the lamp on the tower, stay close to the wolf for a while, ring the bell and so on. Pay is between $90 and $260. Nobody has to do them, and both end at the next dawn. The jobs come from the world code.
- **The safe.** It stands in the cabin and takes four digits. Each is pencilled on the note of a quiet place: Lookout, Camp, Shelter, Woodshed. Inside are a gold bar, a shock spear, two flares and the thirteenth note.
- **Finds.** On day 2 a crate from the collector's truck lies beside a road until dusk, on day 3 a dead man's backpack lies where the crows circle. Days 4 and 5 bring one of each.
- **Bear traps.** Five rusty ones lie near the Den and the Village, more can be bought for $60. A trap holds the wolf for 4.5 seconds and a player for 3. Whoever sees it can jump over it.
- **For the cabin.** The radio also sells braces for the door ($100), tin cans on the fence ($50), yard lights that keep the wolf farther away and cost fuel ($140), and an atlas that counts what still lies at every place ($120).
- **At night.** At midnight the wolf howls once from where it is, unless somebody is within 50 metres. The generator chokes once a night from the third night on, somebody has to clear it. The radio sometimes says where the wolf is, and one time in four it lies. The mast can be used to listen for 20 seconds, then everybody sees the wolf for a minute and a half. The bell of the village draws it there, once in four minutes. A whistle (`Q`) is heard by friends, and by the wolf.
- **The Den** can be fed: two relics that somebody carried and left near the lair before dusk keep the wolf close to home that night. In the night of the siege only one wolf comes then.
- **The wolf** no longer attacks on sight. It circles at the edge of the light, backs away from a lamp, and comes when somebody runs, turns his back or its patience ends. Lamps and torches stutter when it is within 18 metres.
- **Voices.** `V` carries as far as a voice does, `B` over the radio while the mast works. From the second night on the forest may say a few words of a friend to somebody who is alone outside, from where a wolf stands. The pieces live in memory only, each is used once, and *The forest may repeat voices* in the settings switches it off for both sides.
- **Bites and death.** A bite lets the player feel where the wolf is, and makes him growl until the brew heals it. The dead come back at dawn for $150 each, taken from the cash box or added to the debt. A defibrillator brings a friend back at once. When all are dead the night ends early.
- **Endings.** Pay and go home (`Extracted`). Pay, stay for the last hunt and kill the wolf (`CompleteVictory`). Escape in the truck (`Escaped`). Miss the payments or die in the last hunt (`Defeated`).
- **Friends.** Up to four players over UDP 7777. Games in the same network are found through UDP 47771. Friends elsewhere type a code. The host has to allow that, and his router has to support UPnP. The network protocol is 6: name and perk travel with the join request, older builds cannot join.
- **Saves.** Still one `world-v2-<seed>.json` per world, format 1.

### Where the code is

- `CampaignRules.cs` holds the numbers and decisions without engine types, so a console test can run it alone. `CampaignState*.cs` is the authority of the host, split into Debt, Night, Base, Places, Items, Crew, Prompts, Tricks, Jobs, Stash, Finds, Fittings, Traps, Listen and Bunk. `CampaignHunt.cs` leads the wolves.
- `CampaignScenery*.cs` adds light, fire, smoke and moving things on every machine alike. `CampaignScenery.Things.cs` places the safe, the bell, the binoculars, traps and finds, with plain boxes where the kit has no model yet. `CampaignBodies.cs` moves the people, `PrototypeHands.cs` the first person arms, `CampaignVoice.*.cs` carries voices and their echo. `CampaignFx.cs` has the flare and the lightning of the spear. `CampaignSound.cs` plays named cues. `CampaignHud*.cs`, `CampaignMenu*.cs` and `CampaignLobby.cs` are the screens. `CampaignOnline.cs` finds games, `CampaignVoice.cs` carries voices, `CampaignNotes.cs` has the notes in the forest. `CampaignWarm.cs` draws every surface once behind the loading screen, so that nothing stands still when the wolf turns up for the first time. `CampaignBounds.cs` puts whoever falls through the ground back on it.
- `Assets/Campaign/Resources/CampaignKit.asset` lists every prop, sound and material that is placed or played at run time. A new name in the code needs a line there, otherwise it is missing in a build.
- `Assets/Campaign/Shaders` has `DebtHunt/Glow` for fire, lamps and sparks, `DebtHunt/Smoke` and `DebtHunt/Rain`. They work without material keywords, in Forward+ and with fog.
- `BorealCoop.asset` lists all 17 things that Mirror may spawn, the bear trap is the newest. New ones: `Canister.prefab`, `Axe.prefab`, plus the shock spear and the defibrillator that were missing.
- `DebtHuntWorld.unity` is the only scene in the build. The four older scenes are in `Assets/Scenes/Archive`. Keep `SceneForCodex.unity`: **Build POIs** copies the cabin and the camp from it.

### How things move

- **Arms of the player.** `PrototypeHands.cs` takes every thing by its handle. `HeldPose` in `CampaignBodies.cs` says where the fist is, which way the thing points and how heavy it is. The arms follow the view like weights on a spring. Steps, breath, a landing and a run come from the movement of the player, blows and throws follow a short path of keys. The spear and the blow of the axe take both hands.
- **People.** The Animator plays a clip, then `CampaignSteps.cs` corrects the pose. A boot that carries stays where it came down, who turns or stops takes real steps, the body leans into every change of speed and gives in the knees. `CampaignArms.cs` moves the arms, `CampaignEyes.cs` the eyes, `CollectorBody.cs` gives the collector the same steps.
- **Wolf.** `WolfMotion.cs` does the same for the wolf: paws stay on the ground and follow the slope, the stride fits the speed, the body leans into a curve and goes back on its haunches when it stops. `WerewolfAI.cs` decides where it goes and how fast it may turn.
- **Ravens.** `CampaignRaven.cs` flies all of them: the flocks beside the roads, three over the Den by day and the bird a dead player turns into. They take off against the way of whoever comes, circle, come back and land.
- **Things.** `CampaignScenery.Sway.cs` swings the lamps on their hooks, in the wind and when a door is rammed. It also shakes the generator and turns the saw blade. Doors swing and shudder in `WorldDevice.cs`.
- All of it is worked out on every machine from positions and states that are sent anyway, so nothing here needs the network.
- Every one of these must stand a frame that takes no time. The pause menu of a solo game stops the clock, and one division by zero never leaves a spring again.

### Changed settings

- The company name is now `varfozel` instead of `DefaultCompany`. Unity keeps saves and settings in a folder with that name, so this version does not find the worlds of older builds. To keep them, copy `%USERPROFILE%/AppData/LocalLow/DefaultCompany/Debt Hunt` to `%USERPROFILE%/AppData/LocalLow/varfozel/Debt Hunt`. Options of older builds (Unity keeps them in the registry under the company name) start from their defaults again.
- Version 0.3.0. The window can be resized. The game keeps running in the background, so a host who switches to another window no longer stops the game for his friends.
- `com.coplaydev.unity-mcp` is gone from the packages. Nothing in Assets used it, and it needed git and a network connection. `com.unity.nuget.newtonsoft-json` is now named directly, because four editor scripts use it.

### Checked outside the Editor

- Player and editor scripts compile with the compiler of 6000.0.85f2.
- 36,951 GUID references in 3,642 text assets were followed. None is broken in the game itself. Dead ones remain inside the vegetation pack `Assets/ZNS3D`, in `PC_Renderer.asset`, `DefaultVolumeProfile.asset`, the two `DefaultNetworkPrefabs.asset` and the icon of `Readme.cs`; they were there before this pass. 360 references could not be judged, and 23 assets are saved in binary.
- The three shaders compile in all 126 variants for shader models 4 and 5. Fire, lamps, smoke, rain, sparks, flare and lightning were rendered at 1080p in a small Direct3D program, not in Unity.

### Not verified yet

- Windows builds run since 25 December. The self-test plays them, a person has only tried the first one for a short time. Nobody has played a campaign from the first day to an ending by hand.
- Look and cost of the effects inside Unity, and the frame rate on an RTX 2060.
- Two to four PCs: join by code through a real router, voice, handcart, leaving and coming back.
- Continuing a world that was saved by an older build.

### Next checks

Go through [the release checklist](ReleaseChecklist.md).

## Engine update to 6000.0.85f2

- Reason: [CVE-2025-59489](https://unity.com/en/security/sept-2025-01) affects every player built with a 6000.0 release before 6000.0.58f2. 6000.0.85f2 is the newest 6000.0 release that Unity Hub offers without an extended support plan.
- Changed: ProjectVersion.txt and the version named in README, AGENTS and TECHNICAL_STANDARDS. Since 2026-12-25 the project has been opened, imported, built for Windows and tested with it.
- `Packages/manifest.json` and `packages-lock.json` now name the versions that this Editor carries (URP 17.0.4, AI Navigation 2.0.15 and others), and the first import on 2026-12-25 left both files as they were. Review any ProjectSettings diff after an import and commit it to the same branch.
- Check before merging: no compile errors, **Validate Open World**, a new solo seed with save and reload, a host and client on two PCs, one Windows build. Compare an F8 capture with the old version. 6000.0.85f2 lists a [known issue](https://issuetracker.unity.com/api/v1.0/redirects/guid/UUM-156125) where a player can hang after repeated SceneManager.LoadSceneAsync calls. The campaign calls LoadScene instead, but still leave to the menu with F10 and start again several times.
- Players built with 6000.0.34f1 stay vulnerable. Rebuild them or stop sharing them.
- Test results below were recorded on 6000.0.34f1.

## Campaign menu (earlier pass)

The Ukrainian labels, LAN protocol 1 and the menu described here are replaced by Campaign 0.2 above.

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
