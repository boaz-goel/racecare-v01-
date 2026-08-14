# Track v2 Professional Integration Guide - Build 009

## Overview
This guide walks through importing Track_v2_Professional into Prototype.unity and preparing for Build 009.apk deployment.

**STATUS**: All track files are ready. Enhanced setup script available.

## Files Ready
- Track mesh: `Assets/_Project/Models/Tracks/Track_v2_Professional.fbx` ✓
- Materials (5 sections): `Assets/_Project/Materials/Tracks/Track_v2_Section_*.mat` ✓
- Setup script (enhanced): `Assets/_Project/Scripts/Editor/TrackV2Setup.cs` ✓
- Integration guide: `BUILD-008-TRACK-V2-INTEGRATION.md` ✓

## Quick Start: 5-Minute Integration

### STEP 1: Open Prototype Scene
1. Open Unity
2. Navigate to `Assets/_Project/Scenes/Prototype.unity`
3. Load the scene
4. **IMPORTANT:** Before running setup, ensure you're NOT in Play Mode (exit if running)

### STEP 2: Run Enhanced Setup Script
This script automates everything: FBX import, MeshCollider, materials, checkpoints, bot paths.

1. Go to menu: **Tools → Racing Project → Track v2 Setup (Professional Edition)**
2. Wait for completion (~5-10 seconds)
3. Check Console for confirmation message:
   ```
   [TRACK v2] PASS - Professional track v2 successfully integrated!
   [TRACK v2] ✓ Track mesh imported and positioned at origin
   [TRACK v2] ✓ MeshCollider configured (non-convex)
   [TRACK v2] ✓ Materials applied to 5 sections
   [TRACK v2] ✓ 5 checkpoints created with Checkpoint component
   [TRACK v2] ✓ 14 bot waypoints created with TrackPathWaypoints
   [TRACK v2] ✓ Scene saved
   ```

### STEP 3: Verify in Hierarchy
After running the script, your Prototype scene hierarchy should have:
```
Prototype (scene)
├── Track_v2_Professional (imported FBX)
│   ├── Track surface mesh (with MeshCollider)
│   ├── Checkpoints (folder)
│   │   ├── Checkpoint_0_Start
│   │   ├── Checkpoint_1_Peak
│   │   ├── Checkpoint_2_Loop
│   │   ├── Checkpoint_3_Technical
│   │   └── Checkpoint_4_Finish
│   └── BotPath (folder)
│       ├── BotWaypoint_0 through BotWaypoint_13
│       └── (BotPath has TrackPathWaypoints component)
├── [Other scene elements: Player, Cameras, Lights, Environment]
```

### STEP 4: Play Mode Verification
1. Save scene: **Ctrl+S**
2. Press **Play**
3. Verify the following in a quick lap:

**Visuals:**
- Track mesh visible with all 5 color sections
- Cyan (Start) → Gold (Climb) → Purple (Loop) → DeepBlue (Technical) → NeonGreen (Finish)
- Elevation changes smooth and natural
- Banking angles feel right (not extreme)

**Physics & Drivability:**
- Car spawns on track surface (not below/above)
- Can drive smoothly around track without clipping
- No stuck spots or physics anomalies
- Elevation/banking transitions feel fluid

**Checkpoints:**
- Drive through each checkpoint area
- Lap counter should increment when crossing checkpoints in order
- Console should show checkpoint triggers

**Bots:**
- Bot cars spawn on track
- Bots follow the waypoint path
- Bots maintain reasonable speed
- No bot clipping through track

**Performance:**
- Frame rate stays at 60fps
- No stuttering or major frame drops

4. If all pass, press **Stop** to exit Play Mode

### STEP 5: Build & Deploy

#### Android Build
1. **File → Build Settings**
2. Ensure **Scenes/Prototype.unity** is in the build list (index 0 or listed)
3. Set **Build** name to: `Build_009.apk`
4. Click **Build**
5. Save to: `C:\Users\Boaz\cars project\Builds/Build_009.apk`

