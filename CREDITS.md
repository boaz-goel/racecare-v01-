# CREDITS & ASSET LICENSES — Ignition / RaceQuest

Required by `CLAUDE.md` standing rule 5: *external/AI assets always restyled +
license-logged (CREDITS.md)*. Opened 2026-08-03 — this file did not exist before,
which is itself the finding: assets were entering the project faster than their
licenses were being recorded.

**This file must ship with the game.** Some licenses below (SIL OFL) legally require
their text to accompany any distribution. A build that omits them is non-compliant.

Status legend: ✅ cleared for commercial release · ⚠️ prototype only, must be
replaced or relicensed before launch · ❓ provenance unconfirmed — resolve before launch.

---

## 1. FONTS

| Asset | Source | License | Status |
|---|---|---|---|
| `rq_font.ttf` (Titan One) | Google Fonts | **SIL Open Font License 1.1** — full text at `Assets/_Project/Resources/UI/rq_font-LICENSE-OFL.txt` | ✅ |

**OFL obligations:** the license text must be distributed with the font. If the font is
ever renamed or modified, the OFL's Reserved Font Name clause applies — do not ship a
modified build of it under the original name.

> Note: the font is currently **not in use** — `RacingHudTheme.cs:126` has the loader
> commented out and the game renders in Unity's default Arial. See
> `ART_UPGRADE_PLAN.md` item A1.

---

## 2. 3D MODELS

| Asset | Source | License | Status |
|---|---|---|---|
| Kenney Car Kit — `Assets/_Project/Art/Models/Kenney/`, `Assets/_Project/Resources/Cars/` | Kenney.nl | **CC0 1.0** (public domain) — `Assets/_Project/Art/Models/KenneyCarKit-LICENSE.txt` | ✅ |
| `RQ_*.fbx` (~70 props, cars, terrain, crowd) | Generated in-house via the Blender/`bpy` pipeline (`LLM_3D_DIRECTOR.md`) | Original work — project-owned | ✅ |
| `GEO_Track_Custom_Lap.fbx` and track pieces | In-house AI/Blender track pipeline | Original work — project-owned | ✅ |

CC0 requires no attribution, but Kenney is credited here as a courtesy and because the
license file is retained in the project.

---

## 3. TEXTURES & SPRITES

| Asset | Source | License | Status |
|---|---|---|---|
| Kenney Particle Pack — `Assets/_Project/Resources/FX/` | Kenney.nl | **CC0 1.0** — `Assets/_Project/Resources/FX/KenneyParticles-LICENSE.txt` | ✅ |
| Liveries, patterns, theme textures, skybox, FX sprites, player cards | Generated locally with **ComfyUI + ZImage / z_image_turbo** (`LOCAL_AI_STACK.md`) | ZImage weights are **Apache-2.0** | ✅ |

Per `LOCAL_AI_STACK.md`, ZImage/z_image_turbo is Apache-2.0 licensed, which permits
commercial use. Outputs are project-owned.

---

## 4. AUDIO

