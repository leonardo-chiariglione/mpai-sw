# Stops THL Web and its front (Start-THL-Web.ps1, Start-Front.ps1), AND EVERY PROCESS THAT THALIA MAY USE (2026-12-07: "whenever thalia is restarted, all running processes that may be used
# by thalia should be stopped"): any MPAI as a Service, Store service, MMM world and screen helper of D:\AI, and the speech recognisers, voices and model runner they started. A service left
# from an earlier day kept a second speech recogniser on the graphics card and made the A-Users slow. The language model server (ollama serve) stays: it loads the model again when asked.
param([switch]$List)      # -List: says what it would stop and stops nothing
# The folder of the whole: D:\AI when this script is in AllApps\THL\Web; on the server (C:\Thalia\Thalia-web) it is the folder above it (2026-12-20: from there the three levels up gave C:\ and nothing was stopped).
$root = if (Test-Path (Join-Path $PSScriptRoot '..\..\..\AllApps')) { (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path } else { (Resolve-Path (Join-Path $PSScriptRoot '..')).Path }
$rx = [regex]::Escape($root)
$mine = Get-CimInstance Win32_Process | Where-Object {
    $_.ProcessId -ne $PID -and (
        ($_.Name -eq 'caddy.exe' -and $_.CommandLine -match $rx) -or
        ($_.Name -match '^(powershell|cmd)\.exe$' -and $_.CommandLine -match 'Start-(Front|THL-Web)\.ps1') -or
        ($_.Name -eq 'dotnet.exe' -and $_.CommandLine -match 'mas-server-web\.json|Support.THL-Web.(app|mmm)|Thalia-web.(app|service|avs)|MasService|Mpai\.Abv\.Server|StoreService\.dll|Mpai\.Mmm\.(Server|ScreenHelper)') -or
        ($_.Name -eq 'MasService.exe') -or
        ($_.Name -match '^(whisper-server|piper|llama-server)\.exe$' -and $_.ExecutablePath -like "$root\*")) }
if ($List) { foreach ($p in $mine) { "would stop $($p.Name) $($p.ProcessId)" }; if (-not $mine) { 'Nothing of Thalia is running.' }; return }
foreach ($p in $mine) { Stop-Process -Id $p.ProcessId -Force -Confirm:$false -ErrorAction SilentlyContinue; "stopped $($p.Name) $($p.ProcessId)" }
if (-not $mine) { 'Nothing of Thalia was running.' }
