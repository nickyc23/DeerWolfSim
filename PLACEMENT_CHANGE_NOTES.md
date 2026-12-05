# Animal placement adjustment — December 5, 2026

Animals were using the habitat generator's vegetation-spacing check. That reserved space
around grass and the full visible tree canopy, so apparently clear locations could reject
placement. The animal check now permits grass and removes the canopy reservation buffer.
Actual ground-level tree colliders, other solid obstacles, existing animals, pond reservations,
and habitat edges still block placement. Clicking directly on a tree still rejects placement.

## Placement integration: one-line change

The placement flow in `Assets/Scripts/PlacePrefab.cs` now uses this check:

```diff
- if (habitat != null && !habitat.CanSpawnAt(hit.point, radius)) return null;
+ if (habitat != null && !habitat.CanPlaceAnimalAt(hit.point, radius)) return null;
```

That is the only change to a partner-owned script in this task. Input, UI selection,
spawn timing, animal initialization/stats/scale, boundary attachment, and audio calls
were not changed. Other uncommitted changes already existed in this file before this task;
the full Git diff may therefore show more than the one line above.

## Supporting changes

- `Assets/Scripts/PlaneHabitatGenerator.cs` adds `CanPlaceAnimalAt`. Animals ignore
  vegetation-spacing reservations except ponds, and check actual colliders instead.
  Pond reservations are explicitly marked because these ponds have no solid collider.
- `CanSpawnAt`, `TryReserve`, and habitat generation keep their vegetation-spacing
  behavior, so future grass regrowth can still use the original checks.
- `Assets/Editor/AnimalPlacementValidation.cs` tests grass placement, placement beside
  tree canopies, rejected trunks/ponds/occupied spots/edges, and compares available
  locations in the generated gameplay scene.
- `Assets/Editor/BoundaryValidation.cs` runs those checks alongside the existing
  animal-scale, terrain, and boundary regressions; `RunSample` also supports SampleScene.

No scenes, prefabs, animal AI, or grass-regrowth behavior were edited for this adjustment.

## Rechecking

Unity batch validation passed in Main Scene and SampleScene. On each scene's sampled
29 x 29 grid, valid spots increased from 92 to 638 in Main Scene and 33 to 695 in
SampleScene. These counts describe the tested random layouts, not guaranteed counts
for every generated forest. Both runs preserved trunk, pond, overlap, and edge rejection,
all eight animal options and scales, terrain height tracking, and boundary containment.
The original vegetation-generation/reservation checks also passed.

Use a separate Unity batch process with `DeerWolfSim.Editor.BoundaryValidation.Run`
for Main Scene, or `DeerWolfSim.Editor.BoundaryValidation.RunSample` for SampleScene.
These entry points exit the editor when finished; do not run them in an interactive session.
