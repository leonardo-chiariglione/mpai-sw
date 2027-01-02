# THE FRONT OF THL WEB (2026-12-04): Caddy, holding the certificate of thalia.mpai.community, in front of THL Web (Start-THL-Web.ps1) and of the MMM world.
# The first run obtains the certificate from Let's Encrypt, over port 80: running it accepts the Let's Encrypt Subscriber Agreement (no email address is given).
# While this window is open, what THL Web offers is reachable from the internet. Closing it ends that.
# Caddy is not in the repository: D:\AI\Support\Caddy\caddy.exe (https://github.com/caddyserver/caddy/releases, Apache-2.0). Its certificate and keys are kept beside it.
param([int]$ThlPort = 5110, [switch]$Check, [string]$LanAddress = '')
$ErrorActionPreference = 'Stop'
# WHERE THIS SCRIPT IS (2027-01-02: one script for both; Thalia had a copy of its own, changed by hand): on the PC of the software in <folder>\AllApps\THL\Web; on the Thalia server in <folder>\Thalia-web,
# beside what it starts.
$server = -not (Test-Path (Join-Path $PSScriptRoot '..\..\..\AllApps'))
$root = (Resolve-Path (Join-Path $PSScriptRoot $(if ($server) { '..' } else { '..\..\..' }))).Path
$caddy = Join-Path $root 'Support\Caddy\caddy.exe'
if (-not (Test-Path $caddy)) { throw "Caddy is not at $caddy." }
# -LanAddress: the address the router forwards to. With none: on the Thalia server the one of its cable port; elsewhere the first card that has a gateway.
if (-not $LanAddress) { $LanAddress = if ($server) { '192.168.1.102' } else { [string](Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } | Select-Object -First 1).IPv4Address.IPAddress } }
if (-not $LanAddress) { throw 'This PC has no network card with a gateway: give -LanAddress.' }
# THALIA SERVER (2026-12-15): always the address the router forwards to (the cable port), not the first card with a gateway.
# After the move (boot 12:45) the cable port got its address only at 12:54, after the old 120 s wait had ended, so Caddy could not listen and quit:
# now the script waits as long as it takes, starts Caddy again if it stops, and writes what happens in Support\Caddy\logs.
$logDir = Join-Path $root 'Support\Caddy\logs'
if (-not $Check) { $null = New-Item -ItemType Directory -Force $logDir }
$log = Join-Path $logDir ("front-{0:yyyy-MM-dd}.log" -f (Get-Date))
function Write-Front([string]$text) { Write-Host $text; if (-not $Check) { Add-Content -Path $log -Value ("{0:yyyy-MM-dd HH:mm:ss}  {1}" -f (Get-Date), $text) } }
function Test-LanAddress { [bool](Get-NetIPAddress -IPAddress $LanAddress -ErrorAction SilentlyContinue | Where-Object AddressState -eq 'Preferred') }
if (-not $Check) {
	Write-Front "Start-Front.ps1 started (pid $PID), waiting for $LanAddress"
	$since = Get-Date
	while (-not (Test-LanAddress)) {
		if (((Get-Date) - $since).TotalSeconds -ge 60) { Write-Front "$LanAddress is still on no network card (cable unplugged?): waiting"; $since = Get-Date }
		Start-Sleep -Seconds 2
	}
	Write-Front "$LanAddress is ready"
}
$env:LAN_ADDRESS = $LanAddress
$env:CADDY_DATA = (Join-Path $root 'Support\Caddy\data') -replace '\\', '/'
$env:THL_WEB = $PSScriptRoot -replace '\\', '/'          # where maintenance.on and the pages of maintenance work are
$env:THL_PORT = "$ThlPort"
$config = Join-Path $PSScriptRoot 'Caddyfile'
if ($Check) { & $caddy validate --config $config --adapter caddyfile; exit $LASTEXITCODE }
try { $null = Invoke-WebRequest "http://localhost:$ThlPort/api/prefs" -UseBasicParsing -TimeoutSec 5 }
catch { Write-Host "THL Web does not answer on port ${ThlPort}: start Start-THL-Web.ps1 first (the front starts anyway; visitors get an error until it does)." -ForegroundColor Yellow }
Write-Host "https://thalia.mpai.community:4443  (this window open: reachable from the internet)"
# Caddy writes its messages on the error stream: into a file of its own for each start (the task's window is hidden).
while ($true) {
	while (-not (Test-LanAddress)) { Start-Sleep -Seconds 2 }
	$caddyLog = Join-Path $logDir ("caddy-{0:yyyy-MM-dd-HHmmss}.log" -f (Get-Date))
	Write-Front "Caddy starts, its messages in $caddyLog"
	$p = Start-Process -FilePath $caddy -ArgumentList 'run', '--config', "`"$config`"", '--adapter', 'caddyfile' -NoNewWindow -PassThru -RedirectStandardError $caddyLog -RedirectStandardOutput "$caddyLog.out"
	$null = $p.Handle   # keeps the exit code readable
	$p.WaitForExit()
	Write-Front "Caddy (pid $($p.Id)) ended with code $($p.ExitCode): it starts again in 15 s"
	Start-Sleep -Seconds 15
}
