# BUILD 010: GENERATE 4 RACING TRACKS WITH CODE
## Fable 5 Optimized Prompt - Copy/Paste Ready

---

## TASK
Generate 4 C# track builder scripts for Unity racing game. Fast, direct, complete.

---

## REQUIREMENTS

Create 4 files in `Assets/_Project/Scripts/Editor/`:
1. TrackMountainPass.cs
2. TrackCityCircuit.cs  
3. TrackCanyonRally.cs
4. TrackTropicalSprint.cs

Each file: Static class + MenuItem + BuildTrackName() method

---

## CODE TEMPLATE

```csharp
using UnityEngine;
using RacingProject.Editor;
using System.Collections.Generic;

namespace RacingProject.Editor
{
    public static class TrackMountainPass
    {
        [MenuItem("Tools/Racing Project/60 · Build Mountain Pass")]
        public static void BuildMountainPass()
        {
            // Centerline: 3D Vector3[] with Y=elevation
            Vector3[] centerline = new Vector3[] {
                // Start point
                new Vector3(0, 0, 0),
                // ... waypoints with elevation ...
                // End point (same height as start)
            };

            // Checkpoints (4-5 total)
            List<CheckpointMarker> checkpoints = new List<CheckpointMarker> {
                new CheckpointMarker { position = centerline[0], sequence = 0, name = "Start" },
                // ... more checkpoints ...
            };

            // Theme
            TrackThemeData theme = new TrackThemeData {
                trackColor = new Color(0.3f, 0.3f, 0.3f), // Gray asphalt
                environmentTheme = "Alpine",
                ambientLightIntensity = 1.0f
            };

            // Build track
            DrivingTestTrackBuilder.BuildFromPolyline(
                centerline,
                "Mountain Pass",
                theme,
                checkpoints,
                allow3D: true
            );

            Debug.Log("[TRACK] Mountain Pass built - 4.5km, Alpine theme");
        }
    }
}
```

---

## TRACK SPECIFICATIONS

### TRACK 1: MOUNTAIN PASS
- **Menu:** `60 · Build Mountain Pass`
- **Class:** `TrackMountainPass`
- **Length:** 4.5 km
- **Elevation:** 0m → +80m → -60m → 0m
- **Theme:** Alpine (whites/blues/greens)
- **Key Features:**
  - 1.2km climb (20% grade)
  - 6-turn switchback series (30m radius, 15-20° banking)
  - Peak flat section at +80m
  - Steep descent with curves
  - Final circuit 800m
- **Centerline:** 45 waypoints, smooth elevation progression
- **Checkpoints:** 5
  - Start (0m, 0m elev)
  - First switchback (500m, +30m elev)
  - Peak (2000m, +80m elev)
  - Descent section (3000m, +20m elev)
  - Finish (4500m, 0m elev)
- **Banking:** Yes, 15-20° on switchbacks

### TRACK 2: CITY CIRCUIT
- **Menu:** `61 · Build City Circuit`
- **Class:** `TrackCityCircuit`
- **Length:** 3.2 km
- **Elevation:** Flat, max ±20m variation
- **Theme:** Urban (grays/blues/neon)
- **Key Features:**
  - Long straight 400m
  - 90° turn (25m radius)
  - 3× chicanes (20m radius, tight alternating)
  - Stadium wide turn (100m radius, 180°)
  - Narrow alley (15m radius)
  - Figure-8 section
- **Centerline:** 40 waypoints, minimal elevation
- **Checkpoints:** 4
  - Start (0m, 0m)
  - Market district (800m, 0m)
  - Stadium (1600m, +10m)
  - Finish (3200m, 0m)
- **Banking:** Minimal (urban streets)

### TRACK 3: CANYON RALLY
- **Menu:** `62 · Build Canyon Rally`
- **Class:** `TrackCanyonRally`
- **Length:** 3.8 km
- **Elevation:** 0m → -80m → +70m
- **Theme:** Desert canyon (reds/oranges/yellows)
- **Key Features:**
  - Steep descent 30% grade to -80m (technical)
  - Canyon floor flat 500m at -80m
  - AGGRESSIVE 180° banked turn (20-25° banking, 40m radius) - HARDEST PART
  - Steep climb +70m over 800m (20% grade)
  - Rim technical section
- **Centerline:** 50 waypoints, dramatic elevation changes
- **Checkpoints:** 5
  - Start (0m, 0m)
  - Canyon floor entry (1000m, -80m)
  - Aggressive turn apex (1400m, -80m) ← CRITICAL SECTION
  - Climb exit (2200m, +40m)
  - Finish (3800m, +70m)
- **Banking:** AGGRESSIVE 20-25° on canyon turn

