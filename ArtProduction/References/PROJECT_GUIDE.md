# Project reference index

Paths in the manifest are relative to repository root. All visual references are local assets or text descriptions. No external art is included. Use the exact checkout, since the disk includes edits beyond the recorded Git revision.

## Site comparison sheet

The library contains 16 layouts. One campaign selects 11. Distances are metres. R is the placement radius, not a square building footprint. Counts describe the authored entrance, loot and interaction arrays, including fallbacks. A socket is not a guarantee of a spawned object. The manifest includes local coordinates, decor extents, module counts, stable IDs and variant links. Road links are resolved during placement.

| Layout | R | Entrances | Loot | Interaction | Distinguishing features |
|---|---:|---:|---:|---:|---|
| Base_0 | 15.0 | 1 | 5 | 3 | Copied ranger room, joinery, yard and shelter. Parent yaw 180°. Cabin and room .92 scale, camp approximately 1. Watch sale, payment, crate tops and door. |
| Sawmill_0 | 26.0 | 2 | 3 | 2 | Five bays along Z, 9 × 15 m deck, second entrance, shed and two loading canopies. |
| Sawmill_1 | 26.0 | 2 | 3 | 2 | Four bays, 9 × 12 m deck rotated 90°, mirrored work line and extra truck. |
| Radio_0 | 13.0 | 1 | 1 | 4 | Two bays facing -Z. Three cabinets, fence and 9 mast sections on the positive X side. |
| Radio_1 | 13.0 | 2 | 1 | 4 | Two bays facing +Z with rear entrance. Shed replaces fence. Mast on negative X side. |
| Settlement_0 | 39.0 | 6 | 7 | 1 | Four two-bay houses, two sheds and loading shelter. Alternating rear access. |
| Settlement_1 | 39.0 | 7 | 8 | 1 | Five two-bay houses, one shed, reversed furnishing and door parity. |
| Storage_0 | 31.0 | 4 | 8 | 2 | Six bays, 9 × 18 m, two garages, three containers, five pallet stations. |
| Storage_1 | 31.0 | 3 | 7 | 1 | Warehouse rotated 90°, one garage, four containers, reversed rack side. |
| Danger_0 | 9.9 | 1 | 1 | 1 | Shed, low deadfall, yard fire, fence, stump and crate. |
| Danger_1 | 9.9 | 1 | 2 | 1 | Loading canopy instead of shed. Shifted deadfall, extra pallet and crate. |
| Lookout_0 | 5.9 | 1 | 1 | 1 | Two 3 m lattice tiers, 6.32 m deck surface, timber back, three window walls and canopy. |
| Camp_0 | 5.9 | 1 | 1 | 1 | Ring, stump, table and lamp at Y .766. |
| Shelter_0 | 5.9 | 1 | 1 | 1 | Two 3 m awnings, four posts, pallet with logs and a crate. |
| Truck_0 | 5.9 | 1 | 1 | 1 | Single utility truck at 14° and loose camp fuel tin. |
| Shed_0 | 5.9 | 1 | 1 | 1 | Open wood store and a barrel. |

## Read-only sources

- Assets/Editor/ArtTools/WorldLocations.cs supplies the 3 m grid, 9 m floor width, .32 m deck level, 2 m reserved aisle, four-post canopies and stacked lattice. Assets/Scripts/World/WorldPoi.cs maps layout and stable IDs. WorldLandscape.cs controls terrain and approaches. WorldRecipe.cs and WorldStreamingController.cs preserve v2 generation and instance order. RadioTower maps to Radio and DeepForest to Danger. Junction is a route node.
- Compare Assets/Art/WorldLocations/Base_0.prefab with Assets/Editor/ArtTools/BorealCabin.cs and Assets/Scenes/Archive/SceneForCodex.unity. Cabin-local rear wall is 7 × 3.4 × .28, front at Z 2.8, roof slopes 4.89 × .22 × 6.9. Never copy these sizes into KitTimber. Look at the chamber from the door, the payment table and the bench.
- For canopy density compare Assets/Art/VisualPrototype/Canopy/Fir0.fbx, Pine0.fbx, Spray.png and Cover3.asset. Existing conifer Tier0 heights span about 12.13–20.76 m in file units converted to metres. Birch is an added silhouette for future use. Inspect BorealDetails.cs and WorldVegetation.cs before making new patches.
- Assets/Art/Textures has eight PH sets of four 1024 maps covering ForestFloor, MossyStone, RustyMetal, SwampMud, TrailDirt, TreeBark, WeatheredConcrete and WoodPlanks. Assets/Textures/Stylized has alternative colour and normal references including BirchBark and WetMoss. Do not overwrite or upscale these sources. Check the inventory for texture paths, shader references and native sizes.
- Assets/Art/Models has 19 OBJ references. ForestMushroom currently supplies both mushroom prefabs. SwampMushroom_Model is a secondary reference. MilitaryCase and OldTools both reference LootDropCrates. Legacy CampLantern, MetalBarrel and WoodenCrate use the StormLamp, RustyBarrel and WoodenCrate families as visual equivalents, with their own original dimensions retained. No duplicate commissions.
- Player files are under Assets/Prefabs and Assets/Prefabs/Loot. Compare Assets/Art/VisualPrototype/PrototypeHands.cs and FieldGlove.cs with Assets/Scripts/Networking/NetworkPlayerSetup.cs and Assets/Scripts/Player/PlayerFlashlight.cs. Verify registration from Assets/Art/VisualPrototype/Resources/BorealCoop.asset. CampaignState.cs and WorldDevice.cs are authoritative references for actual device behaviour.
- The ZNS3D and Prefabs/ZNS3D trees contain similarly named models with distinct paths. Preserve both. Tree and Female_Base samples, foundation snapshots, terrain detail fallback prefabs, duplicate library copies and older scene-only composites are reference stock outside the v2 commissioning unit. They are not alternative hunter rigs. No work is assigned to rebuild old scenes or reproduce whole POIs as single meshes.

## Material and model lookup

Reports/PROJECT_INVENTORY.json records the observed project art files by path, with GUIDs. Local FBX geometry arrays are vertex ranges and triangle counts before node transforms, followed separately by the file unit in centimetres. OBJ sizes are unscaled. Unity .asset sizes use twice the final local AABB half extents. Prefab source lists describe direct serialized references. Material references on a complex prefab can span several renderers. Always inspect the target renderer before remapping. An empty list can mean inherited data. Check source licences before redistributing third-party content.
