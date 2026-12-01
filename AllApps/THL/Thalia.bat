@echo off
rem THALIA - starts the Thalia core and opens its Launcher in the browser (http://localhost:5199/).
rem It builds, where needed, the local Controller, the App client, the core and the MPAI Store of this machine. Close this window to stop Thalia and the Apps it started.
title Thalia
cd /d "%~dp0..\.."
rem A THALIA ALREADY RUNNING IS STOPPED FIRST (2026-12-01): its core, its full-screen window and the world window it opened. Left running, it holds the files the build
rem replaces ("The file is locked by: .NET Host") and the port 5199. It is asked to close, as its Close button does (this works whoever started it); what is left
rem is then stopped; a Thalia that still holds the port is said, and nothing is built.
echo Stopping any Thalia already running...
rem First the other Thalia.bat windows (not this one): left running, one starts its Thalia again as soon as it is stopped (2026-12-01).
powershell -NoProfile -Command "$me = (Get-CimInstance Win32_Process -Filter ('ProcessId=' + $PID)).ParentProcessId; Get-CimInstance Win32_Process | Where-Object { $_.Name -eq 'cmd.exe' -and $_.CommandLine -match 'THL\\Thalia\.bat' -and $_.ProcessId -ne $me } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }; try { Invoke-RestMethod -Method Post http://localhost:5199/api/quit -TimeoutSec 3 | Out-Null } catch { }; for ($i = 0; $i -lt 20 -and (Get-NetTCPConnection -LocalPort 5199 -State Listen -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 500 }; Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -match 'THL\\Core\\bin\\.*Thalia\.dll|\\Thalia\\edge' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }; for ($i = 0; $i -lt 20 -and (Get-NetTCPConnection -LocalPort 5199 -State Listen -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 500 }; if (Get-NetTCPConnection -LocalPort 5199 -State Listen -ErrorAction SilentlyContinue) { exit 1 }"
if errorlevel 1 (
  echo A Thalia is still running and could not be stopped from here: press Close in it, then start Thalia.bat again.
  pause
  goto :eof
)
echo Building Thalia (only what changed)...
dotnet build AllApps\THL\Controller\ThaliaController.csproj -nologo -v q -clp:ErrorsOnly || goto failed
dotnet build AIF\UserAgent\Clients\Browser\Host\RcaWeb.Host.csproj -nologo -v q -clp:ErrorsOnly || goto failed
dotnet build AllApps\THL\Core\Thalia.csproj -nologo -v q -clp:ErrorsOnly || goto failed
rem The MPAI Store of this machine is built apart, in its own folder, so that a Store left running does not stop the build.
dotnet build Store\Service\StoreService.csproj -nologo -v q -clp:ErrorsOnly -o AllApps\THL\Store\bin || goto failed
rem Thalia shows its Apps. Open http://localhost:5199/?first=1 to see it as a User sees it the first time, with its functions and no Apps.
rem Thalia fills the whole screen: an Edge kiosk window in its own profile (an Edge that is already open ignores the full-screen request).
start "" msedge --user-data-dir="%LOCALAPPDATA%\Thalia\edge" --no-first-run --no-default-browser-check --kiosk http://localhost:5199/ --edge-kiosk-type=fullscreen
dotnet AllApps\THL\Core\bin\Debug\net10.0\Thalia.dll
goto :eof
:failed
echo The build failed: see the messages above.
pause
