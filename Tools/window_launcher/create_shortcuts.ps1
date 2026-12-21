# Create LumenLeap.lnk / 鲸跃光轨.lnk in the project root.
# Double-clicking a shortcut opens the game in a dedicated Edge app window
# (1600x900, no tabs/address bar). ASCII-only script for Windows PowerShell 5.1.
param([int]$DebugPort = 0)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$candidates = @(
  (Join-Path $env:ProgramFiles 'Microsoft\Edge\Application\msedge.exe'),
  (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe'),
  (Join-Path $env:LOCALAPPDATA 'Microsoft\Edge\Application\msedge.exe'),
  (Join-Path $env:ProgramFiles 'Google\Chrome\Application\chrome.exe'),
  (Join-Path ${env:ProgramFiles(x86)} 'Google\Chrome\Application\chrome.exe')
)
$edge = $candidates | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
if (-not $edge) { throw 'Microsoft Edge / Google Chrome not found.' }
$prof = Join-Path $root '.window_profile'
New-Item -ItemType Directory -Force -Path $prof | Out-Null
$page = Join-Path $root 'Preview\index.html'
$url = (New-Object System.Uri($page)).AbsoluteUri + '?appwin=1&build=20261221i'
$argText = '--app="' + $url + '" --user-data-dir="' + $prof + '" --window-size=1600,900 --window-position=160,75 --no-first-run --no-default-browser-check --disable-sync --disable-extensions --disable-default-apps --disable-background-mode --disable-features=msEdgeFirstRunExperience,msEdgeSidebarV2,Translate,msEdgeTranslate'
if ($DebugPort -gt 0) { $argText += ' --remote-debugging-port=' + $DebugPort + ' --remote-allow-origins=*' }
$ws = New-Object -ComObject WScript.Shell
$names = @('LumenLeap.lnk', ((-join ([int[]](0x9CB8,0x8DC3,0x5149,0x8F68) | ForEach-Object { [char]$_ })) + '.lnk'))
foreach ($name in $names) {
  $sc = $ws.CreateShortcut((Join-Path $root $name))
  $sc.TargetPath = $edge
  $sc.Arguments = $argText
  $sc.WorkingDirectory = $root
  $sc.IconLocation = (Join-Path $root 'Assets\Icon\GameIcon.ico')
  $sc.Description = 'Lumen Leap - windowed desktop edition (Edge app window; not the Unity player)'
  $sc.WindowStyle = 1
  $sc.Save()
  Write-Host "Created $(Join-Path $root $name)"
}
