# Production asset inventory

See [integration and verification](Pass101Integration.md) for usage, limitations and test evidence.

Manifest orders excluding KEEP | 120 IDs / 193 variants
---|---
Imported | 104 IDs / 156 variants
New three-tier visual prefabs | 156 including 52 NEW
Existing direct prefab links | 58 including 47 UPGRADE
Replaced models | 20 REPLACE IDs in existing prefab hierarchies
POI prefabs | 16 with 2410 production mesh bindings across tiers
LODGroups | 174
Materials / textures / FBX | 118 / 475 / 497

## Variants

ID | Action | Binding or reason for deferral
---|---|---
DH_KIT_DECK_V01 | UPGRADE | Assets/Art/ProceduralProps/KitDeck.prefab
DH_KIT_DECK_V02 | UPGRADE | WorldLocations
DH_KIT_TIMBER_V01 | UPGRADE | Assets/Art/ProceduralProps/KitTimber.prefab
DH_KIT_TIMBER_V02 | UPGRADE | WorldLocations
DH_KIT_CONCRETE_V01 | UPGRADE | Assets/Art/ProceduralProps/KitConcrete.prefab
DH_KIT_CONCRETE_V02 | UPGRADE | WorldLocations
DH_KIT_PORTAL_V01 | UPGRADE | Assets/Art/ProceduralProps/KitPortal.prefab
DH_KIT_LEAF_V01 | UPGRADE | Assets/Art/ProceduralProps/KitLeaf.prefab
DH_KIT_LEAF_V02 | UPGRADE | WorldLocations
DH_KIT_WINDOW_V01 | UPGRADE | Assets/Art/ProceduralProps/KitWindow.prefab
DH_KIT_WINDOW_V02 | UPGRADE | WorldLocations
DH_KIT_ROOF_V01 | UPGRADE | Assets/Art/ProceduralProps/KitRoof.prefab
DH_KIT_ROOF_V02 | UPGRADE | WorldLocations
DH_KIT_GABLE_V01 | UPGRADE | Assets/Art/ProceduralProps/KitGable.prefab
DH_KIT_STEPS_V01 | UPGRADE | Assets/Art/ProceduralProps/KitSteps.prefab
DH_KIT_AWNING_V01 | UPGRADE | Assets/Art/ProceduralProps/KitAwning.prefab
DH_KIT_AWNING_V02 | UPGRADE | WorldLocations
DH_KIT_FENCE_V01 | UPGRADE | Assets/Art/ProceduralProps/KitFence.prefab
DH_KIT_FENCE_V02 | UPGRADE | Visual library only
DH_KIT_LATTICE_V01 | UPGRADE | Assets/Art/ProceduralProps/KitLattice.prefab
DH_KIT_CABLE_V01 | UPGRADE | Assets/Art/ProceduralProps/KitCable.prefab
DH_KIT_CABLE_V02 | UPGRADE | WorldLocations
DH_KIT_SWITCHBOARD_V01 | UPGRADE | Assets/Art/ProceduralProps/KitSwitchboard.prefab
DH_KIT_SWITCHBOARD_V02 | UPGRADE | WorldLocations
DH_KIT_MILL_SAW_V01 | UPGRADE | Assets/Art/ProceduralProps/KitMillSaw.prefab
DH_KIT_FREIGHT_V01 | UPGRADE | Assets/Art/ProceduralProps/KitFreight.prefab
DH_KIT_FREIGHT_V02 | UPGRADE | WorldLocations
DH_KIT_FREIGHT_V03 | UPGRADE | WorldLocations
DH_KIT_TRUCK_V01 | REPLACE | Assets/Art/ProceduralProps/KitTruck.prefab
DH_KIT_TRUCK_V02 | REPLACE | WorldLocations
DH_FRONT_BAY_V01 | UPGRADE | Assets/Art/ProceduralProps/FrontBay.prefab
DH_FRONT_BAY_V02 | UPGRADE | WorldLocations
DH_SIDE_BAY_V01 | UPGRADE | Assets/Art/ProceduralProps/SideBay.prefab
DH_SIDE_BAY_V02 | UPGRADE | WorldLocations
DH_CABIN_DOOR_V01 | UPGRADE | Assets/Art/ProceduralProps/CabinDoor.prefab
DH_ROOF_TRUSS_V01 | UPGRADE | Assets/Art/ProceduralProps/RoofTruss.prefab
DH_WOODSHED_V01 | UPGRADE | Assets/Art/ProceduralProps/Woodshed.prefab
DH_WOODSHED_V02 | UPGRADE | WorldLocations
DH_SPLIT_FENCE_V01 | UPGRADE | Assets/Art/ProceduralProps/SplitFence.prefab
DH_SPLIT_FENCE_V02 | UPGRADE | WorldLocations
DH_SPLIT_FENCE_V03 | UPGRADE | WorldLocations
DH_WOODEN_CRATE_V01 | UPGRADE | Assets/Art/ProceduralProps/WoodenCrate.prefab
DH_WOODEN_CRATE_V02 | UPGRADE | WorldLocations
DH_PALLET_V01 | UPGRADE | Assets/Art/ProceduralProps/Pallet.prefab
DH_PALLET_V02 | UPGRADE | WorldLocations
DH_FIRE_RING_V01 | UPGRADE | Assets/Art/ProceduralProps/FireRing.prefab
DH_FIRE_RING_V02 | UPGRADE | WorldLocations
DH_FIELD_GENERATOR_V01 | UPGRADE | Assets/Art/ProceduralProps/FieldGenerator.prefab
DH_JERRY_CAN_V01 | UPGRADE | Assets/Art/ProceduralProps/JerryCan.prefab
DH_JERRY_CAN_V02 | UPGRADE | WorldLocations
DH_DEADFALL_V01 | UPGRADE | Assets/Art/ProceduralProps/Deadfall.prefab
DH_DEADFALL_V02 | UPGRADE | IN_PROGRESS {"spec_xyz":[1.41637,0.142767,0.594337],"actual_xyz":[1.4457,0.1072,0.3726],"mode":"match","pass":false} {"bounds_centre_xz":[0.0165,-0.0154],"min_y":-0.0036,"pass":false}
DH_DEADFALL_V03 | UPGRADE | NEEDS_REVIEW {"spec_xyz":[1.41637,0.142767,0.594337],"actual_xyz":[1.4423,0.1027,0.4391],"mode":"match","pass":false} {"bounds_centre_xz":[0.0151,0.0214],"min_y":-0.0007,"pass":false}
DH_STUMP_V01 | UPGRADE | NEEDS_REVIEW {"spec_xyz":[1.504987,0.668705,1.352826],"actual_xyz":[1.2508,0.6849,1.1804],"mode":"match","pass":false} {"bounds_centre_xz":[-0.0362,-0.0161],"min_y":-0.0189,"pass":false}
DH_STUMP_V02 | UPGRADE | NEEDS_REVIEW {"spec_xyz":[1.504987,0.668705,1.352826],"actual_xyz":[1.3349,0.6849,1.2088],"mode":"match","pass":false} {"bounds_centre_xz":[0.0409,-0.0534],"min_y":-0.0189,"pass":false}
DH_STUMP_V03 | UPGRADE | NEEDS_REVIEW {"spec_xyz":[1.504987,0.668705,1.352826],"actual_xyz":[1.2591,0.6839,1.2039],"mode":"match","pass":false} {"bounds_centre_xz":[0.0195,-0.01],"min_y":-0.0189,"pass":false}
DH_BUNK_V01 | UPGRADE | Assets/Art/ProceduralProps/Bunk.prefab
DH_BUNK_V02 | UPGRADE | WorldLocations
DH_IRON_STOVE_V01 | UPGRADE | Assets/Art/ProceduralProps/IronStove.prefab
DH_KETTLE_V01 | UPGRADE | Assets/Art/ProceduralProps/Kettle.prefab
DH_LOGBOOK_V01 | UPGRADE | Assets/Art/ProceduralProps/Logbook.prefab
DH_PANTRY_SET_V01 | UPGRADE | Assets/Art/ProceduralProps/PantrySet.prefab
DH_PANTRY_SET_V02 | UPGRADE | WorldLocations
DH_REPAIR_BENCH_V01 | UPGRADE | Assets/Art/ProceduralProps/RepairBench.prefab
DH_SPINDLE_CHAIR_V01 | UPGRADE | Assets/Art/ProceduralProps/SpindleChair.prefab
DH_SPINDLE_CHAIR_V02 | UPGRADE | WorldLocations
DH_STORM_LAMP_V01 | UPGRADE | Assets/Art/ProceduralProps/StormLamp.prefab
DH_SUPPLY_RACK_V01 | UPGRADE | Assets/Art/ProceduralProps/SupplyRack.prefab
DH_SUPPLY_RACK_V02 | UPGRADE | WorldLocations
DH_TOOL_BOARD_V01 | UPGRADE | Assets/Art/ProceduralProps/ToolBoard.prefab
DH_TRESTLE_TABLE_V01 | UPGRADE | Assets/Art/ProceduralProps/TrestleTable.prefab
DH_TRESTLE_TABLE_V02 | UPGRADE | WorldLocations
DH_WOODEN_CABINET_V01 | UPGRADE | Assets/Art/ProceduralProps/WoodenCabinet.prefab
DH_WOODEN_CABINET_V02 | UPGRADE | WorldLocations
DH_LOOT_OLD_TOOLS_V01 | REPLACE | Assets/Prefabs/Loot/Loot_OldTools.prefab
DH_LOOT_MILITARY_CASE_V01 | REPLACE | Assets/Prefabs/Loot/Loot_MilitaryCase.prefab
DH_LOOT_COPPER_COIL_V01 | REPLACE | Assets/Prefabs/Loot/Loot_CopperCoil.prefab
DH_LOOT_GOLD_BAR_V01 | REPLACE | Assets/Prefabs/Loot/Loot_GoldBar.prefab
DH_LOOT_SCRAP_METAL_V01 | REPLACE | Assets/Prefabs/Loot/Loot_ScrapMetal.prefab
DH_LOOT_SWAMP_ARTIFACT_V01 | REPLACE | Assets/Prefabs/Loot/Loot_SwampArtifact.prefab
DH_BERRY_BUSH_V01 | UPGRADE | Assets/Prefabs/BerryBush.prefab
DH_BERRY_BUSH_V02 | UPGRADE | Visual library only
DH_BERRY_CLUSTER_V01 | UPGRADE | Assets/Prefabs/Loot/BerryCluster.prefab
DH_FOREST_MUSHROOM_V01 | UPGRADE | Assets/Prefabs/Loot/ForestMushroom.prefab
DH_FOREST_MUSHROOM_V02 | UPGRADE | Visual library only
DH_SWAMP_MUSHROOM_V01 | REPLACE | Assets/Prefabs/Loot/SwampMushroom.prefab
DH_FUEL_CANISTER_V01 | UPGRADE | Assets/Prefabs/FuelCanister.prefab
DH_DEATH_BACKPACK_V01 | REPLACE | Assets/Prefabs/DeathBackpack.prefab
DH_DEFIBRILLATOR_V01 | REPLACE | Assets/Prefabs/Loot/Defibrillator.prefab
DH_MEDKIT_V01 | UPGRADE | Assets/Prefabs/Loot/Medkit.prefab
DH_FLARE_V01 | UPGRADE | Assets/Prefabs/Loot/Flare.prefab
DH_HUNTING_WEAPON_V01 | UPGRADE | Assets/Prefabs/Loot/HuntingWeapon.prefab
DH_PLAYER_NETWORKED_V01 | REPLACE | NEEDS_REVIEW {"spec_xyz":[0.81446,1.8,0.54105],"actual_xyz":[0.8493,1.805,0.475],"mode":"match","pass":false}
DH_WEREWOLF_V01 | REPLACE | Assets/Prefabs/Werewolf.prefab
DH_RANGER_GLOVE_V01 | REPLACE | WorldExplorer / PrototypeHands
DH_FLASHLIGHT_BODY_V01 | NEW | Visual library only
DH_WALL_BACK_V01 | REPLACE | WorldLocations
DH_WALL_FRONT_HEADER_V01 | REPLACE | WorldLocations
DH_FLOOR_VISUAL_V01 | REPLACE | WorldLocations
DH_ROOF_SLOPE_LEFT_V01 | REPLACE | WorldLocations
DH_ROOF_RIDGE_V01 | REPLACE | WorldLocations
DH_CHIMNEY_SHAFT_V01 | REPLACE | NEEDS_REVIEW {"actual":876,"cap":630,"pass":false}
DH_CHIMNEY_CAP_V01 | REPLACE | WorldLocations
DH_DOOR_AWNING_V01 | REPLACE | WorldLocations
DH_GABLE_FRONT_0_V01 | REPLACE | WorldLocations
DH_GABLE_FRONT_0_V02 | REPLACE | WorldLocations
DH_GABLE_FRONT_0_V03 | REPLACE | WorldLocations
DH_BASE_GENERATOR_V01 | UPGRADE | Visual library only
DH_BASE_TERMINAL_V01 | UPGRADE | NEEDS_REVIEW {"spec_xyz":[1.28,1.82,0.74],"actual_xyz":[1.1,1.815,0.9143],"mode":"match","pass":false} {"bounds_centre_xz":[0.0,-0.023],"min_y":-0.0027,"pass":false}
DH_LOOT_DROP_CRATES_V01 | UPGRADE | NEEDS_REVIEW {"spec_xyz":[2.35,2.25,1.75],"actual_xyz":[2.35,1.75,1.62],"mode":"match","pass":false} {"bounds_centre_xz":[0.0,-0.01],"min_y":0.0,"pass":false}
DH_STREET_LAMP_POST_V01 | UPGRADE | Visual library only
DH_FALLEN_MOSSY_LOG_V01 | UPGRADE | Visual library only
DH_GRASS_BLADE_V01 | UPGRADE | NEEDS_REVIEW {"spec_xyz":[0.79121434,0.506353,0.87117136],"actual_xyz":[0.578,0.4535,0.4878],"mode":"match","pass":false}
DH_GRASS_ARCH_V01 | UPGRADE | NEEDS_REVIEW {"spec_xyz":[0.94378244,0.54320228,0.6829909],"actual_xyz":[1.1777,0.5414,1.1582],"mode":"match","pass":false}
DH_DRY_GRASS_V01 | UPGRADE | WorldStreamingController cover palette
DH_FERN_FINE_V01 | UPGRADE | NEEDS_REVIEW {"spec_xyz":[1.0577271,0.5953954,1.3021257],"actual_xyz":[1.3752,0.2154,1.3364],"mode":"match","pass":false}
DH_FERN_BROAD_V01 | UPGRADE | NEEDS_REVIEW {"spec_xyz":[1.2244688,0.638871,1.14662672],"actual_xyz":[1.3939,0.4296,1.3868],"mode":"match","pass":false}
DH_RUST_CAP_SCATTER_V01 | UPGRADE | NEEDS_REVIEW {"spec_xyz":[0.38843444,0.2221677,0.38177854],"actual_xyz":[0.2841,0.204,0.1936],"mode":"match","pass":false}
DH_BIRCH_SILVER_V01 | NEW | NEEDS_REVIEW {"spec_xyz":[4.7,14.8,4.5],"actual_xyz":[6.6611,14.2091,4.1771],"mode":"match","pass":false} {"bounds_centre_xz":[0.0278,0.008],"min_y":-0.0048,"pass":false}
DH_BIRCH_SILVER_V02 | NEW | NEEDS_REVIEW {"spec_xyz":[4.7,14.8,4.5],"actual_xyz":[4.7935,14.0353,3.7254],"mode":"match","pass":false} {"bounds_centre_xz":[1.2459,0.3225],"min_y":-0.0261,"pass":false}
DH_BIRCH_SILVER_V03 | NEW | NEEDS_REVIEW {"spec_xyz":[4.7,14.8,4.5],"actual_xyz":[4.5776,12.0059,4.0184],"mode":"match","pass":false} {"bounds_centre_xz":[0.202,-0.3288],"min_y":-0.0119,"pass":false}
DH_BIRCH_SAPLING_V01 | NEW | WorldLocations
DH_BIRCH_SAPLING_V02 | NEW | NEEDS_REVIEW {"spec_xyz":[1.8,4.1,1.7],"actual_xyz":[2.7426,3.8982,1.7223],"mode":"match","pass":false} {"bounds_centre_xz":[-0.414,0.2178],"min_y":-0.012,"pass":false}
DH_SNAG_V01 | NEW | NEEDS_REVIEW {"spec_xyz":[2.3,8.5,2.1],"actual_xyz":[1.5735,8.8504,1.3443],"mode":"match","pass":false} {"bounds_centre_xz":[-0.0486,0.0212],"min_y":-0.0025,"pass":false}
DH_SNAG_V02 | NEW | WorldLocations
DH_SNAG_V03 | NEW | NEEDS_REVIEW {"spec_xyz":[2.3,8.5,2.1],"actual_xyz":[1.8781,8.3557,1.6216],"mode":"match","pass":false} {"bounds_centre_xz":[0.4462,0.0815],"min_y":-0.0334,"pass":false}
DH_WINDTHROW_V01 | NEW | WorldLocations
DH_WINDTHROW_V02 | NEW | WorldLocations
DH_BOG_REEDS_V01 | NEW | WorldStreamingController cover palette
DH_BOG_REEDS_V02 | NEW | NEEDS_REVIEW {"spec_xyz":[1.2,1.35,1.1],"actual_xyz":[1.8393,1.2269,0.9416],"mode":"match","pass":false} {"bounds_centre_xz":[0.3145,-0.0932],"min_y":-0.0028,"pass":false}
DH_BOG_REEDS_V03 | NEW | WorldStreamingController cover palette
DH_BILBERRY_V01 | NEW | WorldStreamingController cover palette
DH_BILBERRY_V02 | NEW | NEEDS_REVIEW {"spec_xyz":[1.1,0.52,0.9],"actual_xyz":[0.7868,0.5091,0.6754],"mode":"match","pass":false} {"bounds_centre_xz":[0.0966,0.1266],"min_y":-0.0024,"pass":false}
DH_BILBERRY_V03 | NEW | NEEDS_REVIEW {"spec_xyz":[1.1,0.52,0.9],"actual_xyz":[0.8346,0.506,0.8665],"mode":"match","pass":false} {"bounds_centre_xz":[-0.048,-0.0416],"min_y":-0.0025,"pass":false}
DH_FIREWEED_V01 | NEW | NEEDS_REVIEW {"spec_xyz":[0.58,0.85,0.63],"actual_xyz":[0.4873,0.7396,0.4803],"mode":"match","pass":false} {"bounds_centre_xz":[0.0061,0.0098],"min_y":-0.0004,"pass":false}
DH_FIREWEED_V02 | NEW | NEEDS_REVIEW {"spec_xyz":[0.58,0.85,0.63],"actual_xyz":[0.4873,0.7396,0.4803],"mode":"match","pass":false} {"bounds_centre_xz":[0.0061,0.0098],"min_y":-0.0004,"pass":false}
DH_SEDGE_V01 | NEW | WorldStreamingController cover palette
DH_SEDGE_V02 | NEW | WorldStreamingController cover palette
DH_MOSS_PAD_V01 | NEW | WorldStreamingController cover palette
DH_MOSS_PAD_V02 | NEW | WorldStreamingController cover palette
DH_MOSS_PAD_V03 | NEW | WorldStreamingController cover palette
DH_BRACKET_CLUSTER_V01 | NEW | WorldLocations
DH_BRACKET_CLUSTER_V02 | NEW | WorldLocations
DH_CONE_LITTER_V01 | NEW | WorldStreamingController cover palette
DH_CONE_LITTER_V02 | NEW | NEEDS_REVIEW {"actual":16,"cap":14,"pass":false}
DH_OUTCROP_V01 | NEW | NEEDS_REVIEW {"spec_xyz":[3.6,1.9,2.45],"actual_xyz":[3.6852,1.3936,2.1438],"mode":"match","pass":false} {"bounds_centre_xz":[0.0254,-0.0272],"min_y":-0.2325,"pass":false}
DH_OUTCROP_V02 | NEW | NEEDS_REVIEW {"spec_xyz":[3.6,1.9,2.45],"actual_xyz":[3.8161,1.3445,2.1574],"mode":"match","pass":false} {"bounds_centre_xz":[0.0233,-0.0388],"min_y":-0.2739,"pass":false}
DH_OUTCROP_V03 | NEW | WorldLocations
DH_LOOKOUT_SHUTTER_V01 | NEW | WorldLocations
DH_LOOKOUT_SHUTTER_V02 | NEW | Visual library only
DH_DISH_V01 | NEW | WorldLocations
DH_DISH_V02 | NEW | WorldLocations
DH_LOG_CARRIAGE_V01 | NEW | WorldLocations
DH_CABLE_REEL_V01 | NEW | WorldLocations
DH_CABLE_REEL_V02 | NEW | WorldLocations
DH_AIR_COMPRESSOR_V01 | NEW | WorldLocations
DH_WASHSTAND_V01 | NEW | WorldLocations
DH_WALL_SHELF_V01 | NEW | WorldLocations
DH_WALL_SHELF_V02 | NEW | WorldLocations
DH_COAT_RACK_V01 | NEW | WorldLocations
DH_COAT_RACK_V02 | NEW | WorldLocations
DH_RADIO_RECEIVER_V01 | NEW | WorldLocations
DH_MAP_BOARD_V01 | NEW | WorldLocations
DH_RATIONS_V01 | NEW | WorldLocations
DH_RATIONS_V02 | NEW | WorldLocations
DH_RATIONS_V03 | NEW | NEEDS_REVIEW {"spec_xyz":[0.34,0.21,0.24],"actual_xyz":[0.3516,0.1541,0.3043],"mode":"within envelope","pass":false} {"bounds_centre_xz":[0.0,0.0238],"min_y":-0.0247,"pass":false}
DH_BOOT_PAIR_V01 | NEW | NEEDS_REVIEW {"spec_xyz":[0.38,0.34,0.32],"actual_xyz":[0.3611,0.28,0.3389],"mode":"match","pass":false}
DH_BOOT_PAIR_V02 | NEW | WorldLocations
DH_BLANKET_ROLL_V01 | NEW | NEEDS_REVIEW {"spec_xyz":[0.69,0.23,0.25],"actual_xyz":[0.6712,0.2478,0.2957],"mode":"match","pass":false} {"bounds_centre_xz":[0.0,-0.005],"min_y":-0.0089,"pass":false}
DH_BLANKET_ROLL_V02 | NEW | NEEDS_REVIEW {"spec_xyz":[0.69,0.23,0.25],"actual_xyz":[0.6712,0.2482,0.3324],"mode":"match","pass":false} {"bounds_centre_xz":[0.0,0.0134],"min_y":-0.0093,"pass":false}
DH_WELL_V01 | NEW | WorldLocations
DH_WAYPOST_V01 | NEW | WorldLocations
DH_WAYPOST_V02 | NEW | Visual library only
DH_WAYPOST_V03 | NEW | Visual library only
DH_TARP_TENT_V01 | NEW | WorldLocations
DH_TARP_TENT_V02 | NEW | Visual library only
DH_FIRE_BUCKET_V01 | NEW | WorldLocations
DH_FIRE_BUCKET_V02 | NEW | WorldLocations
DH_SAW_WASTE_V01 | NEW | NEEDS_REVIEW {"spec_xyz":[1.1,0.135,0.84],"actual_xyz":[0.8542,0.1187,0.8113],"mode":"match","pass":false} {"bounds_centre_xz":[-0.1071,-0.0457],"min_y":0.0,"pass":false}
DH_SAW_WASTE_V02 | NEW | WorldLocations
DH_SAW_WASTE_V03 | NEW | WorldLocations
DH_TARP_STACK_V01 | NEW | WorldLocations
DH_TARP_STACK_V02 | NEW | WorldLocations
DH_HANDCART_V01 | NEW | WorldLocations
DH_HANDCART_V02 | NEW | WorldLocations
DH_TRAILER_V01 | NEW | WorldLocations
DH_AXE_V01 | NEW | WorldLocations
DH_AXE_V02 | NEW | Visual library only
DH_CROSSCUT_V01 | NEW | NEEDS_REVIEW {"spec_xyz":[1.31,0.26,0.075],"actual_xyz":[1.202,0.288,0.0399],"mode":"match","pass":false} {"bounds_centre_xz":[0.0,0.0],"min_y":-0.028,"pass":false}
DH_VICE_V01 | NEW | NEEDS_REVIEW {"spec_xyz":[0.33,0.22,0.19],"actual_xyz":[0.406,0.22,0.155],"mode":"match","pass":false} {"bounds_centre_xz":[-0.063,0.0175],"min_y":-0.025,"pass":false}
DH_SPADE_V01 | NEW | NEEDS_REVIEW {"spec_xyz":[0.26,1.12,0.105],"actual_xyz":[0.25,1.1212,0.0489],"mode":"match","pass":false} {"bounds_centre_xz":[0.0,-0.0135],"min_y":0.0,"pass":false}
DH_SPADE_V02 | NEW | NEEDS_REVIEW {"spec_xyz":[0.26,1.12,0.105],"actual_xyz":[0.25,1.1212,0.0489],"mode":"match","pass":false} {"bounds_centre_xz":[0.0,-0.0135],"min_y":0.0,"pass":false}
DH_CABIN_JOINERY_V01 | REPLACE | WorldLocations
