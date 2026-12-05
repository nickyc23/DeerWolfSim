## mainSave integration — December 5, 2026

Source commits: `mainSave` at `b8b915d` and `audio-day-night-placement` at `aa6949e`.
The original feature branch keeps its resource work; this integration is isolated on
`codex/mainSave-resource-merge-2026-12-05`.

### Conflict resolution and boundary replacement

- The only textual conflict was `Assets/Scripts/PlacePrefab.cs`. Retained mainSave's
  initialization and stats-driven animal scaling in the shared placement path, with
  the user's grass/overlap placement checks and success-only audio around it.
- Restored the partner's complete deer/wolf behavior versions after Git's automatic
  merge would have reactivated old bounds-inheritance calls.
- Removed `HabitatAnimalBounds` and `HabitatBoundary`. Animals now rely on the partner's
  `GenerateBoundary` walls rather than coordinate/target clamping. No duplicate walls
  are generated from the habitat or placement scripts.
- The partner's `GenerateBoundary.cs`, `Boundary.prefab`, `CameraController.cs`, and
  deer/wolf behavior scripts are unchanged from mainSave. `animalStats.cs` only loses
  two unused editor-only namespace imports, to avoid player-build compilation issues.
- Main Scene retains the partner's camera pivot and scene layout, plus the user's
  clock/audio components. SampleScene and PlaneHabitat now reference the same partner
  boundary component/prefab. SampleScene retains its older camera controls.
- Updated older validation entry points that expected teleport/clamping behavior.
  `MainSaveIntegrationValidation.Run` checks the integrated Main Scene;
  `RunSample` checks the sample scene. Both exit Unity and are for batch use only.

### Validation results

- Unity 6000.6.0f1 runtime and editor compilation passed.
- `MainSaveIntegrationValidation.Run` passed in Main Scene; `RunSample` passed in SampleScene.
- Checks covered four partner walls and physical collisions, absence of old clamping,
  eight placement options and their scales, placement exclusions, Main Scene camera
  follow/zoom, a hungry wolf killing nearby prey, resource history/visuals/picking,
  pond collisions, and day/night audio including placement success/failure and pause.
- Both batch runs hit a UnityEditor.Search.SearchDatabase indexing exception. The
  harness excludes that specific editor stack; no gameplay exception was accepted.
- Mouse/keyboard camera feel, sustained chase behavior at corners, reproduction,
  and a standalone player build still require separate testing.
- Logs: `Logs/MainSaveIntegration.log` and `Logs/MainSaveSampleIntegration.log`.

### Manual checks after the merge

1. Open **Main Scene**. Place deer and wolves near all four edges and corners. Observe
   walking and chasing at 1x and increased game speed. Walls should prevent crossings;
   watch for animals repeatedly pushing against an edge. The old automatic correction
   for animals manually teleported outside the map has intentionally been removed.
2. Test camera movement, right-drag rotation, mouse-wheel zoom, selection-follow,
   deselection, and zooming fully out to recenter. Main Scene uses the partner's controls.
3. Test all eight placement options. Check baby/adult sizes, grass placement, clear
   ground beside trees, rejection of ponds/other animals, and placement pop audio.
4. Test hunting with a wolf's Hunger set to **70 or lower**, near deer. Watch running,
   deer evasive movement, stamina exhaustion/recovery, and the deer death pose.
5. In the Game view use **G** over grass or a pond, **C** to consume 25%, **X** to empty,
   and **J** to advance a game day. Check 1/2/3-day recovery and a shorter delay after an
   unused available day. Check pond collisions at full and empty water levels.
6. Advance through day and night. Check lighting, ambience crossfade, clock display,
   and audio after camera movement. Resources remain independent of animal AI.

### Inherited limitations and areas to watch

- `WolfBehavior.cs`: hunting only starts when hungry; placed animals start full and
  `animalStats.cs` does not drain hunger/thirst or advance age. A kill does not replenish
  hunger or explicitly clear the dead prey target. Wolves may remain focused on corpses.
  Chase/attack thresholds compare squared distances against unsquared constants, so
  actual thresholds are smaller than the field names might suggest.
- `DeerBehavior.cs`: enemy detection starts a coroutine every frame. Its delayed
  exit-from-fear reset is commented out. Watch for continued fleeing, crowded-scene
  performance, and repeated edge pushing now that old target clamping is removed.
- `CameraController.cs`: movement/zoom use scaled delta time, so pausing the simulation
  also pauses camera motion. Test transitions between selected animals and free movement.
- `Deer_001.prefab` has an unassigned baby-deer reference, and animal prefabs start with
  mate-search disabled. Reproduction and natural aging are not complete gameplay loops.
  Partner gameplay values/logic were retained rather than rewritten during this merge.
- `ProjectSettings/EditorBuildSettings.asset` still lists **SampleScene**. For a build
  of the partner's new camera/scene layout, explicitly choose **Main Scene** in Build
  Profiles. The merged project is opened directly to Main Scene for this test.
- Pond water obstacles remain on the existing **Trees** layer, which both versions of
  animal avoidance already detect; outer habitat walls use the partner's **Boundary** layer.

---

# Draft review: audio, day/night, placement, and habitat integration

Prepared December 5, 2026 for `audio-day-night-placement` targeting `main`.

## What is being compared

The fetched `main` was `caa8ff4a9e3262f4e1b1c20969a4468b72f7b340`.
The fetched partner branch `mainSave` was `bc7296e713f4a2da15b90eb2cc762653dd9fa465`.
This review branch starts from that exact `mainSave` commit. Its history already contains
`main`, including merge commit `3d33911`, and preserves the partner's `Added Main Scene`
commit `bc7296e`. Therefore the PR against `main` includes both that existing partner work
and the subsequent local integration/audio/day-night/placement work.

