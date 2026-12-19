<#
  Copy-To-Server.ps1 - copies what Thalia-web needs to run its Apps to the Thalia server (C:\Thalia on 192.168.1.104), keeping the folder structure of D:\AI.
  Nothing is built on the server: it gets the published Service and web host (Support\THL-Web\service and app) and the files the nine Apps read.

  The nine Apps (2026-12-14): ACR, MAC (Access) - EAE, ARP, ASM (Audio) - AMQ (Search) - NPR (Text) - MTS, MCA (Conversation).
  What each needs is found in the AMDs of its Module: the models, programs and voices they declare (AccessSources) are kept by the Controller in AIF\Access under the first
  32 hex digits of SHA-256 of their Uri (AccessStore.DiskName); those folders are copied, so the server never has to download them. The derived copies (AIF\Access\view, unpacked)
  and the users' data (SharedStorage) are not: the Controller rebuilds them.

    powershell -ExecutionPolicy Bypass -File AllApps\THL\Web\Copy-To-Server.ps1 -DryRun      lists every group with its files and size, copies nothing
    powershell -ExecutionPolicy Bypass -File AllApps\THL\Web\Copy-To-Server.ps1               copies (each group is one stream of tar through ssh; a second run replaces the files)
    -To <folder>     copies into that folder of a disk instead of the server (E:\Thalia-web, 2026-12-14); the paths of the copy of the settings are then made for C:\Thalia as on the server
    -Only <text>     only the groups whose name contains the text   -Patch   only the changes to the copies on the server (paths, list of Apps)
  The key is the one made for this on 2026-12-14 (C:\Users\Thor\.ssh\id_ed25519_thalia104): it opens only the server.
#>
param([switch]$DryRun, [string]$Only = '', [switch]$Patch,
      [string]$Target = 'MPAI@192.168.1.102', [string]$Key = (Join-Path $env:USERPROFILE '.ssh\id_ed25519_thalia104'), [string]$Dest = 'C:/Thalia', [string]$To = '')
$ErrorActionPreference = 'Stop'
$src = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
Set-Location $src

# ---- the groups: name -> relative paths (a folder is copied whole, a file alone) -------------------------------------------------------------------------------
$groups = [ordered]@{}
# THALIA-WEB (2026-12-14): the master folder is Thalia (C:\Thalia, the counterpart of D:\AI); Thalia-web is a subfolder of it with the web application (the published Service and web host,
# the list of the invited, the start script); the folders of AI the Apps need are its siblings.
$rebased = @{                       # group -> folder here, folder under the master folder
    'Thalia-web: Service and web host (published)' = @{ From = 'Support\THL-Web'; Into = 'Thalia-web'; Paths = @('service', 'app', 'allowed.txt') }
    'Thalia-web: start and stop scripts'           = @{ From = 'AllApps\THL\Web'; Into = 'Thalia-web'; Paths = @('Start-THL-Web.ps1', 'Stop-THL-Web.ps1') }
}
$groups['Settings, people of the MMM']  = @('Apps\MAS\Service\mas-server-AI.json', 'AIMs\aim-settings.json', 'AllApps\MMM\Registry\people.json')
$groups['AMDs']                         = @('AIMs\AMDs')
$groups['Avatar, page, pictures, schemas'] = @('AIF\UserAgent\Assets', 'AIF\UserAgent\Orchestration\MPAI-MAS.orch', 'AIF\UserAgent\PhysicalLayer\Browser', 'AllApps\THL\Core\wwwroot',
                                             'Access\THL\seasons', 'Access\CAE', 'Apps\CAE\ASM\Access\AsmApplicationContext.json', 'Services\schemas')
# the Apps: the files the Service and the host read, not the build trees (Standalone, Host, Server, Controller, Ua, Voice)
$apps = [ordered]@{ ACR = 'MMC'; MAC = 'MMC'; AMQ = 'MMC'; NPR = 'MMC'; MTS = 'MMC'; MCA = 'MMC'; ARP = 'CAE'; EAE = 'CAE'; ASM = 'CAE'; HBE = 'AIH'; HFE = 'AIH'; TMA = 'OSD'; CPP = 'CUI'; NNT = 'NNW'; NTI = 'NNW'; WTI = 'NNW'; NIR = 'NNW'; PWI = 'NNW' }
$appFiles = @()
foreach ($id in $apps.Keys) {
    $d = "Apps\$($apps[$id])\$id"
    $appFiles += Get-ChildItem $d -File | Where-Object { $_.Extension -in '.json', '.orch', '.svg' } | ForEach-Object { $_.FullName.Substring($src.Length + 1) }
}
$appFiles += 'Apps\CAE\ASM\Grammar'
$appFiles += 'Apps\CUI\CPP\Files'              # CPP: the ready-made companies its page offers (2026-12-19)
$appFiles += 'Apps\NNW\NNT\Files'              # NNT: the training and testing images and the trained network its page offers (2026-12-19)
$appFiles += 'Models\nnw'                       # NNT: the network its trainers start from
$groups['The nine Apps'] = $appFiles
$groups['Test files of the pages'] = @('Test\App\AMQ', 'Test\App\ARP', 'Test\App\NPR', 'Test\App\EAE', 'Test\App\TMA', 'Test\Data\Capture', 'Test\Data\Speech', 'Test\Data\Newspapers', 'Test\Data\Music',
                                       'Test\Data\Images\Animals', 'Test\Data\Images\Landscapes', 'Test\Data\Images\Landscapes-public-domain', 'Test\Data\Images\Monuments', 'Test\Data\Images\People')

