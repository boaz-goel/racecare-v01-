# Quick Reference: Elevation, Banking & Technical Turns

## ONE-MINUTE OVERVIEW

**3 New Systems Available**:
1. Elevation (3D tracks, 40-100m vertical)
2. Banking (10-25° tilted turns)
3. Technical Turns (9 defined types)

**Status**: Ready to use immediately

---

## ELEVATION — 3D TRACKS

### Create 3D Polyline
```csharp
Vector3[] polyline = new Vector3[] {
    new Vector3(0, 0, 0),        // Start
    new Vector3(100, 20, 0),     // Climb 20m
    new Vector3(200, 40, 0),     // Continue climb
    new Vector3(300, 50, -100),  // Peak
    // ... more points
};
```

### Build with Elevation
```csharp
DrivingTestTrackBuilder.BuildFromPolyline(
    polyline, "Track Name", null, null, 
    allow3D: true  // Enable elevation
);
```

### Constraints
- Max slope: **25°**
- Max elevation change: **40-100m**
- Must close properly: first ≈ last

### Validation
Automatic. Console shows violations if slope > 25°.

---

## BANKING — TILTED TURNS

### Define Banked Zones
```csharp
var bankedZones = new[] {
    (startFrac: 0.10f,  // Start at 10% of lap
     endFrac: 0.20f,    // End at 20% of lap
     maxBankDeg: 15f,   // Tilt angle (10-22° recommended)
     widthBoost: 0.1f), // Width multiplier (1.0 = normal)
};
```

### Build with Banking
```csharp
DrivingTestTrackBuilder.BuildFromPolyline(
    polyline, label, null,
    bankedZones: bankedZones  // Pass zones
);
```

### Physics
- **Automatic**: No extra code needed
- **Natural**: WheelColliders respond to surface angle
- **Works on**: Flat or elevated tracks

### Recommended Values
- Gentle: 12-15° bank
- Moderate: 15-18° bank
- Aggressive: 18-22° bank
- Extreme: 22-25° bank (use carefully)

---

## TECHNICAL TURNS — DIFFICULTY TIERS

### Turn Types Quick Table
| Type | Radius | Difficulty | Notes |
|------|--------|-----------|-------|
| Straight | ∞ | WarmUp | Long straightaways |
| Gentle | >100m | WarmUp | Flow sections |
| Sweeping | 80-100m | Intermediate | Smooth turns |
| Standard | 60-80m | Intermediate | Regular corners |
| Chicane | 40m | Advanced | Precision needed |
| S-Curve | 50m | Advanced | Flowing rhythm |
| Hairpin | 20-30m | Expert | Braking required |
| Switchback | 25m | Expert | Turning + climbing |
| Complex | Variable | Expert | Multi-turn combo |

### Define a Turn Zone
```csharp
var zones = new TechnicalTurnDefinitions.TechnicalTurnZone[] {
    new() {
        StartFrac = 0.15f,
        EndFrac = 0.25f,
        Type = TechnicalTurnDefinitions.TurnType.Chicane,
        Difficulty = TechnicalTurnDefinitions.Difficulty.Advanced,
        RadiusM = 40f,
        ElevationChangeM = 0f,
        ReferenceSpeedMs = 22f,
        Label = "Entrance Chicane",
        BankingDeg = 0f,
    }
};
```

### Calculate Speed for Turn
```csharp
// What speed for a 40m radius turn?
float maxSpeed = TechnicalTurnDefinitions.MaxSafeSpeed(40f);
// Result: ~20 m/s (72 km/h)
```

### Validate Turn Zone
```csharp
if (TechnicalTurnDefinitions.Specs.ValidateTurn(zone, out string error))
    Debug.Log("✓ Valid");
else
    Debug.LogWarning("✗ " + error);
```

---

## TRACK STRUCTURE TEMPLATE

Build each track with this flow:

```
[WarmUp 0-15%]
├─ Long straight
└─ Gentle turn (>100m radius)
     ↓
[Build 15-50%]
├─ Standard turns (60-80m)
├─ Introduction to elevation
└─ Banking starts
     ↓
[Peak 50-80%]
├─ Technical turn (chicane/hairpin)
├─ Elevation + banking combined
└─ Demands perfect line
     ↓
[CoolDown 80-100%]
├─ Long straight (speed)
└─ Wide, easy turn back to start
```

---

## STEP-BY-STEP EXAMPLE

