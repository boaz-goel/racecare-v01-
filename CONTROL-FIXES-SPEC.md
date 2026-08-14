# RaceQuest Control & UI Fixes — Phase 0 Sprint

**Status:** Active  
**Priority:** Critical path before next deployment  
**Tester:** Boaz (phone testing)

---

## Issue 1: Steering Panel Asymmetry 🎮

**What's broken:**
- Left turn button is **smaller** than right turn button
- User's thumb misses the left button during gameplay
- Loses steering control due to UI miss-hit, not physics

**Symptoms:**
- Tap left to steer left → nothing happens (thumb hits blank space)
- Tap right to steer right → works fine
- Button sizes are unequal → asymmetric experience

**Root cause:**
- Left and right turn button sizes don't match
- Buttons are not centered/positioned equally
- Hitbox likely smaller on left side

**Required fix:**
1. Find the steering panel UI script/prefab (likely in `Assets/_Project/Scripts/UI/` or `Assets/_Project/Scenes/Prototype.unity`)
2. Make **both** left and right turn buttons the **exact same size**
3. Center them symmetrically on screen (equal distance from screen edges)
4. Make them **larger** overall so thumb can't miss them (test with your thumb — if your nail can fit between button edge and screen edge, it's too small)
5. Verify hitbox == visible button size (no oversized invisible zones)

**Acceptance criteria:**
- ✅ Left button == right button in width, height, and visual size
- ✅ Both buttons positioned at equal offsets from center
- ✅ Button area large enough that your thumb always hits it when aiming for steer
- ✅ In-game: steer left and right equally responsive
- ✅ No visual lag or asymmetry

**Files to check:**
- `Assets/_Project/Scripts/UI/*.cs` (steering HUD script)
- `Assets/_Project/Scenes/Prototype.unity` (UI layout)
- Prefabs in `Assets/_Project/Prefabs/` or similar

---

## Issue 2: Helicopter POV Visible in First-Person ✈️

**What's broken:**
- First-person camera shows **helicopter body/cabin** in frame
- Should show pure first-person perspective (just road ahead)
- Heli visuals are distracting and break immersion

**Symptoms:**
- Tap first-person camera mode
- See heli fuselage/body/cockpit in bottom of screen
- Expected: clean FPS view (hood at bottom, road ahead, sky)
- Actual: heli body blocking view

**Root cause:**
- Camera is parented to heli model or positioned inside heli bounds
- Heli mesh includes driver area (cockpit/cabin visuals)
- No culling to hide heli body when camera is in first-person mode

**Required fix:**
1. Find camera setup script (likely `Assets/_Project/Scripts/CameraRig/` or `RaceIntroCinematic.cs`)
2. Identify which heli/cockpit mesh is visible when first-person camera is active
3. **Option A (recommended):** Hide the heli body GameObject when first-person mode is active
   - `SetActive(false)` on heli body when FPS mode triggered
   - Re-enable when switching camera modes
4. **Option B:** Position camera outside/above heli bounds so body doesn't clip into view
5. **Option C:** Cull/layer-mask heli body so it doesn't render in FPS mode

**Acceptance criteria:**
- ✅ First-person camera shows **only road/track ahead** (no heli visible)
- ✅ Switch back to third-person → heli appears normally
- ✅ No flicker or visual pop when switching modes
- ✅ Camera position is natural (feels like sitting in driver seat looking forward)

**Files to check:**
- `Assets/_Project/Scripts/CameraRig/RaceIntroCinematic.cs`
- `Assets/_Project/Scripts/CameraRig/ChaseCameraPreset.cs` or similar
- Heli model hierarchy (find "Helicopter" GameObject)
- Layer/culling setup

---

## Issue 3: Control Responsiveness (General) 📱

**What's broken (if applicable):**
- Any other steering/acceleration/brake controls feel sluggish or unresponsive?
- Touch input latency?
- Swipe vs. button controls feel different?

**If this is an issue, describe:**
- How does left/right steering feel? (too sensitive? too slow? dead zone?)
- Acceleration pedal responsive? (tap-to-go or delayed?)
- Brake responsive? (immediate or laggy?)

**Note:** User says "drive feeling is good but control needs more fixes" — clarify what other control issues exist beyond steering asymmetry and heli POV.

---

## Build & Test Workflow

**For each fix:**
1. Make the code/UI change
2. Recompile (fast)
3. **Test in Editor** (play scene, verify visually)
4. **Build APK** (menu 50)
5. **Deploy to phone** (USB install)
6. **Test in-game:**
   - Steering panel: tap left/right repeatedly, confirm equal response
   - Helicopter POV: cycle cameras, confirm heli body gone in FPS
   - General feel: drive a lap, report any other issues

**After all fixes confirmed:**
- Commit with message: `fix: steering panel symmetry + remove heli POV from first-person`

---

## Priority Order

1. **Fix steering panel asymmetry** (CRITICAL — blocks control)
2. **Remove heli body from FPS** (HIGH — immersion/visibility)
3. **Any other control issues** (if applicable)

---

## Claude Code Instructions

**What to do:**
1. Read this spec
2. Open the steering panel UI script (find it in the file tree)
3. Fix button sizes to be identical
4. Find camera/heli setup
5. Hide heli body in first-person mode
6. Rebuild + test
7. Report back: ✅ fixed or ⚠️ needs clarification

**DO NOT:**
- ❌ Change physics/driving feel (user says it's good)
- ❌ Touch wheel rotation (acknowledged as "not mind about wheels anymore")
- ❌ Rebuild without testing first
- ❌ Add new features (scope: control fixes only)

---

**Last Updated:** 2026-07-12  
**Owner:** Boaz  
**Status:** Ready for Claude Code execution
