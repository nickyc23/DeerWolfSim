# Draft review: audio, day/night, placement, and habitat integration

Prepared December 5, 2026 for `codex/audio-day-night-placement` targeting `main`.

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

The latest placement adjustment changed exactly one approved line in `PlacePrefab.cs`:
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
