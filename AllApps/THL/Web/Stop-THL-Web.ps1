# Stops THL Web and its front (Start-THL-Web.ps1, Start-Front.ps1): after this nothing of it is reachable.
$mine = Get-CimInstance Win32_Process | Where-Object {
    $_.ProcessId -ne $PID -and (
        $_.Name -eq 'caddy.exe' -or
        ($_.Name -match '^(powershell|cmd)\.exe$' -and $_.CommandLine -match 'Start-(Front|THL-Web)\.ps1') -or
        ($_.Name -eq 'dotnet.exe' -and $_.CommandLine -match 'mas-server-web\.json|Support\\THL-Web\\app|Support\\THL-Web\\mmm')) }
foreach ($p in $mine) { Stop-Process -Id $p.ProcessId -Force -Confirm:$false -ErrorAction SilentlyContinue; "stopped $($p.Name) $($p.ProcessId)" }
if (-not $mine) { 'THL Web was not running.' }
