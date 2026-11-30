# THE APPS OF CAE-USC, picked with dialogs: you choose the files and say the few words each App needs; the App is built if it is not, run, and the folder of its results is opened.
#   _usc.ps1 -App SRS | AES | SME | ARP | EAE | EES
#   _usc.ps1 -App ARP -Controller <address>   (Thalia: the Controller it started for the App, or the MPAI as a Service instance; the launcher gives none, and the App runs its own Module)
param([Parameter(Mandatory)][ValidateSet('SRS', 'AES', 'SME', 'ARP', 'EAE', 'EES')][string]$App, [string]$Controller = '')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName Microsoft.VisualBasic
. "$PSScriptRoot\_front.ps1"      # its dialogs come up in front of Thalia
$root = $env:MPAI_ROOT; if (-not $root) { $root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }

# $dir: where the dialog opens - the App's test folder (Test\App\<App>), which holds what the App needs to be tried (2026-11-30)
function Pick([string]$title, [string]$filter = 'All files (*.*)|*.*', [bool]$multi = $false, [string]$dir = '') {
    $d = New-Object Windows.Forms.OpenFileDialog; $d.Title = $title; $d.Filter = $filter; $d.Multiselect = $multi
    if (-not $dir) { $dir = Join-Path $root "Test\App\$App" }
    if (Test-Path $dir) { $d.InitialDirectory = $dir; $d.RestoreDirectory = $true }
    if ($d.ShowDialog($Front) -ne 'OK') { throw 'Cancelled.' }
    if ($multi) { $d.FileNames } else { $d.FileName }
}
function Ask([string]$prompt, [string]$title, [string]$default = '') {
    $a = InputBoxFront($prompt, $title, $default)
    if ($a -eq '') { throw 'Cancelled.' }
    $a
}
function Yes([string]$question, [string]$title) { [Windows.Forms.MessageBox]::Show($Front, $question, $title, 'YesNo', 'Question') -eq 'Yes' }

$names = @{ SRS = 'Speech Restoration System'; AES = 'Add Emotion to Speech'; SME = 'Speak Model with Emotion'; ARP = 'Audio Recording Preservation'; EAE = 'Enhanced Audioconference Experience'; EES = 'Emotion Enhanced Speech' }
$title = $names[$App]
$project = Join-Path $root "Apps\CAE\$App\App\$((Get-Culture).TextInfo.ToTitleCase($App.ToLower()))App.csproj"
$exe = Join-Path $root "Apps\CAE\$App\App\bin\Debug\net10.0\$((Get-Culture).TextInfo.ToTitleCase($App.ToLower()))App.exe"
$out = Join-Path (Join-Path $env:USERPROFILE 'Downloads') "MPAI USC\$App\$(Get-Date -Format 'yyyy-MM-dd HH.mm.ss')"
New-Item -ItemType Directory -Force $out | Out-Null
$wav = 'WAV files (*.wav)|*.wav|All files (*.*)|*.*'