#### Deploy to Phone
1. Connect Android phone via USB
2. Enable **Developer Mode** on phone
3. In PowerShell, run:
   ```powershell
   adb install -r "C:\Users\Boaz\cars project\Builds\Build_009.apk"
   ```
4. App should appear on phone home screen as "RaceQuest"

#### Test on Phone
1. Launch **RaceQuest** app
2. Tap **Quick Play** or **Prototype Track**
3. Complete 1 full lap, verify:
   - All 5 color sections visible
   - No crashes or freezes
   - Checkpoints working (lap counter incrementing)
   - Bots racing
   - Smooth gameplay at target frame rate

4. Take screenshots of each section for documentation

---

## Detailed Verification Checklist

### Scene Setup
- [ ] Prototype.unity loads without errors
- [ ] Track_v2_Professional is in hierarchy
- [ ] Track positioned at origin (0, 0, 0)
- [ ] Track scale is (1, 1, 1)
- [ ] MeshCollider present (Convex: OFF, Cook for Faster: ON)
- [ ] All 5 materials loaded (no magenta/missing material)
- [ ] Checkpoints folder with 5 checkpoints
- [ ] BotPath folder with 14 waypoints
- [ ] TrackPathWaypoints component on BotPath

### Visual Appearance
- [ ] Cyan section (Start) — light, cool colors
- [ ] Gold section (Climb) — warm, ascending feel
- [ ] Purple section (Loop) — vibrant, technical
- [ ] Deep Blue sections (Technical + Rolling) — focused colors
- [ ] Neon Green section (Finish) — bright, celebratory
- [ ] Banking visible on curves (not flat throughout)
- [ ] Elevation changes smooth (no sudden jumps)
- [ ] Track width consistent per section

### Checkpoint Testing
- [ ] Drive through Checkpoint 0 (Start) — lap increments
- [ ] Drive through Checkpoint 1 (Peak) at elevation
- [ ] Drive through Checkpoint 2 (Loop) technical section
- [ ] Drive through Checkpoint 3 (Technical) S-curve zone
- [ ] Drive through Checkpoint 4 (Finish) return straight
- [ ] Console shows trigger events (optional: filter for "Checkpoint")
- [ ] Checkpoints trigger in correct order only
- [ ] No duplicate triggers from nearby checkpoints

### Physics & Drivability
- [ ] Car grips track surface smoothly
- [ ] Elevation transitions don't cause clipping
- [ ] Banking angles help turn (not fight steering)
- [ ] No physics jitter or instability
- [ ] Car doesn't get stuck in corners
- [ ] Grass/runoff areas accessible and work correctly
- [ ] Collider has no gaps or overlaps

### Bot AI Testing
- [ ] Bots spawn on track
- [ ] Bots follow waypoint path consistently
- [ ] Bot line is smooth (no sudden jumps between waypoints)
- [ ] Bots maintain reasonable speed (~80-150 km/h typical)
- [ ] Bots respect track layout and banking
- [ ] Bots don't crash into barriers/walls
- [ ] Bots complete lap without getting stuck
- [ ] Multiple bots don't interfere with each other

### Performance
- [ ] Frame rate 60fps maintained (on target device)
- [ ] No frame rate drops below 50fps
- [ ] Memory usage reasonable (<100MB scene)
- [ ] No console errors/warnings (gameplay-related)
- [ ] Build size reasonable (~150-300MB apk)

### Build & Deployment
- [ ] Build_009.apk created successfully
- [ ] APK size is reasonable (100-400 MB typical)
- [ ] APK installs without errors
- [ ] App launches and reaches menu
- [ ] Prototype track selectable and playable
- [ ] 1 full lap completes without crash
- [ ] Checkpoints work on device
- [ ] Bots race on device
- [ ] Screenshot evidence: each color section visible

---

## Troubleshooting

