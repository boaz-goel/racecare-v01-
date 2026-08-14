# Driving Feel Questionnaire — Version 2 (Physics Tuning)

> Goal: translate the experience you want into measurable parameters in `VehicleController`, `VehicleData`, `VehicleSuspensionVisual`.
> Answer honestly. Concrete examples from games/videos work better than vague words.
>
> **How to answer:**
> - Scale 1–10 (1 = minimum / 10 = maximum) — unless stated otherwise.
> - When possible — give a **game example** ("like X in game Y").
> - If unsure — write "not sure" and describe in free words.

---

## Part A — Anchor and identity (what are you trying to build?)

### A1. Central reference
**Which car / experience is closest to what you want?** (multiple OK)

- [ ] Strong off-road RC car (RC buggy)
- [ ] Rally car on asphalt (WRC)
- [ ] Classic arcade (Burnout / arcade Need for Speed)
- [ ] Light sim (Forza Horizon — but more arcade)
- [ ] Something else: _______________

**Open question:** Describe the perfect experience in one sentence:
> "When I drive, I want to feel like _______________"

### A2. Comparisons (required — most helpful for tuning)

| Game / video | What's **good** there (specific) | What's **bad** / don't want |
|---|---|---|
| 1. | | |
| 2. | | |
| 3. | | |

### A3. Arcade vs realism
Mark X on the scale (1 = simulator, 10 = pure arcade):

```
Realism [1]───[2]───[3]───[4]───[5]───[6]───[7]───[8]───[9]───[10] Arcade
                    ↑ mark X
```

**Does "real" physics (weight, bumps, body roll) matter visually even if it doesn't affect control?**
- [ ] Yes — want to see real roll/pitch
- [ ] Partial — subtle only, for readability
- [ ] No — only that driving feels right

---

## Part B — Input and response (the "remote control")

> Maps to: `_steerResponse`, `_throttleResponse`, `_steerAssist`, `_maxSteerAngle`

### B1. Steering — response speed
When you press A/D (or turn the wheel), how **immediate** should the nose respond?

| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|
| Heavy delay, like a truck | | | | | | | | | Instant like RC on a remote |

**Is a "dead zone" desired at steering center?** (small stick = almost no turn)
- [ ] No — every tiny movement turns
- [ ] A little — center only
- [ ] Yes — only above a threshold

### B2. Steering — precision
In a corner at medium speed, the nose should:
- [ ] Follow the wheel **exactly** (1:1, "perfect")
- [ ] Continue a bit after you release the wheel (inertia)
- [ ] Be a bit "loose" — needs correction with steering

**At high speed**, steering should:
| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|
| Same strength as slow | | | | | | | | | Much weaker / scaled down |

### B3. Throttle and acceleration
When pressing W, force should arrive:
| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|
| Slow — builds like a heavy engine | | | | | | | | | Instant — "snap" like RC |

**Acceleration from 0 to "comfortable speed"** — roughly how many seconds should it take?
- [ ] Instant (< 0.5 sec)
- [ ] 1–2 sec
- [ ] 2–4 sec — builds tension
- [ ] Not sure

### B4. Braking
Hard braking (S / negative throttle):
- [ ] Car stops **straight** with no tail swing
- [ ] Nose dives forward (brake dive) — want to see that
- [ ] Tail light — slight oversteer under braking
- [ ] Don't care

---

## Part C — Grip, slide, and surface (your central problem)

> Maps to: `SurfaceGripScale`, `_frontGrip`, `_rearGrip`, `gripAmount`, `driftGripMultiplier`

### C1. Asphalt (phase one — paved road)
On smooth straight road, at medium speed + throttle, the car should:

| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|
| Always slides, needs constant correction | | | | | | | | | Completely planted, almost never slides |

