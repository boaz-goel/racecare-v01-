# RaceQuest — SOUND ASSET REQUEST (send to your audio generator)

**How to use:** each item has a paste-ready PROMPT for a generation tool
(Suno/Udio for music, ElevenLabs SFX / Stable Audio for effects). Save with the
EXACT filename, drop into the DROP PATH under
`Assets/_Project/Resources/Audio/`. Items marked ⚡LIVE have slots already wired
— they play the moment the file exists. 🔧 items I wire within one session.

## FORMAT RULES (apply to everything)

- **WAV, 44.1 kHz, 16-bit.** Stereo for music/ambience, mono is fine for SFX.
- **Loops must be SEAMLESS** — no fade-in/out at the edges, no reverb tail
  crossing the loop point. Ask the tool for "perfect seamless loop".
- One-shots: tight, < 1s unless stated; no silence padding at the start.
- Keep the whole set at consistent loudness (≈ -14 LUFS); we mix in-game.
- **NOTHING harsh or piercing.** Warm > sharp, thump > screech — always.
  (Hard lesson: synthesized whistles caused physical ear pain. Never again.)

## 1 · ENGINE & CAR (highest impact)

| File | Type | Prompt | Drop path | Wire |
|------|------|--------|-----------|------|
| `engine_loop.wav` | loop 3-6s | Small sporty engine idle-to-mid loop, warm bassy thrum, cartoonish but powerful, no whine. (Game pitches it 0.62→1.42 with RPM — record at steady mid-RPM.) | Audio/Engine | ⚡LIVE (replaces current) |
| `engine_high.wav` | loop 3-6s | Same engine at high RPM: fuller, angrier, still warm — no metallic screech. | Audio/Engine | 🔧 crossfade layer |
| `skid_loop.wav` | loop 2-4s | Tire skid on asphalt, soft rubbery squeal, LOW-passed and friendly, not shrill. | Audio/Car | 🔧 drift sound |
| `offroad_loop.wav` | loop 2-4s | Wheels on packed sand/gravel, soft rumble + granular patter. | Audio/Car | 🔧 off-road surface |
| `kerb_rumble.wav` | loop 1-2s | Fast rhythmic thudding of tires over rumble strips, deep and percussive. | Audio/Car | 🔧 kerb surface |
| `wall_hit.wav` | one-shot 0.4s | Chunky toy-car impact on concrete: deep thud + slight plastic clatter, zero glass. | Audio/Car | 🔧 barrier collision |
| `car_bump.wav` | one-shot 0.3s | Softer bonk for car-to-car contact, playful. | Audio/Car | 🔧 |
| `boost_whoosh.wav` | one-shot 1.2s | Deep airy whoosh with a warm rising tail — rocket surge without hiss. | Audio/Car | 🔧 boost press |
| `landing_thump.wav` | one-shot 0.35s | Suspension landing after a jump: double thump, springy. | Audio/Car | 🔧 jump landings |

## 2 · RACE FLOW & UI STINGS

| File | Type | Prompt | Drop path | Wire |
|------|------|--------|-----------|------|
| `flow_up.wav` | one-shot 0.6s | Bright warm chime going UP (two notes, marimba+glockenspiel), victorious but subtle. | Audio/UI | 🔧 FLOW milestone |
| `flow_lost.wav` | one-shot 0.5s | Soft descending two-note "womp", sympathetic not punishing. | Audio/UI | 🔧 FLOW reset |
| `checkpoint.wav` | one-shot 0.3s | Single clean warm ping. | Audio/UI | 🔧 |
| `final_lap.wav` | one-shot 1.5s | Short electric sting: rising drum fill + one bright brass hit. | Audio/UI | 🔧 FINAL LAP banner |
| `race_finish.wav` | one-shot 3s | Small victory fanfare, brass + crowd cheer swell, warm and cute. | Audio/UI | 🔧 results screen |
| `position_up.wav` | one-shot 0.4s | Quick cheeky ascending blip — you overtook someone. | Audio/UI | 🔧 |

## 3 · WORLD AMBIENCE (one bed per track + spot sounds)

