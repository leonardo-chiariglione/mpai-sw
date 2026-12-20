# COMPANY PERFORMANCE PREDICTION (MPAI-CUI CPP V2.1), picked with dialogs: you choose the files of a company, one for each Data Type of MPAI-CUI V2.1, and say the horizon; the Controller and the User Agent are built if they are not,
# the Controller runs as a program of its own (port 5063) for the run, the User Agent gives the company and prints the report, the report is kept as a JSON file and its folder is opened.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName Microsoft.VisualBasic
$root = $env:MPAI_ROOT; if (-not $root) { $root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path }
$app = Join-Path $root 'Apps\CUI\CPP'
$title = 'Company Performance Prediction'
$port = 5063
$out = Join-Path (Join-Path $env:USERPROFILE 'Downloads') "MPAI CUI\CPP\$(Get-Date -Format 'yyyy-MM-dd HH.mm.ss')"

try {
    $d = New-Object Windows.Forms.OpenFileDialog; $d.Title = 'The data of the company: select together one file for each Data Type (Financial and Governance Descriptors, and any risks)'
    $d.Filter = 'MPAI-CUI data (*.json)|*.json'; $d.Multiselect = $true; $d.InitialDirectory = Join-Path $app 'Samples\healthy'
    if ($d.ShowDialog() -ne 'OK') { throw 'Cancelled.' }
    # the Header of each file says its Data Type
    $options = @{ 'CUI-FND-V2.1' = '--financial'; 'CUI-GVS-V2.1' = '--governance'; 'CUI-LRD-V2.1' = '--climate'; 'CUI-CRD-V2.1' = '--cyber'; 'CUI-SRS-V2.1' = '--secondary' }
    $data = @()
    foreach ($f in $d.FileNames) {
        $header = (Get-Content -Raw -Encoding UTF8 $f | ConvertFrom-Json).Header
        if (-not $header -or -not $options[$header]) { throw "$(Split-Path $f -Leaf) is none of the Data Types that describe a company (Header: $header)." }
        if ($data -contains $options[$header]) { throw "Two files have the Data Type $header." }
        $data += @($options[$header], $f)
    }
    $horizon = [Microsoft.VisualBasic.Interaction]::InputBox("How many months ahead? (12, 24 or 36)`n`nCancel for 12.", $title, '12')
} catch { Write-Host $_.Exception.Message; Start-Sleep 2; exit 1 }

Write-Host "Building $title (a first build takes a while)..." -ForegroundColor Cyan
foreach ($p in 'Controller\CuiController.csproj', 'Ua\CuiUa.csproj') {
    & dotnet build (Join-Path $app $p) -nologo -v q 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Host "The build of $p failed." -ForegroundColor Red; exit 1 }
}
New-Item -ItemType Directory -Force $out | Out-Null
$model = Join-Path $root 'AIMs\CUI\V2.1\Models\FinancialDefault-Polish5y.json'
$controller = Start-Process dotnet -ArgumentList @((Join-Path $app 'Controller\bin\Debug\net10.0\CuiController.dll'), '--listen', "http://127.0.0.1:$port", '--model', $model) -WindowStyle Minimized -PassThru
try {
    Start-Sleep 8
    $arguments = @((Join-Path $app 'Ua\bin\Debug\net10.0\CuiUa.dll'), '--controller', "http://127.0.0.1:$port", '--json', (Join-Path $out 'report.json'))
    $arguments += $data
    if ($horizon) { $arguments += @('--horizon', $horizon) }
    & dotnet @arguments
    if ($LASTEXITCODE -eq 0) { Write-Host "`nThe report is in $out" -ForegroundColor Green; Invoke-Item $out } else { Write-Host "`nThe App stopped: see what it said above." -ForegroundColor Yellow }
} finally {
    if ($controller -and -not $controller.HasExited) { Stop-Process -Id $controller.Id -Force }
}
