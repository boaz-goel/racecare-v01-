# RaceQuest Complete Fixes Spec — Phase 0 Sprint

**Status:** Active  
**Tester:** Boaz (Hebrew specs)  
**Date:** 2026-07-12

---

## 🔴 CRITICAL PATH ISSUES

### Issue 1.1: Multiplayer Camera Jumping / Server Instability 📡

**What's broken:**
- When two players are in same race, camera/view jumps/stutters
- Visual is jerky, not smooth
- Players CAN see each other on screen ✅
- Players CAN share driving together ✅
- But **viewing experience is broken** due to network jitter

**Root cause:**
- Likely unstable server sync or high latency
- Network packets arriving out of order or delayed
- Physics prediction mismatch between clients

**Symptoms:**
- Other player appears to teleport/jump instead of smooth movement
- Your car position is jittery
- Vehicles "snap" to positions

**Required fix:**
1. Check server sync interval (how often positions are sent)
   - If too fast → server overload → instability
   - If too slow → visible jumps between updates
2. Implement client-side prediction/interpolation
   - Smooth movement between network updates
   - Don't snap positions, lerp them
3. Add lag compensation
   - Show player movement smoothly even if network is 100-200ms delay
4. Consider reducing send frequency if server is unstable
   - Test: send positions every 100ms, 200ms, 500ms → find sweet spot

**Acceptance criteria:**
- ✅ Other player movement is **smooth** (no teleporting)
- ✅ No visible jitter or stuttering
- ✅ Can still see other player clearly
- ✅ Both players driving together looks natural

**Files to check:**
- `Assets/_Project/Scripts/Multiplayer/` or similar (network sync code)
- Server code (sync interval, send rate)
- Physics interpolation settings

---

### Issue 1.2: LAN RACE Menu Button — Broken UX 🎮

**What's broken:**
- Press LAN RACE button → nothing happens (most of the time)
- Press "Start Race" → THEN LAN RACE menu opens (backwards)
- For players joining: menu only works if **host opens it first**
- Confusing flow, hard to understand who's the host/joiner

**Current broken flow:**
```
Player 1: Press "LAN RACE" → nothing
Player 1: Press "Start Race" → LAN menu opens (should have opened earlier!)
Player 2: Sees menu only if Player 1 already opened it
Player 2: Can't find way to join if Player 1 hasn't opened menu
```

**Symptoms:**
- Button doesn't respond on first press
- Menu appears at wrong time in flow
- Confusion about who's host and how to invite/join

**Required fix:**

**Option A: Better UX Flow (Recommended)**
1. Rename/clarify buttons:
   - "Host Race" (clearly says YOU are hosting)
   - "Join Race" (clearly says YOU are joining)
2. Host presses "Host Race" → LAN menu opens immediately (shows waiting-for-players)
3. Guests see "Join Race" → shows list of available hosts to join
4. Auto-discovery: app detects other RaceQuest instances on network
   - Show list: "Boaz's Phone", "David's Phone", etc. (device names)
   - Tap to join

**Option B: Automatic Invite System**
1. Check installed apps on connected devices (if possible via network)
2. Show "Invite Players":
   - List of device names that have RaceQuest installed
   - Tap device name → send invite automatically
3. Receiver gets notification: "Boaz invited you to race"
4. Tap → join immediately

**Option C: Hybrid (Quick Fix)**
1. Keep LAN RACE button but fix the trigger:
   - Press LAN RACE → menu opens **immediately** (not after start race)
2. Once menu is open, show two options:
   - "I'm hosting" (wait for others)
   - "Join existing game" (auto-discover hosts)
3. Testing: confirm button responds on first press

**Acceptance criteria:**
- ✅ LAN RACE button responds **on first press** (not after start race)
- ✅ Host and joiner roles are **clear**
- ✅ Easy to find and join friends
- ✅ No confusing menu states
- ✅ Works without needing host to open menu first

**Files to check:**
- `Assets/_Project/Scripts/GameFlow/` (menu logic)
- `Assets/_Project/Scripts/Multiplayer/NetworkDiscovery.cs` or similar
- UI button handlers

**Recommendation:** Start with Option C (quick fix button response), then implement Option A (better UX) in next sprint.

---

### Issue 3: Vehicle Recovery (Off-Road / Wrong Way) 🏎️

**What's broken:**
- If car goes off track, it's **stuck** (can't get back)
- No way to reset position
- No "wrong way" warning or recovery

**Symptoms:**
- Crash off-road → stuck
- Have to restart race
- No rescue mechanism

**Required fix:**
1. Add "Reset Position" button in HUD
   - When pressed: teleport car back to **last valid track position**
   - Reset velocity to zero
   - Face forward direction (along track)
2. Add "Wrong Way" warning
   - Show HUD warning if car is off-track for >2 seconds
   - Yellow alert text: "WRONG WAY — Press Reset"
3. Auto-reset option (optional):
   - After 5 seconds off-track with no forward progress → auto-reset to track

