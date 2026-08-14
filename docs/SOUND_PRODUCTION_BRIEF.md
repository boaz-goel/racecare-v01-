# SOUND PRODUCTION BRIEF — ElevenLabs & Music

**Purpose:** one place that lists every sound the game needs, with the exact technical
spec and a ready-to-use generation prompt, so a production pass can be done in one sitting
and dropped straight into the project.

Governed by `AUDIO_DIRECTION.md` (mix, character, limits) and `STORY_WORLD.md` (announcer
voice & wording). Companion to [`AUDIO_INVENTORY_2026-08-03.md`](AUDIO_INVENTORY_2026-08-03.md)
(what's wired) and [`../CREDITS.md`](../CREDITS.md) (licensing).

---

## 0. HOW TO APPROACH THIS — read first

**Three tools, three jobs. Do not mix them up:**

| Need | Tool | Notes |
|---|---|---|
| **SFX** (screech, whoosh, impact, chime, UI) | **ElevenLabs → Sound Effects** | text prompt → effect, up to ~22 s. This is the bulk of the list below. |
| **Announcer voice** | **ElevenLabs → Text to Speech** | pick ONE voice, use it for every line. Wording comes from `STORY_WORLD.md`. |
| **Music** (menu, race, victory, defeat, ambient) | **NOT ElevenLabs.** Suno / Udio, or a royalty-free license (e.g. Epidemic, Artlist). | ⚠️ The local MusicGen in `LOCAL_AI_STACK.md` is **CC-BY-NC — cannot ship.** |

**The licence rule (launch blocker).** Whatever account and tier you generate under,
**record it in `CREDITS.md` the same day.** ElevenLabs free tier does **not** grant
commercial rights; a paid tier does. Right now the existing library has *unknown* terms —
do not repeat that. Every clip that enters the project gets a CREDITS row naming its
source and licence.

**The intake flow (per `LOCAL_AI_STACK.md`):**
1. Generate → save to `_AI_Intake/audio/` (outside `Assets/`).
2. Listen on the **phone speaker**, not headphones — it is the target device and it is
   unforgiving. Cut anything that reads as harsh, buzzy, or "alarm-like".
3. Rename to the **exact filename** in the tables below — the loader matches on name.
4. Move into `Assets/_Project/Resources/Audio/<folder>/`.
5. In Unity: **Tools → Racing Project → 61 · Fix Audio Import Settings** (compresses;
   mandatory — raw WAV under Resources bloats the APK).
6. Play a race. The console must be **clean of `[AUDIO]` warnings** — each warning names
   the exact path still missing.

**Format for every file:** WAV, 44.1 kHz, 16-bit. Mono for SFX/voice, stereo for music
(the importer forces mono where needed). Normalize to about **−3 dBFS peak**; the mix
does the balancing, so deliver at consistent loudness, not pre-attenuated.

---

## 1. SFX — ElevenLabs Sound Effects

Filenames use the descriptive convention (the loaders already accept both `sfx_*` and
these names). Status: ❌ = missing today, 🔶 = a real clip exists but may want replacing,
✅ = good.

### 1a. The four the game is asking for and NOT finding (do these first)

The console warns about exactly these every race:

| File → `Resources/Audio/SFX/` | Used for | Length | Prompt |
|---|---|---|---|
| `sfx_chirp_in.wav` | Tire chirp as a drift **begins** | 0.15 s | "short sharp tire chirp, single rubber scuff on tarmac, arcade racing game, dry and bright, no reverb" |
| `sfx_chirp_out.wav` | Tire chirp as a drift **ends / grips** | 0.12 s | "very short tire grip chirp, rubber catching tarmac, upward pitch, clean arcade SFX" |
| `sfx_near_miss.wav` | Passing a rival within ~2 m at speed | 0.4 s | "fast whoosh doppler pass, air rushing by, quick swish, subtle, arcade racing near-miss" |
| `sfx_fanfare.wav` | Race finish sting (under the announcer) | 1.5 s | "short triumphant electronic fanfare sting, neon synth brass stab, upbeat arcade victory, 1.5 seconds" |

### 1b. Replacements worth generating (a real clip exists but is generic / borrowed)

| File | Used for | Length | Prompt |
|---|---|---|---|
| `sfx_scrub_loop.wav` (loop) | Sustained drift scrub, pitch follows angle | 1.0 s seamless loop | "seamless looping tire skid, sustained rubber scrub on asphalt, steady, mid-pitch, arcade drift, loopable" |
| `sfx_boost.wav` | Nitro fired | 0.7 s | "nitro boost whoosh, turbo spool then punchy air blast, sci-fi energy surge, exciting, arcade" |
| `sfx_crash.wav` | Hard collision | 0.5 s | "cartoon car crash, metallic crunch with a comedic spring boing, not gory, arcade, punchy" |
| `sfx_chime.wav` | Checkpoint passed | 0.3 s | "bright two-note UI chime, positive confirmation, clean synth bell, quick" |
| `sfx_arp_1.wav` / `_2` / `_3` | Boost-tier charge, rising notes | 0.25 s each | "single rising synth arpeggio note, bright plucky lead, arcade power-up, note {1 of 3 / 2 of 3 / 3 of 3}" |

### 1c. Ambience the code loads but that is completely absent (silent today)

| File → `Resources/Audio/Ambience/` | Used for | Length | Prompt |
|---|---|---|---|
| `jungle_loop.wav` (loop) | Jungle/tropical track bed | 8–15 s loop | "seamless jungle ambience loop, distant birds and insects, warm tropical, low bed, no music" |
| `monkey_call.wav` | Occasional wildlife one-shot | 0.6 s | "single playful monkey call, cartoon jungle, short, bright" |

> Note: create the folder `Assets/_Project/Resources/Audio/Ambience/` — it does not exist.

---

## 2. ANNOUNCER — ElevenLabs Text to Speech

**Pick ONE voice and reuse it for every line** (family consistency is a mix rule in
`AUDIO_DIRECTION.md`). Character per `STORY_WORLD.md` — confirm the exact wording and the
announcer's name/persona there before generating; the lines below are the functional slots.

Files → `Resources/Audio/Voice/`. All short, punchy, high-energy esports-caster delivery,
dry (no reverb — the game adds space).

| File | Line (confirm vs STORY_WORLD) | Status |
|---|---|---|
| `Announcer_Get_Ready.wav` | "Get ready!" | 🔶 exists — regenerate if voice changes |
| `Announcer_Go.wav` | "Go!" | 🔶 exists |
| `Announcer_Finish_Line.wav` | "Finish!" / "You win!" | 🔶 exists |
| `Announcer_Final_Lap.wav` | "Final lap!" | ❌ new — wire to the FINAL LAP banner |
| `Announcer_Overtake.wav` | "Overtake!" / "Nice move!" | ❌ new |
| `Announcer_Podium.wav` | "Podium finish!" | ❌ new |
| `Announcer_Photo_Finish.wav` | "Photo finish!" | ❌ new |
| `Announcer_Countdown_3/2/1.wav` | "Three… two… one…" | ❌ optional — replaces the synth beeps |

Generate 2–3 takes of each and keep the best on the phone speaker. Keep every line under
~1.2 s so it never overruns the moment it marks.

---

## 3. MUSIC — NOT ElevenLabs

⚠️ Do **not** use the local MusicGen output in a shipping build — CC-BY-NC.

Sources that clear commercially: **Suno / Udio** (check the plan's commercial terms) or a
royalty-free licence (Epidemic Sound, Artlist, etc.). Whatever you pick, log it in
`CREDITS.md`.

Files → `Resources/Audio/Music/`. The adaptive race system layers `race_L0`–`L3`, so if
you regenerate race music it must be produced as **four stems that play together in sync**
(same tempo, same length, same key), not four separate songs.

| File | Role | Notes |
|---|---|---|
| `Menu_Theme_Neon_Arcade.wav` | Menu loop | 🔶 exists — judge on phone |
| `race_L0`–`race_L3.wav` | 4 adaptive race stems | 🔶 exist — must stay sync-locked if replaced |
| `Victory_Theme_Celebration.wav` | Win screen | 🔶 exists |
| `Defeat_Music_Slow.wav` | Loss screen | 🔶 exists |
| `City_Ambient_Loop.wav` | Track bed | 🔶 exists |
| `cue_menu / cue_podium / cue_results.wav` | Short stingers | 🔶 exist |

---

## 4. THE MIX PASS (after real assets are in)

Recorded clips and synthesized tones sit at very different loudness — the current
in-game volumes are first guesses. Once real assets play, do one pass against
`AUDIO_DIRECTION.md`'s limits. Known first targets:

- **Engine** (`EngineLoopAudio`): the five crossfade layers currently play three real
  samples; if it reads as a continuous whine/alarm, the culprit is layer *volume weights*
  and *pitch range*, not the samples. Either narrow the pitch range (`0.75→1.8` is wide)
  or gate the top layers to only wake above high RPM. A dedicated ElevenLabs engine loop
  per RPM band (idle / mid / high) would replace the crossfade guesswork entirely.
- **Announcer** ducks the music by a few dB while a line plays (sidechain feel).
- **UI** clicks sit low — confirmation, not percussion.

---

## 5. PRODUCTION CHECKLIST

- [ ] SFX §1a (the 4 warned clips) generated, named, imported — console goes quiet
- [ ] SFX §1b replacements
- [ ] Ambience §1c + create the `Ambience/` folder
- [ ] Announcer voice chosen; §2 lines generated in that one voice
- [ ] Music source chosen (commercial-clear) and logged in CREDITS.md
- [ ] Menu 61 run after every drop
- [ ] Mix pass §4 — especially the engine
- [ ] `CREDITS.md` §4 updated: every ❓ resolved to a named source + licence
