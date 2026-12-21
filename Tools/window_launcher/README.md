# Unity v2 快捷方式

根目录的 **`LumenLeap.lnk`** 与 **`鲸跃光轨.lnk`** 现在都指向 Unity v2 播放器：

```
Build\Windows\LumenLeap.exe
```

- 双击任一快捷方式即可启动 Unity 窗口版（两个只是英文 / 中文名字的同一目标）。
- 快捷方式内嵌本机绝对路径；如果移动了工程目录，先运行一次 `BuildWindows.bat`，然后重新生成：

```powershell
powershell -ExecutionPolicy Bypass -File Tools/window_launcher/create_shortcuts.ps1
```

脚本只用 Windows 自带 PowerShell 5.1 与 WScript.Shell，无额外依赖。
旧的 Edge 浏览器预览（`Preview/`、`StartPreview.bat`、`.window_profile`）已删除。
