# BUILD 010: PROCEDURAL TRACK GENERATION WITH CODE
## Comprehensive Prompt for Claude Code

---

## MISSION
Generate 4 complete racing tracks programmatically using C# code in Unity.
Each track: full geometry, elevation, banking, checkpoints, bot paths, integrated into game.

---

## SYSTEM SPECIFICATIONS

### Prerequisites (Already Ready)
- ✅ Downforce fixed (14f → 55f in DrivingFeelProfile.cs)
- ✅ Elevation system: 3D centerlines supported
- ✅ Banking system: Physics-correct surface tilting
- ✅ Technical turns: Chicane/hairpin/S-curve/switchback defined
- ✅ Track builders: FlatLoopTrackMesh, ModularTrackAssembler available
- ✅ Checkpoint system: Ready to use
- ✅ Bot pathfinding: Waypoint system ready

### Track Building Architecture
Use: `DrivingTestTrackBuilder.BuildFromPolyline()`
```csharp
public static void BuildFromPolyline(
    Vector3[] polyline,           // 3D centerline (with Y elevation)
    string trackName,
    TrackThemeData theme,         // Optional: colors, lighting
    List<CheckpointMarker> checkpoints,  // Positioned checkpoints
    bool allow3D = true           // Enable elevation
)
```

---

## TRACK SPECIFICATIONS TO GENERATE

### TRACK 1: MOUNTAIN PASS
**Filename:** `TrackMountainPass.cs`
**Location:** `Assets/_Project/Scripts/Editor/TrackMountainPass.cs`

**Menu Item:**
```csharp
[MenuItem("Tools/Racing Project/60 · Build Mountain Pass")]
```

**Specifications:**
- **Length:** 4.5 km
- **Elevation:** 0m → +80m climb → -60m descent → 0m finish
- **Theme:** Alpine (whites, blues, greens, grays)
- **Features:**
  - Long initial climb (20% grade, 1.2 km)
  - Switchback series: 6 tight turns ascending (10m spacing)
  - Peak viewpoint: Flat section at +80m
  - Technical descent: Steep section with curves
  - Final circuit: 800m return to start
  - Banking: 15-20° on switchbacks, 12° on descent turns

**Centerline Points:** 40-50 waypoints
```
Start (0,0,0) → 
Climb section (multiple Z increases) →
Switchback 1-6 (elevation increases, tight radius 30m) →
Peak (elev +80) →
Descent (steep slope -60) →
Final turns →
Finish (0,0,0)
```

**Checkpoints:** 5 total
1. Start line (0m)
2. First switchback cluster (500m, +30m elev)
3. Peak (2000m, +80m elev)
4. Descent technical section (3000m, +20m elev)
5. Final straight (4200m, 0m elev)

**Bot Path:** 14 waypoints along optimal racing line
- Respects switchback radius
- Takes smooth line down descent
- Smooth corners on final circuit

**Validation:**
- Slope max 25° (enforced)
- No gaps in centerline
- Checkpoints in driving order
- 60fps performance verified

---

### TRACK 2: CITY CIRCUIT
**Filename:** `TrackCityCircuit.cs`
**Location:** `Assets/_Project/Scripts/Editor/TrackCityCircuit.cs`

**Menu Item:**
```csharp
[MenuItem("Tools/Racing Project/61 · Build City Circuit")]
```

**Specifications:**
- **Length:** 3.2 km
- **Elevation:** Minor 20m variation (urban hills)
- **Theme:** Urban (grays, blues, neon accents)
- **Features:**
  - Downtown section: Long straight, 90° corner
  - Market district: Tight chicanes (3x tight S-curves)
  - Stadium area: Wide open section, 180° turn
  - Technical alley: Narrow tight turns
  - Final approach: Urban canyon feeling
  - Banking: Minimal (urban streets, flat)

**Centerline Points:** 35-40 waypoints
```
Start (downtown) →
Long straight (400m) →
90° turn (tight radius 25m) →
Chicane 1-3 (tight alternating turns, 20m radius) →
Stadium area (wide 100m radius turn) →
Figure-8 section →
Narrow alley (tight 15m radius turns) →
Finish
```

**Checkpoints:** 4 total
1. Start (downtown)
2. Market district entry (800m, after first chicane)
3. Stadium area (1600m, at wide turn)
4. Finish (3200m, after alley)

**Bot Path:** 12 waypoints
- Hit apexes on tight corners
- Smooth through chicanes
- Fast line through wide stadium section
- Precision through narrow alley