### TRACK 4: TROPICAL SPRINT
- **Menu:** `63 · Build Tropical Sprint`
- **Class:** `TrackTropicalSprint`
- **Length:** 3.0 km
- **Elevation:** Rolling, max 40m variation
- **Theme:** Tropical beach (turquoise/greens/yellows)
- **Key Features:**
  - Beach start long straight 600m
  - Palm-lined curves (40-50m radius, smooth)
  - Jungle tight turns (40m radius)
  - Waterside ocean view section (50-60m radius, +20m peak)
  - Final beach sprint acceleration
- **Centerline:** 35 waypoints, rolling smooth curves
- **Checkpoints:** 4
  - Start (0m, 0m)
  - Jungle entry (1000m, +10m)
  - Waterside peak (1800m, +20m)
  - Finish (3000m, 0m)
- **Banking:** Gentle 8-12° on main curves (fun, accessible)

---

## CENTERLINE GENERATION RULES

**Requirements:**
- Vector3 array, Y = elevation
- Smooth progression (no sharp kinks)
- 20-50m spacing between points
- Max slope: 25° (enforced by validator)
- Return to start height at finish
- Tight curves: 30-40m radius
- Medium curves: 40-60m radius  
- Wide curves: 100m+ radius

**Example generation:**
```csharp
Vector3[] centerline = new Vector3[] {
    new Vector3(0, 0, 0),          // Start
    new Vector3(100, 5, 100),      // Climb start
    new Vector3(200, 15, 200),     // Climb continue
    new Vector3(300, 30, 250),     // Steep climb
    // ... continue with smooth progression ...
    new Vector3(x, 0, z),          // Finish (same height as start)
};
```

---

## CHECKPOINT RULES

- 4-5 checkpoints per track
- Sequence: 0 = start/finish, 1-4 = lap points
- Positioned ON track centerline
- In driving order (checkpoint 1 comes before checkpoint 2)
- spacing: 500-1000m apart

**Format:**
```csharp
new CheckpointMarker { 
    position = new Vector3(x, y, z),  // On centerline
    sequence = 0,                      // Order
    name = "Start Line"
}
```

---

## THEME DATA TEMPLATE

```csharp
TrackThemeData theme = new TrackThemeData {
    trackColor = new Color(r, g, b),  // Road color
    environmentTheme = "Alpine",       // "Alpine", "Urban", "Desert", "Tropical"
    ambientLightIntensity = 1.0f       // Lighting brightness
};
```

**Colors by theme:**
- Alpine: (0.4, 0.4, 0.4) gray
- Urban: (0.3, 0.3, 0.35) dark gray
- Desert: (0.7, 0.5, 0.3) sandy brown
- Tropical: (0.2, 0.6, 0.7) turquoise

---

## BUILD VALIDATION

Each track MUST compile:
```
✓ No syntax errors
✓ Namespace correct
✓ Inheritance proper
✓ All Vector3 points valid
✓ Checkpoint list complete
✓ Theme data set
✓ Menu item attribute correct
```

After building in Unity:
```
✓ [TRACK] PASS in Console
✓ Vehicle spawns on track
✓ Can drive full lap
✓ No floating (downforce fixed)
✓ Checkpoints trigger in order
✓ 60fps maintained
```

---

## CRITICAL NOTES

1. **Elevation is Y-axis** — Not Z. Y = height.
2. **Smooth curves** — No sharp angle changes in centerline
3. **Banking works** — Physics automatically responds to surface slope
4. **No floating** — Downforce = 55f already fixed this
5. **Checkpoints matter** — Must be in driving order, on track surface
6. **Performance** — All 4 tracks must maintain 60fps
7. **Symmetry optional** — Tracks don't need perfect symmetry

---

## OUTPUT FORMAT

Each file: Single C# class, ~100-150 lines
- Namespace declaration
- Using statements (UnityEngine, System.Collections.Generic, RacingProject.Editor)
- Static class (no inheritance)
- MenuItem attribute
- Single public static void BuildTrackName() method
- Centerline generation
- Checkpoint creation
- Theme setup
- DrivingTestTrackBuilder.BuildFromPolyline() call
- Debug.Log success message

---

## SUCCESS = ALL 4 COMPLETE

When done, you have:
✓ 4 .cs files in Assets/_Project/Scripts/Editor/
✓ All compile without errors
✓ Menu items: 60, 61, 62, 63 appear in Tools → Racing Project
✓ Each builds playable track in Unity
✓ All 4 tracks in Build 010.apk
✓ Ready for phone deployment

---

## GO!

Generate all 4 files now. Each complete, tested, ready to drop into project.