# THE ACCESS STORE: the AIMs of the nine Apps (see the report of 2026-12-14), their AMDs, the Uris they declare, the folder of each
$codes = 'ESD EFD RSR SIR IDR FIR ASR TIQ TTS PMX OCR CTS AAP PAP TAR TIC VAP AMX AST NCM SDS SFD SFT AOE ASE MSE SOE SSE VCI JSI EDP TST TTT PDX GFD GBD'.Split(' ')
function DiskName([string]$text) {
    $sha = [Security.Cryptography.SHA256]::Create()
    -join ($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($text))[0..15] | ForEach-Object { $_.ToString('X2') })     # the first 32 hex digits
}
$store = [Collections.Generic.SortedSet[string]]::new()
foreach ($f in Get-ChildItem 'AIMs\AMDs' -Filter '*.json') {
    if ($f.Name -notmatch '^\d[A-Z0-9]+-([A-Z0-9]+)-V') { continue }
    if ($codes -notcontains $Matches[1]) { continue }
    $amd = Get-Content $f.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($a in @($amd.AccessSources)) { if ($a -and $a.Uri) { [void]$store.Add((DiskName $a.Uri)) } }
}
$missing = @($store | Where-Object { -not (Test-Path (Join-Path 'AIF\Access' $_)) })
$groups['Access store (models, programs, voices)'] = @(@($store | Where-Object { $_ -notin $missing } | ForEach-Object { "AIF\Access\$_" }) + 'AIF\Access\by-hash')

# ---- the list --------------------------------------------------------------------------------------------------------------------------------------------------------
function Files([string[]]$paths) {
    foreach ($p in $paths) {
        if (-not (Test-Path $p)) { Write-Host "  (not there: $p)" -ForegroundColor Yellow; continue }
        if ((Get-Item $p).PSIsContainer) { Get-ChildItem $p -Recurse -File | ForEach-Object { $_.FullName.Substring($src.Length + 1) } } else { $p }
    }
}
if ($missing.Count) { Write-Host ("Declared by the AMDs but not in the store of this machine ({0}): the server will obtain them from their Uri: {1}" -f $missing.Count, ($missing -join ' ')) -ForegroundColor Yellow }

