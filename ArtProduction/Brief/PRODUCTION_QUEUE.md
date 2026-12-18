# Debt Hunt | Blender production queue

Read ART_DIRECTION.md and TECHNICAL_STANDARDS.md first. Use ASSET_MANIFEST.json as the assignment record. Work on a single batch at a time, deliver a fit sample before multiplying variants, then stop at the listed review. No Unity edits. The commissioning unit is a unique asset ID. A variant is a finished alternative, including the first model. LODs, left/right instances, rig fallbacks and optional adapter files do not add orders.

P0 covers gameplay or repeated structural interfaces. P1 covers location identity. P2 covers secondary storytelling and compatibility work. Finish both P0 batches before scaling up. The last batch serves the separate FullSceneGenerator workflow. Do not postpone gameplay models behind that batch.

| Category | Replace | Upgrade | New | Retained | Orders | Variants |
|---|---:|---:|---:|---:|---:|---:|
| Vegetation | 0 | 7 | 4 | 0 | 11 | 18 |
| Trees | 0 | 0 | 3 | 10 | 3 | 8 |
| Rocks and Nature | 0 | 3 | 5 | 5 | 8 | 19 |
| Modular Buildings | 10 | 16 | 1 | 2 | 27 | 40 |
| Industrial Equipment | 0 | 6 | 4 | 0 | 10 | 14 |
| Furniture | 0 | 6 | 3 | 0 | 9 | 16 |
| Interior Props | 0 | 5 | 5 | 3 | 10 | 15 |
| Exterior Props | 0 | 9 | 6 | 2 | 15 | 31 |
| Vehicles | 1 | 0 | 2 | 0 | 3 | 5 |
| Tools | 0 | 1 | 4 | 0 | 5 | 7 |
| Loot | 7 | 2 | 0 | 0 | 9 | 10 |
| Player Equipment | 3 | 4 | 1 | 0 | 8 | 8 |
| Characters | 2 | 0 | 0 | 0 | 2 | 2 |
| Total | 23 | 59 | 38 | 22 | 120 | 193 |

## 01 Fit and gameplay · 14 orders · 14 variants

First deliver the glove, OldTools and MilitaryCase side by side. Then check the hunter and beast in bind pose against their controller and eye measurements. Keep the spear tip and hand sockets visible in review overlays.

| Priority | Asset ID | Action | Variants | Subject |
|---|---|---|---:|---|
| P0 | DH_PLAYER_NETWORKED | REPLACE | 1 | silhouette of a working forester |
| P0 | DH_WEREWOLF | REPLACE | 1 | towering feral biped |
| P0 | DH_LOOT_COPPER_COIL | REPLACE | 1 | recovered relay conductor |
| P0 | DH_LOOT_GOLD_BAR | REPLACE | 1 | hoarded bullion |
| P0 | DH_LOOT_MILITARY_CASE | REPLACE | 1 | field issue hard case |
| P0 | DH_LOOT_OLD_TOOLS | REPLACE | 1 | abandoned mechanic roll |
| P0 | DH_LOOT_SCRAP_METAL | REPLACE | 1 | settlement salvage |
| P0 | DH_LOOT_SWAMP_ARTIFACT | REPLACE | 1 | bog relic |
| P0 | DH_FLARE | UPGRADE | 1 | signal tube |
| P0 | DH_FLASHLIGHT_BODY | NEW | 1 | shoulder search torch |
| P0 | DH_FUEL_CANISTER | UPGRADE | 1 | field petrol can |
| P0 | DH_HUNTING_WEAPON | UPGRADE | 1 | forged hunting spear |
| P0 | DH_MEDKIT | UPGRADE | 1 | folded dressing bag |
| P0 | DH_RANGER_GLOVE | REPLACE | 1 | one mirrored first-person hand |

## 02 Cabin and modular shell · 28 orders · 40 variants

