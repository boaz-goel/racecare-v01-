# comfy-start.ps1 - bring ComfyUI up and wait until it can actually take a job.
#
# Wraps C:\Users\Boaz\ComfyUI\run_comfyui.bat (LOCAL_AI_STACK.md SS1) and adds the three
# things the .bat cannot do on its own:
#   1. notices it is ALREADY running and does not launch a second GPU process
#   2. waits for the API to answer instead of returning the instant the window opens -
#      the bridge scripts in C:\AI\bridge fail with a connection error if they fire first
#   3. opens the web UI only once the server is genuinely ready
#
# Usage:
#   powershell -NoProfile -ExecutionPolicy Bypass -File Tools\comfy-start.ps1
#   ... -NoBrowser        leave the browser closed (headless / bridge-script use)
#   ... -TimeoutSec 300   models on a cold disk can take a while on first load

param(
    [switch]$NoBrowser,
    [int]$TimeoutSec = 180
)

$ErrorActionPreference = "Stop"

$ComfyDir = "C:\Users\Boaz\ComfyUI"
$Launcher = Join-Path $ComfyDir "run_comfyui.bat"
$Api      = "http://127.0.0.1:8188"

# THE REAL CONSTRAINT ON THIS MACHINE IS SYSTEM RAM, NOT VRAM (measured 2026-08-07).
# The card has 12 GB and reports 11.7 GB free at idle — never the problem. The box has
# 16.3 GB of system RAM, and this workflow spends it twice over:
#
#     pinned memory reserved by ComfyUI      7,326 MB
#     Qwen3 text encoder, pinned to CPU      7,672 MB
#     ------------------------------------------------
#                                          ~15,000 MB of 16,282
#
# ...before the 12 GB UNET is touched. The server died mid-job every time, right after
# the line "CLIP/text encoder model load device: cpu" in user\comfyui_8188.log.
#
# --disable-pinned-memory gives back the 7.3 GB. Pinned memory only buys faster host<->GPU
# transfers; on a box this tight it buys nothing because the job never finishes.
$ExtraArgs = "--disable-pinned-memory"

function Test-Comfy {
    try {
        Invoke-WebRequest -Uri "$Api/system_stats" -UseBasicParsing -TimeoutSec 3 | Out-Null
        return $true
    } catch { return $false }
}

if (-not (Test-Path $Launcher)) {
    Write-Error "ComfyUI launcher not found: $Launcher"
}

if (Test-Comfy) {
    Write-Host "ComfyUI is already running at $Api" -ForegroundColor Green
    if (-not $NoBrowser) { Start-Process $Api }
    exit 0
}

$freeMB = [int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1KB)
Write-Host "Free system RAM: $freeMB MB" -ForegroundColor Cyan
if ($freeMB -lt 11000) {
    Write-Warning @"
Only $freeMB MB of system RAM is free. This workflow needs roughly 11 GB on the HOST
(the 7.7 GB text encoder runs on the CPU by design). Close Unity before generating -
the editor with this project loaded is the usual reason there is not enough left.
"@
}

Write-Host "Starting ComfyUI (with $ExtraArgs)..." -ForegroundColor Cyan
# Bypass run_comfyui.bat so the memory flag can be passed. Same venv, same entry point.
$inner = "call `"$ComfyDir\venv\Scripts\activate.bat`" && python main.py --listen 127.0.0.1 --port 8188 $ExtraArgs"
Start-Process -FilePath "cmd.exe" -ArgumentList "/k", $inner `
              -WorkingDirectory $ComfyDir -WindowStyle Minimized

$sw = [Diagnostics.Stopwatch]::StartNew()
$dot = 0
while ($sw.Elapsed.TotalSeconds -lt $TimeoutSec) {
    if (Test-Comfy) {
        $sw.Stop()
        Write-Host ""
        Write-Host ("ComfyUI READY at {0} (took {1:N0}s)" -f $Api, $sw.Elapsed.TotalSeconds) -ForegroundColor Green
        if (-not $NoBrowser) { Start-Process $Api }
        exit 0
    }
    Start-Sleep -Seconds 2
    $dot++
    Write-Host -NoNewline "."
    if ($dot % 30 -eq 0) { Write-Host "" }
}

Write-Host ""
Write-Error @"
ComfyUI did not answer on $Api within ${TimeoutSec}s.
Check the minimized ComfyUI window for the real error. Most common causes:
  * the venv is missing or broken  -> $ComfyDir\venv\Scripts\activate.bat
  * a model is still loading from a cold disk -> re-run with -TimeoutSec 400
  * another process already holds port 8188
"@