| File | Type | Prompt | Drop path | Wire |
|------|------|--------|-----------|------|
| `jungle_loop.wav` | loop 20-40s | Tropical rainforest bed: distant birds, insects, light leaves — airy, NOT busy. | Audio/Ambience | ⚡LIVE |
| `monkey_call.wav` | one-shot 1-2s | Single distant playful monkey whoop, soft. | Audio/Ambience | ⚡LIVE |
| `sea_waves.wav` | loop 20-30s | Gentle beach waves, far away, soft foam. | Audio/Ambience | 🔧 Tropicana beach zone |
| `hades_bed.wav` | loop 20-40s | Deep cavern rumble + faint whispering choir far away + occasional low lava blorp. Ominous, THICK, not scary-harsh. | Audio/Ambience | 🔧 Hades |
| `lava_bubble.wav` | loop 8-15s | Thick slow lava bubbling, deep and gloopy. | Audio/Ambience | 🔧 near lake/rivers |
| `aphrodite_bed.wav` | loop 20-40s | Heavenly soft: airy pad, faint wind chimes, distant dove coos. Sweet, sleepy. | Audio/Ambience | 🔧 Aphrodite |
| `zeus_bed.wav` | loop 20-40s | Mountain storm bed: steady rain on stone + rolling distant thunder + high wind. | Audio/Ambience | 🔧 Zeus (under rain FX) |
| `thunder_1.wav` `thunder_2.wav` `thunder_3.wav` | one-shots 2-4s | Three different thunder cracks: one close/sharp-ish (still soft attack), two distant rolls. | Audio/Ambience | 🔧 synced to lightning flashes |
| `eruption_boom.wav` | one-shot 2s | Distant volcanic boom, very low, felt more than heard. | Audio/Ambience | 🔧 synced to eruptions |

## 4 · MUSIC (one theme per world — the identity layer)

All: seamless loop 60-120s, instrumental, no vocals (or wordless chants only).

| File | Prompt (paste into Suno/Udio) | Drop path | Wire |
|------|------------------------------|-----------|------|
| `music_menu.wav` | Warm tropical chillhop, 95 BPM, marimba + soft synth bass + shaker, sunny and inviting, instrumental, seamless loop. | Audio/Music | 🔧 menu + garage |
| `race.wav` | High-energy Brazilian baile-funk arcade racer, 128 BPM, punchy drums, brass stabs, cuíca accents, joyful adrenaline, instrumental, seamless loop. | Audio/Music | ⚡LIVE (Tropicana race) |
| `music_hades.wav` | Dark synthwave with taiko drums and low wordless male chant, 100 BPM, menacing groove but FUN (arcade underworld, not horror), instrumental loop. | Audio/Music | 🔧 Hades race |
| `music_aphrodite.wav` | Dreamy J-pop-flavored lofi with sparkly bells and warm bass, 105 BPM, floating pink-cloud feeling, instrumental loop. | Audio/Music | 🔧 Aphrodite race |
| `music_zeus.wav` | Epic orchestral-electronic hybrid, 135 BPM, staccato strings + big drums + electric arps, storm-race energy, instrumental loop. | Audio/Music | 🔧 Zeus race |
| `music_results.wav` | 30s celebratory samba-brass outro, confetti feeling, resolves cleanly. | Audio/Music | 🔧 results screen |

## 5 · MCP RECOMMENDATION (your question)

I checked the built-in connector registry — no pre-vetted audio MCP there, so
these are the real external options, in order of value for us:

1. **ElevenLabs MCP (official)** — text-to-SFX + voices straight from our chat.
   You create an ElevenLabs account + API key, then add to Claude Code:
   `claude mcp add elevenlabs -e ELEVENLABS_API_KEY=<key> -- uvx elevenlabs-mcp`.
   Then I can literally generate `wall_hit.wav` etc. myself, drop them into the
   slots, and iterate until they feel right — the same loop we have for code.
   **This is the one I'd pick first.** SFX quality is genuinely good; music is
   not its strength.
2. **Suno/Udio for music** — no usable MCP; paste section 4's prompts into
   their web UI (2 minutes per track, you pick the best take — your taste
   should choose the music anyway).
3. **After Effects MCP** — community projects exist but are fragile, and
   honestly our pipeline has no AE-shaped hole: motion/VFX we already cover
   with Blender MCP + Unity particles. I'd skip it — not worth the setup tax.

The wiring promise, as always: every 🔧 above becomes a real slot the session
its file arrives. Nothing waits more than one round.