Start with Deck, Portal, Leaf and Steps. Overlay two leaves shut and parked. Check a three-bay roof run and the separate Base assembly at .92. Verify the sale and payment surface heights before approving cabin props.

| Priority | Asset ID | Action | Variants | Subject |
|---|---|---|---:|---|
| P0 | DH_WOODEN_CRATE | UPGRADE | 2 | searchable shipping box |
| P0 | DH_REPAIR_BENCH | UPGRADE | 1 | ranger barter bench |
| P0 | DH_TRESTLE_TABLE | UPGRADE | 2 | cabin debt table |
| P0 | DH_FIELD_GENERATOR | UPGRADE | 1 | portable diesel unit |
| P0 | DH_LOGBOOK | UPGRADE | 1 | ranger debt book |
| P0 | DH_STORM_LAMP | UPGRADE | 1 | pressure lantern |
| P0 | DH_CABIN_DOOR | UPGRADE | 1 | ranger door |
| P0 | DH_CABIN_JOINERY | REPLACE | 1 | current cabin trim |
| P0 | DH_CHIMNEY_CAP | REPLACE | 1 | rain cap |
| P0 | DH_CHIMNEY_SHAFT | REPLACE | 1 | chimney core |
| P0 | DH_DOOR_AWNING | REPLACE | 1 | entry canopy |
| P0 | DH_FLOOR_VISUAL | REPLACE | 1 | ranger room floor |
| P0 | DH_FRONT_BAY | UPGRADE | 2 | ranger cabin facade |
| P0 | DH_GABLE_FRONT_0 | REPLACE | 3 | loft infill strip |
| P0 | DH_KIT_CONCRETE | UPGRADE | 2 | precast saw hall panel |
| P0 | DH_KIT_DECK | UPGRADE | 2 | mill loading floor |
| P0 | DH_KIT_GABLE | UPGRADE | 1 | triangular loft wall |
| P0 | DH_KIT_LEAF | UPGRADE | 2 | cottage double leaf |
| P0 | DH_KIT_PORTAL | UPGRADE | 1 | paired service entrance |
| P0 | DH_KIT_ROOF | UPGRADE | 2 | steep wet outbuilding roof |
| P0 | DH_KIT_STEPS | UPGRADE | 1 | two-rise entry stair |
| P0 | DH_KIT_TIMBER | UPGRADE | 2 | settlement shed siding |
| P0 | DH_KIT_WINDOW | UPGRADE | 2 | rural divided light |
| P0 | DH_ROOF_RIDGE | REPLACE | 1 | ridge cap |
| P0 | DH_ROOF_SLOPE_LEFT | REPLACE | 1 | cabin roof slope |
| P0 | DH_SIDE_BAY | UPGRADE | 2 | cabin flank |
| P0 | DH_WALL_BACK | REPLACE | 1 | rear cabin wall |
| P0 | DH_WALL_FRONT_HEADER | REPLACE | 1 | ranger entrance head |

## 03 World dressing and machinery · 37 orders · 64 variants

Review the two hall lengths, Radio feeder row and container row. Show the same truck at the roadside and under industrial lighting. Supply closed and part-separated source views for mechanisms.

