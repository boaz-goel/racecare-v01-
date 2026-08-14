# Driving Feel Questionnaire — Multiple Choice (MC)

> **Interactive version:** Open `docs/driving-feel-survey.html` in a browser → fill out → **Copy answers to chat**.  
> **Text version:** Answer one line per question, e.g. `B1: 9` or `C3: A`.

---

## A. Identity

| ID | Question | Answers |
|----|------|--------|
| **A1** | Vehicle type / reference | **A** RC buggy · **B** asphalt rally · **C** arcade · **D** sim-lite · **E** other |
| **A2** | Arcade←→realism | **1–10** (1=sim, 10=arcade) |
| **A3** | Body motion important? | **A** yes clearly · **B** subtle · **C** no |

## B. Steering

| ID | Question | Answers |
|----|------|--------|
| **B1** | Steering response speed | **1–10** (10=instant RC) |
| **B2** | Nose precision | **A** 1:1 · **B** slight inertia · **C** loose |
| **B3** | Steering at high speed | **1–10** (10=much weaker) |
| **B4** | Throttle response | **1–10** (10=instant snap) |

## C. Grip (asphalt)

| ID | Question | Answers |
|----|------|--------|
| **C1** | Grip in normal corner | **1–10** (10=planted) |
| **C2** | Slide distance | **1–10** (1=very short) |
| **C3** | Unintended slide | **A** never · **B** a little · **C** part of fun · **D** too much now |
| **C4** | When losing grip | **A** understeer · **B** oversteer · **C** balanced · **D** predictable only |
| **C5** | Drift (Space) | **A** Space only · **B** gas+steer too · **C** hard for skilled |

## D. Weight and body

| ID | Question | Answers |
|----|------|--------|
| **D1** | Weight feel | **1–10** (10=heavy) |
| **D2** | Roll in corners | **1–10** (10=dramatic) |
| **D3** | Body wave | **1–10** (10=a lot) |
| **D4** | In the air | **A** falls fast · **B** floats (bad) · **C** don't care |

## E. Speed

| ID | Question | Answers |
|----|------|--------|
| **E1** | 130 km/h feels | **A** slow · **B** good · **C** too fast |
| **E2** | Desired max | **A** ~100 · **B** ~150 · **C** ~200+ · **D** max while controllable |

## F. Current state (1=no, 10=very bothersome)

| ID | Question |
|----|------|
| **F1** | Slides too much |
| **F2** | Doesn't feel heavy |
| **F3** | Steering not good |
| **F4** | Fun to play (1=no, 10=yes) |

## G. Comparisons

| ID | Question | Answers |
|----|------|--------|
| **G1** | Closest game | **A** Forza · **B** Burnout · **C** Mario Kart · **D** Dirt · **E** RC · **F** other |
| **G2** | Free text | One sentence (optional) |

---

## Quick answer template (copy and paste)

```
A1: 
A2: 
A3: 
B1: 
B2: 
B3: 
B4: 
C1: 
C2: 
C3: 
C4: 
C5: 
D1: 
D2: 
D3: 
D4: 
E1: 
E2: 
F1: 
F2: 
F3: 
F4: 
G1: 
G2: 
```

## Parameter mapping (internal use)

| High answers in… | Tuning direction |
|------------------|-------------|
| C1, C2 low | ↑ `_frontGrip`, `_rearGrip`, `SurfaceGripScale`, `gripAmount` |
| B1, B4 high | ↑ `_steerResponse`, `_throttleResponse`, `_steerAssist` |
| D1, D2 high | ↑ `_mass`, suspension stiffness, angular damping |
| D3 high | ↑ body wave in `VehicleSuspensionVisual` |
| F1 high | priority #1 for grip fix |
