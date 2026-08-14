<#
.SYNOPSIS
  Get the phone onto adb without touching the Wireless-debugging screen.

.DESCRIPTION
  Pairing is already done and permanent. The only thing that breaks between
  sessions is the connection, because Android rotates its debug port every time
  wireless debugging restarts. This script tries every route to get a device
  online, then pins the phone to fixed port 5555 so the next run is instant.

  Routes, in order (first hit wins):
    1. Already connected      - nothing to do
    2. Fixed port 5555        - the fast path, works until the phone reboots
    3. mDNS discovery         - adb's own _adb-tls-connect._tcp advertisement
    4. Subnet sweep for 5555  - finds the phone after a DHCP address change
    5. Ephemeral port sweep   - after a reboot, when only the rotating port exists

  After any successful connect it re-arms tcpip 5555 and caches the address, so
  route 2 handles the following runs.

.PARAMETER Ip
  Phone address. Defaults to the cached value, then 192.168.1.59.

.PARAMETER Deep
  Enable route 5 (sweeps ~20k ports on the phone). Slow, so it is opt-in. Needed
  only after a phone reboot, since a reboot clears the fixed port.

.PARAMETER NoRearm
  Skip pinning to 5555. Leaves the phone on its rotating port.

.EXAMPLE
  ./Tools/adb-connect.ps1
  ./Tools/adb-connect.ps1 -Deep          # after a phone reboot
#>
[CmdletBinding()]
param(
    [string] $Ip,
    [switch] $Deep,
    [switch] $NoRearm
)

$ErrorActionPreference = 'Stop'
$FIXED_PORT = 5555
$CacheFile  = Join-Path $PSScriptRoot '.adb-last.json'

function Write-Step { param($m) Write-Host "  $m" -ForegroundColor DarkGray }
function Write-Good { param($m) Write-Host "  $m" -ForegroundColor Green }

# --- locate adb -------------------------------------------------------------
function Find-Adb {
    $candidates = @()
    $hub = 'C:\Program Files\Unity\Hub\Editor'
    if (Test-Path $hub) {
        $candidates += Get-ChildItem $hub -Directory |
            Sort-Object Name -Descending |
            ForEach-Object { Join-Path $_.FullName 'Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe' }
    }
    $candidates += Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'
    foreach ($c in $candidates) { if (Test-Path $c) { return $c } }

    $onPath = Get-Command adb -ErrorAction SilentlyContinue
    if ($onPath) { return $onPath.Source }
    throw 'adb not found. Install Android platform-tools or Unity Android Build Support.'
}

# --- fast TCP probe ---------------------------------------------------------
# adb connect is slow against a dead port, so pre-filter with a raw TCP check.
function Test-Port {
    param([string] $Address, [int] $Port, [int] $TimeoutMs = 300)
    $client = [System.Net.Sockets.TcpClient]::new()
    try {
        $handle = $client.BeginConnect($Address, $Port, $null, $null)
        if (-not $handle.AsyncWaitHandle.WaitOne($TimeoutMs)) { return $false }
        $client.EndConnect($handle)
        return $true
    } catch { return $false } finally { $client.Close() }
}

# Probe many ports/hosts concurrently. Returns the endpoints that answered.
function Test-PortsParallel {
    param([object[]] $Endpoints, [int] $TimeoutMs = 400, [int] $BatchSize = 512)

    $open = @()
    for ($i = 0; $i -lt $Endpoints.Count; $i += $BatchSize) {
        $batch = $Endpoints[$i..([Math]::Min($i + $BatchSize - 1, $Endpoints.Count - 1))]
        $pending = @()
        foreach ($ep in $batch) {
            $client = [System.Net.Sockets.TcpClient]::new()
            $pending += [pscustomobject]@{
                Endpoint = $ep
                Client   = $client
                Handle   = $client.BeginConnect($ep.Host, $ep.Port, $null, $null)
            }
        }
        Start-Sleep -Milliseconds $TimeoutMs
        foreach ($p in $pending) {
            if ($p.Handle.IsCompleted) {
                try { $p.Client.EndConnect($p.Handle); $open += $p.Endpoint } catch { }
            }
            $p.Client.Close()
        }
        if ($open.Count -gt 0) { break }   # stop at the first batch that hits
    }
    return $open
}

# --- adb helpers ------------------------------------------------------------
function Get-OnlineDevice {
    param([string] $Adb)
    # A device can be listed but 'offline' (stale entry) - that does not count.
    $lines = & $Adb devices 2>$null | Select-Object -Skip 1
    foreach ($line in $lines) {
        if ($line -match '^(\S+)\s+device\s*$') { return $Matches[1] }
    }
    return $null
}

function Try-Connect {
    param([string] $Adb, [string] $Target)
    $out = & $Adb connect $Target 2>&1 | Out-String
    if ($out -match 'connected to') {
        # 'connected' can still settle into offline - confirm it is really usable.
        Start-Sleep -Milliseconds 400
        $serial = Get-OnlineDevice -Adb $Adb
        if ($serial) { return $serial }
        & $Adb disconnect $Target 2>&1 | Out-Null
    }
    return $null
}

