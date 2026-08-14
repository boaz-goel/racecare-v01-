# Audio Inventory & Wiring Audit — 2026-08-03

Companion to [`VISUAL_INVENTORY_2026-08-03.md`](VISUAL_INVENTORY_2026-08-03.md).
Governed by `AUDIO_DIRECTION.md`.

**Headline: the game owns announcer voice-over, real engine recordings, tire screech,
nitro whoosh and crash impacts — and plays none of them.** Every race sound effect and
the entire engine sound are generated in code at runtime.

---

## 1. WHAT THE CODE ASKS FOR

Every `Resources.Load<AudioClip>` path in `Assets/_Project/Scripts` (17 total):

| Path requested | Exists? | Result |
|---|---|---|
| `Audio/Music/race_L0` … `race_L3` | ✅ | **Adaptive music works.** |
| `Audio/UI/ui_click` · `ui_confirm` · `ui_select` | ✅ (.ogg) | **Menu clicks work.** |
| `Audio/SFX/sfx_chirp_in` | ❌ | synthesized |
| `Audio/SFX/sfx_chirp_out` | ❌ | synthesized |
| `Audio/SFX/sfx_scrub_loop` | ❌ | synthesized |
| `Audio/SFX/sfx_boost` | ❌ | synthesized |
| `Audio/SFX/sfx_crash` | ❌ | synthesized |
| `Audio/SFX/sfx_near_miss` | ❌ | synthesized |
| `Audio/SFX/sfx_chime` | ❌ | synthesized |
| `Audio/SFX/sfx_fanfare` | ❌ | synthesized |
| `Audio/SFX/sfx_arp_1/2/3` | ❌ | synthesized |
| `Audio/Ambience/jungle_loop` | ❌ | silent |
| `Audio/Ambience/monkey_call` | ❌ | silent |

**`Assets/_Project/Resources/Audio/SFX/` does not exist.** Neither does `Ambience/`.
`Resources/Audio/Engine/` exists but is **empty** — a shell folder.

This is the log line seen in every session:
```
[SFX] using synthesized fallback
```
`RaceSfxController.cs:78` decides this by probing one clip (`sfx_chirp_in`); since the
whole folder is absent, all ten fall back at once.

**Engine sound never even tries.** `EngineLoopAudio.cs` contains no `Resources.Load` at
all — every layer is built with `AudioClip.Create` (lines 166, 190, 217, 236: engine
layers, wind loop, exhaust burble, shift blip). The engine is 100 % synthesis by design,
with no path for a recorded sample.

---

## 2. THE ORPHAN LIBRARY

`Assets/Audio/` — **30 `.wav` files, untracked in git (`?? Assets/Audio/`)**, in four
folders `Engine/ Music/ UI/ Voice/`:

**Announcer voice-over** — `Announcer_Get_Ready` · `Announcer_Go` · `Announcer_Finish_Line`
**Engine** — `Engine_Idle_Loop` · `Engine_High_RPM` · `Engine_Acceleration_Turbo`
**Race SFX** — `Tire_Screech_Drift` · `Nitro_Boost_Whoosh` · `Crash_Impact_Hard`
**Music** — `Menu_Theme_Neon_Arcade` · `Race_Track_Intensity` · `Victory_Theme_Celebration`
· `Defeat_Music_Slow` · `City_Ambient_Loop`
**UI** — `UI_Button_Click` · `UI_Menu_Select` · `UI_Notification_Ding` · `UI_Error_Buzz`

**Why none of it plays — two independent reasons, both fatal:**

1. **`Assets/Audio/` is not under a `Resources/` folder.** `Resources.Load` can only see
   paths beneath a folder literally named `Resources`. Nothing in this tree is reachable
   at runtime by the current loading code, no matter what it is named.
2. **The naming scheme doesn't match.** The code asks for `sfx_boost`; the library ships
   `Nitro_Boost_Whoosh`. Even moved into place, nothing would resolve without either
   renaming the files or changing every load path.

