# Claude Code — APK-007 Build Instructions

**From:** Boaz  
**For:** APK-007 Build  
**Scope:** 2 Critical Fixes + Full HUD Review

---

## FIX 1: RESET Button — Move to Safe Position ✅

**Requirement:** Relocate RESET button so it doesn't overlap any other buttons (no button-on-button rule)

**Where to move:** Anywhere safe — top-left, top-center, or bottom-right (dealer's choice, make it look good)

**Action:**
1. Find `RaceHUD.cs` or wherever RESET button is positioned
2. Check current position (likely `rectTransform.anchoredPosition` or similar)
3. Move it to an empty area on screen
4. Verify hitbox doesn't overlap:
   - Steering buttons (left/right)
   - Accelerate/brake buttons
   - Camera/mode switch buttons
   - Any other HUD elements
5. Test: tap RESET → nothing else triggers, car recovers to track

**Files to check:**
- `Assets/_Project/Scripts/UI/RaceHUD.cs`
- `Assets/_Project/Scenes/Prototype.unity` (prefab layout)

---

## FIX 2: Wheel Position — Move to LEFT Side 🎯

**Requirement:** Reposition steering wheel graphic to the LEFT side of screen

**Current state:** Probably center or right

**Action:**
1. Find steering wheel code (likely `SteeringWheelUI.cs` or in `RaceHUD.cs`)
2. Change wheel position: move X-axis to left
3. Verify:
   - Wheel doesn't overlap RESET button (after FIX 1)
   - Wheel doesn't overlap steering buttons
   - Wheel is accessible and usable
4. Test: switch to WHEEL steering mode → wheel appears on left side, works smoothly

**Files to check:**
- `Assets/_Project/Scripts/UI/` (steering wheel script)
- `Assets/_Project/Scenes/Prototype.unity`

---

## BONUS: Full HUD Review 🔍

**While fixing the above, do a comprehensive review of the driving HUD:**

Check for ANY of these issues:
- ❌ Buttons overlapping (hitbox or visual)
- ❌ Buttons outside safe touch area (too close to screen edge where finger can't reach)
- ❌ Uneven spacing or asymmetric layout
- ❌ UI elements blocking important track view
- ❌ Text/warnings hard to read (too small, wrong color)
- ❌ Buttons too small to tap comfortably
- ❌ Any orphaned or unused UI elements cluttering the screen

**Fix anything you find.** Goal: clean, professional HUD with zero overlaps and maximum comfort.

---

## Build & Test Workflow

**After fixes:**
1. Recompile (wait for it)
2. Test in Editor (play scene, verify HUD layout)
3. Build APK-007 (menu 50)
4. Install on phone
5. Test:
   - RESET button taps cleanly (doesn't trigger other buttons)
   - Wheel appears on LEFT side
   - WHEEL steering mode works smoothly
   - No other UI issues visible

---

## DO NOT Touch

- ❌ Physics/driving feel
- ❌ Wheel rotation/spin
- ❌ Multiplayer code (already fixed)
- ❌ LAN RACE menu (already fixed)
- ❌ Any other systems outside the HUD/UI

---

**Status:** Ready to execute  
**Owner:** Claude Code  
**Tester:** Boaz (phone)
