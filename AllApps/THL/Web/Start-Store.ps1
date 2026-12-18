<#
  Start-Store.ps1 - the MPAI Store of the Thalia server (2026-12-18).
  The Store Service (Store\Service, published) holds the AIMs the Health Apps use (the Fall detection AIM first). It listens on this machine only (127.0.0.1:5020): the Controllers of
  the Health Front Ends and the Health Back End are on this machine. Started by the scheduled task Thalia-store at logon.
  Folders: C:\Thalia\Store\service (the program), root (its L3s, keys, registrations), packages (the packages and models the L3s name), logs.
#>
param([string]$Home_ = 'C:\Thalia\Store')
$ErrorActionPreference = 'Stop'
if (Get-NetTCPConnection -State Listen -LocalPort 5020 -ErrorAction SilentlyContinue) { 'The Store is already listening on 5020.'; return }
New-Item -ItemType Directory -Force "$Home_\logs" | Out-Null
$schemas = if (Test-Path 'C:\Thalia\Services\schemas') { 'C:\Thalia\Services\schemas' } else { throw 'No schemas folder.' }
$args_ = @("$Home_\service\StoreService.dll", '--Urls', 'http://127.0.0.1:5020', '--Root', "$Home_\root", '--Packages', "$Home_\packages", '--Schemas', $schemas)
Start-Process -FilePath 'dotnet.exe' -ArgumentList $args_ -WorkingDirectory "$Home_\service" -WindowStyle Hidden -RedirectStandardOutput "$Home_\logs\store.out" -RedirectStandardError "$Home_\logs\store.err"
'started'
