# AN INSTALLATION ON THE THALIA SERVER (in the repository since 2027-01-02; before, a copy was made for each). It takes C:\Thalia\_pkg-next.tgz - the files at their places below C:\Thalia, and manifest.txt,
# a line for each: path|SHA256 -, keeps the files that are replaced in _before-<Version>, and starts Thalia again. A file that does not arrive as it left puts the previous ones back.
#   MAINTENANCE WORK IS SAID WHILE IT LASTS: the file maintenance.on beside the front server's rules (Caddyfile) makes the front server answer everybody with maintenance\maintenance.html. It is made before
#   anything stops and taken away when Thalia answers again, whatever happens; Watch-Thalia.ps1 takes away one left behind for 30 minutes.
param([Parameter(Mandatory)][ValidatePattern('^[\w.-]+$')][string]$Version, [string]$Root = 'C:\Thalia')
$ProgressPreference = 'SilentlyContinue'; $ErrorActionPreference = 'Stop'
$S = Join-Path $Root "_staged-$Version"; $B = Join-Path $Root "_before-$Version"; $closed = Join-Path $Root 'Thalia-web\maintenance.on'
if (Test-Path $S) { Remove-Item $S -Recurse -Force }
New-Item -ItemType Directory -Force $S, $B | Out-Null
tar -xzf (Join-Path $Root '_pkg-next.tgz') -C $S
$man = @(Get-Content "$S\manifest.txt" | Where-Object { $_.Trim() } | ForEach-Object { $p, $h = $_.Split('|'); $p = $p.Replace('/', '\'); [pscustomobject]@{ P = $p; From = (Join-Path $S $p); To = (Join-Path $Root $p); H = $h } })
$bad = @($man | Where-Object { (Get-FileHash $_.From).Hash -ne $_.H }).Count
"staged $($man.Count), bad $bad"
if ($bad -or -not $man.Count) { Remove-Item $S -Recurse -Force; exit 1 }
foreach ($m in $man) { if (Test-Path $m.To) { $k = Join-Path $B $m.P; New-Item -ItemType Directory -Force (Split-Path $k) | Out-Null; if (-not (Test-Path $k)) { Copy-Item $m.To $k } } }
"backed up: $(@(Get-ChildItem $B -Recurse -File).Count)"
$ErrorActionPreference = 'Continue'
function Get-Ours { Get-CimInstance Win32_Process | Where-Object { $_.Name -eq 'dotnet.exe' -and $_.CommandLine -match 'Mpai\.(Mmm\.Server|Cav\.Mmm)\.dll|Thalia-web\\(service\\MasService|app\\RcaWeb\.Host|avs\\Mpai\.Abv\.(Server|Vms))\.dll' } }
$web = 0; $svc = $false
try {
    Set-Content $closed "$Version $(Get-Date -Format s)" -Encoding ascii
    'maintenance work: said to everybody from now on'
    Stop-ScheduledTask -TaskName Thalia-web; Start-Sleep 4
    Get-Ours | ForEach-Object { "ending $($_.ProcessId) $([regex]::Match($_.CommandLine,'Mpai\.[A-Za-z.]+dll|MasService\.dll|RcaWeb\.Host\.dll').Value)"; Stop-Process -Id $_.ProcessId -Force -Confirm:$false }
    Start-Sleep 4
    "still running: $(@(Get-Ours).Count)"
    foreach ($m in $man) { try { New-Item -ItemType Directory -Force (Split-Path $m.To) | Out-Null; Copy-Item $m.From $m.To -Force -ErrorAction Stop } catch { "not copied: $($m.P) $($_.Exception.Message)" } }
    $bad = @($man | Where-Object { (Get-FileHash $_.To).Hash -ne $_.H }).Count
    "files in place: $($man.Count - $bad) of $($man.Count)"
    if ($bad) { foreach ($m in $man) { $k = Join-Path $B $m.P; if (Test-Path $k) { Copy-Item $k $m.To -Force } }; 'PUT BACK the previous files' }
    Start-ScheduledTask -TaskName Thalia-web
    foreach ($i in 1..36) { Start-Sleep 5; $web = try { (Invoke-WebRequest http://localhost:5110/ -UseBasicParsing -TimeoutSec 5).StatusCode } catch { 0 }; $svc = [bool](Get-NetTCPConnection -State Listen -LocalPort 5108 -ErrorAction SilentlyContinue); if ($web -eq 200 -and $svc) { break } }
    "web $web, service listening $svc"
}
finally { Remove-Item $closed -Force -ErrorAction SilentlyContinue; "maintenance work: no longer said ($(-not (Test-Path $closed)))" }
if (-not $bad -and $web -eq 200) { Remove-Item $S -Recurse -Force; Remove-Item (Join-Path $Root '_pkg-next.tgz') -Force }
