# Day/night cycle and audio

Both **SampleScene** and **Main Scene** have a **Day Night Cycle** on Main Camera.
Select it to edit the shared settings inline, or select
`Assets/Settings/DayNightSettings.asset` directly.

- **Seconds Per Day**: duration of a full 24-hour cycle at 1x speed (default 360 seconds / 6 minutes).
- **Starting Day / Starting Hour**: initial calendar date on entering Play (Day 1, 08:00).
- **Sunrise / Sunset Hour**: daytime boundaries (06:00–18:00 by default).
- **Transition Hours**: duration of dawn/dusk lighting and audio fades in game hours.
- **Lighting**: day/night light intensity, ambient colors, sky exposure, and sun direction.
- **Show Clock**: toggles the Day / HH:MM / Day-or-Night display at the top of the screen.

Changes to duration and lighting update live. Starting date changes apply on the next Play.
Settings are shared assets, so Inspector edits during Play remain after stopping.
The Inspector also offers advance-one-hour/day buttons for previewing transitions; these
advance the calendar but do not simulate animal behavior for the skipped time.

The calendar uses scaled Unity time, so the existing game-speed and pause controls apply.
Audio retains its natural pitch and continues during a simulation pause.
Disabling the cycle freezes its calendar and restores the original scene lighting;
re-enabling resumes the same date. Restarting/reloading the scene starts a new calendar.
There is no save-game persistence or offline progression yet.

## Using the calendar for grass regrowth

Find the cycle once and cache it:

```csharp
using DeerWolfSim;

DayNightCycle cycle = FindAnyObjectByType<DayNightCycle>();
```

Available values:

| Value | Meaning |
| --- | --- |
| `DayNumber` | One-based calendar day; increments at midnight. |
| `Hour` | Current game hour in the range 0–24. |
| `IsDay` | Whether the hour is between sunrise and sunset. |
| `Daylight` | Smooth 0–1 lighting/audio blend. |
| `TotalDays` | Absolute game days, where Day 1 at midnight is 0. |
| `ElapsedDays` | Game days elapsed since this scene's configured starting date. |
| `DayChanged` | Event carrying each new day number crossed, including large time steps. |

For a half-day regrowth delay, store an absolute timestamp when grass is eaten:

```csharp
regrowAt = cycle.TotalDays + 0.5;
// Later, during the grass system's update:
if (depleted && cycle.TotalDays >= regrowAt)
    Regrow();
```

This works across midnight, changes to day length, and accelerated time. For once-per-day
work, subscribe to `cycle.DayChanged` and unsubscribe when the listener is disabled.
The event argument is the crossed day; the clock already holds the final time of the
current step. Grass and ponds now use the clock as described below; animal behavior
is not connected to resource consumption yet.

## Grass and pond resources

`GrassPatch.prefab` and `WaterPool.prefab` each have a **Habitat Resource** component.
Generated instances bind to the existing `DayNightCycle` in their own scene. Capacity
defaults to 100 units per object. Stock/history are runtime state and reset on a new Play session.

- Grass remains visible until empty, then disappears and regrows in the same location.
- Pond water shrinks with remaining stock, exposing a dry bed; the bank remains visible.
- Fully depleted stock returns at full capacity after 1 game day. Repeated depletion
  immediately after regrowth takes 2 days, then 3 days, and so on.
- Each full available day without consumption reduces the next delay by one, down to
  a minimum of 1 day. Time spent empty does not reduce it. Partial consumption interrupts
  that unused-day interval but does not increase the delay until stock reaches zero.
- Partly used stock stays partly used until depleted; it does not refill every midnight.
- Delays measure full elapsed game days, respect pause/speed/day-length changes, and
  handle the clock's advance buttons. Depleting at 23:00 does not regrow at midnight.
- The existing habitat reservation is retained, so regrowth does not move or duplicate
  the object. Grass remains walkable and does not gain a collider.

To test in Main Scene or SampleScene, press Play and focus the **Game** view. An
Editor-only **Resource Tester** panel appears automatically:

- Point at a grass patch or pond and press **G** to select it. A yellow marker identifies
  the resource and stays on its location while empty. Its Inspector is selected too.
- Press **C** to consume 25%, **X** to deplete, and **J** to advance the calendar one day.
- Press **F8** to hide/show the tester. Shortcuts are ignored while typing in an animal name field.

No mouse click is needed, so testing does not place or select animals. Tiny patches have
a small cursor tolerance; this is a debug picker and can select through scenery. Grass
still has no collider. The tester is excluded from player builds and requires restarting
Play after its script is first imported. Advancing the calendar does not fast-forward animal AI.

Alternatively, expand **Generated Plane Habitat**, select a resource, and use its
Inspector's **Consume 25%** / **Deplete resource** buttons. **Day Night Cycle** also has
an **Advance 1 game day** button. No animal consumes anything automatically.

Future integration can obtain the root component with
`hit.collider.GetComponentInParent<HabitatResource>()` for a pond and call
`resource.Consume(amount)`. It returns the actual consumed amount (zero while empty or
without a clock). Grass has no collider, so callers must find its component separately.
`Amount`, `Capacity`, `IsDepleted`, `NextRecoveryDays`, `DaysUntilRegrowth`, and
`AmountChanged` expose resource state. `NextRecoveryDays` is for the next depletion;
`DaysUntilRegrowth` describes the current wait. No deer/wolf code has been modified.

The pond's **Pond Water Obstacle** child has a solid convex mesh collider covering the
water footprint, extending from the base to approximately 3 units above the water
(scaled with the prefab). It uses the existing **Trees** obstacle layer so current
animal avoidance sees it without changing animal masks. The collider stays present
when empty to keep the basin blocked during refill. The water surface can shrink
without shrinking the obstacle.

The source pond mesh/materials are preserved. An explicit editor command,
**Tools > Deer Wolf Sim > Configure Grass and Pond Resources**, can rebuild the split
water/bank meshes and raised collider and update only these two prefabs. No scene,
generator, animal, or camera files are modified by this command.

## Audio

Main Camera's **Simulation Audio** controls ambience volume, placement volume, and startup fade.
Day and night loops use an equal-power blend driven by `Daylight`.

| User-supplied file | Project asset | Use |
| --- | --- | --- |
| `forest-ambience (1).mp3` | `Assets/Audio/DayAmbience.mp3` | Daytime loop |
| `night-ambience.mp3` | `Assets/Audio/NightAmbience.mp3` | Nighttime loop |
| `pop-pop.mp3` | `Assets/Audio/PlacementPop.mp3` | Successful animal placement |

The MP3s are copied unchanged. The previous WAVs and share preview are retained locally
and excluded from the review commit; the two gameplay scenes reference these MP3s. Loop-end seamlessness depends on the
supplied recordings; no audio editing or pitch shifting is applied.

## Validation

In a separate Unity batch process, run `DeerWolfSim.Editor.AudioValidation.Run` for
SampleScene or `DeerWolfSim.Editor.AudioValidation.RunMain` for Main Scene. The checks
cover calendar rollover/skipped days, timestamp-based regrowth, pause/speed, supplied
audio bindings, placement sounds, day/night mixing, lighting, and component lifecycle.
These entry points exit the editor when finished; do not run them in an interactive session.

For resources, run `DeerWolfSim.Editor.HabitatResourceValidation.Run` in a separate
Unity batch process. It checks recovery history and clock changes, generated prefab
bindings, depletion/refill visuals, rotated/scaled pond coverage, obstacle raycasts,
and a moving rigidbody pressing against the pond. `PrepareAndRun` first rebuilds the
resource prefabs. Pond previews are written to `Logs/ResourceValidation/`.
