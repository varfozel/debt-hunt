# Art production | resume notes

Source of truth: `ProductionStatus.json` (per-variant status). Batch order: 02, 03, 04, 05, 01, 06.

## How to resume

1. Make sure no Blender process is running: `Get-Process blender`.
2. Run the queue **sequentially** (one `run_list.ps1` at a time). Two parallel jobs on 2026-12-19 corrupted
   `ProductionStatus.json` and every variant in that window failed at `load_status`.
   ~~~powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File ArtProduction\Reports\_work\jobResume.ps1
   ~~~
   `run_list.ps1` skips COMPLETED variants, so re-running is safe. Progress is appended to `_work/run.log`
   (`QUEUE_FINISHED` marks the end).
3. Rebuild `_work/resume_queue.txt` from statuses still PENDING if the job list goes stale.

## State at 2026-12-22

- Batch 02 complete except DH_CHIMNEY_SHAFT (NEEDS_REVIEW).
- DH_KIT_FREIGHT V01-V03 completed (fixes: `OxideTrim` slot alias; dropped the hidden end-wall interior face to meet the 2500 LOD0 cap).
- `run_asset.py` now aliases material names to their finish keys (`'Canvas': DM.cloth('SRC_Grille')`), fixing
  radio receiver, birch sapling, blanket roll, tarp stack and spade before their first build.
- Running: `_work/jobResume.ps1` = remaining PENDING modules in batch order (from `resume_queue.txt`).

## Fixed in source, re-run with --force after the queue ends (never alongside it)

- dh_split_fence V01-V03: FIT_MAX 0.15 (depth +14%, pivot), stake bottom caps dropped (LOD2 cap), 7-segment lashings (V02 LOD0 cap).
- dh_spindle_chair V01 (+V02 if it fails): FIT_MAX 0.05 (width +4.3%, pivot).

Note: on 2026-12-22 builds slowed 5-6x because a game held the GPU at 98%; bake time is GPU bound.

## NEEDS_REVIEW backlog (not in the queue; fix, then re-run that variant with `--force`)

- DH_KIT_AWNING V01/V02: height 0.2195 / 0.2665 vs spec 0.2795.
- DH_KIT_FENCE V01/V02: width/depth over by 8 mm; V02 also pivot offset from the leaning post.
- DH_KIT_MILL_SAW V01: depth 1.295 vs 1.225 and pivot Z offset -0.0275.
- Others flagged CHECK in run.log: DH_AXE, DH_BASE_TERMINAL, DH_LOOT_DROP_CRATES, DH_PLAYER_NETWORKED,
  DH_CHIMNEY_SHAFT, vegetation (grass, ferns, rust cap, bog reeds V02, bilberry, fireweed, berry bush V01, cone litter V01).
  Read each `Reports/<ID>/<Vxx>.json` `validation` block for the failing check.
