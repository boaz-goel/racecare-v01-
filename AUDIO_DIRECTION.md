# AUDIO_DIRECTION.md — Sound & Music Bible

**This file is law for everything the player hears: music, engine, SFX, announcer
delivery, and the mix. Audio's job here is the same as the juice stack's
(ART_DIRECTION §3): make speed feel faster, wins feel bigger, and one-more-run
irresistible — fun first, a little funny, and properly cinematic when it counts.**

> **For Claude Code:** Read before implementing any audio system, adding any
> sound, or generating any SFX/music. Every juice event in ART_DIRECTION §3.2
> has an audio half — no silent juice. Mix rules in §5 are hard limits.

---

## 1. PILLARS

1. **AUDIO IS SPEED.** Half the sensation of speed is sound (wind, engine pitch,
   objects whipping past). The sense-of-speed stack (ART_DIRECTION §3.4) is
   audio-visual — ship them together.
2. **FUN, WITH A WINK.** Bright, punchy, playful — matching PUNCHY·SUNNY·PLAYFUL.
   Comedy through sound design (a too-proud horn, a crowd "oooh" on a near-miss,
   a sad little spring "boing" on a soft crash), never through breaking the racing.
3. **MOVIE MOMENTS, EARNED.** Big cinematic music is reserved for the moments
   that deserve it — Sunday finals, season finales, first podium — so it lands.
4. **RESPECT THE PHONE.** Fully playable muted; no audio-gated information
   (everything audible is also visible). Small speakers, earbuds, and battery are
   the real targets.

---

## 2. MUSIC SYSTEM (adaptive — the "run to stay in the game" engine)

**Style ⚙:** high-energy hybrid — funky electronic base (120–140 BPM, driving
bass, bright brass/synth stabs; think heist-movie-meets-arcade) that can swell to
orchestral-hybrid for finals. Distinct melodic themes per world theme (Sunset /
Neon / Glacier) sharing one instrumental family so the game sounds like ONE game.

