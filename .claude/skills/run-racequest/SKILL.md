---
name: run-racequest
description: Build, compile-check, launch, screenshot, and drive RaceQuest — the Unity 6 Android racing game. Use when asked to run RaceQuest, build the APK, verify a C# change compiles, deploy to the phone, screenshot the game, or read its live telemetry.
---

# Run RaceQuest

RaceQuest is a **Unity 6 (URP) Android racing game**. It is NOT a "press play"
app — it is driven three ways, and this skill's driver
(`.claude/skills/run-racequest/driver.ps1`) automates all of them:

- **Verify code fast** — `driver.ps1 compile` type-checks `.cs` files against
  Unity's own Roslyn + the project's compiled assemblies in ~3s, WITHOUT the
  ~60s editor round-trip. This is the dominant inner loop.
- **Drive the live editor** — track/scene builds run through the **mcp-unity
  bridge** (a separate MCP tool, not this driver): `execute_menu_item` runs
  build menus under `Tools/Racing Project/`, `get_console_logs` reads results.
- **Deploy & drive the phone** — `driver.ps1 deploy/screenshot/telemetry` use
  `adb` to install the APK, capture the screen, and tail the game's own
  diagnostic logs.

**Environment:** Windows, **Windows PowerShell 5.1** (`powershell`, not `pwsh`).
Paths below are relative to the project root (`<proj>` =
`C:\Users\Boaz\cars project`). A live Unity editor and a USB-connected Android
phone (Samsung S23, `com.racequest.game`) are the two external dependencies.

## Prerequisites

- **Unity 6000.3.3f1** installed via Unity Hub (the editor also provides the
  Roslyn compiler, .NET runtime, Mono reference assemblies, AND the Android
  SDK's `adb` — the driver auto-locates all of them from
  `ProjectSettings/ProjectVersion.txt`; no separate installs).
- **Android phone**: USB debugging ON. On Samsung, first disable
  **Settings → Security and privacy → Auto Blocker** (it silently blocks both
  USB debugging and APK sideloading), then enable Developer options →
  USB debugging, and tap **Allow** on the RSA popup.

## Run (agent path) — the driver

Always invoke through Windows PowerShell:

```
powershell -NoProfile -ExecutionPolicy Bypass -File .claude\skills\run-racequest\driver.ps1 <command>
```

Commands (all run and verified this session):

```
# help / self-check — prints commands + resolved project path
powershell -NoProfile -ExecutionPolicy Bypass -File .claude\skills\run-racequest\driver.ps1 help

# FAST COMPILE CHECK — the inner loop. Pass one or more .cs files.
# Prints "COMPILE OK" (exit 0) or "COMPILE ERRORS:" + the CSxxxx lines (exit 1).
powershell -NoProfile -ExecutionPolicy Bypass -File .claude\skills\run-racequest\driver.ps1 compile Assets\_Project\Scripts\Vehicle\CleanFlowSystem.cs

# list connected phones
powershell -NoProfile -ExecutionPolicy Bypass -File .claude\skills\run-racequest\driver.ps1 devices

# install + launch the APK on the phone
powershell -NoProfile -ExecutionPolicy Bypass -File .claude\skills\run-racequest\driver.ps1 deploy

# pull a screenshot of the phone screen to a PNG
powershell -NoProfile -ExecutionPolicy Bypass -File .claude\skills\run-racequest\driver.ps1 screenshot out.png

# tail the game's own [FLOW]/[FLOAT]/[TRACK]/[VEHICLE]/[PARAM] diagnostics
powershell -NoProfile -ExecutionPolicy Bypass -File .claude\skills\run-racequest\driver.ps1 telemetry
```

`example-phone-screenshot.png` (next to the driver) is a real capture from this
session — the in-race HUD on the phone — showing what `screenshot` produces.

## Build a track / scene / APK (via the mcp-unity bridge)

Code changes reach the running game only after the editor recompiles and a
build menu runs. The driver does not touch the editor; use the **mcp-unity**
MCP tool:

- `mcp__mcp-unity__execute_menu_item` with `menuPath`:
  - `Tools/Racing Project/54 · Validate ALL Tracks (Regression)` — rebuilds all
    four tracks, checks each for road gaps / grade / line blockers, and saves
    the scene ending on Tropicana **with the bot grid** (this is the ship scene).
  - `Tools/Racing Project/50 · Build Android APK (Phone Test)` — writes an
    auto-numbered `Builds/Android/RaceQuest-NNN.apk` (`deploy` installs the
    newest one by timestamp).
