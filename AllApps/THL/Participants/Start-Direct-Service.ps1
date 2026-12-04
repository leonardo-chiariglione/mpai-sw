# MPAI AS A SERVICE, DIRECT (2026-12-03): this desktop as the server of a Thalia on another computer (a laptop), with no Tailscale, no Cloudflare and no DNS name.
#   - An instance of MPAI as a Service of its own on https port 8089 of every address of this PC; the router forwards that port here.
#   - It answers only a caller holding the token kept in %LOCALAPPDATA%\MPAI\MAS\direct\token.txt (never in the repository).
#   - Its certificate is the one the MMM world made for this PC (%LOCALAPPDATA%\MPAI\MMM\direct-https.pfx): the other computer is told to trust it (direct.cer).
#   - The address is the line's public one (%LOCALAPPDATA%\MPAI\MMM\direct-address.txt).
# remote.json beside the token holds what the other computer's Thalia needs; Make-Package.ps1 -Remote <it> puts it in a package. Closing this window stops the Service.
param([int]$Port = 8089, [int]$MmmPort = 8088, [switch]$Prepare)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$mmm = Join-Path $env:LOCALAPPDATA 'MPAI\MMM'
$pfx = Join-Path $mmm 'direct-https.pfx'
$addressFile = Join-Path $mmm 'direct-address.txt'
if (-not (Test-Path $pfx) -or -not (Test-Path $addressFile)) { throw "Start an MMM meeting with Direct once first: it makes the certificate and keeps the address ($mmm)." }
$address = (Get-Content $addressFile -Raw).Trim()

$dir = Join-Path $env:LOCALAPPDATA 'MPAI\MAS\direct'
New-Item -ItemType Directory -Force $dir | Out-Null
$tokenFile = Join-Path $dir 'token.txt'
if (-not (Test-Path $tokenFile)) {
    $b = New-Object byte[] 32; [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    [IO.File]::WriteAllText($tokenFile, [Convert]::ToBase64String($b).TrimEnd('=').Replace('+', '-').Replace('/', '_'))
}
$token = (Get-Content $tokenFile -Raw).Trim()
$cert = New-Object Security.Cryptography.X509Certificates.X509Certificate2($pfx)
[IO.File]::WriteAllBytes((Join-Path $dir 'direct.cer'), $cert.Export('Cert'))

$base = Get-Content (Join-Path $root 'Apps\MAS\Service\mas-server-AI.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$cfg = [ordered]@{}
foreach ($p in $base.PSObject.Properties) { if ($p.Name -ne 'WarmUpDirectory') { $cfg[$p.Name] = $p.Value } }
$cfg['ListenUrl']       = "https://0.0.0.0:$Port/"
$cfg['BearerToken']     = $token
$cfg['CertificatePath'] = $pfx
$cfg['Apps']            = @('MTS', 'MCA', 'AMQ', 'NPR', 'AMC', 'ACR', 'MAC', 'TST', 'MQA', 'TEC')   # TEC: MMM Conference (2026-12-04)
$cfgFile = Join-Path $dir 'mas-server-direct.json'
[IO.File]::WriteAllText($cfgFile, ($cfg | ConvertTo-Json -Depth 6), (New-Object Text.UTF8Encoding($false)))
[IO.File]::WriteAllText((Join-Path $dir 'remote.json'), ([ordered]@{ Service = "https://$($address):$Port/"; Token = $token; Mmm = "https://$($address):$MmmPort/" } | ConvertTo-Json), (New-Object Text.UTF8Encoding($false)))
if ($Prepare) { Write-Host "Prepared in $dir"; return }

Write-Host "MPAI as a Service, direct: https://$($address):$Port/ - leave this window open; closing it stops the Service."
$built = Join-Path $root 'Apps\MAS\Service\src\bin\Debug\net10.0\MasService.dll'
if (Test-Path $built) { dotnet $built $cfgFile } else { dotnet run --project (Join-Path $root 'Apps\MAS\Service\src\MasService.csproj') -- $cfgFile }
