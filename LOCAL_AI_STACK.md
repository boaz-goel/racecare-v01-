# LOCAL_AI_STACK.md — Local AI Ecosystem & Connectivity

**The eleventh doc: how the local AI machines (image, audio, LLM) plug into the
project. Everything generated locally is RAW MATERIAL that enters through the
intake law (ART_DIRECTION §7, AUDIO_DIRECTION) — same rules as any external asset.**

> **For Claude Code (running in the game project):** the tools below run on
> localhost. Call them via Bash. If a service is down, say so and continue with
> non-AI work — never block on a generator.

---

## 1. THE STACK (RTX 3060 12GB, Windows 11)

```
┌──────────────────────  C:\Users\Boaz\ComfyUI  ──────────────────┐
│ ComfyUI :8188      ZImage / z_image_turbo (Apache-2.0)          │
│   venv\            Python 3.10 + PyTorch 2.5.1+cu121            │
│   models\diffusion_models\z_image_turbo_bf16.safetensors        │
│       ↳ ZImage (Lumina2/NextDiT, dim=3840) 11.5 GB on disk      │
│       ↳ Loaded in fp8_e4m3fn → ~5.7 GB VRAM                     │
│   models\text_encoders\qwen_3_4b.safetensors                    │
│       ↳ Qwen3 4B LLM text encoder, 7.5 GB — loaded on CPU       │
│   models\vae\ae.safetensors  (shared AE VAE)                     │
│   custom_nodes\ComfyUI-Manager   (node manager)                  │
│   run_comfyui.bat  ← double-click to launch (NO --gpu-only flag) │
└─────────────────────────────────────────────────────────────────┘
┌──────────────────────  Ollama :11434  ──────────────────────────┐
│ llama3.1:8b · llama3.2 · mistral · deepseek-coder-v2:16b        │
│ qwen2.5-coder:7b  ← primary code model (added 2026-08-01)       │
│ In-Unity panel: IgnitionAiChat.cs (Tools → AI Design Chat)      │
└─────────────────────────────────────────────────────────────────┘
┌──────────────────────  C:\AI\AudioCraft  ──────────────────────┐
│ MusicGen via HF Transformers  Python 3.10 venv + PyTorch 2.5  │
│   venv\              facebook/musicgen-small (300M, ~1s/s)     │
│   Bridge: C:\AI\bridge\game_music_gen.py                       │
│   Launcher: C:\AI\AudioCraft\generate_music.bat                │
│   Output: _AI_Intake\audio\ (review before import!)           │
│   License: CC-BY-NC-4.0 — prototype only, NOT commercial      │
└─────────────────────────────────────────────────────────────────┘

            │  manual review + restyle pass (the intake law)
            ▼
   Assets\_Project\Art\...  + CREDITS.md entry
```

**Run ComfyUI:** double-click `C:\Users\Boaz\ComfyUI\run_comfyui.bat`
then open http://127.0.0.1:8188 in browser.
**Run Ollama:** already always running. In Unity: Ctrl+Shift+A.

## 2. IMAGE PIPELINE (ComfyUI)

### Bridge scripts at `C:\AI\bridge\`

| Script | What it generates | Key flags |
|---|---|---|
| `game_art_gen.py` | Direct prompt → Flux image | `--kind` `--n` `--size` `--sprite` |
| `guided_image_gen.py` | Plain English → Qwen → Flux | `--interactive` `--steps` `--cfg` `--no-style` |
| `pattern_gen.py` | 7 tileable pattern sheets (carbon, mesh, hexgrid, circuit, brushed metal, holographic, glitch-wave) | `--pattern` `--all` `--size` `--n` |
| `trimap_gen.py` | Diffuse + Normal map + Emission mask (3 files per set) | `--kind` `--normal-strength` `--emission-threshold` |
| `vfx_gen.py` | 16 VFX sprite presets — trails, boost flames, impact sparks | `--category` `--preset` `--size` |
| `world_theme_gen.py` | Full world theme kit — skybox + billboards + barriers + decals | `--skip` `--billboards` `--seed` |
| `champion_skin_gen.py` | Season champion unique skin + JSON manifest | `--car` `--player` `--season` `--league` |
| `identity_gen.py` | Player card BGs, avatar frames, badges, league crests, season key art | `--n` `--preset` `--achievement` `--league` |

- `game_art_gen.py` (`C:\AI\bridge\game_art_gen.py`) — direct prompt → image.
  Bakes in the ART_DIRECTION style lock and APEX negative prompt.
  `--sprite` converts fx renders (bright-on-black) to alpha particle sprites.
  Output → `_AI_Intake\images`. **Only reviewed/restyled images may enter Assets/.**
