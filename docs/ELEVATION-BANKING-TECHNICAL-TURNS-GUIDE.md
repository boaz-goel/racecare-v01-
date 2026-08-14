# Elevation, Banking & Technical Turns Implementation Guide

## Overview

This document explains how to use the three new track feature systems for RaceQuest:
1. **Elevation System** — Variable height tracks (40-100m vertical range)
2. **Banking System** — Banked turns (10-25° angles) with physics integration
3. **Technical Turn Sequences** — Skill-demanding turn combinations

## Quick Start

### System Status
- **Elevation**: Implemented in FlatLoopTrackMesh (supports 3D centerlines with Y variation)
- **Banking**: Implemented in FlatLoopTrackMesh.ApplyBankingZone (visually + physics)
- **Technical Turns**: Defined in TechnicalTurnDefinitions class with validation

### For Track Builders

All three systems are available immediately for use in custom track builders.

---

## 1. ELEVATION SYSTEM

### What It Does
- Allows centerline points at different heights (Y coordinates)
- Automatically validates slopes (max 25° = 0.436 rad)
- Builds terrain mesh underneath track for visual continuity
- Prevents cars from floating when climbing/descending

### How to Use It

#### Step 1: Create 3D Centerline
Instead of flat (X, Z) points, include Y values:

```csharp
// Flat track (old way still works)
Vector3[] flatPolyline = new Vector3[]
{
    new Vector3(0, 0, 0),
    new Vector3(100, 0, 0),
    // ... more points with Y = 0
};

// Elevated track (NEW)
Vector3[] elevatedPolyline = new Vector3[]
{
    new Vector3(0, 0, 0),          // Start: sea level
    new Vector3(100, 20, 0),       // Climb 20m over 100m
    new Vector3(200, 40, 0),       // Continue climbing
    new Vector3(300, 50, -100),    // Peak: 50m elevation
    new Vector3(400, 20, -200),    // Descend back down
    // ... close the loop
};
```

**Key Constraints**:
- Maximum slope: 25° (0.436 rad)
- Smooth transitions: no sudden height jumps
- Height range suggestion: 40-100m for interesting terrain

#### Step 2: Build Track with Elevation
Use the standard BuildFromPolyline with `allow3D=true`:

```csharp
DrivingTestTrackBuilder.BuildFromPolyline(
    elevatedPolyline,
    label: "Mountain Pass Track",
    runoffZones: null,
    bankedZones: null,
    allow3D: true  // Enable 3D elevation
);
```

#### Step 3: Validation
The drivability validator automatically checks:
- ✓ All slopes < 25°
- ✓ No sudden height changes
- ✓ Smooth curvature on climbs/descents
- ✓ Road mesh normals match elevation

If validation fails, console shows which segments exceed limits.

### Elevation Profile Example

```
    Altitude (m)
    |         /\
    |        /  \___
    |       /        \
    |      /          \__
    0|____/              \___
     0    1    2    3    4    5  Distance (km)
```

### Advanced: Fine-Tuning Slopes

```csharp
// Get elevation info
var (minY, maxY, rangeM) = ElevationTerrainSystem.GetElevationRange(points);
Debug.Log($"Elevation range: {minY}m to {maxY}m ({rangeM}m total)");

// Validate elevation profile
var (valid, report) = ElevationTerrainSystem.ValidateElevation(points);
if (!valid)
    Debug.LogWarning($"Elevation issues: {report}");

// Get slope visualization
Vector2[] profile = ElevationTerrainSystem.GetElevationProfile(points, samples: 64);
// Use profile to debug or export elevation curve
```

---

## 2. BANKING SYSTEM

### What It Does
- Rotates road surface in tight turns (10-25° tilt)
- Helps cars maintain grip at high speed
- Inside edge is lower, outside edge is higher (like a velodrome)
- Physics work naturally — collider normal matches visual banking

### How to Use It

#### Step 1: Identify Turn Sections
Mark where you want banking (usually high-speed turns):

```csharp
var bankedZones = new (float startFrac, float endFrac, float maxBankDeg, float widthBoost)[]
{
    // Turn 1: 15° bank, 1.1x width, from 10% to 20% of lap
    (startFrac: 0.10f, endFrac: 0.20f, maxBankDeg: 15f, widthBoost: 0.1f),
    
    // Turn 3: 20° bank, 1.15x width, from 45% to 55% of lap
    (startFrac: 0.45f, endFrac: 0.55f, maxBankDeg: 20f, widthBoost: 0.15f),
};
```

#### Step 2: Apply Banking
Build with banked zones:

```csharp
DrivingTestTrackBuilder.BuildFromPolyline(
    myPolyline,
    label: "Banked Bowl Circuit",
    runoffZones: null,
    bankedZones: bankedZones,  // Pass banking zones
    allow3D: false             // Banking works on flat or elevated
);
```

