@echo off
setlocal
if "%UNITY_EXE%"=="" set "UNITY_EXE=D:\Unity\2022.3.56f1\Editor\Unity.exe"
if not exist "%UNITY_EXE%" (
  echo Unity Editor was not found at %UNITY_EXE%. Set UNITY_EXE and run again.
  exit /b 1
)
start "" "%UNITY_EXE%" -projectPath "%~dp0."
endlocal
