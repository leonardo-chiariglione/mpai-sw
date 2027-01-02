# THE DAILY COPY OF THALIA IS BROUGHT HERE (2027-01-02), from the Thalia server to this PC: D:\AI\Support\Thalia-copies, 30 kept. That folder never goes to GitHub: it holds emails and hashes of passwords.
param([string]$Server = '192.168.1.102', [string]$User = 'MPAI', [string]$Key = "$env:USERPROFILE\.ssh\id_ed25519_thalia104", [string]$To = 'D:\AI\Support\Thalia-copies', [int]$Keep = 30)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $To | Out-Null
$newest = (ssh -q -o BatchMode=yes -o ConnectTimeout=15 -i $Key "$User@$Server" 'dir /b /o-n C:\Thalia-copies\thalia-*.zip' | Select-Object -First 1)
if (-not $newest) { throw 'There is no copy on the Thalia server, or it does not answer.' }
$newest = $newest.Trim(); $file = Join-Path $To $newest
if (-not (Test-Path $file)) {
    scp -q -o BatchMode=yes -i $Key "$User@${Server}:C:/Thalia-copies/$newest" "$file.part"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $z = [IO.Compression.ZipFile]::OpenRead("$file.part"); $n = $z.Entries.Count; $ok = @($z.Entries | Where-Object { $_.FullName -match 'accounts\.json$' }).Count -gt 0; $z.Dispose()
    if (-not $ok) { Remove-Item "$file.part"; throw 'The copy does not hold the accounts.' }
    Move-Item "$file.part" $file -Force
    "$newest brought here: $n files."
}
Get-ChildItem $To -Filter 'thalia-*.zip' | Sort-Object Name -Descending | Select-Object -Skip $Keep | Remove-Item -Force
