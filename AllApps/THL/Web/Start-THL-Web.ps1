# THL WEB (MPAI-THL V1.0, Profiles; 2026-12-04): the server of the web application on this machine.
#   - an MPAI as a Service instance of its own (https, this machine only): the Apps whose client is the browser and the MMM Conference; every call needs the session of its person;
#   - the web application, published for production, served by its host (--Thl true) on this machine only.
# THE REGISTERED PEOPLE: D:\AI\Support\THL-Web\allowed.txt, one email per line (not in the repository). Anybody who proves an email with its code is added to it.
# From the internet it is reached through the front (Start-Front.ps1: https://thalia.mpai.community:4443). The codes of registration are sent by the mailbox of Set-Mail.ps1.
# Close the window to stop both.   -Accounts <folder> and -Allowed <file>: for tests.   -NoPublish: use what was published before.
param([int]$Port = 5110, [int]$ServicePort = 5108, [string]$Accounts = '', [string]$Allowed = '', [string]$Public = 'https://thalia.mpai.community:4443', [switch]$NoPublish)
$ErrorActionPreference = 'Stop'
# WHERE THIS SCRIPT IS (2027-01-02: one script for both; Thalia had a copy of its own, changed by hand): on the PC of the software in <folder>\AllApps\THL\Web; on the Thalia server in <folder>\Thalia-web,
# beside what it starts.
$server = -not (Test-Path (Join-Path $PSScriptRoot '..\..\..\AllApps'))
$root = (Resolve-Path (Join-Path $PSScriptRoot $(if ($server) { '..' } else { '..\..\..' }))).Path
$dir = if ($server) { $PSScriptRoot } else { Join-Path $root 'Support\THL-Web' }
$app = Join-Path $dir 'app'
$svc = Join-Path $dir 'service'      # a copy of the Service of its own: run from the build folder, it kept every other program from building it (Thalia demo hung, 2026-12-04)
$env:PATH = (Join-Path $svc 'runtimes\win-x64\native') + ';' + $env:PATH      # the CUDA and cuDNN libraries of the graphics-card build sit there; cuDNN loads its parts by the search path
New-Item -ItemType Directory -Force $dir | Out-Null
if (-not $Allowed) { $Allowed = Join-Path $dir 'allowed.txt' }
if (-not (Test-Path $Allowed)) { Write-Host "No list of registered emails yet ($Allowed): it is made at the first registration." -ForegroundColor Yellow }

if (-not $NoPublish) {
    Write-Host 'Building...'
    dotnet publish (Join-Path $root 'Apps\MAS\Service\src\MasService.csproj') -c Release -o $svc -nologo -v q -clp:ErrorsOnly
    if ($LASTEXITCODE -ne 0) { throw 'The Service did not publish.' }
    dotnet publish (Join-Path $root 'AIF\UserAgent\Clients\Browser\Host\RcaWeb.Host.csproj') -c Release -o $app -nologo -v q -clp:ErrorsOnly
    if ($LASTEXITCODE -ne 0) { throw 'The web application did not publish.' }
}

