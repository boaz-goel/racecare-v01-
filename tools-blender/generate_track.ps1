# generate_track.ps1 — Prompt -> Local AI -> JSON file -> Blender headless -> FBX in Unity Assets
#
# Usage:
#   .\generate_track.ps1 -Prompt "Build a 40m straight with 2m uphill"
#   .\generate_track.ps1 -ParamsJson '{"trackType":"hill_up","length":40.0,"elevation_change":2.0,"segments":8}'   # skip AI
#
# Requires: FastAPI service running on localhost:8000 (only for -Prompt mode)

param(
    [string]$Prompt,
    [string]$ParamsJson
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot          # ...\cars project
$BlenderExe  = "C:\Program Files\Blender Foundation\Blender 5.1\blender.exe"
$BridgeScript = Join-Path $PSScriptRoot "generate_track_from_prompt.py"
$ParamsFile  = Join-Path $ProjectRoot "Temp\track_params.json"
$ExportDir   = Join-Path $ProjectRoot "Assets\_Project\Art\TrackPieces"

if (-not (Test-Path $BlenderExe))   { Write-Error "Blender not found: $BlenderExe" }
if (-not (Test-Path $BridgeScript)) { Write-Error "Bridge script not found: $BridgeScript" }

# --- Step 1: get JSON params (from AI service, or passed directly) ---
if ($ParamsJson) {
    Write-Host "[1/3] Using provided params (AI skipped)" -ForegroundColor Cyan
    $json = $ParamsJson
}
elseif ($Prompt) {
    Write-Host "[1/3] Asking local AI to interpret prompt..." -ForegroundColor Cyan
    $body = @{ prompt = $Prompt } | ConvertTo-Json
    $resp = Invoke-RestMethod -Uri "http://localhost:8000/interpret-prompt" -Method Post -Body $body -ContentType "application/json" -TimeoutSec 90
    if ($resp.status -ne "SUCCESS") {
        Write-Error "AI service returned error: $($resp | ConvertTo-Json -Depth 5)"
    }
    $json = $resp.parameters | ConvertTo-Json -Compress
    Write-Host "      AI params: $json"
}
else {
    Write-Error "Provide -Prompt (uses AI service) or -ParamsJson (direct)."
}

# --- Step 2: save params to temp file (avoids all CLI quote-stripping) ---
# WriteAllText with explicit BOM-less UTF-8; the bridge reads utf-8-sig, so
# even a BOM'd file (e.g. written by Set-Content elsewhere) still parses.
New-Item -ItemType Directory -Force (Split-Path $ParamsFile) | Out-Null
[System.IO.File]::WriteAllText($ParamsFile, $json, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "[2/3] Params saved to $ParamsFile" -ForegroundColor Cyan

# --- Step 3: run Blender headless with the bridge script ---
Write-Host "[3/3] Running Blender headless..." -ForegroundColor Cyan
& $BlenderExe --background --factory-startup --python $BridgeScript -- --params_file $ParamsFile
$code = $LASTEXITCODE

if ($code -ne 0) {
    Write-Error "Blender bridge failed with exit code $code (see [BRIDGE] lines above)."
}

# --- Verify the FBX actually landed ---
$fbx = Get-ChildItem $ExportDir -Filter "GEO_Track_Custom_*.fbx" |
       Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($fbx -and $fbx.LastWriteTime -gt (Get-Date).AddMinutes(-2)) {
    Write-Host "DONE: $($fbx.FullName) ($([math]::Round($fbx.Length/1KB,1)) KB, $($fbx.LastWriteTime))" -ForegroundColor Green
}
else {
    Write-Error "Blender exited 0 but no fresh FBX found in $ExportDir"
}
