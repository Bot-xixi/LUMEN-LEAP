@echo off
setlocal
if "%UNITY_EXE%"=="" set "UNITY_EXE=D:\Unity\2022.3.56f1\Editor\Unity.exe"
if not exist "%UNITY_EXE%" (
  echo Unity Editor was not found at:
  echo   %UNITY_EXE%
  echo Set the UNITY_EXE environment variable to your Unity 2022.3 Editor path and run again.
  exit /b 1
)
if not exist "%~dp0Logs" mkdir "%~dp0Logs"
echo Building 鲸跃光轨 / Lumen Leap with:
"%UNITY_EXE%"
echo If Unity reports "No valid Unity Editor license found", sign in to Unity Hub / activate a Personal license first.
"%UNITY_EXE%" -batchmode -nographics -quit -projectPath "%~dp0." -executeMethod LumenLeap.EditorTools.LumenLeapBuild.BuildAll -logFile "%~dp0Logs\build.log"
if errorlevel 1 (
  echo Build failed. See Logs\build.log for details.
  exit /b 1
)
echo Build finished: %~dp0Build\Windows\LumenLeap.exe
endlocal