function Remove-StaleEntries {
    param([string] $Adb)
    $lines = & $Adb devices 2>$null | Select-Object -Skip 1
    foreach ($line in $lines) {
        if ($line -match '^(\S+)\s+offline') { & $Adb disconnect $Matches[1] 2>&1 | Out-Null }
    }
}

# --- cache ------------------------------------------------------------------
function Get-CachedIp {
    if (Test-Path $CacheFile) {
        try { return (Get-Content $CacheFile -Raw | ConvertFrom-Json).ip } catch { }
    }
    return $null
}
function Save-CachedIp {
    param([string] $Address)
    @{ ip = $Address } | ConvertTo-Json | Set-Content $CacheFile -Encoding utf8
}

# ============================================================================
$adb = Find-Adb
Write-Host "adb: $adb" -ForegroundColor DarkGray

if (-not $Ip) { $Ip = Get-CachedIp }
if (-not $Ip) { $Ip = '192.168.1.59' }

& $adb start-server 2>&1 | Out-Null
Remove-StaleEntries -Adb $adb

# Route 1 - already up
$serial = Get-OnlineDevice -Adb $adb
if ($serial) {
    Write-Good "Already connected: $serial"
    if ($serial -match '^(\d+\.\d+\.\d+\.\d+):') { Save-CachedIp $Matches[1] }
    exit 0
}

# Route 2 - fixed port
Write-Step "Trying $Ip`:$FIXED_PORT ..."
if (Test-Port -Address $Ip -Port $FIXED_PORT) {
    $serial = Try-Connect -Adb $adb -Target "$Ip`:$FIXED_PORT"
    if ($serial) { Write-Good "Connected on fixed port: $serial"; Save-CachedIp $Ip; exit 0 }
}

# Route 3 - mDNS. Needs a warm-up call; the first query usually returns nothing.
Write-Step 'Trying mDNS discovery ...'
& $adb mdns services 2>&1 | Out-Null
Start-Sleep -Seconds 2
$mdns = & $adb mdns services 2>&1 | Select-String '_adb-tls-connect\._tcp'
foreach ($m in $mdns) {
    if ($m -match '(\d+\.\d+\.\d+\.\d+):(\d+)') {
        $target = "$($Matches[1]):$($Matches[2])"
        $foundIp = $Matches[1]
        $serial  = Try-Connect -Adb $adb -Target $target
        if ($serial) {
            Write-Good "Connected via mDNS: $serial"
            Save-CachedIp $foundIp
            if (-not $NoRearm) {
                # tcpip restarts adbd, which drops this connection - reconnect on
                # the fixed port so we do not exit on a dead handle.
                & $adb -s $serial tcpip $FIXED_PORT 2>&1 | Out-Null
                Start-Sleep -Seconds 1
                $pinned = Try-Connect -Adb $adb -Target "$foundIp`:$FIXED_PORT"
                if ($pinned) { Write-Good "Re-armed fixed port $FIXED_PORT for next time" }
            }
            exit 0
        }
    }
}

# Route 4 - subnet sweep for 5555, in case DHCP moved the phone
$subnet = ($Ip -replace '\.\d+$', '')
Write-Step "Sweeping $subnet.0/24 for port $FIXED_PORT ..."
$hosts = 1..254 | ForEach-Object { [pscustomobject]@{ Host = "$subnet.$_"; Port = $FIXED_PORT } }
$hit = Test-PortsParallel -Endpoints $hosts -TimeoutMs 500
foreach ($h in $hit) {
    $serial = Try-Connect -Adb $adb -Target "$($h.Host):$FIXED_PORT"
    if ($serial) { Write-Good "Found at $($h.Host): $serial"; Save-CachedIp $h.Host; exit 0 }
}

# Route 5 - ephemeral sweep. A reboot clears the fixed port, leaving only the
# rotating wireless-debugging port. Opt-in because it is slow.
if ($Deep) {
    Write-Step "Sweeping $Ip ports 30000-50000 (this takes a minute) ..."
    $ports = 30000..50000 | ForEach-Object { [pscustomobject]@{ Host = $Ip; Port = $_ } }
    $hit = Test-PortsParallel -Endpoints $ports -TimeoutMs 400
    foreach ($h in $hit) {
        $serial = Try-Connect -Adb $adb -Target "$Ip`:$($h.Port)"
        if ($serial) {
            Write-Good "Connected on rotating port $($h.Port): $serial"
            Save-CachedIp $Ip
            if (-not $NoRearm) {
                & $adb -s $serial tcpip $FIXED_PORT 2>&1 | Out-Null
                Start-Sleep -Seconds 1
                Try-Connect -Adb $adb -Target "$Ip`:$FIXED_PORT" | Out-Null
                Write-Good "Re-armed fixed port $FIXED_PORT for next time"
            }
            exit 0
        }
    }
}

Write-Host ''
Write-Host 'Could not reach the phone.' -ForegroundColor Yellow
Write-Host 'Checklist:' -ForegroundColor Yellow
Write-Host '  - Phone on the same wifi as this PC (not mobile data)'
Write-Host '  - Settings > Developer options > Wireless debugging = On'
if (-not $Deep) {
    Write-Host '  - If the phone rebooted, the fixed port is gone. Re-run with -Deep:'
    Write-Host '      ./Tools/adb-connect.ps1 -Deep' -ForegroundColor Cyan
}
exit 1
