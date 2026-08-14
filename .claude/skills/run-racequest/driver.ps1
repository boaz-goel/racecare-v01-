<#
  RaceQuest driver - the build/launch/drive harness used to develop this game.

  RaceQuest is a Unity 6 (URP) mobile racing game. There is no "just run it"
  for a Unity project: you drive the LIVE Unity editor (via the mcp-unity
  bridge - separate tool) for track/scene builds, and you verify code changes
  in two ways this driver automates:

    1. compile   - type-check one or more .cs files against Unity's OWN Roslyn
                   + the project's compiled assemblies, WITHOUT waiting for the
                   editor. This is the fast inner loop (~3s vs a ~60s editor
                   round-trip). It is the single most-used command in dev.
    2. wait      - block until the editor finishes its own recompile, by
                   watching the RacingProject.dll timestamp (the editor won't
                   compile while in Play mode - this surfaces that).
    3. devices   - list connected Android phones (adb).
    4. deploy    - install the built APK onto the phone and launch it.
    5. screenshot- pull a PNG of the phone screen to disk.
    6. telemetry - tail the game's own [FLOW]/[FLOAT]/[TRACK]/[VEHICLE] logs
                   from the phone (the in-game diagnostics used all session).

  Usage:
    pwsh driver.ps1 compile <file.cs> [more.cs ...]
    pwsh driver.ps1 wait
    pwsh driver.ps1 devices
    pwsh driver.ps1 deploy [path-to.apk]
    pwsh driver.ps1 screenshot [out.png]
    pwsh driver.ps1 telemetry
#>

param(
  [Parameter(Position = 0)][string]$Cmd = "help",
  [Parameter(Position = 1, ValueFromRemainingArguments = $true)][string[]]$Rest
)

$ErrorActionPreference = "Stop"
$Proj = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
# $PSScriptRoot = <proj>/.claude/skills/run-racequest -> up 3 = <proj>
$Proj = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..")).Path

function Get-UnityData {
  $ver = (Get-Content (Join-Path $Proj "ProjectSettings\ProjectVersion.txt") -TotalCount 1) -replace 'm_EditorVersion:\s*', ''
  $data = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Data"
  if (-not (Test-Path $data)) { throw "Unity $ver not found at $data" }
  return $data
}

function Get-Adb {
  $u = Get-UnityData
  $adb = "$u\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
  if (Test-Path $adb) { return $adb }
  $g = (Get-Command adb -ErrorAction SilentlyContinue)
  if ($g) { return $g.Source }
  throw "adb not found (looked in Unity Android SDK and PATH)"
}