Use the PR's full comparison to see what `main` would receive. Compare against `mainSave`
to isolate the changes on top of the partner's published scene work. A file appearing in
the PR is not, by itself, a merge conflict or evidence that its contents were newly rewritten.
Unpushed work on another computer cannot be inspected by this review.

## Conflict check

At the fetched revisions above, both `main` and `mainSave` are ancestors of this branch.
There are no competing target-branch commits to reconcile at that snapshot. Shared-file
changes should still be reviewed for behavior, as described below. The PR description
records the final merge simulation and GitHub status after the review commit is pushed.

## Main changes and their benefits

| Area | Behavior and benefit |
| --- | --- |
| Audio | Supplied forest/night MP3s blend with the time of day. Successful animal placements use the supplied pop. Audio retains natural pitch when game speed changes. |
| Calendar and lighting | One shared settings asset controls a six-minute full cycle, starting Day 1 at 08:00. Lighting changes with time; an on-screen clock and day events provide usable values for future grass regrowth. |
| Animal placement | Grass and the invisible canopy-spacing reservation no longer reject otherwise clear ground. Actual trunks, existing animals, ponds, and habitat edges remain protected. |
| Habitat boundaries | Invisible walls and a final bounds correction keep animals inside planes and Terrain, preserve ground height, and redirect out-of-bounds destinations inward. |
| Validation | Checks cover placement, bounds, calendar rollover, pause/speed, audio transitions, and integration with the existing animal systems. |

## Partner-owned scripts: why they appear and what to review

The latest placement adjustment changed one line in `PlacePrefab.cs`:
`CanSpawnAt(...)` became `CanPlaceAnimalAt(...)`. All the broader integration changes below
were already present before that adjustment. See [placement notes](PLACEMENT_CHANGE_NOTES.md)
for its precise scope. No further partner-script edits were made while preparing this PR.

| File | Changes on top of `mainSave` | Why this helps / how it relates to `main` |
| --- | --- | --- |
| `PlacePrefab.cs` | Restores the shared `TryPlace` entry points and `IsPlacing`, adds ground/obstacle/animal checks, terrain bounds, success-only audio, and uses the new animal-specific spacing check. | Keeps mouse placement and automated checks using the same rules. Avoids spawning inside obstacles or on other animals; allows grass. Much of the shared placement structure already existed on `main` and had been removed by the partner's scene commit. |
| `DeerBehavior.cs` | Re-enables the existing `HabitatAnimalBounds.Inherit` call after creating a baby. | A newborn inherits its parent's habitat limits. The final diff against `main` only contains the partner's disabled wandering logs; this bounds hook already exists on `main`. |
| `WolfBehavior.cs` | Re-enables the corresponding newborn bounds inheritance call. | Gives wolf pups the same boundary protection. As with deer, the final diff against `main` is the partner's logging change. |
| `animalStats.cs` | Re-enables bounds inheritance when a deer grows into its adult object and refreshes the radius after growth. | Adults retain their habitat and use clearance appropriate to their new size. The partner's percentage-based hunger/thirst thresholds are preserved; those threshold changes are the substantive final diff against `main`. |
| `gameController.cs` | Restores the guard that skips animal hover/selection while placement is active. | Prevents a placement click from also selecting an animal or changing the panel. This guard already exists on `main`; the final diff there is only whitespace. |
| `statsPanel.cs`, `tabPage.cs` | No new edits on top of `mainSave`. | The PR includes the partner's existing panel position adjustment from -400 to -433. It is retained as part of the new scene/UI layout. |
| `panelButton.cs`, `ClickPos.cs` | No changes from this work. | Existing selection/button behavior remains in place. |

These are review-sensitive integration points, not evidence of unresolved merge conflicts.
If the partner later publishes a different placement flow, birth/growth flow, or UI flow,
review these hooks together so the combined result keeps both their new behavior and the
placement/boundary protections. Do not resolve a future conflict by blindly taking an entire
file from one side.

## Scenes and assets

`Main Scene`, the Canvas prefab, and the revised forest prefabs are inherited from the
partner's existing commit. The additions made here to the two gameplay scenes are limited
to Main Camera's audio/day-night components and references. Habitat and audio settings
remain adjustable in the Inspector.

Only the three current MP3s and their metadata are included as new audio assets, using the
repository's existing Git LFS rules. The older WAV recordings, the one-minute sharing
preview, and unrelated vendor `.unitypackage.meta` changes are left outside this commit.
They remain in the local working directory; their omission is not a deletion from the project.

## Validation and practical limits

Placement/boundary checks passed in Main Scene and SampleScene, including all eight animal
options, scales, terrain heights, edge/corner movement, and bounds inheritance. The original
vegetation-generation/reservation checks also passed. In the tested random layouts, the
sampled valid placement locations increased from 92 to 638 in Main Scene and 33 to 695 in
SampleScene; counts vary with the generated layout.

Audio/calendar checks passed in both scenes during implementation. Existing integration
logs also cover stats UI, reproduction, family links, growth, and death during mating.
A fresh `MergeValidation.RunMain` run on the review version passed those integration checks.
The shared duration is now 360 seconds; the calendar follows simulation pause/speed.
There is no calendar save persistence yet, and grass regrowth is not connected to the clock.
Supplied MP3 source/license details were not provided; the audio notes record that fact.

The draft status is intentional: the partner can review or test a separate checkout before
any merge into `main`. No changes are pushed directly to `main` or `mainSave` by this task.
