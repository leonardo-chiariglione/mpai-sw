@echo off
rem THALIA-WEB (2026-12-09): starts Thalia-web on this PC if it is not running, then opens it, with no browser bars, at http://localhost:5110/.
rem   - the web application and its Service (Support\THL-Web) : AllApps\THL\Web\Start-THL-Web.ps1
rem   - the front, for the people outside, https://thalia.mpai.community:4443 : AllApps\THL\Web\Start-Front.ps1 (it needs the router; this PC works without it)
rem   Thalia-web.bat         start what is not running, wait until it answers, open it
rem   Thalia-web.bat stop    stop all Thalia-web uses (Stop-THL-Web.ps1: the Services, the front, the MMM world, the speech programs)
rem   Thalia-web.bat noopen  start it but do not open the window
rem The services run in windows of their own, minimised; closing THIS window does not stop them. The first start builds the program: up to two or three minutes.
setlocal
set "WEB=%~dp0Web"
set "LOG=%~dp0..\..\Support\THL-Web"
set "URL=http://localhost:5110/"

if /i "%~1"=="stop" (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%WEB%\Stop-THL-Web.ps1"
  echo Thalia-web is stopped.
  timeout /t 3 >nul
  exit /b 0
)

powershell -NoProfile -Command "try { (Invoke-WebRequest '%URL%api/prefs' -UseBasicParsing -TimeoutSec 3).StatusCode | Out-Null; exit 0 } catch { exit 1 }"
if errorlevel 1 (
  echo Starting Thalia-web...
  if not exist "%LOG%" mkdir "%LOG%"
  start "Thalia-web" /min cmd /c powershell -NoProfile -ExecutionPolicy Bypass -File "%WEB%\Start-THL-Web.ps1" ^> "%LOG%\web.out" 2^>^&1
  rem the front starts after the web application; it only matters from outside
  start "Thalia-web front" /min cmd /c powershell -NoProfile -ExecutionPolicy Bypass -File "%WEB%\Start-Front.ps1" ^> "%LOG%\front.out" 2^>^&1
  powershell -NoProfile -Command "$t=Get-Date; while (((Get-Date)-$t).TotalSeconds -lt 300) { try { (Invoke-WebRequest '%URL%api/prefs' -UseBasicParsing -TimeoutSec 3).StatusCode | Out-Null; exit 0 } catch { Start-Sleep 3 } }; exit 1"
  if errorlevel 1 (
    echo Thalia-web did not answer in five minutes: see %LOG%\web.out
    pause
    exit /b 1
  )
)

if /i "%~1"=="noopen" exit /b 0
echo Thalia-web is at %URL%
start "" msedge --app=%URL%
exit /b 0