switch ($Cmd) {
  "compile" {
    if (-not $Rest) { Write-Error "usage: compile <file.cs> [more.cs ...]"; exit 2 }
    $u = Get-UnityData
    $api = "$u\MonoBleedingEdge\lib\mono\4.7.1-api"
    $refs = @(
      "/r:`"$api\mscorlib.dll`"", "/r:`"$api\System.dll`"",
      "/r:`"$api\System.Core.dll`"", "/r:`"$api\Facades\netstandard.dll`""
    )
    Get-ChildItem "$u\Managed\UnityEngine\*.dll" | ForEach-Object { $refs += "/r:`"$($_.FullName)`"" }
    # every compiled project + package assembly, so any project type resolves
    Get-ChildItem "$Proj\Library\ScriptAssemblies\*.dll" | ForEach-Object { $refs += "/r:`"$($_.FullName)`"" }
    $files = $Rest | ForEach-Object { if (Test-Path $_) { (Resolve-Path $_).Path } else { Join-Path $Proj $_ } }
    $out = & "$u\NetCoreRuntime\dotnet.exe" "$u\DotNetSdkRoslyn\csc.dll" /nologo /t:library `
      /out:"$env:TEMP\rq_compilecheck.dll" $files @refs 2>&1
    # NOTE: if a file you pass is ALSO already in ScriptAssemblies, Roslyn reports
    # bogus "type defined in two assemblies" (CS0433/CS1503) - those are harness
    # false-positives, not real errors. Filter to true syntax/name errors:
    $errs = $out | Select-String ": error CS" | Where-Object { $_ -notmatch "CS0433|CS0436|CS1503.*Config|defined in an assembly that is not referenced" }
    if ($errs) { Write-Host "COMPILE ERRORS:"; $errs | Select-Object -First 20; exit 1 }
    Write-Host "COMPILE OK"
  }

  "wait" {
    $dll = "$Proj\Library\ScriptAssemblies\RacingProject.dll"
    $start = Get-Date
    $baseline = (Get-Item $dll).LastWriteTime
    Write-Host "waiting for editor recompile (baseline $baseline)..."
    while (((Get-Date) - $start).TotalSeconds -lt 300) {
      Start-Sleep -Seconds 4
      if ((Get-Item $dll).LastWriteTime -gt $start) { Write-Host "RECOMPILED"; exit 0 }
    }
    Write-Host "TIMEOUT - editor likely in Play mode (it won't compile until you press Stop)"
    exit 1
  }

  "devices" { & (Get-Adb) devices -l }

  "deploy" {
    $adb = Get-Adb
    if ($Rest) { $apk = $Rest[0] }
    else {
      # newest build wins - menu 50 auto-increments RaceQuest-NNN.apk, and
      # installing an older number fails with INSTALL_FAILED_VERSION_DOWNGRADE
      $latest = Get-ChildItem "$Proj\Builds\Android\RaceQuest-*.apk" -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
      if (-not $latest) { Write-Error "no RaceQuest-*.apk in $Proj\Builds\Android (build it via the mcp-unity bridge menu 50 'Build Android APK' first)"; exit 2 }
      $apk = $latest.FullName
    }
    if (-not (Test-Path $apk)) { Write-Error "APK not found: $apk (build it via the mcp-unity bridge menu 50 'Build Android APK' first)"; exit 2 }
    Write-Host "installing $apk"
    & $adb install -r $apk
    if ($LASTEXITCODE -ne 0) { Write-Error "adb install failed (is the phone connected and authorized? run 'devices')"; exit 1 }
    & $adb shell monkey -p com.racequest.game -c android.intent.category.LAUNCHER 1 | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Error "launch failed"; exit 1 }
    Write-Host "LAUNCHED com.racequest.game"
  }

  "screenshot" {
    $adb = Get-Adb
    $out = if ($Rest) { $Rest[0] } else { "$env:TEMP\rq_phone.png" }
    # capture on-device then pull: PowerShell 5.1 '>' redirection re-encodes
    # binary stdout as UTF-16 text and corrupts the PNG
    & $adb shell screencap -p /sdcard/rq_screen.png
    & $adb pull /sdcard/rq_screen.png $out | Out-Null
    & $adb shell rm /sdcard/rq_screen.png
    Write-Host "saved $out ($((Get-Item $out).Length) bytes)"
  }

  "telemetry" {
    $adb = Get-Adb
    Write-Host "streaming [FLOW]/[FLOAT]/[TRACK]/[VEHICLE] from phone (Ctrl-C to stop)..."
    & $adb logcat -s Unity:* | Select-String "\[FLOW\]|\[FLOAT\]|\[TRACK\]|\[VEHICLE\]|\[PARAM\]|Exception"
  }

  "test" {
    # Headless EditMode tests via the Test Framework -- the REAL measurement path.
    # The DriveTests harness steps physics with Physics.Simulate + reflection, so it
    # never enters Play mode and runs fully from the command line: no mcp-unity bridge,
    # no interactive editor. This is what makes handling measurement automatable.
    # A category filter (e.g. `driver.ps1 test Cornering`) narrows the run.
    $u = Get-UnityData
    $exe = "C:\Program Files\Unity\Hub\Editor\" +
           ((Get-Content (Join-Path $Proj "ProjectSettings\ProjectVersion.txt") -TotalCount 1) -replace 'm_EditorVersion:\s*','') +
           "\Editor\Unity.exe"
    if (-not (Test-Path $exe)) { Write-Error "Unity.exe not found: $exe"; exit 2 }
    $results = Join-Path $Proj "Temp\test-results.xml"
    $log = Join-Path $Proj "Temp\test-run.log"
    $args = @("-runTests","-batchmode","-projectPath",$Proj,
              "-testPlatform","EditMode","-testResults",$results,"-logFile",$log)
    if ($Rest -and $Rest[0]) { $args += @("-testCategory", $Rest[0]) }
    Write-Host "running EditMode tests (this opens Unity headless; ~1-2 min)..."
    & $exe @args
    $code = $LASTEXITCODE
    if (Test-Path $results) {
      # pull the [MEASURE] lines the tests print, plus pass/fail counts
      Select-String -Path $log -Pattern "\[MEASURE\]" | ForEach-Object { $_.Line }
      $xml = [xml](Get-Content $results)
      $tc = $xml.SelectNodes("//test-case")
      $pass = ($tc | Where-Object { $_.result -eq "Passed" }).Count
      $fail = ($tc | Where-Object { $_.result -eq "Failed" }).Count
      Write-Host "`nTESTS: $pass passed, $fail failed (exit $code) -> $results"
    } else {
      Write-Host "no results file; see $log"
    }
  }

  default {
    Write-Host "RaceQuest driver - commands:"
    Write-Host "  compile <file.cs...>   fast Roslyn type-check (no editor round-trip)"
    Write-Host "  wait                   block until editor recompiles RacingProject.dll"
    Write-Host "  devices                list connected Android phones"
    Write-Host "  deploy [apk]           adb install + launch on phone"
    Write-Host "  screenshot [out.png]   pull a phone screen capture"
    Write-Host "  telemetry              tail in-game diagnostic logs from phone"
    Write-Host ""
    Write-Host "project: $Proj"
  }
}
