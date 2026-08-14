# Build 008: Track v2 Professional Integration Guide

## Overview

Track v2 has been designed and built with the following specifications:

**LAYOUT & GEOMETRY**
- Total Length: ~3.5 km (2.5x current oval)
- 6 Distinct Sections with unique challenges
- Elevation Range: 0-50 meters vertical variation
- Banking: 10-22 degrees on curves (skill-demanding)
- Width: 11-13 meters (narrower on technical sections)

**SECTIONS**
1. **Start (Cyan)** - Inviting intro, flat, 0-30m elevation
2. **Climb (Gold)** - Ascending curve, warm colors, 30-50m elevation
3. **Loop (Purple)** - Banked turns, technical apex, 50m elevation
4. **S-Curves (Deep Blue)** - Technical precision required, 50-20m descent
5. **Rolling Technical** - Rolling terrain ±20m, skill testing
6. **Finish (Neon Green)** - Final straight, celebratory, 10-0m descent

**COLOR HARMONY BY SECTION**
- Section 1 (Start): Cyan (0, 1, 1) - Cool, calming, intro
- Section 2 (Climb): Gold (1, 0.8, 0) - Warm, building energy
- Section 3 (Loop): Purple (0.8, 0, 1) - Vibrant, adrenaline peak
- Section 4 (Technical): Deep Blue (0, 0.2, 1) - Cool, focused
- Section 5 (Rolling): Deep Blue (0, 0.2, 1) - Technical precision
- Section 6 (Finish): Neon Green (0, 1, 0.2) - Speed, victory

## Files Created

### Blender Assets
- `Assets/_Project/Models/Tracks/Track_v2_Professional.fbx`
  - Geometry: 280 vertices, 139 faces
  - Includes: Track surface with banking, vertex colors for sections
  - Scale: 1 unit = 1 meter

### Materials (Pre-configured)
- `Assets/_Project/Materials/Tracks/Track_v2_Section_1_Cyan.mat`
- `Assets/_Project/Materials/Tracks/Track_v2_Section_2_Gold.mat`
- `Assets/_Project/Materials/Tracks/Track_v2_Section_3_Purple.mat`
- `Assets/_Project/Materials/Tracks/Track_v2_Section_4_DeepBlue.mat`
- `Assets/_Project/Materials/Tracks/Track_v2_Section_5_NeonGreen.mat`

### Setup Script
- `Assets/_Project/Scripts/Editor/TrackV2Setup.cs`
  - Creates track hierarchy, checkpoints, bot path

## Integration Steps

### STEP 1: Import FBX into Prototype Scene
1. Open `Assets/_Project/Scenes/Prototype.unity`
2. Drag `Track_v2_Professional.fbx` into scene hierarchy
3. Set position to (0, 0, 0)
4. Scale: (1, 1, 1)

### STEP 2: Configure Track Mesh
1. Select the imported Track_Surface mesh
2. Add MeshCollider component (for drivability)
3. Set Convex = OFF (for accurate track surface collision)
4. Enable "Use Mesh" physics

### STEP 3: Apply Materials
Unity will auto-detect vertex colors in the FBX and assign sections.
1. For each section of track:
   - Select face range matching color
   - Assign corresponding material
   - Or: Use "Match Vertex Color" workflow if available

### STEP 4: Setup Checkpoints
Run the editor script to create checkpoint structure:
```
Tools → Racing Project → Track v2 Setup (Professional Edition)
```

This creates:
- 5 checkpoint triggers at key locations
- Bot waypoint path (14 points)
- Hierarchical organization

### STEP 5: Configure Bot AI
Edit `Assets/_Project/Scripts/Track/ModularTrackAssembler.cs` or bot controller:
- Set waypoint array to use bot path from Track v2
- Configure speed profiles per section:
  - Straight sections: Max speed (280+ km/h)
  - Banking curves: 200-240 km/h (smooth)
  - Loop: 180-220 km/h (precision)
  - Technical: 150-180 km/h (careful)

### STEP 6: Lighting & Environment
Configure per-section lighting:

**Section 1 (Start) - Cyan Theme**
- Skybox: Light blue, clear sky
- Main Light: Bright, welcoming (70% intensity)
- Ambient: Cyan-tinted (0, 0.8, 1)

**Section 2 (Climb) - Gold Theme**
- Skybox: Warm amber horizon
- Main Light: Warm golden (80% intensity)
- Ambient: Gold-tinted (1, 0.7, 0.3)