| Priority | Asset ID | Action | Variants | Subject |
|---|---|---|---:|---|
| P1 | DH_FIRE_RING | UPGRADE | 2 | cold hunter fire pit |
| P1 | DH_JERRY_CAN | UPGRADE | 2 | camp fuel tin |
| P1 | DH_KIT_FENCE | UPGRADE | 2 | transmitter security fence |
| P1 | DH_KIT_FREIGHT | UPGRADE | 3 | short steel cargo container |
| P1 | DH_PALLET | UPGRADE | 2 | reuse timber skid |
| P1 | DH_SPLIT_FENCE | UPGRADE | 3 | settlement boundary |
| P1 | DH_TARP_TENT | NEW | 2 | abandoned rain shelter |
| P1 | DH_WAYPOST | NEW | 3 | unmarked junction post |
| P1 | DH_WELL | NEW | 1 | settlement yard well |
| P1 | DH_BUNK | UPGRADE | 2 | narrow ranger cot |
| P1 | DH_SPINDLE_CHAIR | UPGRADE | 2 | country kitchen chair |
| P1 | DH_SUPPLY_RACK | UPGRADE | 2 | stores racking |
| P1 | DH_WALL_SHELF | NEW | 2 | pantry shelf |
| P1 | DH_WOODEN_CABINET | UPGRADE | 2 | ranger wardrobe |
| P1 | DH_CABLE_REEL | NEW | 2 | utility drum |
| P1 | DH_DISH | NEW | 2 | relay parabolic link |
| P1 | DH_KIT_CABLE | UPGRADE | 2 | low feeder loom |
| P1 | DH_KIT_MILL_SAW | UPGRADE | 1 | vintage log rip saw |
| P1 | DH_KIT_SWITCHBOARD | UPGRADE | 2 | relay switch cabinet |
| P1 | DH_LOG_CARRIAGE | NEW | 1 | sawmill infeed trolley |
| P1 | DH_IRON_STOVE | UPGRADE | 1 | box stove |
| P1 | DH_MAP_BOARD | NEW | 1 | ranger notices without canonical world layout |
| P1 | DH_RADIO_RECEIVER | NEW | 1 | ageing shortwave receiver |
| P1 | DH_BERRY_CLUSTER | UPGRADE | 1 | picked berry sprig |
| P1 | DH_FOREST_MUSHROOM | UPGRADE | 2 | forest bolete |
| P1 | DH_SWAMP_MUSHROOM | REPLACE | 1 | bioluminescent bog fungus |
| P1 | DH_KIT_AWNING | UPGRADE | 2 | open loading lean-to |
| P1 | DH_KIT_LATTICE | UPGRADE | 1 | radio and lookout truss |
| P1 | DH_ROOF_TRUSS | UPGRADE | 1 | hand cut cabin frame |
| P1 | DH_WOODSHED | UPGRADE | 2 | roadside wood store |
| P1 | DH_DEATH_BACKPACK | REPLACE | 1 | discarded hunter pack |
| P1 | DH_DEFIBRILLATOR | REPLACE | 1 | rescue case |
| P1 | DH_AXE | NEW | 2 | chopping axe |
| P1 | DH_TOOL_BOARD | UPGRADE | 1 | ranger wall kit |
| P1 | DH_BERRY_BUSH | UPGRADE | 2 | wild lingonberry |
| P1 | DH_HANDCART | NEW | 2 | farm barrow with one collapsed wheel option |
| P1 | DH_KIT_TRUCK | REPLACE | 2 | derelict timber hauler |

## 04 Forest and wetland · 20 orders · 42 variants

Show near and far silhouettes beside one retained fir. Test pinned roots, bend weights and a solid ground-cover patch. New palette entries require a later integration decision.

| Priority | Asset ID | Action | Variants | Subject |
|---|---|---|---:|---|
| P1 | DH_DEADFALL | UPGRADE | 3 | wind snapped branch |
| P1 | DH_STUMP | UPGRADE | 3 | recent and rotting stumps |
| P1 | DH_BIRCH_SILVER | NEW | 3 | silver birch in damp clearings |
| P1 | DH_SNAG | NEW | 3 | flooded dead spruce |
| P1 | DH_BOG_REEDS | NEW | 3 | marsh rushes |
| P1 | DH_DRY_GRASS | UPGRADE | 1 | clearing fringe |
| P1 | DH_FERN_BROAD | UPGRADE | 1 | bracken |
| P1 | DH_FERN_FINE | UPGRADE | 1 | wood fern |
| P1 | DH_GRASS_ARCH | UPGRADE | 1 | path shoulder |
| P1 | DH_GRASS_BLADE | UPGRADE | 1 | shaded meadow |
| P1 | DH_RUST_CAP_SCATTER | UPGRADE | 1 | non-loot forest cap |
| P2 | DH_BRACKET_CLUSTER | NEW | 2 | birch polypores |
| P2 | DH_CONE_LITTER | NEW | 2 | trail edge fall |
| P2 | DH_MOSS_PAD | NEW | 3 | sphagnum hummock |
| P2 | DH_OUTCROP | NEW | 3 | exposed granite spine |
| P2 | DH_WINDTHROW | NEW | 2 | storm fall |
| P2 | DH_BIRCH_SAPLING | NEW | 2 | juvenile birch |
| P2 | DH_BILBERRY | NEW | 3 | noninteractive berry understory |
| P2 | DH_FIREWEED | NEW | 2 | regrowth after clearing |
| P2 | DH_SEDGE | NEW | 2 | peat tussock |