if (-not $Patch) {
    $total = 0L; $tmp = Join-Path $env:TEMP 'thalia-copy'; New-Item -ItemType Directory -Force $tmp | Out-Null
    $i = 0
    function Q([string]$s) { $s = $s.TrimEnd('\'); if ($s -match '\s') { '"' + $s + '"' } else { $s } }       # no trailing backslash before a quote; quotes only where a path has a space
    function Stream([string]$list, [string]$from, [string]$into) {      # tar to the disk or to ssh through cmd: PowerShell pipes would damage the bytes
        $inDest = if ($To) { (Join-Path $To $into).TrimEnd('\') } else { ($Dest + '/' + $into).TrimEnd('/') }
        if ($To) { New-Item -ItemType Directory -Force $inDest | Out-Null; cmd /c "tar -cf - -C $(Q $from) -T $(Q $list) | tar -xf - -C $(Q $inDest)" }
        else {
            & ssh -i $Key -o BatchMode=yes $Target "if not exist $($inDest.Replace('/', '\')) mkdir $($inDest.Replace('/', '\'))" | Out-Null
            cmd /c "tar -cf - -C $(Q $from) -T $(Q $list) | ssh -i $(Q $Key) -o BatchMode=yes $Target tar -xf - -C $inDest"
        }
        if ($LASTEXITCODE -ne 0) { throw "The copy of '$list' failed (exit $LASTEXITCODE)." }
    }
    foreach ($name in $rebased.Keys) {
        if ($Only -and $name -notlike "*$Only*") { continue }
        $i++; $r = $rebased[$name]; $from = Join-Path $src $r.From
        $files = @(foreach ($p in $r.Paths) { $f = Join-Path $from $p; if ((Get-Item $f).PSIsContainer) { Get-ChildItem $f -Recurse -File | ForEach-Object { $_.FullName.Substring($from.Length + 1) } } else { $p } })
        $size = ($files | ForEach-Object { (Get-Item (Join-Path $from $_)).Length } | Measure-Object -Sum).Sum; $total += $size
        Write-Host ("{0,-44} {1,7} files {2,9:N0} MB" -f $name, $files.Count, ($size / 1MB))
        if ($DryRun) { continue }
        $list = Join-Path $tmp ("group$i.txt"); [IO.File]::WriteAllText($list, (($files -join "`n") + "`n"), (New-Object Text.UTF8Encoding($false)))      # no BOM and no CR: tar would take them as part of the first and every name
        Write-Host '   copying...' -NoNewline; $started = Get-Date
        Stream $list $from $r.Into
        Write-Host (" done in {0:N0} s" -f ((Get-Date) - $started).TotalSeconds)
    }
    foreach ($name in $groups.Keys) {
        if ($Only -and $name -notlike "*$Only*") { continue }
        $i++
        $files = @(Files $groups[$name])
        $size = ($files | ForEach-Object { (Get-Item $_).Length } | Measure-Object -Sum).Sum
        $total += $size
        Write-Host ("{0,-44} {1,7} files {2,9:N0} MB" -f $name, $files.Count, ($size / 1MB))
        if ($DryRun) { continue }
        $list = Join-Path $tmp ("group$i.txt"); [IO.File]::WriteAllText($list, (($files -join "`n") + "`n"), (New-Object Text.UTF8Encoding($false)))      # no BOM and no CR: tar would take them as part of the first and every name
        Write-Host '   copying...' -NoNewline
        $started = Get-Date
        # tar to ssh through cmd: PowerShell pipes would damage the bytes; the directories of the files are made by the extraction
        Stream $list $src ''
        if ($LASTEXITCODE -ne 0) { throw "The group '$name' was not copied (exit $LASTEXITCODE)." }
        Write-Host (" done in {0:N0} s" -f ((Get-Date) - $started).TotalSeconds)
    }
    Write-Host ("Total {0:N0} MB ({1:N1} GB)" -f ($total / 1MB), ($total / 1GB))
    if ($DryRun) { Write-Host 'Dry run: nothing was copied.'; return }
    Remove-Item $tmp -Recurse -Force
}

# ---- the copies on the server: its own folder and the nine Apps (the originals here are not touched) ------------------------------------------------------------
if ($DryRun) { return }
$remote = @'
$ErrorActionPreference = 'Stop'
$root = 'C:\Thalia'
$cfg = Join-Path $root 'Apps\MAS\Service\mas-server-AI.json'
(Get-Content $cfg -Raw -Encoding UTF8).Replace('D:\\AI', 'C:\\Thalia') | Set-Content $cfg -Encoding UTF8
$ps1 = Join-Path $root 'Thalia-web\Start-THL-Web.ps1'
$t = Get-Content $ps1 -Raw -Encoding UTF8
# Thalia-web is a subfolder of the master folder: the master folder is its parent, and its own files are beside the script
$t = $t.Replace("`$root = (Resolve-Path (Join-Path `$PSScriptRoot '..\..\..')).Path", "`$root = (Resolve-Path (Join-Path `$PSScriptRoot '..')).Path")
$t = $t.Replace("`$dir = Join-Path `$root 'Support\THL-Web'", "`$dir = `$PSScriptRoot")
$t = [regex]::Replace($t, "\`$cfg\['Apps'\]\s*=\s*@\([^)]*\)", "`$cfg['Apps']              = @('MTS', 'MCA', 'AMQ', 'NPR', 'ACR', 'MAC', 'ASM', 'EAE', 'ARP', 'HBE', 'HFE', 'TMA', 'CPP', 'NNT', 'NTI', 'WTI', 'NIR', 'PWI')")
# the GPU build (service-gpu, made with -p:MpaiOnnxGpu=true) brings its CUDA and cuDNN libraries in runtimes\win-x64\native; cuDNN loads its parts by the search path
if ($t -notmatch 'runtimes.win-x64.native') { $t = $t -replace "(?m)^(\`$svc = Join-Path \`$dir 'service'[^\r\n]*)", ('$1' + "`r`n" + "`$env:PATH = (Join-Path `$svc 'runtimes\win-x64\native') + ';' + `$env:PATH") }
Set-Content $ps1 $t -Encoding UTF8
# the front door (Start-Front.ps1, if it is copied): root is the parent folder, and it listens on the address the router forwards to (2026-12-15)
$fr = Join-Path $root 'Thalia-web\Start-Front.ps1'
if (Test-Path $fr) {
    $f = Get-Content $fr -Raw -Encoding UTF8
    $f = $f.Replace("`$root = (Resolve-Path (Join-Path `$PSScriptRoot '..\..\..')).Path", "`$root = (Resolve-Path (Join-Path `$PSScriptRoot '..')).Path")
    $f = $f.Replace("[string]`$LanAddress = ''", "[string]`$LanAddress = '192.168.1.102'")
    Set-Content $fr $f -Encoding UTF8
}
Select-String -Path $ps1 -Pattern "cfg\['Apps'\]" | ForEach-Object { $_.Line }
Select-String -Path $cfg -Pattern 'C:' | ForEach-Object { $_.Line }
'@
if ($To) { $remote = $remote.Replace("'C:\Thalia'", "'$To'"); Invoke-Expression $remote; Write-Host "Done: the files are in $To. On the server they go to C:\Thalia (the same structure)."; return }
$b = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($remote))
& ssh -i $Key -o BatchMode=yes $Target "powershell -NoProfile -EncodedCommand $b"
Write-Host 'Done. Start on the server: powershell -ExecutionPolicy Bypass -File C:\Thalia\Thalia-web\Start-THL-Web.ps1 -NoPublish   (Ollama must be running for ASM and MCA)'