**Section 3 (Loop) - Purple Theme**
- Skybox: Deep purple twilight
- Main Light: Intense directional (90% intensity)
- Ambient: Purple-tinted (0.6, 0.2, 0.8)
- Add: Optional glow/post-process for drama

**Section 4 (Technical) - Deep Blue Theme**
- Skybox: Deep blue, focused
- Main Light: Moderate (60% intensity)
- Ambient: Deep blue-tinted (0, 0.3, 0.8)

**Section 5 (Rolling) - Technical**
- Same as Section 4

**Section 6 (Finish) - Neon Green Theme**
- Skybox: Bright golden sunrise
- Main Light: Very bright (100% intensity)
- Ambient: Bright (0.8, 1, 0.6)
- Add: Optional particle effects (confetti, energy)

### STEP 7: Validate Track
Run in Play mode and verify:
```
✓ Track surface drivable (no clipping)
✓ All 6 sections visually distinct
✓ Checkpoints triggering in sequence
✓ Bot completes lap smoothly
✓ Elevation changes felt (not jerky)
✓ Banking feels natural (not extreme)
✓ No physics issues or stuck spots
```

Success message: `[TRACK] PASS` in Console

### STEP 8: Performance Tuning (if needed)
If frame rate drops below 60fps:
1. Simplify mesh (reduce vertex count)
2. Disable post-processing on less powerful devices
3. Reduce particle effects density
4. Lower shadow quality

## Technical Specifications

### Elevation Profile
```
0m ├─ Start (flat)
   │
30m├─ Climb begins
   │ (Grade: +15% over 200m)
   │
50m├─ Peak / Loop section
   │ (Technical apex)
   │
20m├─ Technical section rolling
   │ (±20m variation)
   │
0m └─ Finish (flat return)
```

### Banking Specifications
| Section | Angle | Purpose |
|---------|-------|---------|
| Start | 0° | Neutral, safe |
| Climb | 10° | Gentle assist |
| Loop | 22° | Skill-demanding |
| S-Curves | 15° | Precision required |
| Technical | 8° | Rolling support |
| Finish | 0° | Flat sprint |

### Track Width
| Section | Width | Notes |
|---------|-------|-------|
| Start | 13m | Forgiving entry |
| Climb | 13m | Full width |
| Loop | 11m | Narrow, skill test |
| S-Curves | 12m | Technical |
| Technical | 13m | Varied |
| Finish | 13m | Full speed |

## Checkpoint Sequence
1. **Start**: Position (350, 300, 0) - Lap begins
2. **Peak**: Position (550, 380, 50) - Elevation crest
3. **Loop**: Position (650, 370, 50) - Technical section
4. **Technical**: Position (800, 400, 25) - Precision zone
5. **Finish**: Position (1250, 200, 5) - Lap end

Each checkpoint is a sphere trigger (30m radius) with tag "TrackCheckpoint"

## Bot AI Configuration

Bot path includes 14 waypoints covering optimal line through track:
- Smooth acceleration on straights
- Smooth deceleration on technical sections
- Respects banking (doesn't cut corners)
- Maintains control through loop
- Clean racing line

Path nodes (in sequence):
```
[0] Start line → [1] Acceleration → [2] Climb → [3] Peak approach
[4] Loop entry → [5] Loop apex → [6] Loop exit → [7-8] S-curve flow
[9-10] Technical rolling → [11-12] Final straight → [13] Finish
```

## Verification Checklist

Before shipping to device:

- [ ] Track mesh imports without errors
- [ ] All 6 sections visually distinct (color harmony confirmed)
- [ ] Elevation profile feels natural (no sudden jumps)
- [ ] Banking angles are smooth (not extreme)
- [ ] Player can complete lap without getting stuck
- [ ] Checkpoints trigger in correct sequence
- [ ] Bot AI completes lap smoothly (60fps maintained)
- [ ] Track passes validation: `[TRACK] PASS`
- [ ] Scene saved: `Ctrl+S`

## Performance Targets

- Frame Rate: 60fps maintained on target device
- Draw Calls: <200 at 60fps
- Memory: <50MB total for track assets
- Physics: Stable wheelcollider behavior

## Next Steps (Phase 1+)

Future enhancements:
- LED guide lights along complex sections
- Ambient sound design per section
- Dynamic weather effects
- Spectator cameras for replay
- Track unlock progression

---

**Status**: Track v2 Ready for Integration  
**Date**: Build 008 - July 12, 2026  
**Version**: Professional Edition (Blender/Unity)
