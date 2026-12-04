@echo off
rem THE AI FRAMEWORK, as its User sees it: Thalia, the MPAI AI Framework user environment. It builds what changed, opens its screen full-screen (an Edge kiosk window in its own profile) and runs the Apps from it.
rem "Return to Windows" on its screen brings the desktop back; close the window that this opens to stop Thalia and the Apps it started.
rem Thalia is built from the code only on the server machine (Thalia-server.bat, 2026-12-03); other computers run its executables.
if not exist "%~dp0..\THL\Thalia-server.bat" (
  echo Thalia is not built on this computer: start the Thalia package you were given.
  pause
  exit /b 1
)
call "%~dp0..\THL\Thalia-server.bat"
