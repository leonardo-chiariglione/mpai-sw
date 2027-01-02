# A COPY OF WHAT CANNOT BE MADE AGAIN (2027-01-02): the accounts with the private storage, the MMM world, and what Thalia keeps for each person. One zip a day on the Thalia server, 14 kept; the PC of the
# Secretariat takes each one over (Fetch-Thalia-Copy.ps1), so that the loss of the server's disk loses at most a day.
# It holds emails and the hashes of passwords: only this Windows user and the administrators can read the folder.
param([string]$To = 'C:\Thalia-copies', [int]$Keep = 14)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (-not (Test-Path $To)) { New-Item -ItemType Directory $To | Out-Null; icacls $To /inheritance:r /grant:r "$($env:USERNAME):(OI)(CI)F" 'SYSTEM:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' | Out-Null }
$work = Join-Path $To '_work'; if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory $work | Out-Null
$mpai = Join-Path $env:LOCALAPPDATA 'MPAI'
foreach ($p in @(@((Join-Path $mpai 'MAS'), 'MAS'), @((Join-Path $mpai 'MMM\MI1-world'), 'MMM-world'), @((Join-Path $root 'Support\THL-Web'), 'THL-Web'))) {
    if (-not (Test-Path $p[0])) { continue }
    # the programs of the MMM and the old states of the world are not what is to be kept
    robocopy $p[0] (Join-Path $work $p[1]) /E /R:3 /W:2 /NFL /NDL /NJH /NJS /NP /XD mmm app service /XF 'state-before-*' | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "$($p[0]) was not copied ($LASTEXITCODE)." }
}
Copy-Item (Join-Path $PSScriptRoot 'allowed.txt') $work -ErrorAction SilentlyContinue
if (-not (Test-Path (Join-Path $work 'MAS\accounts\accounts.json'))) { throw 'The accounts are not in the copy.' }
$zip = Join-Path $To "thalia-$(Get-Date -Format 'yyyy-MM-dd').zip"
Compress-Archive (Join-Path $work '*') "$zip.new.zip" -Force
Move-Item "$zip.new.zip" $zip -Force
Remove-Item $work -Recurse -Force
Get-ChildItem $To -Filter 'thalia-*.zip' | Sort-Object Name -Descending | Select-Object -Skip $Keep | Remove-Item -Force
"$zip $([math]::Round((Get-Item $zip).Length/1MB,1)) MB"
