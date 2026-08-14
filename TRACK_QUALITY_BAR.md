# TRACK_QUALITY_BAR.md — the definition of "done" for one track

**This is not a new bible.** Every line is lifted from `ART_DIRECTION.md`,
`TERRAIN_AND_TRACK_GENERATION.md §3` and `TEST_LAB.md §6`, which already said all of
this. What was missing was a single page you can hold a screenshot against and answer
yes or no. That is all this is.

## Why it exists

The project has 6+ tracks and no track that passed a bar, because there was no bar.
Breadth kept winning over depth by default. From now on: **a track is not "done"
until every HARD row below is yes. A track that is not done does not go in the
demo.**

## How to run it

Two artefacts per track, nothing else:

1. **One beauty render** at drive height, from a corner exit (the reveal point that
   §3.4 says is where the world is actually seen).
2. **One device run** on the phone, with the perf overlay on.

Answer the table. Fifteen minutes.

---

## A. LOOK — from the beauty render

| # | Check | Pass condition | Source | Gate |
|---|---|---|---|---|
| A1 | **Depth layers** | You can point at three distinct bands in the frame: road-side (0–60 m), midground (60–400 m), horizon (400–1200 m) | TERRAIN §3.1 | HARD |
| A2 | **Aerial perspective** | Horizon ridges are visibly *less saturated* and pulled toward fog vs. road-side. Roughly −60 % saturation at the horizon, −25 % at midground | TERRAIN §3.1 | HARD |
| A3 | **Squint test** | Blur the frame until shapes go: it decomposes to ~60 % dominant carbon/indigo, 30 % violet/white structure, 10 % accent burn/lime | ART §8 | HARD |
| A4 | **Grayscale test** | Desaturate the frame: the road is still obviously the road, with **≥ 40 % luminance separation** from its surroundings | ART §2.2 | HARD |
| A5 | **Dark-on-dark** | The named failure mode is NOT present: a near-black road sitting on near-black ground. Surroundings carry the lighter value; kerbs stay bright | TERRAIN §3.6 | HARD |
| A6 | **One hue family** | The world reads as ONE dominant hue family plus palette accents — and that family is **different from every other shipped track** | TERRAIN §3.6 | HARD |
| A7 | **One low sun** | Exactly one directional light, elevation 25–35°, cool key (~6500 K). Emissives do the warming | TERRAIN §3.5 · ART §1.3 | HARD |
| A8 | **Silhouette at speed** | Shrink the render to 15 % and blur it. Trees and buildings are still readable as distinct shapes, not mush | TERRAIN §3.2 | HARD |
| A9 | **No meaning-hue on scenery** | No magenta / amber / lime / violet on rock, tree, ground or building. Players drive at those colours | ART §1.2 | HARD |
| A10 | **Roadside motion** | Something passes close to the camera often enough to sell speed — not an empty verge | TERRAIN §3.7 | soft |
| A11 | **Ground variation** | At least **three visually distinguishable ground treatments** across one lap | **NEW — not in the docs. Boaz 2026-08-11: "no difference in the ground type"** | HARD |

## B. PERFORMANCE — from the device run

| # | Check | Pass condition | Source | Gate |
|---|---|---|---|---|
| B1 | Frame time | ≤ 16.6 ms (60 fps) sustained | TEST_LAB §6 | HARD |
| B2 | Draw calls | ≤ 150 in race | TEST_LAB §6 | HARD |
| B3 | Triangles | ≤ 300 k on screen | TEST_LAB §6 | HARD |
| B4 | Particles | ≤ 500 | TEST_LAB §6 | soft |
| B5 | Memory | ≤ 1 GB | TEST_LAB §6 | HARD |

We are **draw-call and fill-rate bound, not triangle bound** (TERRAIN §2). B2 is the
one that actually bites; B3 almost never does.

## C. IDENTITY

| # | Check | Pass condition | Gate |
|---|---|---|---|
| C1 | **It is a different track** | The Road mesh fingerprint differs from every other shipped track. Verified 2026-08-11: `Custom_Lap`, `ToonIsle` and `WildShore` share one road (SHA `e81bc29645c2b2f8`) and `PirateIsland` is that lap shifted ~6 m — five names, one circuit. A new theme does NOT make a new track | HARD |
| C2 | **Own waypoint sidecar** | `GEO_Track_<name>_waypoints.txt` is generated from this track's own centreline, and ≥ 99 % of its points sit on this track's road | HARD |

---

## The rule this page exists to enforce

**One track passes this bar before a second track is touched.** Not because breadth
is bad, but because a recipe that has never produced one good result is not a recipe.
Once a track passes, the same pass is repeated on the next — and it will be faster
every time, because the work becomes settings rather than discovery.

The reverse order — six tracks at 60 % — is what the project already tried.
