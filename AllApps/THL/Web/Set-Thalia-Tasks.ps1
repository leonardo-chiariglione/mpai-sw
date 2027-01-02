# THE TASKS THAT KEEP THALIA (2027-01-02), on the Thalia server: Thalia-watch, every two minutes (Watch-Thalia.ps1), and Thalia-copy, every night at 03:30 (Copy-Thalia.ps1). -Remove takes them away.
# On the PC that takes the copies over: -Fetch registers Thalia-copy-fetch, every day at 09:30 and, when the PC was off, as soon as it is on.
param([switch]$Remove, [switch]$Fetch)
$ErrorActionPreference = 'Stop'
$names = if ($Fetch) { @('Thalia-copy-fetch') } else { @('Thalia-watch', 'Thalia-copy') }
if ($Remove) { foreach ($n in $names) { Unregister-ScheduledTask -TaskName $n -Confirm:$false -ErrorAction SilentlyContinue }; "removed: $($names -join ', ')"; exit 0 }
function Set-One([string]$Name, [string]$Script, $When, [int]$Minutes) {
    $do = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$(Join-Path $PSScriptRoot $Script)`"" -WorkingDirectory $PSScriptRoot
    $how = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes $Minutes)
    Register-ScheduledTask -TaskName $Name -Action $do -Trigger $When -Settings $how -Force | Out-Null
    "set: $Name"
}
if ($Fetch) { Set-One 'Thalia-copy-fetch' 'Fetch-Thalia-Copy.ps1' (New-ScheduledTaskTrigger -Daily -At '09:30') 20 }
else {
    Set-One 'Thalia-watch' 'Watch-Thalia.ps1' (New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(3) -RepetitionInterval (New-TimeSpan -Minutes 2)) 5
    Set-One 'Thalia-copy' 'Copy-Thalia.ps1' (New-ScheduledTaskTrigger -Daily -At '03:30') 30
}