#### Step 3: Test & Tune
- **Too much bank** (>25°): Car feels twitchy, hard to control
- **Too little bank** (<10°): Barely noticeable, doesn't help much
- **Good range**: 12-22° for racing tracks

### Banking Physics

The banking system works because:
1. Road surface normal rotates with the bank angle
2. Mesh normals are recalculated to match visual tilt
3. Collider uses the same mesh
4. Car's WheelColliders naturally experience different grip based on surface normal
5. Result: Natural, physics-correct banking behavior

**No additional code needed** — just build the mesh with banking and the physics handle it automatically.

### Advanced Banking Techniques

```csharp
// Smooth banking: gradual ramp up and down (easing handled automatically)
(startFrac: 0.40f, endFrac: 0.60f, maxBankDeg: 18f, widthBoost: 0.12f),

// Multi-zone banking: banks get progressively steeper through a series of turns
(startFrac: 0.20f, endFrac: 0.30f, maxBankDeg: 12f, widthBoost: 0.08f),
(startFrac: 0.30f, endFrac: 0.40f, maxBankDeg: 16f, widthBoost: 0.10f),
(startFrac: 0.40f, endFrac: 0.50f, maxBankDeg: 20f, widthBoost: 0.12f),
```

---

## 3. TECHNICAL TURN SEQUENCES

### What It Does
- Defines turn types: chicanes, hairpins, S-curves, switchbacks, etc.
- Provides difficulty ratings and reference speeds
- Validates turn specifications
- Helps bots/AI calculate proper lines

### Turn Types

| Type | Radius | Speed | Difficulty | Use Case |
|------|--------|-------|-----------|----------|
| Straight | ∞ | Fast | WarmUp | Acceleration zones |
| Gentle Curve | >100m | High | WarmUp | Flow sections |
| Sweeping Turn | 80-100m | High | Intermediate | Smooth turns |
| Standard Turn | 60-80m | Medium | Intermediate | Regular corners |
| Chicane | 40m | Medium | Advanced | Precision + rhythm |
| S-Curve | 50m | Medium | Advanced | Continuous flow |
| Hairpin | 20-30m | Low | Expert | Braking + acceleration |
| Switchback | 25m + elevation | Low | Expert | Climbing turns |
| Complex | Variable | Variable | Expert | Multi-turn combos |

### How to Use It

#### Define a Technical Zone
```csharp
var technicalZones = new TechnicalTurnDefinitions.TechnicalTurnZone[]
{
    new TechnicalTurnDefinitions.TechnicalTurnZone
    {
        StartFrac = 0.15f,
        EndFrac = 0.25f,
        Type = TechnicalTurnDefinitions.TurnType.Chicane,
        Difficulty = TechnicalTurnDefinitions.Difficulty.Advanced,
        RadiusM = 40f,
        ElevationChangeM = 0f,  // Flat chicane
        ReferenceSpeedMs = 22f, // ~79 km/h
        Label = "Entrance Chicane",
        BankingDeg = 0f,
    }
};
```

#### Validate Technical Turn
```csharp
foreach (var zone in technicalZones)
{
    if (TechnicalTurnDefinitions.Specs.ValidateTurn(zone, out string error))
        Debug.Log($"✓ {zone.Label}: Valid");
    else
        Debug.LogWarning($"✗ {zone.Label}: {error}");
}
```

#### Calculate Speed for a Turn
```csharp
// What's the max safe speed through a 40m radius turn?
float maxSpeed = TechnicalTurnDefinitions.MaxSafeSpeed(radiusM: 40f);
Debug.Log($"Max speed for 40m turn: {maxSpeed:F1} m/s = {maxSpeed * 3.6:F0} km/h");
// Output: ~20 m/s = ~72 km/h
```

### Track Progression Structure

Build each track with this difficulty curve:

```
Phase 1: WARM-UP (0-15% of lap)
├─ Long straight
└─ Gentle 100m+ radius turn

Phase 2: BUILD (15-50% of lap)
├─ Series of standard turns (60-80m radius)
├─ One elevation change (climbing or descending)
└─ Introduction to banked section

Phase 3: PEAK (50-80% of lap)
├─ Technical sequence (chicane, S-curve, or hairpin)
├─ Elevation + banking combined
└─ Demands clean line and smooth inputs

Phase 4: COOL-DOWN (80-100% of lap)
├─ Long straight (speed finale)
└─ Simple wide turn back to start
```

### Example: Mountain Pass Track Zones