**Acceptance criteria:**
- ✅ Button appears on HUD during race
- ✅ Pressing it recovers car to track
- ✅ Wrong way warning is visible
- ✅ Recovery is instant (no delay)
- ✅ Car faces forward after reset

**Files to check:**
- `Assets/_Project/Scripts/UI/RaceHUD.cs` or similar
- `Assets/_Project/Scripts/Track/TrackValidator.cs` or similar (detect off-track)
- Player spawn/checkpoint system

---

### Issue 4: Steering Button Position & Driving Panel Layout 📍

**What's broken:**
- Steering buttons are at wrong position
- Need to move them to better location
- Driving panel needs layout fix (too cramped?)
- Same asymmetry issue from earlier spec

**Required fix:**
1. Make steering buttons **symmetric** (left = right size)
   - Same as previous spec
2. **Move steering buttons inward** (away from screen edges)
   - Increase touchable area
   - Less risk of thumb missing button
3. **Reorganize driving panel:**
   - Clear layout for: steering (left/right), accelerate, brake
   - No overlapping buttons
   - Easy to reach without looking
4. **Test with thumb:** Can you hit every button eyes-closed?

**Acceptance criteria:**
- ✅ Buttons are symmetric (left = right)
- ✅ Buttons are larger and centered
- ✅ No overlapping or cramped layout
- ✅ Panel looks professional and balanced
- ✅ All buttons easily reachable with thumb

**Files to check:**
- `Assets/_Project/Scripts/UI/` (steering HUD script)
- `Assets/_Project/Scenes/Prototype.unity` (UI layout/prefabs)

---

### Issue 5: Steering Wheel Responsiveness (Steering Input Lag) 🎯

**What's broken:**
- Steering wheel graphic gets **stuck**
- Doesn't respond well to finger touch (laggy)
- Doesn't follow finger smoothly

**Symptoms:**
- Tap/swipe to steer → delay before wheel responds
- Wheel graphic doesn't follow finger position
- Feels "stuck" or sluggish

**Root causes (likely):**
- Touch input not being read fast enough (frame rate issue?)
- Steering input is delayed by input processing
- Steering value is quantized (jumps instead of smooth)
- Dead zone too large

**Required fix:**
1. **Check input polling:**
   - Ensure touch input is read every frame
   - Not buffered or delayed
2. **Verify steering curve:**
   - Should respond linearly to finger position
   - No dead zone (or very small: <0.05)
3. **Smooth steering application:**
   - Lerp steering value (don't snap)
   - Smooth from 0 → 1 over 100-150ms
4. **Check frame rate:**
   - Is game running at stable 60 FPS?
   - Low FPS → input feels sluggish
5. **Test response time:**
   - Measure: finger touch → wheel visual update (should be <50ms)

**Acceptance criteria:**
- ✅ Steering wheel follows finger **smoothly** (no lag)
- ✅ Immediate response (no delay)
- ✅ No stuttering or "stuck" feeling
- ✅ Works at all turn angles
- ✅ Feels natural and responsive

**Files to check:**
- `Assets/_Project/Scripts/UI/SteeringWheel.cs` or similar (steering input)
- `Assets/_Project/Scripts/Vehicle/VehicleController.cs` (steering apply)
- Input handling and touch detection

---

## Priority & Build Order

**Critical (blocks play):**
1. Issue 1.2 - LAN RACE menu (can't connect)
2. Issue 3 - Vehicle recovery (can't recover from off-road)

**High (breaks immersion):**
3. Issue 5 - Steering responsiveness (can't control car smoothly)
4. Issue 1.1 - Multiplayer jitter (looks bad)

**Medium (UX improvements):**
5. Issue 4 - Button positioning (more comfortable)

---

## Build & Deploy Workflow

**For each fix:**
1. Read spec carefully
2. Find the relevant script/file
3. Make changes
4. Recompile (wait for it)
5. **Test in Editor** (play scene)
6. **Build APK** (menu 50)
7. **Install on phone** (USB)
8. **Test in-game** (describe what you see)
9. Report back: ✅ fixed or ⚠️ needs adjustment

**After all fixes confirmed:**
```
Commit: fix: multiplayer UX (LAN menu) + vehicle recovery + steering responsiveness + button layout
```

---

## Claude Code: How to Execute This

**Copy this entire document and paste into Claude Code, then:**

1. Start with Issue 1.2 (LAN RACE button fix)
2. Then Issue 3 (vehicle recovery)
3. Then Issue 5 (steering responsiveness)
4. Then Issue 4 (button layout)
5. Then Issue 1.1 (if time — complex)

**For each issue:**
- Read the spec above
- Search for the files mentioned
- Make the fix
- Test locally
- Ask Boaz to build & test on phone

**DO NOT:**
- ❌ Change physics/driving feel
- ❌ Touch wheel rotation
- ❌ Add new features
- ❌ Rebuild without testing first

---

**Status:** Ready for Claude Code  
**Owner:** Boaz  
**Test Device:** Phone (Android)