### Issue: Track not visible after running setup
**Solution:**
1. Check hierarchy for Track_v2_Professional GameObject
2. Ensure it's not a child of another disabled object
3. Verify MeshFilter component exists with mesh assigned
4. Check that all materials loaded (not magenta)

### Issue: Car falls through track
**Solution:**
1. Select Track_v2_Professional
2. Check MeshCollider exists in Inspector
3. Verify **Convex** is OFF
4. Verify mesh is assigned to MeshCollider
5. Try rebuilding scene with setup script

### Issue: Checkpoints not triggering
**Solution:**
1. Verify checkpoints have SphereCollider with **isTrigger = ON**
2. Check they have Checkpoint component attached
3. Verify tag is "TrackCheckpoint"
4. Ensure checkpoints are positioned at expected coordinates:
   - Start: (350, 300, 0)
   - Peak: (550, 380, 50)
   - Loop: (650, 370, 50)
   - Technical: (800, 400, 25)
   - Finish: (1250, 200, 5)

### Issue: Bots not following path
**Solution:**
1. Verify BotPath has TrackPathWaypoints component
2. Check that 14 waypoints exist and are positioned correctly
3. Ensure bot controller is reading from TrackPathWaypoints
4. Review bot AI script for path-following logic

### Issue: Materials look wrong (magenta/pink)
**Solution:**
1. Verify material files exist: `Assets/_Project/Materials/Tracks/`
2. Check console for "Material not found" warnings
3. Manually drag materials onto track mesh if needed:
   - Section 1: Track_v2_Section_1_Cyan.mat
   - Section 2: Track_v2_Section_2_Gold.mat
   - Section 3: Track_v2_Section_3_Purple.mat
   - Section 4: Track_v2_Section_4_DeepBlue.mat
   - Section 5: Track_v2_Section_5_NeonGreen.mat

### Issue: Build fails or doesn't contain track
**Solution:**
1. Save Prototype.unity: **Ctrl+S**
2. Verify scene is in Build Settings
3. Rebuild project clean:
   - File → Build Settings
   - Clear and re-add Prototype.unity
   - Build

### Issue: Performance drops below 60fps
**Solution:**
1. Check quality settings (Graphics)
2. Reduce shadow quality/distance
3. Disable post-processing if needed
4. Check for excessive draw calls (200+)
5. Profile in Editor (Window → Analysis → Profiler)

---

## Next Steps (Post-Build 009)

### Phase 1 Enhancements
- LED guide lights along complex sections
- Ambient sound design per section
- Dynamic weather effects
- Spectator placement improvements

### Phase 2 Features
- Track unlock progression
- Time trial leaderboards
- Multiplayer race support
- Replay and spectator mode

---

## Reference Documents
- **Master game design**: `docs/MASTER-GAME-DESIGN.md`
- **Multiplayer specs**: `docs/MULTIPLAYER-EDGE-CASES.md`
- **Original integration guide**: `BUILD-008-TRACK-V2-INTEGRATION.md`
- **Checkpoint system**: `Assets/_Project/Scripts/Track/Checkpoint.cs`
- **Bot path system**: `Assets/_Project/Scripts/Track/TrackPathWaypoints.cs`

---

## Success Criteria - Build 009 Ready

Build 009.apk is ready to ship when:

1. ✓ Track_v2_Professional FBX imported at origin
2. ✓ All 5 material sections applied and visible
3. ✓ MeshCollider working (car drives smoothly)
4. ✓ 5 checkpoints triggering in correct sequence
5. ✓ Lap counter incrementing properly
6. ✓ Bot cars spawning and racing on track
7. ✓ 60fps performance maintained in Play Mode
8. ✓ Build 009.apk created and tested on device
9. ✓ 1 complete lap verified on phone
10. ✓ No crashes or critical issues

---

**Date**: July 13, 2026  
**Build**: 009  
**Status**: Ready for Integration  
**Estimated Time**: 10-15 minutes from start to phone test
