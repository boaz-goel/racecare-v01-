# generate_lap.ps1 - Prompt -> Local AI designs a full lap -> validated/repaired -> one seamless FBX
#
# Usage:
#   .\generate_lap.ps1 -Prompt "fun beginner lap with one big hill"
#   .\generate_lap.ps1 -LapJson '[{"trackType":"straight","length":120,"elevation_change":0},...]'   # skip AI
#
# Output: Assets\_Project\Art\TrackPieces\GEO_Track_Custom_Lap.fbx
#         Temp\lap_preview.png (top-down snapshot of the layout)

param(
    [string]$Prompt,
    [string]$LapJson,
    [string]$SpecFile,
    [ValidateSet("", "snow_mountain", "pirate_shore", "dragon_nest", "amazon_forest", "highland_castle", "volcano_lava")]
    [string]$Theme,
    [ValidateSet("", "asphalt", "cement", "stone", "sand", "snow")]
    [string]$Surface,
    [int]$Seed = 7
)

$ErrorActionPreference = "Stop"

$ProjectRoot  = Split-Path -Parent $PSScriptRoot
$BlenderExe   = "C:\Program Files\Blender Foundation\Blender 5.1\blender.exe"
$BridgeScript = Join-Path $PSScriptRoot "compose_track_lap.py"
$ParamsFile   = Join-Path $ProjectRoot "Temp\lap_params.json"
$PreviewFile  = Join-Path $ProjectRoot "Temp\lap_preview.png"
$ExportDir    = Join-Path $ProjectRoot "Assets\_Project\Art\TrackPieces"

if (-not (Test-Path $BlenderExe))   { Write-Error "Blender not found: $BlenderExe" }
if (-not (Test-Path $BridgeScript)) { Write-Error "Bridge script not found: $BridgeScript" }

