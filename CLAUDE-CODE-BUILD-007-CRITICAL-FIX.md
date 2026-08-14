# ⚡ BUILD 007 - CRITICAL FIX (Fable 5 Fast Lane)

## TASK: Fix wheels + cosmetic tweaks, compile Build 007

**Timeline:** ~7 minutes total

### FIX #1: Wheel Rotation (1 min)
**File:** `Assets/_Project/Scripts/Vehicle/VehicleWheelColliderSetup.cs`
**Line 136** — Change:
```csharp
visual.localRotation = Quaternion.Euler(90f, 45f, 0f);
```
**TO:**
```csharp
visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
```
**Why:** Remove 45° Y-axis rotation — wheels align flat, no tilt.

### COSMETIC #1: Particle Effects (2 min)
**File:** `Assets/_Project/Scripts/VFX/` - Add/enhance:
- **Drift particles**: Orange/white sparks on tire slides
- **Speed lines**: Subtle motion blur at high velocity
- **Impact dust**: Dust clouds on harsh landings
- **Engine exhaust**: Subtle heat shimmer behind vehicle

Quick approach: Modify existing `SpeedLinesOverlay.cs` + add simple particle emitters to vehicle

### COSMETIC #2: UI Color & Theme (1 min)
**File:** `Assets/_Project/Scripts/UI/RacingHudTheme.cs`
- Enhance accent colors (more vibrant orange/cyan)
- Sharpen text contrast (stronger shadows)
- Refine button glow (more prominent hover states)

### COSMETIC #3: Driver Animations (1 min)
**File:** `Assets/_Project/Scripts/Vehicle/DriverGestures.cs`
- Amplify head bob on bumps
- More expressive hand steering wheel grip
- Victory gesture on finish (if time permits)

### COSMETIC #4: Camera Post-Processing (1 min)
**File:** `Assets/_Project/Scenes/Prototype.unity` - Universal Render Pipeline:
- Bloom: Slight increase (vehicles/lights glow more)
- Color Grading: Warm tone during acceleration, cool during braking
- Vignette: Subtle darkening at screen edges (focus attention center)

### FIX #2: Verify HUD (quick scan)
**File:** `Assets/_Project/Scripts/UI/MobileTouchDriveHud.cs`
**Line 551** — Confirm RESET button at top-left:
```csharp
_resetRect = new Rect(pad, pad, col, h * 0.07f);
```
✓ Should already be correct (verified in CLAUDE.md context)

**Line 533-534** — Confirm steering wheel LEFT:
```csharp
float steerW = _wheelMode ? w * 0.20f : w * 0.28f;
_steerRect = new Rect(pad, h - pad - steerH, steerW, steerH);
```
✓ Already positioned LEFT (safe, no overlaps)

### COMPILE
```
Build → Android → Build APK
Target: Build 007
```

### VERIFY in Console
```
[TRACK] PASS
All wheel colliders aligned ✓
No HUD overlaps ✓
Ready to install on device
```

---

## OUTPUT
- ✅ Fixed VehicleWheelColliderSetup.cs
- ✅ Confirmed MobileTouchDriveHud.cs positions
- ✅ Build 007.apk ready
- ✅ Ready to deploy to phone

**Estimated time: 3-4 minutes**
