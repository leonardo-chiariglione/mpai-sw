# THE FRONT OF THL WEB (2026-12-04): Caddy, holding the certificate of thalia.mpai.community, in front of THL Web (Start-THL-Web.ps1) and of the MMM world.
# The first run obtains the certificate from Let's Encrypt, over port 80: running it accepts the Let's Encrypt Subscriber Agreement (no email address is given).
# While this window is open, what THL Web offers is reachable from the internet. Closing it ends that.
# Caddy is not in the repository: D:\AI\Support\Caddy\caddy.exe (https://github.com/caddyserver/caddy/releases, Apache-2.0). Its certificate and keys are kept beside it.
param([int]$ThlPort = 5110, [switch]$Check, [string]$LanAddress = '')
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$caddy = Join-Path $root 'Support\Caddy\caddy.exe'
if (-not (Test-Path $caddy)) { throw "Caddy is not at $caddy." }
# -LanAddress: the address the router forwards to (the Thalia server gives it: Copy-To-Server sets its default there). With none, the first card that has a gateway.
# After a restart the card may get its address late: wait up to 120 s for a given address.
if ($LanAddress) {
    for ($i = 0; $i -lt 60 -and -not (Get-NetIPAddress -IPAddress $LanAddress -ErrorAction SilentlyContinue | Where-Object AddressState -eq 'Preferred'); $i++) { Start-Sleep -Seconds 2 }
    if (-not (Get-NetIPAddress -IPAddress $LanAddress -ErrorAction SilentlyContinue)) { Write-Host "$LanAddress is on no network card: the front cannot listen." -ForegroundColor Yellow }
    $env:LAN_ADDRESS = $LanAddress
}
else { $env:LAN_ADDRESS = (Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } | Select-Object -First 1).IPv4Address.IPAddress }
$env:CADDY_DATA = (Join-Path $root 'Support\Caddy\data') -replace '\\', '/'
$env:THL_PORT = "$ThlPort"
$env:THL_WEB = $PSScriptRoot -replace '\\', '/'          # where maintenance.on and the pages of maintenance work are
$config = Join-Path $PSScriptRoot 'Caddyfile'
if ($Check) { & $caddy validate --config $config --adapter caddyfile; exit $LASTEXITCODE }
try { $null = Invoke-WebRequest "http://localhost:$ThlPort/api/prefs" -UseBasicParsing -TimeoutSec 5 }
catch { Write-Host "THL Web does not answer on port ${ThlPort}: start Start-THL-Web.ps1 first (the front starts anyway; visitors get an error until it does)." -ForegroundColor Yellow }
Write-Host "https://thalia.mpai.community:4443  (this window open: reachable from the internet)"
& $caddy run --config $config --adapter caddyfile