| Asset | Source | License | Status |
|---|---|---|---|
| Announcer VO — `Announcer_Get_Ready / _Go / _Finish_Line` | ❓ believed **ElevenLabs** (per the comment *"Load ElevenLabs clips if present"*, `RaceSfxController.cs`) | Depends on the ElevenLabs plan the clips were generated under — free-tier output is **not** cleared for commercial use; paid tiers grant broader rights | ❓ **confirm the account tier and export terms** |
| Engine loops — `Engine_Idle_Loop / _High_RPM / _Acceleration_Turbo` | ❓ same batch | same | ❓ |
| SFX — `Tire_Screech_Drift`, `Nitro_Boost_Whoosh`, `Crash_Impact_Hard` | ❓ same batch | same | ❓ |
| UI — `UI_Button_Click / _Menu_Select / _Notification_Ding / _Error_Buzz` | ❓ same batch | same | ❓ |
| Music beds — `Menu_Theme_Neon_Arcade`, `Race_Track_Intensity`, `Victory_Theme_Celebration`, `Defeat_Music_Slow`, `City_Ambient_Loop` | ❓ unconfirmed | ❓ | ❓ |
| Adaptive race layers — `race_L0`–`L3`, `cue_menu`, `cue_podium`, `cue_results` | ❓ unconfirmed | ❓ | ❓ |
| `ui_click.ogg`, `ui_confirm.ogg`, `ui_select.ogg` | ❓ unconfirmed | ❓ | ❓ |
| **NEW 2026-08-03 — ElevenLabs generated** (Boaz's account, Starter tier): 4 music tracks (`music_menu/race/victory/defeat`), 3 engine families × 3 RPM loops (`engine/hybrid/electric_*`), `boost_explosion` | ElevenLabs Sound Generation + Music API | Terms depend on the account tier — **confirm commercial rights before launch** (Boaz: fine for dev phase) | ⚠️ dev only until confirmed |
| **Engine RPM crossfade** (`engine_low` / `engine_mid` / `engine_high`) — 3 steady-RPM loops cut from ONE engine (idle / sport-idle / held-rev), loudness-matched, seamless-looped | Freesound.org "Car Engine: Maserati GranTurismo Switch to Sport Mode" by **myeclecticself** (id 585215) — https://freesound.org/s/585215/ | **CC0 1.0 (public domain)** | ✅ commercial-cleared — the real multi-RPM engine (replaces the 406386 placeholder below) |
| ~~**Engine loop** (`engine_low` v0)~~ — superseded 2026-08-03 by the Maserati set above; was a single source pitched by RPM | Freesound.org "motorcycle or throaty car heavy revving" (id 406386) | **CC0 1.0 (public domain)** | ✅ CC0, retired |
| All synthesized SFX (`Sfx.*`, `EngineLoopAudio.Bake*`) | Generated in code at runtime | Original work — project-owned | ✅ |
| **MusicGen / AudioCraft output**, if any ships | `facebook/musicgen-small` | **CC-BY-NC-4.0 — NON-COMMERCIAL** | ⚠️ **must not ship**; prototype and reference only (`LOCAL_AI_STACK.md` §3) |

**Action required before launch:** every ❓ above needs its origin confirmed and its terms
recorded. The audio library arrived in the project untracked in git and undocumented —
nobody currently knows on what terms it may be shipped. This is a launch blocker, not a
formality: shipping audio without confirmed rights is the kind of thing that pulls a
store listing.

---

## 5. LIBRARIES & SDKs

| Component | License |
|---|---|
| Unity 6 (6000.3.3f1) + Universal Render Pipeline | Unity Personal/Pro terms |
| Firebase Unity SDK 13.14.0 (App, Auth, Firestore, Analytics, Functions) | Apache-2.0 |
| External Dependency Manager for Unity | Apache-2.0 — `Assets/ExternalDependencyManager/Editor/LICENSE` |
| Newtonsoft.Json (via Unity package) | MIT |
| Vector Shape Tool 1.2.3 (ArtPirates) — `Assets/ArtPirates/VS/` | ❓ imported 2026-08-10 (commit 17da65e) with no license record — confirm source (Asset Store?) and terms. Note: its runtime assembly `com.dudy.vector-tool.dll` IS packaged into the APK even though no scene uses it at runtime. |

> **Local patch (2026-08-10):** `Assets/ArtPirates/VS/Runtime/Components/VectorShapeLine.cs`
> — a misplaced `#if UNITY_EDITOR` swallowed four members the runtime pipeline uses
> (`EditorDragPreview`, `OutlineCuspCount`, `OutlineCuspWorstIndex`, `EffectiveConformDetail`),
> breaking every Android player build with CS0103. Re-importing or updating the package will
> revert this patch and break player builds again — re-apply it (see that file's comments).

---

## 6. OPEN QUESTIONS

1. **Audio provenance** (§4) — the single largest gap. Confirm which service produced the
   30-clip library, under which account tier, and whether the export grants commercial
   rights.
2. Confirm no MusicGen/AudioCraft output has entered `Assets/` — its NC license makes it
   unshippable.
3. `SHIP_CHECKLIST.md` should gate the release on this file being complete with zero ❓.

---

*Maintained per `CLAUDE.md` rule 5. Any new external or AI-generated asset gets a row here
in the same session it enters the project.*