try {
    switch ($App) {
        'SRS' {
            $voice = Pick 'Speech of the speaker, to make the model of the voice from (one or more files)' $wav $true
            $damaged = Pick 'The recording that is damaged' $wav
            $sections = Ask "Where is it damaged, in seconds from the start of the recording?`n`nWrite start-end, sections apart by commas: 0.5-1.0,2.0-2.5" $title '0.5-1.0'
            $says = (Ask "What was said in each damaged section, in order?`n`nOne text for each section, apart by |" $title 'hello') -split '\|' | ForEach-Object { $_.Trim() } | Where-Object { $_ }
            $arguments = @('--voice') + $voice + @('--damaged', $damaged, '--sections', $sections, '--out', (Join-Path $out 'restored.wav'))
            foreach ($t in $says) { $arguments += @('--say', $t) }
            if (-not (Yes "Speak in the voice of the speaker?`n`nYes: the voice engine makes the voice (it takes longer).`nNo: a stand-in tone, to test." $title)) { $arguments += '--stand-in' }
        }
        'AES' {
            $speech = Pick 'The emotionless speech' $wav
            $emotion = Ask 'Which emotion? SADNESS, HAPPINESS, ANGER, FEAR ...' $title 'SADNESS'
            $degree = Ask 'How strong, from 0 to 1?' $title '0.5'
            $arguments = @('--speech', $speech, '--emotion', $emotion, '--degree', $degree, '--out', (Join-Path $out 'speech-with-emotion.wav'))
        }
        'SME' {
            $speech = Pick 'The emotionless speech' $wav
            $model = Pick 'The model utterance, whose prosody gives the emotion' $wav
            $arguments = @('--speech', $speech, '--model', $model, '--out', (Join-Path $out 'speech-with-emotion.wav'))
        }
        'EES' {
            $speech = Pick 'The emotionless speech' $wav
            if (Yes "Give the emotion with the prosody of a model utterance?`n`nYes: you pick the model utterance.`nNo: you name an emotion and how strong." $title) {
                $model = Pick 'The model utterance, whose prosody gives the emotion' $wav
                $arguments = @('--speech', $speech, '--model', $model, '--out', (Join-Path $out 'speech-with-emotion.wav'))
            } else {
                $emotion = Ask 'Which emotion? SADNESS, HAPPINESS, ANGER, FEAR ...' $title 'SADNESS'
                $degree = Ask 'How strong, from 0 to 1?' $title '0.5'
                $arguments = @('--speech', $speech, '--emotion', $emotion, '--degree', $degree, '--out', (Join-Path $out 'speech-with-emotion.wav'))
            }
        }
        'ARP' {
            $tape = Pick 'The digitised audio of the tape (16-bit WAV)' $wav $false (Join-Path $root 'Test\App\ARP')
            $arguments = @('--tape', $tape, '--out', $out)
            # THE STANDARDS OF THE TAPE (2026-11-30): the archivist knows how it was read (the recorder's settings) and how it was written (the box, the label); where they differ ARP restores
            if (Yes "Do you know how the tape was read and how it was written (speed and equalisation)?`n`nYes: you say both; where they differ, ARP restores the access copy.`n(tape-read-too-fast.wav: read at 15 ips, IEC1; written at 7.5 ips, IEC1)" $title) {
                $arguments += @('--read', (Ask "How was the tape READ (digitised)? Speed in inches a second, equalisation (IEC1, IEC2)" $title '15,IEC1'))
                $arguments += @('--written', (Ask "How was the tape WRITTEN (recorded)? Speed in inches a second, equalisation (IEC1, IEC2)" $title '7.5,IEC1'))
            }
            if (Yes "Is there a film of the playback head?`n`nYes: you pick its audio and the folder of its frames (grey PNG files)." $title) {
                $arguments += @('--film-audio', (Pick 'The audio of the film' $wav))
                $f = New-Object Windows.Forms.FolderBrowserDialog; $f.Description = 'The folder of the frames of the film (grey PNG files, in the order of their names)'
                if ($f.ShowDialog($Front) -ne 'OK') { throw 'Cancelled.' }
                $arguments += @('--film-frames', $f.SelectedPath, '--fps', (Ask 'Frames a second of the film' $title '10'))
            }
        }
        'EAE' {
            if (Yes "Make a demonstration capture first?`n`nYes: two real voices in a noisy simulated room (LibriSpeech clips in Test\Data\Speech of the tree).`nNo: you pick your own capture and array." $title) {
                $libri = Join-Path $root 'Test\Data\Speech'
                $clips = (Join-Path $libri 'clip1272.wav'), (Join-Path $libri 'clip1462.wav')
                if (-not (Test-Path $exe)) { Write-Host "Building $title (a first build takes a while)..." -ForegroundColor Cyan; & dotnet build $project -nologo -v q 2>&1 | Out-Null }   # the demonstration room is made by the App itself
                & $exe --demo $out --speech $clips[0] $clips[1]
                $capture = Join-Path $out 'room.wav'; $array = Join-Path $out 'array.json'
            } else {
                $capture = Pick 'The audio of the microphone array: a WAV with a channel for each microphone' $wav
                $array = Pick 'The Microphone Array Geometry (CAE-MAG-V2.5, a JSON file)' 'JSON files (*.json)|*.json'
            }
            $arguments = @('--capture', $capture, '--array', $array, '--out', (Join-Path $out 'result'))
        }
    }
} catch { Write-Host $_.Exception.Message; Start-Sleep 2; exit 1 }

Write-Host "Building $title (a first build takes a while)..." -ForegroundColor Cyan
& dotnet build $project -nologo -v q 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Host "The build of $project failed." -ForegroundColor Red; exit 1 }
if ($Controller) { $arguments += @('--controller', $Controller) }      # the Module is the Controller's that Thalia named
& $exe @arguments
if ($LASTEXITCODE -eq 0) { Write-Host "`nResults in $out" -ForegroundColor Green; Invoke-Item $out } else { Write-Host "`nThe App stopped: see what it said above." -ForegroundColor Yellow }