# THL WEB (MPAI-THL V1.0, Profiles; 2026-12-04): the server of the web application on this machine.
#   - an MPAI as a Service instance of its own (https, this machine only): the Apps whose client is the browser and the MMM Conference; every call needs the session of its person;
#   - the web application, published for production, served by its host (--Thl true) on this machine only.
# INVITED PEOPLE: D:\AI\Support\THL-Web\allowed.txt, one email per line (not in the repository). With no such file nobody can register or sign in.
# From the internet it is reached through the front (Start-Front.ps1: https://thalia.mpai.community:4443). The codes of registration are sent by the mailbox of Set-Mail.ps1.
# Close the window to stop both.   -Accounts <folder> and -Allowed <file>: for tests.   -NoPublish: use what was published before.
param([int]$Port = 5110, [int]$ServicePort = 5108, [string]$Accounts = '', [string]$Allowed = '', [string]$Public = 'https://thalia.mpai.community:4443', [switch]$NoPublish)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$dir = Join-Path $root 'Support\THL-Web'
$app = Join-Path $dir 'app'
$svc = Join-Path $dir 'service'      # a copy of the Service of its own: run from the build folder, it kept every other program from building it (Thalia demo hung, 2026-12-04)
New-Item -ItemType Directory -Force $dir | Out-Null
if (-not $Allowed) { $Allowed = Join-Path $dir 'allowed.txt' }
if (-not (Test-Path $Allowed)) { Write-Host "No list of invited emails ($Allowed): nobody will be able to register or sign in." -ForegroundColor Yellow }

if (-not $NoPublish) {
    Write-Host 'Building...'
    dotnet publish (Join-Path $root 'Apps\MAS\Service\src\MasService.csproj') -c Release -o $svc -nologo -v q -clp:ErrorsOnly
    if ($LASTEXITCODE -ne 0) { throw 'The Service did not publish.' }
    dotnet publish (Join-Path $root 'AIF\UserAgent\Clients\Browser\Host\RcaWeb.Host.csproj') -c Release -o $app -nologo -v q -clp:ErrorsOnly
    if ($LASTEXITCODE -ne 0) { throw 'The web application did not publish.' }
}

$base = Get-Content (Join-Path $root 'Apps\MAS\Service\mas-server-AI.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$cfg = [ordered]@{}
foreach ($p in $base.PSObject.Properties) { if ($p.Name -ne 'WarmUpDirectory') { $cfg[$p.Name] = $p.Value } }
$cfg['ListenUrl']         = "https://localhost:$ServicePort/"
$cfg['Apps']              = @('MTS', 'MCA', 'AMQ', 'NPR', 'AMC', 'ACR', 'MAC', 'TST', 'MQA', 'AES', 'SME', 'SRS', 'CPP', 'TEC', 'ASM')
$cfg['RequireSession']    = $true
$cfg['AllowedEmailsFile'] = $Allowed
if ($Public)   { $cfg['MmmAddress'] = $Public }
if ($Accounts) { $cfg['AccountsDirectory'] = $Accounts }
$cfgFile = Join-Path $dir 'mas-server-web.json'
[IO.File]::WriteAllText($cfgFile, ($cfg | ConvertTo-Json -Depth 6), (New-Object Text.UTF8Encoding($false)))

$service = Start-Process -FilePath 'dotnet' -ArgumentList "`"$(Join-Path $svc 'MasService.dll')`" `"$cfgFile`"" -PassThru -NoNewWindow
try {
    Write-Host "THL Web on this machine: http://localhost:$Port/   (the Apps answer once the Service has loaded its models)"
    dotnet (Join-Path $app 'RcaWeb.Host.dll') --Service "https://localhost:$ServicePort/" --Urls "http://localhost:$Port" --Thl true
}
finally { if ($service -and -not $service.HasExited) { Stop-Process -Id $service.Id -Force -Confirm:$false } }