**Validation:**
- Urban feeling (no slopes >15°)
- Tight radius turns consistent
- No unrealistic banking
- Performance target met

---

### TRACK 3: CANYON RALLY
**Filename:** `TrackCanyonRally.cs`
**Location:** `Assets/_Project/Scripts/Editor/TrackCanyonRally.cs`

**Menu Item:**
```csharp
[MenuItem("Tools/Racing Project/62 · Build Canyon Rally")]
```

**Specifications:**
- **Length:** 3.8 km
- **Elevation:** Drop 0m → -80m (canyon floor) → +70m (rim)
- **Theme:** Desert canyon (reds, oranges, sandy yellows)
- **Features:**
  - Steep descent into canyon (30% grade, technical)
  - Canyon floor: Flat section 500m
  - Aggressive banked turn: 180° at -80m (20-25° banking)
  - Steep climb out: +70m gain over 800m (20% grade)
  - Rim section: Technical curves at elevation
  - Banking: AGGRESSIVE 20-25° on canyon floor turn

**Centerline Points:** 45-50 waypoints
```
Start (rim, 0m) →
Descent section (multiple steep drops to -80m, 30% grade) →
Canyon floor (flat, -80m elevation) →
Aggressive 180° banked turn (25° banking, tight radius 40m) →
Steep climb (multiple elevation gains to +70m, 20% grade) →
Rim technical section (curves at height) →
Finish (rim, +70m)
```

**Checkpoints:** 5 total
1. Start (rim, 0m)
2. Canyon floor entry (1000m, -80m elev)
3. Aggressive banked turn apex (1400m, -80m elev, HARDEST SECTION)
4. Climb exit (2200m, +40m elev)
5. Finish (3800m, +70m elev)

**Bot Path:** 16 waypoints
- Smooth descent respecting steep grade
- Perfect line through aggressive banking (critical!)
- Smooth climb with no cutting
- Technical precision on rim section

**Validation:**
- Descent slope valid (<30°)
- Banking on turn: exactly 20-25°
- Climb achievable (max 25°)
- Aggressive section clearly marked
- High difficulty verified

---

### TRACK 4: TROPICAL SPRINT
**Filename:** `TrackTropicalSprint.cs`
**Location:** `Assets/_Project/Scripts/Editor/TrackTropicalSprint.cs`

**Menu Item:**
```csharp
[MenuItem("Tools/Racing Project/63 · Build Tropical Sprint")]
```

**Specifications:**
- **Length:** 3.0 km
- **Elevation:** Rolling 40m variation (beach hills)
- **Theme:** Tropical beach (turquoise, greens, sandy yellows)
- **Features:**
  - Beach start: Long straight 600m
  - Palm-lined curves: Smooth flowing section
  - Jungle transition: Tight curves (radius 40m)
  - Waterside section: Ocean view, flowing curves
  - Final beach sprint: Long acceleration finish
  - Banking: Gentle 8-12° on main curves (fun, not extreme)

**Centerline Points:** 30-35 waypoints
```
Start (beach, 0m) →
Beach straight (600m, flat) →
Palm-lined curves (multiple smooth turns, 40-50m radius, mild elevation) →
Jungle entry (tight turns, 40m radius) →
Waterside section (flowing curves, 50-60m radius, +20m elev peak) →
Final beach straight (acceleration zone) →
Finish (beach, 0m)
```

**Checkpoints:** 4 total
1. Start (beach)
2. Jungle entry (1000m, after palm curves)
3. Waterside peak (1800m, +20m elev, scenic)
4. Finish (3000m, beach)

**Bot Path:** 12 waypoints
- Smooth flow through all curves
- Maintain speed on beach straights
- Peak elevation management on waterside
- Fast finish line approach

**Validation:**
- Gentle elevation (40m max, achievable)
- Smooth radius consistency (40-60m range)
- Gentle banking (8-12°, fun not extreme)
- Performance: 60fps easy on this accessible track

---

## CODE IMPLEMENTATION REQUIREMENTS

### File Structure
Create 4 separate C# files:
```
Assets/_Project/Scripts/Editor/
├── TrackMountainPass.cs
├── TrackCityCircuit.cs
├── TrackCanyonRally.cs
└── TrackTropicalSprint.cs
```

### Each File Must Contain

**Class Name:** `TrackMountainPass` (etc.)
**Inheritance:** None (static menu functions only)
**Namespace:** `RacingProject.Editor`

