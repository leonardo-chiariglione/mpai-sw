# THALIA IS WATCHED (2027-01-02): if a program of Thalia has stopped by itself it is started again, and the person in alert-email.txt is told by email (the Service sends it: tell.txt beside the accounts).
# Run on the Thalia server every two minutes by the task Thalia-watch (Set-Thalia-Tasks.ps1). Nothing is done during an installation, nor at the first failure: a program is started again when it has not
# answered twice in a row. Every restart is written in logs\watch.log.
param([int]$Port = 5110, [int]$ServicePort = 5108)
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot
$logs = Join-Path $dir 'logs'; New-Item -ItemType Directory -Force $logs | Out-Null
$log = Join-Path $logs 'watch.log'; $count = Join-Path $logs 'watch-failures.json'
$root = (Resolve-Path (Join-Path $dir '..')).Path
# a notice of maintenance work left behind by an installation that was broken off: nobody could enter
$closed = Join-Path $dir 'maintenance.on'
if ((Test-Path $closed) -and (Get-Item $closed).LastWriteTime -lt (Get-Date).AddMinutes(-30)) { Remove-Item $closed -Force; Add-Content $log "$(Get-Date -Format 'yyyy-MM-dd HH:mm') The notice of maintenance work was still there after 30 minutes: taken away." -Encoding utf8 }
# an installation is going on: its folder of files is there (Install: _staged-<version>), and is not an old one left behind
if (@(Get-ChildItem $root -Directory -Filter '_staged-*' | Where-Object { $_.LastWriteTime -gt (Get-Date).AddMinutes(-30) }).Count) { exit 0 }

function Test-Page { try { (Invoke-WebRequest "http://localhost:$Port/" -UseBasicParsing -TimeoutSec 20).StatusCode -eq 200 } catch { $false } }
function Test-Service {
    if (Get-NetTCPConnection -State Listen -LocalPort $ServicePort -ErrorAction SilentlyContinue) { return $true }
    $note = Join-Path ([IO.Path]::GetTempPath()) "mpai-mas-loading-$ServicePort.txt"          # it is loading its Models: that is not stopped
    (Test-Path $note) -and [bool](Get-Process -Id ([int](Get-Content $note)) -ErrorAction SilentlyContinue) -and (Get-Item $note).LastWriteTime -gt (Get-Date).AddMinutes(-15)
}
function Test-Front { [bool](Get-Process caddy -ErrorAction SilentlyContinue) -and [bool](Get-NetTCPConnection -State Listen -LocalPort 443 -ErrorAction SilentlyContinue) }

$before = @{ web = 0; front = 0 }
if (Test-Path $count) { try { $read = Get-Content $count -Raw | ConvertFrom-Json; $before.web = [int]$read.web; $before.front = [int]$read.front } catch { } }
$now = @{ web = 0; front = 0 }
if (-not ((Test-Page) -and (Test-Service))) { $now.web = $before.web + 1 }
if (-not (Test-Front)) { $now.front = $before.front + 1 }

$restarted = @()
if ($now.web -ge 2) {
    Stop-ScheduledTask -TaskName Thalia-web -ErrorAction SilentlyContinue; Start-Sleep 3
    # what the task left running: the page and the Service, whose ports would be taken
    Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | Where-Object { $_.CommandLine -match 'Thalia-web\\(service\\MasService|app\\RcaWeb\.Host)\.dll' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -Confirm:$false -ErrorAction SilentlyContinue }
    Start-Sleep 2; Start-ScheduledTask -TaskName Thalia-web; $restarted += 'the web program and the service'; $now.web = 0
}
if ($now.front -ge 2) { Stop-ScheduledTask -TaskName Thalia-front -ErrorAction SilentlyContinue; Start-Sleep 2; Start-ScheduledTask -TaskName Thalia-front; $restarted += 'the front server'; $now.front = 0 }
$now | ConvertTo-Json -Compress | Set-Content $count -Encoding ascii
if ($restarted.Count) {
    $line = "$(Get-Date -Format 'yyyy-MM-dd HH:mm') Thalia did not answer: $($restarted -join ' and ') started again."
    Add-Content $log $line -Encoding utf8
    Add-Content (Join-Path $env:LOCALAPPDATA 'MPAI\MAS\accounts\tell.txt') $line -Encoding utf8
}