**Structure — both adaptive techniques, each where it's strong
([vertical vs horizontal](https://www.thegameaudioco.com/making-your-game-s-music-more-dynamic-vertical-layering-vs-horizontal-resequencing)):**

- **Horizontal resequencing between states:** menu groove → race track → results
  sting → garage groove. Transitions on musical bar boundaries, ≤2s.
- **Vertical layering inside the race** (intensity follows the player):

| Layer | On when | Content |
|---|---|---|
| L0 Base | always | drums + bass groove |
| L1 Drive | speed > 40% | rhythm guitar/arp, hats |
| L2 Push | speed > 75% or top-3 position | lead melody, brass stabs |
| L3 Hype | boost active or final-lap duel (within 1s of ghost) | full kit, risers, crowd |

  Layers fade in/out over 1 bar. **Final lap:** key change up a whole step +
  L3 unlocked — the cheapest adrenaline in music. **Last 10s of a close ghost
  duel:** drums double-time. This is the "stay in the game" mechanism: the music
  literally rewards driving well ([adaptive music in competitive games](https://www.gamedeveloper.com/audio/adaptive-music-in-competitive-games)).
- **Cinematic set pieces (pillar 3):** Sunday final gets an intro fanfare +
  orchestral-hybrid race arrangement; podium gets a 8s triumph cue; season
  champion gets the full 20s theme. These are horizontal one-offs, not layers.

**Sourcing ⚙:** AI music generation is acceptable for drafts and possibly finals
(license-checked for commercial use — log in CREDITS.md), but every track must be
edited to loop cleanly on bars and split into stems for the layer system. If AI
stems disappoint, buy loop packs and arrange. Composer pass = post-revenue upgrade.

---

## 3. THE ENGINE (the single most important sound in the game)

- **Build:** 3 loop layers (idle rumble / mid growl / high scream) crossfaded +
  pitch-shifted by normalized speed, + boost whine (rising synth+turbo) + rev
  overrun crackle on throttle-off ⚙. Stylized, not simulation — it should sound
  like a cartoon of a great engine: musical, characterful, never droning.
- **Pitch map:** idle 0.9× → top speed 1.6× pitch across the speed range, with a
  slight "cam step" bump at 60% (fake gear-shift moment + tiny SFX click) so
  acceleration has audible stages.
- **Wind layer:** filtered noise, volume+brightness scale with speed² — this is
  the audio half of the FOV/speed-lines stack, and it carries the speed feel in
  the top range.
- Doppler on passing objects/rival ghosts (subtle, one-shot whooshes at trackside
  markers — cheap and hugely effective for speed).

---

## 4. SFX LAW (the audio half of every juice event)

Every event in ART_DIRECTION §3.2 gets a sound; sounds are layered like the
visuals (impact + character + tail). House recipes ⚙:

| Event | Sound |
|---|---|
| Drift start / loop / exit | tire chirp → rolling scrub loop (pitch follows angle) → release chirp |
| Boost tier charged | rising 3-note arp (higher tier = higher final note) |
| Boost fired | thump + whoosh + engine whine jump |
| Hard crash | crunch + comedy tail (hubcap wobble, spring boing) — funny, never gory |
| Near-miss (<0.5m at speed) | whip-whoosh + tiny crowd "oooh" |
| Checkpoint | bright two-note chime (Signal Cyan in sound form) |
| Best-sector | soft "ping" + announcer only if final sector |
| Finish win / lose | fanfare burst / warm "so close" tone (never a sad trombone AT the player) |
| UI tap / confirm / back | dry tick / snappy pop / soft swish — 40ms, never musical |

Rules: all SFX from the same "family" (shared reverb, shared brightness — the
audio palette); pitch-randomize ±5% on repeating sounds; pooled AudioSources,
zero allocation mid-race (TEST_LAB §6); max 12 concurrent SFX voices, priority:
engine > player events > world > UI. Procedural/synthesized SFX in C# are welcome
(no external file dependency) when they fit the family.

**Announcer (voice rules in STORY_WORLD §3):** ducked music by −4dB while
speaking, in-race calls ≤6 words, cooldown 8s minimum — excitement is a spice.

---

## 5. MIX LAW (hard limits)

- Buses: Music / Engine+Wind / SFX / Announcer / UI — each user-adjustable,
  defaults 70/80/85/80/60%.
- Sidechain: engine ducks music slightly at full throttle (−2dB); announcer ducks
  music −4dB; crash moments duck everything but the crash for 0.3s (audio
  hit-stop — sells impact like the visual one).
- Loudness: target −16 LUFS integrated mobile mix; peaks limited −1dBFS; NO
  loudness war — quiet moments make fast moments fast.
- Phone-speaker pass: mix must read on a mono phone speaker (bass content
  doubled by an octave layer where needed); earbuds get the full stereo image
  (engine center, world panned, music wide).
- Everything works muted (pillar 4); music-off players still get engine+SFX
  (that mode must feel complete — test it).

---

## 6. FINAL CHECK

1. Every juice event audible, every sound in the family, no silent juice?
2. Speed sweep test: eyes closed, throttle 0→max — can you HEAR the speed curve?
3. Layer test: race a close ghost duel — does the music escalate and the final lap lift?
4. Comedy check: crash 5 times — still funny, never mocking, never gory?
5. Mute test / phone-speaker test / earbud test all pass?
6. Perf: zero mid-race allocations, ≤12 voices, audio CPU <2ms (TEST_LAB §6)?
7. All sourced audio license-logged in CREDITS.md?

**CLAUDE.md row:**
`| AUDIO_DIRECTION.md | Everything heard: adaptive music layers, engine sound, SFX recipes, announcer delivery, mix limits | any audio system, sound asset, music integration, or juice event implementation |`

---

*Sources: [Vertical layering vs horizontal resequencing (Game Audio Co)](https://www.thegameaudioco.com/making-your-game-s-music-more-dynamic-vertical-layering-vs-horizontal-resequencing) ·
[Adaptive music in competitive games (Game Developer)](https://www.gamedeveloper.com/audio/adaptive-music-in-competitive-games) ·
[Adaptive audio guide for designers (Game Developer)](https://www.gamedeveloper.com/audio/design-with-music-in-mind-a-guide-to-adaptive-audio-for-game-designers)*
