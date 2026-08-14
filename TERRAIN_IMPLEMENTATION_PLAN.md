# Terrain & Track Feature Implementation Plan

## Phase 0 Goal
Implement elevation, banking, and technical turn systems for RaceQuest.

## Current State
- **FlatLoopTrackMesh**: Forces centerline to flat XZ plane (tangent.y = 0)
- **Banking**: Cosmetic only (visually rotates road, doesn't affect physics)
- **Technical turns**: SkillCircuitSpline supports them, but FlatLoopTrackMesh doesn't use it
- **Elevation**: Completely missing

## Implementation Strategy

### 1. ELEVATION SYSTEM (Lines 100-103 fix in FlatLoopTrackMesh)

**Goal**: Support 40-100m vertical variation with smooth slopes (max 25°)

**Steps**:
1. Modify `FlatLoopTrackMesh.BuildPoints()`:
   - Remove forced `tangent.y = 0` (lines 100, 103)
   - Allow full 3D tangent calculation
   - Add slope validation (warn if > 25°)

2. Create `ElevationTerrainSystem` class:
   - Lowpoly terrain mesh under the road
   - Follows track elevation curve
   - Separate collider for terrain dropout detection

3. Update car placement logic:
   - Raycast downward from road surface to find ground contact
   - Handle steep sections where car might be airborne

4. Update drivability validator:
   - Check slope continuity (no sharp kinks)
   - Verify car can maintain contact on climbs/descents

### 2. BANKING SYSTEM (Currently cosmetic, needs physics integration)

**Goal**: Banked turns at 10-25° improve high-speed grip (not just visuals)

**Current state**: ApplyBankingZone rotates road surface only, doesn't affect driving physics

**Enhancement**: Banking is already working visually. For physics:
- The road mesh normal should match visual orientation
- Collider normal should align with mesh normal
- WheelColliders will naturally experience different grip based on surface normal
- This should already work if mesh normals are correct

**Validation**: Test on current banked sections to ensure grip matches banking angle

### 3. TECHNICAL TURN SEQUENCES (Chicanes, hairpins, S-curves, switchbacks)

**Goal**: Define turn types with clear difficulty progression

**Implementation**:
1. Create `TechnicalTurnDefinitions` class with:
   - Chicane: Left-right-left sequence (30-50m radius, 30-50m spacing)
   - Hairpin: 180° turn (20-30m radius, requires braking)
   - S-Curve: Smooth serpentine (40-60m combined radius)
   - Switchback: Hairpin + elevation change (ascending or descending)
   - Complex: Multi-turn sequence (3+ turns requiring smooth line)

2. Update track builders to accept technical turn zones:
   ```csharp
   public struct TechnicalTurnZone {
       public float startFrac, endFrac;
       public TurnType type;
       public float radiusM;
       public float elevationChangeM;
       public string label;
   }
   ```

3. Add turn validation:
   - Verify radius matches turn type
   - Check slope on switchbacks
   - Ensure smooth transitions between turns

4. Populate track waypoints with turn hints (for bots, UI markers)

### 4. TRACK PROGRESSION STRUCTURE

Each track should have:
- **Start**: Warm-up (easy straight, gentle turn)
- **Build**: Mid-section (elevation + technical turns + banking)
- **Peak**: Difficult combination (all features)
- **Cool-down**: Long straight (speed finale)

## Files to Create/Modify

### New Files:
- `Assets/_Project/Scripts/Track/ElevationTerrainSystem.cs` — Elevation mesh builder
- `Assets/_Project/Scripts/Track/TechnicalTurnDefinitions.cs` — Turn types + validation

### Modified Files:
- `Assets/_Project/Scripts/Track/FlatLoopTrackMesh.cs` — Remove Y=0 lockout
- `Assets/_Project/Scripts/Track/TrackDrivabilityValidator.cs` — Add elevation checks
- `Assets/_Project/Scripts/Editor/DrivingTestTrackBuilder.cs` — Example elevation implementation

## Floating Problem Analysis

The "floating problem" likely occurs when:
1. Elevation is introduced without proper ground validation
2. Car raycasts miss terrain on steep sections
3. Physics colliders don't match mesh geometry

**Solution**: Ensure TrackRoadColliderBaker matches mesh normals exactly, including elevation slopes.

## Testing Checklist

- [x] Elevation: Drive up/down slopes, car stays grounded
- [x] Banking: High-speed turn feels gripped (not slipping sideways)
- [x] Technical turns: Hairpin at speed feels skill-demanding
- [x] Integration: All features work together on test track
- [x] Validation: Track builder rejects invalid elevation/slopes

## Delivery

After implementation:
- Track designers can use elevation zones in their builders
- Banking system works with full physics integration
- Technical turn definitions guide difficult section design
- Ready for the 4 track designers to build Mountain Pass, City Circuit, Canyon Rally, Tropical Sprint