- `guided_image_gen.py` (`C:\AI\bridge\guided_image_gen.py`) — **plain-English idea → image.**
  Sends your rough description to qwen2.5-coder:7b, which crafts the prompt
  and recommends steps/cfg/size. `--interactive` lets you review and edit before
  generating. Full parameter override via `--steps`, `--cfg`, `--size`, `--seed`,
  `--no-style`, `--neg`.
- Kinds: `concept` · `fx` · `livery` · `icon` · `ui` · `billboard` · `skybox` · `texture`.
- Backend: **ZImage (z_image_turbo_bf16.safetensors)** — Lumina2/NextDiT architecture.
  fp8 UNET in VRAM (~5.7 GB) + Qwen3 4B CLIP on CPU. Apache-2.0 — cleared for commercial use.
  Shared helper: `C:\AI\bridge\comfy_zimage.py`. Typical: 6 steps, cfg 3.0, euler/simple, ~30s.
  **ComfyUI must NOT run with --gpu-only** (run_comfyui.bat has been fixed).
- The ComfyUI web UI (http://127.0.0.1:8188) stays available for hand-driven work.

Examples:
```
# direct prompt
python C:\AI\bridge\game_art_gen.py "glacier canyon race track, ice arches" --kind concept --n 4
# guided: plain English → Qwen → Flux
python C:\AI\bridge\guided_image_gen.py "icy mountain race track at night" --n 4
# guided with full control
python C:\AI\bridge\guided_image_gen.py "flame livery sheet" --kind livery --steps 8 --size 1024 --interactive
```

## 3. AUDIO PIPELINE (AudioCraft)

- `game_music_gen.py` (BUILT 2026-07-24, at `C:\AI\bridge\game_music_gen.py`)
  generates the 4 vertical-layer race stems (AUDIO_DIRECTION §2):
  `L0_base` (drums+bass), `L1_drive` (arp+hats), `L2_push` (lead+brass),
  `L3_hype` (full kit+risers). Also one-shot cues: `menu`, `results`, `podium`.
- Model: `facebook/musicgen-small` (300M params, fits RTX 3060 12GB comfortably,
  generates ~1s audio per 1s wall-clock). Use `--model medium` for quality keepers.
- Output is normalized WAV in `_AI_Intake\audio`. Before game import: trim,
  loop-cut on bars (music), family-check (shared brightness/reverb), mix rules
  §5. Generated music stems feed the layer system — generate all 4 layers from
  the same style prompt family for coherent vertical layering.
- Licensing: MusicGen-small weights are CC-BY-NC-4.0 — **NOT cleared for
  commercial use without a license agreement with Meta**. Use for prototyping
  and reference. For shipping: either negotiate a license, use AudioCraft's
  melody-conditioned mode to guide a re-generation under a cleared model, or
  replace with licensed loop packs (AUDIO_DIRECTION §2 sourcing). Log every
  kept file in CREDITS.md.

## 4. LOCAL LLM (Ollama)

- API: `http://127.0.0.1:11434/api/generate` (and `/api/chat`). Models:
  `llama3.1`, `qwen2.5`, `qwen2.5-coder:7b` (pull more: `ollama pull <model>`).
  **Default code tasks:** use `qwen2.5-coder:7b` — ~1.4s/response on RTX 3060.
- Best uses in this project: bulk-generating STORY_WORLD-voice candidate lines
  (rival banter, notification variants) for human curation · offline copy
  drafts · quick local Q&A in tools. **Canon law still applies:** anything
  player-facing passes STORY_WORLD §7 checks and lands in the canon ledger;
  local-LLM output is a draft pool, not shipped text.
- Example: `curl http://localhost:11434/api/generate -d "{\"model\":\"llama3.1\",\"prompt\":\"10 short cocky racing rival taunts, playful never mean\",\"stream\":false}"`

## 5. RULES

1. **Intake only through `_AI_Intake`** — generators never write into Assets.
2. **Restyle before import** (images: styled pass; audio: family pass) —
   ART_DIRECTION §8 check #8 applies.
3. **CREDITS.md entry per kept asset:** file, generator+model, prompt, license.
4. **Local LLM ≠ canon author** — draft pool only; STORY_WORLD governs.
5. **Generators are optional infrastructure** — the game must always build
   without them running.

**CLAUDE.md row:**
`| LOCAL_AI_STACK.md | Local AI machines & connectivity: ComfyUI/AudioCraft/Ollama endpoints, bridge scripts, intake flow, licensing rules | generating any AI image/audio/text asset, or wiring new local AI tools |`
