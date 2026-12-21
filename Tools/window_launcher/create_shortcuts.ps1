# Create LumenLeap.lnk / the Chinese-named alias in the project root.
# Both launch the Unity v2 Windows player: Build\Windows\LumenLeap.exe
# ASCII-only script for Windows PowerShell 5.1.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$exe = Join-Path $root 'Build\Windows\LumenLeap.exe'
if (-not (Test-Path -LiteralPath $exe)) {
  throw 'Build\Windows\LumenLeap.exe was not found. Run BuildWindows.bat first.'
}
$ws = New-Object -ComObject WScript.Shell
$names = @('LumenLeap.lnk', ((-join ([int[]](0x9CB8,0x8DC3,0x5149,0x8F68) | ForEach-Object { [char]$_ })) + '.lnk'))
foreach ($name in $names) {
  $sc = $ws.CreateShortcut((Join-Path $root $name))
  $sc.TargetPath = $exe
  $sc.Arguments = ''
  $sc.WorkingDirectory = $root
  $sc.IconLocation = (Join-Path $root 'Assets\Icon\GameIcon.ico')
  $sc.Description = 'Lumen Leap - Unity v2 Windows player'
  $sc.WindowStyle = 1
  $sc.Save()
  Write-Host "Created $(Join-Path $root $name) -> $exe"
}