## 05 Supporting props · 16 orders · 28 variants

Submit grouped still lifes for settlement, mill, roadside camp and yard. Keep flat landing surfaces and interaction lanes free. Small details share pages.

| Priority | Asset ID | Action | Variants | Subject |
|---|---|---|---:|---|
| P2 | DH_FIRE_BUCKET | NEW | 2 | yard bucket |
| P2 | DH_SAW_WASTE | NEW | 3 | mill sweepings |
| P2 | DH_TARP_STACK | NEW | 2 | waterproofed stores |
| P2 | DH_COAT_RACK | NEW | 2 | entry hooks |
| P2 | DH_WASHSTAND | NEW | 1 | workers wash corner |
| P2 | DH_AIR_COMPRESSOR | NEW | 1 | garage pump |
| P2 | DH_BLANKET_ROLL | NEW | 2 | bedroll |
| P2 | DH_BOOT_PAIR | NEW | 2 | entry mat pair |
| P2 | DH_KETTLE | UPGRADE | 1 | enamel field kettle |
| P2 | DH_PANTRY_SET | UPGRADE | 2 | ration row |
| P2 | DH_RATIONS | NEW | 3 | interrupted supper |
| P2 | DH_LOOKOUT_SHUTTER | NEW | 2 | lookout storm guard |
| P2 | DH_CROSSCUT | NEW | 1 | two-man crosscut saw |
| P2 | DH_SPADE | NEW | 2 | yard spade |
| P2 | DH_VICE | NEW | 1 | garage bench vice |
| P2 | DH_TRAILER | NEW | 1 | forestry utility trailer |

## 06 Legacy gameplay · 5 orders · 5 variants

Check against the old builder envelopes. Keep separate archive paths from the procedural kit. Do not replace World sale or payment furniture with kiosks.

| Priority | Asset ID | Action | Variants | Subject |
|---|---|---|---:|---|
| P2 | DH_LOOT_DROP_CRATES | UPGRADE | 1 | legacy trade station |
| P2 | DH_STREET_LAMP_POST | UPGRADE | 1 | legacy base perimeter lamp |
| P2 | DH_BASE_GENERATOR | UPGRADE | 1 | fixed power plant |
| P2 | DH_BASE_TERMINAL | UPGRADE | 1 | legacy payment kiosk |
| P2 | DH_FALLEN_MOSSY_LOG | UPGRADE | 1 | old windthrow |


## Working with one assignment

Read the shared standards once. To extract a single record in PowerShell from the repository root, run the following read-only query and substitute the assigned ID.

~~~powershell
$brief = Get-Content -LiteralPath 'ArtProduction/Brief/ASSET_MANIFEST.json' -Raw -Encoding utf8 | ConvertFrom-Json
$brief.assets | Where-Object { $_.asset_id -eq 'DH_KIT_LEAF' -and $_.batch } | ConvertTo-Json -Depth 16
$brief.poi_layouts.Settlement_0 | ConvertTo-Json -Depth 16
~~~

Start with the first fit samples in batch 01. Do not create all variants of one family before checking its adapter, anchors and shared material layout. Submit the first variant with a scaled overlay and a clear note on any integration dependency.
