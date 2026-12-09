# THE MMM WORLD OF "MY MMM LIFE" (2026-12-05): started by Thalia-web at the first press, and left running (Stop-THL-Web.ps1 stops it). The same world as the meetings' - it goes on from
# its last run (%LOCALAPPDATA%\MPAI\MMM\MI1-world) - on this machine only; the front of Thalia-web passes its pages on. Returns when the world answers; ends with 1 if it does not.
# While it runs, port 7099 is taken: a meeting cannot be started until it is stopped.
# THL_MMM_MANAGER: the email of the Manager. THL_MMM_ALLOWED: a new Account is opened, from outside this machine, only to the emails of this file.
# THL_MMM_PORT, THL_MMM_STATE: for tests (another port, a state folder of its own).
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$dir = Join-Path $root 'Support\THL-Web'
$port = if ($env:THL_MMM_PORT) { [int]$env:THL_MMM_PORT } else { 7099 }
if (Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue) { exit 0 }      # a world is up: a meeting's, or this one

$server = Join-Path $dir 'mmm\Mpai.Mmm.Server.dll'
if (-not (Test-Path $server)) { Write-Host "The MMM world is not published ($server): start Thalia-web again."; exit 1 }
$manager = $env:THL_MMM_MANAGER
if (-not $manager) { Write-Host 'No Manager is given (THL_MMM_MANAGER).'; exit 1 }

$chair = 'Chair'; $hostName = ''
$kept = Join-Path $env:LOCALAPPDATA 'MPAI\MMM\MI1-world\meeting-settings.json'
if (Test-Path $kept) { try { $s = Get-Content $kept -Raw -Encoding UTF8 | ConvertFrom-Json; if ($s.Chair) { $chair = $s.Chair }; if ($s.HostName) { $hostName = $s.HostName } } catch { } }
if (-not $hostName) { $hostName = $chair }

$arguments = @("`"$server`"", "http://127.0.0.1:$port", '--world', '--identity', '--chair', $chair, '--host', $hostName, '--manager', $manager, '--invite-emails', $manager, '--llm', 'llama3.2:3b')
# ONLY WHAT THE APP THAT IS RUN USES (2026-12-09): THL_MMM_APP = taxi: no speech recognition (Whisper) and no summary services - the taxi rank needs neither. life or none (the conference): as before.
# The A-Users' agents are made when a human first uses an A-User, not here (AUserAgent.cs). A world that is already up is not changed by a later App.
$arguments += @('--hibernate-after', '10', '--idle-exit', '20')      # the A-Users of a human gone for 10 minutes hibernate; a world with nobody in it for 20 minutes ends
if ($env:THL_MMM_APP -eq 'taxi') { $arguments += @('--no-asr', '--no-summary') }
if ($env:THL_MMM_ALLOWED) { $arguments += @('--register-only', "`"$($env:THL_MMM_ALLOWED)`"") }
if ($env:THL_MMM_STATE) { $arguments += @('--state', "`"$($env:THL_MMM_STATE)`"") }
$log = if ($env:THL_MMM_STATE) { Join-Path $env:THL_MMM_STATE 'mmm-world.log' } else { Join-Path $dir 'mmm-world.log' }
New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
$world = Start-Process -FilePath 'dotnet' -ArgumentList $arguments -WorkingDirectory (Split-Path $server) -WindowStyle Hidden -RedirectStandardOutput $log -RedirectStandardError "$log.errors" -PassThru

for ($i = 0; $i -lt 150; $i++) {
    Start-Sleep -Seconds 1
    if ($world.HasExited) { Write-Host "The MMM world stopped (see $log)."; exit 1 }
    try { Invoke-WebRequest "http://127.0.0.1:$port/viewer/" -UseBasicParsing -TimeoutSec 3 | Out-Null; exit 0 } catch { if ($_.Exception.Response) { exit 0 } }
}
Write-Host 'The MMM world did not answer.'; exit 1
