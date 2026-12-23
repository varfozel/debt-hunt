# Static handoff validation

Revision 4e0d6ef plus local working files, 2026-12-18. This is a production specification. No artist exports have been approved.

- Parsed both JSON files. Verified 552 art inventory paths and their .meta GUIDs, and all declared source references, material paths and prefab targets.
- Checked 142 unique IDs across 13 categories. All 120 commissioned IDs occur once in the queue. The 22 retained references occur zero times. Total commissioned shapes including variants is 193 before LODs.
- Checked 49 Sculta names, 18 player and item prefab records, 11 stable POI IDs and 16 layout records. Every layout contains entrance, loot, interaction and decor data.
- Checked positive XYZ sizes, decreasing LOD triangle ceilings, nonempty production fields, character rigs and tree or vegetation wind profiles.
- Source measurements use Unity serialization, C# builder constraints, Sculta asset bounds, OBJ vertex ranges and FBX geometry arrays. File-space dimensions do not replace an import overlay. New designs, production triangle limits, material finish and HOLD decisions remain art recommendations. No visual sign-off or runtime tests were performed.

## Retained references

DH_KIT_BEAM, DH_KIT_COLUMN, DH_RUSTY_BARREL, DH_SPLIT_LOGS, DH_CUP, DH_FLUE, DH_RUNNER, DH_FIR0, DH_FIR1, DH_FIR2, DH_FIR3, DH_FIR4, DH_PINE0, DH_PINE1, DH_PINE2, DH_PINE3, DH_PINE4, DH_ROCK_1, DH_ROCK_2, DH_ROCK_3, DH_PEBBLE_SCATTER, DH_TWIG_SCATTER.