So the announcer is silent not because the VO wasn't made — it was made, it is on disk,
and it has never been connected.

---

## 3. THE PATTERN (this is the real finding)

Three independent systems, one identical failure:

| System | Real asset | What ships instead | Why nobody noticed |
|---|---|---|---|
| **Font** | `rq_font.ttf` (Titan One, OFL) | Unity default Arial | loader commented out at `RacingHudTheme.cs:126` |
| **Textures** | 7 patterns, barriers, billboards, decals, 9 player cards | procedural / nothing | generated, never referenced by any script |
| **Audio** | 30 wavs incl. announcer VO | code-synthesized tones | `??` fallback operator, plus wrong folder + wrong names |

The common cause is **graceful degradation with no alarm**. Each system falls back
politely, the game keeps running, and the gap never surfaces — the only trace is one
`Debug.Log` line nobody reads.

**Proposed rule (for `AUDIO_DIRECTION.md` and `ART_DIRECTION.md`):**

> A fallback must be **loud**. Any system that substitutes a procedural asset for a real
> one logs a `Debug.LogWarning` naming the missing path, and a build-time validation
> step fails the build if any expected asset is missing. Silent fallbacks are how a
> project ends up shipping placeholder content it already paid to replace.

---

## 4. WORK ITEMS

| # | Item | Effort | Status |
|---|---|---|---|
| AU1 | Canonical layout chosen: everything lives under `Assets/_Project/Resources/Audio/{SFX,Voice,Engine,Music,UI}` keeping the descriptive filenames; loaders try `sfx_*` first then the descriptive name, so either convention resolves. 18 unique clips moved; 12 duplicates deleted (`Assets/Audio/Engine/` was a dumping ground holding copies of everything). | S | **DONE** |
| AU2 | Announcer wired: `Get_Ready` at the first light and `Go` on release (`RaceCountdownHud`), `Finish_Line` at race end (`RaceSfxController`). GO plays through `AudioAssets.PlayDetached` because the countdown HUD destroys itself 1.1 s later and would have clipped the line. | S | **DONE** |
| AU3 | `EngineLoopAudio` was **deliberately disabled** — `enabled = false` behind the comment *"procedural sounds rejected, waiting for proper samples."* The samples existed. Now enabled, with the three recordings mapped across the five crossfade layers (idle→idle, accel→mid, high→top). It re-disables itself with a warning if the samples ever go missing, rather than reverting to the rejected synthesis. | M | **DONE** |
| AU4 | `Tire_Screech_Drift` → drift scrub loop · `Nitro_Boost_Whoosh` → boost · `Crash_Impact_Hard` → hard crash · `UI_Notification_Ding` → checkpoint chime. | S | **DONE** |
| AU5 | `AudioAssets.Load` warns per clip, naming the exact path expected. Replaced the old probe that checked ONE path and reported for all ten — which is how `[SFX] using synthesized fallback` stayed in the log for months meaning nothing. | S | **DONE** |
| AU6 | `Assets/Audio/` removed; the library now lives under `Resources/` and will be committed with the project. | XS | **DONE** |
| AU7 | Import settings: `AudioImportSettings.cs` (Tools → Racing Project → 61) — music Streaming/Vorbis q0.55, engine CompressedInMemory q0.7, SFX/voice DecompressOnLoad, mono except music. Needed because `Resources/` content is force-included and the raw WAVs were ~40 MB. **Run once in the editor.** | S | DONE (needs one editor run) |
| AU8 | Mix pass against `AUDIO_DIRECTION.md` limits now that real assets play. Recorded clips and synthesized tones have very different loudness — volumes are first-guess. | M | TODO |
| AU9 | Still synthesized, no recording exists: drift chirp in/out, near-miss, finish fanfare, wind, exhaust burble, shift blip. Ambience paths (`Audio/Ambience/jungle_loop`, `monkey_call`) resolve to nothing and are silent. | M | TODO |