- `mcp__mcp-unity__get_console_logs` — read `[TRACK] PASS`, `[VALIDATE]`, etc.
- The editor **will not compile while in Play mode** — press Stop first, or
  builds silently run against stale code.

Typical full deploy: recompile (see below) → run menu 54 → run menu 50 →
`driver.ps1 deploy`.

## Waiting for the editor to recompile

After editing `.cs`, the editor recompiles on focus/refresh. To block until it
finishes (needed before a menu build picks up new code):

```
powershell -NoProfile -ExecutionPolicy Bypass -File .claude\skills\run-racequest\driver.ps1 wait
```

It watches `Library/ScriptAssemblies/RacingProject.dll`'s timestamp and prints
`RECOMPILED`, or `TIMEOUT` (which almost always means the editor is in Play
mode and won't compile until you press Stop).

## Run (human path)

Open the project in the Unity editor, press Play — the game runs in the Game
view with mouse/keyboard. Useless for headless/automated work; the driver +
bridge path above is what agents use.

## Gotchas (battle scars from this session)

- **`compile` false positives:** if you pass a `.cs` file that is ALSO already
  compiled into `Library/ScriptAssemblies`, Roslyn emits bogus
  "type defined in two assemblies" errors (CS0433/CS1503 on nested types like
  `Config`, `RunoffZone`). The driver filters those out — real
  syntax/name errors (CS1002, CS0103, CS1026…) still surface. Trust
  `COMPILE OK`; if you see only CS0433/CS1503-on-Config noise, it's the harness.
- **PowerShell 5.1 + `.ps1` encoding:** this box is `powershell` 5.1, which
  reads BOM-less `.ps1` files as the system ANSI codepage. Any em-dash/arrow in
  the script corrupts the parse. The driver is saved UTF-8 **with BOM** and is
  ASCII-only — keep it that way if you edit it.
- **`pwsh` does not exist here** — it's `powershell`. Bash tool is also present
  but the Unity/adb toolchain was driven entirely through `powershell`.
- **mcp-unity bridge calls time out during builds** — a track rebuild or APK
  build blocks the editor for minutes, so `execute_menu_item` returns a
  timeout even though the build IS running. Don't retry; watch the scene file
  timestamp (`Assets/_Project/Scenes/Prototype.unity`) or `Builds/Android/*.apk`
  for completion instead.
- **Samsung Auto Blocker** silently blocks USB debugging AND APK sideloading
  with no error on the PC — disable it first (see Prerequisites).
- **Charge-only USB cables** show the phone in Windows' PnP list but never in
  `adb devices`. Use a data cable, or wireless debugging.
- **Unity analytics spam** (`Curl error 7: ... cdp.cloud.unity3d.com`) in
  logcat is harmless — the `telemetry` filter already excludes it.
- **Multiple "appliers" can each look like the source of truth for a tunable
  value — only one runs at actual runtime.** This project has repeatedly cost
  whole build cycles from editing a plausible-looking config field that turned
  out to be inert. Before changing any gameplay value (speed, downforce,
  suspension, grip...), trace the runtime call path (`Start()`/`Awake()` →
  what actually calls `ApplyFeelBasics`/equivalent) to confirm which file is
  really read, rather than editing the first field with a matching name. See
  `docs/SESSION-2026-07-09-RETROSPECTIVE.md` §2 for the incident this rule
  came from.
- **Changing a foundational/reference value can silently break a dependent
  system's tuning.** E.g. visual speed-effect curves tuned against a specific
  top-speed reference will max out constantly if that reference changes.
  Before shipping a change to a value other systems scale against, grep for
  what reads it.

## Troubleshooting

- `compile` → `Unity <ver> not found` — the editor version in
  `ProjectVersion.txt` isn't installed at
  `C:\Program Files\Unity\Hub\Editor\<ver>`. Install it via Unity Hub.
- `deploy` → `APK not found` — build it first (menu 50 via the bridge).
- `devices` shows `unauthorized` — tap **Allow** on the phone's RSA popup
  (check "Always allow").
- `wait` → `TIMEOUT` — the editor is in Play mode. Press Stop, then re-run.