### Create Mountain Pass Track

**Step 1**: Define 3D polyline
```csharp
Vector3[] mountain = new Vector3[] {
    new Vector3(0, 0, 0),           // Start
    new Vector3(150, 15, 0),        // Climb to first chicane
    new Vector3(300, 35, 0),        // Continue climbing
    new Vector3(450, 50, 0),        // Peak
    new Vector3(600, 30, -100),     // Descend
    new Vector3(750, 15, -200),     // Continue descent
    new Vector3(900, 5, -300),      // Back to start area
};
```

**Step 2**: Define banking zones
```csharp
var banking = new[] {
    // First sweeper at peak
    (startFrac: 0.30f, endFrac: 0.40f, maxBankDeg: 18f, widthBoost: 0.12f),
    // Second turn descending
    (startFrac: 0.55f, endFrac: 0.65f, maxBankDeg: 15f, widthBoost: 0.10f),
};
```

**Step 3**: Define technical zones
```csharp
var technical = new TechnicalTurnDefinitions.TechnicalTurnZone[] {
    new() {
        StartFrac = 0.15f, EndFrac = 0.25f,
        Type = TechnicalTurnDefinitions.TurnType.Chicane,
        Difficulty = TechnicalTurnDefinitions.Difficulty.Advanced,
        RadiusM = 40f, ElevationChangeM = 20f,
        Label = "Climbing Chicane"
    },
    new() {
        StartFrac = 0.50f, EndFrac = 0.60f,
        Type = TechnicalTurnDefinitions.TurnType.Switchback,
        Difficulty = TechnicalTurnDefinitions.Difficulty.Expert,
        RadiusM = 25f, ElevationChangeM = -20f,
        Label = "Descent Switchback"
    },
};
```

**Step 4**: Build
```csharp
DrivingTestTrackBuilder.BuildFromPolyline(
    mountain,
    label: "Mountain Pass",
    runoffZones: null,
    bankedZones: banking,
    allow3D: true
);
```

**Step 5**: Check console
- If no warnings: ✓ Track is valid
- If slope warnings: Reduce elevation or spread it over more distance

---

## COMMON PROBLEMS & FIXES

| Problem | Cause | Fix |
|---------|-------|-----|
| "Car floating on hills" | Slope > 25° | Reduce elevation change per segment |
| "Banking feels weird" | Angle too high | Reduce bank angle to 12-18° |
| "Technical turn too easy" | Radius too large | Check vs table above |
| "Validation: slope violation" | Steep segment | Spread climb over longer distance |
| "Can't close loop" | First ≠ Last point | Make polyline truly closed |

---

## CONSTANTS YOU'LL NEED

```csharp
// Slopes
const float MaxAllowedSlopeDeg = 25f;  // Maximum drivable

// Radii
const float ChicaneRadiusM = 40f;      // Typical
const float HairpinRadiusM = 25f;      // Tight
const float SweepingTurnRadiusM = 90f; // Fast

// Elevation
const float MinElevationRangeM = 40f;  // Interesting
const float MaxElevationRangeM = 100f; // Ambitious
```

---

## API QUICK REFERENCE

### FlatLoopTrackMesh
```csharp
// Build track with elevation support
Point[] points = FlatLoopTrackMesh.BuildPoints(
    polyline, subdivisionsPerEdge: 8, allow3D: true
);
```

### ElevationTerrainSystem
```csharp
// Validate elevation profile
var (valid, report) = ElevationTerrainSystem.ValidateElevation(points);

// Get elevation stats
var (minY, maxY, rangeM) = ElevationTerrainSystem.GetElevationRange(points);
```

### TechnicalTurnDefinitions
```csharp
// Calculate max speed for radius
float maxSpeed = TechnicalTurnDefinitions.MaxSafeSpeed(radiusM);

// Check if slope is drivable
bool ok = TechnicalTurnDefinitions.IsSlopeDrivableDeg(slopeDeg);

// Validate turn zone
bool ok = TechnicalTurnDefinitions.Specs.ValidateTurn(zone, out error);
```

---

## FULL DOCUMENTATION

Detailed guide: **`docs/ELEVATION-BANKING-TECHNICAL-TURNS-GUIDE.md`**
- Complete explanations
- Physics details
- Advanced techniques
- Troubleshooting
- Examples for all 4 tracks

---

*Quick Reference v1.0 — 2026-07-13*
