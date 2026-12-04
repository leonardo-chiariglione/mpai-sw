# THE MAILBOX OF MPAI AS A SERVICE: from which mailbox the codes of registration (and of a forgotten password) are sent. Run it on the machine of the Service, as the Windows user
# who runs the Service. It asks for the mailbox's password: type it here, nowhere else. It is kept encrypted for this Windows user. Then it offers to send a test message.
# The MPAI as a Service reads the file at its next start. To stop sending mail, delete the file it names.
param([string]$Server = 'pro1.mail.ovh.net', [int]$Port = 587)
$ErrorActionPreference = 'Stop'
$folder = Join-Path $env:LOCALAPPDATA 'MPAI\MAS'
$file = Join-Path $folder 'mail.json'

$s = Read-Host "Outgoing (SMTP) server [$Server]"; if ($s) { $Server = $s.Trim() }
$p = Read-Host "Port, with STARTTLS [$Port]"; if ($p) { $Port = [int]$p }
do { $user = (Read-Host 'User name of the mailbox (its full address, e.g. name@example.org)').Trim() } until ($user)      # it has no default
$from = (Read-Host "Address the messages come from [$user]").Trim(); if (-not $from) { $from = $user }
# The password is asked in a Windows box, not in the console: pasting does not work at a hidden prompt of some console windows, and in the box Ctrl+V does.
Write-Host 'A Windows box opens for the password of the mailbox (Ctrl+V pastes in it). It may open behind this window.'
$credential = Get-Credential -UserName $user -Message 'Password of the mailbox'
if (-not $credential -or $credential.Password.Length -eq 0) { Write-Host 'No password was given: nothing was written.' -ForegroundColor Yellow; return }
$secure = $credential.Password

New-Item -ItemType Directory -Force $folder | Out-Null
$settings = [ordered]@{ Host = $Server; Port = $Port; User = $user; From = $from; Password = (ConvertFrom-SecureString $secure) } | ConvertTo-Json
[IO.File]::WriteAllText($file, $settings, (New-Object Text.UTF8Encoding($false)))
Write-Host "Written: $file"

$to = (Read-Host 'Send a test message to which address (Enter: none)').Trim()
if ($to) {
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $smtp = New-Object Net.Mail.SmtpClient($Server, $Port)
        $smtp.EnableSsl = $true
        $smtp.Credentials = New-Object Net.NetworkCredential($user, $secure)
        $smtp.Send($from, $to, 'Test message of MPAI as a Service', 'This message shows that MPAI as a Service can send from this mailbox.')
        Write-Host "Sent to $to." -ForegroundColor Green
    }
    catch { Write-Host "Not sent: $($_.Exception.GetBaseException().Message)" -ForegroundColor Red }
}
Write-Host 'Restart MPAI as a Service to use this mailbox.'