**When you enter a corner at reasonable speed without drift:**
- [ ] Car **holds line** — nose goes where you pointed
- [ ] Car **slides a bit** then catches — that's part of the fun
- [ ] Car **loses control** — feels broken (don't want)

### C2. Slide distance
When the car **does** lose grip (on purpose or by mistake), how far does it "travel sideways" before catching?

| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|
| Centimeters — catches immediately | | | | | | | | | Meters — long beautiful slide |

**What best describes what you want on asphalt?**
- [ ] Zero unintended slide — drift only when pressing Space
- [ ] Short controlled slide in sharp corners
- [ ] Medium slide — needs steering correction
- [ ] Long slide — fun to control

### C3. Front vs rear
When losing grip, what should happen?
- [ ] **Understeer** — nose doesn't turn enough (less dangerous)
- [ ] **Oversteer** — tail breaks loose (more dramatic, needs correction)
- [ ] **Balanced** — depends on speed and input
- [ ] Not sure — only that it's **predictable**

### C4. Drift (Space)
Drift should be:
- [ ] Only on intentional Space press — full grip otherwise
- [ ] Also happens with gas+steer without Space
- [ ] Nearly impossible — only for very skilled players

**While drifting**, how easy to hold a constant angle?
| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|
| Very hard, falls out of drift | | | | | | | | | Easy, stable, fun |

---

## Part D — Weight, body, and suspension

> Maps to: `_mass`, `_centerOfMassY`, `_wheelToBodyCoupling`, `_movementFreedom`, `_secondaryAmplitude`, suspension springs

### D1. Weight feel
The car should feel:
| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|
| Light like cardboard / floats | | | | | | | | | Heavy like a tank with a strong engine |

**When going over a bump / dropping off it**, the body should:
- [ ] Bounce a little and settle quickly
- [ ] Bounce clearly — visual fun
- [ ] Almost not move — very stable
- [ ] Light "wave" after the bounce (springy motion) — **this is what you asked for**

### D2. Body vs wheels
When accelerating / braking / turning:
- [ ] Body **leans clearly** (pitch/roll) — weight transfer visible
- [ ] Body **moves a little** — subtle
- [ ] Body **almost fixed** — only wheels work

**Lean intensity** (1 = almost invisible, 10 = dramatically exaggerated):
```
Pitch (nose up/down):  [1]─[2]─[3]─[4]─[5]─[6]─[7]─[8]─[9]─[10]
Roll (side lean):      [1]─[2]─[3]─[4]─[5]─[6]─[7]─[8]─[9]─[10]
Secondary wave:        [1]─[2]─[3]─[4]─[5]─[6]─[7]─[8]─[9]─[10]
```

### D3. In the air
When the car "flies" a bit (jump, track edge):
- [ ] Falls **fast** with weight — doesn't float
- [ ] Floats a bit — feels too light (don't want)
- [ ] Don't care

---

## Part E — Speed and pace feel

> Maps to: `maxSpeed`, `accelerationForce`, FOV, motion blur, `_downforce`

### E1. Speed feel
130 km/h in-game should feel:
- [ ] Slow — want it to feel **scary/fast**
- [ ] Fast but in control
- [ ] Enough

**Desired top speed** (feel, not exact number):
- [ ] ~100 km/h
- [ ] ~150 km/h
- [ ] ~200+ km/h
- [ ] "As fast as possible without losing control"

### E2. Downforce (pressure at speed)
At high speed the car should:
| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|
| Same grip as slow | | | | | | | | | Pressed into road, more stable |

---

## Part F — What does **not** work today (important!)

Answer honestly about the state **right now** in the project:

| Symptom | Happens? (yes/no/sometimes) | How bothersome? 1–10 | When exactly? |
|---|---|---|---|
| Slides too much in normal corner | | | |
| Doesn't feel heavy / floats | | | |
| Steering unresponsive / slow | | | |
| Steering exaggerated / too sharp | | | |
| Body doesn't move / no roll-pitch | | | |
| Body moves too much / dizzying | | | |
| Speed doesn't feel fast | | | |
| Uncomfortable to play more than 30 seconds | | | |

**3 most bothersome things right now (priority order):**
1. 
2. 
3. 

**3 things closest to what you want (already working):**
1. 
2. 
3. 

---

## Part G — Mental test scenarios

Imagine driving on a **smooth oval track (asphalt)**. Answer each scenario:

### G1. Straight + full throttle
What happens? What **should** happen?
> 

### G2. Medium corner at medium speed (no Space)
What happens? What **should** happen?
> 

### G3. Sharp corner at high speed
What happens? What **should** happen?
> 

### G4. Throttle + sharp steer together (no Space)
What happens? What **should** happen?
> 

### G5. Hard brake from speed
What happens? What **should** happen?
> 

### G6. Intentional drift (Space)
What happens? What **should** happen?
> 

---

## Part H — Tuning priorities (choose together)

Rate 1–5 (1 = most important to fix now):

| # | Goal | Rating 1–5 |
|---|---|---|
| 1 | Strong grip on asphalt (no unintended slide) | |
| 2 | Instant precise steering (RC) | |
| 3 | Weight feel / bumps / body wave | |
| 4 | Perceived high speed | |
| 5 | Drift as controlled skill | |
| 6 | Difference between tire types / surfaces (future) | |

---

## Part I — Parameter mapping (internal use — you don't have to fill)

> After you answer, I'll map responses to editor values. For example:

| Your answer | Parameters we'll adjust |
|---|---|
| High grip on asphalt | `SurfaceGripScale` ↑, `_frontGrip` ↑, `_rearGrip` ↑, `gripAmount` ↑ |
| Instant RC steering | `_steerResponse` ↑, `_steerAssist` ↑, `_maxSteerAngle` tuned |
| "Snap" throttle | `_throttleResponse` ↑, `accelerationForce` ↑ |
| Heavy weight | `_mass` ↑, `_throttleResponse` ↓ slightly |
| Body wave | `_secondaryAmplitude` ↑, `_wheelToBodyCoupling` ↑ |
| Less visual roll | `_movementFreedom` ↓, `_antiRoll` ↑ |
| Slide only in drift | `driftGripMultiplier` ↓, normal grip ↑ |

---

## Closing

**One sentence — if I succeeded tomorrow morning, I'd say:**
> "Driving feels like _______________ and I _______________"

Thank you. After you fill this out — send the answers (even partial) and I'll build a **precise preset** + tune parameter by parameter.