**Required Method:**
```csharp
[MenuItem("Tools/Racing Project/60 · Build Mountain Pass")]
public static void BuildMountainPass()
{
    // 1. Define 3D centerline (Vector3[] with elevation)
    Vector3[] centerline = new Vector3[] { 
        /* All waypoints with Y elevation */ 
    };
    
    // 2. Create checkpoint markers
    List<CheckpointMarker> checkpoints = new List<CheckpointMarker> {
        /* 5 checkpoints positioned */
    };
    
    // 3. Create theme data (colors, lighting)
    TrackThemeData theme = new TrackThemeData {
        trackColor = new Color(r, g, b),
        environmentTheme = "Alpine",
        /* other properties */
    };
    
    // 4. Call builder
    DrivingTestTrackBuilder.BuildFromPolyline(
        centerline,
        "Mountain Pass",
        theme,
        checkpoints,
        allow3D: true
    );
    
    // 5. Log success
    Debug.Log("[TRACK] MOUNTAIN PASS BUILT - 4.5km, Alpine Theme");
}
```

### Centerline Generation

**Requirements:**
- Vector3[] array with elevation (Y values change)
- Smooth curve (no sharp kinks)
- Proper spacing (20-50m between points)
- Elevation increases/decreases smooth (max 25° slope)
- Return to start height at finish

**Example (smooth curve):**
```csharp
Vector3[] centerline = new Vector3[] {
    new Vector3(0, 0, 0),           // Start
    new Vector3(50, 2, 50),         // Slight climb
    new Vector3(100, 5, 100),       // Continue climb
    // ... more points with smooth elevation progression ...
    new Vector3(0, 0, 4500),        // Finish (same height as start)
};
```

### Checkpoint System

**Format:**
```csharp
CheckpointMarker checkpoint = new CheckpointMarker {
    position = new Vector3(x, y, z),
    sequence = 0,  // 0 = start/finish
    name = "Start Line"
};
```

**Each Track:** 4-5 checkpoints, in driving order

### Theme Data

**Required Fields:**
```csharp
public class TrackThemeData {
    public Color trackColor;           // Road surface color
    public Color3 skyColor;            // Sky gradient
    public string environmentTheme;    // "Alpine", "Urban", "Desert", "Tropical"
    public float ambientLightIntensity;
    public List<string> scenerySets;   // What to render around track
}
```

### Validation

**Each track MUST:**
- [ ] Centerline has no gaps
- [ ] Elevation changes are smooth (max 25°)
- [ ] All checkpoints positioned on track surface
- [ ] Checkpoint sequence in driving order
- [ ] Bot path defined (12-16 waypoints)
- [ ] Compiles without errors
- [ ] Builds successfully in Unity
- [ ] Drivable without floating (downforce fix validates this)
- [ ] 60fps target maintained

### Testing After Build

```
1. Tools → Racing Project → 60 · Build Mountain Pass
2. Wait for "[TRACK] PASS" in Console
3. Press Play
4. Verify:
   - Vehicle spawns on track
   - Can drive full lap
   - No floating
   - Checkpoints trigger in order
   - Bots spawn and race
   - 60fps stable
5. Repeat for all 4 tracks
```

---

## SUCCESS CRITERIA

**After Code Generation:**
- ✅ 4 C# files created
- ✅ All menu items working
- ✅ Each track builds without errors
- ✅ Centerlines: 3D with proper elevation
- ✅ Banking implemented (min 2 banked sections per track)
- ✅ Checkpoints: 4-5 per track, positioned
- ✅ Bot paths: 12-16 waypoints per track
- ✅ Zero floating issues
- ✅ 60fps performance maintained
- ✅ All 4 tracks drivable and fun

**Output:** Build 010.apk with 4 selectable tracks

---

## CRITICAL NOTES

1. **Elevation is KEY** — Each track needs distinct elevation profile
2. **Banking matters** — Makes high-speed turns feel right
3. **Technical turns** — Require precision but stay fair
4. **Smooth curves** — No sharp kinks in centerline
5. **Checkpoint placement** — Must be on drivable surface
6. **Bot paths** — Smooth, respecting track geometry
7. **Performance** — 60fps non-negotiable (downforce fixed this)

---

## SUBMIT

Once code is written and verified working:
1. All 4 tracks build in Unity
2. No console errors
3. Test drive each track (1 lap minimum)
4. Verify 60fps on all tracks
5. Build Build 010.apk
6. Deploy to phone
7. Test on device

**EXPECTED OUTCOME:** Fully playable game with 4 unique, challenging tracks! 🎮🏁

