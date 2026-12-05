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
current step. Grass/animal behavior has not been changed or connected to these hooks.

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