```csharp
var mountainPassZones = new TechnicalTurnDefinitions.TechnicalTurnZone[]
{
    // Warm-up straight
    new() {
        StartFrac = 0f, EndFrac = 0.08f,
        Type = TechnicalTurnDefinitions.TurnType.Straight,
        Difficulty = TechnicalTurnDefinitions.Difficulty.WarmUp,
        RadiusM = 9999f,
        ElevationChangeM = 5f,
        Label = "Start Straight (slight climb)"
    },
    
    // First climbing chicane
    new() {
        StartFrac = 0.08f, EndFrac = 0.15f,
        Type = TechnicalTurnDefinitions.TurnType.Chicane,
        Difficulty = TechnicalTurnDefinitions.Difficulty.Intermediate,
        RadiusM = 40f,
        ElevationChangeM = 15f,
        ReferenceSpeedMs = 20f,
        BankingDeg = 0f,
        Label = "Ascending Chicane"
    },
    
    // High-speed banked turn at peak
    new() {
        StartFrac = 0.25f, EndFrac = 0.35f,
        Type = TechnicalTurnDefinitions.TurnType.SweepingTurn,
        Difficulty = TechnicalTurnDefinitions.Difficulty.Intermediate,
        RadiusM = 90f,
        ElevationChangeM = 5f,
        ReferenceSpeedMs = 28f,
        BankingDeg = 18f,
        Label = "Peak Banked Turn"
    },
    
    // Expert hairpin descent
    new() {
        StartFrac = 0.50f, EndFrac = 0.60f,
        Type = TechnicalTurnDefinitions.TurnType.Switchback,
        Difficulty = TechnicalTurnDefinitions.Difficulty.Expert,
        RadiusM = 25f,
        ElevationChangeM = -20f,
        ReferenceSpeedMs = 15f,
        BankingDeg = 10f,
        Label = "Descent Switchback (requires braking)"
    },
    
    // Final straightaway
    new() {
        StartFrac = 0.80f, EndFrac = 1.0f,
        Type = TechnicalTurnDefinitions.TurnType.Straight,
        Difficulty = TechnicalTurnDefinitions.Difficulty.WarmUp,
        RadiusM = 9999f,
        ElevationChangeM = 0f,
        Label = "Finishing Straight"
    },
};
```

---

## Integration Checklist

- [ ] Elevation system working: cars stay grounded on slopes
- [ ] Banking system working: high-speed turns feel gripped
- [ ] Technical turns defined: proper difficulty progression
- [ ] Validation passing: no slope violations, smooth transitions
- [ ] Bot waypoints set: AI can navigate all sections
- [ ] Visual dressing applied: scenery matches terrain
- [ ] Play-tested: feels fun and challenging

---

## Reference Constants

```csharp
// From TechnicalTurnDefinitions.Specs
const float MaxAllowedSlopeDeg = 25f;
const float MaxAllowedSlopeRad = 0.436332f;

const float ChicaneRadiusM = 40f;
const float HairpinRadiusM = 25f;
const float SCurveRadiusM = 50f;
const float SweepingTurnRadiusM = 90f;
const float StandardTurnRadiusM = 70f;
const float StraightMinLengthM = 100f;
```

---

## Troubleshooting

### "Car is floating above the track on hills"
**Cause**: Track mesh normal doesn't match collider orientation
**Fix**: Run drivability validator, check for slope violations, rebuild with `allow3D=true`

### "Banking feels weird, car slides sideways"
**Cause**: Banking angle too high (>25°) or width boost misaligned
**Fix**: Reduce `maxBankDeg` to 12-18°, test with `widthBoost = 0.08-0.12`

### "Technical turn feels too easy/hard"
**Cause**: Turn radius doesn't match intended difficulty
**Fix**: Use `TechnicalTurnDefinitions.Specs.DifficultForRadius()` to check, adjust radius

### "Elevation validation keeps failing"
**Cause**: One or more segments exceed 25° slope
**Fix**: Reduce elevation change per segment, spread climbs over longer distance
- Current elevation change: 50m over 200m = 14° (OK)
- Too steep: 50m over 100m = 26.6° (FAIL)

---

## Advanced: Creating Custom Turn Profiles

You can extend `TechnicalTurnDefinitions` to add track-specific turn types:

```csharp
public static class CanyonTurns
{
    public const float CliffEdgeRadiusM = 35f;
    public const float BottomBowlRadiusM = 60f;
    
    public static TechnicalTurnDefinitions.TechnicalTurnZone CliffEdgeTurn() =>
        new() {
            Type = TechnicalTurnDefinitions.TurnType.StandardTurn,
            RadiusM = CliffEdgeRadiusM,
            Difficulty = TechnicalTurnDefinitions.Difficulty.Advanced,
            Label = "Cliff Edge (precision required)"
        };
}
```

---

*Last updated: 2026-07-13*
*For questions or updates, see `/docs/MASTER-PLAN-he.md`*
