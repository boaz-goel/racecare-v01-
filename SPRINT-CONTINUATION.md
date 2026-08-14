# RaceQuest Sprint Continuation — APK-006 Feedback & Remaining Fixes

**Status:** In Progress  
**Build:** APK-006 (5 fixes attempted)  
**Date:** 2026-07-12  
**Tester Feedback:** Boaz

---

## Test Results Summary

| Issue | Status | Notes |
|-------|--------|-------|
| 1.2 - LAN RACE menu | ✅ FIXED | Opens on first press now |
| 3 - Vehicle recovery (RESET button) | ⚠️ PARTIALLY FIXED | Button added but **position is bad** — overlaps other buttons |
| 4 - Button layout / DRIFT overlap | ✅ FIXED | DRIFT moved out of steering zone |
| 5 - Steering wheel responsiveness | ❌ NOT FIXED | Wheel position still hasn't changed |
| 1.1 - Multiplayer jitter | ✅ FIXED | (Needs 2-phone test to confirm) |

---

## Critical Rule Reminder
### "DO NOT PUT BUTTON ON BUTTON"
- Each button must have its own safe space
- No overlapping hitboxes
- No visual overlap on screen

---

## Remaining Fixes Required

### FIX A: RESET Button — Relocate to Safe Position 🎯

**Current problem:**
- RESET button is positioned ON TOP of other buttons (violates rule)
- Can't tap it without accidentally triggering adjacent buttons
- Bad UX

**Required fix:**
1. Find where RESET button is currently positioned in HUD (likely `RaceHUD.cs` or similar)
2. Move it to a **safe, empty area** on screen where NO OTHER BUTTONS exist
3. Options for placement:
   - **Top-left corner** (away from steering buttons)
   - **Top-center** (above all other UI)
   - **Bottom-right corner** (opposite steering side)
   - **Floating above the track** (overlays the track view, not the control panel)
4. Make sure hitbox ≠ visual size overlap with any other button
5. Test: tap RESET → nothing else gets triggered

**Acceptance criteria:**
- ✅ RESET button has its own dedicated space
- ✅ No overlapping other buttons (visual or hitbox)
- ✅ Easy to tap during race without accident
- ✅ "OFF TRACK" warning visible and readable
- ✅ Tapping RESET works (car returns to track)

**Files to check:**
- `Assets/_Project/Scripts/UI/RaceHUD.cs` (button positioning)
- `Assets/_Project/Scenes/Prototype.unity` (HUD layout)
- Button anchoring/position values

---

### FIX B: Wheel Position — Still Not Fixed ⚙️

**Current problem:**
- Wheel hasn't been repositioned
- User says "wheel position hasn't fixed"
- Unclear what the desired position is

**Clarification needed:**
- Where should the wheel be positioned?
  - Left side of screen?
  - Right side?
  - Center?
  - Specific coordinates?
- Is it about:
  - **Visual position** on screen (X, Y)?
  - **Size** (too small, too big)?
  - **Opacity** (too transparent, too visible)?
  - **Rotation** (orientation)?
  - **Safe zone** (should it be in a different area)?

**For Claude Code:**
Don't touch wheel until Boaz clarifies exactly where/how it should be positioned.

**In the meantime, check:**
- Current wheel visual position in HUD
- Current wheel graphic size
- Current anchoring/offset

---

## List of ALL Issues (Original Spec) — Status Check

Going back to `COMPLETE-FIXES-SPEC.md`:

| # | Issue | Status | Notes |
|---|-------|--------|-------|
| 1.1 | Multiplayer camera jumping | ✅ FIXED | Interpolation rewritten (needs 2-phone test) |
| 1.2 | LAN RACE menu button dead | ✅ FIXED | Menu overlay removed, button works on first press |
| 3 | Vehicle recovery off-road | ⚠️ PARTIAL | RESET button added but **position is broken** (FIX A) |
| 4 | Steering button position & panel | ✅ FIXED | DRIFT moved, steering zone expanded |
| 5 | Steering wheel responsiveness | ❌ NOT FIXED | Micro-lift grace added, but **wheel position not adjusted** (FIX B) |

---

## Next Steps (Priority Order)

**IMMEDIATE:**
1. **FIX A:** Relocate RESET button to safe position (no overlaps)
   - Find safe spot on screen
   - Move button
   - Test tapping it works
   - Build APK-007

2. **FIX B:** Clarify wheel position requirement
   - Boaz describes where wheel should go
   - Claude Code moves it
   - Build APK-007 (or APK-008 if separate)

**THEN:**
- Rebuild APK with both fixes
- Boaz tests again
- Report results

---

## Claude Code Instructions

**Read this carefully:**

1. **FIX A is critical:** Find RESET button position code, move it to a safe empty area (don't overlap anything)
2. **FIX B requires clarification:** Don't touch wheel until Boaz says exactly where it should go
3. After fixing A (and B if clarified): recompile, build APK, install on phone
4. Boaz tests and reports back

---

## For Boaz: Wheel Position Clarification

Please answer:
- Where should the wheel graphic be on the screen? (describe or point to area)
- Any other wheel issues? (size, opacity, rotation?)
- Should wheel be in a **different place** than it is now?

---

**Status:** Waiting for:
1. RESET button relocation (Claude Code)
2. Wheel position clarification (Boaz)

**Then rebuild and retest.**