# --- Step 1: get the lap layout ---
if ($SpecFile) {
    if (-not (Test-Path $SpecFile)) { Write-Error "Spec file not found: $SpecFile" }
    Write-Host "[1/3] Using spec file $SpecFile (AI skipped)" -ForegroundColor Cyan
    $json = Get-Content $SpecFile -Raw -Encoding UTF8
}
elseif ($LapJson) {
    Write-Host "[1/3] Using provided lap layout (AI skipped)" -ForegroundColor Cyan
    if ($LapJson.TrimStart().StartsWith("[") -and $Theme) {
        $surfPart = ""
        if ($Surface) { $surfPart = '"surface":"' + $Surface + '",' }
        $json = '{"theme":"' + $Theme + '",' + $surfPart + '"seed":' + $Seed + ',"pieces":' + $LapJson + '}'
    } else {
        $json = $LapJson
    }
}
elseif ($Prompt) {
    # SELF-STARTING AI (nothing for the user to remember): if the local LLM
    # service is down, boot Ollama + the FastAPI bridge and wait for readiness.
    function Test-Url($u) {
        try { Invoke-WebRequest -Uri $u -UseBasicParsing -TimeoutSec 3 | Out-Null; return $true }
        catch { return $false }
    }
    if (-not (Test-Url "http://localhost:8000/docs")) {
        Write-Host "[1/3] AI service not running - starting it..." -ForegroundColor Yellow
        if (-not (Test-Url "http://localhost:11434/api/tags")) {
            $ol = Get-Command ollama -ErrorAction SilentlyContinue
            if ($ol) { Start-Process -FilePath $ol.Source -ArgumentList "serve" -WindowStyle Hidden }
        }
        $svc = Join-Path $ProjectRoot "LocalModel\service.py"
        $py = Get-Command python -ErrorAction SilentlyContinue
        if ($py) {
            Start-Process -FilePath $py.Source -ArgumentList "`"$svc`"" -WindowStyle Hidden -WorkingDirectory (Split-Path $svc)
        } else {
            $pyl = Get-Command py -ErrorAction SilentlyContinue
            if ($pyl) { Start-Process -FilePath $pyl.Source -ArgumentList "-3 `"$svc`"" -WindowStyle Hidden -WorkingDirectory (Split-Path $svc) }
            else { Write-Error "Python not found - install Python or start the AI service manually: python `"$svc`"" }
        }
        $up = $false
        for ($i = 0; $i -lt 25; $i++) {
            Start-Sleep -Seconds 1.5
            if (Test-Url "http://localhost:8000/docs") { $up = $true; break }
        }
        if (-not $up) { Write-Error "AI service did not come up - check LocalModel\service.py and Ollama." }
        Write-Host "      AI service is up." -ForegroundColor Green
    }
    Write-Host "[1/3] Asking local AI to design the lap..." -ForegroundColor Cyan
    $system = @'
You are a race track and world designer. Convert the user's description into a lap layout with a themed world.
Output ONLY a JSON object: {"theme": <theme>, "surface": <surface>, "pieces": [<track pieces in driving order>]}
theme is exactly one of: "snow_mountain" (huge snowy peaks, giant boulders), "pirate_shore" (white sand, teal sea on one side, palms, cliffs), "dragon_nest" (dark jagged spires, lava valleys), "amazon_forest" (dense humid jungle, giant trees, waterfalls, huge far mountains), "highland_castle" (Scottish highlands: rolling green hills, mixed green+autumn forest, river with stone bridges, old castles, standing stones, brooding cloud deck with a warm sun), "volcano_lava" (red ash sky, BLACK basalt mountains, molten pools and glowing orange lava cracks snaking across the plain, charred dead trees, obsidian monoliths - pair with a high "center_peak" for a volcano inside the loop). Pick whichever best fits the user's description. Optional extremes: "max_slope" (0.15 default, up to 1.0 = 45-degree rollercoaster grades — use 0.5-0.7 when the user asks for extreme/crazy/rollercoaster hills) and "center_peak" (0-280m: a huge mountain INSIDE the loop that the road wraps around — pair with climbing hill_up pieces).
surface (the road's look) is one of: "asphalt", "cement", "stone", "sand", "snow". Pick what fits; omit to use the theme default.
You may also set "flora_density" (0.0-2.5, trees/statues amount), "rock_density" (0.3-2.2), "peak_scale" (0.5-1.5), and "obstacles" (0.0-1.5: fallen logs and barrels ON the road as deliberate challenges - use ONLY if the user wants a hard/obstacle race, else 0).
Each piece is one of:
  {"trackType":"straight","length":<20-400 meters>,"elevation_change":0}
  {"trackType":"hill_up","length":<20-400>,"elevation_change":<meters as a plain number, positive climb or negative dive (example 18 or -18), max 15% of length>}
  {"trackType":"turn","angle":45 or 90,"dir":"right" or "left","radius":<18-60 meters: 18-25 = sharp hairpin-like, 40-60 = fast sweeper>}
  {"trackType":"jump","length":<70-180>,"gap":<8-22 meter hole the car flies over>,"kick":<2.5-4.5 ramp height>}
  {"trackType":"bridge","length":<50-180>,"elevation_change":<max 10% of length>} - the road narrows to a THIN deck on stone towers over a deep chasm
Rules: the signed turn angles must SUM to +360 (right = positive, left = negative) so the lap closes clockwise.
Example rhythms: right90+right90+right90+right90 (simple); or right90, left45, right45, right90, left90, right90, right90 (S-curves and chicanes - sums to 360).
Total climb must equal total descent. Design for driving rhythm: vary straight
lengths between turns, place hills for excitement; steep short hills = dramatic dives.
8-16 pieces total. JSON object only, no prose.
'@
    $body = @{ prompt = $Prompt; system = $system; temperature = 0.5 } | ConvertTo-Json
    # SEND UTF-8 BYTES, NOT A STRING (2026-08-09). Windows PowerShell 5.1 encodes a string
    # body as ISO-8859-1 unless the charset is spelled out, and the system prompt above is
    # full of em dashes. Those bytes reach the server as invalid UTF-8, so it rejects the
    # request with {"detail":"There was an error parsing the body"} -- which reads like the
    # model or the server is down when in fact both are fine and only the encoding is wrong.
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($body)
    $resp = Invoke-RestMethod -Uri "http://localhost:8000/generate" -Method Post -Body $bytes `
        -ContentType "application/json; charset=utf-8" -TimeoutSec 120
    $raw = $resp.response
    # extract the JSON object even if the model wrapped it in prose or ``` fences
    $start = $raw.IndexOf('{')
    $end   = $raw.LastIndexOf('}')
    if ($start -lt 0 -or $end -le $start) {
        Write-Error "AI did not return a JSON object. Raw response:`n$raw"
    }
    $json = $raw.Substring($start, $end - $start + 1)
    try { $parsed = $json | ConvertFrom-Json } catch {
        Write-Error "AI returned malformed JSON. Raw response:`n$raw"
    }
    if ($Theme) { $parsed | Add-Member -NotePropertyName theme -NotePropertyValue $Theme -Force }
    if ($Surface) { $parsed | Add-Member -NotePropertyName surface -NotePropertyValue $Surface -Force }
    $parsed | Add-Member -NotePropertyName seed -NotePropertyValue $Seed -Force
    $json = $parsed | ConvertTo-Json -Compress -Depth 6
    Write-Host "      AI design: $json"
}
else {
    Write-Error "Provide -Prompt (uses AI service) or -LapJson (direct)."
}

# --- Step 2: save layout to temp file ---
New-Item -ItemType Directory -Force (Split-Path $ParamsFile) | Out-Null
[System.IO.File]::WriteAllText($ParamsFile, $json, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "[2/3] Layout saved to $ParamsFile" -ForegroundColor Cyan

# --- Step 3: build in Blender (validator repairs the layout, mesh, preview, FBX) ---
Write-Host "[3/3] Building lap in Blender..." -ForegroundColor Cyan
& $BlenderExe --background --factory-startup --python $BridgeScript -- --params_file $ParamsFile --preview $PreviewFile
$code = $LASTEXITCODE
if ($code -ne 0) {
    Write-Error "Lap build failed with exit code $code (see [LAP] lines above)."
}

# The spec may name the track, in which case compose writes GEO_Track_<name>.fbx
# instead of the shared slot. Read the same field so this check looks in the right place.
$trackName = "Custom_Lap"
try {
    $specJson = Get-Content $ParamsFile -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($specJson.name) { $trackName = ($specJson.name -replace '[^A-Za-z0-9_]+', '_') }
} catch { }
$fbx = Join-Path $ExportDir ("GEO_Track_" + $trackName + ".fbx")
if ((Test-Path $fbx) -and (Get-Item $fbx).LastWriteTime -gt (Get-Date).AddMinutes(-2)) {
    Write-Host "DONE: $fbx" -ForegroundColor Green
    if (Test-Path $PreviewFile) { Write-Host "Preview: $PreviewFile" -ForegroundColor Green }
}
else {
    Write-Error "Blender exited 0 but no fresh FBX at $fbx"
}
