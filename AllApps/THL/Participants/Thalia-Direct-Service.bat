@echo off
rem MPAI AS A SERVICE, DIRECT - this desktop as the server of the laptop's Thalia (https port 8089). Close this window to stop it.
title MPAI as a Service - direct
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-Direct-Service.ps1"
pause
