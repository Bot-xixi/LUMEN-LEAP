@echo off
rem Lumen Leap - open the windowed desktop edition (Edge/Chrome app window, no tabs/address bar)
if exist "%~dp0LumenLeap.lnk" (
  start "" "%~dp0LumenLeap.lnk"
) else if exist "%~dp0LumenLeap.exe" (
  start "" "%~dp0LumenLeap.exe"
) else (
  start "" "%~dp0Preview\index.html"
)