# MY MMM LIFE (2026-12-05): the MMM world is published here and started at the first press (AllApps\MMM\Run\Run-Life.ps1). Its Manager - the one the App is shown to - is the one the
# last meeting named, else the President of the registry. A world already running is left as it is (it keeps its published files).
$worldDir = Join-Path $dir 'mmm'
if (-not $NoPublish) {
    if (Get-Process dotnet -ErrorAction SilentlyContinue | Where-Object { try { $_.Modules.FileName -contains (Join-Path $worldDir 'Mpai.Mmm.Server.dll') } catch { $false } }) { Write-Host 'The MMM world is running: not rebuilt.' }
    else {
        dotnet publish (Join-Path $root 'AllApps\MMM\Server\Mpai.Mmm.Server.csproj') -c Release -o $worldDir -nologo -v q -clp:ErrorsOnly
        if ($LASTEXITCODE -ne 0) { Write-Host 'The MMM world did not publish: MMM Life will not start.' -ForegroundColor Yellow }
    }
}
if (-not $env:THL_MMM_MANAGER) {
    $kept = Join-Path $env:LOCALAPPDATA 'MPAI\MMM\MI1-world\meeting-settings.json'
    if (Test-Path $kept) { try { $env:THL_MMM_MANAGER = (Get-Content $kept -Raw -Encoding UTF8 | ConvertFrom-Json).Manager } catch { } }
    if (-not $env:THL_MMM_MANAGER) {
        $env:THL_MMM_MANAGER = @(Get-Content (Join-Path $root 'AllApps\MMM\Registry\people.json') -Raw -Encoding UTF8 | ConvertFrom-Json | ForEach-Object { $_ } | Where-Object { $_.Role -eq 'President' -and $_.Email })[0].Email
    }
}
$env:THL_MMM_ALLOWED = $Allowed
# the translation stays on the processor (2027-01-02): 3.5 GB of the graphics card are left to the language model, the voice engine and the CAVs
$env:MPAI_ONNX_CPU = 'encoder_model.onnx;decoder_model.onnx;decoder_with_past_model.onnx'
# The programs of the software that are not models sit in AppSW (ffmpeg cuts a programme into its pictures and sound); MPAI_FFMPEG says where, as the rest of the software reads it
$ff = Join-Path $root 'AppSW\ffmpeg\ffmpeg.exe'
if (Test-Path $ff) { $env:MPAI_FFMPEG = $ff }

$base = Get-Content (Join-Path $root 'Apps\MAS\Service\mas-server-AI.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$cfg = [ordered]@{}
foreach ($p in $base.PSObject.Properties) { if ($p.Name -ne 'WarmUpDirectory') { $cfg[$p.Name] = $p.Value } }
$cfg['ListenUrl']         = "https://localhost:$ServicePort/"
$cfg['Apps']              = @('MTS', 'MCA', 'CPS', 'AMQ', 'NPR', 'ACR', 'MAC', 'ASM', 'EAE', 'HCI', 'ARP', 'HBE', 'HFE', 'TMA', 'CPP', 'NNT', 'NTI', 'WTI', 'NIR', 'PWI', 'AES', 'SME', 'SRS')
if (-not $server) { $cfg['Apps'] += @('AMC', 'TST', 'CEC', 'TEC') }      # not offered on Thalia
$cfg['RequireSession']    = $true
$cfg['AllowedEmailsFile'] = $Allowed
if ($Public)   { $cfg['MmmAddress'] = $Public }
if ($Accounts) { $cfg['AccountsDirectory'] = $Accounts }
$cfgFile = Join-Path $dir 'mas-server-web.json'
[IO.File]::WriteAllText($cfgFile, ($cfg | ConvertTo-Json -Depth 6), (New-Object Text.UTF8Encoding($false)))

# What the Service says (among it, each registration or sign-in turned down, with its time and reason) is kept, a file for each start (2026-12-08: it was written nowhere).
$logs = Join-Path $dir 'logs'
New-Item -ItemType Directory -Force $logs | Out-Null
$serviceLog = Join-Path $logs ("service-{0:yyyy-MM-dd-HHmmss}.log" -f (Get-Date))
Write-Host "The Service writes in $serviceLog."
$service = Start-Process -FilePath 'dotnet' -ArgumentList "`"$(Join-Path $svc 'MasService.dll')`" `"$cfgFile`"" -PassThru -NoNewWindow -RedirectStandardOutput $serviceLog -RedirectStandardError "$serviceLog.errors"
try {
    Write-Host "THL Web on this machine: http://localhost:$Port/   (the Apps answer once the Service has loaded its models)"
    dotnet (Join-Path $app 'RcaWeb.Host.dll') --Service "https://localhost:$ServicePort/" --Urls "http://localhost:$Port" --Thl true
}
finally { if ($service -and -not $service.HasExited) { Stop-Process -Id $service.Id -Force -Confirm:$false } }
