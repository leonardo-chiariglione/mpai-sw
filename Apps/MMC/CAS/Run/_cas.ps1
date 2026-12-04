# CONVERSATION ABOUT A SCENE, picked with dialogs: you use the camera and the microphone of this PC (the Camera Unit and the Microphone Unit), or you choose a picture of the scene and a WAV file of
# what you say about it, as many turns as you like; the App is built if it is not, run, and the folder of the answers (the Portable Avatars, one for each turn) is opened.
param([string]$Controller = '')          # Thalia gives the address of the Controller it started for the App (N-49); the launcher gives none
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
. "$PSScriptRoot\..\..\..\..\AllApps\_support\_front.ps1"      # its dialogs come up in front of Thalia
$root = $env:MPAI_ROOT; if (-not $root) { $root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path }
$title = 'Conversation About a Scene'

function Pick([string]$caption, [string]$filter) {
    $d = New-Object Windows.Forms.OpenFileDialog; $d.Title = $caption; $d.Filter = $filter
    $t = Join-Path $root 'Test\App\CAS'; if (Test-Path $t) { $d.InitialDirectory = $t; $d.RestoreDirectory = $true }      # the files to try the App with (2026-11-30)
    if ($d.ShowDialog($Front) -ne 'OK') { throw 'Cancelled.' }
    $d.FileName
}
function Yes([string]$question) { [Windows.Forms.MessageBox]::Show($Front, $question, $title, 'YesNo', 'Question') -eq 'Yes' }

$project = Join-Path $root 'Apps\MMC\CAS\App\CasApp.csproj'
$exe = Join-Path $root 'Apps\MMC\CAS\App\bin\Debug\net10.0-windows10.0.19041.0\CasApp.exe'
$out = Join-Path (Join-Path $env:USERPROFILE 'Downloads') "MPAI MMC\CAS\$(Get-Date -Format 'yyyy-MM-dd HH.mm.ss')"

try {
    $arguments = @()
    if (Yes "Use the camera and the microphone of this PC?`n`nYes: the camera sees the scene and you speak about it; if you say nothing the conversation ends.`nNo: you pick a picture of the scene and a WAV file of what you say.") {
        $arguments += @('--camera', '--microphone')
    } else {
        do {
            $arguments += @('--scene', (Pick 'A picture of the scene' 'Pictures (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png|All files (*.*)|*.*'))
            $arguments += @('--speech', (Pick 'What you say about the scene (a 16-bit WAV file)' 'WAV files (*.wav)|*.wav|All files (*.*)|*.*'))
        } while (Yes 'Another turn of the conversation?')
    }
} catch { Write-Host $_.Exception.Message; Start-Sleep 2; exit 1 }
$arguments += @('--out', $out)

Write-Host "Building $title (a first build takes a while)..." -ForegroundColor Cyan
& dotnet build $project -nologo -v q 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Host "The build of $project failed." -ForegroundColor Red; exit 1 }
if ($Controller) { $arguments += @('--controller', $Controller) }
& $exe @arguments
if ($LASTEXITCODE -eq 0) { Write-Host "`nResults in $out" -ForegroundColor Green; Invoke-Item $out } else { Write-Host "`nThe App stopped: see what it said above." -ForegroundColor Yellow }
